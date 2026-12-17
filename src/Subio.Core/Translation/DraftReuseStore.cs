namespace Subio.Core.Translation;

/// <summary>
/// Nhớ bản dịch SỚM (từ chữ tạm) trong một phiên nghe, để khi câu chính thức chốt giống hệt bản tạm
/// thì tái dùng luôn, không gọi API lần nữa. Khóa = chữ gốc đã chuẩn hóa + "chữ ký" ngữ cảnh
/// (các câu trước đã chốt) — chỉ tái dùng khi cả hai khớp, vì ngữ cảnh khác có thể đổi cách dịch.
/// Chỉ sống trong phiên (không ghi đĩa): bản dịch sớm chưa chắc đúng bằng bản chốt.
/// </summary>
public sealed class DraftReuseStore
{
    /// <summary>Đủ cho vài phút nói dày; đầy thì xóa sạch (phiên tính bằng phút, không cần LRU tinh vi).</summary>
    public const int MaxEntries = 400;

    private readonly Dictionary<string, (string Vietnamese, string ContextKey)> _drafts = new();
    private readonly object _lock = new();

    /// <summary>
    /// Chữ ký ngữ cảnh: các câu trước (đã chuẩn hóa KÈM chữ ký số/phủ định) nối lại.
    /// Ngữ cảnh khác → không tái dùng. GPT review: Normalize xóa dấu câu nên "1.5" và "15"
    /// trùng khóa — phải thêm <see cref="SharedTranslationMemory.CriticalSignature"/> để phân biệt.
    /// </summary>
    public static string ContextKeyOf(IReadOnlyList<string> context) =>
        string.Join("\n", context.Select(c => SubtitleMemory.Normalize(c) + "\u001f" + SharedTranslationMemory.CriticalSignature(c)));

    /// <summary>Khóa bản nháp = chữ gốc chuẩn hóa + chữ ký quan trọng (phân biệt 1.5/15, phủ định).</summary>
    private static string KeyOf(string source) =>
        SubtitleMemory.Normalize(source) + "\u001f" + SharedTranslationMemory.CriticalSignature(source);

    /// <summary>Lưu bản dịch sớm của một câu (gọi khi API trả về, kể cả kết quả về muộn).</summary>
    public void Store(string source, string vietnamese, IReadOnlyList<string> context)
    {
        string key = KeyOf(source);
        if (key.Length == 0 || string.IsNullOrWhiteSpace(vietnamese)) return;
        lock (_lock)
        {
            if (_drafts.Count >= MaxEntries) _drafts.Clear();
            _drafts[key] = (vietnamese.Trim(), ContextKeyOf(context));
        }
    }

    /// <summary>Bản dịch sớm tái dùng được không: chữ gốc chốt giống hệt bản tạm VÀ ngữ cảnh giống nhau.</summary>
    public string? TryGet(string source, IReadOnlyList<string> context)
    {
        string key = KeyOf(source);
        if (key.Length == 0) return null;
        lock (_lock)
        {
            return _drafts.TryGetValue(key, out var d) && d.ContextKey == ContextKeyOf(context) ? d.Vietnamese : null;
        }
    }
}
