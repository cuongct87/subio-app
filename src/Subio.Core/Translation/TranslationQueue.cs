using System.Diagnostics;
using System.Net;
using System.Threading.Channels;

namespace Subio.Core.Translation;

public sealed class TranslationEventArgs : EventArgs
{
    public required int SegmentIndex { get; init; }
    public required string Original { get; init; }

    /// <summary>Bản dịch; null nếu lỗi (xem <see cref="Error"/>) hoặc bị bỏ vì quá cũ.</summary>
    public string? Vietnamese { get; init; }

    public bool FromMemory { get; init; }

    /// <summary>
    /// Nguồn bản dịch để ghi log / thống kê: null = gọi API mới; "bo-nho" = bộ nhớ của video;
    /// "bo-nho-chung" = bộ nhớ dịch dùng chung giữa các video; "nhap" = bản dịch sớm được tái dùng;
    /// "trung" = câu trùng chữ với câu khác, dùng chung kết quả.
    /// </summary>
    public string? Via { get; init; }

    /// <summary>Lỗi đã đổi sang lời dễ hiểu (<see cref="GeminiErrors.Explain"/>).</summary>
    public string? Error { get; init; }

    /// <summary>Lỗi do khóa (sai / hết tiền / hết lượt): app gợi ý mua khóa ở shop (việc 08).</summary>
    public bool KeyProblem { get; init; }

    /// <summary>
    /// 04B/GPT: bản dịch từ MODEL TRÊN MÁY (LocalTranslator), không phải API.
    /// Không được ghi vào bộ nhớ dịch chung như bản "API đã xác nhận" — chỉ cache phiên/video.
    /// </summary>
    public bool FromLocal { get; init; }

    /// <summary>Thời gian từ lúc câu gốc vào hàng tới lúc có bản dịch (gồm cả thời gian chờ trong hàng).</summary>
    public double TotalMs { get; init; }

    /// <summary>Số câu dịch chung một lần gọi với câu này (1 = dịch riêng).</summary>
    public int BatchSize { get; init; } = 1;

    /// <summary>Kết quả lần gọi API (dùng chung cho cả nhóm câu; chỉ câu đầu nhóm mang số token để không cộng trùng).</summary>
    public BatchTranslationResult? Api { get; init; }

    /// <summary>Mốc âm thanh của câu (đồng hồ âm thanh, không phải playhead video) — để xuất SRT.</summary>
    public double? AudioStartMs { get; init; }

    /// <inheritdoc cref="AudioStartMs"/>
    public double? AudioEndMs { get; init; }

    /// <summary>Việc 16 (lỗi 3): thế hệ phiên dịch (tăng khi tua / đổi video) để bỏ kết quả cũ.</summary>
    public int Generation { get; init; }
}

/// <summary>Việc 16 (lỗi 1): báo khi một câu buộc phải bỏ qua vì quá hạn chờ, để app ghi log rõ ràng (không bỏ âm thầm).</summary>
public sealed record TranslationDroppedEventArgs(int SegmentIndex, double WaitMs, string Reason);

/// <summary>Cấu hình hàng dịch. Mặc định theo việc 07.</summary>
public sealed record TranslationQueueOptions
{
    /// <summary>Gộp tối đa bấy nhiêu câu đang chờ vào một lần gọi.</summary>
    public int MaxBatch { get; init; } = 3;

    /// <summary>Việc 16 (lỗi 1): khi hàng bị dồn (>5 giây) và tắt bỏ câu sớm, cho phép gộp nhiều hơn để đuổi kịp.</summary>
    public int BacklogMaxBatch { get; init; } = 6;

    /// <summary>Số lần gọi cùng lúc.</summary>
    public int MaxInFlight { get; init; } = 2;

    /// <summary>Tối đa bấy nhiêu lần gọi trong mỗi <see cref="RateWindow"/> (khóa miễn phí: 15 / phút; để dư 1).</summary>
    public int MaxRequestsPerWindow { get; init; } = 14;

