using Subio.Core.Translation;

namespace Subio.Tests;

/// <summary>Nhiệm vụ 04B: rate-limit chung, tái dùng bản dịch sớm, bộ nhớ dịch chung, xuất SRT, khử trùng.</summary>
public class Viec04bTests
{
    private static string TempDir() => Path.Combine(Path.GetTempPath(), "subio-04b-" + Guid.NewGuid().ToString("N"));

    private sealed class FakeTranslator : ITranslator
    {
        public int Calls;
        public Task<TranslationResult> TranslateAsync(TranslationRequest request, CancellationToken ct) => throw new NotSupportedException();
        public Task<BatchTranslationResult> TranslateBatchAsync(BatchTranslationRequest request, CancellationToken ct)
        {
            Interlocked.Increment(ref Calls);
            var texts = request.Texts.Select(t => "VI:" + t).ToList();
            return Task.FromResult(new BatchTranslationResult(texts, 10, 5, 0, 1, "fake"));
        }
    }

    // ---------- TranslationRateLimiter ----------

    [Fact]
    public async Task RateLimiter_WindowThrottlesAndSlotBlocks()
    {
        using var limiter = new TranslationRateLimiter(maxInFlight: 1, maxRequestsPerWindow: 2, window: TimeSpan.FromMilliseconds(250));
        var sw = System.Diagnostics.Stopwatch.StartNew();
        using (await limiter.AcquireAsync()) { }
        using (await limiter.AcquireAsync()) { }
        // Cửa sổ đã đủ 2: lần 3 phải chờ tới khi lượt cũ hết hạn.
        using (await limiter.AcquireAsync()) { }
        Assert.True(sw.Elapsed >= TimeSpan.FromMilliseconds(200), $"chỉ chờ {sw.ElapsedMilliseconds} ms");
        Assert.InRange(limiter.SentInWindow, 1, 2); // lượt cũ đã hết hạn cửa sổ
    }

    // ---------- DraftReuseStore ----------

    [Fact]
    public void DraftStore_ReuseOnlyWithSameContext()
    {
        var d = new DraftReuseStore();
        d.Store("Hello there", "Xin chào", ["prev1", "prev2"]);
        Assert.Equal("Xin chào", d.TryGet("Hello there", ["prev1", "prev2"]));
        Assert.Equal("Xin chào", d.TryGet("Hello, there!", ["prev1", "prev2"])); // chuẩn hóa bỏ dấu câu
        Assert.Null(d.TryGet("Hello there", ["khac"]));       // ngữ cảnh khác → không tái dùng
        Assert.Null(d.TryGet("Goodbye", ["prev1", "prev2"])); // chữ khác → không tái dùng
    }

    // ---------- SharedTranslationMemory ----------

