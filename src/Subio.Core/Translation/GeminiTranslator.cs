namespace Subio.Core.Translation;

/// <param name="Context">2–3 câu gốc ngay trước (chỉ làm ngữ cảnh, không dịch).</param>
public sealed record TranslationRequest(string Text, IReadOnlyList<string> Context, string LanguageCode);

public sealed record TranslationResult(string Text, int InputTokens, int OutputTokens, int ThoughtTokens, double ElapsedMs, string Model)
{
    public decimal CostUsd => GeminiPricing.Cost(Model, InputTokens, 0, OutputTokens + ThoughtTokens);
}

/// <summary>Nhiều câu liền nhau dịch trong một lần gọi (việc 07: để không vượt 15 yêu cầu / phút của khóa miễn phí).</summary>
/// <param name="Context">Câu gốc ngay trước câu đầu tiên của nhóm (chỉ làm ngữ cảnh).</param>
public sealed record BatchTranslationRequest(IReadOnlyList<string> Texts, IReadOnlyList<string> Context, string LanguageCode);

/// <param name="Texts">Bản dịch từng câu, đúng thứ tự và đúng số câu đã gửi.</param>
public sealed record BatchTranslationResult(IReadOnlyList<string> Texts, int InputTokens, int OutputTokens, int ThoughtTokens, double ElapsedMs, string Model)
{
    public decimal CostUsd => GeminiPricing.Cost(Model, InputTokens, 0, OutputTokens + ThoughtTokens);
}

/// <summary>Gemini trả lời nhóm câu nhưng không tách được đúng từng câu.</summary>
public sealed class BatchParseException : Exception
{
    public BatchParseException(string message) : base(message) { }
}

public interface ITranslator
{
    Task<TranslationResult> TranslateAsync(TranslationRequest request, CancellationToken cancellationToken);

    /// <summary>Dịch 1–3 câu một lần. Không tách được từng câu thì ném <see cref="BatchParseException"/>.</summary>
    Task<BatchTranslationResult> TranslateBatchAsync(BatchTranslationRequest request, CancellationToken cancellationToken);
}

/// <summary>
/// Giá Gemini (USD / 1 triệu token, bản trả phí, gọi thường), chép từ https://aistudio.google.com/docs/pricing ngày 20/11/2026.
/// Bản miễn phí không tính tiền nhưng Google được dùng dữ liệu để cải tiến sản phẩm.
/// Chỉ dùng để ước tính trong log và báo cáo; giá thật theo hóa đơn Google.
/// </summary>
public static class GeminiPricing
{
    private sealed record Price(decimal TextIn, decimal AudioIn, decimal Out);

    private static readonly Dictionary<string, Price> Prices = new(StringComparer.OrdinalIgnoreCase)
    {
        ["gemini-3.1-flash-lite"] = new(0.25m, 0.50m, 1.50m),
        ["gemini-3.5-flash-lite"] = new(0.30m, 0.30m, 2.50m),
    };

    public static IReadOnlyCollection<string> KnownModels => Prices.Keys;

    /// <summary>Tiền ước tính. Model lạ trả 0.</summary>
    public static decimal Cost(string model, int textInTokens, int audioInTokens, int outTokens) =>
        Prices.TryGetValue(model, out var p)
            ? (textInTokens * p.TextIn + audioInTokens * p.AudioIn + outTokens * p.Out) / 1_000_000m
            : 0m;
}

/// <summary>Dịch chữ gốc sang tiếng Việt bằng Gemini, kèm vài câu trước làm ngữ cảnh.</summary>
public sealed class GeminiTranslator : ITranslator
{
    /// <summary>
    /// Model mặc định (Mốc 3 đo 20/11/2026 với khóa founder):
    /// - gemini-2.5-flash-lite (rẻ nhất): Google trả 404 "no longer available to new users".
    /// - gemini-3.1-flash-lite (rẻ thứ hai): 40–50% yêu cầu bị 503 "high demand", trễ trung bình 4–17 s.
    /// - gemini-3.5-flash-lite: không lỗi 503, trễ trung bình 3,7–5,9 s, khoảng 0,05–0,07 USD / giờ video.
    /// Người dùng đổi được trong ô "Model dịch".
    /// </summary>
    public const string DefaultModel = "gemini-3.5-flash-lite";

    private readonly IGeminiClient _client;

    /// <param name="client">Google (<see cref="GeminiClient"/>) hoặc shop (<see cref="GeminiNativeClient"/>); câu lệnh dịch như nhau.</param>
    public GeminiTranslator(IGeminiClient client, string model = DefaultModel)
    {
        _client = client;
        Model = model;
    }

    public string Model { get; }

    public static string LanguageName(string code) => code switch
    {
        "en" => "English",
        "ja" => "Japanese",
        "ko" => "Korean",
        "zh" => "Chinese",
        "es" => "Spanish",
        _ => "the original language (detect it)",
    };

