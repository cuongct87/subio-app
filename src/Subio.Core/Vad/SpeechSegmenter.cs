using System.Diagnostics;
using Subio.Core.Audio;

namespace Subio.Core.Vad;

public sealed class SpeechSegmenterOptions
{
    public int SampleRate { get; init; } = 16000;

    /// <summary>Xác suất từ mức này trở lên thì coi là đang nói.</summary>
    public float StartThreshold { get; init; } = 0.5f;

    /// <summary>Xác suất dưới mức này thì tính là im lặng.</summary>
    public float EndThreshold { get; init; } = 0.35f;

    /// <summary>Im lặng liên tục bao lâu thì chốt đoạn.</summary>
    public int MinSilenceMs { get; init; } = 500;

    /// <summary>
    /// Đoạn ngắn hơn mức này bị bỏ (tiếng lạch cạch). 04B/06: giảm 250 → 150 ms — người nói chậm,
    /// ngắt quãng hay trả lời cụt ("ừ", "vâng") trước đây bị bỏ cả đoạn nên mất phụ đề.
    /// </summary>
    public int MinSpeechMs { get; init; } = 150;

    /// <summary>Đoạn dài hơn mức này bị cắt để phụ đề không chờ quá lâu.</summary>
    public int MaxSpeechMs { get; init; } = 15000;

    /// <summary>Giữ thêm bao nhiêu ms trước và sau tiếng nói.</summary>
    public int PadMs { get; init; } = 200;

    /// <summary>
    /// Khi đoạn chạm MaxSpeechMs: true = cắt ở khung có xác suất tiếng nói thấp nhất trong nửa sau
    /// của đoạn (chỗ ngắt nhỏ nhất, đỡ cắt giữa chữ); phần sau chuyển sang đoạn kế tiếp.
    /// false (mặc định, như Mốc 1) = cắt ngay tại giới hạn.
    /// </summary>
    public bool CutAtSoftestPause { get; init; }

    /// <summary>
    /// Tự động tăng âm lượng cho tiếng nói nhỏ trước khi cho VAD/nghe
    /// (xem <see cref="InputLevelNormalizer"/>): chỉ tăng khung VAD nghi là tiếng nói,
    /// không khuếch đại nhạc nền / im lặng. Mặc định bật — không có nút chỉnh cho người dùng.
    /// </summary>
    public bool AutoGain { get; init; } = true;

    /// <summary>
    /// Founder 30/11 (BAO-CAO §7): tách nhánh gain — VAD luôn nghe bản ĐÃ khuếch đại
    /// (để bắt lời nhỏ), còn audio lưu cho ASR dùng bản GỐC khi cờ này bật.
    /// Lý do đo được: chuẩn hoá RMS trước ASR làm méo tương quan phổ → CER xấu đi.
    /// Mặc định false = hành vi cũ (ASR cũng nghe bản đã tăng). Đo bằng Subio.Probe bench --asrraw.
    /// </summary>
    public bool AsrBypassGain { get; init; }

    /// <summary>
    /// Tự hạ nhẹ ngưỡng bắt đầu/kết thúc khi mức âm (sau cân bằng) gần đây còn thấp —
    /// bù trường hợp lời nói nhỏ đến mức tăng tối đa vẫn chưa đủ. Ngưỡng không bao giờ
    /// thấp hơn 75% giá trị đặt. Mặc định bật.
    /// </summary>
    public bool AdaptiveThresholds { get; init; } = true;
}

/// <summary>Một đoạn có tiếng nói, 16 kHz mono.</summary>
/// <param name="EndTimestamp">Thời điểm đoạn được chốt, theo Stopwatch.GetTimestamp().</param>
public sealed record SpeechSegment(float[] Samples, long EndTimestamp, int SampleRate)
{
    public double DurationMs => Samples.Length * 1000.0 / SampleRate;

    /// <summary>Vị trí mẫu đầu tiên của Samples trong cả dòng âm thanh (tính từ lúc tạo segmenter).</summary>
    public long StartSample { get; init; }

    /// <summary>Vị trí lúc bắt đầu có tiếng nói (không tính phần đệm trước).</summary>
    public long SpeechStartSample { get; init; }

    /// <summary>Vị trí lúc hết tiếng nói (không tính phần đệm và im lặng sau).</summary>
    public long SpeechEndSample { get; init; }

    /// <summary>Vị trí mẫu cuối của đoạn trong cả dòng âm thanh (= StartSample + số mẫu).</summary>
    public long EndSample { get; init; }
}

/// <summary>
/// Cắt dòng âm thanh 16 kHz mono thành các đoạn có tiếng nói dựa trên VAD.
/// Không an toàn đa luồng: chỉ gọi Push/Flush từ một luồng.
/// </summary>
public sealed class SpeechSegmenter
{
    private readonly IVoiceActivityDetector _vad;
    private readonly Func<long> _clock;
    private readonly int _frameSize;
    private readonly int _minSilenceFrames;
    private readonly int _minSpeechFrames;
    private readonly int _maxFrames;
    private readonly int _padFrames;
    private readonly SpeechSegmenterOptions _options;
    private readonly InputLevelNormalizer? _gain;
    private readonly float _levelAlpha;

