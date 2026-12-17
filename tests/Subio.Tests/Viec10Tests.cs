using System.Net;
using Subio.Core.Translation;

namespace Subio.Tests;

/// <summary>Việc 10 mục 5–7: ô khóa che bớt, lỗi tạm của shop, xem lại video dùng bộ nhớ.</summary>
public class Viec10Tests
{
    // ---------- Mục 5: ô khóa che bớt ----------

    [Fact]
    public void KeyMask_ShowsOnlyHeadAndTail()
    {
        string key = "sk-4dgABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789U8uB";
        Assert.Equal("sk-4d…U8uB", KeyMask.Mask(key));
        Assert.Equal("sk-4d…U8uB (đã lưu – ShopAIKey)", KeyMask.Display(key, "ShopAIKey"));
        Assert.Equal("AIzaS…wxyz (đã lưu – Google)", KeyMask.Display("AIzaSyA1234567890abcdefghijklmnopqrswxyz", "Google"));
    }

    [Theory]
    [InlineData("sk-4dgABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789U8uB")]
    [InlineData("AIzaSyA1234567890abcdefghijklmnopqrswxyz")]
    [InlineData("short-key-123")]
    [InlineData("abcdefghijklmnopqrst")]
    public void KeyMask_NeverRevealsMostOfKey(string key)
    {
        string m = KeyMask.Mask(key);
        int shown = m.Replace("…", "").Length;
        Assert.True(shown <= 9, m);
        Assert.True(shown * 2 < key.Length, m); // luôn lộ ít hơn một nửa
        Assert.DoesNotContain(key, KeyMask.Display(key, "Google"));
    }

    [Fact]
    public void KeyMask_Empty()
    {
        Assert.Equal("", KeyMask.Mask(null));
        Assert.Equal("", KeyMask.Display("  ", "Google"));
        Assert.Equal("sk…", KeyMask.Mask("sk-abc"));
        Assert.Equal("a…", KeyMask.Mask("abc"));
    }

    // ---------- Mục 6: shop thỉnh thoảng trả lỗi kiểu "khóa sai" ----------

    private static readonly KeyProvider Shop = KeyProviders.SuggestedShop;

    private static GeminiException ShopError(HttpStatusCode s, string msg = "Invalid token (request id: x) [proxy_api_error]") => new(msg, s, Shop);

    private sealed class ScriptedTranslator(Func<int, Exception?> failOnCall) : ITranslator
    {
        public int Calls;

        public Task<TranslationResult> TranslateAsync(TranslationRequest request, CancellationToken ct)
        {
            if (failOnCall(++Calls) is { } ex) throw ex;
            return Task.FromResult(new TranslationResult("vi", 1, 1, 0, 1, "m"));
        }

        public Task<BatchTranslationResult> TranslateBatchAsync(BatchTranslationRequest request, CancellationToken ct)
        {
            if (failOnCall(++Calls) is { } ex) throw ex;
            return Task.FromResult(new BatchTranslationResult(request.Texts.Select(_ => "vi").ToList(), 1, 1, 0, 1, "m"));
        }
    }

    private static BatchTranslationRequest Req => new(["Hello."], [], "en");

    [Fact]
    public async Task Shop_OneOff401_IsRetriedAndSucceeds()
    {
        var t = new ScriptedTranslator(n => n == 2 ? ShopError(HttpStatusCode.Unauthorized) : null);
        var auto = new AutoGeminiTranslator(_ => t, "m", busyRetryDelayMs: 0);
        await auto.TranslateBatchAsync(Req, default);              // lần 1 dịch được
        var r = await auto.TranslateBatchAsync(Req, default);      // lần 2: 401 rồi thử lại được
        Assert.Equal("vi", r.Texts[0]);
        Assert.Equal(3, t.Calls);
    }

