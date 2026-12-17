using System.Diagnostics;
using System.Globalization;
using System.Text;
using Subio.Core;
using Subio.Core.Asr;
using Subio.Core.Audio;
using Subio.Core.Diagnostics;
using Subio.Core.Download;
using Subio.Core.Vad;
using Whisper.net.LibraryLoader;

/// <summary>
/// Mốc 2: tạo đáp án và đo từng cấu hình trên bộ thử cố định.
///
/// Cách đo (đồng hồ ảo): VAD chạy trên cả file trước để biết mỗi đoạn bắt đầu / kết thúc ở giây thứ mấy.
/// Sau đó mô phỏng app chạy theo thời gian thực: một luồng Whisper duy nhất, đoạn nào chốt xong thì
/// đưa vào hàng chờ; thời gian Whisper chạy là thời gian ĐO THẬT trên máy. Nhờ vậy đo nhanh hơn
/// phát lại thật mà vẫn tính đúng cả thời gian xếp hàng khi Whisper chạy không kịp.
/// </summary>
internal static class Bench
{
    private const int Rate = 16000;
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static string RefPath(string code) => Path.Combine(TestSet.Directory, $"{code}.ref.txt");

    public static string ResultsCsv => Path.Combine(TestSet.Directory, "ket-qua.csv");

    /// <summary>Chọn bộ chạy Whisper. Phải gọi trước khi tạo WhisperFactory đầu tiên.</summary>
    public static void SelectBackend(string backend)
    {
        switch (backend)
        {
            case "cpu":
                RuntimeOptions.RuntimeLibraryOrder = [RuntimeLibrary.Cpu];
                break;
            case "vulkan":
                // Thử Vulkan trước; máy không có / lỗi thì tự quay về CPU.
                RuntimeOptions.RuntimeLibraryOrder = [RuntimeLibrary.Vulkan, RuntimeLibrary.Cpu];
                break;
            default:
                throw new ArgumentException("backend phải là cpu hoặc vulkan");
        }
    }

