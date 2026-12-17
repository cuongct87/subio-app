using System.Text.RegularExpressions;

namespace Subio.Core.Translation;

/// <summary>
/// Việc 10b mục 4: đỡ cắt vụn. Câu chốt quá ngắn (dưới 3 từ tiếng Latinh / dưới 4 ký tự Trung–Nhật–Hàn) hoặc
/// tiếng Anh dừng giữa chừng (kết thúc bằng "and / but / so …") thì giữ lại, ghép vào câu sau rồi mới dịch chốt;
/// tiếng Nhật / Trung / Hàn không gộp theo trợ từ cuối câu (founder 21/11 14:45, ưu tiên tốc độ);
/// không giữ quá <see cref="MaxHoldMs"/>. Gọi <see cref="Add"/> và <see cref="Tick"/> từ một luồng.
/// </summary>
public sealed class FragmentJoiner
{
    public const double MaxHoldMs = 2500;
    public const int MinLatinWords = 3;
    public const int MinCjkChars = 4;

    private readonly int _minLatinWords;
    private readonly int _minCjkChars;
    private readonly double _maxHoldMs;

    /// <summary>Mặc định giữ đúng thông số 30/11. Việc 16 (lỗi 4): cho phép tăng ngưỡng ghép câu vụn khi bật tùy chọn giọng nhỏ.</summary>
    public FragmentJoiner(int minLatinWords = MinLatinWords, int minCjkChars = MinCjkChars, double maxHoldMs = MaxHoldMs)
    {
        _minLatinWords = Math.Max(1, minLatinWords);
        _minCjkChars = Math.Max(1, minCjkChars);
        _maxHoldMs = Math.Max(500, maxHoldMs);
    }

    /// <summary>Một câu gửi đi dịch: chỉ số câu cuối (bản dịch gắn vào câu này), chữ đã ghép, các câu trước bị gộp vào.</summary>
    public sealed record Job(int Index, string Text, IReadOnlyList<int> MergedIndices);

    private static readonly HashSet<string> EnglishTails = new(StringComparer.OrdinalIgnoreCase)
    {
        "and", "but", "so", "or", "because", "that", "the", "a", "an", "to", "of", "with", "if", "when", "my", "your",
        "for", "like",
    };


    private readonly List<(int Index, string Text)> _held = new();
    private double _heldSinceMs;

    private static readonly Regex Cjk = new(@"[\p{IsCJKUnifiedIdeographs}\p{IsHiragana}\p{IsKatakana}\p{IsHangulSyllables}]");

    /// <summary>Câu này nên chờ ghép với câu sau không (dùng ngưỡng mặc định 30/11).</summary>
    public static bool IsFragment(string text) => IsFragment(text, MinLatinWords, MinCjkChars);

    /// <summary>Câu này nên chờ ghép với câu sau không, với ngưỡng tùy chỉnh.</summary>
    public static bool IsFragment(string text, int minLatinWords, int minCjkChars)
    {
        string t = Regex.Replace(text.Trim(), @"[\s\p{P}]+$", "");
        if (t.Length == 0) return false;
        int cjk = Cjk.Matches(t).Count;
        if (cjk > 0 && cjk * 2 >= t.Replace(" ", "").Length)
        {
            // Founder duyệt 21/11 14:45: tiếng Nhật / Trung / Hàn KHÔNG gộp theo trợ từ cuối câu (て / で / が / は…,
            // 그리고…) nữa – đo việc 10b thấy làm bản chốt tiếng Nhật chậm 1,7 → 2,4 s. Chỉ còn gộp mẩu rất ngắn.
            return cjk < minCjkChars;
        }
        var words = Regex.Matches(t, @"[\p{L}\p{N}']+").Select(m => m.Value).ToList();
        if (words.Count == 0) return false;
        return words.Count < minLatinWords || EnglishTails.Contains(words[^1]);
    }

    private readonly object _lock = new();

    /// <summary>Câu chốt mới (lúc <paramref name="nowMs"/>). Trả các câu nên gửi dịch ngay (0, 1 hoặc 2).</summary>
    public IReadOnlyList<Job> Add(int index, string text, double nowMs)
    {
        lock (_lock) return AddLocked(index, text, nowMs);
    }

    private IReadOnlyList<Job> AddLocked(int index, string text, double nowMs)
    {
        var output = new List<Job>();
        if (_held.Count > 0 && nowMs - _heldSinceMs > _maxHoldMs) output.Add(Flush());
        if (_held.Count == 0) _heldSinceMs = nowMs;
        _held.Add((index, text.Trim()));
        string joined = Joined();
        // Câu ghép đã đủ dài / tự đứng được thì gửi luôn. Tối đa ghép 3 mẩu.
        if (!IsFragment(joined, _minLatinWords, _minCjkChars) || _held.Count >= 3) output.Add(Flush());
        return output;
    }

    /// <summary>Gọi định kỳ (ví dụ mỗi 250 ms): câu giữ quá lâu thì gửi đi một mình.</summary>
    public Job? Tick(double nowMs)
    {
        lock (_lock) return _held.Count > 0 && nowMs - _heldSinceMs >= _maxHoldMs ? Flush() : null;
    }

    /// <summary>Gửi hết câu đang giữ (khi dừng nghe).</summary>
    public Job? FlushAll()
    {
        lock (_lock) return _held.Count > 0 ? Flush() : null;
    }

    /// <summary>
    /// Bỏ hết câu đang giữ mà KHÔNG gửi đi — dùng khi vừa tua phim / đổi nguồn: mẩu câu trước
    /// khi tua là của vị trí cũ, ghép vào câu mới sẽ cho bản dịch lẫn nội dung.
    /// </summary>
    public void Discard()
    {
        lock (_lock) _held.Clear();
    }

    private string Joined()
    {
        var parts = _held.Select(h => h.Text).ToList();
        bool cjk = parts.All(p => Cjk.IsMatch(p) && !Regex.IsMatch(p, "[A-Za-z]"));
        // Bỏ dấu chấm cuối của mẩu trước để câu ghép đọc liền ("On YouTube and." + "I did…" → "On YouTube and I did…").
        var cleaned = parts.Take(parts.Count - 1).Select(p => Regex.Replace(p, @"[.。．]+$", "")).Append(parts[^1]);
        return string.Join(cjk ? "" : " ", cleaned);
    }

    private Job Flush()
    {
        var job = new Job(_held[^1].Index, Joined(), _held.Take(_held.Count - 1).Select(h => h.Index).ToList());
        _held.Clear();
        return job;
    }
}
