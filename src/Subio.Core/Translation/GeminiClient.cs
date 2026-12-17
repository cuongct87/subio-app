using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Subio.Core.Translation;

/// <summary>Một phần đầu vào gửi Gemini: chữ hoặc âm thanh (byte của file, ví dụ WAV).</summary>
public abstract record GeminiInput;
public sealed record GeminiText(string Text) : GeminiInput;
public sealed record GeminiAudio(byte[] Data, string MimeType) : GeminiInput;

/// <param name="ThoughtTokens">Token "suy nghĩ" (tính tiền như token ra).</param>
public sealed record GeminiResponse(string Text, int InputTokens, int OutputTokens, int ThoughtTokens, double ElapsedMs);

public sealed class GeminiException : Exception
{
    public GeminiException(string message, HttpStatusCode? status = null, KeyProvider? provider = null) : base(message)
    {
        Status = status;
        Provider = provider;
    }

    public HttpStatusCode? Status { get; }

    /// <summary>Nơi khóa trả lỗi (việc 08: để lời báo nói rõ "khóa mua ở ShopAIKey…"). null = Google / không rõ.</summary>
    public KeyProvider? Provider { get; }

    /// <summary>
    /// Việc 10 mục 6: shop trả lỗi kiểu "khóa sai" (401 / 403 / 400) cho một câu, trong khi cùng khóa đó vừa dịch được
    /// ở lượt này. Coi là lỗi tạm của shop (không báo khóa hỏng, không gợi ý mua). Mang mã lỗi gốc để ghi log.
    /// </summary>
    public bool TransientShopAuth { get; init; }
}

/// <summary>Gọi Gemini, không phụ thuộc nơi bán khóa (việc 08).</summary>
public interface IGeminiClient
{
    KeyProvider Provider { get; }

    Task<GeminiResponse> GenerateAsync(
        string model, string systemInstruction, IReadOnlyList<GeminiInput> input, int maxOutputTokens, CancellationToken cancellationToken);

    /// <summary>Danh sách model khóa này dùng được; null nếu nơi này không cần / không trả được (dùng thứ tự ưu tiên có sẵn).</summary>
    Task<IReadOnlyList<string>?> ListModelsAsync(CancellationToken cancellationToken);
}

public static class GeminiClients
{
    /// <summary>Tạo client đúng kiểu gọi của nơi bán khóa.</summary>
    public static IGeminiClient Create(KeyProvider provider, HttpClient http, Func<string?> apiKey) => provider.Kind switch
    {
        GeminiApiKind.GeminiNative => new GeminiNativeClient(provider, http, apiKey),
        _ => new GeminiClient(http, apiKey),
    };
}

/// <summary>
/// Gọi Gemini qua Interactions API (Google khuyên dùng cho dự án mới; generateContent là API cũ).
/// Tài liệu: https://aistudio.google.com/docs/interactions-overview (đọc 20/11/2026).
/// Luôn gửi <c>store=false</c> để Google không lưu yêu cầu (mặc định lưu 55 ngày bản trả phí, 1 ngày bản miễn phí).
/// Khóa API chỉ nằm trong header, không bao giờ ghi vào log hay lỗi.
/// </summary>
public sealed class GeminiClient : IGeminiClient
{
    public KeyProvider Provider => KeyProviders.Google;

    /// <summary>Google: dùng thứ tự model cố định của việc 07 (đã đo), không hỏi danh sách.</summary>
    public Task<IReadOnlyList<string>?> ListModelsAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<string>?>(null);

    public const string Endpoint = "https://generativelanguage.googleapis.com/v1beta/interactions";
    public const string ApiRevision = "2026-05-20";

    private readonly HttpClient _http;
    private readonly Func<string?> _apiKey;

    /// <param name="apiKey">Đọc khóa mỗi lần gọi (người dùng có thể đổi / xóa khóa lúc đang chạy).</param>
    public GeminiClient(HttpClient http, Func<string?> apiKey)
    {
        _http = http;
        _apiKey = apiKey;
    }

    /// <summary>
    /// Mức "suy nghĩ" gửi kèm. Dòng Flash-Lite 3.x nhận "minimal" (gần như tắt, nhanh và rẻ nhất);
    /// gemini-2.5-flash-lite mặc định đã tắt nên không gửi. Theo https://aistudio.google.com/docs/thinking.
    /// </summary>
    public static string? ThinkingLevelFor(string model) =>
        model.StartsWith("gemini-3", StringComparison.OrdinalIgnoreCase) && model.Contains("flash-lite", StringComparison.OrdinalIgnoreCase)
            ? "minimal"
            : null;

