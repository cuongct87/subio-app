using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Text;
using Subio.Core;
using Subio.Core.Asr;
using Subio.Core.Audio;
using Subio.Core.Diagnostics;
using Subio.Core.Download;
using Subio.Core.Translation;
using Subio.Core.Vad;
using Subio.Windows.Security;

/// <summary>
/// Mốc 3: đo Gemini trên bộ thử, dùng khóa founder đã lưu trong app (DPAPI). Không in khóa.
///   gemini-text  &lt;model&gt; [en,ja,ko,zh] [--rpm=10]: dịch chữ SenseVoice của từng đoạn (như app), đo trễ, token, tiền.
///   gemini-audio &lt;model&gt; [ja,ko]       [--rpm=10]: gửi thẳng âm thanh từng đoạn, Gemini vừa nghe vừa dịch; so với Whisper base, SenseVoice.
/// Trần âm thanh gửi lên cả Mốc 3: 60 phút (ghi cộng dồn trong testset\gemini-audio-giay.txt).
/// </summary>
internal static class GeminiTests
{
    private const int Rate = 16000;
    private const double AudioBudgetSec = 3600;
    private const double AudioTokensPerSec = 25; // theo trang giá Google
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static string BudgetFile => Path.Combine(TestSet.Directory, "gemini-audio-giay.txt");

    internal sealed record Seg(int Index, float[] Samples, double StartSec, double EndSec);

    internal static async Task<List<Seg>> SegmentsAsync(string code)
    {
        using var http = new HttpClient();
        string vadPath = await new ModelDownloader(http, AppPaths.Models).EnsureAsync(ModelCatalog.SileroVad, null, default);
        using var vad = new SileroVad(vadPath);
        var (raw, format) = Wav.Read(TestSet.WavPath(code));
        var audio = new StreamingResampler(format).Process(raw).Concat(new float[Rate]).ToArray();
        long pushed = 0;
        // Đúng cấu hình app (PipelineOptions.Recommended).
        var segmenter = new SpeechSegmenter(vad, PipelineDefaults(), () => pushed);
        var list = new List<SpeechSegment>();
        for (int off = 0; off < audio.Length; off += vad.FrameSize)
        {
            int len = Math.Min(vad.FrameSize, audio.Length - off);
            pushed = off + len;
            list.AddRange(segmenter.Push(audio.AsSpan(off, len)));
        }
        if (segmenter.Flush() is { } last) list.Add(last);
        return list.Select((s, i) => new Seg(i, s.Samples, s.SpeechStartSample / (double)Rate, s.SpeechEndSample / (double)Rate)).ToList();
    }

    private static SpeechSegmenterOptions PipelineDefaults() => Subio.Core.Pipeline.PipelineOptions.Recommended(true).Segmenter;

    private static int Rpm(IEnumerable<string> flags) =>
        flags.FirstOrDefault(f => f.StartsWith("--rpm=")) is { } f ? int.Parse(f[6..]) : 10;

    private static GeminiClient Client()
    {
        if (!ApiKeyStore.HasKey) throw new InvalidOperationException("Chưa có khóa Gemini: hãy dán khóa vào app Subio và bấm Lưu khóa.");
        return new GeminiClient(new HttpClient { Timeout = TimeSpan.FromSeconds(60) }, ApiKeyStore.Load);
    }

    internal static async Task<Subio.Core.Asr.SenseVoiceTranscriber> SenseAsync(string code)
    {
        var f = await SenseVoiceModel.FindAsync(default) ?? throw new FileNotFoundException("Chưa có model SenseVoice (tools\\tai-sensevoice.ps1).");
        return new Subio.Core.Asr.SenseVoiceTranscriber(f.Model, f.Tokens, code);
    }

