namespace Subio.Core.Audio;

/// <summary>
/// Tự động cân bằng âm lượng đầu vào cho VAD + ASR (Subio, 29/11): lời thì thầm / nói nhỏ
/// được tăng vừa đủ để Silero VAD bắt được và Whisper nghe rõ.
///
/// Nguyên tắc: chỉ khuếch đại khung mà VAD ĐÃ nghi là tiếng nói (xác suất ≥ <see cref="ProbMin"/>)
/// và mức vào đủ lớn để không phải nhiễu số. Nhạc nền / khoảng lặng có xác suất VAD thấp →
/// độ lợi tự nhả về 1, không bị đẩy lên thành "tiếng nói ảo".
///
/// Độ lợi chỉ tăng, không giảm (audio đã to thì Whisper nghe tốt sẵn) và kẹp ở mức tối đa.
/// Bám nhanh khi cần tăng, nhả chậm khi tiếng tắt để không "pumping" trên nhạc.
///
/// KHÔNG đụng vào âm lượng phát lại của app xem — chỉ xử lý bản sao tín hiệu bắt được.
/// Không an toàn đa luồng: chỉ gọi từ một luồng (luồng VAD của pipeline).
/// </summary>
public sealed class InputLevelNormalizer
{
    /// <summary>Xác suất VAD từ mức này trở lên mới được coi là "có tiếng nói" để tăng âm.</summary>
    public const float ProbMin = 0.15f;

    /// <summary>Mức RMS vào tối thiểu mới đáng tăng — dưới mức này coi như nhiễu số / im lặng.</summary>
    public const float MinInputRms = 0.0005f;

    private const float DefaultTargetRms = 0.08f;  // ~-22 dBFS: mức "nói bình thường" đưa vào ASR
    private const float DefaultMaxGain = 12f;      // ~21,6 dB: cứu cả lời thì thầm rất nhỏ (founder 30/11)

    // speechLevel: EMA mức RMS của các khung có tiếng nói, cửa sổ ~0,3 giây —
    // đại diện "mức nói điển hình gần đây" để tăng đúng phần nhỏ, không pumping theo âm tiết.
    private const float SpeechAlpha = 0.1f;

    // Độ lợi: tăng nhanh (alpha 0,5 ≈ vài khung 32 ms), nhả chậm (alpha 0,04 ≈ ~1,6 s).
    private const float AttackAlpha = 0.5f;
    private const float ReleaseAlpha = 0.04f;

    private readonly float _targetRms;
    private readonly float _maxGain;

    private float _speechLevel;   // 0 = chưa đo được tiếng nói nào
    private float _gain = 1f;

    public InputLevelNormalizer(float targetRms = DefaultTargetRms, float maxGain = DefaultMaxGain)
    {
        if (targetRms <= 0) throw new ArgumentOutOfRangeException(nameof(targetRms));
        if (maxGain < 1f) throw new ArgumentOutOfRangeException(nameof(maxGain), "maxGain phải >= 1 (chỉ tăng, không giảm).");
        _targetRms = targetRms;
        _maxGain = maxGain;
    }

    /// <summary>Độ lợi đang áp cho khung kế tiếp (1 = nguyên bản). Cho chẩn đoán / log.</summary>
    public float Gain => _gain;

    /// <summary>Mức RMS của phần tiếng nói gần nhất (0 trước mẫu đầu). Cho chẩn đoán / test.</summary>
    public float SpeechLevel => _speechLevel;

    /// <summary>
    /// Nhân độ lợi hiện tại vào khung (tại chỗ, trước khi cho VAD / lưu đoạn).
    /// Nơi gọi phải tự tính RMS của khung TRƯỚC khi gọi hàm này (để đưa vào <see cref="Observe"/>).
    /// </summary>
    /// <param name="frame">Khung mẫu 16 kHz mono, sẽ bị ghi đè tại chỗ.</param>
    public void ScaleFrame(float[] frame)
    {
        if (_gain == 1f) return;
        for (int i = 0; i < frame.Length; i++)
        {
            float v = frame[i] * _gain;
            frame[i] = v < -1f ? -1f : v > 1f ? 1f : v;
        }
    }

    /// <summary>
    /// Cập nhật độ lợi cho các khung SAU, dựa trên RMS trước-khuếch-đại và xác suất VAD
    /// của khung vừa xử lý (đã được khuếch đại bởi <see cref="ScaleFrame"/>).
    /// </summary>
    public void Observe(float inputRms, float vadProb)
    {
        bool speechLike = vadProb >= ProbMin && inputRms >= MinInputRms;
        float target = 1f;
        if (speechLike)
        {
            _speechLevel = _speechLevel <= 0 ? inputRms : _speechLevel + (inputRms - _speechLevel) * SpeechAlpha;
            // Chỉ tăng: mức nói đã ≥ mục tiêu thì target < 1 → kẹp về 1 (giữ nguyên bản).
            target = Math.Clamp(_targetRms / Math.Max(_speechLevel, 1e-4f), 1f, _maxGain);
        }
        // Không phải tiếng nói (nhạc, im lặng, nhiễu): target = 1 → độ lợi nhả dần về 1.

        float alpha = target > _gain ? AttackAlpha : ReleaseAlpha;
        _gain += (target - _gain) * alpha;
    }

    public void Reset()
    {
        _speechLevel = 0;
        _gain = 1f;
    }
}
