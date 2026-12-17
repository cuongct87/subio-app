using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Subio.Core.Translation;

namespace Subio.Tests;

/// <summary>Việc 08: khóa mua ở shop trung gian (ShopAIKey). Dùng máy chủ giả, không cần khóa thật, không gọi mạng.</summary>
public class KhoaShopTests
{
    // Thân lỗi THẬT ShopAIKey trả khi khóa sai (Kiro gọi thử 21/11/2026 09:05 bằng khóa sai cố ý).
    private const string ShopInvalidToken =
        """{"error":{"code":"","message":"Invalid token (request id: 202611210205367783876438268d9d6tRjKOLc6)","request_id":"202611210205367783876438268d9d6tRjKOLc6","type":"proxy_api_error"}}""";

    // ---------- Nhận loại khóa ----------

    [Fact]
    public void DetectOrder_GoogleFirst_ShopFirstOnlyForShopPrefix()
    {
        // Khóa Google (kể cả dạng mới không bắt đầu bằng "AIza") không được gửi tới shop trước Google.
        Assert.Equal(["google", "shopaikey"], KeyProviders.DetectOrder("AIzaSyAbc").Select(p => p.Id));
        Assert.Equal(["google", "shopaikey"], KeyProviders.DetectOrder("AQ.Ab8RN6Kxyz").Select(p => p.Id));
        Assert.Equal(["google", "shopaikey"], KeyProviders.DetectOrder("xyz123").Select(p => p.Id));
        Assert.Equal(["shopaikey", "google"], KeyProviders.DetectOrder("sk-abc123").Select(p => p.Id));
        Assert.Equal(["shopaikey"], KeyProviders.DetectOrder("AIzaSyAbc", "shopaikey").Select(p => p.Id));
        Assert.Equal(KeyProviders.ShopAiKey, KeyProviders.SuggestedShop);
        Assert.All(KeyProviders.All, p => Assert.Matches("^[a-z0-9]+$", p.Id));
    }

    [Fact]
    public async Task DetectAsync_WrongAtFirst_UsesNext()
    {
        var order = KeyProviders.DetectOrder("sk-abc");
        var (p, r) = await GeminiErrors.DetectAsync(order, (prov, _) => Task.FromResult(prov.IsShop
            ? new KeyCheckResult(false, "sai", WrongKey: true, SuggestBuy: true)
            : new KeyCheckResult(true, "Khóa dùng được ✓")), default);
        Assert.Equal("google", p.Id);
        Assert.True(r.Usable);
    }

    [Fact]
    public async Task DetectAsync_AllWrong_GenericMessageAndSuggestBuy()
    {
        var (_, r) = await GeminiErrors.DetectAsync(KeyProviders.DetectOrder("sk-xyz"),
            (_, _) => Task.FromResult(new KeyCheckResult(false, "sai", WrongKey: true)), default);
        Assert.False(r.Usable);
        Assert.True(r.SuggestBuy);
        Assert.StartsWith("Khóa sai hoặc đã bị xóa / hết hạn", r.Message);
    }

    [Fact]
    public async Task DetectAsync_ShopOutOfMoney_StopsAtShop()
    {
        var calls = new List<string>();
        var (p, r) = await GeminiErrors.DetectAsync(KeyProviders.DetectOrder("sk-abc"), (prov, _) =>
        {
            calls.Add(prov.Id);
            return Task.FromResult(new KeyCheckResult(false, "hết tiền", WrongKey: false, SuggestBuy: true));
        }, default);
        Assert.Equal(["shopaikey"], calls); // khóa đúng của shop nhưng hết tiền: không thử Google vô ích
        Assert.Equal("shopaikey", p.Id);
        Assert.True(r.SuggestBuy);
    }

    // ---------- Gọi kiểu Gemini thường (generateContent) ----------