    /// <summary>Bộ chạy Whisper thật sự được nạp (đọc từ danh sách DLL của tiến trình).</summary>
    public static string LoadedBackend()
    {
        var names = Process.GetCurrentProcess().Modules.Cast<ProcessModule>()
            .Select(m => m.FileName.ToLowerInvariant()).ToList();
        if (names.Any(n => n.Contains("ggml-vulkan") || n.Contains(@"\vulkan\"))) return "vulkan";
        if (names.Any(n => n.Contains("whisper") || n.Contains("ggml"))) return "cpu";
        return "?";
    }

    private static async Task<string> EnsureModelAsync(ModelInfo model)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(30) };
        var downloader = new ModelDownloader(http, AppPaths.Models);
        int last = -1;
        var progress = new Progress<double>(p =>
        {
            int pct = (int)(p * 100);
            if (pct / 10 != last / 10) Console.WriteLine($"  tải {model.DisplayName}: {pct}%");
            last = pct;
        });
        return await downloader.EnsureAsync(model, progress, default);
    }

    private static float[] LoadMono16k(string code)
    {
        var (samples, format) = Wav.Read(TestSet.WavPath(code));
        return new StreamingResampler(format).Process(samples);
    }

    // ---------- Đáp án ----------

    public static async Task<int> MakeReferenceAsync(string backend)
    {
        SelectBackend(backend);
        // Đáp án: large-v3-turbo bản đầy đủ (không nén), chạy 1 lần trên cả file.
        string modelPath = await EnsureModelAsync(ModelCatalog.WhisperLargeV3Turbo);
        foreach (var (code, name) in TestSet.Languages)
        {
            var audio = LoadMono16k(code);
            // Ép đúng ngôn ngữ cho đáp án (không để model tự đoán).
            using var whisper = new WhisperTranscriber(modelPath, code);
            var sw = Stopwatch.StartNew();
            var result = await whisper.TranscribeAsync(audio, default);
            sw.Stop();
            File.WriteAllText(RefPath(code), result.Text, new UTF8Encoding(false));
            Console.WriteLine($"{code}: {audio.Length / (double)Rate:F0} giây tiếng, large-v3-turbo chạy {sw.Elapsed.TotalSeconds:F0} giây, " +
                              $"{CharacterErrorRate.Normalize(result.Text).Length} ký tự, bộ chạy {LoadedBackend()}");
        }
        return 0;
    }

    // ---------- Đo một cấu hình ----------

    /// <param name="MaxSpeechMs">Đoạn dài nhất (Mốc 1: 15000, không cắt mềm). Âm = cắt ở chỗ ngắt nhỏ nhất.</param>
    /// <param name="FixedLanguage">true = báo trước ngôn ngữ của file cho Whisper (người dùng chọn sẵn); false = tự đoán như Mốc 1.</param>
    /// <param name="PromptKey">zhs / zht: câu mồi chữ giản thể / phồn thể (chỉ áp cho tiếng Trung).</param>
    /// <param name="AutoGain">29/11: bật cân bằng âm lượng tự động + ngưỡng VAD thích ứng (hành vi app mới). Tắt = "trước".</param>
    /// <param name="AsrBypassGain">30/11 (BAO-CAO §7): VAD nghe bản đã tăng âm, ASR nghe bản gốc. Cờ --asrraw.</param>
    public sealed record Options(string Name, string Model, string Backend, int SilenceMs, int StreamMs, int MaxSpeechMs, string[] Languages,
        bool FixedLanguage = false, bool NoContext = false, float? Temperature = null, int BeamSize = 0, string? PromptKey = null,
        bool AutoGain = false, bool AsrBypassGain = false);

    /// <summary>Câu mồi tiếng Trung (theo ý Gemini, để ép kiểu chữ).</summary>
    private static readonly Dictionary<string, string> Prompts = new()
    {
        ["zhs"] = "以下是普通话的句子，使用简体中文。",
        ["zht"] = "以下是國語的句子，使用繁體中文。",
    };

    /// <summary>Đọc các cờ tùy chọn: --fixed --noctx --temp=0 --beam=2 --prompt=zhs.</summary>
    public static Options WithFlags(Options o, IEnumerable<string> flags)
    {
        foreach (var f in flags)
        {
            if (f == "--fixed") o = o with { FixedLanguage = true };
            else if (f == "--noctx") o = o with { NoContext = true };
            else if (f.StartsWith("--temp=")) o = o with { Temperature = float.Parse(f[7..], Inv) };
            else if (f.StartsWith("--beam=")) o = o with { BeamSize = int.Parse(f[7..]) };
            else if (f.StartsWith("--prompt=")) o = o with { PromptKey = f[9..] };
            else if (f == "--agc") o = o with { AutoGain = true };
            else if (f == "--asrraw") o = o with { AsrBypassGain = true };
            else throw new ArgumentException($"Cờ không hiểu: {f}");
        }
        return o;
    }

    private sealed record Job(int Segment, bool IsFinal, double StartSec, double EndSec, string Text);

    public static async Task<int> RunAsync(Options o)
    {
        SelectBackend(o.Backend);
        bool isSense = o.Model == "sense";
        // Mốc 3: "sense-app" = đúng mã SenseVoice của app (Subio.Core) + file model tự chuyển trên GitHub Actions.
        bool isSenseApp = o.Model == "sense-app";
        (string Model, string Tokens) senseFiles = ("", "");
        string modelPath = "";
        long modelBytes;
        if (isSenseApp)
        {
            senseFiles = await SenseVoiceModel.FindAsync(default)
                ?? throw new FileNotFoundException($"Chưa có model SenseVoice đúng SHA-256 trong {SenseVoiceModel.Directory}. Chạy tools\\tai-sensevoice.ps1.");
            modelBytes = SenseVoiceModel.Model.ExpectedBytes;
        }
        else if (isSense)
        {
#if SENSE
            modelBytes = await SenseVoiceTranscriber.EnsureModelAsync();
#else
            throw new NotSupportedException("Model sense chỉ có trong Subio.ProbeSense.");
#endif
        }
        else
        {
            var modelInfo = ModelCatalog.WhisperByName(o.Model);
            modelPath = await EnsureModelAsync(modelInfo);
            modelBytes = modelInfo.ExpectedBytes;
        }
        string vadPath = await EnsureModelAsync(ModelCatalog.SileroVad);

        using var vad = new SileroVad(vadPath);
        using var gpu = new GpuSampler();

        bool header = !File.Exists(ResultsCsv);
        await using var csv = new StreamWriter(ResultsCsv, append: true, new UTF8Encoding(false));
        if (header)
            await csv.WriteLineAsync("cau_hinh,ngon_ngu,model,backend,im_lang_ms,hien_dan_ms,doan_toi_da_ms,so_doan,doan_ngan_duoi_1s,tre_chu_dau_tb_ms,tre_cau_tb_ms,tre_cau_p90_ms,ti_le_ban,cpu_khi_chay_pct,gpu_khi_chay_pct,cer,ngon_ngu_doan_sai,thoi_gian_chay_s");

        foreach (string code in o.Languages)
        {
            var decode = new WhisperDecodeOptions
            {
                NoContext = o.NoContext,
                Temperature = o.Temperature,
                BeamSize = o.BeamSize,
                Prompt = code == "zh" && o.PromptKey is { } pk ? Prompts[pk] : null,
            };
            string asrLang = o.FixedLanguage ? code : "auto";
#if SENSE
            ITranscriber whisper = isSenseApp
                ? new Subio.Core.Asr.SenseVoiceTranscriber(senseFiles.Model, senseFiles.Tokens, asrLang)
                : isSense
                ? new SenseVoiceTranscriber(asrLang)
                : new WhisperTranscriber(modelPath, asrLang, decode);
#else
            ITranscriber whisper = isSenseApp
                ? new Subio.Core.Asr.SenseVoiceTranscriber(senseFiles.Model, senseFiles.Tokens, asrLang)
                : new WhisperTranscriber(modelPath, asrLang, decode);
#endif
            using var disposeWhisper = (IDisposable)whisper;

            // Chạy nóng một lần để lần đo đầu không tính thời gian nạp model.
            await whisper.TranscribeAsync(new float[Rate], default);
            string loaded = isSense || isSenseApp ? "cpu-sherpa" : LoadedBackend();
            Console.WriteLine($"[{o.Name}] model={o.Model} ({modelBytes / 1e6:F0} MB) backend yêu cầu={o.Backend}, " +
                              $"thật sự={loaded}, im lặng={o.SilenceMs} ms, chữ hiện dần={(o.StreamMs > 0 ? o.StreamMs + " ms" : "không")}, " +
                              $"đoạn tối đa={Math.Abs(o.MaxSpeechMs)} ms{(o.MaxSpeechMs < 0 ? " (cắt ở chỗ ngắt)" : "")}, " +
                              $"ngôn ngữ={(o.FixedLanguage ? code + " (chọn sẵn)" : "tự đoán")}, no_context={o.NoContext}, " +
                              $"temperature={(o.Temperature?.ToString(Inv) ?? "mặc định 0.2")}, beam={(o.BeamSize > 1 ? o.BeamSize : 1)}, " +
                              $"prompt={(decode.Prompt ?? "không")}, agc={o.AutoGain}");

            var audio = LoadMono16k(code);
            audio = audio.Concat(new float[Rate]).ToArray(); // 1 giây im lặng cuối để chốt đoạn cuối
            string reference = File.Exists(RefPath(code)) ? File.ReadAllText(RefPath(code)) : "";

            // 1) VAD trên cả file, đồng hồ = vị trí mẫu.
            vad.Reset();
            long pushed = 0;
            var segOpts = new SpeechSegmenterOptions
            {
                MinSilenceMs = o.SilenceMs,
                MaxSpeechMs = Math.Abs(o.MaxSpeechMs),
                CutAtSoftestPause = o.MaxSpeechMs < 0,
                // --agc bật cả hai: tăng âm lời nhỏ (AutoGain) + ngưỡng VAD thích ứng (AdaptiveThresholds).
                AutoGain = o.AutoGain,
                AdaptiveThresholds = o.AutoGain,
                AsrBypassGain = o.AsrBypassGain,
            };
            var segmenter = new SpeechSegmenter(vad, segOpts, () => pushed);
            var segments = new List<SpeechSegment>();
            for (int off = 0; off < audio.Length; off += vad.FrameSize)
            {
                int len = Math.Min(vad.FrameSize, audio.Length - off);
                pushed = off + len;
                segments.AddRange(segmenter.Push(audio.AsSpan(off, len)));
            }
            if (segmenter.Flush() is { } last) segments.Add(last);

            // 2) Mô phỏng thời gian thực với thời gian Whisper đo thật.
            var jobs = new List<Job>();
            var finalText = new string?[segments.Count];
            var wrongLang = 0;
            double t = 0, busy = 0;
            var lastPartialAt = new double[segments.Count];
            Array.Fill(lastPartialAt, double.NegativeInfinity);
            var cpuBefore = Process.GetCurrentProcess().TotalProcessorTime;
            gpu.Reset();

            while (true)
            {
                int next = Array.FindIndex(finalText, x => x is null);
                if (next < 0) break;
                var seg = segments[next];
                double emitSec = seg.EndTimestamp / (double)Rate;

                if (emitSec <= t)
                {
                    var (text, lang, dur) = await TimedAsync(whisper, seg.Samples, gpu);
                    t += dur; busy += dur;
                    finalText[next] = text;
                    if (!string.IsNullOrEmpty(lang) && lang != code) wrongLang++;
                    jobs.Add(new Job(next, true, t - dur, t, text));
                    continue;
                }

                // Đoạn `next` đang được nói. Chữ hiện dần: chạy Whisper trên phần đã nói tới giây t.
                double segStartSec = seg.StartSample / (double)Rate;
                double speechStartSec = seg.SpeechStartSample / (double)Rate;
                if (o.StreamMs > 0 && t >= segStartSec && t - speechStartSec >= 0.5
                    && t - lastPartialAt[next] >= o.StreamMs / 1000.0)
                {
                    int from = (int)seg.StartSample;
                    int to = Math.Min(audio.Length, (int)(t * Rate));
                    lastPartialAt[next] = t;
                    var (text, _, dur) = await TimedAsync(whisper, audio[from..to], gpu);
                    t += dur; busy += dur;
                    jobs.Add(new Job(next, false, t - dur, t, text));
                    continue;
                }

                // Không có việc: nhảy tới sự kiện kế tiếp.
                double wake = emitSec;
                if (o.StreamMs > 0)
                {
                    double canPartial = Math.Max(Math.Max(segStartSec, speechStartSec + 0.5), lastPartialAt[next] + o.StreamMs / 1000.0);
                    if (canPartial > t) wake = Math.Min(wake, canPartial);
                }
                t = Math.Max(t, wake);
            }

            var cpuUsed = Process.GetCurrentProcess().TotalProcessorTime - cpuBefore;

            // 3) Chỉ số.
            var firstLatency = new List<double>();
            var finalLatency = new List<double>();
            for (int i = 0; i < segments.Count; i++)
            {
                if (string.IsNullOrWhiteSpace(finalText[i])) continue;
                double speechStart = segments[i].SpeechStartSample / (double)Rate;
                double speechEnd = segments[i].SpeechEndSample / (double)Rate;
                double firstShown = jobs.Where(j => j.Segment == i && !string.IsNullOrWhiteSpace(j.Text)).Min(j => j.EndSec);
                double finalShown = jobs.Single(j => j.Segment == i && j.IsFinal).EndSec;
                firstLatency.Add((firstShown - speechStart) * 1000);
                finalLatency.Add((finalShown - speechEnd) * 1000);
            }

            string hyp = string.Join(" ", finalText.Where(x => !string.IsNullOrWhiteSpace(x)));
            File.WriteAllText(Path.Combine(TestSet.Directory, $"{code}.{o.Name}.hyp.txt"), hyp, new UTF8Encoding(false));
            double cer = reference.Length > 0 ? CharacterErrorRate.Compute(reference, hyp) : double.NaN;

            double audioSec = audio.Length / (double)Rate;
            double busyRatio = busy / audioSec;
            double cpuPct = busy > 0 ? cpuUsed.TotalSeconds / busy / Environment.ProcessorCount * 100 : 0;
            int shortSegs = segments.Count(s => s.DurationMs < 1000);
            double p90 = Percentile(finalLatency, 0.9);

            Console.WriteLine($"  {code}: {segments.Count} đoạn ({shortSegs} đoạn <1 s), trễ chữ đầu {Avg(firstLatency):F0} ms, " +
                              $"trễ câu {Avg(finalLatency):F0} ms (p90 {p90:F0}), bận {busyRatio * 100:F0}% thời gian, " +
                              $"CPU {cpuPct:F0}%, GPU {gpu.Average:F0}%, CER {CharacterErrorRate.Format(cer)}, đoán sai ngôn ngữ {wrongLang} đoạn");

            await csv.WriteLineAsync(string.Join(',',
                o.Name, code, o.Model, loaded, o.SilenceMs, o.StreamMs, o.MaxSpeechMs, segments.Count, shortSegs,
                F(Avg(firstLatency)), F(Avg(finalLatency)), F(p90), (busyRatio).ToString("F2", Inv),
                F(cpuPct), F(gpu.Average), (cer).ToString("F4", Inv), wrongLang, busy.ToString("F0", Inv)));
            await csv.FlushAsync();
        }
        return 0;
    }

    private static async Task<(string Text, string? Lang, double Seconds)> TimedAsync(ITranscriber whisper, float[] samples, GpuSampler gpu)
    {
        gpu.Running = true;
        long t0 = Stopwatch.GetTimestamp();
        var r = await whisper.TranscribeAsync(samples, default);
        double sec = LatencyStats.ElapsedMs(t0, Stopwatch.GetTimestamp()) / 1000.0;
        gpu.Running = false;
        return (r.Text, r.Language, sec);
    }

    private static double Avg(List<double> xs) => xs.Count == 0 ? double.NaN : xs.Average();

    private static double Percentile(List<double> xs, double p)
    {
        if (xs.Count == 0) return double.NaN;
        var sorted = xs.OrderBy(x => x).ToList();
        return sorted[Math.Min(sorted.Count - 1, (int)Math.Ceiling(p * sorted.Count) - 1)];
    }

    private static string F(double x) => double.IsNaN(x) ? "" : x.ToString("F0", Inv);
}

/// <summary>Đọc % dùng card đồ họa của chính tiến trình này (bộ đếm "GPU Engine" của Windows), chỉ khi Whisper đang chạy.</summary>
internal sealed class GpuSampler : IDisposable
{
    private readonly Timer _timer;
    private readonly string _pidTag = $"pid_{Environment.ProcessId}_";
    private List<PerformanceCounter> _counters = new();
    private DateTime _lastScan = DateTime.MinValue;
    private double _sum;
    private int _count;

