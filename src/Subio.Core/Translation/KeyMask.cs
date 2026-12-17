namespace Subio.Core.Translation;

/// <summary>
/// Việc 10 mục 5: hiện khóa đã lưu dưới dạng che bớt, ví dụ <c>sk-4d…U8uB</c>, để người dùng biết app vẫn giữ khóa.
/// Chỉ để hiện trên màn hình; không bao giờ hiện đủ khóa, không ghi vào log.
/// </summary>
public static class KeyMask
{
    public const int Head = 5;
    public const int Tail = 4;

    /// <summary>Khóa ngắn hơn bấy nhiêu ký tự thì chỉ hiện 2 ký tự đầu (để phần lộ ra luôn ít hơn một nửa).</summary>
    public const int MinLengthForTail = 20;

    public static string Mask(string? key)
    {
        string k = (key ?? "").Trim();
        if (k.Length == 0) return "";
        if (k.Length < MinLengthForTail) return k[..Math.Min(2, k.Length / 3)] + "…";
        return k[..Head] + "…" + k[^Tail..];
    }

    /// <summary>Chữ hiện trong ô khóa khi đã lưu: <c>sk-4d…U8uB (đã lưu – ShopAIKey)</c>.</summary>
    public static string Display(string? key, string providerName) =>
        string.IsNullOrWhiteSpace(key) ? "" : $"{Mask(key)} (đã lưu – {providerName})";
}