    [Fact]
    public void NativeBody_HasSystemContentsAndNoThinking()
    {
        var body = GeminiNativeClient.BuildBody("sys", [new GeminiText("hi"), new GeminiAudio([1, 2, 3], "audio/wav")], 128);
        Assert.Equal("sys", (string?)body["systemInstruction"]!["parts"]![0]!["text"]);
        Assert.Equal("user", (string?)body["contents"]![0]!["role"]);
        Assert.Equal("hi", (string?)body["contents"]![0]!["parts"]![0]!["text"]);
        Assert.Equal("AQID", (string?)body["contents"]![0]!["parts"]![1]!["inlineData"]!["data"]);
        Assert.Equal(128, (int)body["generationConfig"]!["maxOutputTokens"]!);
        Assert.Null(body["generationConfig"]!["thinkingConfig"]);
    }

    [Fact]
    public void NativeResponse_SkipsThoughtAndReadsUsage()
    {
        const string json = """
            {"candidates":[{"content":{"role":"model","parts":[{"text":"nghĩ…","thought":true},{"text":" Xin chào "}]},"finishReason":"STOP"}],
             "usageMetadata":{"promptTokenCount":40,"candidatesTokenCount":5,"thoughtsTokenCount":2,"totalTokenCount":47}}
            """;
        var (text, input, output, thought) = GeminiNativeClient.ParseResponse(json);
        Assert.Equal("Xin chào", text);
        Assert.Equal((40, 5, 2), (input, output, thought));
    }

    [Fact]
    public void ModelList_StripsPrefixAndSkipsNonGenerate()
    {
        const string json = """
            {"models":[{"name":"models/gemini-2.5-flash-lite","supportedGenerationMethods":["generateContent","countTokens"]},
                       {"name":"models/text-embedding-004","supportedGenerationMethods":["embedContent"]},
                       {"name":"gemini-3.5-flash-lite"}]}
            """;
        Assert.Equal(["gemini-2.5-flash-lite", "gemini-3.5-flash-lite"], GeminiNativeClient.ParseModelList(json));
        Assert.Equal(["gpt-x", "gemini-y"], GeminiNativeClient.ParseModelList("""{"data":[{"id":"gpt-x"},{"id":"gemini-y"}]}"""));
    }