    [Fact]
    public async Task Shop_AuthErrorAfterSuccess_IsTransient_NotKeyProblem()
    {
        var t = new ScriptedTranslator(n => n is 2 or 3 ? ShopError(HttpStatusCode.Forbidden, "upstream error") : null);
        var auto = new AutoGeminiTranslator(_ => t, "m", busyRetryDelayMs: 0);
        await auto.TranslateBatchAsync(Req, default);
        var ex = await Assert.ThrowsAsync<GeminiException>(() => auto.TranslateBatchAsync(Req, default));
        Assert.True(ex.TransientShopAuth);
        Assert.False(GeminiErrors.ShouldSuggestShop(ex));
        Assert.Contains("mã 403", GeminiErrors.Explain(ex));
        Assert.DoesNotContain("sai", GeminiErrors.Explain(ex));
        var r = await auto.TranslateBatchAsync(Req, default);       // câu sau dịch tiếp
        Assert.Equal("vi", r.Texts[0]);
    }

    [Fact]
    public async Task Shop_AuthErrorBeforeAnySuccess_IsRealKeyProblem()
    {
        var auto = new AutoGeminiTranslator(_ => new ScriptedTranslator(_ => ShopError(HttpStatusCode.Unauthorized)), "m", busyRetryDelayMs: 0);
        var ex = await Assert.ThrowsAsync<GeminiException>(() => auto.TranslateBatchAsync(Req, default));
        Assert.False(ex.TransientShopAuth);
        Assert.True(GeminiErrors.ShouldSuggestShop(ex));
        Assert.StartsWith("Khóa mua ở ShopAIKey sai", GeminiErrors.Explain(ex));
    }

    [Fact]
    public async Task Shop_AuthErrorThreeTimesInARow_IsRealKeyProblem()
    {
        var t = new ScriptedTranslator(n => n >= 2 ? ShopError(HttpStatusCode.Unauthorized) : null);
        var auto = new AutoGeminiTranslator(_ => t, "m", busyRetryDelayMs: 0);
        await auto.TranslateBatchAsync(Req, default);
        Assert.True((await Assert.ThrowsAsync<GeminiException>(() => auto.TranslateBatchAsync(Req, default))).TransientShopAuth);
        Assert.True((await Assert.ThrowsAsync<GeminiException>(() => auto.TranslateBatchAsync(Req, default))).TransientShopAuth);
        var third = await Assert.ThrowsAsync<GeminiException>(() => auto.TranslateBatchAsync(Req, default));
        Assert.False(third.TransientShopAuth);                       // khóa hỏng thật (ví dụ shop khóa giữa chừng)
        Assert.True(GeminiErrors.ShouldSuggestShop(third));
    }

    [Fact]
    public async Task Google_AuthError_IsNotTreatedAsShopTransient()
    {
        var t = new ScriptedTranslator(n => n >= 2 ? new GeminiException("API key not valid", HttpStatusCode.BadRequest) : null);
        var auto = new AutoGeminiTranslator(_ => t, "m", busyRetryDelayMs: 0);
        await auto.TranslateBatchAsync(Req, default);
        var ex = await Assert.ThrowsAsync<GeminiException>(() => auto.TranslateBatchAsync(Req, default));
        Assert.False(ex.TransientShopAuth);
        Assert.Equal(2, t.Calls); // Google: không thử lại
    }

    // ---------- Mục 7: xem lại video dùng bộ nhớ ----------

    [Theory]
    [InlineData("Google Chrome | (1) Learn English - YouTube", "Google Chrome | Learn English - YouTube")]
    [InlineData("Google Chrome | (12) Learn English - YouTube", "Google Chrome | Learn English - YouTube")]
    [InlineData("Google Chrome | (99+) Learn English - YouTube", "Google Chrome | Learn English - YouTube")]
    [InlineData("(3) Learn English", "Learn English")]
    [InlineData("Google Chrome | Learn English (2) - YouTube", "Google Chrome | Learn English (2) - YouTube")] // "(2)" giữa tên: phần của tên video
    [InlineData("VLC media player | Phim (2019).mkv", "VLC media player | Phim (2019).mkv")]
    public void VideoTitle_DropsYouTubeNotificationCount(string raw, string expected) =>
        Assert.Equal(expected, SubtitleMemory.NormalizeVideoTitle(raw));

