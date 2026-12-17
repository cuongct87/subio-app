using System.Text.Json;

namespace Subio.Core.Translation;

/// <summary>
/// Bộ nhớ dịch DÙNG CHUNG giữa các video (nhiệm vụ 04B mục 4): một file JSONL duy nhất
/// (%LOCALAPPDATA%\Subio\memory\_global.jsonl), tích lũy dần câu đã dịch qua API.
/// <list type="bullet">
/// <item><b>Tự động tái dùng</b> chỉ khi chữ gốc khớp CHÍNH XÁC (sau chuẩn hóa) hoặc gần-giống ≥
/// <see cref="NearMatch"/> VÀ "chữ ký quan trọng" giống hệt (số, phủ định…) — an toàn.</item>
/// <item><b>Fuzzy chỉ là gợi ý:</b> điểm giống 0,9–<see cref="NearMatch"/> hoặc chữ ký khác được đếm vào
/// thống kê (<see cref="NearMisses"/>) để đánh giá, KHÔNG bao giờ tự trả bản dịch — tránh sai nghĩa
/// ("hai câu gần giống nhưng ngược nghĩa").</item>
/// <item>Chỉ ghi bản dịch đã được API xác nhận (không ghi bản dịch sớm, không ghi kết quả lấy từ bộ nhớ,
/// không ghi câu lỗi). Không gửi kho bộ nhớ lên API — ngữ cảnh gửi đi vẫn chỉ 3 câu gần nhất.</item>
/// </list>
/// Giới hạn đã biết: tra cứu gần-giống duyệt toàn bộ khóa (O(n·độ dài²)); file thực tế vài nghìn câu
/// nên chấp nhận được, quá <see cref="MaxLoaded"/> dòng thì chỉ giữ phần cuối.
/// </summary>
public sealed class SharedTranslationMemory : IDisposable
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    /// <summary>Điểm giống tối thiểu để TỰ dùng lại bản dịch gần-nhau (kèm chữ ký quan trọng khớp).</summary>
    public const double NearMatch = 0.97;

    /// <summary>Số dòng tối đa nạp vào RAM (giữ các dòng cuối file — bản dịch mới thường đúng hơn).</summary>
    public const int MaxLoaded = 50_000;

    private readonly Dictionary<string, List<Entry>> _byKey = new();
    private readonly StreamWriter? _writer;
    private readonly object _lock = new();

    /// <param name="Sig">Chữ ký quan trọng tính từ bản gốc lúc ghi (xem <see cref="CriticalSignature"/>).</param>
    private sealed record Entry(string Key, string Original, string Vietnamese, string SourceLanguage, string TargetLanguage, string? Video, string? Model, string Sig);

    private SharedTranslationMemory(string path, IEnumerable<SubtitleEntry> existing)
    {
        FilePath = path;
        foreach (var e in existing.TakeLast(MaxLoaded)) Remember(e);
        try
        {
            _writer = new StreamWriter(new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete),
                new System.Text.UTF8Encoding(false)) { AutoFlush = true };
        }
        catch (IOException)
        {
            // File bị chương trình khác giữ: vẫn dùng được phần đã nạp, chỉ không ghi thêm.
        }
    }

    public string FilePath { get; }

    public bool ReadOnly => _writer is null;

    /// <summary>Mở (hoặc tạo) bộ nhớ dùng chung. Mặc định nằm cùng thư mục memory của các video.</summary>
    public static SharedTranslationMemory Open(string? directory = null)
    {
        directory ??= SubtitleMemory.Directory;
        System.IO.Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "_global.jsonl");
        var existing = File.Exists(path) ? SubtitleMemory.ReadAll(path) : [];
        return new SharedTranslationMemory(path, existing);
    }

    // ---------- Thống kê ----------

    public int HitsExact;      // trúng khớp chính xác
    public int HitsNear;       // trúng khớp gần + chữ ký quan trọng giống hệt
    public int NearMisses;     // có ứng viên gần nhưng không đủ tin (chữ ký khác / điểm thấp): chỉ đếm
    public int Added;

    /// <summary>Số token input ước tính đã tiết kiệm (≈ 4 ký tự/token — câu không phải gửi API).</summary>
    public long EstimatedTokensSaved;

    public int Count { get { lock (_lock) return _byKey.Values.Sum(l => l.Count); } }

    public string StatsSummary() =>
        $"Bộ nhớ dịch chung: {Count} câu; trúng {HitsExact + HitsNear} lần (gần {HitsNear}), ứng viên gần chưa chắc {NearMisses}; ~{EstimatedTokensSaved} token tiết kiệm.";

    // ---------- Tra cứu ----------

    /// <summary>
    /// Bản dịch dùng chung an toàn cho câu này: khớp chính xác (theo ngôn ngữ nguồn/đích),
    /// hoặc khớp gần ≥ <see cref="NearMatch"/> với chữ ký quan trọng giống hệt. null = phải gọi API.
    /// </summary>
    public string? TryReuse(string original, string sourceLanguage, string targetLanguage = "vi")
    {
        string key = SubtitleMemory.Normalize(original);
        if (key.Length == 0) return null;
        string sig = CriticalSignature(original);
        lock (_lock)
        {
            bool sawNear = false;
            // GPT review 04B: khớp CHÍNH XÁC cũng phải qua đủ 3 cửa — cùng ngôn ngữ nguồn/đích,
            // chữ ký quan trọng giống hệt, và chữ ký không rỗng. Normalize xóa dấu câu nên
            // "1.5 kg" và "15 kg" trùng key "15kg": thiếu cửa chữ ký sẽ trả nhầm bản dịch.
            if (_byKey.TryGetValue(key, out var exact))
            {
                var e = exact.LastOrDefault(x =>
                    x.SourceLanguage == sourceLanguage && x.TargetLanguage == targetLanguage && x.Sig == sig);
                if (e is not null)
                {
                    HitsExact++;
                    EstimatedTokensSaved += EstimateTokens(original);
                    return e.Vietnamese;
                }
                sawNear = exact.Any(x => x.TargetLanguage == targetLanguage); // có key nhưng sai chữ ký/ngôn ngữ → chỉ đếm
            }

            string? best = null;
            double bestScore = NearMatch;
            foreach (var (savedKey, list) in _byKey)
            {
                // Chênh độ dài quá ~3% thì không thể đạt NearMatch: bỏ qua.
                int longer = Math.Max(savedKey.Length, key.Length);
                if (Math.Abs(savedKey.Length - key.Length) > longer * (1 - NearMatch)) continue;
                double score = SubtitleMemory.Similarity(savedKey, key);
                if (score < bestScore) continue;
                var cand = PickLanguage(list, sourceLanguage, targetLanguage);
                if (cand is null) continue;
                sawNear = true;
                if (cand.Sig != sig) continue; // số / phủ định khác → không tự dùng, chỉ đếm gợi ý
                bestScore = score;
                best = cand.Vietnamese;
            }
            if (best is not null)
            {
                HitsNear++;
                EstimatedTokensSaved += EstimateTokens(original);
            }
            else if (sawNear) NearMisses++;
            return best;
        }
    }

    /// <summary>
    /// Ghi nhận một kết quả dịch. Chỉ lưu khi là bản dịch MỚI từ API (<paramref name="fromApi"/> = true)
    /// và có bản dịch — bản dịch sớm / lấy từ bộ nhớ / câu lỗi không được vào kho chung.
    /// </summary>
    public void Consider(SubtitleEntry entry, string sourceLanguage, bool fromApi, string targetLanguage = "vi")
    {
        if (!fromApi || string.IsNullOrWhiteSpace(entry.Vietnamese) || string.IsNullOrWhiteSpace(entry.Original)) return;
        string key = SubtitleMemory.Normalize(entry.Original);
        if (key.Length == 0) return;
        var e = new Entry(key, entry.Original.Trim(), entry.Vietnamese.Trim(), sourceLanguage, targetLanguage, entry.Video, entry.Model,
            CriticalSignature(entry.Original));
        lock (_lock)
        {
            if (!_byKey.TryGetValue(key, out var l)) _byKey[key] = l = new List<Entry>();
            if (l.Any(x => x.Vietnamese == e.Vietnamese && x.SourceLanguage == e.SourceLanguage && x.Sig == e.Sig)) return;
            l.Add(e);
            Added++;
            try { _writer?.WriteLine(JsonSerializer.Serialize(ToEntry(e), Json)); }
            catch (IOException) { /* file bị giữ: mất dòng này, chấp nhận */ }
        }
    }

    private void Remember(SubtitleEntry e)
    {
        if (string.IsNullOrWhiteSpace(e.Vietnamese) || string.IsNullOrWhiteSpace(e.Original)) return;
        string key = SubtitleMemory.Normalize(e.Original);
        if (key.Length == 0) return;
        var entry = new Entry(key, e.Original.Trim(), e.Vietnamese.Trim(), e.Language, e.TargetLanguage ?? "vi", e.Video, e.Model,
            CriticalSignature(e.Original));
        if (!_byKey.TryGetValue(key, out var l)) _byKey[key] = l = new List<Entry>();
        if (!l.Any(x => x.Vietnamese == entry.Vietnamese && x.SourceLanguage == entry.SourceLanguage && x.Sig == entry.Sig)) l.Add(entry);
    }

    private static SubtitleEntry ToEntry(Entry e) =>
        new(DateTimeOffset.Now, e.SourceLanguage, "", e.Original, e.Vietnamese, e.Model)
        {
            TargetLanguage = e.TargetLanguage,
            Video = e.Video,
        };

    private static Entry? PickLanguage(List<Entry> list, string sourceLanguage, string targetLanguage) =>
        list.LastOrDefault(e => e.SourceLanguage == sourceLanguage && e.TargetLanguage == targetLanguage)
        ?? list.LastOrDefault(e => e.TargetLanguage == targetLanguage);

    private static long EstimateTokens(string text) => Math.Max(1, text.Length / 4);

    // ---------- Chữ ký quan trọng ----------

    /// <summary>
    /// "Chữ ký" các yếu tố dễ làm sai nghĩa nếu bị thay: số / đại lượng, từ phủ định (Anh/Việt/Nhật/Hàn/Trung).
    /// Hai câu chỉ được tái dùng bản dịch gần-nhau khi chữ ký giống hệt — ví dụ "I do NOT like it" và
    /// "I like it" có chữ ký khác nhau nên không bao giờ bị gộp nhầm.
    /// </summary>
    internal static string CriticalSignature(string text)
    {
        var parts = new SortedSet<string>(StringComparer.Ordinal);
        const string pattern = @"\d[\d\.,:%]*|n't\b|\b(?:not|no|never|none|without|hardly|barely)\b|\b(?:không|chưa|đừng|chẳng|chả|đâu)\b|ない|ません|なく|ずに|ないで|아니|못|없|不|没|沒有|无|别|別";
        foreach (System.Text.RegularExpressions.Match m in
                 System.Text.RegularExpressions.Regex.Matches(text, pattern, System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            parts.Add(m.Value.ToLowerInvariant());
        return string.Join("|", parts);
    }

    public void Dispose()
    {
        lock (_lock) _writer?.Dispose();
    }
}