    // AdaptiveThresholds: mức RMS "chuẩn" và hệ số sàn của ngưỡng.
    private const float LevelRefRms = 0.05f;
    private const float MinThresholdFactor = 0.7f;
    private const double LevelWindowMs = 1500;

    private float _levelEma = -1f;

    private readonly float[] _pending;
    private int _pendingCount;
    private readonly Queue<float[]> _preRoll = new();
    private readonly List<float[]> _current = new();
    private readonly List<float> _probs = new(); // xác suất tiếng nói của từng khung trong _current
    private bool _speaking;
    private int _silenceFrames;
    private int _speechFrames;

    // Vị trí (tính theo khung) trong cả dòng âm thanh, chỉ để đo đạc.
    private long _frameIndex;
    private long _segStartFrame;
    private long _speechStartFrame;
    private long _lastSpeechFrameEnd;

    public SpeechSegmenter(IVoiceActivityDetector vad, SpeechSegmenterOptions? options = null, Func<long>? clock = null)
    {
        _vad = vad;
        _options = options ?? new SpeechSegmenterOptions();
        _clock = clock ?? Stopwatch.GetTimestamp;
        _frameSize = vad.FrameSize;
        _gain = _options.AutoGain ? new InputLevelNormalizer() : null;
        _pending = new float[_frameSize];

        double frameMs = _frameSize * 1000.0 / _options.SampleRate;
        _levelAlpha = (float)(frameMs / LevelWindowMs);
        _minSilenceFrames = Math.Max(1, (int)Math.Ceiling(_options.MinSilenceMs / frameMs));
        _minSpeechFrames = Math.Max(1, (int)Math.Ceiling(_options.MinSpeechMs / frameMs));
        _maxFrames = Math.Max(1, (int)(_options.MaxSpeechMs / frameMs));
        _padFrames = Math.Max(0, (int)(_options.PadMs / frameMs));
    }

    public IReadOnlyList<SpeechSegment> Push(ReadOnlySpan<float> samples)
    {
        List<SpeechSegment>? result = null;
        while (!samples.IsEmpty)
        {
            int take = Math.Min(_frameSize - _pendingCount, samples.Length);
            samples[..take].CopyTo(_pending.AsSpan(_pendingCount));
            _pendingCount += take;
            samples = samples[take..];

            if (_pendingCount == _frameSize)
            {
                var segment = ProcessFrame((float[])_pending.Clone());
                _pendingCount = 0;
                if (segment is not null) (result ??= new()).Add(segment);
            }
        }
        return (IReadOnlyList<SpeechSegment>?)result ?? Array.Empty<SpeechSegment>();
    }

    /// <summary>Đang ở giữa một đoạn có tiếng nói.</summary>
    public bool IsSpeaking => _speaking;

    /// <summary>Thời lượng tính từ lúc bắt đầu nói của đoạn đang dở (ms); 0 nếu không nói.</summary>
    public double CurrentSpeechMs =>
        _speaking ? (_frameIndex - _speechStartFrame) * _frameSize * 1000.0 / _options.SampleRate : 0;

    /// <summary>Bản sao âm thanh của đoạn đang dở (gồm phần đệm trước), để chạy chữ hiện dần. null nếu không nói.</summary>
    public float[]? SnapshotCurrent()
    {
        if (!_speaking || _current.Count == 0) return null;
        var samples = new float[_current.Count * _frameSize];
        for (int i = 0; i < _current.Count; i++)
            Array.Copy(_current[i], 0, samples, i * _frameSize, _frameSize);
        return samples;
    }

    /// <summary>Chốt đoạn đang dở (khi dừng bắt tiếng).</summary>
    public SpeechSegment? Flush()
    {
        SpeechSegment? segment = null;
        if (_speaking && _speechFrames >= _minSpeechFrames)
            segment = Emit(trimTrailingSilence: true);
        ResetState();
        return segment;
    }

    /// <summary>Việc 16 (lỗi 3): bỏ sạch đoạn đang nói dở và mẫu thừa khi tua / đổi video (không chốt).</summary>
    public void Reset()
    {
        _pendingCount = 0;
        ResetState();
        _vad.Reset();
    }

    private static float FrameRms(float[] frame)
    {
        double sum = 0;
        for (int i = 0; i < frame.Length; i++) sum += (double)frame[i] * frame[i];
        return (float)Math.Sqrt(sum / frame.Length);
    }

