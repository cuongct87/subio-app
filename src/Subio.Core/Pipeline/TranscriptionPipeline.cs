using System.Diagnostics;
using System.Threading.Channels;
using Subio.Core.Asr;
using Subio.Core.Audio;
using Subio.Core.Diagnostics;
using Subio.Core.Vad;

namespace Subio.Core.Pipeline;

/// <summary>Việc 13: tiếng người nói vừa bắt đầu đoạn <paramref name="SegmentIndex"/> (lúc <paramref name="Timestamp"/>, Stopwatch).</summary>
public sealed record SpeechStartedEventArgs(int SegmentIndex, long Timestamp);

/// <summary>Một đoạn chính thức bị bỏ vì chờ ASR quá lâu (quá tải). <paramref name="LagMs"/> = độ trễ so với âm thanh đang chạy.</summary>
public sealed record SegmentDroppedEventArgs(int SegmentIndex, double LagMs);

public sealed class TranscriptEventArgs : EventArgs
{
    public required string Text { get; init; }
    public string? Language { get; init; }

    /// <summary>true = chữ tạm của đoạn đang nói dở (chữ hiện dần); false = chữ chính thức khi chốt đoạn.</summary>
    public bool IsPartial { get; init; }

    /// <summary>Số thứ tự đoạn (0, 1, 2…). Chữ tạm và chữ chính thức của cùng một đoạn có cùng số.</summary>
    public required int SegmentIndex { get; init; }

    /// <summary>Lúc đoạn tiếng được chốt (chữ chính thức) hoặc lúc chụp phần đang nói (chữ tạm), Stopwatch timestamp.</summary>
    public required long SegmentEndTimestamp { get; init; }
    public required double SegmentDurationMs { get; init; }
    public required double AsrMs { get; init; }

    /// <summary>
    /// Mốc thời gian TRÊN ĐỒNG HỒ ÂM THANH (ms kể từ lúc bắt đầu bắt tiếng), chỉ có ở chữ chính thức.
    /// KHÔNG phải playhead video: không tính pause/tua/tốc độ phát — chỉ đủ để xấp xỉ SRT khi video phát liên tục.
    /// </summary>
    public double? AudioStartMs { get; init; }

    /// <inheritdoc cref="AudioStartMs"/>
    public double? AudioEndMs { get; init; }

    /// <summary>Việc 16 (lỗi 3): thế hệ âm thanh — tăng mỗi lần tua/đổi video để bỏ kết quả ASR thế hệ cũ.</summary>
    public int Generation { get; init; }
}

/// <summary>Cấu hình luồng xử lý. Mặc định = Mốc 1 (để không đổi hành vi khi không truyền gì).</summary>
public sealed record PipelineOptions
{
    public SpeechSegmenterOptions Segmenter { get; init; } = new();

    /// <summary>Chữ hiện dần: cứ bao nhiêu ms chạy Whisper trên đoạn đang dở. 0 = tắt.</summary>
    public int PartialIntervalMs { get; init; }

    /// <summary>Chỉ chạy chữ tạm khi đã nói được ít nhất bấy nhiêu ms.</summary>
    public int MinPartialSpeechMs { get; init; } = 500;

    /// <summary>Bỏ chữ bịa của Whisper (xem <see cref="HallucinationFilter"/>).</summary>
    public bool FilterHallucinations { get; init; } = true;

    /// <summary>
    /// Quá tải: đoạn chốt đã chờ trong hàng ASR lâu hơn mức này (tính theo đồng hồ âm thanh, không phải giờ treo)
    /// thì bỏ qua nhận dạng — phụ đề của nó đã quá cũ so với video. Bị bỏ được đếm và báo qua
    /// <see cref="TranscriptionPipeline.SegmentDropped"/>, không bỏ âm thầm. 0 = không bao giờ bỏ.
    /// </summary>
    public int MaxStaleMs { get; init; } = 20_000;