    internal static string SystemInstruction(string languageCode) =>
        $"You translate live video subtitles from {LanguageName(languageCode)} into natural, concise Vietnamese. " +
        "The text comes from speech recognition and may contain small errors; translate the intended meaning. " +
        "Translate ONLY the text after CURRENT. Lines after PREVIOUS are earlier subtitles, given only as context: do not translate or repeat them. " +
        "Reply with the Vietnamese translation only: no quotes, no notes, no romanization.";

    internal static string UserText(TranslationRequest request)
    {
        var lines = new List<string>();
        if (request.Context.Count > 0)
        {
            lines.Add("PREVIOUS:");
            lines.AddRange(request.Context);
        }
        lines.Add("CURRENT:");
        lines.Add(request.Text);
        return string.Join("\n", lines);
    }

    public async Task<TranslationResult> TranslateAsync(TranslationRequest request, CancellationToken cancellationToken)
    {
        var response = await _client.GenerateAsync(
            Model, SystemInstruction(request.LanguageCode), [new GeminiText(UserText(request))], maxOutputTokens: 512, cancellationToken);
        return new TranslationResult(CleanReply(response.Text, request), response.InputTokens, response.OutputTokens, response.ThoughtTokens, response.ElapsedMs, Model);
    }

    public async Task<BatchTranslationResult> TranslateBatchAsync(BatchTranslationRequest request, CancellationToken cancellationToken)
    {
        if (request.Texts.Count == 1)
        {
            // Một câu: giữ đúng câu lệnh đã đo ở Mốc 3 / việc 06.
            var one = await TranslateAsync(new TranslationRequest(request.Texts[0], request.Context, request.LanguageCode), cancellationToken);
            return new BatchTranslationResult([one.Text], one.InputTokens, one.OutputTokens, one.ThoughtTokens, one.ElapsedMs, one.Model);
        }
        var response = await _client.GenerateAsync(
            Model, BatchSystemInstruction(request.LanguageCode), [new GeminiText(BatchUserText(request))], maxOutputTokens: 1024, cancellationToken);
        var texts = ParseBatchReply(response.Text, request.Texts.Count);
        return new BatchTranslationResult(texts, response.InputTokens, response.OutputTokens, response.ThoughtTokens, response.ElapsedMs, Model);
    }

    internal static string BatchSystemInstruction(string languageCode) =>
        $"You translate live video subtitles from {LanguageName(languageCode)} into natural, concise Vietnamese. " +
        "The text comes from speech recognition and may contain small errors; translate the intended meaning. " +
        "Lines after PREVIOUS are earlier subtitles, given only as context: do not translate or repeat them. " +
        "Lines after CURRENT are numbered consecutive subtitles; they may be parts of one sentence. " +
        "Translate each numbered line separately and keep the same numbers, one line per number, e.g. \"1. ...\". " +
        "Reply with the numbered Vietnamese lines only: no quotes, no notes, no romanization.";

    internal static string BatchUserText(BatchTranslationRequest request)
    {
        var lines = new List<string>();
        if (request.Context.Count > 0)
        {
            lines.Add("PREVIOUS:");
            lines.AddRange(request.Context);
        }
        lines.Add("CURRENT:");
        for (int i = 0; i < request.Texts.Count; i++) lines.Add($"{i + 1}. {request.Texts[i]}");
        return string.Join("\n", lines);
    }

    /// <summary>Tách "1. …", "2) …" thành từng câu. Thiếu / thừa số thì ném <see cref="BatchParseException"/>.</summary>
    internal static IReadOnlyList<string> ParseBatchReply(string reply, int count)
    {
        var found = new string?[count];
        foreach (var raw in reply.Split('\n'))
        {
            var m = System.Text.RegularExpressions.Regex.Match(raw.Trim(), @"^(\d+)\s*[\.\):：、]\s*(.*)$");
            if (!m.Success) continue;
            int n = int.Parse(m.Groups[1].Value);
            if (n < 1 || n > count || found[n - 1] is not null) continue;
            found[n - 1] = m.Groups[2].Value.Trim();
        }
        if (found.Any(f => f is null)) throw new BatchParseException($"Gemini trả {found.Count(f => f is not null)}/{count} câu đánh số.");
        return found!;
    }

    /// <summary>
    /// Bỏ các dòng thừa model đôi khi chép lại: câu gốc, câu ngữ cảnh, nhãn PREVIOUS / CURRENT
    /// (Mốc 3 đo: gemini-3.1-flash-lite trả "그리고 와이파이 사용할 수 있나요?\nCho hỏi…").
    /// </summary>
    internal static string CleanReply(string reply, TranslationRequest request)
    {
        var echoes = new HashSet<string>(request.Context.Append(request.Text).Select(SubtitleMemory.Normalize));
        var kept = reply.Split('\n')
            .Select(l => l.Trim())
            .Where(l => l.Length > 0
                && !l.StartsWith("PREVIOUS:", StringComparison.OrdinalIgnoreCase)
                && !l.StartsWith("CURRENT:", StringComparison.OrdinalIgnoreCase)
                && !echoes.Contains(SubtitleMemory.Normalize(l)))
            .ToList();
        return kept.Count == 0 ? "" : string.Join(" ", kept);
    }
}
