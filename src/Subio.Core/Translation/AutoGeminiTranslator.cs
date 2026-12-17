using System.Net;

namespace Subio.Core.Translation;

/// <summary>
/// Việc 07 (founder: "dán khóa là chạy"): tự chọn model Gemini, người dùng không thấy tên model.
/// Thử lần lượt <see cref="AutoModels"/>:
/// - 404 (model không còn cho khóa này): bỏ hẳn model đó, chuyển model sau.
/// - 503 (Google quá tải): thử lại 1 lần sau 1 s, vẫn lỗi thì thử model sau cho câu này (không bỏ model).
/// - 429 (hết lượt), sai khóa, lỗi mạng: báo lên, không đổi model (đổi model không giúp).
/// Chọn cố định một model (mục Nâng cao) thì chỉ dùng model đó.
/// </summary>
public sealed class AutoGeminiTranslator : ITranslator
{
    /// <summary>Thứ tự ưu tiên theo số đo Mốc 3 / việc 06: 3.5-flash-lite ổn định nhất, 3.1-flash-lite rẻ hơn nhưng hay 503.</summary>
    public static readonly IReadOnlyList<string> AutoModels = ["gemini-3.5-flash-lite", "gemini-3.1-flash-lite"];

    public const string Auto = "auto";
    public const int BusyRetryDelayMs = 1000;

    private readonly Func<string, ITranslator> _create;
    private readonly List<string> _models;
    private readonly object _lock = new();
    private readonly Dictionary<string, ITranslator> _cache = new();
    private readonly Func<CancellationToken, Task<IReadOnlyList<string>?>>? _listModels;
    private Task? _modelsReady; // khóa bằng _lock

    /// <param name="client">Google hoặc shop (việc 08). Shop: hỏi danh sách model của shop rồi lọc theo thứ tự ưu tiên.</param>
    /// <param name="model"><see cref="Auto"/> hoặc tên một model cố định.</param>
    public AutoGeminiTranslator(IGeminiClient client, string model = Auto)
        : this(m => new GeminiTranslator(client, m), model, BusyRetryDelayMs, client.Provider.PreferredModels,
               model == Auto && client.Provider.IsShop ? client.ListModelsAsync : null)
    {
        Provider = client.Provider;
    }

    /// <summary>Cho test: <paramref name="create"/> tạo bộ dịch cho từng model.</summary>
    internal AutoGeminiTranslator(Func<string, ITranslator> create, string model = Auto, int busyRetryDelayMs = BusyRetryDelayMs,
        IReadOnlyList<string>? preferred = null, Func<CancellationToken, Task<IReadOnlyList<string>?>>? listModels = null)
    {
        _create = create;
        _models = model == Auto ? [.. (preferred ?? AutoModels)] : [model];
        _busyDelay = busyRetryDelayMs;
        _listModels = model == Auto ? listModels : null;
    }

    private readonly int _busyDelay;

    /// <summary>Nơi bán khóa (cho log và lời báo); Google nếu tạo từ test.</summary>
    public KeyProvider Provider { get; } = KeyProviders.Google;

    /// <summary>
    /// Việc 08: lần gọi đầu, hỏi shop có model nào; giữ model ưu tiên mà shop có (đúng thứ tự ưu tiên).
    /// Shop không có model ưu tiên nào thì lấy tối đa 3 model "flash" của shop (lite trước).
    /// Hỏi lỗi (mạng, khóa sai…) thì giữ nguyên thứ tự ưu tiên; lần gọi dịch sẽ báo đúng lỗi, 404 thì tự bỏ model.
    /// </summary>
    private Task EnsureModelsAsync(CancellationToken cancellationToken)
    {
        if (_listModels is null) return Task.CompletedTask;
        Task t;
        lock (_lock) t = _modelsReady ??= LoadModelsAsync();
        return t.WaitAsync(cancellationToken);
    }

