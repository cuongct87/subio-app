using System.Collections.Concurrent;
using System.Net;
using Subio.Core.Translation;

namespace Subio.Tests;

/// <summary>Việc 07: gộp câu, tự chọn model, lỗi dễ hiểu, giữ nhịp 15 yêu cầu / phút.</summary>
public class HoanThienTests
{
    // ---------- Gộp câu: câu lệnh và tách trả lời ----------

    [Fact]
    public void BatchPrompt_NumbersEachSentence()
    {
        var req = new BatchTranslationRequest(["こんにちは", "元気？"], ["おはよう"], "ja");
        Assert.Equal("PREVIOUS:\nおはよう\nCURRENT:\n1. こんにちは\n2. 元気？", GeminiTranslator.BatchUserText(req));
    }

    [Theory]
    [InlineData("1. Xin chào\n2. Khỏe không?")]
    [InlineData("1) Xin chào\n\n2) Khỏe không?")]
    [InlineData("2. Khỏe không?\n1. Xin chào")]
    [InlineData("Đây là bản dịch:\n1. Xin chào\n2. Khỏe không?")]
    public void BatchReply_SplitsByNumber(string reply)
    {
        Assert.Equal(["Xin chào", "Khỏe không?"], GeminiTranslator.ParseBatchReply(reply, 2));
    }

    [Fact]
    public void BatchReply_MissingNumber_Throws()
    {
        Assert.Throws<BatchParseException>(() => GeminiTranslator.ParseBatchReply("1. Xin chào", 2));
        Assert.Throws<BatchParseException>(() => GeminiTranslator.ParseBatchReply("Xin chào. Khỏe không?", 2));
    }

    // ---------- Tự chọn model ----------

    private sealed class FakeTranslator(string model, Func<int, Exception?> failOnCall) : ITranslator
    {
        public int Calls;

        public Task<TranslationResult> TranslateAsync(TranslationRequest request, CancellationToken ct)
        {
            if (failOnCall(++Calls) is { } ex) throw ex;
            return Task.FromResult(new TranslationResult($"[{model}] {request.Text}", 1, 1, 0, 1, model));
        }

        public Task<BatchTranslationResult> TranslateBatchAsync(BatchTranslationRequest request, CancellationToken ct)
        {
            if (failOnCall(++Calls) is { } ex) throw ex;
            return Task.FromResult(new BatchTranslationResult(request.Texts.Select(t => $"[{model}] {t}").ToList(), 1, 1, 0, 1, model));
        }
    }

    private static GeminiException Http(HttpStatusCode s, string msg = "x") => new(msg, s);

    [Fact]
    public async Task Auto_On404_DropsModelForGood()
    {
        var fakes = new Dictionary<string, FakeTranslator>
        {
            ["gemini-3.5-flash-lite"] = new("A", _ => Http(HttpStatusCode.NotFound)),
            ["gemini-3.1-flash-lite"] = new("B", _ => null),
        };
        var auto = new AutoGeminiTranslator(m => fakes[m], busyRetryDelayMs: 0);
        var r1 = await auto.TranslateAsync(new TranslationRequest("hi", [], "en"), default);
        var r2 = await auto.TranslateAsync(new TranslationRequest("yo", [], "en"), default);
        Assert.Equal("[B] hi", r1.Text);
        Assert.Equal("[B] yo", r2.Text);
        Assert.Equal(1, fakes["gemini-3.5-flash-lite"].Calls); // không gọi lại model đã 404
        Assert.Equal("gemini-3.1-flash-lite", auto.CurrentModel);
    }

    [Fact]
    public async Task Auto_On503_RetriesThenUsesNextModel_ButKeepsFirst()
    {
        var fakes = new Dictionary<string, FakeTranslator>
        {
            ["gemini-3.5-flash-lite"] = new("A", n => n <= 2 ? Http(HttpStatusCode.ServiceUnavailable) : null),
            ["gemini-3.1-flash-lite"] = new("B", _ => null),
        };
        var auto = new AutoGeminiTranslator(m => fakes[m], busyRetryDelayMs: 0);
        var r1 = await auto.TranslateAsync(new TranslationRequest("hi", [], "en"), default);
        Assert.Equal("[B] hi", r1.Text);                     // A lỗi 503 hai lần → dùng B cho câu này
        var r2 = await auto.TranslateAsync(new TranslationRequest("yo", [], "en"), default);
        Assert.Equal("[A] yo", r2.Text);                     // A vẫn là model chính
    }

