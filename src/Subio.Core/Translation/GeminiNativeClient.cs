using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;

namespace Subio.Core.Translation;

/// <summary>
/// Việc 08: gọi Gemini kiểu "thường" (<c>POST {BaseUrl}/v1beta/models/{model}:generateContent</c>) qua cổng trung gian
/// như ShopAIKey (shop không hỗ trợ Interactions API mà Subio dùng với Google).
/// Khóa gửi trong header <c>Authorization: Bearer</c>; nếu shop trả 401 thì thử một lần header <c>x-goog-api-key</c>
/// (SDK chính thức của Google dùng header này). <b>Không bao giờ gửi khóa trên địa chỉ (?key=)</b>, để khóa không lọt vào log.
/// Không gửi "suy nghĩ" (thinkingConfig): dòng flash-lite mặc định đã thấp nhất, và cổng trung gian có thể từ chối trường lạ.
/// </summary>
public sealed class GeminiNativeClient : IGeminiClient
{
    private readonly HttpClient _http;
    private readonly Func<string?> _apiKey;
    private volatile bool _useGoogHeader; // nhớ cách gửi khóa chạy được

    public GeminiNativeClient(KeyProvider provider, HttpClient http, Func<string?> apiKey)
    {
        Provider = provider;
        _http = http;
        _apiKey = apiKey;
    }

    public KeyProvider Provider { get; }

    internal static JsonObject BuildBody(string systemInstruction, IReadOnlyList<GeminiInput> input, int maxOutputTokens)
    {
        var parts = new JsonArray();
        foreach (var part in input)
        {
            parts.Add(part switch
            {
                GeminiText t => new JsonObject { ["text"] = t.Text },
                GeminiAudio a => new JsonObject { ["inlineData"] = new JsonObject { ["mimeType"] = a.MimeType, ["data"] = Convert.ToBase64String(a.Data) } },
                _ => throw new ArgumentException("Loại đầu vào không hỗ trợ."),
            });
        }
        return new JsonObject
        {
            ["systemInstruction"] = new JsonObject { ["parts"] = new JsonArray(new JsonObject { ["text"] = systemInstruction }) },
            ["contents"] = new JsonArray(new JsonObject { ["role"] = "user", ["parts"] = parts }),
            ["generationConfig"] = new JsonObject { ["maxOutputTokens"] = maxOutputTokens },
        };
    }

    /// <summary>Chữ của ứng viên đầu tiên (bỏ phần "thought"), số token theo usageMetadata.</summary>
    internal static (string Text, int Input, int Output, int Thought) ParseResponse(string json)
    {
        var root = JsonNode.Parse(json) ?? throw new GeminiException("Máy chủ trả về rỗng.");
        var text = new StringBuilder();
        if (root["candidates"] is JsonArray cands && cands.Count > 0 && cands[0]?["content"]?["parts"] is JsonArray parts)
        {
            foreach (var p in parts)
            {
                if (p is not JsonObject po) continue;
                if (po["thought"] is JsonValue tv && tv.TryGetValue<bool>(out bool isThought) && isThought) continue;
                if (po["text"] is JsonValue v && v.TryGetValue<string>(out var s)) text.Append(s);
            }
        }
        var u = root["usageMetadata"];
        return (text.ToString().Trim(), Int(u?["promptTokenCount"]), Int(u?["candidatesTokenCount"]), Int(u?["thoughtsTokenCount"]));
    }