    private async Task LoadModelsAsync()
    {
        IReadOnlyList<string>? available;
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            available = await _listModels!(cts.Token);
        }
        catch (Exception)
        {
            return;
        }
        if (available is not { Count: > 0 }) return;
        var have = new HashSet<string>(available, StringComparer.OrdinalIgnoreCase);
        lock (_lock)
        {
            var keep = _models.Where(have.Contains).ToList();
            if (keep.Count == 0)
                keep = available.Where(m => m.StartsWith("gemini", StringComparison.OrdinalIgnoreCase) && m.Contains("flash", StringComparison.OrdinalIgnoreCase)
                                            && !m.Contains("image", StringComparison.OrdinalIgnoreCase) && !m.Contains("tts", StringComparison.OrdinalIgnoreCase)
                                            && !m.Contains("live", StringComparison.OrdinalIgnoreCase))
                                .OrderBy(m => m.Contains("lite", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                                .Take(3).ToList();
            if (keep.Count == 0) return;
            _models.Clear();
            _models.AddRange(keep);
        }
    }

    /// <summary>Model đang dùng (cho log; không hiện cho người dùng).</summary>
    public string? CurrentModel { get { lock (_lock) return _models.FirstOrDefault(); } }

    public async Task<TranslationResult> TranslateAsync(TranslationRequest request, CancellationToken cancellationToken)
    {
        var r = await RunAsync((t, ct) => t.TranslateAsync(request, ct), cancellationToken);
        return r;
    }

    public Task<BatchTranslationResult> TranslateBatchAsync(BatchTranslationRequest request, CancellationToken cancellationToken) =>
        RunAsync((t, ct) => t.TranslateBatchAsync(request, ct), cancellationToken);

    private async Task<T> RunAsync<T>(Func<ITranslator, CancellationToken, Task<T>> call, CancellationToken cancellationToken)
    {
        await EnsureModelsAsync(cancellationToken);
        GeminiException? lastBusy = null;
        string[] order;
        lock (_lock) order = [.. _models];
        if (order.Length == 0) throw OutOfModels();

        foreach (string model in order)
        {
            ITranslator translator;
            lock (_lock)
            {
                if (!_models.Contains(model)) continue; // vừa bị bỏ bởi câu khác
                if (!_cache.TryGetValue(model, out translator!)) _cache[model] = translator = _create(model);
            }
            for (int attempt = 0; attempt < 2; attempt++)
            {
                try
                {
                    var result = await call(translator, cancellationToken);
                    lock (_lock) { _succeeded = true; _shopAuthStreak = 0; }
                    return result;
                }
                catch (GeminiException ex) when (ex.Status == HttpStatusCode.NotFound || IsDailyQuota(ex))
                {
                    // 404: model không còn cho khóa này. 429 theo ngày: model này hết lượt hôm nay (mỗi model một hạn mức
                    // riêng, khóa miễn phí 500 lần / ngày / model, việc 07 đo). Cả hai: bỏ model đến khi mở lại app.
                    lock (_lock)
                    {
                        _models.Remove(model);
                        // Phản hồi sau việc 07: nhớ lý do, để các câu sau vẫn báo "hết lượt hôm nay", không báo "khóa hỏng".
                        if (IsDailyQuota(ex)) _droppedForDaily = ex;
                    }
                    break; // sang model sau
                }
                catch (GeminiException ex) when (ex.Status == HttpStatusCode.ServiceUnavailable)
                {
                    lastBusy = ex;
                    if (attempt == 0) await Task.Delay(_busyDelay, cancellationToken);
                }
                catch (GeminiException ex) when (IsShopAuthError(ex))
                {
                    // Việc 10 mục 6: ShopAIKey thỉnh thoảng trả lỗi kiểu "khóa sai" cho một câu giữa chừng, câu trước và sau
                    // cùng khóa vẫn dịch được (log founder 21/11 10:29:45). Thử lại 1 lần sau 1 s.
                    if (attempt == 0) { await Task.Delay(_busyDelay, cancellationToken); continue; }
                    // Vẫn lỗi: nếu khóa đã dịch được ở lượt này và chưa lỗi liền 3 lần thì coi là lỗi tạm của shop.
                    lock (_lock)
                    {
                        _shopAuthStreak++;
                        if (_succeeded && _shopAuthStreak < ShopAuthStreakLimit)
                            throw new GeminiException(ex.Message, ex.Status, ex.Provider) { TransientShopAuth = true };
                    }
                    throw;
                }
            }
        }
        lock (_lock)
        {
            if (_models.Count == 0) throw OutOfModels();
        }
        throw lastBusy ?? new GeminiException("Máy chủ dịch đang quá tải.", HttpStatusCode.ServiceUnavailable, Provider);
    }

    /// <summary>Sau bấy nhiêu lần lỗi "khóa sai" liền nhau (không có lần nào dịch được xen giữa) thì báo khóa hỏng thật.</summary>
    public const int ShopAuthStreakLimit = 3;

    private bool _succeeded;      // khóa bằng _lock: đã dịch được ít nhất 1 lần ở lượt này
    private int _shopAuthStreak;  // khóa bằng _lock

    private bool IsShopAuthError(GeminiException ex) =>
        (ex.Provider ?? Provider).IsShop && GeminiErrors.IsWrongKey(ex) && !GeminiErrors.IsOutOfMoney(ex);

    /// <summary>Lỗi 429 vì hết hạn mức trong ngày (khác hết lượt trong phút).</summary>
    public static bool IsDailyQuota(GeminiException ex) =>
        ex.Status == HttpStatusCode.TooManyRequests
        && (ex.Message.Contains("PerDay", StringComparison.OrdinalIgnoreCase) || ex.Message.Contains("per day", StringComparison.OrdinalIgnoreCase));

    private GeminiException? _droppedForDaily; // khóa bằng _lock

    /// <summary>Hết model: nếu có model bị bỏ vì hết lượt ngày thì báo hết lượt ngày, không thì báo khóa không dùng được model nào.</summary>
    private GeminiException OutOfModels()
    {
        lock (_lock) return _droppedForDaily ?? NoModel();
    }

    private GeminiException NoModel() =>
        new("Khóa này không dùng được model dịch nào của Gemini.", HttpStatusCode.NotFound, Provider);
}

/// <summary>Kết quả kiểm tra khóa ngay khi lưu.</summary>
/// <param name="Usable">Khóa đúng (kể cả khi đang tạm hết lượt).</param>
/// <param name="WrongKey">Nơi này nói khóa sai (để thử nơi bán khác khi tự nhận loại khóa, việc 08).</param>
/// <param name="SuggestBuy">Lỗi do khóa (sai / hết tiền / hết lượt): hiện nút gợi ý mua khóa ở shop (việc 08).</param>
public sealed record KeyCheckResult(bool Usable, string Message, bool WrongKey = false, bool SuggestBuy = false);

/// <summary>Đổi lỗi Gemini sang lời dễ hiểu cho người dùng (việc 07). Không bao giờ chứa khóa.</summary>
public static class GeminiErrors
{
    public static string Explain(Exception ex) => ex switch
    {
        GeminiException { Provider.IsShop: true } g => ExplainShop(g),
        GeminiException g => ExplainGemini(g),
        HttpRequestException => "Không kết nối được máy chủ dịch. Kiểm tra mạng Internet rồi thử lại.",
        TaskCanceledException or TimeoutException => "Máy chủ dịch trả lời quá lâu. Thử lại sau ít phút.",
        BatchParseException => "Gemini trả lời sai định dạng.",
        _ => "Lỗi không rõ khi dịch.",
    };