    [Fact]
    public async Task Auto_On429_DoesNotSwitchModel()
    {
        var b = new FakeTranslator("B", _ => null);
        var fakes = new Dictionary<string, FakeTranslator>
        {
            ["gemini-3.5-flash-lite"] = new("A", _ => Http(HttpStatusCode.TooManyRequests)),
            ["gemini-3.1-flash-lite"] = b,
        };
        var auto = new AutoGeminiTranslator(m => fakes[m], busyRetryDelayMs: 0);
        await Assert.ThrowsAsync<GeminiException>(() => auto.TranslateAsync(new TranslationRequest("hi", [], "en"), default));
        Assert.Equal(0, b.Calls);
    }

    [Fact]
    public async Task Auto_OnDailyQuota_SwitchesModel_AndReportsDailyWhenAllUsed()
    {
        var daily = Http(HttpStatusCode.TooManyRequests, "Rate limit exceeded (limit: 500 requests per day on Free Tier).");
        var fakes = new Dictionary<string, FakeTranslator>
        {
            ["gemini-3.5-flash-lite"] = new("A", _ => daily),
            ["gemini-3.1-flash-lite"] = new("B", n => n >= 2 ? daily : null),
        };
        var auto = new AutoGeminiTranslator(m => fakes[m], busyRetryDelayMs: 0);
        Assert.Equal("[B] hi", (await auto.TranslateAsync(new TranslationRequest("hi", [], "en"), default)).Text);
        var ex = await Assert.ThrowsAsync<GeminiException>(() => auto.TranslateAsync(new TranslationRequest("yo", [], "en"), default));
        Assert.StartsWith("Hết lượt miễn phí hôm nay", GeminiErrors.Explain(ex));
    }

    [Fact]
    public async Task Auto_AfterAllModelsUsedForTheDay_KeepsSayingDaily()
    {
        // Phản hồi sau việc 07, mục 2: các câu sau (danh sách model đã rỗng) vẫn phải báo "hết lượt hôm nay".
        var daily = Http(HttpStatusCode.TooManyRequests, "Rate limit exceeded (limit: 500 requests per day on Free Tier).");
        var auto = new AutoGeminiTranslator(m => new FakeTranslator(m, _ => daily), busyRetryDelayMs: 0);
        for (int i = 0; i < 3; i++)
        {
            var ex = await Assert.ThrowsAsync<GeminiException>(() => auto.TranslateAsync(new TranslationRequest("s" + i, [], "en"), default));
            Assert.StartsWith("Hết lượt miễn phí hôm nay", GeminiErrors.Explain(ex));
        }
        Assert.Null(auto.CurrentModel);
        var check = await GeminiErrors.CheckKeyAsync(auto, default);
        Assert.True(check.Usable);
        Assert.Contains("hết lượt miễn phí hôm nay", check.Message);
    }

    private sealed class HangingTranslator : ITranslator
    {
        public async Task<TranslationResult> TranslateAsync(TranslationRequest request, CancellationToken ct)
        {
            await Task.Delay(Timeout.Infinite, ct);
            throw new InvalidOperationException();
        }

        public Task<BatchTranslationResult> TranslateBatchAsync(BatchTranslationRequest request, CancellationToken ct) => throw new NotSupportedException();
    }

