using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace Subio.Core.Translation;

/// <summary>
/// 04B/GPT-6: dịch CỤC BỘ không tốn token — gọi server Python (CTranslate2 + NLLB-200)
/// chạy JSON-lines qua stdin/stdout. Model nằm ở %LOCALAPPDATA%\Subio\models\dich-thu, KHÔNG trong Git.
/// Giấy phép: NLLB-200 = CC-BY-NC 4.0 — chỉ dùng cá nhân, không thương mại.
/// </summary>
public interface ILocalEngine : ITranslator
{
    /// <summary>Model + python + script đã sẵn sàng chưa (chưa khởi động process).</summary>
    bool IsAvailable { get; }

    /// <summary>Process server đã sập / lỗi không cứu được — lớp ngoài nên fallback hoặc báo lỗi.</summary>
    bool Broken { get; }
}

/// <summary>
/// Translator đi qua model trên máy (không gọi API trả phí ở bước đầu).
/// Hàng dịch <see cref="TranslationQueue"/> KHÔNG áp rate-limit 14 req/phút của Gemini cho các
/// translator loại này — giới hạn tài nguyên local do chính process server kiểm soát (xem
/// <see cref="LocalTranslator"/>), còn phần fallback API trong <see cref="LocalFirstTranslator"/>
/// tự chiếm suất qua <see cref="TranslationRateLimiter"/> được truyền vào.
/// </summary>
public interface ILocalBackedTranslator : ITranslator { }

/// <summary>
/// Dịch cục bộ qua process python. Chỉ dùng khi <see cref="AppSettings.UseLocalTranslation"/> bật
/// hoặc chế độ chỉ-dịch-trên-máy; mọi lỗi → ném để lớp ngoài fallback / báo lỗi.
/// </summary>
public sealed class LocalTranslator : ILocalEngine, ILocalBackedTranslator, IDisposable
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    private readonly string _python;
    private readonly string _script;
    private readonly string _model;
    private readonly TimeSpan _timeout;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private Process? _proc;
    private StreamWriter? _stdin;
    private StreamReader? _stdout;
    // Founder 30/11: lỗi tạm (server python sập, model chưa nạp xong, nghẽn) trước đây đánh dấu hỏng VĨNH VIỄN
    // → chế độ chỉ-dịch-trên-máy chết luôn tới khi mở lại app. Giờ chỉ "nghỉ" một lúc rồi tự thử lại.
    private long _brokenUntil;
    private const int BrokenCooldownMs = 30_000;

    /// <param name="pythonExe">python của venv-dich (xem tools/dich-tren-may/chuan-bi.ps1).</param>
    /// <param name="serverScript">đường dẫn server.py (thường local-dich\server.py cạnh Subio.exe).</param>
    /// <param name="modelDir">thư mục chứa model.bin (mặc định %LOCALAPPDATA%\Subio\models\dich-thu).</param>
    /// <param name="model">tên thư mục model con, vd "nllb-200-600m".</param>
    /// <param name="timeout">tối đa một request (mặc định 20 s — NLLB ~150–400 ms/câu, chừa biên).</param>
    public LocalTranslator(string pythonExe, string serverScript, string? modelDir = null, string model = "nllb-200-600m",
        TimeSpan? timeout = null)
    {
        _python = pythonExe;
        _script = serverScript;
        _model = model;
        _timeout = timeout ?? TimeSpan.FromSeconds(20);
        modelDir ??= Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Subio", "models", "dich-thu");
        ModelPath = Path.Combine(modelDir, model);
    }

    /// <summary>Thư mục model đầy đủ (chứa model.bin).</summary>
    public string ModelPath { get; }

    /// <summary>Model sẵn sàng chưa: đủ python + script + model.bin + không trong thời gian "nghỉ" sau lỗi. Không khởi động process ở đây.</summary>
    public bool IsAvailable =>
        !Broken
        && File.Exists(_python)
        && File.Exists(_script)
        && File.Exists(Path.Combine(ModelPath, "model.bin"))
        && File.Exists(Path.Combine(ModelPath, "sentencepiece.bpe.model"));

    /// <summary>Process server vừa lỗi — tạm ngừng <see cref="BrokenCooldownMs"/> rồi tự thử lại (tự phục hồi).</summary>
    public bool Broken => Environment.TickCount64 < _brokenUntil;

    public Task<TranslationResult> TranslateAsync(TranslationRequest request, CancellationToken cancellationToken) =>
        throw new NotSupportedException("LocalTranslator chỉ hỗ trợ dịch theo lô.");

    public async Task<BatchTranslationResult> TranslateBatchAsync(BatchTranslationRequest request, CancellationToken cancellationToken)
    {
        if (!IsAvailable) throw new InvalidOperationException("Model dịch cục bộ chưa sẵn sàng.");
        var sw = Stopwatch.StartNew();
        string json = JsonSerializer.Serialize(new { texts = request.Texts, src = request.LanguageCode }, Json);
        string reply;
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            reply = await SendLockedAsync(json + "\n", cancellationToken).ConfigureAwait(false);
        }
        finally { _gate.Release(); }
        using var doc = JsonDocument.Parse(reply);
        var root = doc.RootElement;
        if (root.TryGetProperty("error", out var err))
            throw new InvalidOperationException($"server dich cuc bo: {err.GetString()}");
        var texts = root.GetProperty("translations").EnumerateArray().Select(e => e.GetString() ?? "").ToList();
        if (texts.Count != request.Texts.Count)
            throw new InvalidOperationException($"server dich cuc bo trả {texts.Count}/{request.Texts.Count} câu.");
        return new BatchTranslationResult(texts, 0, 0, 0, sw.Elapsed.TotalMilliseconds, $"{_model}(local)");
    }

    /// <summary>Gửi một dòng JSON, đọc một dòng trả lời. Gọi trong <see cref="_gate"/>.</summary>
    private async Task<string> SendLockedAsync(string payload, CancellationToken ct)
    {
        try
        {
            EnsureStarted();
            _stdin!.WriteLine(payload);
            _stdin.Flush();
            // Đọc có hạn giờ: server treo thì ném lỗi để fallback, không khóa hàng dịch.
            var readTask = _stdout!.ReadLineAsync(ct).AsTask();
            var done = await Task.WhenAny(readTask, Task.Delay(_timeout, ct)).ConfigureAwait(false);
            if (done != readTask)
                throw new TimeoutException($"server dich cuc bo không trả lời trong {_timeout.TotalSeconds:0} s");
            string? line = await readTask.ConfigureAwait(false);
            if (line is null) throw new IOException("server dich cuc bo đã đóng stdout.");
            return line;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Kill(); // lỗi giao thức → dựng lại lần sau; wrapper sẽ fallback API cho request này
            _brokenUntil = Environment.TickCount64 + BrokenCooldownMs;
            throw new InvalidOperationException($"server dich cuc bo lỗi: {ex.Message}", ex);
        }
    }

    private void EnsureStarted()
    {
        if (_proc is { HasExited: false }) return;
        Kill();
        var psi = new ProcessStartInfo
        {
            FileName = _python,
            Arguments = $"\"{_script}\"",
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardInputEncoding = Encoding.UTF8,
        };
        psi.Environment["SUBIO_LOCAL_MODEL"] = _model;
        var p = Process.Start(psi) ?? throw new InvalidOperationException("Không khởi động được python dịch cục bộ.");
        _proc = p;
        _stdin = p.StandardInput;
        _stdout = p.StandardOutput;
        // stderr: hút bỏ để buffer không đầy làm treo server (server.py tự log lỗi request ra stdout).
        _ = Task.Run(async () =>
        {
            try { while (await p.StandardError.ReadLineAsync() is not null) { } }
            catch (Exception) { }
        });
        // Chờ model nạp xong: server in log ra stderr ngay sau Translator(); request đầu tiên sẽ
        // chậm nếu model chưa sẵn — timeout 20 s đủ cho nạp ~1–2 s (int8) + dịch.
    }

    /// <summary>
    /// Chỉ kill ĐÚNG process do Subio khởi tạo (GPT review: không kill hàng loạt python.exe
    /// trên máy — các tiến trình python khác của founder/người dùng không bị ảnh hưởng).
    /// </summary>
    private void Kill()
    {
        try { if (_proc is { HasExited: false }) _proc.Kill(); } catch (Exception) { }
        _proc?.Dispose();
        _proc = null;
        _stdin = null;
        _stdout = null;
    }

    public void Dispose() => Kill();
}