    public TimeSpan RateWindow { get; init; } = TimeSpan.FromMinutes(1);

    /// <summary>Câu chờ quá lâu thì bỏ, vì phụ đề đã trôi qua (khi <see cref="DropOnMaxWait"/> = true).</summary>
    public int MaxWaitMs { get; init; } = 15_000;

    /// <summary>
    /// Việc 16 (lỗi 1): true = hành vi cũ 30/11 (bỏ câu sau <see cref="MaxWaitMs"/>);
    /// false = không vứt câu sớm, gộp câu lớn hơn (<see cref="BacklogMaxBatch"/>) để dịch chậm hơn thay vì dừng;
    /// chỉ bỏ ở trần an toàn <see cref="HardMaxWaitMs"/> (0 = không bao giờ bỏ) và luôn ghi log.
    /// </summary>
    public bool DropOnMaxWait { get; init; } = true;

    /// <summary>Trần an toàn tối đa (ms) khi <see cref="DropOnMaxWait"/> = false, tránh treo vô hạn nếu mạng chết hẳn.</summary>
    public int HardMaxWaitMs { get; init; } = 120_000;
}

/// <summary>
/// Hàng dịch chạy riêng sau bước nhận dạng: chữ gốc hiện ngay, bản dịch đến sau, không làm chậm chữ gốc.
/// Việc 07: khi có từ 2 câu chờ, gộp 2–3 câu vào một lần gọi (Gemini trả từng câu theo số), để không vượt
/// giới hạn 15 yêu cầu / phút của khóa miễn phí; giữ nhịp tối đa <see cref="TranslationQueueOptions.MaxRequestsPerWindow"/>.
/// Mỗi lần gọi kèm tối đa <see cref="ContextSize"/> câu gốc trước câu đầu nhóm làm ngữ cảnh.
/// Nhiệm vụ 04B: khử trùng câu đang chờ (câu giống hệt dùng chung một kết quả), tái dùng bản dịch sớm
/// khi chữ chốt không đổi và ngữ cảnh khớp, và đi qua <see cref="TranslationRateLimiter"/> chung với
/// dịch sớm để tổng request không vượt giới hạn.
/// </summary>
public sealed class TranslationQueue : IAsyncDisposable
{
    public const int ContextSize = 3;

    private sealed record Job(int Index, string Text, string Language, long Enqueued, IReadOnlyList<string> Context, string Key,
        double? AudioStartMs, double? AudioEndMs, int Generation);

    /// <summary>Câu trùng chữ với một câu đang chờ / đang dịch: không gửi API riêng, chờ kết quả của câu đầu.</summary>
    private sealed record AliasJob(int Index, string Text, string Language, long Enqueued, double? AudioStartMs, double? AudioEndMs, int Generation);

    private readonly ITranslator? _translator;
    private SubtitleMemory? _memory;
    private int _activeGeneration;
    private readonly SharedTranslationMemory? _shared;
    private readonly DraftReuseStore? _drafts;
    private readonly TranslationRateLimiter _rateLimiter;
    private readonly bool _ownsLimiter;
    /// <summary>
    /// GPT review: rate-limit 14 req/phút chỉ áp cho API trả phí. Translator đi qua model trên máy
    /// (<see cref="ILocalBackedTranslator"/>) tự kiểm soát tài nguyên local — queue không giới hạn chung.
    /// </summary>
    private readonly bool _limitApi;
    private readonly string _engine;
    private readonly TranslationQueueOptions _options;
    private readonly Channel<Job> _jobs = Channel.CreateUnbounded<Job>(new() { SingleReader = true });
    /// <summary>Hàng trong: câu đã qua bộ nhớ, thật sự cần gọi translator.</summary>
    private readonly Channel<Job> _apiJobs = Channel.CreateUnbounded<Job>(new() { SingleReader = true, SingleWriter = true });
    private const string TargetLanguage = "vi";
    private readonly Queue<string> _recent = new();
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _worker;

