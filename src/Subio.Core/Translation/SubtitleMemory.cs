using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Subio.Core.Translation;

/// <summary>
/// Một câu phụ đề đã lưu: cả chữ gốc lẫn bản dịch.
/// Nhiệm vụ 04B: thêm trường tùy chọn — tương thích ngược với file JSONL cũ (thiếu trường → null).
/// </summary>
/// <param name="At">Thời điểm ghi nhận (giờ treo máy) — KHÔNG phải vị trí trong video.</param>
/// <param name="Language">Ngôn ngữ nguồn của lời thoại (mã <see cref="VideoLanguage"/>).</param>
/// <param name="Engine">Engine nhận dạng (Whisper / SenseVoice).</param>
/// <param name="Original">Lời thoại gốc do ASR nghe được.</param>
/// <param name="Vietnamese">Bản dịch (null = chưa dịch / dịch lỗi).</param>
/// <param name="Model">Model đã dịch (null = lấy từ bộ nhớ / không gọi API).</param>
public sealed record SubtitleEntry(DateTimeOffset At, string Language, string Engine, string Original, string? Vietnamese, string? Model)
{
    /// <summary>Ngôn ngữ đích của bản dịch (mặc định "vi"; null trong file cũ = "vi").</summary>
    public string? TargetLanguage { get; init; }

    /// <summary>Định danh video đã chuẩn hóa ("app | tiêu đề cửa sổ") — để bộ nhớ chung biết câu đến từ video nào.</summary>
    public string? Video { get; init; }

    /// <summary>
    /// Mốc thời gian TRÊN ĐỒNG HỒ ÂM THANH (ms kể từ lúc bắt đầu bắt tiếng, theo vị trí mẫu 16 kHz),
    /// KHÔNG phải playhead của video: không tính pause/tua/tốc độ phát. Chỉ đủ để xấp xỉ SRT khi video
    /// phát liên tục 1×; không đủ để khẳng định đồng bộ tuyệt đối.
    /// </summary>
    public double? AudioStartMs { get; init; }

    /// <inheritdoc cref="AudioStartMs"/>
    public double? AudioEndMs { get; init; }
}

