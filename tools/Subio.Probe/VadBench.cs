using Subio.Core;
using Subio.Core.Audio;
using Subio.Core.Download;
using Subio.Core.Vad;

/// <summary>
/// Giai đoạn 1 (founder 30/11): so cấu hình VAD trên audio thật (file wav bất kỳ, đã resample 16 kHz).
/// VAD (Silero) không phụ thuộc ngôn ngữ nên file en.wav trong testset dùng được cho mọi ngôn ngữ.
///
/// Cách chạy: dotnet run --project tools/Subio.Probe -c Release -- vadbench [&lt;file.wav&gt;]
/// Mặc định: %LOCALAPPDATA%\Subio\testset\en.wav
/// </summary>
internal static class VadBench
{
    public static async Task<int> RunAsync(string wavPath)
    {
        if (!File.Exists(wavPath))
        {
            Console.WriteLine($"Không thấy file: {wavPath}");
            return 2;
        }
        var (samples, format) = Wav.Read(wavPath);
        var mono = new StreamingResampler(format).Process(samples);
        // Thêm 1 giây im lặng cuối để đoạn cuối được chốt như khi chạy thật.
        mono = mono.Concat(new float[16000]).ToArray();

        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        string vadPath = await new ModelDownloader(http, AppPaths.Models)
            .EnsureAsync(ModelCatalog.SileroVad, null, default);
        Console.WriteLine($"File: {wavPath} — {mono.Length / 16000.0:F1} giây, {format.SampleRate} Hz gốc");

        // Cấu hình hiện tại của app = PipelineOptions.Recommended + mặc định SpeechSegmenterOptions.
        var configs = new (string Name, SpeechSegmenterOptions Opt)[]
        {
            ("hien-tai", new SpeechSegmenterOptions
            {
                MinSilenceMs = 500, MaxSpeechMs = 6000, CutAtSoftestPause = true,
                MinSpeechMs = 150, PadMs = 200,
                StartThreshold = 0.5f, EndThreshold = 0.35f,
                AutoGain = true, AdaptiveThresholds = true,
            }),
            // Đề xuất founder 30/11: VAD 0,25 / im lặng 200 ms / pad 250 ms / min_speech 100 ms.
            // Ngưỡng kết thúc giữ tỉ lệ ~0,7 của ngưỡng bắt đầu (hysteresis) như cấu hình gốc.
            ("de-xuat-0.25", new SpeechSegmenterOptions
            {
                MinSilenceMs = 200, MaxSpeechMs = 6000, CutAtSoftestPause = true,
                MinSpeechMs = 100, PadMs = 250,
                StartThreshold = 0.25f, EndThreshold = 0.175f,
                AutoGain = true, AdaptiveThresholds = true,
            }),
            // Đối chứng: đề xuất nhưng TẮT tăng âm — tách ảnh hưởng của AGC lên VAD.
            ("de-xuat-tat-agc", new SpeechSegmenterOptions
            {
                MinSilenceMs = 200, MaxSpeechMs = 6000, CutAtSoftestPause = true,
                MinSpeechMs = 100, PadMs = 250,
                StartThreshold = 0.25f, EndThreshold = 0.175f,
                AutoGain = false, AdaptiveThresholds = false,
            }),
        };

        Console.WriteLine("cau_hinh\tso_doan\tms_tieng\tms_tb\tdoian_duoi_300ms\tdoian_duoi_1s\ttrung_vi_ms\tp90_ms");
        foreach (var (name, opt) in configs)
        {
            using var vad = new SileroVad(vadPath);
            vad.Reset();
            var seg = new SpeechSegmenter(vad, opt);
            var segments = new List<SpeechSegment>();
            for (int off = 0; off < mono.Length; off += vad.FrameSize)
            {
                int len = Math.Min(vad.FrameSize, mono.Length - off);
                segments.AddRange(seg.Push(mono.AsSpan(off, len)));
            }
            if (seg.Flush() is { } last) segments.Add(last);

            double speechMs = segments.Sum(s => (s.SpeechEndSample - s.SpeechStartSample) * 1000.0 / s.SampleRate);
            var durs = segments.Select(s => s.DurationMs).OrderBy(x => x).ToList();
            double Median(List<double> xs) => xs.Count == 0 ? 0 : xs[xs.Count / 2];
            double P90(List<double> xs) => xs.Count == 0 ? 0 : xs[Math.Min(xs.Count - 1, (int)(xs.Count * 0.9))];
            Console.WriteLine($"{name}\t{segments.Count}\t{speechMs:F0}\t{(segments.Count > 0 ? speechMs / segments.Count : 0):F0}\t" +
                $"{segments.Count(s => s.DurationMs < 300)}\t{segments.Count(s => s.DurationMs < 1000)}\t" +
                $"{Median(durs):F0}\t{P90(durs):F0}");

            // In mốc thời gian từng đoạn để soi bằng mắt (giây).
            Console.WriteLine($"  moc: {string.Join(", ", segments.Take(40).Select(s => $"{s.StartSample / 16000.0:F1}-{s.EndSample / 16000.0:F1}"))}");
        }
        return 0;
    }
}