    private SpeechSegment? ProcessFrame(float[] frame)
    {
        // 29/11: cân bằng âm lượng tự động — tính RMS đầu vào, nhân độ lợi (nếu có) vào
        // chính khung này rồi mới cho VAD; khung đã lưu vào đoạn là bản ĐÃ cân bằng nên
        // ASR cũng nghe được lời nhỏ. Độ lợi học từ xác suất VAD nên nhạc/ im lặng không bị tăng.
        float inputRms = FrameRms(frame);
        // AsrBypassGain: giữ bản sao TRƯỚC khuếch đại cho ASR; VAD vẫn nghe bản đã tăng.
        float[]? rawForAsr = _options.AsrBypassGain ? (float[])frame.Clone() : null;
        _gain?.ScaleFrame(frame);
        float p = _vad.Predict(frame);
        _gain?.Observe(inputRms, p);

        // AdaptiveThresholds: mức âm ĐẦU VÀO (trước cân bằng) — cảnh có âm lượng nhỏ nói chung
        // (thì thầm, phim nhỏ tiếng) thì hạ nhẹ ngưỡng để VAD nhạy hơn; cảnh to giữ nguyên.
        if (_levelEma < 0) _levelEma = inputRms;
        else _levelEma += (inputRms - _levelEma) * _levelAlpha;
        float factor = _options.AdaptiveThresholds
            ? Math.Clamp(_levelEma / LevelRefRms, MinThresholdFactor, 1f)
            : 1f;
        float startThr = _options.StartThreshold * factor;
        float endThr = _options.EndThreshold * factor;

        long idx = _frameIndex++;

        if (!_speaking)
        {
            if (p >= startThr)
            {
                _speaking = true;
                _segStartFrame = idx - _preRoll.Count;
                _speechStartFrame = idx;
                _lastSpeechFrameEnd = idx + 1;
                _current.AddRange(_preRoll);
                _probs.AddRange(Enumerable.Repeat(0f, _preRoll.Count)); // khung đệm trước là im lặng
                _preRoll.Clear();
                _current.Add(rawForAsr ?? frame);
                _probs.Add(p);
                _speechFrames = 1;
                _silenceFrames = 0;
            }
            else
            {
                _preRoll.Enqueue(rawForAsr ?? frame);
                while (_preRoll.Count > _padFrames) _preRoll.Dequeue();
            }
            return null;
        }

        _current.Add(rawForAsr ?? frame);
        _probs.Add(p);
        if (p >= startThr)
        {
            _silenceFrames = 0;
            _speechFrames++;
            _lastSpeechFrameEnd = idx + 1;
        }
        else if (p < endThr)
        {
            _silenceFrames++;
        }
        else
        {
            _speechFrames++;
            _lastSpeechFrameEnd = idx + 1;
        }

        if (_silenceFrames >= _minSilenceFrames)
        {
            SpeechSegment? segment = _speechFrames >= _minSpeechFrames ? Emit(trimTrailingSilence: true) : null;
            ResetState();
            return segment;
        }

        if (_current.Count >= _maxFrames)
        {
            // Đoạn quá dài: cắt, vẫn ở trạng thái đang nói.
            int cut = _current.Count;
            if (_options.CutAtSoftestPause)
            {
                int best = -1;
                float bestP = float.MaxValue;
                for (int i = _current.Count / 2; i < _current.Count - 1; i++)
                {
                    if (_probs[i] < bestP) { bestP = _probs[i]; best = i; }
                }
                if (best >= 0) cut = best + 1;
            }

            var segment = EmitPrefix(cut);
            _current.RemoveRange(0, cut);
            _probs.RemoveRange(0, cut);
            _segStartFrame += cut;
            _speechStartFrame = _segStartFrame;
            _speechFrames = _current.Count;
            _silenceFrames = 0;
            return segment;
        }

        return null;
    }

    private SpeechSegment Emit(bool trimTrailingSilence)
    {
        int keep = _current.Count;
        if (trimTrailingSilence)
            keep -= Math.Max(0, _silenceFrames - _padFrames);
        return EmitPrefix(keep);
    }

    /// <summary>Tạo đoạn từ `keep` khung đầu của _current (không sửa _current).</summary>
    private SpeechSegment EmitPrefix(int keep)
    {
        var samples = new float[keep * _frameSize];
        for (int i = 0; i < keep; i++)
            Array.Copy(_current[i], 0, samples, i * _frameSize, _frameSize);

        long segEndFrame = _segStartFrame + keep;
        long speechEnd = Math.Max(_speechStartFrame, Math.Min(_lastSpeechFrameEnd, segEndFrame));
        return new SpeechSegment(samples, _clock(), _options.SampleRate)
        {
            StartSample = _segStartFrame * _frameSize,
            SpeechStartSample = _speechStartFrame * _frameSize,
            SpeechEndSample = speechEnd * _frameSize,
            EndSample = segEndFrame * _frameSize,
        };
    }

    private void ResetState()
    {
        _speaking = false;
        _current.Clear();
        _probs.Clear();
        _preRoll.Clear();
        _silenceFrames = 0;
        _speechFrames = 0;
    }
}
