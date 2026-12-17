using System.Diagnostics;
using System.Text;
using Subio.Core;
using Subio.Core.Asr;
using Subio.Core.Audio;
using Subio.Core.Diagnostics;
using Subio.Core.Download;
using Subio.Core.Vad;
using Subio.Windows.Audio;
using Subio.Windows.Sessions;

// Cách dùng:
//   Subio.Probe list
//   Subio.Probe capture <pid> <giây> <file.wav>
//   Subio.Probe transcribe <file.wav>
Console.OutputEncoding = Encoding.UTF8;

switch (args.FirstOrDefault())
{
    case "list":
        foreach (var app in AudioSessionLister.List())
            Console.WriteLine($"{app.ProcessId}\t{(app.IsPlaying ? "đang phát" : "đang im")}\t{app.Name}\t{app.ExePath}");
        return 0;

    case "capture" when args.Length == 4:
        return Capture(int.Parse(args[1]), double.Parse(args[2]), args[3]);

    case "transcribe" when args.Length == 2:
        return await TranscribeAsync(args[1]);

    case "ortcheck":
        return await OrtCheckAsync();

    // Việc 10 mục 7: memory-replay <log lượt 1> <log lượt 2>: câu lượt 2 tra trong bộ nhớ gồm MỌI câu lượt 1
    // (giả sử lượt 1 dịch hết), so cách khớp cũ (giống ≥ 90%) và mới (thêm câu gộp / câu nằm trong câu cũ). Không gọi API.
    case "memory-replay" when args.Length == 3:
        return MemoryReplay.Run(args[1], args[2]);

    // live <pid|tên app> <giây> [ngôn ngữ] [simplified|traditional]: chạy luồng của app, in chữ tạm / chữ chính thức.
    case "live" when args.Length >= 3:
        return await Live.RunAsync(args[1], int.Parse(args[2]),
            args.Length > 3 ? args[3] : "auto", args.Length > 4 ? args[4] : "simplified");

    // cer <file đáp án> <file chữ nhận được>: in CER (0..1).
    case "cer" when args.Length == 3:
        Console.WriteLine(CharacterErrorRate.Compute(File.ReadAllText(args[1]), File.ReadAllText(args[2]))
            .ToString("F4", System.Globalization.CultureInfo.InvariantCulture));
        return 0;

    // Giai đoạn 1 (30/11): rearm <pid> <giây> — bắt audio thật, giữa chừng Rearm() rồi kiểm
    // dữ liệu có chảy lại không (kiểm thử re-arm trên nguồn WASAPI thật).
    case "rearm" when args.Length == 3:
        return RearmTest(int.Parse(args[1]), double.Parse(args[2]));

    case "testset":
        return TestSet.Record(args.Length > 1 ? args[1] : "chrome", args.Length > 2 ? int.Parse(args[2]) : 60);

    case "reference":
        return await Bench.MakeReferenceAsync(args.Length > 1 ? args[1] : "cpu");

    // Mốc 3: tải thật model SenseVoice từ GitHub Release công khai vào thư mục tạm (không cần đăng nhập), kiểm SHA-256.
    case "sensevoice-download":
    {
        string dir = args.Length > 1 ? args[1] : Path.Combine(Path.GetTempPath(), "subio-sv-tai-thu");
        if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(30) };
        int last = -1;
        var sw = Stopwatch.StartNew();
        var files = await SenseVoiceModel.EnsureAsync(http, new Progress<double>(p =>
        {
            int pct = (int)(p * 100);
            if (pct / 10 != last / 10) Console.WriteLine($"  {pct}%");
            last = pct;
        }), default, dir);
        Console.WriteLine($"Xong sau {sw.Elapsed.TotalSeconds:F0} s, SHA-256 khớp: {files.Model}, {files.Tokens}");
        Directory.Delete(dir, recursive: true);
        return 0;
    }

    // Việc 08: key-detect [sai-google|sai-shop] → tự nhận loại khóa như app khi bấm Lưu (khóa đã lưu, hoặc khóa sai cố ý). Không in khóa.
    case "key-detect":
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        string mode = args.Length > 1 ? args[1] : "";
        string? key = mode switch
        {
            "sai-google" => "AIzaSy-khoa-sai-co-y-de-thu-0000000000",
            "sai-shop" => "sk-khoa-sai-co-y-de-thu-000000000000",
            _ => Subio.Windows.Security.ApiKeyStore.Load(),
        };
        if (key is null) { Console.WriteLine("Chưa có khóa đã lưu."); return 2; }
        var order = Subio.Core.Translation.KeyProviders.DetectOrder(key);
        var sw = Stopwatch.StartNew();
        var (p, r) = await Subio.Core.Translation.GeminiErrors.DetectAsync(order, async (prov, ct) =>
        {
            var one = new Subio.Core.Translation.AutoGeminiTranslator(Subio.Core.Translation.GeminiClients.Create(prov, http, () => key));
            var res = await Subio.Core.Translation.GeminiErrors.CheckKeyAsync(one, ct);
            Console.WriteLine($"  thử {prov.DisplayName}: dùng được={res.Usable}, khóa sai={res.WrongKey}, model={one.CurrentModel}: {res.Message}");
            return res;
        }, default);
        Console.WriteLine($"{(mode.Length > 0 ? "khóa " + mode : "khóa đã lưu")}: thứ tự thử {string.Join(" → ", order.Select(o => o.DisplayName))}; " +
                          $"kết quả: {p.DisplayName}, dùng được={r.Usable}, gợi ý mua={r.SuggestBuy}, sau {sw.ElapsedMilliseconds} ms: {r.Message}");
        return r.Usable ? 0 : 1;
    }

    // Việc 08: key-text <google|shopaikey|dang-dung> [en,ja,ko,zh] [--rpm=12] [--gia-vao=X --gia-ra=Y --don-vi=VND]
    case "key-text" when args.Length >= 2:
        return await KeyShopTests.TextAsync(args[1],
            args.Length > 2 && !args[2].StartsWith("--") ? args[2].Split(',') : TestSet.Languages.Select(l => l.Code).ToArray(), args.Skip(2));

    // Việc 07: key-check → kiểm tra khóa đã lưu như app làm khi bấm Lưu; key-check sai → thử một khóa sai cố ý (không lưu).
    case "key-check":
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        bool wrong = args.Length > 1 && args[1] == "sai";
        Func<string?> key = wrong ? () => "AIzaSy-khoa-sai-co-y-de-thu-0000000000" : Subio.Windows.Security.ApiKeyStore.Load;
        var auto = new Subio.Core.Translation.AutoGeminiTranslator(Subio.Core.Translation.GeminiClients.Create(
            wrong ? Subio.Core.Translation.KeyProviders.Google : Subio.Windows.Security.ApiKeyStore.ActiveProvider, http, key));
        var sw = Stopwatch.StartNew();
        if (args.Contains("--loi"))
        {
            // In loại lỗi gốc (không in khóa) để đối chiếu với lời báo cho người dùng.
            try { await auto.TranslateAsync(new Subio.Core.Translation.TranslationRequest("Hello.", [], "en"), default); Console.WriteLine("không lỗi"); }
            catch (Exception ex) { Console.WriteLine($"lỗi gốc: {ex.GetType().FullName}: {(ex as Subio.Core.Translation.GeminiException)?.Status} {ex.Message}"); }
            // Gọi thêm 1 lần thẳng model chính để thấy câu lỗi 429 gốc nếu có (không qua lớp tự đổi model).
            try { await new Subio.Core.Translation.GeminiTranslator(new Subio.Core.Translation.GeminiClient(http, key)).TranslateAsync(new Subio.Core.Translation.TranslationRequest("Good morning.", [], "en"), default); Console.WriteLine("lần 2: không lỗi"); }
            catch (Exception ex) { Console.WriteLine($"lần 2 lỗi gốc: {ex.GetType().Name}: {(ex as Subio.Core.Translation.GeminiException)?.Status} {ex.Message}"); }
        }
        var r = await Subio.Core.Translation.GeminiErrors.CheckKeyAsync(auto, default);
        Console.WriteLine($"{(wrong ? "khóa sai cố ý" : "khóa đã lưu")}: dùng được={r.Usable}, sau {sw.ElapsedMilliseconds} ms, model={auto.CurrentModel}: {r.Message}");
        return r.Usable ? 0 : 1;
    }

    // Mốc 3: gemini-text <model> [en,ja,ko,zh] [--rpm=10] / gemini-audio <model> [ja,ko] [--rpm=10]
    case "gemini-text" when args.Length >= 2:
        return await GeminiTests.TextAsync(args[1],
            args.Length > 2 && !args[2].StartsWith("--") ? args[2].Split(',') : TestSet.Languages.Select(l => l.Code).ToArray(), args.Skip(2));

    case "gemini-audio" when args.Length >= 2:
        return await GeminiTests.AudioAsync(args[1],
            args.Length > 2 && !args[2].StartsWith("--") ? args[2].Split(',') : ["ja", "ko"], args.Skip(2));

    // Giai đoạn 1 (30/11): vadbench [file.wav] — so cấu hình VAD hiện tại vs đề xuất trên audio thật.
    case "vadbench":
        return await VadBench.RunAsync(args.Length > 1 ? args[1]
            : Path.Combine(TestSet.Directory, "en.wav"));

    // bench <tên> <model> <cpu|vulkan> <im_lặng_ms> <hiện_dần_ms|0> <đoạn_tối_đa_ms, âm = cắt ở chỗ ngắt> [en,ja,ko,zh]
    case "bench" when args.Length >= 7:
    {
        var rest = args.Skip(7).ToList();
        var langs = rest.Count > 0 && !rest[0].StartsWith("--") ? rest[0].Split(',') : TestSet.Languages.Select(l => l.Code).ToArray();
        var flags = rest.Where(a => a.StartsWith("--"));
        var opts = Bench.WithFlags(new Bench.Options(
            args[1], args[2], args[3], int.Parse(args[4]), int.Parse(args[5]), int.Parse(args[6]), langs), flags);
        return await Bench.RunAsync(opts);
    }

    default:
        Console.WriteLine("Cách dùng: list | capture <pid> <giây> <file.wav> | transcribe <file.wav> | ortcheck | testset [app] [giây]");
        return 2;
}