/// <summary>
/// GPT review 04B: thử model cục bộ TRƯỚC, lỗi/không khả dụng → gọi API (Gemini) như cũ.
/// Bản dịch cục bộ không tốn token; API chỉ chạy khi local hỏng — và phần API đó TỰ chiếm suất
/// <see cref="TranslationRateLimiter"/> (rate-limit 14 req/phút chỉ áp cho API thật, không áp
/// cho model trên máy). Chế độ chỉ-dịch-trên-máy dùng thẳng <see cref="LocalTranslator"/>,
/// không qua lớp này.
/// </summary>
public sealed class LocalFirstTranslator : ILocalBackedTranslator, IDisposable
{
    private readonly ILocalEngine _local;
    private readonly ITranslator _api;
    private readonly TranslationRateLimiter? _apiLimiter;

    /// <param name="apiLimiter">rate-limit chung cho phần fallback API; null = không giới hạn (test).</param>
    public LocalFirstTranslator(ILocalEngine local, ITranslator api, TranslationRateLimiter? apiLimiter = null)
    {
        _local = local;
        _api = api;
        _apiLimiter = apiLimiter;
    }

    /// <summary>Số request đã rơi về API sau khi local lỗi (thống kê / báo cáo).</summary>
    public int ApiFallbacks;

    public Task<TranslationResult> TranslateAsync(TranslationRequest request, CancellationToken cancellationToken) =>
        // LocalTranslator không hỗ trợ đơn lẻ — đi thẳng API (đường này hiếm dùng trong queue).
        _apiLimiter is null
            ? _api.TranslateAsync(request, cancellationToken)
            : WithLimit(() => _api.TranslateAsync(request, cancellationToken), cancellationToken);

    public async Task<BatchTranslationResult> TranslateBatchAsync(BatchTranslationRequest request, CancellationToken cancellationToken)
    {
        if (_local.IsAvailable && !_local.Broken)
        {
            try
            {
                var r = await _local.TranslateBatchAsync(request, cancellationToken);
                // Chất lượng phòng thủ: local trả rỗng toàn bộ → coi như không đạt, fallback API.
                if (r.Texts.Any(t => !string.IsNullOrWhiteSpace(t))) return r;
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested)
            {
                Interlocked.Increment(ref ApiFallbacks);
            }
        }
        else Interlocked.Increment(ref ApiFallbacks);

        if (_apiLimiter is null) return await _api.TranslateBatchAsync(request, cancellationToken);
        using (await _apiLimiter.AcquireAsync(cancellationToken))
            return await _api.TranslateBatchAsync(request, cancellationToken);
    }

    private async Task<TranslationResult> WithLimit(Func<Task<TranslationResult>> call, CancellationToken ct)
    {
        using (await _apiLimiter!.AcquireAsync(ct))
            return await call();
    }

    public void Dispose() => (_local as IDisposable)?.Dispose();
}
