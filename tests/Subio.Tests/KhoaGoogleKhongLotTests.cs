using System.Net;
using System.Text;
using Subio.Core.Translation;

namespace Subio.Tests;

/// <summary>
/// Phản hồi sau việc 08, mục 1: khóa Google thật KHÔNG được gửi tới shop. Chỉ khi Google nói rõ khóa không tồn tại / không hợp lệ
/// (401, hoặc 400 API_KEY_INVALID) mới thử shop. Máy chủ giả trả lời cho cả Google lẫn shop và đếm số lần gọi shop.
/// </summary>
public class KhoaGoogleKhongLotTests
{
    private sealed class TwoServers(Func<HttpRequestMessage, HttpResponseMessage> google) : HttpMessageHandler
    {
        public int ShopCalls;
        public int GoogleCalls;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if (request.RequestUri!.Host.Contains("shopaikey"))
            {
                Interlocked.Increment(ref ShopCalls);
                return Task.FromResult(Json(HttpStatusCode.Unauthorized,
                    """{"error":{"code":"","message":"Invalid token","type":"proxy_api_error"}}"""));
            }
            Interlocked.Increment(ref GoogleCalls);
            return Task.FromResult(google(request));
        }
    }

    private static HttpResponseMessage Json(HttpStatusCode s, string body) =>
        new(s) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    /// <summary>Tự nhận loại khóa đúng như app làm khi bấm Lưu.</summary>
    private static async Task<(KeyProvider Provider, KeyCheckResult Result, TwoServers Server)> Detect(string key, Func<HttpRequestMessage, HttpResponseMessage> google)
    {
        var server = new TwoServers(google);
        var http = new HttpClient(server);
        var order = KeyProviders.DetectOrder(key);
        var (p, r) = await GeminiErrors.DetectAsync(order,
            (prov, ct) => GeminiErrors.CheckKeyAsync(new AutoGeminiTranslator(GeminiClients.Create(prov, http, () => key)), ct), default);
        return (p, r, server);
    }

    public static TheoryData<string, HttpStatusCode, string> GoogleErrorsThatMustStop => new()
    {
        { "403 chưa bật API", HttpStatusCode.Forbidden,
          """{"error":{"code":403,"message":"Generative Language API has not been used in project 123 before or it is disabled.","status":"PERMISSION_DENIED","details":[{"reason":"SERVICE_DISABLED"}]}}""" },
        { "403 khóa bị giới hạn", HttpStatusCode.Forbidden,
          """{"error":{"code":403,"message":"Requests from this client application <empty> are blocked.","status":"PERMISSION_DENIED","details":[{"reason":"API_KEY_SERVICE_BLOCKED"}]}}""" },
        { "403 khóa bị báo lộ", HttpStatusCode.Forbidden,
          """{"error":{"code":403,"message":"Your API key was reported as leaked. Please use another API key.","status":"PERMISSION_DENIED"}}""" },
        { "400 khóa hết hạn", HttpStatusCode.BadRequest,
          """{"error":{"code":400,"message":"API key expired. Please renew the API key.","status":"INVALID_ARGUMENT","details":[{"reason":"API_KEY_INVALID"}]}}""" },
        { "400 lỗi khác có chữ API key", HttpStatusCode.BadRequest,
          """{"error":{"code":400,"message":"API key not valid for this region.","status":"FAILED_PRECONDITION"}}""" },
        { "429 hết lượt", HttpStatusCode.TooManyRequests,
          """{"error":{"code":429,"message":"Rate limit exceeded (limit: 15 requests per minute on Free Tier).","status":"RESOURCE_EXHAUSTED"}}""" },
        { "503 quá tải", HttpStatusCode.ServiceUnavailable,
          """{"error":{"code":503,"message":"The model is overloaded.","status":"UNAVAILABLE"}}""" },
        { "500 lỗi máy chủ", HttpStatusCode.InternalServerError,
          """{"error":{"code":500,"message":"Internal error.","status":"INTERNAL"}}""" },
    };

    [Theory]
    [MemberData(nameof(GoogleErrorsThatMustStop))]
    public async Task GoogleKey_OtherGoogleErrors_NeverSentToShop(string _, HttpStatusCode status, string body)
    {
        var (p, _, server) = await Detect("AQ.Ab8RN6-khoa-google-dang-moi", __ => Json(status, body));
        Assert.Equal(0, server.ShopCalls);
        Assert.True(server.GoogleCalls > 0);
        Assert.Equal("google", p.Id);
    }

    [Fact]
    public async Task GoogleKey_Timeout_NeverSentToShop()
    {
        var (p, r, server) = await Detect("AQ.khoa-google", _ => throw new TaskCanceledException("hết giờ", new TimeoutException()));
        Assert.Equal(0, server.ShopCalls);
        Assert.Equal("google", p.Id);
        Assert.Equal(GeminiErrors.SlowCheck, r.Message);
    }

    [Fact]
    public async Task GoogleKey_NetworkError_NeverSentToShop()
    {
        var (p, r, server) = await Detect("AQ.khoa-google", _ => throw new HttpRequestException("mất mạng"));
        Assert.Equal(0, server.ShopCalls);
        Assert.Equal("google", p.Id);
        Assert.False(r.Usable);
        Assert.StartsWith("Không kết nối được", r.Message);
    }

    [Fact]
    public async Task GoogleKey_Forbidden_ExplainsGoogleRefusal()
    {
        var (_, r, _) = await Detect("AQ.khoa", _ => Json(HttpStatusCode.Forbidden,
            """{"error":{"code":403,"message":"Requests are blocked.","status":"PERMISSION_DENIED"}}"""));
        Assert.False(r.Usable);
        Assert.StartsWith("Google từ chối khóa này", r.Message);
    }

    [Fact]
    public async Task GoogleKey_Expired_ExplainsExpired()
    {
        var (_, r, _) = await Detect("AQ.khoa", _ => Json(HttpStatusCode.BadRequest,
            """{"error":{"code":400,"message":"API key expired. Please renew the API key.","status":"INVALID_ARGUMENT","details":[{"reason":"API_KEY_INVALID"}]}}"""));
        Assert.StartsWith("Khóa Google đã hết hạn", r.Message);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest,
        """{"error":{"code":400,"message":"API key not valid. Please pass a valid API key.","status":"INVALID_ARGUMENT","details":[{"reason":"API_KEY_INVALID"}]}}""")]
    [InlineData(HttpStatusCode.Unauthorized, """{"error":{"code":401,"message":"Request had invalid authentication credentials.","status":"UNAUTHENTICATED"}}""")]
    public async Task GoogleSaysKeyUnknown_ThenShopIsTried(HttpStatusCode status, string body)
    {
        var (_, r, server) = await Detect("xyz-khong-phai-khoa-google", _ => Json(status, body));
        Assert.True(server.ShopCalls > 0);
        Assert.False(r.Usable);
        Assert.True(r.SuggestBuy);
    }

    [Fact]
    public async Task ShopShapedKey_ShopFirst_ThenGoogle_Unchanged()
    {
        var server = new TwoServers(_ => Json(HttpStatusCode.BadRequest,
            """{"error":{"code":400,"message":"API key not valid.","status":"INVALID_ARGUMENT","details":[{"reason":"API_KEY_INVALID"}]}}"""));
        var http = new HttpClient(server);
        string key = "sk-abc";
        var (_, r) = await GeminiErrors.DetectAsync(KeyProviders.DetectOrder(key),
            (prov, ct) => GeminiErrors.CheckKeyAsync(new AutoGeminiTranslator(GeminiClients.Create(prov, http, () => key)), ct), default);
        Assert.True(server.ShopCalls > 0);
        Assert.True(server.GoogleCalls > 0);
        Assert.False(r.Usable);
    }

    [Fact]
    public void DataNotice_OnlyForShop()
    {
        Assert.Null(KeyProviders.DataNotice(KeyProviders.Google));
        Assert.Equal("Dùng khóa mua ở ShopAIKey: phụ đề sẽ đi qua máy chủ của ShopAIKey trước khi tới Google.",
            KeyProviders.DataNotice(KeyProviders.ShopAiKey));
    }
}