    [Fact]
    public async Task KeyCheck_Timeout_ReturnsMessageInsteadOfThrowing()
    {
        // Phản hồi sau việc 07, mục 1: hết hạn kiểm tra không được làm lỗi bay ra (trước đây làm tắt app).
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));
        var r = await GeminiErrors.CheckKeyAsync(new HangingTranslator(), cts.Token);
        Assert.True(r.Usable);
        Assert.Equal(GeminiErrors.SlowCheck, r.Message);

        // Hết giờ của HttpClient (TaskCanceledException, token của mình chưa hủy) cũng vậy.
        var r2 = await GeminiErrors.CheckKeyAsync(new FakeTranslator("x", _ => new TaskCanceledException("timeout")), default);
        Assert.Equal(GeminiErrors.SlowCheck, r2.Message);
    }

    [Fact]
    public async Task Auto_AllModels404_SaysKeyUnusable()
    {
        var auto = new AutoGeminiTranslator(m => new FakeTranslator(m, _ => Http(HttpStatusCode.NotFound)), busyRetryDelayMs: 0);
        var check = await GeminiErrors.CheckKeyAsync(auto, default);
        Assert.False(check.Usable);
        Assert.Contains("không dùng được model", check.Message);
    }

    [Fact]
    public void ErrorBody_ArrayOrObject_ReadsMessageAndReasons()
    {
        const string arr = """[{"error":{"code":400,"message":"API key not valid. Please pass a valid API key.","status":"INVALID_ARGUMENT","details":[{"reason":"API_KEY_INVALID"}]}}]""";
        string m1 = GeminiClient.ErrorMessage(arr);
        Assert.Contains("API key not valid", m1);
        Assert.Contains("[API_KEY_INVALID]", m1);
        Assert.StartsWith("Khóa sai", GeminiErrors.Explain(new GeminiException(m1, HttpStatusCode.BadRequest)));

        const string day = """{"error":{"code":429,"message":"Quota exceeded.","status":"RESOURCE_EXHAUSTED","details":[{"violations":[{"quotaId":"GenerateRequestsPerDayPerProjectPerModel-FreeTier"}]}]}}""";
        string m2 = GeminiClient.ErrorMessage(day);
        Assert.StartsWith("Hết lượt miễn phí hôm nay", GeminiErrors.Explain(new GeminiException(m2, HttpStatusCode.TooManyRequests)));

        const string minute = """{"error":{"code":429,"message":"Rate limit exceeded (limit: 15 requests per minute on Free Tier). Please retry in 17s or upgrade your tier at https://ai.dev/rate-limit.","status":"RESOURCE_EXHAUSTED"}}""";
        Assert.StartsWith("Hết lượt miễn phí trong phút này",
            GeminiErrors.Explain(new GeminiException(GeminiClient.ErrorMessage(minute), HttpStatusCode.TooManyRequests)));

        Assert.Equal("not json", GeminiClient.ErrorMessage("not json"));
    }

    [Fact]
    public async Task KeyCheck_Messages()
    {
        var ok = new AutoGeminiTranslator(m => new FakeTranslator(m, _ => null), busyRetryDelayMs: 0);
        Assert.Equal("Khóa dùng được ✓", (await GeminiErrors.CheckKeyAsync(ok, default)).Message);

        var bad = new AutoGeminiTranslator(m => new FakeTranslator(m, _ => Http(HttpStatusCode.BadRequest, "API key not valid. Please pass a valid API key.")), busyRetryDelayMs: 0);
        var r = await GeminiErrors.CheckKeyAsync(bad, default);
        Assert.False(r.Usable);
        Assert.StartsWith("Khóa sai", r.Message);

        var busy = new AutoGeminiTranslator(m => new FakeTranslator(m, _ => Http(HttpStatusCode.TooManyRequests, "Rate limit exceeded ... per minute")), busyRetryDelayMs: 0);
        var r2 = await GeminiErrors.CheckKeyAsync(busy, default);
        Assert.True(r2.Usable);
        Assert.Contains("hết lượt miễn phí trong phút này", r2.Message);

        Assert.StartsWith("Không kết nối được", GeminiErrors.Explain(new HttpRequestException("x")));
    }

    // ---------- Hàng dịch: gộp câu + giữ nhịp ----------

    private sealed class RecordingTranslator(int delayMs) : ITranslator
    {
        public readonly ConcurrentQueue<int> BatchSizes = new();

        public Task<TranslationResult> TranslateAsync(TranslationRequest request, CancellationToken ct) => throw new NotSupportedException();

        public async Task<BatchTranslationResult> TranslateBatchAsync(BatchTranslationRequest request, CancellationToken ct)
        {
            BatchSizes.Enqueue(request.Texts.Count);
            await Task.Delay(delayMs, ct);
            return new BatchTranslationResult(request.Texts.Select(t => "vi:" + t).ToList(), 10, 5, 0, delayMs, "m");
        }
    }

    [Fact]
    public async Task Queue_BatchesWhenSentencesPileUp_AndKeepsOrderPerSentence()
    {
        var t = new RecordingTranslator(delayMs: 300);
        var got = new ConcurrentDictionary<int, string?>();
        var opts = new TranslationQueueOptions { MaxInFlight = 1 };
        await using (var q = new TranslationQueue(t, null, "test", opts))
        {
            q.TranslationReady += (_, e) => got[e.SegmentIndex] = e.Vietnamese;
            for (int i = 0; i < 7; i++) q.Enqueue(i, "s" + i, "ja");
            await WaitUntil(() => got.Count == 7, 5000);
        }
        for (int i = 0; i < 7; i++) Assert.Equal("vi:s" + i, got[i]);
        Assert.True(t.BatchSizes.Count < 7, $"phải gộp câu, số lần gọi = {t.BatchSizes.Count}");
        Assert.All(t.BatchSizes, n => Assert.InRange(n, 1, 3));
    }

    [Fact]
    public async Task Queue_SingleSentence_IsNotDelayed()
    {
        var t = new RecordingTranslator(delayMs: 10);
        var got = new ConcurrentDictionary<int, double>();
        await using (var q = new TranslationQueue(t, null, "test"))
        {
            q.TranslationReady += (_, e) => got[e.SegmentIndex] = e.TotalMs;
            q.Enqueue(0, "s0", "ja");
            await WaitUntil(() => got.Count == 1, 3000);
        }
        Assert.Equal([1], t.BatchSizes);
        Assert.True(got[0] < 1000, $"câu lẻ không được chờ gộp, mất {got[0]:F0} ms");
    }

    [Fact]
    public async Task Queue_RespectsRequestsPerWindow()
    {
        var t = new RecordingTranslator(delayMs: 0);
        var got = new ConcurrentDictionary<int, bool>();
        var opts = new TranslationQueueOptions { MaxRequestsPerWindow = 2, RateWindow = TimeSpan.FromMilliseconds(800), MaxBatch = 1, MaxInFlight = 3 };
        var sw = System.Diagnostics.Stopwatch.StartNew();
        await using (var q = new TranslationQueue(t, null, "test", opts))
        {
            q.TranslationReady += (_, e) => got[e.SegmentIndex] = true;
            for (int i = 0; i < 5; i++) q.Enqueue(i, "s" + i, "ja");
            await WaitUntil(() => got.Count == 5, 5000);
        }
        // 5 lần gọi, 2 lần / 800 ms → ít nhất 2 cửa sổ chờ (~1,6 s).
        Assert.True(sw.ElapsedMilliseconds >= 1500, $"phải giữ nhịp, xong sau {sw.ElapsedMilliseconds} ms");
        Assert.Equal(5, t.BatchSizes.Count);
    }

    [Fact]
    public async Task Queue_NoTranslator_ReportsNullWithoutError()
    {
        var got = new ConcurrentBag<TranslationEventArgs>();
        await using (var q = new TranslationQueue(null, null, "test"))
        {
            q.TranslationReady += (_, e) => got.Add(e);
            q.Enqueue(0, "s0", "ja");
            await WaitUntil(() => got.Count == 1, 3000);
        }
        var e = Assert.Single(got);
        Assert.Null(e.Vietnamese);
        Assert.Null(e.Error);
    }

    private static async Task WaitUntil(Func<bool> cond, int timeoutMs)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (!cond() && sw.ElapsedMilliseconds < timeoutMs) await Task.Delay(20);
        Assert.True(cond(), "hết giờ chờ");
    }
}