    public GpuSampler() => _timer = new Timer(_ => Sample(), null, 250, 250);

    public volatile bool Running;

    public double Average => _count == 0 ? 0 : _sum / _count;

    public void Reset() { _sum = 0; _count = 0; }

    private void Sample()
    {
        if (!Running) return;
        try
        {
            if ((DateTime.UtcNow - _lastScan).TotalSeconds > 5)
            {
                _lastScan = DateTime.UtcNow;
                foreach (var c in _counters) c.Dispose();
                _counters = new PerformanceCounterCategory("GPU Engine").GetInstanceNames()
                    .Where(n => n.Contains(_pidTag))
                    .Select(n => new PerformanceCounter("GPU Engine", "Utilization Percentage", n, readOnly: true))
                    .ToList();
                foreach (var c in _counters) c.NextValue();
                return;
            }
            // Mỗi engine (3D, Compute…) có bộ đếm riêng; lấy engine bận nhất.
            double max = _counters.Count == 0 ? 0 : _counters.Max(c => c.NextValue());
            _sum += Math.Min(100, max);
            _count++;
        }
        catch (Exception)
        {
            // Máy không có bộ đếm GPU: bỏ qua, báo 0%.
        }
    }

    public void Dispose()
    {
        _timer.Dispose();
        foreach (var c in _counters) c.Dispose();
    }
}