    /// <summary>Máy chủ giả: ghi lại yêu cầu, trả lời theo hàm.</summary>
    private sealed class FakeServer(Func<HttpRequestMessage, (HttpStatusCode, string)> reply) : HttpMessageHandler
    {
        public readonly ConcurrentQueue<HttpRequestMessage> Requests = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests.Enqueue(request);
            var (status, body) = reply(request);
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
        }
    }

    private const string OkReply = """{"candidates":[{"content":{"parts":[{"text":"Xin chào."}]}}],"usageMetadata":{"promptTokenCount":10,"candidatesTokenCount":3}}""";

    [Fact]
    public async Task NativeClient_SendsBearer_NeverPutsKeyInUrl()
    {
        var server = new FakeServer(_ => (HttpStatusCode.OK, OkReply));
        var client = new GeminiNativeClient(KeyProviders.ShopAiKey, new HttpClient(server), () => "sk-bimat");
        var r = await client.GenerateAsync("gemini-2.5-flash-lite", "sys", [new GeminiText("hi")], 64, default);
        Assert.Equal("Xin chào.", r.Text);
        var req = Assert.Single(server.Requests);
        Assert.Equal("https://api.shopaikey.com/v1beta/models/gemini-2.5-flash-lite:generateContent", req.RequestUri!.ToString());
        Assert.Equal("Bearer sk-bimat", req.Headers.Authorization!.ToString());
        Assert.DoesNotContain("sk-bimat", req.RequestUri!.ToString());
    }

    [Fact]
    public async Task NativeClient_On401WithBearer_TriesGoogHeaderOnce_AndRemembers()
    {
        var server = new FakeServer(req => req.Headers.Contains("x-goog-api-key") ? (HttpStatusCode.OK, OkReply) : (HttpStatusCode.Unauthorized, ShopInvalidToken));
        var client = new GeminiNativeClient(KeyProviders.ShopAiKey, new HttpClient(server), () => "sk-bimat");
        await client.GenerateAsync("m", "sys", [new GeminiText("hi")], 64, default);
        await client.GenerateAsync("m", "sys", [new GeminiText("hi")], 64, default);
        Assert.Equal(3, server.Requests.Count); // 401 Bearer, OK goog, OK goog (đã nhớ)
        Assert.All(server.Requests, q => Assert.DoesNotContain("sk-bimat", q.RequestUri!.ToString()));
    }

    [Fact]
    public async Task NativeClient_WrongKey_ErrorSaysShopKey()
    {
        var server = new FakeServer(_ => (HttpStatusCode.Unauthorized, ShopInvalidToken));
        var client = new GeminiNativeClient(KeyProviders.ShopAiKey, new HttpClient(server), () => "sk-sai");
        var ex = await Assert.ThrowsAsync<GeminiException>(() => client.GenerateAsync("m", "sys", [new GeminiText("hi")], 64, default));
        Assert.Equal(HttpStatusCode.Unauthorized, ex.Status);
        Assert.Same(KeyProviders.ShopAiKey, ex.Provider);
        Assert.Contains("[proxy_api_error]", ex.Message);
        Assert.DoesNotContain("sk-sai", ex.Message);
        Assert.Equal("Khóa mua ở ShopAIKey sai, đã hết hạn hoặc bị khóa (mã 401). Liên hệ nơi bán, hoặc mua khóa khác.", GeminiErrors.Explain(ex));
        Assert.True(GeminiErrors.IsWrongKey(ex));
        Assert.True(GeminiErrors.ShouldSuggestShop(ex));
    }

    // ---------- Lời báo lỗi của shop ----------

    private static GeminiException Shop(HttpStatusCode s, string body) =>
        new($"ShopAIKey báo lỗi {(int)s}: {GeminiClient.ErrorMessage(body)}", s, KeyProviders.ShopAiKey);

    [Theory]
    [InlineData(HttpStatusCode.Forbidden, """{"error":{"message":"user quota is not enough","type":"new_api_error"}}""")]
    [InlineData(HttpStatusCode.Forbidden, """{"error":{"message":"用户额度不足, 剩余额度: 0","type":"one_api_error"}}""")]
    [InlineData(HttpStatusCode.PaymentRequired, """{"error":{"message":"Payment required"}}""")]
    [InlineData(HttpStatusCode.TooManyRequests, """{"error":{"message":"insufficient balance"}}""")]
    public void ShopOutOfMoney_SaysTopUp(HttpStatusCode status, string body)
    {
        var ex = Shop(status, body);
        Assert.Equal("Khóa mua ở ShopAIKey đã hết tiền. Nạp thêm ở nơi bán, hoặc mua khóa khác.", GeminiErrors.Explain(ex));
        Assert.False(GeminiErrors.IsWrongKey(ex));
        Assert.True(GeminiErrors.ShouldSuggestShop(ex));
    }

    [Fact]
    public void ShopOtherErrors_AreClearAndBlameKeyOrShop()
    {
        Assert.StartsWith("Khóa mua ở ShopAIKey đang bị giới hạn", GeminiErrors.Explain(Shop(HttpStatusCode.TooManyRequests, """{"error":{"message":"rate limit"}}""")));
        Assert.StartsWith("ShopAIKey đang lỗi hoặc quá tải", GeminiErrors.Explain(Shop(HttpStatusCode.BadGateway, "bad gateway")));
        Assert.False(GeminiErrors.ShouldSuggestShop(Shop(HttpStatusCode.BadGateway, "x")));
        // Lỗi Google không bị đổi lời (việc 07).
        Assert.StartsWith("Khóa sai hoặc đã bị xóa", GeminiErrors.Explain(new GeminiException("API key not valid [API_KEY_INVALID]", HttpStatusCode.BadRequest)));
        Assert.StartsWith("Không kết nối được máy chủ dịch", GeminiErrors.Explain(new HttpRequestException("x")));
    }

    [Fact]
    public async Task KeyCheck_ShopWrongKey_FlagsWrongAndSuggestBuy()
    {
        var server = new FakeServer(_ => (HttpStatusCode.Unauthorized, ShopInvalidToken));
        var auto = new AutoGeminiTranslator(new GeminiNativeClient(KeyProviders.ShopAiKey, new HttpClient(server), () => "sk-sai"));
        var r = await GeminiErrors.CheckKeyAsync(auto, default);
        Assert.False(r.Usable);
        Assert.True(r.WrongKey);
        Assert.True(r.SuggestBuy);
    }

    // ---------- Tự chọn model cho khóa shop ----------

    [Fact]
    public async Task ShopAuto_AsksModelList_UsesPreferredThatShopHas()
    {
        const string list = """{"models":[{"name":"models/gemini-2.5-flash"},{"name":"models/gemini-2.5-flash-lite"},{"name":"models/gpt-4o"}]}""";
        var server = new FakeServer(req => req.Method == HttpMethod.Get ? (HttpStatusCode.OK, list) : (HttpStatusCode.OK, OkReply));
        var auto = new AutoGeminiTranslator(new GeminiNativeClient(KeyProviders.ShopAiKey, new HttpClient(server), () => "sk-ok"));
        var r = await auto.TranslateAsync(new TranslationRequest("Hello.", [], "en"), default);
        Assert.Equal("gemini-2.5-flash-lite", r.Model); // ưu tiên flash-lite có trong danh sách shop (3.5 / 3.1 shop không có)
        var post = server.Requests.Single(q => q.Method == HttpMethod.Post);
        Assert.Contains("gemini-2.5-flash-lite:generateContent", post.RequestUri!.ToString());
        Assert.Equal(1, server.Requests.Count(q => q.Method == HttpMethod.Get)); // chỉ hỏi danh sách một lần
        await auto.TranslateAsync(new TranslationRequest("Hi.", [], "en"), default);
        Assert.Equal(1, server.Requests.Count(q => q.Method == HttpMethod.Get));
    }

    [Fact]
    public async Task ShopAuto_NoPreferredModel_PicksFlashLiteFromList()
    {
        var auto = new AutoGeminiTranslator(m => new EchoTranslator(m), preferred: ["a-model", "b-model"],
            listModels: _ => Task.FromResult<IReadOnlyList<string>?>(["gemini-9-flash", "gemini-9-flash-lite", "gemini-9-pro", "gemini-9-flash-image"]));
        var r = await auto.TranslateAsync(new TranslationRequest("x", [], "en"), default);
        Assert.Equal("gemini-9-flash-lite", r.Model);
    }

    [Fact]
    public async Task ShopAuto_ListFails_FallsBackToPreferredOrder()
    {
        var auto = new AutoGeminiTranslator(m => new EchoTranslator(m), preferred: ["p1", "p2"],
            listModels: _ => throw new HttpRequestException("mất mạng"));
        Assert.Equal("p1", (await auto.TranslateAsync(new TranslationRequest("x", [], "en"), default)).Model);
    }

    private sealed class EchoTranslator(string model) : ITranslator
    {
        public Task<TranslationResult> TranslateAsync(TranslationRequest request, CancellationToken ct) =>
            Task.FromResult(new TranslationResult(request.Text, 1, 1, 0, 1, model));

        public Task<BatchTranslationResult> TranslateBatchAsync(BatchTranslationRequest request, CancellationToken ct) =>
            Task.FromResult(new BatchTranslationResult(request.Texts, 1, 1, 0, 1, model));
    }
}