    /// <summary>Gọi Gemini, giữ nhịp theo số yêu cầu / phút; gặp 429 (hết hạn mức) thì chờ 30 s thử lại 1 lần.</summary>
    private static async Task<GeminiResponse> CallAsync(Func<Task<GeminiResponse>> call, Stopwatch pace, int rpm)
    {
        double gapMs = 60_000.0 / rpm;
        if (pace.IsRunning && pace.Elapsed.TotalMilliseconds < gapMs) await Task.Delay(TimeSpan.FromMilliseconds(gapMs - pace.Elapsed.TotalMilliseconds));
        pace.Restart();
        try
        {
            return await call();
        }
        catch (GeminiException ex) when (ex.Status == HttpStatusCode.TooManyRequests)
        {
            Console.WriteLine("  429 (hết hạn mức tạm thời): chờ 30 s rồi thử lại một lần.");
            await Task.Delay(30_000);
            pace.Restart();
            return await call();
        }
    }

    // ---------- B3: dịch chữ ----------

    public static async Task<int> TextAsync(string model, string[] langs, IEnumerable<string> flags)
    {
        var client = Client();
        var translator = new GeminiTranslator(client, model);
        int rpm = Rpm(flags);
        var pace = new Stopwatch();
        string outPath = Path.Combine(TestSet.Directory, $"gemini-text-{model}-{string.Join("-", langs)}.tsv");
        await using var tsv = new StreamWriter(outPath, append: false, new UTF8Encoding(false));
        await tsv.WriteLineAsync("ngon_ngu\tdoan\ttre_ms\ttoken_vao\ttoken_ra\ttoken_nghi\tusd\tgoc\tviet");
        Console.WriteLine($"[gemini-text] model={model}, nhịp tối đa {rpm} yêu cầu/phút, chữ gốc = SenseVoice (như app)");

        foreach (string code in langs)
        {
            var segs = await SegmentsAsync(code);
            using var sense = await SenseAsync(code);
            var recent = new Queue<string>();
            var ms = new List<double>();
            int inTok = 0, outTok = 0, thoughtTok = 0;
            decimal usd = 0;
            double audioSec = segs.Count == 0 ? 0 : segs[^1].EndSec;
            int shown = 0;
            foreach (var seg in segs)
            {
                string original = HallucinationFilter.Clean((await sense.TranscribeAsync(seg.Samples, default)).Text, (seg.EndSec - seg.StartSec) * 1000);
                if (string.IsNullOrWhiteSpace(original)) continue;
                var req = new TranslationRequest(original, recent.ToArray(), code);
                recent.Enqueue(original);
                while (recent.Count > TranslationQueue.ContextSize) recent.Dequeue();

                GeminiResponse? r = null;
                string? error = null;
                try { r = await CallAsync(async () => { var t = await translator.TranslateAsync(req, default); return new GeminiResponse(t.Text, t.InputTokens, t.OutputTokens, t.ThoughtTokens, t.ElapsedMs); }, pace, rpm); }
                catch (GeminiException ex) when (IsFatal(ex)) { Console.WriteLine($"  DỪNG: {ex.Message}"); return 3; }
                catch (Exception ex) { error = ex.Message; }
                if (r is null)
                {
                    Console.WriteLine($"  {code} đoạn {seg.Index}: LỖI {error}");
                    if (error?.Contains("429") == true) return 2;
                    continue;
                }
                ms.Add(r.ElapsedMs);
                inTok += r.InputTokens; outTok += r.OutputTokens; thoughtTok += r.ThoughtTokens;
                decimal cost = GeminiPricing.Cost(model, r.InputTokens, 0, r.OutputTokens + r.ThoughtTokens);
                usd += cost;
                await tsv.WriteLineAsync(string.Join('\t', code, seg.Index, r.ElapsedMs.ToString("F0", Inv), r.InputTokens, r.OutputTokens, r.ThoughtTokens,
                    cost.ToString("0.000000", Inv), Clean(original), Clean(r.Text)));
                if (shown++ < 5) Console.WriteLine($"  {code}#{seg.Index}: {original}\n      → {r.Text}");
            }
            var sorted = ms.OrderBy(x => x).ToList();
            double p90 = sorted.Count == 0 ? double.NaN : sorted[Math.Min(sorted.Count - 1, (int)Math.Ceiling(0.9 * sorted.Count) - 1)];
            decimal perHour = audioSec > 0 ? usd / (decimal)audioSec * 3600 : 0;
            Console.WriteLine($"  {code}: {ms.Count} câu, trễ dịch TB {(ms.Count == 0 ? 0 : ms.Average()):F0} ms (p90 {p90:F0}), " +
                              $"token vào/ra/nghĩ {inTok}/{outTok}/{thoughtTok}, ${usd:0.00000} cho {audioSec:F0} s → ước tính ${perHour:0.000}/giờ");
        }
        Console.WriteLine($"Chi tiết: {outPath}");
        return 0;
    }