    // Khử trùng: khóa = chữ gốc đã chuẩn hóa. Chỉ luồng ghi/đọc dưới _dedupeLock.
    private readonly object _dedupeLock = new();
    private readonly HashSet<string> _openKeys = new();
    private readonly Dictionary<string, List<AliasJob>> _aliases = new();

    // Việc 16 (lỗi 1): theo dõi các câu đang chờ / đang gọi API để đo độ trễ hiện tại ("đang chậm N giây").
    private readonly object _lagLock = new();
    private readonly Dictionary<int, long> _pendingApiEnqueued = new();
    private int _droppedCount;

    /// <summary>Số câu bị bỏ qua do vượt ngưỡng chờ tối đa (thread-safe).</summary>
    public int DroppedCount => Volatile.Read(ref _droppedCount);

    /// <summary>Số câu đang chờ / đang gọi API dịch (không gồm câu đã xong từ bộ nhớ).</summary>
    public int PendingCount { get { lock (_lagLock) return _pendingApiEnqueued.Count; } }

    /// <summary>Độ trễ (ms) của câu chờ lâu nhất trong hàng API; 0 nếu hàng rỗng.</summary>
    public double CurrentLagMs
    {
        get
        {
            long oldest = 0;
            lock (_lagLock)
            {
                foreach (long ts in _pendingApiEnqueued.Values)
                    if (oldest == 0 || ts < oldest) oldest = ts;
            }
            return oldest == 0 ? 0 : Stopwatch.GetElapsedTime(oldest).TotalMilliseconds;
        }
    }

    private int EffectiveDropMs => _options.DropOnMaxWait ? _options.MaxWaitMs : _options.HardMaxWaitMs;

    private void TrackPending(Job job)
    {
        lock (_lagLock) _pendingApiEnqueued[job.Index] = job.Enqueued;
    }

    private void UntrackPending(int index)
    {
        lock (_lagLock) _pendingApiEnqueued.Remove(index);
    }

    private void DropJob(Job job, string reason)
    {
        double age = AgeMs(job);
        Interlocked.Increment(ref _droppedCount);
        try { JobDropped?.Invoke(this, new TranslationDroppedEventArgs(job.Index, age, reason)); }
        catch (Exception) { }
        Report(job, null, reason, false, null, 1);
    }

    /// <param name="translator">null = không có khóa: chỉ lưu chữ gốc vào bộ nhớ, vẫn tra bản dịch đã lưu.</param>
    /// <param name="rateLimiter">Bộ giới hạn request dùng chung (với dịch sớm). null = tự tạo theo <paramref name="options"/>.</param>
    /// <param name="shared">Bộ nhớ dịch dùng chung giữa các video (có thể null).</param>
    /// <param name="drafts">Bản dịch sớm của phiên, để tái dùng khi chữ chốt không đổi (có thể null).</param>
    public TranslationQueue(ITranslator? translator, SubtitleMemory? memory, string engine, TranslationQueueOptions? options = null,
        TranslationRateLimiter? rateLimiter = null, SharedTranslationMemory? shared = null, DraftReuseStore? drafts = null)
    {
        _translator = translator;
        _memory = memory;
        _shared = shared;
        _drafts = drafts;
        _engine = engine;
        _options = options ?? new TranslationQueueOptions();
        _ownsLimiter = rateLimiter is null;
        _rateLimiter = rateLimiter ?? new TranslationRateLimiter(_options.MaxInFlight, _options.MaxRequestsPerWindow, _options.RateWindow);
        _limitApi = translator is not null && translator is not ILocalBackedTranslator;
        _worker = Task.Run(RouteAsync);
        _dispatcher = Task.Run(DispatchAsync);
    }

    private readonly Task _dispatcher;

