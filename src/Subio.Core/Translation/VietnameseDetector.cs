namespace Subio.Core.Translation;

/// <summary>
/// Việc 11 mục 9: video tiếng Việt thì không gọi API dịch. Nhận ra tiếng Việt từ chữ nghe được:
/// chữ Latinh có nhiều dấu riêng của tiếng Việt (ă â đ ê ô ơ ư và các dấu thanh). Không cần mạng, không gọi API.
/// </summary>
public static class VietnameseDetector
{
    private const string Marks =
        "ăâđêôơưĂÂĐÊÔƠƯ" +
        "àáảãạằắẳẵặầấẩẫậèéẻẽẹềếểễệìíỉĩịòóỏõọồốổỗộờớởỡợùúủũụừứửữựỳýỷỹỵ" +
        "ÀÁẢÃẠẰẮẲẴẶẦẤẨẪẬÈÉẺẼẸỀẾỂỄỆÌÍỈĨỊÒÓỎÕỌỒỐỔỖỘỜỚỞỠỢÙÚỦŨỤỪỨỬỮỰỲÝỶỸỴ";

    /// <summary>Câu này là tiếng Việt: ≥ 3 từ và ≥ 30% số từ có dấu tiếng Việt.</summary>
    public static bool IsVietnamese(string text)
    {
        if (ContainsCjkOrKana(text)) return false;
        var words = text.Split((char[])[' ', '\t', ',', '.', '!', '?', ';', ':', '"', '…'], StringSplitOptions.RemoveEmptyEntries);
        if (words.Length < 3) return false;
        int latin = 0, marked = 0;
        foreach (var w in words)
        {
            if (!w.All(c => char.IsLetter(c) && c < 0x2000)) continue; // bỏ từ có chữ Trung / Nhật / Hàn / số
            latin++;
            if (w.IndexOfAny(Marks.ToCharArray()) >= 0) marked++;
        }
        return latin >= 3 && latin * 2 >= words.Length && marked * 10 >= latin * 3;
    }

    /// <summary>Việc 16 (lỗi 2): chữ có kana (Hiragana/Katakana), chữ Hán (CJK) hoặc Hangul → không bao giờ là video tiếng Việt.</summary>
    public static bool ContainsCjkOrKana(string? text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        foreach (char c in text)
        {
            if ((c >= '\u3040' && c <= '\u309F') // Hiragana
                || (c >= '\u30A0' && c <= '\u30FF') // Katakana
                || (c >= '\uFF66' && c <= '\uFF9F') // Halfwidth Katakana
                || (c >= '\u4E00' && c <= '\u9FFF') // CJK Unified Ideographs
                || (c >= '\u3400' && c <= '\u4DBF') // CJK Extension A
                || (c >= '\uAC00' && c <= '\uD7AF')) // Hangul Syllables
                return true;
        }
        return false;
    }

    /// <summary>Việc 16 (lỗi 2): mã ngôn ngữ máy nghe nhận ra là Nhật / Trung / Hàn.</summary>
    public static bool IsCjkLanguageCode(string? lang)
    {
        if (string.IsNullOrWhiteSpace(lang)) return false;
        return lang.Trim().ToLowerInvariant() is "ja" or "jpn" or "zh" or "zho" or "ko" or "kor";
    }
}

/// <summary>Theo dõi vài câu gần nhất: video là tiếng Việt khi phần lớn câu gần đây là tiếng Việt.</summary>
public sealed class VietnameseVideoGate
{
    private readonly Queue<bool> _recent = new();
    public const int Window = 5, Needed = 3;

    /// <summary>Việc 16 (lỗi 2): cổng tự mở lại sau khoảng thời gian này để không khóa vĩnh viễn khi chuyển cảnh/video.</summary>
    public static readonly TimeSpan AutoReopenAfter = TimeSpan.FromSeconds(45);

    private DateTime? _lockedAtUtc;
    private DateTime? _lastVietnameseUtc;

    /// <summary>
    /// Việc 16 (lỗi 2): bật bảo vệ thông minh (không khóa khi thấy kana/chữ Hán hoặc ja/zh/ko, tự mở lại sau 45 giây).
    /// Đặt false để quay về đúng hành vi 30/11.
    /// </summary>
    public bool SmartProtection { get; set; } = true;