    private static string TempDir()
    {
        string d = Path.Combine(Path.GetTempPath(), "subio-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(d);
        return d;
    }

    private static SubtitleEntry E(string original, string? vi) => new(DateTimeOffset.Now, "en", "sense", original, vi, "m");

    [Fact]
    public void Memory_SameFileWhenOnlyNotificationCountChanges()
    {
        string dir = TempDir();
        using (var m = SubtitleMemory.Open("Google Chrome | Makeup - YouTube", dir)) m.Add(E("I'm going to use this brown colour.", "Tôi sẽ dùng màu nâu này."));
        using var again = SubtitleMemory.Open("Google Chrome | (2) Makeup - YouTube", dir);
        Assert.Equal("Tôi sẽ dùng màu nâu này.", again.Lookup("I'm going to use this brown colour."));
    }

    [Fact]
    public void Memory_JoinedTwoConsecutiveSentences()
    {
        using var m = SubtitleMemory.Open("t", TempDir());
        m.Add(E("Makeup, I'm not very good at makeup.", "Trang điểm, tôi không giỏi lắm."));
        m.Add(E("My sister is a makeup artist.", "Chị tôi là chuyên gia trang điểm."));
        Assert.Equal("Trang điểm, tôi không giỏi lắm. Chị tôi là chuyên gia trang điểm.",
            m.Lookup("Makeup, I'm not very good at makeup my sister is a makeup artist."));
    }

    [Fact]
    public void Memory_NewSentenceInsideOldLongerOne()
    {
        using var m = SubtitleMemory.Open("t", TempDir());
        m.Add(E("This is my eyeshadow palette, I'm going to use this color here.", "Đây là bảng phấn mắt, tôi sẽ dùng màu này."));
        Assert.Equal("Đây là bảng phấn mắt, tôi sẽ dùng màu này.", m.Lookup("This is my eyeshadow palette, I'm going to use"));
        // Quá ngắn so với câu cũ (dưới một nửa) hoặc quá ngắn tuyệt đối: không khớp, gọi API như thường.
        Assert.Null(m.Lookup("This is my"));
        Assert.Null(m.Lookup("use this color"));
    }

    [Fact]
    public void Memory_DifferentSentence_NotMatched()
    {
        using var m = SubtitleMemory.Open("t", TempDir());
        m.Add(E("I put this on my outer corner.", "Tôi đánh màu này lên khóe mắt."));
        m.Add(E("And then I blend it in.", "Rồi tôi tán đều."));
        Assert.Null(m.Lookup("Now I'm going to do my eyebrows."));
        Assert.Null(m.Lookup("I put this on my lips and then I go out."));
    }

    [Fact]
    public void SubstringDistance_Basics()
    {
        Assert.Equal(0, SubtitleMemory.SubstringDistance("palette", "myeyeshadowpaletteim"));
        Assert.Equal(1, SubtitleMemory.SubstringDistance("palete", "myeyeshadowpaletteim"));
    }

    [Fact]
    public async Task Shop_OutOfMoney_IsNotRetriedOrHidden()
    {
        var t = new ScriptedTranslator(n => n >= 2 ? ShopError(HttpStatusCode.Forbidden, "quota is not enough") : null);
        var auto = new AutoGeminiTranslator(_ => t, "m", busyRetryDelayMs: 0);
        await auto.TranslateBatchAsync(Req, default);
        var ex = await Assert.ThrowsAsync<GeminiException>(() => auto.TranslateBatchAsync(Req, default));
        Assert.False(ex.TransientShopAuth);
        Assert.StartsWith("Khóa mua ở ShopAIKey đã hết tiền", GeminiErrors.Explain(ex));
    }
}