    // ---------- E: Gemini nghe + dịch một lần gọi ----------

    internal static string AudioInstruction(string code) =>
        $"You are given one short audio clip from a {GeminiTranslator.LanguageName(code)} video. " +
        "First transcribe exactly what is said, in the original language and its normal script. " +
        "Then translate it into natural, concise Vietnamese. Reply in exactly two lines:\n" +
        "ORIGINAL: <transcript>\nVIETNAMESE: <translation>\n" +
        "If there is no speech, leave both empty.";

    internal static (string Original, string Vietnamese) ParseAudioReply(string text)
    {
        string orig = "", vi = "";
        foreach (var line in text.Split('\n'))
        {
            var l = line.Trim();
            if (l.StartsWith("ORIGINAL:", StringComparison.OrdinalIgnoreCase)) orig = l[9..].Trim();
            else if (l.StartsWith("VIETNAMESE:", StringComparison.OrdinalIgnoreCase)) vi = l[11..].Trim();
        }
        return (orig, vi);
    }

    private static byte[] WavBytes(float[] samples)
    {
        string tmp = Path.GetTempFileName();
        try
        {
            Wav.Write(tmp, samples, new AudioFormat(Rate, 1));
            return File.ReadAllBytes(tmp);
        }
        finally
        {
            File.Delete(tmp);
        }
    }

    public static async Task<int> AudioAsync(string model, string[] langs, IEnumerable<string> flags)
    {
        var client = Client();
        int rpm = Rpm(flags);
        var pace = new Stopwatch();
        double used = File.Exists(BudgetFile) ? double.Parse(File.ReadAllText(BudgetFile).Trim(), Inv) : 0;
        Bench.SelectBackend("vulkan");
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(30) };
        string whisperPath = await new ModelDownloader(http, AppPaths.Models).EnsureAsync(ModelCatalog.WhisperBase, null, default);
        string outPath = Path.Combine(TestSet.Directory, $"gemini-audio-{model}-{string.Join("-", langs)}.tsv");
        await using var tsv = new StreamWriter(outPath, append: false, new UTF8Encoding(false));
        await tsv.WriteLineAsync("ngon_ngu\tdoan\tgiay\ttre_ms\ttoken_vao\ttoken_ra\tusd\twhisper_base\tsensevoice\tgemini_goc\tgemini_viet");
        Console.WriteLine($"[gemini-audio] model={model}, đã dùng {used:F0}/{AudioBudgetSec:F0} giây âm thanh trong Mốc 3");