    /// <summary>Báo cho caller ghi log mỗi khi cổng tự mở lại hoặc được mở khóa do thấy tiếng Nhật/Trung/Hàn.</summary>
    public event Action<string>? GateStateChanged;

    /// <summary>Thêm một câu; trả true nếu video đang là tiếng Việt (không cần dịch câu này).</summary>
    public bool Add(string text) => Add(text, detectedLanguage: null, nowUtc: null);

    /// <summary>Việc 16 (lỗi 2): bản có ngôn ngữ máy nghe nhận diện và đồng hồ (để test).</summary>
    public bool Add(string text, string? detectedLanguage, DateTime? nowUtc = null)
    {
        var now = nowUtc ?? DateTime.UtcNow;
        string? note = null;
        bool blocked;
        lock (_recent)
        {
            if (SmartProtection)
            {
                // Tự mở lại sau một lúc nếu cổng đang khóa mà đã lâu không có xác nhận mới.
                if (IsLockedNoLock() && ((_lockedAtUtc is { } lt && now - lt >= AutoReopenAfter)
                    || (_lastVietnameseUtc is { } lv && now - lv >= AutoReopenAfter)))
                {
                    _recent.Clear();
                    _lockedAtUtc = null;
                    _lastVietnameseUtc = null;
                    note = "tự mở lại sau thời gian chờ (45s)";
                }

                // Không bao giờ khóa (và mở khóa ngay nếu đang khóa) khi chữ có kana / chữ Hán / Hangul hoặc máy nhận ja/zh/ko.
                if (VietnameseDetector.ContainsCjkOrKana(text) || VietnameseDetector.IsCjkLanguageCode(detectedLanguage))
                {
                    if (IsLockedNoLock()) note = $"mở khóa ngay vì phát hiện chữ/ngôn ngữ không phải tiếng Việt (lang={detectedLanguage ?? "?"})";
                    _recent.Clear();
                    _lockedAtUtc = null;
                    blocked = false;
                    goto Done;
                }
            }

            bool wasLocked = IsLockedNoLock();
            bool vi = VietnameseDetector.IsVietnamese(text);
            _recent.Enqueue(vi);
            while (_recent.Count > Window) _recent.Dequeue();
            if (vi) _lastVietnameseUtc = now;
            bool nowLocked = IsLockedNoLock();
            if (!wasLocked && nowLocked)
            {
                _lockedAtUtc = now;
                note = "khóa cổng (3/5 câu gần nhất là tiếng Việt)";
            }
            else if (wasLocked && !nowLocked)
            {
                _lockedAtUtc = null;
                note = "mở lại cổng (<3/5 câu tiếng Việt)";
            }
            blocked = vi || nowLocked;
        }
    Done:
        if (note is not null)
        {
            try { GateStateChanged?.Invoke(note); }
            catch (Exception) { }
        }
        return blocked;
    }

    private bool IsLockedNoLock() => _recent.Count(x => x) >= Needed;

    /// <summary>Phần lớn câu gần đây là tiếng Việt (dùng để bỏ dịch sớm).</summary>
    public bool IsVietnameseVideo => IsLocked(null);

    /// <summary>Kiểm tra cổng có đang khóa tại thời điểm <paramref name="nowUtc"/> không (có xét tự mở lại).</summary>
    public bool IsLocked(DateTime? nowUtc)
    {
        var now = nowUtc ?? DateTime.UtcNow;
        lock (_recent)
        {
            if (!IsLockedNoLock()) return false;
            if (SmartProtection && ((_lockedAtUtc is { } lt && now - lt >= AutoReopenAfter)
                || (_lastVietnameseUtc is { } lv && now - lv >= AutoReopenAfter)))
            {
                _recent.Clear();
                _lockedAtUtc = null;
                _lastVietnameseUtc = null;
                return false;
            }
            return true;
        }
    }

    public void Reset()
    {
        lock (_recent)
        {
            _recent.Clear();
            _lockedAtUtc = null;
            _lastVietnameseUtc = null;
        }
    }
}