    /// <summary>
    /// Phản hồi sau việc 08: nơi này nói RÕ là không biết khóa này → được phép thử nơi bán khác khi tự nhận loại khóa.
    /// <b>Google:</b> chỉ 401, hoặc 400 có lý do <c>API_KEY_INVALID</c> (không phải khóa hết hạn). Mọi lỗi khác của Google
    /// (403 bị giới hạn / chưa bật API / khóa bị báo lộ, 400 khóa hết hạn, 429, 5xx, hết giờ, lỗi mạng) → KHÔNG thử shop,
    /// vì đó có thể là khóa Google thật của khách: gửi sang shop là lộ khóa.
    /// <b>Shop:</b> như <see cref="IsWrongKey"/> (gửi nhầm khóa shop tới Google thì vô hại).
    /// </summary>
    public static bool IsKeyNotRecognized(Exception ex)
    {
        if (ex is not GeminiException g) return false;
        if (g.Provider?.IsShop == true) return IsWrongKey(g);
        return g.Status is HttpStatusCode.Unauthorized
            || (g.Status is HttpStatusCode.BadRequest
                && g.Message.Contains("API_KEY_INVALID", StringComparison.OrdinalIgnoreCase)
                && !g.Message.Contains("expired", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Khóa sai / không còn hiệu lực (để báo lỗi và gợi ý mua). Tự nhận loại khóa dùng <see cref="IsKeyNotRecognized"/>.</summary>
    public static bool IsWrongKey(Exception ex) => ex is GeminiException g && (
        g.Status is HttpStatusCode.Unauthorized
        || (g.Status is HttpStatusCode.BadRequest && (g.Message.Contains("API_KEY_INVALID", StringComparison.OrdinalIgnoreCase)
                                                    || g.Message.Contains("API key", StringComparison.OrdinalIgnoreCase)))
        || (g.Status is HttpStatusCode.Forbidden && !IsOutOfMoney(g)));

    /// <summary>
    /// Shop báo hết tiền / hết hạn mức. Cổng one-api / new-api thường ghi "quota is not enough", "insufficient …",
    /// "用户额度不足", "令牌额度已用尽" (Kiro chưa thấy thật với ShopAIKey — chưa có khóa hết tiền để thử). Mã 402 cũng tính.
    /// </summary>
    public static bool IsOutOfMoney(GeminiException g) =>
        g.Status is HttpStatusCode.PaymentRequired
        || (g.Provider?.IsShop == true && OutOfMoneyWords.Any(w => g.Message.Contains(w, StringComparison.OrdinalIgnoreCase)));

    private static readonly string[] OutOfMoneyWords =
        ["quota is not enough", "insufficient", "balance", "out of credit", "额度", "余额"];

    /// <summary>Lỗi do khóa của khách (không phải lỗi app, không phải mạng): hiện nút gợi ý mua khóa ở shop.</summary>
    public static bool ShouldSuggestShop(Exception ex) => ex is GeminiException { TransientShopAuth: false } g && (
        IsWrongKey(g) || IsOutOfMoney(g) || g.Status is HttpStatusCode.TooManyRequests or HttpStatusCode.NotFound);

    /// <summary>Việc 08: lời báo nói rõ là lỗi của khóa mua ở shop, không phải lỗi của app.</summary>
    private static string ExplainShop(GeminiException g)
    {
        string shop = g.Provider!.DisplayName;
        if (g.TransientShopAuth)
            return $"{shop} tạm trả lỗi (mã {(int?)g.Status}) cho câu này dù khóa vẫn dùng được. Câu sau dịch tiếp bình thường.";
        if (IsOutOfMoney(g)) return $"Khóa mua ở {shop} đã hết tiền. Nạp thêm ở nơi bán, hoặc mua khóa khác.";
        if (IsWrongKey(g)) return $"Khóa mua ở {shop} sai, đã hết hạn hoặc bị khóa (mã {(int?)g.Status}). Liên hệ nơi bán, hoặc mua khóa khác.";
        return g.Status switch
        {
            HttpStatusCode.TooManyRequests => $"Khóa mua ở {shop} đang bị giới hạn số lần gọi. Đợi một lát, hoặc liên hệ nơi bán.",
            HttpStatusCode.NotFound => $"Khóa mua ở {shop} không dùng được model dịch nào. Liên hệ nơi bán.",
            HttpStatusCode.BadRequest => $"{shop} từ chối yêu cầu dịch (lỗi 400). Liên hệ nơi bán nếu lỗi lặp lại.",
            >= HttpStatusCode.InternalServerError => $"{shop} đang lỗi hoặc quá tải. Thử lại sau ít phút.",
            null when g.Message.Contains("Chưa nhập khóa") => "Chưa nhập khóa.",
            _ => $"{shop} báo lỗi {(int?)g.Status}.",
        };
    }

    private static string ExplainGemini(GeminiException g)
    {
        string m = g.Message;
        return g.Status switch
        {
            HttpStatusCode.TooManyRequests when m.Contains("PerDay", StringComparison.OrdinalIgnoreCase)
                                             || m.Contains("per day", StringComparison.OrdinalIgnoreCase) =>
                "Hết lượt miễn phí hôm nay. Ngày mai dùng tiếp được, hoặc bật thanh toán cho khóa.",
            HttpStatusCode.TooManyRequests =>
                "Hết lượt miễn phí trong phút này (Google giới hạn khoảng 15 lần / phút). Đợi một phút.",
            HttpStatusCode.Unauthorized =>
                "Khóa sai hoặc đã bị xóa. Kiểm tra lại khóa vừa dán.",
            HttpStatusCode.Forbidden =>
                "Google từ chối khóa này (khóa bị giới hạn theo ứng dụng / địa chỉ IP, dự án chưa bật Gemini API, hoặc khóa bị khóa). Kiểm tra khóa trong Google AI Studio.",
            HttpStatusCode.BadRequest when m.Contains("expired", StringComparison.OrdinalIgnoreCase) =>
                "Khóa Google đã hết hạn. Tạo khóa mới trong Google AI Studio rồi dán lại.",
            HttpStatusCode.BadRequest when m.Contains("API_KEY_INVALID", StringComparison.OrdinalIgnoreCase)
                                        || m.Contains("API key", StringComparison.OrdinalIgnoreCase) =>
                "Khóa sai hoặc đã bị xóa. Kiểm tra lại khóa vừa dán.",
            HttpStatusCode.NotFound => "Khóa này không dùng được model dịch nào của Gemini.",
            HttpStatusCode.ServiceUnavailable or HttpStatusCode.InternalServerError =>
                "Google đang quá tải. Thử lại sau ít phút.",
            null when m.Contains("Chưa nhập khóa") => "Chưa nhập khóa.",
            _ => $"Google báo lỗi {(int?)g.Status}.",
        };
    }

    /// <summary>Gửi một câu thử ("Hello") qua bộ dịch tự chọn model.</summary>
    public static async Task<KeyCheckResult> CheckKeyAsync(ITranslator translator, CancellationToken cancellationToken)
    {
        try
        {
            var r = await translator.TranslateAsync(new TranslationRequest("Hello.", [], "en"), cancellationToken);
            return string.IsNullOrWhiteSpace(r.Text)
                ? new KeyCheckResult(true, "Khóa dùng được ✓ (Gemini trả lời rỗng ở câu thử, vẫn có thể dịch bình thường).")
                : new KeyCheckResult(true, "Khóa dùng được ✓");
        }
        catch (GeminiException g) when (g.Status == HttpStatusCode.TooManyRequests && !IsOutOfMoney(g))
        {
            return new KeyCheckResult(true, "Khóa dùng được ✓, nhưng " + char.ToLower(Explain(g)[0]) + Explain(g)[1..], SuggestBuy: true);
        }
        catch (GeminiException g) when (g.Status is HttpStatusCode.ServiceUnavailable or HttpStatusCode.InternalServerError)
        {
            return new KeyCheckResult(true, SlowCheck);
        }
        catch (OperationCanceledException)
        {
            // Hết thời gian kiểm tra (hạn của app hoặc của HttpClient). Phản hồi sau việc 07: không để lỗi bay ra làm tắt app.
            // Chọn giữ khóa (như khi Google quá tải): khóa sai thì Google trả lời ngay (< 0,5 s), chậm thường là do Google.
            return new KeyCheckResult(true, SlowCheck);
        }
        catch (Exception ex)
        {
            return new KeyCheckResult(false, Explain(ex), IsKeyNotRecognized(ex), ShouldSuggestShop(ex));
        }
    }

    /// <summary>
    /// Việc 08: tự nhận loại khóa. Thử lần lượt các nơi bán theo <see cref="KeyProviders.DetectOrder"/>;
    /// chỉ khi nơi đó nói rõ không biết khóa (<see cref="KeyCheckResult.WrongKey"/> = <see cref="IsKeyNotRecognized"/>) mới thử nơi sau. Trả nơi chạy được (hoặc nơi cuối cùng đã thử nếu không nơi nào nhận).
    /// </summary>
    /// <param name="check">Kiểm tra khóa với một nơi bán (app: tạo client + bộ dịch tự chọn model rồi gọi <see cref="CheckKeyAsync"/>).</param>
    public static async Task<(KeyProvider Provider, KeyCheckResult Result)> DetectAsync(
        IReadOnlyList<KeyProvider> order, Func<KeyProvider, CancellationToken, Task<KeyCheckResult>> check, CancellationToken cancellationToken)
    {
        KeyProvider? last = null;
        KeyCheckResult? result = null;
        foreach (var p in order)
        {
            cancellationToken.ThrowIfCancellationRequested();
            last = p;
            result = await check(p, cancellationToken);
            if (!result.WrongKey) return (p, result);
        }
        // Không nơi nào nhận khóa: lời báo chung (không nói "khóa mua ở shop" khi khách dán khóa Google sai, và ngược lại).
        return (last!, result! with
        {
            Message = order.Count > 1 ? "Khóa sai hoặc đã bị xóa / hết hạn. Kiểm tra lại khóa vừa dán, hoặc mua khóa khác." : result.Message,
            SuggestBuy = true,
        });
    }

    public const string SlowCheck = "Chưa kiểm tra được: Google trả lời quá lâu hoặc đang quá tải. Khóa đã lưu, cứ thử bấm Bắt đầu.";
}