    /// <summary>"models/gemini-2.5-flash-lite" → "gemini-2.5-flash-lite"; chỉ lấy model có generateContent (nếu shop ghi).</summary>
    internal static IReadOnlyList<string> ParseModelList(string json)
    {
        var list = new List<string>();
        var root = JsonNode.Parse(json);
        JsonArray? models = root?["models"] as JsonArray ?? root?["data"] as JsonArray;
        if (models is null) return list;
        foreach (var m in models)
        {
            if (m is not JsonObject mo) continue;
            string? name = (mo["name"] as JsonValue)?.TryGetValue<string>(out var n) == true ? n
                         : (mo["id"] as JsonValue)?.TryGetValue<string>(out var id) == true ? id : null;
            if (string.IsNullOrWhiteSpace(name)) continue;
            if (mo["supportedGenerationMethods"] is JsonArray methods
                && !methods.Any(x => (x as JsonValue)?.TryGetValue<string>(out var s) == true && s == "generateContent")) continue;
            list.Add(name.StartsWith("models/", StringComparison.Ordinal) ? name[7..] : name);
        }
        return list;
    }

    private static int Int(JsonNode? node) => node is JsonValue v && v.TryGetValue<int>(out int i) ? i : 0;

    private string Key()
    {
        string? key = _apiKey();
        if (string.IsNullOrWhiteSpace(key)) throw new GeminiException("Chưa nhập khóa Gemini.", null, Provider);
        return key.Trim();
    }

    private HttpRequestMessage NewRequest(HttpMethod method, string path, string key, bool googHeader, string? body)
    {
        var req = new HttpRequestMessage(method, Provider.BaseUrl + path);
        if (googHeader) req.Headers.TryAddWithoutValidation("x-goog-api-key", key);
        else req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        if (body is not null) req.Content = new StringContent(body, Encoding.UTF8, "application/json");
        return req;
    }

    /// <summary>Gửi; 401 với Bearer thì thử lại một lần bằng x-goog-api-key và nhớ cách nào chạy.</summary>
    private async Task<(HttpStatusCode Status, string Body)> SendAsync(HttpMethod method, string path, string? body, CancellationToken ct)
    {
        string key = Key();
        bool goog = _useGoogHeader;
        using (var req = NewRequest(method, path, key, goog, body))
        using (var resp = await _http.SendAsync(req, ct))
        {
            string text = await resp.Content.ReadAsStringAsync(ct);
            if (resp.StatusCode != HttpStatusCode.Unauthorized || goog) return (resp.StatusCode, text);
        }
        using var req2 = NewRequest(method, path, key, googHeader: true, body);
        using var resp2 = await _http.SendAsync(req2, ct);
        string text2 = await resp2.Content.ReadAsStringAsync(ct);
        if (resp2.StatusCode != HttpStatusCode.Unauthorized) _useGoogHeader = true;
        return (resp2.StatusCode, text2);
    }

    public async Task<GeminiResponse> GenerateAsync(
        string model, string systemInstruction, IReadOnlyList<GeminiInput> input, int maxOutputTokens, CancellationToken cancellationToken)
    {
        string body = BuildBody(systemInstruction, input, maxOutputTokens).ToJsonString();
        long started = Stopwatch.GetTimestamp();
        var (status, json) = await SendAsync(HttpMethod.Post, $"/v1beta/models/{Uri.EscapeDataString(model)}:generateContent", body, cancellationToken);
        double elapsed = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        if ((int)status < 200 || (int)status >= 300)
            throw new GeminiException($"{Provider.DisplayName} báo lỗi {(int)status}: {GeminiClient.ErrorMessage(json)}", status, Provider);
        var (text, inTok, outTok, thought) = ParseResponse(json);
        return new GeminiResponse(text, inTok, outTok, thought, elapsed);
    }

    public async Task<IReadOnlyList<string>?> ListModelsAsync(CancellationToken cancellationToken)
    {
        var (status, json) = await SendAsync(HttpMethod.Get, "/v1beta/models", null, cancellationToken);
        if ((int)status < 200 || (int)status >= 300)
            throw new GeminiException($"{Provider.DisplayName} báo lỗi {(int)status}: {GeminiClient.ErrorMessage(json)}", status, Provider);
        try { return ParseModelList(json); }
        catch (System.Text.Json.JsonException) { return null; }
    }
}