    public event EventHandler<TranslationEventArgs>? TranslationReady;

    /// <summary>Việc 16 (lỗi 1): báo ra ngoài khi buộc phải bỏ câu vì chờ quá lâu, để ghi log rõ ràng.</summary>
    public event EventHandler<TranslationDroppedEventArgs>? JobDropped;

    /// <summary>Việc 16 (lỗi 3): khi tua hoặc đổi video, xóa sạch hàng đợi cũ, ngữ cảnh cũ và bộ khử trùng ngay lập tức.</summary>
    public void ResetForSeek(int newGeneration)
    {
        Volatile.Write(ref _activeGeneration, newGeneration);
        lock (_recent) _recent.Clear();
        lock (_dedupeLock)
        {
            _openKeys.Clear();
            _aliases.Clear();
        }
        lock (_lagLock) _pendingApiEnqueued.Clear();
    }

    /// <summary>Việc 16 (lỗi 3): đổi bộ nhớ sang video mới mà không dừng pipeline hay nạp lại model.</summary>
    public void SetMemory(SubtitleMemory? memory) => Volatile.Write(ref _memory, memory);

    /// <summary>Gọi từ một luồng duy nhất (luồng sự kiện chữ chính thức).</summary>
    /// <param name="audioStartMs">/ <paramref name="audioEndMs"/>: mốc trên đồng hồ âm thanh (không phải playhead video).</param>
    public void Enqueue(int segmentIndex, string original, string language,
        double? audioStartMs = null, double? audioEndMs = null, int? generation = null)
    {
        if (string.IsNullOrWhiteSpace(original)) return;
        int gen = generation ?? Volatile.Read(ref _activeGeneration);
        string[] context;
        lock (_recent)
        {
            context = _recent.ToArray();
            _recent.Enqueue(original);
            while (_recent.Count > ContextSize) _recent.Dequeue();
        }

        string norm = SubtitleMemory.Normalize(original);
        // GPT review: khóa khử trùng = chữ chuẩn hóa + CHỮ KÝ QUAN TRỌNG — "1.5 kg" và "15 kg"
        // chuẩn hóa giống nhau ("15kg") nhưng nghĩa khác, không được gộp dùng chung bản dịch.
        string key = norm.Length == 0 ? "" : norm + "\u001f" + SharedTranslationMemory.CriticalSignature(original);
        var job = new Job(segmentIndex, original, language, Stopwatch.GetTimestamp(), context, key, audioStartMs, audioEndMs, gen);
        lock (_dedupeLock)
        {
            if (key.Length > 0 && _openKeys.Contains(key))
            {
                // Câu giống hệt đang chờ / đang dịch: gắn vào làm "anh em", xong thì dùng chung kết quả.
                if (!_aliases.TryGetValue(key, out var list)) _aliases[key] = list = new List<AliasJob>();
                list.Add(new AliasJob(segmentIndex, original, language, job.Enqueued, audioStartMs, audioEndMs, gen));
                return;
            }
            if (key.Length > 0) _openKeys.Add(key);
        }
        _jobs.Writer.TryWrite(job);
    }

    private double AgeMs(Job job) => Stopwatch.GetElapsedTime(job.Enqueued).TotalMilliseconds;