    internal static JsonObject BuildBody(string model, string systemInstruction, IReadOnlyList<GeminiInput> input, int maxOutputTokens)
    {
        var parts = new JsonArray();
        foreach (var part in input)
        {
            parts.Add(part switch
            {
                GeminiText t => new JsonObject { ["type"] = "text", ["text"] = t.Text },
                GeminiAudio a => new JsonObject { ["type"] = "audio", ["data"] = Convert.ToBase64String(a.Data), ["mime_type"] = a.MimeType },
                _ => throw new ArgumentException("Loại đầu vào không hỗ trợ."),
            });
        }

        var config = new JsonObject { ["max_output_tokens"] = maxOutputTokens };
        if (ThinkingLevelFor(model) is { } level) config["thinking_level"] = level;

        return new JsonObject
        {
            ["model"] = model,
            ["system_instruction"] = systemInstruction,
            ["input"] = parts,
            ["store"] = false,
            ["generation_config"] = config,
        };
    }

    /// <summary>Lấy chữ trả lời và số token từ đối tượng Interaction.</summary>
    internal static (string Text, int Input, int Output, int Thought) ParseResponse(string json)
    {
        var root = JsonNode.Parse(json) ?? throw new GeminiException("Gemini trả về rỗng.");
        var text = new StringBuilder();
        if (root["steps"] is JsonArray steps)
        {
            foreach (var step in steps)
            {
                if ((string?)step?["type"] != "model_output" || step["content"] is not JsonArray content) continue;
                foreach (var c in content)
                    if ((string?)c?["type"] == "text") text.Append((string?)c["text"]);
            }
        }
        var usage = root["usage"];
        return (text.ToString().Trim(), Int(usage?["total_input_tokens"]), Int(usage?["total_output_tokens"]), Int(usage?["total_thought_tokens"]));
    }

    private static int Int(JsonNode? node) => node is JsonValue v && v.TryGetValue<int>(out int i) ? i : 0;

    public async Task<GeminiResponse> GenerateAsync(
        string model, string systemInstruction, IReadOnlyList<GeminiInput> input, int maxOutputTokens, CancellationToken cancellationToken)
    {
        string? key = _apiKey();
        if (string.IsNullOrWhiteSpace(key)) throw new GeminiException("Chưa nhập khóa Gemini.");

        var body = BuildBody(model, systemInstruction, input, maxOutputTokens);
        using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint)
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
        };
        request.Headers.Add("x-goog-api-key", key.Trim());
        request.Headers.Add("Api-Revision", ApiRevision);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        long started = Stopwatch.GetTimestamp();
        using var response = await _http.SendAsync(request, cancellationToken);
        string json = await response.Content.ReadAsStringAsync(cancellationToken);
        double elapsed = Stopwatch.GetElapsedTime(started).TotalMilliseconds;

        if (!response.IsSuccessStatusCode)
            throw new GeminiException($"Gemini báo lỗi {(int)response.StatusCode}: {ErrorMessage(json)}", response.StatusCode);

        var (text, inTok, outTok, thought) = ParseResponse(json);
        return new GeminiResponse(text, inTok, outTok, thought, elapsed);
    }

    /// <summary>Lấy câu báo lỗi ngắn của Google (không chứa khóa).</summary>
    /// <summary>
    /// Câu báo lỗi của Google. Thân lỗi có thể là {"error":{...}} hoặc mảng [{"error":{...}}] (việc 07 gặp với khóa sai);
    /// đọc kèm "status" và lý do trong "details" (ví dụ API_KEY_INVALID, ...PerDay...) để phân loại lỗi.
    /// </summary>
    internal static string ErrorMessage(string json)
    {
        try
        {
            var root = JsonNode.Parse(json);
            if (root is JsonArray arr) root = arr.Count > 0 ? arr[0] : null;
            if (root is JsonObject obj && obj["error"] is JsonObject err)
            {
                var parts = new List<string>();
                if (err["message"] is JsonValue m && m.TryGetValue<string>(out var msg) && !string.IsNullOrWhiteSpace(msg)) parts.Add(msg);
                if (err["status"] is JsonValue s && s.TryGetValue<string>(out var status)) parts.Add($"[{status}]");
                // Cổng trung gian kiểu one-api / new-api (ShopAIKey): {"error":{"code":"","message":"Invalid token …","type":"proxy_api_error"}}.
                if (err["type"] is JsonValue t && t.TryGetValue<string>(out var type) && !string.IsNullOrWhiteSpace(type)) parts.Add($"[{type}]");
                if (err["code"] is JsonValue c && c.TryGetValue<string>(out var code) && !string.IsNullOrWhiteSpace(code)) parts.Add($"[{code}]");
                if (err["details"] is JsonArray details)
                {
                    foreach (var d in details)
                    {
                        if (d is not JsonObject dobj) continue;
                        if (dobj["reason"] is JsonValue r && r.TryGetValue<string>(out var reason)) parts.Add($"[{reason}]");
                        if (dobj["violations"] is JsonArray vs)
                            foreach (var v in vs)
                                if (v is JsonObject vo && vo["quotaId"] is JsonValue q && q.TryGetValue<string>(out var quota)) parts.Add($"[{quota}]");
                    }
                }
                if (parts.Count > 0)
                {
                    string text = string.Join(" ", parts);
                    return text.Length > 400 ? text[..400] : text;
                }
            }
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException)
        {
        }
        return json.Length > 200 ? json[..200] : json;
    }
}