static int RearmTest(int pid, double seconds)
{
    using var capture = new ProcessLoopbackCapture(pid);
    long before = 0, after = 0;
    bool rearmed = false;
    capture.DataAvailable += (_, _) =>
    {
        if (!rearmed) before++; else after++;
    };
    capture.Start();
    Console.WriteLine($"PID {pid}: định dạng {capture.Format.SampleRate} Hz x {capture.Format.Channels} kênh. Chờ 2 s rồi Rearm…");
    Thread.Sleep(2000);
    var sw = Stopwatch.StartNew();
    ((IAudioSourceRearm)capture).Rearm();
    sw.Stop();
    rearmed = true;
    Console.WriteLine($"Rearm xong sau {sw.ElapsedMilliseconds} ms.");
    Thread.Sleep(TimeSpan.FromSeconds(seconds));
    capture.Stop();
    Console.WriteLine($"Chunk trước rearm: {before}; sau rearm: {after} → {(after > 0 ? "REARM OK" : "REARM THẤT BẠI: không có dữ liệu mới")}");
    return after > 0 ? 0 : 1;
}

static int Capture(int pid, double seconds, string path)
{
    using var capture = new ProcessLoopbackCapture(pid);
    var samples = new List<float>();
    long callbacks = 0;
    capture.DataAvailable += (_, e) => { lock (samples) samples.AddRange(e.Samples); callbacks++; };
    capture.Start();
    Console.WriteLine($"Định dạng: {capture.Format.SampleRate} Hz, {capture.Format.Channels} kênh");
    Thread.Sleep(TimeSpan.FromSeconds(seconds));
    capture.Stop();

    float[] data;
    lock (samples) data = samples.ToArray();
    float peak = data.Length == 0 ? 0 : data.Max(Math.Abs);
    double rms = data.Length == 0 ? 0 : Math.Sqrt(data.Average(s => (double)s * s));
    Console.WriteLine($"Lần nhận dữ liệu: {callbacks}; mẫu: {data.Length}; peak: {peak:F3}; rms: {rms:F4}");
    Wav.Write(path, data, capture.Format);
    Console.WriteLine($"Đã ghi {path}");
    return 0;
}