    /// <summary>
    /// Tầng 1 — định tuyến: đọc mọi câu mới, tra bộ nhớ / bộ nhớ chung / dịch sớm NGAY và báo kết quả
    /// tức thì, KHÔNG chờ slot API. Câu thật sự cần translator thì đẩy sang <see cref="_apiJobs"/>.
    /// Nhờ vậy cache hit luôn nhanh kể cả khi toàn bộ slot API đang bận (GPT review 04B vòng 3).
    /// </summary>
    private async Task RouteAsync()
    {
        try
        {
            await foreach (var job in _jobs.Reader.ReadAllAsync(_cts.Token))
            {
                if (job.Generation != Volatile.Read(ref _activeGeneration)) { UntrackPending(job.Index); continue; }
                var mem = Volatile.Read(ref _memory);
                if (mem?.Lookup(job.Text) is { } saved) { Report(job, saved, null, true, null, 1, via: "bo-nho"); continue; }
                if (_shared?.TryReuse(job.Text, job.Language) is { } sharedVi) { Report(job, sharedVi, null, true, null, 1, via: "bo-nho-chung"); continue; }
                if (_drafts?.TryGet(job.Text, job.Context) is { } draftVi) { Report(job, draftVi, null, true, null, 1, via: "nhap"); continue; }
                if (_translator is null) { Report(job, null, null, false, null, 1); continue; }
                int dropMs = EffectiveDropMs;
                if (dropMs > 0 && AgeMs(job) > dropMs) { DropJob(job, $"Bỏ qua: câu chờ quá lâu ({AgeMs(job) / 1000:F0} s)."); continue; }
                TrackPending(job);
                _apiJobs.Writer.TryWrite(job);
            }
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            _apiJobs.Writer.TryComplete();
        }
    }

    /// <summary>
    /// Tầng 2 — phát: gom <see cref="_apiJobs"/> thành batch, chờ slot rồi gọi translator.
    /// Rate-limit 14 req/phút chỉ bọc phần gọi API thật (<see cref="_limitApi"/>); translator
    /// chạy model trên máy tự giới hạn tài nguyên riêng, không chiếm suất Gemini.
    /// </summary>
    private async Task DispatchAsync()
    {
        using var slots = new SemaphoreSlim(_options.MaxInFlight);
        var running = new List<Task>();
        try
        {
            while (await _apiJobs.Reader.WaitToReadAsync(_cts.Token))
            {
                var batch = new List<Job>();
                int dropMs = EffectiveDropMs;
                int batchLimit = _options.MaxBatch;
                while (batch.Count < batchLimit && _apiJobs.Reader.TryRead(out var job))
                {
                    if (job.Generation != Volatile.Read(ref _activeGeneration)) { UntrackPending(job.Index); continue; }
                    double age = AgeMs(job);
                    if (dropMs > 0 && age > dropMs) { DropJob(job, $"Bỏ qua: câu chờ quá lâu ({age / 1000:F0} s)."); continue; }
                    // Việc 16 (lỗi 1): khi đang chậm (≥5 giây) và tắt bỏ câu sớm, gộp nhiều câu hơn để đuổi kịp.
                    if (!_options.DropOnMaxWait && age >= 5_000 && _options.BacklogMaxBatch > batchLimit)
                        batchLimit = _options.BacklogMaxBatch;
                    batch.Add(job);
                }
                if (batch.Count == 0) continue;

                await slots.WaitAsync(_cts.Token);
                running.RemoveAll(t => t.IsCompleted);
                running.Add(Task.Run(async () =>
                {
                    try { await TranslateBatchAsync(batch); }
                    catch (OperationCanceledException) { }
                    finally { slots.Release(); }
                }));
            }
        }
        catch (OperationCanceledException)
        {
        }
        await Task.WhenAll(running);
    }

    /// <summary>
    /// Founder 30/11: lỗi TẠM (mất mạng, hết giờ chờ, máy chủ 5xx, giới hạn theo phút, shop trả lỗi
    /// xác-thực-lai) trước đây làm mất câu đó vĩnh viễn — log thật có 13 câu "loi". Giờ thử lại tối đa
    /// <see cref="MaxApiAttempts"/> lần khi câu còn tươi; lỗi khóa / 4xx vẫn báo ngay như cũ.
    /// </summary>
    private const int MaxApiAttempts = 3;

