using System.Diagnostics;
using Subio.Core;
using Subio.Core.Asr;
using Subio.Core.Diagnostics;
using Subio.Core.Download;
using Subio.Core.Pipeline;
using Subio.Core.Translation;
using Subio.Core.Vad;
using Subio.Windows.Audio;
using Subio.Windows.Sessions;

/// <summary>
/// Chạy thử luồng của app (không có giao diện): bắt tiếng 1 app theo PID hoặc tên, cấu hình y như app
/// (PipelineOptions.Recommended, chọn ngôn ngữ, câu mồi tiếng Trung, lọc chữ bịa), in chữ tạm / chữ chính thức.
/// </summary>
internal static class Live
{
    public static async Task<int> RunAsync(string target, int seconds, string language, string script)
    {
        WhisperRuntime.Configure(preferGpu: true);

        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(30) };
        var downloader = new ModelDownloader(http, AppPaths.Models);
        string vadPath = await downloader.EnsureAsync(ModelCatalog.SileroVad, null, default);
        string whisperPath = await downloader.EnsureAsync(ModelCatalog.WhisperBase, null, default);

        var chinese = script.StartsWith("t", StringComparison.OrdinalIgnoreCase) ? ChineseScript.Traditional : ChineseScript.Simplified;
        using var vad = new SileroVad(vadPath);

        // Mốc 3: chọn model nghe y như app (SenseVoice cho ja/zh/en/ko/auto nếu có model, không thì Whisper).
        var engine = AsrEngineChooser.Choose(language, chinese);
        var senseFiles = engine == AsrEngine.SenseVoice ? await SenseVoiceModel.FindAsync(default) : null;
        if (senseFiles is null) engine = AsrEngine.Whisper;
        ITranscriber whisper = senseFiles is { } sf
            ? new Subio.Core.Asr.SenseVoiceTranscriber(sf.Model, sf.Tokens, language)
            : new WhisperTranscriber(whisperPath, language, RecognitionSettings.DecodeOptions(language, chinese));
        using var disposeAsr = (IDisposable)whisper;
        bool gpu = engine == AsrEngine.Whisper && WhisperRuntime.IsGpuLoaded();
        var options = PipelineOptions.Recommended(PipelineOptions.PartialTextFor(engine, gpu));

        // Có khóa Gemini (đã lưu trong app) thì dịch luôn như app, không lưu bộ nhớ.
        ITranslator? translator = Subio.Windows.Security.ApiKeyStore.HasKey
            ? new AutoGeminiTranslator(GeminiClients.Create(Subio.Windows.Security.ApiKeyStore.ActiveProvider, http, Subio.Windows.Security.ApiKeyStore.Load))
            : null;
        await using var translation = new TranslationQueue(translator, null, engine.ToString());
        var translateMs = new LatencyStats();
        translation.TranslationReady += (_, e) =>
        {
            if (e.Vietnamese is null && e.Error is null) return; // không có khóa và không có trong bộ nhớ
            if (e.Vietnamese is not null) translateMs.Add(e.TotalMs);
            Console.WriteLine($"           dịch #{e.SegmentIndex,-3} ({e.TotalMs:F0} ms{(e.BatchSize > 1 ? $", gộp {e.BatchSize} câu" : "")}{(e.Api is { } a ? ", " + a.Model : "")}) {e.Vietnamese ?? "(lỗi: " + e.Error + ")"}");
        };

        int pid;
        if (!int.TryParse(target, out pid))
        {
            var app = AudioSessionLister.List().FirstOrDefault(a => a.IsPlaying &&
                (a.Name.Contains(target, StringComparison.OrdinalIgnoreCase) ||
                 (a.ExePath ?? "").Contains(target, StringComparison.OrdinalIgnoreCase)));
            if (app is null) { Console.WriteLine($"Không thấy app \"{target}\" đang phát tiếng."); return 3; }
            pid = app.ProcessId;
        }

        Console.WriteLine($"[live] PID {pid}, ngôn ngữ {language}{(language == "zh" ? " (" + chinese + ")" : "")}, " +
                          $"model {engine}, bộ chạy {(gpu ? "card đồ họa (Vulkan)" : "CPU")}, chữ hiện dần {(options.PartialIntervalMs > 0 ? options.PartialIntervalMs + " ms" : "tắt")}, " +
                          $"đoạn tối đa {options.Segmenter.MaxSpeechMs} ms, dịch {(translator is null ? "tắt (chưa có khóa)" : "Gemini tự chọn model, gộp câu")}");

        var capture = new ProcessLoopbackCapture(pid);
        var pipeline = new TranscriptionPipeline(capture, vad, whisper, options);
        long t0 = Stopwatch.GetTimestamp();
        int partials = 0, finals = 0, empties = 0;
        double? firstTextSec = null;
        var latency = new LatencyStats();
        var gate = new object();

        pipeline.TranscriptReady += (_, e) =>
        {
            long now = Stopwatch.GetTimestamp();
            double t = LatencyStats.ElapsedMs(t0, now) / 1000;
            lock (gate)
            {
                if (e.IsPartial) partials++;
                else if (string.IsNullOrWhiteSpace(e.Text)) empties++;
                else { finals++; latency.Add(LatencyStats.ElapsedMs(e.SegmentEndTimestamp, now)); }
                if (!string.IsNullOrWhiteSpace(e.Text)) firstTextSec ??= t;
                Console.WriteLine($"[{t,6:F1} s] {(e.IsPartial ? "tạm " : "chốt")} #{e.SegmentIndex,-3} {e.Text}");
            }
            if (!e.IsPartial && !string.IsNullOrWhiteSpace(e.Text)) translation.Enqueue(e.SegmentIndex, e.Text, language);
        };
        pipeline.Faulted += (_, ex) => Console.WriteLine($"LỖI: {ex.Message}");

        pipeline.Start();
        await Task.Delay(TimeSpan.FromSeconds(seconds));
        await pipeline.DisposeAsync();

        Console.WriteLine($"[live] xong: {finals} đoạn chữ chính thức, {partials} lần chữ tạm, {empties} đoạn rỗng sau lọc; " +
                          $"chữ đầu tiên sau {(firstTextSec is { } f ? f.ToString("F1") + " s" : "–")}; " +
                          $"trễ chữ chính thức TB {(latency.Count > 0 ? latency.Average.ToString("F0") + " ms" : "–")}" +
                          (translator is null ? "" : $"; trễ thêm của bước dịch TB {(translateMs.Count > 0 ? translateMs.Average.ToString("F0") + " ms" : "–")} ({translateMs.Count} câu)"));
        return finals > 0 ? 0 : 4;
    }
}