    /// <summary>
    /// Cấu hình mặc định founder duyệt sau Mốc 2 (bao-cao/2026-11-20-moc-2.md): chờ im lặng 0,5 s,
    /// đoạn tối đa 6 s cắt ở chỗ ngắt nhỏ nhất, chữ hiện dần mỗi 1 s.
    /// </summary>
    /// <param name="partialText">
    /// Bật chữ hiện dần. Whisper: chỉ khi chạy card đồ họa (CPU quá chậm). SenseVoice: bật cả trên CPU (Mốc 3).
    /// </param>
    /// <remarks>
    /// Founder 30/11 (BAO-CAO-ASR-DICH-SUBIO-v1 §5.1/§13, đo trên FLEURS + nhiễu): ngưỡng VAD 0,5
    /// ăn mất tới 14,2 điểm CER ở điều kiện khó — hạ StartThreshold 0,25 / EndThreshold 0,175
    /// (giữ tỉ lệ hysteresis 0,7), im lặng 200 ms, pad 250 ms, min_speech 100 ms. Đây là nút
    /// thắt lớn hơn cả đổi model. Rollback: revert commit này.
    /// </remarks>
    public static PipelineOptions Recommended(bool partialText) => new()
    {
        Segmenter = new SpeechSegmenterOptions
        {
            StartThreshold = 0.25f, EndThreshold = 0.175f,
            MinSilenceMs = 200, MinSpeechMs = 100, PadMs = 250,
            MaxSpeechMs = 6000, CutAtSoftestPause = true,
        },
        PartialIntervalMs = partialText ? 1000 : 0,
    };

    /// <summary>Có nên bật chữ hiện dần cho model nghe này không (xem <see cref="Recommended"/>).</summary>
    public static bool PartialTextFor(AsrEngine engine, bool whisperOnGpu) => engine == AsrEngine.SenseVoice || whisperOnGpu;
}

/// <summary>
/// Nối các bước: nguồn âm thanh → đổi về 16 kHz mono → VAD cắt đoạn → Whisper → sự kiện chữ.
/// Mỗi bước chạy trên luồng riêng để luồng bắt tiếng không bị chặn.
/// Chữ tạm chỉ được xếp hàng khi Whisper đang rảnh, nên không bao giờ làm chậm chữ chính thức quá một lượt Whisper.
/// </summary>
public sealed class TranscriptionPipeline : IAsyncDisposable
{
    private abstract record Job(int Index, int Generation);
    private sealed record FinalJob(SpeechSegment Segment, int Index, int Generation) : Job(Index, Generation);
    private sealed record PartialJob(float[] Samples, double SpeechMs, long Timestamp, int Index, int Generation) : Job(Index, Generation);