    /// <summary>Lỗi đáng thử lại: mạng / hết giờ / 5xx / 429 theo phút / shop auth tạm. Không gồm lỗi khóa, 4xx, quota ngày.</summary>
    private static bool IsTransient(Exception ex) => ex switch
    {
        HttpRequestException or TaskCanceledException or TimeoutException => true,
        GeminiException { TransientShopAuth: true } => true,
        GeminiException g => g.Status is null
            || g.Status >= HttpStatusCode.InternalServerError
            || (g.Status == HttpStatusCode.TooManyRequests
                && !AutoGeminiTranslator.IsDailyQuota(g)
                && !GeminiErrors.IsOutOfMoney(g)),
        _ => false,
    };

    private async Task<BatchTranslationResult> CallApiAsync(BatchTranslationRequest request)
    {
        if (_limitApi)
        {
            using (await _rateLimiter.AcquireAsync(_cts.Token))
                return await _translator!.TranslateBatchAsync(request, _cts.Token);
        }
        return await _translator!.TranslateBatchAsync(request, _cts.Token);
    }

    private async Task TranslateBatchAsync(List<Job> batch)
    {
        var request = new BatchTranslationRequest(batch.Select(j => j.Text).ToList(), batch[0].Context, batch[0].Language);
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                var result = await CallApiAsync(request);
                for (int i = 0; i < batch.Count; i++)
                {
                    string vi = result.Texts[i];
                    Report(batch[i], string.IsNullOrWhiteSpace(vi) ? null : vi, null, false, i == 0 ? result : null, batch.Count);
                }
                return;
            }
            catch (OperationCanceledException) when (_cts.IsCancellationRequested)
            {
                throw;
            }
            catch (BatchParseException) when (batch.Count > 1)
            {
                // Hiếm: Gemini không trả đúng từng câu đánh số. Dịch lại từng câu riêng (tốn thêm lượt, nhưng không mất câu).
                int dropMs = EffectiveDropMs;
                foreach (var job in batch)
                {
                    if (dropMs > 0 && AgeMs(job) > dropMs) { DropJob(job, $"Bỏ qua: câu chờ quá lâu ({AgeMs(job) / 1000:F0} s)."); continue; }
                    try
                    {
                        var r = await CallApiAsync(new BatchTranslationRequest([job.Text], job.Context, job.Language));
                        Report(job, string.IsNullOrWhiteSpace(r.Texts[0]) ? null : r.Texts[0], null, false, r, 1);
                    }
                    catch (OperationCanceledException) when (_cts.IsCancellationRequested) { throw; }
                    catch (Exception ex) { Report(job, null, GeminiErrors.Explain(ex), false, null, 1); }
                }
                return;
            }
            catch (Exception ex) when (attempt < MaxApiAttempts && IsTransient(ex)
                && (EffectiveDropMs <= 0 || batch.Any(j => AgeMs(j) < EffectiveDropMs)))
            {
                // Câu còn tươi → chờ một nhịp rồi thử lại (không tốn thêm suất nếu hết giờ thì rơi xuống báo lỗi).
                await Task.Delay(700 * attempt, _cts.Token);
            }
            catch (Exception ex)
            {
                string error = GeminiErrors.Explain(ex);
                bool keyProblem = GeminiErrors.ShouldSuggestShop(ex);
                foreach (var job in batch) Report(job, null, error, false, null, batch.Count, keyProblem);
                return;
            }
        }
    }

    private void Report(Job job, string? vi, string? error, bool fromMemory, BatchTranslationResult? api, int batchSize,
        bool keyProblem = false, string? via = null)
    {
        UntrackPending(job.Index);
        if (job.Generation != Volatile.Read(ref _activeGeneration)) return;
        double total = AgeMs(job);
        var mem = Volatile.Read(ref _memory);
        // Nhiệm vụ 04B: ghi đủ ngôn ngữ nguồn/đích, video, mốc âm thanh — để xuất SRT và bộ nhớ chung dùng được.
        var entry = new SubtitleEntry(DateTimeOffset.Now, job.Language, _engine, job.Text, vi, api?.Model)
        {
            TargetLanguage = TargetLanguage,
            Video = mem?.Title,
            AudioStartMs = job.AudioStartMs,
            AudioEndMs = job.AudioEndMs,
        };
        mem?.Add(entry);
        // GPT review: bản dịch model trên máy CHƯA kiểm chứng — chỉ cache phiên/video (_memory),
        // không đưa vào bộ nhớ dịch chung như bản "API đã xác nhận" (fromApi = false).
        bool fromLocal = api?.Model?.EndsWith("(local)", StringComparison.Ordinal) == true;
        _shared?.Consider(entry, job.Language, via is null && !fromLocal);
        TranslationReady?.Invoke(this, new TranslationEventArgs
        {
            SegmentIndex = job.Index,
            Original = job.Text,
            Vietnamese = vi,
            FromMemory = fromMemory || via is not null,
            Via = via,
            FromLocal = fromLocal,
            Error = error,
            KeyProblem = keyProblem,
            TotalMs = total,
            BatchSize = batchSize,
            Api = api,
            AudioStartMs = job.AudioStartMs,
            AudioEndMs = job.AudioEndMs,
            Generation = job.Generation,
        });
        ReportAliases(job.Key, vi);
    }

    /// <summary>
    /// Câu trùng chữ đang chờ: báo kết quả của câu đầu cho từng "anh em" (không gọi API).
    /// GPT review 04B: VẪN ghi bộ nhớ cho từng lần xuất hiện — câu lặp có chủ đích không bị mất
    /// (mỗi alias một dòng JSONL với mốc âm thanh riêng, khóa tra cứu vẫn gộp chung).
    /// </summary>
    private void ReportAliases(string key, string? vi)
    {
        if (key.Length == 0) return;
        List<AliasJob>? aliases;
        lock (_dedupeLock)
        {
            _openKeys.Remove(key);
            if (!_aliases.Remove(key, out aliases) || aliases.Count == 0) return;
        }
        int activeGen = Volatile.Read(ref _activeGeneration);
        var mem = Volatile.Read(ref _memory);
        foreach (var a in aliases)
        {
            if (a.Generation != activeGen) continue;
            if (vi is not null)
            {
                mem?.Add(new SubtitleEntry(DateTimeOffset.Now, a.Language, _engine, a.Text, vi, null)
                {
                    TargetLanguage = TargetLanguage,
                    Video = mem.Title,
                    AudioStartMs = a.AudioStartMs,
                    AudioEndMs = a.AudioEndMs,
                });
            }
            double total = Stopwatch.GetElapsedTime(a.Enqueued).TotalMilliseconds;
            TranslationReady?.Invoke(this, new TranslationEventArgs
            {
                SegmentIndex = a.Index,
                Original = a.Text,
                Vietnamese = vi,
                FromMemory = true,
                Via = "trung",
                TotalMs = total,
                BatchSize = 1,
                AudioStartMs = a.AudioStartMs,
                AudioEndMs = a.AudioEndMs,
                Generation = a.Generation,
            });
        }
    }

    /// <summary>Chờ dịch nốt các câu trong hàng (tối đa 5 giây) rồi dừng.</summary>
    public async ValueTask DisposeAsync()
    {
        _jobs.Writer.TryComplete();
        // Router xả nốt hàng ngoài → tự complete _apiJobs → dispatcher xả nốt rồi thoát.
        if (await Task.WhenAny(_worker, Task.Delay(2000)) != _worker) _cts.Cancel();
        try { await _worker; } catch (OperationCanceledException) { }
        if (await Task.WhenAny(_dispatcher, Task.Delay(5000)) != _dispatcher) _cts.Cancel();
        try { await _dispatcher; } catch (OperationCanceledException) { }
        if (_ownsLimiter) _rateLimiter.Dispose();
        _cts.Dispose();
    }
}
