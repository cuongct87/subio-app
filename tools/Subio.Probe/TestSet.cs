using Subio.Core;
using Subio.Core.Audio;
using Subio.Windows.Audio;
using Subio.Windows.Sessions;

/// <summary>
/// Mốc 2, Bước 1: ghi bộ thử cố định 4 ngôn ngữ từ một app (mặc định Chrome).
/// File lưu ở %LOCALAPPDATA%\Subio\testset, KHÔNG đưa lên Git (tiếng của video người khác).
/// </summary>
internal static class TestSet
{
    public static readonly (string Code, string Name)[] Languages =
        [("en", "tiếng Anh"), ("ja", "tiếng Nhật"), ("ko", "tiếng Hàn"), ("zh", "tiếng Trung")];

    public static string Directory => Path.Combine(AppPaths.Root, "testset");

    public static string WavPath(string code) => Path.Combine(Directory, $"{code}.wav");

    public static int Record(string appName, int seconds)
    {
        System.IO.Directory.CreateDirectory(Directory);
        Console.WriteLine("=== Subio – ghi bộ thử Mốc 2 ===");
        Console.WriteLine($"Mỗi ngôn ngữ ghi {seconds} giây tiếng của app \"{appName}\".");
        Console.WriteLine("Chọn video có người nói rõ, ít nhạc nền. Nên bỏ qua quảng cáo trước khi bấm Enter.");
        Console.WriteLine($"File lưu ở: {Directory}");
        Console.WriteLine();

        foreach (var (code, name) in Languages)
        {
            while (true)
            {
                if (File.Exists(WavPath(code)))
                {
                    Console.Write($"Đã có file {name}. Ghi lại? (c = có, Enter = giữ nguyên): ");
                    if (!string.Equals(Console.ReadLine()?.Trim(), "c", StringComparison.OrdinalIgnoreCase)) break;
                }

                Console.WriteLine($"--> Mở video {name} trong {appName}, cho chạy, rồi bấm Enter.");
                if (Console.ReadLine() is null) return 1; // Không có bàn phím (chạy tự động): thoát, không lặp mãi.

                var app = FindApp(appName);
                if (app is null)
                {
                    Console.WriteLine($"Không thấy {appName} đang phát tiếng. Kiểm tra video đã chạy và không tắt tiếng.");
                    continue;
                }

                var (samples, format) = Capture(app.ProcessId, seconds);
                double rms = samples.Length == 0 ? 0 : Math.Sqrt(samples.Average(s => (double)s * s));
                double secondsGot = samples.Length / (double)(format.SampleRate * format.Channels);
                Console.WriteLine($"    Đã ghi {secondsGot:F0} giây, độ lớn tiếng (rms) {rms:F3}.");

                if (rms < 0.005)
                {
                    Console.WriteLine("    Tiếng quá nhỏ hoặc im lặng. Tăng âm lượng video (không phải loa máy) rồi ghi lại.");
                    continue;
                }

                Wav.Write(WavPath(code), samples, format);
                Console.WriteLine($"    Đã lưu {WavPath(code)}");
                Console.WriteLine();
                break;
            }
        }

        Console.WriteLine("Xong. Bấm Enter để đóng cửa sổ này, rồi nhắn Kiro: \"Đã ghi xong bộ thử\".");
        Console.ReadLine();
        return 0;
    }

    private static AudioApp? FindApp(string appName) =>
        AudioSessionLister.List()
            .Where(a => a.IsPlaying)
            .FirstOrDefault(a =>
                (a.ExePath is not null && Path.GetFileNameWithoutExtension(a.ExePath).Contains(appName, StringComparison.OrdinalIgnoreCase))
                || a.Name.Contains(appName, StringComparison.OrdinalIgnoreCase));

    private static (float[] Samples, AudioFormat Format) Capture(int pid, int seconds)
    {
        using var capture = new ProcessLoopbackCapture(pid);
        var samples = new List<float>();
        capture.DataAvailable += (_, e) => { lock (samples) samples.AddRange(e.Samples); };
        capture.Start();
        for (int i = seconds; i > 0; i--)
        {
            Console.Write($"\r    Đang ghi... còn {i,3} giây ");
            Thread.Sleep(1000);
        }
        Console.WriteLine();
        capture.Stop();
        lock (samples) return (samples.ToArray(), capture.Format);
    }
}
