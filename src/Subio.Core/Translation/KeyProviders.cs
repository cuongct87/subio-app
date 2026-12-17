namespace Subio.Core.Translation;

/// <summary>Cách gọi Gemini của một nơi bán khóa.</summary>
public enum GeminiApiKind
{
    /// <summary>Google trực tiếp, Interactions API (<c>v1beta/interactions</c>), khóa trong header <c>x-goog-api-key</c>.</summary>
    GoogleInteractions,

    /// <summary>Gemini "thường" (<c>v1beta/models/{model}:generateContent</c>) qua cổng trung gian, khóa trong header <c>Authorization: Bearer</c>.</summary>
    GeminiNative,
}

/// <param name="Id">Mã ngắn, lưu trong settings.json và tên file khóa (chỉ chữ thường a–z, 0–9).</param>
/// <param name="DisplayName">Tên hiện cho người dùng (chỉ trong mục Nâng cao và trong lời báo lỗi).</param>
/// <param name="BaseUrl">Gốc địa chỉ gọi API (không có dấu / ở cuối).</param>
/// <param name="BuyUrl">Trang mua / lấy khóa.</param>
/// <param name="IsShop">Shop trung gian (bán lại khóa), không phải Google.</param>
/// <param name="PreferredModels">Model dịch ưu tiên, rẻ và nhanh trước (việc 07: flash-lite trước).</param>
/// <param name="KeyPrefixes">Khóa của nơi này thường bắt đầu bằng (để thử nơi này trước). Rỗng = không đoán theo đầu khóa.</param>
public sealed record KeyProvider(
    string Id, string DisplayName, GeminiApiKind Kind, string BaseUrl, string BuyUrl, bool IsShop, IReadOnlyList<string> PreferredModels,
    IReadOnlyList<string>? KeyPrefixes = null);

/// <summary>
/// Việc 08 (founder): danh sách nơi lấy khóa nằm ở MỘT chỗ. Thêm shop khác: thêm một dòng vào <see cref="All"/>.
/// Đổi shop được gợi ý khi khóa lỗi: sửa <see cref="SuggestedShopId"/>.
/// Subio không bán khóa, không giữ tiền, chưa có liên kết / hoa hồng với shop nào: nút gợi ý chỉ mở trang của shop.
/// </summary>
public static class KeyProviders
{
    public const string Auto = "auto";

    /// <summary>Shop gợi ý khi khóa của khách bị lỗi (founder đổi được ở đây).</summary>
    public const string SuggestedShopId = "shopaikey";

    public static readonly KeyProvider Google = new(
        "google", "Google", GeminiApiKind.GoogleInteractions,
        "https://generativelanguage.googleapis.com", "https://aistudio.google.com/apikey", IsShop: false,
        AutoGeminiTranslator.AutoModels);

    /// <summary>
    /// ShopAIKey: tài liệu https://shopaikey.com/docs/google-genai (Kiro đọc 21/11/2026). Không hỗ trợ Interactions API,
    /// có generateContent + danh sách model ở <c>/v1beta/models</c>. Kiro đã thử: khóa sai → 401
    /// <c>{"error":{"message":"Invalid token …","type":"proxy_api_error"}}</c>.
    /// Model có thật hay không: app hỏi danh sách model của shop rồi lọc theo thứ tự này.
    /// </summary>
    public static readonly KeyProvider ShopAiKey = new(
        "shopaikey", "ShopAIKey", GeminiApiKind.GeminiNative,
        "https://api.shopaikey.com", "https://shopaikey.com", IsShop: true,
        ["gemini-3.5-flash-lite", "gemini-3.1-flash-lite", "gemini-2.5-flash-lite", "gemini-2.0-flash-lite", "gemini-2.5-flash", "gemini-3-flash-preview"],
        // Cổng one-api / new-api phát khóa dạng "sk-…" (Kiro chưa thấy khóa thật của shop — founder kiểm khi nạp).
        KeyPrefixes: ["sk-"]);

    public static readonly IReadOnlyList<KeyProvider> All = [Google, ShopAiKey];

    public static KeyProvider SuggestedShop => Find(SuggestedShopId) ?? ShopAiKey;

    public static KeyProvider? Find(string? id) => All.FirstOrDefault(p => p.Id == id);

    /// <summary>Phản hồi sau việc 08 (founder đồng ý): nhắc dữ liệu khi dùng khóa shop. null với khóa Google.</summary>
    public static string? DataNotice(KeyProvider provider) => provider.IsShop
        ? $"Dùng khóa mua ở {provider.DisplayName}: phụ đề sẽ đi qua máy chủ của {provider.DisplayName} trước khi tới Google."
        : null;

    /// <summary>
    /// Thứ tự thử khi người dùng bấm Lưu. <b>Mặc định Google trước</b>, các shop sau: nếu khóa là của Google, Google nhận ngay
    /// và khóa <b>không bao giờ</b> bị gửi tới shop (shop có khóa Google của khách thì có thể dùng tiền của khách).
    /// Gửi nhầm khóa shop tới Google thì vô hại (Google không dùng được khóa đó).
    /// Chỉ khi khóa có dạng riêng của một shop (<see cref="KeyProvider.KeyPrefixes"/>, ví dụ "sk-") mới thử shop đó trước.
    /// (Việc 08: khóa Google mới của founder không bắt đầu bằng "AIza", nên không đoán theo "AIza".)
    /// Chọn cố định ở mục Nâng cao thì chỉ thử nơi đó.
    /// </summary>
    public static IReadOnlyList<KeyProvider> DetectOrder(string key, string choice = Auto)
    {
        if (choice != Auto && Find(choice) is { } pinned) return [pinned];
        string k = key.Trim();
        var byPrefix = All.Where(p => p.IsShop && p.KeyPrefixes?.Any(x => k.StartsWith(x, StringComparison.Ordinal)) == true).ToList();
        var google = All.Where(p => !p.IsShop);
        var otherShops = All.Where(p => p.IsShop && !byPrefix.Contains(p));
        return [.. byPrefix, .. google, .. otherShops];
    }
}