/// <summary>
/// Ghi nhớ phụ đề theo video (Mốc 3): mỗi video một file JSON Lines trong %LOCALAPPDATA%\Subio\memory.
/// "Video" = tên app + tiêu đề cửa sổ lúc bấm Bắt đầu (ví dụ "chrome | Bài giảng… - YouTube").
/// Xem lại cùng video: câu gốc trùng câu đã lưu thì lấy bản dịch đã lưu, không gọi API.
/// Chỉ ghi chữ phụ đề, không ghi âm thanh, không ghi khóa API.
/// </summary>
public sealed class SubtitleMemory : IDisposable
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    // GPT review 04B: mỗi key chuẩn hóa có thể chứa NHIỀU bản dịch khác chữ ký quan trọng
    // ("1.5 kg" và "15 kg" cùng ra "15kg") — phải so chữ ký trước khi tái dùng.
    private sealed record SavedTranslation(string Vietnamese, string Sig);
    private readonly Dictionary<string, List<SavedTranslation>> _translations = new();
    /// <summary>Việc 10 mục 7: các câu theo đúng thứ tự đã nghe (để khớp câu gộp 2 câu liền nhau). Vietnamese null = chưa dịch.</summary>
    private readonly List<(string Key, string? Vietnamese)> _ordered = new();
    private readonly StreamWriter? _writer;
    private readonly object _lock = new();

    private SubtitleMemory(string path, string title, IEnumerable<SubtitleEntry> existing)
    {
        FilePath = path;
        Title = title;
        foreach (var e in existing)
        {
            Remember(e);
            Count++;
        }
        // Bản hoàn chỉnh (A3): mở chung (một Subio khác, ví dụ bản cũ, đang mở cùng file vẫn chạy được).
        // Bản cũ giữ file không cho ghi chung: vẫn dùng được câu đã lưu, chỉ là lượt này không lưu thêm.
        try
        {
            _writer = new StreamWriter(new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete),
                new UTF8Encoding(false)) { AutoFlush = true };
        }
        catch (IOException ex)
        {
            Subio.Core.Diagnostics.ErrorLog.Write("bo-nho: khong mo duoc de ghi, luot nay chi doc", ex);
        }
    }

    /// <summary>true = file đang bị chương trình khác giữ, lượt này không lưu thêm câu mới.</summary>
    public bool ReadOnly => _writer is null;

    public string FilePath { get; }

    public string Title { get; }

    /// <summary>Số câu đã lưu cho video này (cả lần trước).</summary>
    public int Count { get; private set; }

    public static string Directory => Path.Combine(AppPaths.Root, "memory");

    /// <summary>Có bản dịch đã lưu không (để xem lại bằng tiếng Việt cả khi chưa nhập khóa).</summary>
    public bool HasTranslations { get { lock (_lock) return _translations.Count > 0; } }

    /// <summary>
    /// Việc 10 mục 7: bỏ phần tiêu đề hay đổi mà không phải video khác, như số thông báo YouTube "(1) ", "(12) ", "(99+) "
    /// ở đầu tiêu đề tab. "Google Chrome | (3) Bài học - YouTube" → "Google Chrome | Bài học - YouTube".
    /// </summary>
    public static string NormalizeVideoTitle(string videoTitle)
    {
        string t = System.Text.RegularExpressions.Regex.Replace(videoTitle, @"(^|\|\s*)\(\d{1,3}\+?\)\s+", "$1");
        return t.Trim();
    }

    /// <summary>Mở (hoặc tạo) bộ nhớ của một video.</summary>
    public static SubtitleMemory Open(string videoTitle, string? directory = null)
    {
        videoTitle = NormalizeVideoTitle(videoTitle);
        directory ??= Directory;
        System.IO.Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, FileNameFor(videoTitle));
        var existing = File.Exists(path) ? ReadAll(path) : [];
        return new SubtitleMemory(path, videoTitle, existing);
    }

    /// <summary>Tên file dễ đọc + 8 ký tự mã băm (để hai video tên giống nhau sau khi cắt vẫn khác file).</summary>
    public static string FileNameFor(string videoTitle)
    {
        var safe = new StringBuilder();
        foreach (char c in videoTitle)
        {
            if (safe.Length >= 60) break;
            safe.Append(Path.GetInvalidFileNameChars().Contains(c) || char.IsControl(c) ? '_' : c);
        }
        string hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(videoTitle)))[..8].ToLowerInvariant();
        return $"{safe.ToString().Trim().TrimEnd('.')}-{hash}.jsonl";
    }

    public static List<SubtitleEntry> ReadAll(string path)
    {
        var list = new List<SubtitleEntry>();
        using var reader = new StreamReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite), Encoding.UTF8);
        while (reader.ReadLine() is { } line)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            try
            {
                if (JsonSerializer.Deserialize<SubtitleEntry>(line, Json) is { } e) list.Add(e);
            }
            catch (JsonException)
            {
                // Dòng hỏng (ví dụ app tắt đột ngột giữa lúc ghi): bỏ qua.
            }
        }
        return list;
    }

    /// <summary>Độ giống tối thiểu để dùng lại bản dịch (founder duyệt: ≥ 90%, sau khi bỏ dấu câu / khoảng trắng).</summary>
    public const double MinSimilarity = 0.9;

    /// <summary>
    /// Bản dịch đã lưu của câu gốc giống nhất với câu này, nếu độ giống ≥ <see cref="MinSimilarity"/>.
    /// Lần nghe sau, model có thể ra khác vài chữ (cắt đoạn lệch một chút); vẫn dùng lại được.
    /// </summary>
    /// <param name="splitMerge">false = chỉ cách khớp cũ (giống ≥ 90%), để đo so sánh trước / sau việc 10.</param>
    public string? Lookup(string original, bool splitMerge = true)
    {
        string key = Normalize(original);
        if (key.Length == 0) return null;
        // 04B/GPT: chữ ký quan trọng của câu đang tra — số, phủ định… phải khớp mới được tái dùng.
        string sig = SharedTranslationMemory.CriticalSignature(original);
        lock (_lock)
        {
            if (_translations.TryGetValue(key, out var exactList))
            {
                var hit = exactList.LastOrDefault(t => t.Sig == sig);
                if (hit is not null) return hit.Vietnamese;
            }
            string? best = null;
            double bestScore = MinSimilarity;
            foreach (var (saved, list) in _translations)
            {
                // Chênh độ dài quá 10% thì không thể đạt 90%: bỏ qua, khỏi tính.
                int longer = Math.Max(saved.Length, key.Length);
                if (Math.Abs(saved.Length - key.Length) > longer * (1 - MinSimilarity)) continue;
                double score = Similarity(saved, key);
                if (score < bestScore) continue;
                var cand = list.LastOrDefault(t => t.Sig == sig);
                if (cand is null) continue; // cùng chữ nhưng số/phủ định khác → không dùng bản dịch này
                bestScore = score;
                best = cand.Vietnamese;
            }
            if (best is not null || !splitMerge) return best;
            return LookupJoined(key) ?? LookupContained(key, sig);
        }
    }

    /// <summary>Câu ngắn hơn bấy nhiêu ký tự (sau chuẩn hóa) thì không khớp kiểu "nằm trong câu cũ" (dễ khớp nhầm, ví dụ "so").</summary>
    public const int MinContainedLength = 12;

    /// <summary>
    /// Việc 10 mục 7: lần này cắt đoạn gộp 2 câu mà lần trước là 2 câu liền nhau → ghép 2 bản dịch đã lưu.
    /// Gọi trong <see cref="_lock"/>.
    /// </summary>
    private string? LookupJoined(string key)
    {
        string? best = null;
        double bestScore = MinSimilarity;
        for (int i = 0; i + 1 < _ordered.Count; i++)
        {
            var (a, va) = _ordered[i];
            var (b, vb) = _ordered[i + 1];
            if (va is null || vb is null) continue;
            int joined = a.Length + b.Length;
            if (Math.Abs(joined - key.Length) > Math.Max(joined, key.Length) * (1 - MinSimilarity)) continue;
            double score = Similarity(a + b, key);
            if (score >= bestScore) { bestScore = score; best = va.TrimEnd() + " " + vb.TrimStart(); }
        }
        return best;
    }

    /// <summary>
    /// Việc 10 mục 7: lần này cắt đoạn ngắn hơn, câu mới nằm gần như nguyên vẹn trong một câu đã lưu (sai ≤ 10% ký tự)
    /// và dài ít nhất một nửa câu đó → dùng bản dịch của câu đã lưu. Gọi trong <see cref="_lock"/>.
    /// </summary>
    private string? LookupContained(string key, string sig)
    {
        if (key.Length < MinContainedLength) return null;
        string? best = null;
        double bestScore = MinSimilarity;
        foreach (var (saved, list) in _translations)
        {
            if (saved.Length <= key.Length || key.Length * 2 < saved.Length) continue;
            double score = 1.0 - (double)SubstringDistance(key, saved) / key.Length;
            if (score < bestScore) continue;
            var cand = list.LastOrDefault(t => t.Sig == sig);
            if (cand is null) continue;
            bestScore = score;
            best = cand.Vietnamese;
        }
        return best;
    }

    /// <summary>Số ký tự ít nhất phải sửa để <paramref name="needle"/> thành một đoạn liền nào đó của <paramref name="hay"/>.</summary>
    internal static int SubstringDistance(string needle, string hay)
    {
        var prev = new int[hay.Length + 1]; // hàng 0 = 0: được bắt đầu ở bất kỳ đâu trong hay
        var cur = new int[hay.Length + 1];
        for (int i = 1; i <= needle.Length; i++)
        {
            cur[0] = i;
            for (int j = 1; j <= hay.Length; j++)
                cur[j] = Math.Min(Math.Min(cur[j - 1] + 1, prev[j] + 1), prev[j - 1] + (needle[i - 1] == hay[j - 1] ? 0 : 1));
            (prev, cur) = (cur, prev);
        }
        return prev.Min(); // được kết thúc ở bất kỳ đâu trong hay
    }

    private void Remember(SubtitleEntry e)
    {
        string key = Normalize(e.Original);
        if (key.Length == 0) return;
        bool hasVi = !string.IsNullOrWhiteSpace(e.Vietnamese);
        if (hasVi)
        {
            var t = new SavedTranslation(e.Vietnamese!, SharedTranslationMemory.CriticalSignature(e.Original));
            if (!_translations.TryGetValue(key, out var list)) _translations[key] = list = new List<SavedTranslation>();
            // Cùng bản dịch + cùng chữ ký thì không nhân đôi; khác chữ ký ("1.5" vs "15") thì giữ cả hai.
            if (!list.Any(x => x.Vietnamese == t.Vietnamese && x.Sig == t.Sig)) list.Add(t);
        }
        _ordered.Add((key, hasVi ? e.Vietnamese : null));
    }

    /// <summary>1 − (số ký tự phải sửa / độ dài chuỗi dài hơn), trên chuỗi đã chuẩn hóa.</summary>
    internal static double Similarity(string a, string b)
    {
        if (a.Length == 0 && b.Length == 0) return 1;
        var prev = new int[b.Length + 1];
        var cur = new int[b.Length + 1];
        for (int j = 0; j <= b.Length; j++) prev[j] = j;
        for (int i = 1; i <= a.Length; i++)
        {
            cur[0] = i;
            for (int j = 1; j <= b.Length; j++)
                cur[j] = Math.Min(Math.Min(cur[j - 1] + 1, prev[j] + 1), prev[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            (prev, cur) = (cur, prev);
        }
        return 1.0 - (double)prev[b.Length] / Math.Max(a.Length, b.Length);
    }

    /// <summary>
    /// Việc 13: "kịch bản" của video = các câu đã có bản dịch, theo đúng thứ tự trong file (file cũ không có số thứ tự:
    /// thứ tự dòng chính là thứ tự nghe). Lần xem sau ghi lại câu cũ: <see cref="ScriptFollower"/> tự bỏ trùng.
    /// </summary>
    public IReadOnlyList<(string Original, string Vietnamese)> Script()
    {
        lock (_lock) return _ordered.Where(o => o.Vietnamese is not null).Select(o => (o.Key, o.Vietnamese!)).ToList();
    }

    public void Add(SubtitleEntry entry)
    {
        lock (_lock)
        {
            Remember(entry);
            try { _writer?.WriteLine(JsonSerializer.Serialize(entry, Json)); }
            catch (IOException ex) { Subio.Core.Diagnostics.ErrorLog.Write("bo-nho: ghi loi", ex); }
            Count++;
        }
    }

    internal static string Normalize(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (char c in text.Normalize(NormalizationForm.FormKC))
        {
            var cat = CharUnicodeInfo.GetUnicodeCategory(c);
            if (char.IsWhiteSpace(c) || char.IsPunctuation(c) || char.IsSymbol(c) || cat == UnicodeCategory.Format) continue;
            sb.Append(char.ToLowerInvariant(c));
        }
        return sb.ToString();
    }

    public void Dispose()
    {
        lock (_lock) _writer?.Dispose();
    }
}