    private readonly IAudioSource _source;
    private readonly IVoiceActivityDetector _vad;
    private readonly ITranscriber _transcriber;
    private readonly PipelineOptions _options;
    // 04B: hàng âm thanh CÓ GIỚI HẠN — VAD chậm hơn tốc độ bắt thì bỏ mẫu CŨ NHẤT thay vì để RAM phình
    // theo thời gian chạy (trước đây unbounded: xem video dài RAM tăng đều). ~100 khối ≈ vài giây đệm.
    private const int AudioCapacity = 100;
    private readonly Channel<float[]> _audio = Channel.CreateBounded<float[]>(
        new BoundedChannelOptions(AudioCapacity) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true });
    private readonly Channel<Job> _jobs = Channel.CreateUnbounded<Job>(new() { SingleReader = true, SingleWriter = true });
    private readonly CancellationTokenSource _cts = new();
    private Task? _vadTask;
    private Task? _asrTask;

    private int _finalsQueued;   // chỉ luồng VAD ghi
    private int _pendingJobs;    // số việc đang chờ trong hàng
    private volatile bool _asrBusy;
    private long _streamSamples; // tổng mẫu 16 kHz mono luồng VAD đã xử lý (để đo độ trễ hàng đợi)
    private int _audioGeneration;
    private int _resetRequested;

    /// <summary>Việc 16 (lỗi 3): thế hệ âm thanh hiện tại (tăng mỗi lần <see cref="RequestAudioReset"/>).</summary>
    public int AudioGeneration => Volatile.Read(ref _audioGeneration);

    /// <summary>
    /// Việc 16 (lỗi 3): yêu cầu xóa đệm âm thanh, reset VAD/resampler trên luồng VAD và bỏ các việc ASR thế hệ cũ.
    /// Không dừng capture, không nạp lại model. An toàn đa luồng.
    /// </summary>
    public int RequestAudioReset()
    {
        int gen = Interlocked.Increment(ref _audioGeneration);
        Volatile.Write(ref _resetRequested, 1);
        while (_audio.Reader.TryRead(out _)) { }
        return gen;
    }

    public TranscriptionPipeline(IAudioSource source, IVoiceActivityDetector vad, ITranscriber transcriber, PipelineOptions? options = null)
    {
        _source = source;
        _vad = vad;
        _transcriber = transcriber;
        _options = options ?? new PipelineOptions();
    }

    public event EventHandler<TranscriptEventArgs>? TranscriptReady;

    /// <summary>
    /// Việc 13: VAD vừa thấy tiếng người nói bắt đầu một đoạn mới (chưa có chữ). Đối số = số thứ tự đoạn sắp có,
    /// trùng <see cref="TranscriptEventArgs.SegmentIndex"/> của chữ tạm / chữ chốt về sau. Gọi trên luồng VAD.
    /// </summary>
    public event EventHandler<SpeechStartedEventArgs>? SpeechStarted;

    /// <summary>
    /// Một đoạn CHÍNH THỨC bị bỏ vì đã chờ ASR quá <see cref="PipelineOptions.MaxStaleMs"/> so với âm thanh đang chạy
    /// (quá tải). Gọi trên luồng ASR. Câu này sẽ không bao giờ có phụ đề — app phải ghi log, không nuốt im lặng.
    /// </summary>
    public event EventHandler<SegmentDroppedEventArgs>? SegmentDropped;

    /// <summary>Số đoạn chính thức đã bị bỏ vì quá cũ (thread-safe).</summary>
    public int DroppedFinals => Volatile.Read(ref _droppedFinals);
    private int _droppedFinals;

    /// <summary>
    /// Số khối âm thanh bị DropOldest ném đi khi hàng đầy (GPT review 04B: mất dữ liệu phải được
    /// ĐẾM VÀ BÁO, không âm thầm). xấp xỉ khi ghi đồng thời — đủ cho thống kê.
    /// </summary>
    public int DroppedAudioChunks => Volatile.Read(ref _audioDrops);
    private int _audioDrops;

    public event EventHandler<Exception>? Faulted;

    public void Start()
    {
        _vad.Reset();
        _source.DataAvailable += OnData;
        _source.Stopped += OnSourceStopped;
        _source.Start();

        var resampler = new StreamingResampler(_source.Format);
        var segmenter = new SpeechSegmenter(_vad, _options.Segmenter);
        _vadTask = Task.Run(() => RunVadAsync(resampler, segmenter));
        _asrTask = Task.Run(RunAsrAsync);
        StartWatchdog();
    }

    public async Task StopAsync()
    {
        // GPT review 30/11: hủy + await WATCHDOG (CTS riêng) trước khi dừng nguồn — không hủy
        // _cts ở đây để các câu ASR đang xử lý được chạy nốt (StopAsync vốn chờ _asrTask tới 10 s).
        _watchdogCts.Cancel();
        if (_watchdogTask is not null)
            await Task.WhenAny(_watchdogTask, Task.Delay(2000));

        _source.DataAvailable -= OnData;
        _source.Stopped -= OnSourceStopped;
        _source.Stop();
        _audio.Writer.TryComplete();

        try
        {
            if (_vadTask is not null) await _vadTask;
            // Cho Whisper xử lý nốt đoạn cuối, tối đa 10 giây.
            if (_asrTask is not null && await Task.WhenAny(_asrTask, Task.Delay(10_000)) != _asrTask)
                _cts.Cancel();
            if (_asrTask is not null) await _asrTask;
        }
        catch (OperationCanceledException)
        {
        }
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync();
        _cts.Dispose();
        _watchdogCts.Dispose();
    }

    /// <summary>
    /// Giai đoạn 1 (founder 30/11, BAO-CAO §11.7): pipeline TREO mà không ném exception —
    /// nguồn âm thanh ngừng đẩy dữ liệu (capture chết lặng, app đổi session). Watchdog phát
    /// hiện bằng đồng hồ: quá <see cref="StallMs"/> không có mẫu mới → re-arm nguồn
    /// (Stop+Start) và xả trạng thái VAD để không giữ đoạn cũ. Gọi trên luồng nền.
    /// </summary>
    public event EventHandler? AudioStalled;

    private const int StallMs = 1_500;
    private long _lastAudioTick;   // Stopwatch timestamp của chunk gần nhất
    private Task? _watchdogTask;
    // GPT review 30/11 (đợt 2): watchdog có CTS RIÊNG — hủy nó khi dừng không được kéo
    // theo _cts (đang nuôi ASR): trước đây StopAsync hủy _cts ngay → các câu đang dịch dở bị abort.
    private readonly CancellationTokenSource _watchdogCts = new();

    private void StartWatchdog()
    {
        _lastAudioTick = Stopwatch.GetTimestamp();
        var ct = _watchdogCts.Token;
        _watchdogTask = Task.Run(async () =>
        {
            while (!ct.IsCancellationRequested)
            {
                await Task.Delay(400, ct).ContinueWith(_ => { });
                if (ct.IsCancellationRequested) break;
                if (Stopwatch.GetElapsedTime(_lastAudioTick).TotalMilliseconds < StallMs) continue;
                // Chỉ phục hồi khi nguồn thực sự im — khoảng lặng có tiếng vẫn có chunk (mẫu 0).
                try
                {
                    // Nguồn không hỗ trợ re-arm: Stop() sẽ bắn Stopped → kênh đóng vĩnh viễn,
                    // tệ hơn treo — chỉ báo sự kiện để tầng trên quyết định (vd dựng lại pipeline).
                    if (_source is IAudioSourceRearm rearm) rearm.Rearm();
                }
                catch (Exception ex)
                {
                    Faulted?.Invoke(this, ex);
                    return;
                }
                _lastAudioTick = Stopwatch.GetTimestamp();
                try { AudioStalled?.Invoke(this, EventArgs.Empty); }
                catch (Exception) { }
            }
        });
    }

    private void OnData(object? sender, AudioDataEventArgs e)
    {
        _lastAudioTick = Stopwatch.GetTimestamp();
        // DropOldest luôn "thành công" nhưng ném mẫu cũ nhất khi đầy — phát hiện trước khi ghi để đếm.
        if (_audio.Reader.Count >= AudioCapacity) Interlocked.Increment(ref _audioDrops);
        _audio.Writer.TryWrite(e.Samples);
    }

    private void OnSourceStopped(object? sender, Exception? error)
    {
        _audio.Writer.TryComplete();
        if (error is not null) Faulted?.Invoke(this, error);
    }

    private void Enqueue(Job job)
    {
        Interlocked.Increment(ref _pendingJobs);
        _jobs.Writer.TryWrite(job);
    }

    private async Task RunVadAsync(StreamingResampler resampler, SpeechSegmenter segmenter)
    {
        long lastPartial = 0;
        double partialTicks = _options.PartialIntervalMs * Stopwatch.Frequency / 1000.0;
        int startedFor = -1; // đoạn đã báo SpeechStarted
        try
        {
            await foreach (var chunk in _audio.Reader.ReadAllAsync(_cts.Token))
            {
                if (Interlocked.Exchange(ref _resetRequested, 0) != 0)
                {
                    segmenter.Reset();
                    resampler.Reset();
                    startedFor = -1;
                    lastPartial = 0;
                }
                int gen = Volatile.Read(ref _audioGeneration);
                var mono16k = resampler.Process(chunk);
                Interlocked.Add(ref _streamSamples, mono16k.Length);
                foreach (var segment in segmenter.Push(mono16k))
                {
                    Enqueue(new FinalJob(segment, _finalsQueued, gen));
                    Volatile.Write(ref _finalsQueued, _finalsQueued + 1);
                    lastPartial = Stopwatch.GetTimestamp(); // đoạn mới: chờ đủ 1 nhịp rồi mới chạy chữ tạm
                }
                // Việc 13: đoạn mới bắt đầu có tiếng (kể cả khi đoạn trước bị cắt vì quá dài mà người vẫn nói).
                if (segmenter.IsSpeaking && startedFor != _finalsQueued)
                {
                    startedFor = _finalsQueued;
                    try { SpeechStarted?.Invoke(this, new SpeechStartedEventArgs(startedFor, Stopwatch.GetTimestamp())); }
                    catch (Exception) { /* lỗi ở bên nghe sự kiện không được làm dừng việc nghe */ }
                }

                if (_options.PartialIntervalMs > 0
                    && segmenter.IsSpeaking
                    && segmenter.CurrentSpeechMs >= _options.MinPartialSpeechMs
                    && !_asrBusy
                    && Volatile.Read(ref _pendingJobs) == 0)
                {
                    long now = Stopwatch.GetTimestamp();
                    if (now - lastPartial >= partialTicks && segmenter.SnapshotCurrent() is { } snapshot)
                    {
                        lastPartial = now;
                        Enqueue(new PartialJob(snapshot, segmenter.CurrentSpeechMs, now, _finalsQueued, gen));
                    }
                }
            }
            var last = segmenter.Flush();
            if (last is not null)
            {
                Enqueue(new FinalJob(last, _finalsQueued, Volatile.Read(ref _audioGeneration)));
                Volatile.Write(ref _finalsQueued, _finalsQueued + 1);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            Faulted?.Invoke(this, ex);
        }
        finally
        {
            _jobs.Writer.TryComplete();
        }
    }

    private async Task RunAsrAsync()
    {
        try
        {
            await foreach (var job in _jobs.Reader.ReadAllAsync(_cts.Token))
            {
                Interlocked.Decrement(ref _pendingJobs);

                // Việc 16 (lỗi 3): bỏ ngay việc ASR thuộc thế hệ trước khi tua / đổi video.
                if (job.Generation != Volatile.Read(ref _audioGeneration)) continue;

                // Chữ tạm đã cũ (đoạn đó đã chốt) thì bỏ, không tốn lượt Whisper.
                if (job is PartialJob stale && stale.Index < Volatile.Read(ref _finalsQueued)) continue;

                // Đoạn chính thức đã quá cũ so với âm thanh đang chạy (ASR không kịp): bỏ nhận dạng,
                // vì phụ đề của nó cũng đã trễ hơn mức dùng được. Báo ra ngoài để ghi log — không nuốt im lặng.
                if (job is FinalJob old && _options.MaxStaleMs > 0)
                {
                    long streamEnd = Interlocked.Read(ref _streamSamples);
                    double lagMs = Math.Max(0, streamEnd - old.Segment.EndSample) * 1000.0 / old.Segment.SampleRate;
                    if (lagMs > _options.MaxStaleMs)
                    {
                        Interlocked.Increment(ref _droppedFinals);
                        try { SegmentDropped?.Invoke(this, new SegmentDroppedEventArgs(old.Index, lagMs)); }
                        catch (Exception) { /* bên nghe lỗi không được làm dừng pipeline */ }
                        continue;
                    }
                }

                _asrBusy = true;
                try
                {
                    var (samples, speechMs, timestamp, durationMs, isPartial, audioStartMs, audioEndMs) = job switch
                    {
                        FinalJob f => (f.Segment.Samples,
                                       (f.Segment.SpeechEndSample - f.Segment.SpeechStartSample) * 1000.0 / f.Segment.SampleRate,
                                       f.Segment.EndTimestamp, f.Segment.DurationMs, false,
                                       f.Segment.SpeechStartSample * 1000.0 / f.Segment.SampleRate,
                                       f.Segment.SpeechEndSample * 1000.0 / f.Segment.SampleRate),
                        PartialJob p => (p.Samples, p.SpeechMs, p.Timestamp, p.Samples.Length * 1000.0 / 16000, true,
                                       (double?)null, (double?)null),
                        _ => throw new InvalidOperationException(),
                    };

                    long started = Stopwatch.GetTimestamp();
                    var result = await _transcriber.TranscribeAsync(samples, _cts.Token);
                    long finished = Stopwatch.GetTimestamp();

                    string text = _options.FilterHallucinations ? HallucinationFilter.Clean(result.Text, speechMs) : result.Text.Trim();
                    // Chữ chính thức rỗng vẫn báo ra (để cửa sổ phụ đề xóa chữ tạm của đoạn đó); chữ tạm rỗng thì bỏ.
                    if (isPartial && string.IsNullOrWhiteSpace(text)) continue;

                    TranscriptReady?.Invoke(this, new TranscriptEventArgs
                    {
                        Text = text,
                        Language = result.Language,
                        IsPartial = isPartial,
                        SegmentIndex = job.Index,
                        SegmentEndTimestamp = timestamp,
                        SegmentDurationMs = durationMs,
                        AsrMs = LatencyStats.ElapsedMs(started, finished),
                        AudioStartMs = audioStartMs,
                        AudioEndMs = audioEndMs,
                        Generation = job.Generation,
                    });
                }
                finally
                {
                    _asrBusy = false;
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            Faulted?.Invoke(this, ex);
        }
    }
}