    [Fact]
    public void SharedMemory_ExactReuse_Persists_AndCounts()
    {
        string dir = TempDir();
        try
        {
            using (var m = SharedTranslationMemory.Open(dir))
            {
                m.Consider(new SubtitleEntry(DateTimeOffset.Now, "en", "s", "Hello world", "Xin chào", "m"), "en", fromApi: true);
                Assert.Equal("Xin chào", m.TryReuse("Hello world", "en"));
                Assert.Equal(1, m.HitsExact);
                Assert.True(m.EstimatedTokensSaved > 0);
            }
            using var again = SharedTranslationMemory.Open(dir);
            Assert.Equal("Xin chào", again.TryReuse("hello WORLD", "en")); // chuẩn hóa không phân biệt hoa thường
            Assert.Equal(1, again.Count);
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Fact]
    public void SharedMemory_OnlyStoresConfirmedApiResults()
    {
        string dir = TempDir();
        try
        {
            using var m = SharedTranslationMemory.Open(dir);
            m.Consider(new SubtitleEntry(DateTimeOffset.Now, "en", "s", "Draft only", "Bản nháp", "m"), "en", fromApi: false);
            m.Consider(new SubtitleEntry(DateTimeOffset.Now, "en", "s", "Error line", null, null), "en", fromApi: true);
            Assert.Equal(0, m.Count);
            Assert.Null(m.TryReuse("Draft only", "en"));
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Fact]
    public void SharedMemory_NearMatchRequiresSameCriticalSignature()
    {
        string dir = TempDir();
        try
        {
            using var m = SharedTranslationMemory.Open(dir);
            // Hai câu giống ~97,5% chỉ khác số → chữ ký khác: KHÔNG tự dùng, chỉ đếm gợi ý.
            m.Consider(new SubtitleEntry(DateTimeOffset.Now, "en", "s", "the final answer is version 2 of the big plan", "Đáp án là phiên bản 2", "m"), "en", fromApi: true);
            Assert.Null(m.TryReuse("the final answer is version 3 of the big plan", "en"));
            Assert.Equal(1, m.NearMisses);
            // Cùng chữ ký (cùng số) + giống ≥ 97% → tự dùng.
            m.Consider(new SubtitleEntry(DateTimeOffset.Now, "en", "s", "this sentence is quite long number 7 here", "Câu này khá dài số 7 ở đây", "m"), "en", fromApi: true);
            Assert.Equal("Câu này khá dài số 7 ở đây", m.TryReuse("this sentence is quite long number 7 herf", "en"));
            Assert.Equal(1, m.HitsNear);
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Fact]
    public void SharedMemory_CriticalSignature_DetectsNegationAndNumbers()
    {
        Assert.NotEqual(SharedTranslationMemory.CriticalSignature("I do NOT like it"),
                        SharedTranslationMemory.CriticalSignature("I like it"));
        Assert.NotEqual(SharedTranslationMemory.CriticalSignature("có 3 người"),
                        SharedTranslationMemory.CriticalSignature("có 5 người"));
        Assert.Equal(SharedTranslationMemory.CriticalSignature("I like it"),
                     SharedTranslationMemory.CriticalSignature("I really like it")); // không số/phủ định → cùng chữ ký
    }

    // ---------- SubtitleEntry tương thích ngược ----------

    [Fact]
    public void SubtitleEntry_OldJsonLine_StillLoads()
    {
        // Dòng JSONL kiểu cũ (trước 04B): không có targetLanguage/video/audioStartMs.
        const string old = """{"at":"2026-11-20T10:00:00+07:00","language":"ja","engine":"SenseVoice","original":"こんにちは","vietnamese":"Xin chào","model":"m"}""";
        var e = System.Text.Json.JsonSerializer.Deserialize<SubtitleEntry>(old,
            new System.Text.Json.JsonSerializerOptions { PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase });
        Assert.NotNull(e);
        Assert.Equal("こんにちは", e!.Original);
        Assert.Null(e.TargetLanguage);
        Assert.Null(e.AudioStartMs);
    }

    [Fact]
    public void SubtitleEntry_NewFields_RoundTrip()
    {
        var e = new SubtitleEntry(DateTimeOffset.Now, "en", "s", "Hi", "Chào", "m")
        {
            TargetLanguage = "vi", Video = "chrome | Test", AudioStartMs = 1234.5, AudioEndMs = 2500,
        };
        string json = System.Text.Json.JsonSerializer.Serialize(e,
            new System.Text.Json.JsonSerializerOptions { PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase });
        var back = System.Text.Json.JsonSerializer.Deserialize<SubtitleEntry>(json,
            new System.Text.Json.JsonSerializerOptions { PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase });
        Assert.Equal(1234.5, back!.AudioStartMs);
        Assert.Equal("chrome | Test", back.Video);
        Assert.Equal("vi", back.TargetLanguage);
    }

    // ---------- SubtitleFileExporter ----------

    [Fact]
    public void Srt_FormatsAndSkipsInvalid()
    {
        var srt = SubtitleFileExporter.BuildSrt(
        [
            new TimedSubtitle(65_000, 66_500, "a", "Xin chào"),
            new TimedSubtitle(0, 0, "bad", "Không có thời lượng"),
            new TimedSubtitle(1000, 2000, "b", ""), // thiếu bản dịch
            new TimedSubtitle(1000, 2000, "c", "Thứ hai"),
        ]);
        Assert.Contains("00:01:05,000 --> 00:01:06,500", srt);
        Assert.Contains("00:00:01,000 --> 00:00:02,000", srt);
        Assert.Equal(2, srt.Split("-->").Length - 1); // chỉ 2 câu hợp lệ được xuất
        // Sắp xếp theo thời gian: câu ở 1 s đứng trước câu ở 65 s.
        Assert.True(srt.IndexOf("Thứ hai", StringComparison.Ordinal) < srt.IndexOf("Xin chào", StringComparison.Ordinal));

        string dir = TempDir();
        Directory.CreateDirectory(dir);
        try
        {
            string mem = Path.Combine(dir, "v.jsonl");
            File.WriteAllText(mem, "");
            string srtPath = SubtitleFileExporter.WriteBoth(mem,
                [new TimedSubtitle(0, 1000, "a", "Một"), new TimedSubtitle(2000, 3000, "b", "Hai")]);
            Assert.True(File.Exists(srtPath));
            Assert.True(File.Exists(Path.ChangeExtension(mem, ".vtt")));
            Assert.StartsWith("WEBVTT", File.ReadAllText(Path.ChangeExtension(mem, ".vtt")));
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    // ---------- GPT review 04B: hồi quy ----------

    [Fact]
    public void SharedMemory_ExactMatch_StillRequiresSignature_1_5_vs_15kg()
    {
        // Normalize xóa dấu câu → "1.5 kg" và "15 kg" cùng key "15kg": exact match
        // KHÔNG được trả bản dịch của câu kia (số khác nghĩa).
        string dir = TempDir();
        try
        {
            using var m = SharedTranslationMemory.Open(dir);
            m.Consider(new SubtitleEntry(DateTimeOffset.Now, "en", "s", "it weighs 1.5 kg total", "Nó nặng 1,5 kg", "m"), "en", fromApi: true);
            Assert.Null(m.TryReuse("it weighs 15 kg total", "en")); // cùng key chuẩn hóa, chữ ký khác
            Assert.Equal("Nó nặng 1,5 kg", m.TryReuse("it weighs 1.5 kg total", "en")); // đúng chữ ký vẫn trúng
            Assert.Equal(1, m.NearMisses);
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Fact]
    public void SubtitleMemory_Lookup_1_5_vs_15kg_DoesNotCrossReuse()
    {
        string dir = TempDir();
        try
        {
            using var mem = SubtitleMemory.Open("t", dir);
            mem.Add(new SubtitleEntry(DateTimeOffset.Now, "en", "s", "it weighs 1.5 kg total", "Nó nặng 1,5 kg", "m"));
            Assert.Null(mem.Lookup("it weighs 15 kg total"));
            Assert.Equal("Nó nặng 1,5 kg", mem.Lookup("it weighs 1.5 kg total"));
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Fact]
    public async Task Queue_Duplicate_StillRecordsEveryOccurrence()
    {
        // GPT review: khử trùng request nhưng KHÔNG mất câu lặp — mỗi lần xuất hiện một dòng bộ nhớ.
        string dir = TempDir();
        try
        {
            using var mem = SubtitleMemory.Open("t", dir);
            var t = new FakeTranslator();
            await using var q = new TranslationQueue(t, mem, "fake");
            var done = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
            int seen = 0;
            q.TranslationReady += (_, _) => { if (Interlocked.Increment(ref seen) == 2) done.TrySetResult(0); };
            q.Enqueue(0, "Repeated intentional line", "en", audioStartMs: 100, audioEndMs: 900);
            q.Enqueue(1, "Repeated intentional line", "en", audioStartMs: 5000, audioEndMs: 5800);
            await done.Task.WaitAsync(TimeSpan.FromSeconds(10));
            Assert.Equal(1, t.Calls);
            mem.Dispose(); // đóng writer trước khi đọc file (tránh lock)
            // Cả hai lần xuất hiện đều được ghi JSONL (mỗi alias một dòng, kèm mốc âm thanh riêng).
            var lines = File.ReadAllLines(mem.FilePath).Where(l => l.Trim().Length > 0).ToList();
            Assert.Equal(2, lines.Count);
            Assert.Contains("\"audioStartMs\":100", lines[0].Replace(" ", ""));
            Assert.Contains("\"audioStartMs\":5000", lines[1].Replace(" ", ""));
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Fact]
    public void Srt_SessionStamp_DoesNotOverwritePreviousSession()
    {
        // GPT review: phiên xem một phần không ghi đè SRT của phiên trước.
        string dir = TempDir();
        Directory.CreateDirectory(dir);
        try
        {
            string mem = Path.Combine(dir, "v.jsonl");
            File.WriteAllText(mem, "");
            var full = new[] { new TimedSubtitle(0, 1000, "a", "Mot"), new TimedSubtitle(2000, 3000, "b", "Hai") };
            string first = SubtitleFileExporter.WriteBoth(mem, full, "20261129-180000");
            Assert.EndsWith("v-20261129-180000.srt", first);
            // Phiên hai chỉ có 1 câu → vẫn ghi file RIÊNG, không đụng file phiên một.
            var part = new[] { new TimedSubtitle(9000, 10000, "c", "Ba") };
            string second = SubtitleFileExporter.WriteBoth(mem, part, "20261129-190000");
            Assert.NotEqual(first, second);
            Assert.Contains("Ba", File.ReadAllText(second));
            Assert.DoesNotContain("Ba", File.ReadAllText(first)); // file cũ nguyên vẹn
            Assert.True(File.Exists(first));
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    // ---------- TranslationQueue: khử trùng + tái dùng draft ----------

    [Fact]
    public async Task Queue_DuplicateInFlight_SharesOneApiCall()
    {
        string dir = TempDir();
        try
        {
            using var mem = SubtitleMemory.Open("t", dir);
            var t = new FakeTranslator();
            await using var q = new TranslationQueue(t, mem, "fake");
            var done = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
            int seen = 0;
            q.TranslationReady += (_, _) => { if (Interlocked.Increment(ref seen) == 2) done.TrySetResult(0); };
            q.Enqueue(0, "Same sentence here", "en");
            q.Enqueue(1, "Same sentence here", "en"); // trùng đang chờ → dùng chung kết quả
            await done.Task.WaitAsync(TimeSpan.FromSeconds(10));
            Assert.Equal(1, t.Calls);
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Fact]
    public async Task Queue_ReusesEarlyDraft_WhenFinalMatches()
    {
        string dir = TempDir();
        try
        {
            using var mem = SubtitleMemory.Open("t", dir);
            var t = new FakeTranslator();
            var drafts = new DraftReuseStore();
            drafts.Store("Draft text unchanged", "Bản dịch sớm", []);
            await using var q = new TranslationQueue(t, mem, "fake", drafts: drafts);
            var done = new TaskCompletionSource<TranslationEventArgs?>(TaskCreationOptions.RunContinuationsAsynchronously);
            q.TranslationReady += (_, e) => done.TrySetResult(e);
            q.Enqueue(0, "Draft text unchanged", "en");
            var e = await done.Task.WaitAsync(TimeSpan.FromSeconds(10));
            Assert.Equal("Bản dịch sớm", e!.Vietnamese);
            Assert.Equal("nhap", e.Via);
            Assert.Equal(0, t.Calls); // không gọi API
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Fact]
    public async Task Queue_SharedMemory_ReusesAcrossVideos()
    {
        string dir = TempDir();
        try
        {
            using (var shared = SharedTranslationMemory.Open(dir))
                shared.Consider(new SubtitleEntry(DateTimeOffset.Now, "en", "s", "Cross video line", "Câu xuyên video", "m"), "en", fromApi: true);

            using var mem = SubtitleMemory.Open("video khac", dir);
            var t = new FakeTranslator();
            await using var q = new TranslationQueue(t, mem, "fake", shared: SharedTranslationMemory.Open(dir));
            var done = new TaskCompletionSource<TranslationEventArgs?>(TaskCreationOptions.RunContinuationsAsynchronously);
            q.TranslationReady += (_, e) => done.TrySetResult(e);
            q.Enqueue(0, "Cross video line", "en");
            var e = await done.Task.WaitAsync(TimeSpan.FromSeconds(10));
            Assert.Equal("Câu xuyên video", e!.Vietnamese);
            Assert.Equal("bo-nho-chung", e.Via);
            Assert.Equal(0, t.Calls);
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    // ---------- GPT review vòng 3 (commit 217dfea): hồi quy ----------

    /// <summary>Translator giả trả kết quả chậm để giữ request "đang bay" trong lúc test.</summary>
    private sealed class SlowFakeTranslator : ITranslator
    {
        public int Calls;
        public readonly List<List<string>> SentTexts = new();
        public readonly TaskCompletionSource Gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task<TranslationResult> TranslateAsync(TranslationRequest request, CancellationToken ct) => throw new NotSupportedException();
        public async Task<BatchTranslationResult> TranslateBatchAsync(BatchTranslationRequest request, CancellationToken ct)
        {
            Interlocked.Increment(ref Calls);
            lock (SentTexts) SentTexts.Add(request.Texts.ToList());
            await Gate.Task.WaitAsync(ct);
            return new BatchTranslationResult(request.Texts.Select(t => "VI:" + t).ToList(), 1, 1, 0, 1, "fake");
        }
    }

    /// <summary>Engine local giả: bật/tắt khả dụng, hoặc ném lỗi để ép fallback.</summary>
    private sealed class FakeLocalEngine : ILocalEngine, ILocalBackedTranslator
    {
        public bool IsAvailable { get; set; } = true;
        public bool Broken { get; set; }
        public bool Fail;
        public int Calls;
        public Task<TranslationResult> TranslateAsync(TranslationRequest request, CancellationToken ct) => throw new NotSupportedException();
        public Task<BatchTranslationResult> TranslateBatchAsync(BatchTranslationRequest request, CancellationToken ct)
        {
            Interlocked.Increment(ref Calls);
            if (Fail) throw new InvalidOperationException("local hong");
            return Task.FromResult(new BatchTranslationResult(
                request.Texts.Select(t => "LOCAL:" + t).ToList(), 0, 0, 0, 1, "nllb-200-600m(local)"));
        }
    }

    [Fact]
    public void DraftStore_DecimalAndNegation_DoNotCrossReuse()
    {
        // GPT-4 vòng 3: "1.5 kg" vs "15 kg" chuẩn hóa giống nhau — bản nháp không được dùng chéo.
        var d = new DraftReuseStore();
        d.Store("it weighs 1.5 kg", "Nó nặng 1,5 kg", []);
        Assert.Null(d.TryGet("it weighs 15 kg", []));
        Assert.Equal("Nó nặng 1,5 kg", d.TryGet("it weighs 1.5 kg", []));
        d.Store("I do NOT like it", "Tôi không thích", []);
        Assert.Null(d.TryGet("I like it", []));
    }

    [Fact]
    public async Task Queue_Dedupe_DecimalNumbers_AreSeparateRequests()
    {
        // GPT-4 vòng 3: hai câu khác số thập phân KHÔNG được gộp alias — mỗi câu một request.
        string dir = TempDir();
        try
        {
            using var mem = SubtitleMemory.Open("t", dir);
            var t = new SlowFakeTranslator();
            await using var q = new TranslationQueue(t, mem, "fake");
            var done = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
            int seen = 0;
            q.TranslationReady += (_, _) => { if (Interlocked.Increment(ref seen) == 2) done.TrySetResult(0); };
            q.Enqueue(0, "it weighs 1.5 kg", "en");
            q.Enqueue(1, "it weighs 15 kg", "en");
            await Task.Delay(100); // đảm bảo cả hai đã vào hàng khi request đầu còn bay
            t.Gate.SetResult();
            await done.Task.WaitAsync(TimeSpan.FromSeconds(10));
            // Bản cũ gộp alias → request chỉ có 1 câu và câu hai nhận bản dịch của câu một.
            // Đúng: cả hai câu đều được gửi dịch (có thể chung 1 batch request).
            var sent = t.SentTexts.SelectMany(x => x).ToList();
            Assert.Contains("it weighs 1.5 kg", sent);
            Assert.Contains("it weighs 15 kg", sent);
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Fact]
    public async Task Queue_LocalTranslator_DoesNotConsumeApiRateLimit()
    {
        // GPT-1 vòng 3: model trên máy không chịu rate-limit 14 req/phút của Gemini.
        string dir = TempDir();
        try
        {
            using var mem = SubtitleMemory.Open("t", dir);
            var local = new FakeLocalEngine();
            using var limiter = new TranslationRateLimiter(maxInFlight: 3, maxRequestsPerWindow: 1, window: TimeSpan.FromMinutes(10));
            await using var q = new TranslationQueue(local, mem, "fake", rateLimiter: limiter);
            var done = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
            int seen = 0;
            q.TranslationReady += (_, e) => { if (e.Vietnamese is not null && Interlocked.Increment(ref seen) == 2) done.TrySetResult(0); };
            q.Enqueue(0, "local line one", "en");
            q.Enqueue(1, "local line two", "en");
            await done.Task.WaitAsync(TimeSpan.FromSeconds(10)); // cửa sổ 10 phút chỉ cho 1 req — nếu bị limit sẽ treo
            Assert.Equal(0, limiter.SentInWindow); // không request nào đi qua limiter của Gemini
            Assert.True(local.Calls >= 1);
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Fact]
    public async Task Queue_CacheHit_ReturnsWhileAllApiSlotsBusy()
    {
        // GPT-5 vòng 3: cache hit phải trả ngay kể cả khi mọi slot API đang bận.
        string dir = TempDir();
        try
        {
            using var mem = SubtitleMemory.Open("t", dir);
            mem.Add(new SubtitleEntry(DateTimeOffset.Now, "en", "s", "already cached line", "Đã có sẵn", "m"));
            var t = new SlowFakeTranslator();
            await using var q = new TranslationQueue(t, mem, "fake",
                new TranslationQueueOptions { MaxInFlight = 1, MaxBatch = 1 });
            var cached = new TaskCompletionSource<TranslationEventArgs?>(TaskCreationOptions.RunContinuationsAsynchronously);
            q.TranslationReady += (_, e) => { if (e.Original == "already cached line") cached.TrySetResult(e); };
            q.Enqueue(0, "brand new api line", "en"); // chiếm slot API duy nhất, bị chặn trong translator
            // Chờ translator thật sự được gọi (request đang bay) rồi mới enqueue câu cache.
            var sw = System.Diagnostics.Stopwatch.StartNew();
            while (t.Calls == 0 && sw.Elapsed < TimeSpan.FromSeconds(5)) await Task.Delay(10);
            Assert.Equal(1, t.Calls);
            q.Enqueue(1, "already cached line", "en");
            var e = await cached.Task.WaitAsync(TimeSpan.FromSeconds(3)); // slot vẫn bận → bản cũ sẽ timeout
            Assert.Equal("Đã có sẵn", e!.Vietnamese);
            Assert.Equal("bo-nho", e.Via);
            t.Gate.SetResult();
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Fact]
    public async Task Queue_LocalResult_NotStoredAsApiConfirmedInSharedMemory()
    {
        // GPT-3 vòng 3: bản dịch model trên máy CHƯA kiểm chứng — không vào bộ nhớ chung.
        string dir = TempDir();
        try
        {
            using var shared = SharedTranslationMemory.Open(dir);
            using var mem = SubtitleMemory.Open("t", dir);
            var local = new FakeLocalEngine();
            await using var q = new TranslationQueue(local, mem, "fake", shared: shared);
            var done = new TaskCompletionSource<TranslationEventArgs?>(TaskCreationOptions.RunContinuationsAsynchronously);
            q.TranslationReady += (_, e) => done.TrySetResult(e);
            q.Enqueue(0, "may dich cau nay", "en");
            var e = await done.Task.WaitAsync(TimeSpan.FromSeconds(10));
            Assert.True(e!.FromLocal);
            Assert.Equal(0, shared.Count); // không được ghi như bản API đã xác nhận
            Assert.Null(shared.TryReuse("may dich cau nay", "en"));
            // Nhưng cache phiên/video vẫn giữ (dịch một lần trong phiên).
            Assert.NotNull(mem.Lookup("may dich cau nay"));
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Fact]
    public async Task LocalFirstTranslator_LocalOk_NoApi_AndFallbackUsesLimiter()
    {
        // GPT-1+2 vòng 3: local tốt → không gọi API; local hỏng → fallback API có qua limiter.
        var api = new FakeTranslator();
        var limiter = new TranslationRateLimiter(maxInFlight: 3, maxRequestsPerWindow: 14, window: TimeSpan.FromMinutes(1));
        var localOk = new FakeLocalEngine();
        var w1 = new LocalFirstTranslator(localOk, api, limiter);
        var r1 = await w1.TranslateBatchAsync(new BatchTranslationRequest(["xin chao"], [], "en"), CancellationToken.None);
        Assert.Equal("LOCAL:xin chao", r1.Texts[0]);
        Assert.Equal(0, api.Calls);

        var localBad = new FakeLocalEngine { Fail = true };
        var w2 = new LocalFirstTranslator(localBad, api, limiter);
        var r2 = await w2.TranslateBatchAsync(new BatchTranslationRequest(["goodbye"], [], "en"), CancellationToken.None);
        Assert.Equal("VI:goodbye", r2.Texts[0]);
        Assert.Equal(1, api.Calls);
        Assert.Equal(1, w2.ApiFallbacks);
        Assert.True(limiter.SentInWindow >= 1); // fallback API đã chiếm suất Gemini
        limiter.Dispose();
    }
}