static async Task<int> TranscribeAsync(string path)
{
    var (samples, format) = Wav.Read(path);
    using var http = new HttpClient();
    var downloader = new ModelDownloader(http, AppPaths.Models);
    string vadPath = await downloader.EnsureAsync(ModelCatalog.SileroVad, null, default);
    Console.WriteLine("Đang tải/nạp Whisper base…");
    string whisperPath = await downloader.EnsureAsync(ModelCatalog.WhisperBase, null, default);

    using var vad = new SileroVad(vadPath);
    using var whisper = new WhisperTranscriber(whisperPath);

    var mono = new StreamingResampler(format).Process(samples);
    // Thêm 1 giây im lặng ở cuối để đoạn cuối được chốt như khi chạy thật.
    mono = mono.Concat(new float[16000]).ToArray();
    var segmenter = new SpeechSegmenter(vad);
    var segments = segmenter.Push(mono).ToList();
    if (segmenter.Flush() is { } last) segments.Add(last);
    Console.WriteLine($"VAD tìm thấy {segments.Count} đoạn có tiếng nói.");

    foreach (var segment in segments)
    {
        long t0 = Stopwatch.GetTimestamp();
        var result = await whisper.TranscribeAsync(segment.Samples, default);
        double ms = LatencyStats.ElapsedMs(t0, Stopwatch.GetTimestamp());
        Console.WriteLine($"[{segment.DurationMs:F0} ms tiếng, Whisper {ms:F0} ms, {result.Language}] {result.Text}");
    }
    return 0;
}