        foreach (string code in langs)
        {
            var segs = await SegmentsAsync(code);
            double need = segs.Sum(s => s.Samples.Length / (double)Rate);
            if (used + need > AudioBudgetSec)
            {
                Console.WriteLine($"  DỪNG: gửi thêm {need:F0} s sẽ vượt trần 60 phút (đã dùng {used:F0} s).");
                return 2;
            }
            using var sense = await SenseAsync(code);
            using var whisper = new WhisperTranscriber(whisperPath, code, RecognitionSettings.DecodeOptions(code, ChineseScript.Simplified));
            string reference = File.Exists(Bench.RefPath(code)) ? File.ReadAllText(Bench.RefPath(code)) : "";
            var gem = new List<string>(); var sv = new List<string>(); var wb = new List<string>();
            var ms = new List<double>();
            int inTok = 0, outTok = 0;
            decimal usd = 0;
            double sentSec = 0;
            int shown = 0;
            foreach (var seg in segs)
            {
                double dur = seg.Samples.Length / (double)Rate;
                double speechMs = (seg.EndSec - seg.StartSec) * 1000;
                string w = HallucinationFilter.Clean((await whisper.TranscribeAsync(seg.Samples, default)).Text, speechMs);
                string s = HallucinationFilter.Clean((await sense.TranscribeAsync(seg.Samples, default)).Text, speechMs);
                byte[] wav = WavBytes(seg.Samples);
                GeminiResponse r;
                try
                {
                    r = await CallAsync(() => client.GenerateAsync(model, AudioInstruction(code),
                        [new GeminiAudio(wav, "audio/wav"), new GeminiText("Transcribe and translate this clip.")], 1024, default), pace, rpm);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"  {code} đoạn {seg.Index}: LỖI {ex.Message}");
                    if (ex is GeminiException g && IsFatal(g)) { Console.WriteLine("  DỪNG (lỗi không thử lại được)."); return 3; }
                    used += dur; sentSec += dur;
                    File.WriteAllText(BudgetFile, used.ToString("F1", Inv));
                    if (ex is GeminiException { Status: HttpStatusCode.TooManyRequests }) return 2;
                    continue;
                }
                used += dur; sentSec += dur;
                File.WriteAllText(BudgetFile, used.ToString("F1", Inv));
                var (orig, vi) = ParseAudioReply(r.Text);
                int audioTok = (int)Math.Round(dur * AudioTokensPerSec);
                int textTok = Math.Max(0, r.InputTokens - audioTok);
                decimal cost = GeminiPricing.Cost(model, textTok, Math.Min(audioTok, r.InputTokens), r.OutputTokens + r.ThoughtTokens);
                usd += cost; inTok += r.InputTokens; outTok += r.OutputTokens + r.ThoughtTokens;
                ms.Add(r.ElapsedMs);
                gem.Add(orig); sv.Add(s); wb.Add(w);
                await tsv.WriteLineAsync(string.Join('\t', code, seg.Index, dur.ToString("F1", Inv), r.ElapsedMs.ToString("F0", Inv), r.InputTokens,
                    r.OutputTokens + r.ThoughtTokens, cost.ToString("0.000000", Inv), Clean(w), Clean(s), Clean(orig), Clean(vi)));
                if (shown++ < 5)
                    Console.WriteLine($"  {code}#{seg.Index} ({dur:F1} s, {r.ElapsedMs:F0} ms)\n      Whisper base: {w}\n      SenseVoice:   {s}\n      Gemini:       {orig}\n      Gemini dịch:  {vi}");
            }
            string Cer(List<string> xs) => reference.Length == 0 ? "?" : CharacterErrorRate.Format(CharacterErrorRate.Compute(reference, string.Join(" ", xs)));
            decimal perHour = sentSec > 0 ? usd / (decimal)sentSec * 3600 : 0;
            Console.WriteLine($"  {code}: {ms.Count} đoạn, {sentSec:F0} s âm thanh, trễ TB {(ms.Count == 0 ? 0 : ms.Average()):F0} ms, token vào/ra {inTok}/{outTok}, " +
                              $"${usd:0.00000} → ước tính ${perHour:0.000}/giờ âm thanh nói. CER (so đáp án large-v3-turbo): Gemini {Cer(gem)}, SenseVoice {Cer(sv)}, Whisper base {Cer(wb)}");
        }
        Console.WriteLine($"Đã dùng {used:F0}/{AudioBudgetSec:F0} giây âm thanh. Chi tiết: {outPath}");
        return 0;
    }

    /// <summary>Lỗi 4xx (trừ 429): sai model, sai khóa, sai yêu cầu. Thử tiếp chỉ tốn lượt gọi.</summary>
    private static bool IsFatal(GeminiException ex) =>
        ex.Status is { } s && (int)s >= 400 && (int)s < 500 && s != HttpStatusCode.TooManyRequests;

    private static string Clean(string s) => s.Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ');
}