// Chẩn đoán: onnxruntime.dll nào được nạp, phiên bản bao nhiêu.
// Chẩn đoán: đi đúng đường app dùng (SileroVad), rồi in DLL thật sự được nạp và phiên bản.
static async Task<int> OrtCheckAsync()
{
    static void PrintModules()
    {
        foreach (System.Diagnostics.ProcessModule m in Process.GetCurrentProcess().Modules)
        {
            string name = m.ModuleName.ToLowerInvariant();
            if (name.Contains("onnxruntime") || name is "msvcp140.dll" or "vcruntime140.dll" or "vcruntime140_1.dll")
                Console.WriteLine($"  da nap: {m.FileName}  (ban {m.FileVersionInfo.FileVersion})");
        }
    }

    using var http = new HttpClient();
    string vadPath = await new ModelDownloader(http, AppPaths.Models).EnsureAsync(ModelCatalog.SileroVad, null, default);

    Console.WriteLine("Tao SileroVad (nap onnxruntime qua resolver cua app)...");
    Console.Out.Flush();
    using var vad = new SileroVad(vadPath);
    float p = vad.Predict(new float[vad.FrameSize]);
    Console.WriteLine($"SileroVad OK. Xac suat tieng noi cua khung im lang: {p:F3}");
    Console.WriteLine($"OnnxRuntime version: {Microsoft.ML.OnnxRuntime.OrtEnv.Instance().GetVersionString()}");
    PrintModules();

    bool system32 = Process.GetCurrentProcess().Modules.Cast<System.Diagnostics.ProcessModule>()
        .Any(m => m.ModuleName.Equals("onnxruntime.dll", StringComparison.OrdinalIgnoreCase)
               && m.FileName.StartsWith(Environment.SystemDirectory, StringComparison.OrdinalIgnoreCase));
    Console.WriteLine(system32 ? "LOI: dang nap onnxruntime cua System32!" : "Dung: khong nap onnxruntime cua System32.");
    return system32 ? 1 : 0;
}

internal static class Wav
{
    public static void Write(string path, float[] samples, AudioFormat format)
    {
        using var w = new BinaryWriter(File.Create(path));
        int dataBytes = samples.Length * 2;
        w.Write("RIFF"u8); w.Write(36 + dataBytes); w.Write("WAVE"u8);
        w.Write("fmt "u8); w.Write(16); w.Write((short)1); w.Write((short)format.Channels);
        w.Write(format.SampleRate); w.Write(format.SampleRate * format.Channels * 2);
        w.Write((short)(format.Channels * 2)); w.Write((short)16);
        w.Write("data"u8); w.Write(dataBytes);
        foreach (var s in samples) w.Write((short)Math.Clamp(s * 32767f, short.MinValue, short.MaxValue));
    }

    /// <summary>Đọc WAV PCM 16-bit (đủ cho kiểm thử).</summary>
    public static (float[] Samples, AudioFormat Format) Read(string path)
    {
        using var r = new BinaryReader(File.OpenRead(path));
        r.ReadBytes(12);
        int channels = 0, rate = 0, bits = 0;
        while (r.BaseStream.Position < r.BaseStream.Length)
        {
            string id = Encoding.ASCII.GetString(r.ReadBytes(4));
            int size = r.ReadInt32();
            if (id == "fmt ")
            {
                r.ReadInt16(); channels = r.ReadInt16(); rate = r.ReadInt32(); r.ReadInt32(); r.ReadInt16(); bits = r.ReadInt16();
                r.ReadBytes(size - 16);
            }
            else if (id == "data")
            {
                if (bits != 16) throw new NotSupportedException("Chỉ hỗ trợ WAV 16-bit.");
                var samples = new float[size / 2];
                for (int i = 0; i < samples.Length; i++) samples[i] = r.ReadInt16() / 32768f;
                return (samples, new AudioFormat(rate, channels));
            }
            else
            {
                r.ReadBytes(size);
            }
        }
        throw new InvalidDataException("WAV không có khối data.");
    }
}
