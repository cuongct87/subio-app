using System.Diagnostics;
using System.Globalization;
using System.Text;
using Subio.Core.Asr;
using Subio.Core.Translation;
using Subio.Windows.Security;

/// <summary>
/// Việc 08: đo tốc độ + chất lượng dịch theo nơi bán khóa, trên cùng bộ câu B3 (chữ gốc SenseVoice, 4 tiếng) của Mốc 3 / việc 06.
///   key-text &lt;google|shopaikey|dang-dung&gt; [en,ja,ko,zh] [--rpm=12] [--gia-vao=X] [--gia-ra=Y] [--don-vi=VND]
/// Dịch giống app: bộ dịch tự chọn model (<see cref="AutoGeminiTranslator"/>), 3 câu ngữ cảnh, mỗi câu một lần gọi, lần lượt.
/// Khóa đọc từ khóa đã lưu trong app cho nơi đó (DPAPI). Không in khóa.
/// Giá: shop không có bảng giá đọc được tự động (trang cần JavaScript) → truyền giá theo bảng giá shop, đơn vị / 1 triệu token,
/// ví dụ <c>--gia-vao=7500 --gia-ra=60000 --don-vi=VND</c>. Không truyền thì chỉ in số token.
/// </summary>
internal static class KeyShopTests
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static string? Flag(IEnumerable<string> flags, string name) =>
        flags.FirstOrDefault(f => f.StartsWith(name + "=")) is { } f ? f[(name.Length + 1)..] : null;

    public static async Task<int> TextAsync(string providerArg, string[] langs, IEnumerable<string> flags)
    {
        var provider = providerArg == "dang-dung" ? ApiKeyStore.ActiveProvider : KeyProviders.Find(providerArg);
        if (provider is null) { Console.WriteLine($"Không có nơi bán \"{providerArg}\". Chọn: {string.Join(", ", KeyProviders.All.Select(p => p.Id))}, dang-dung."); return 2; }
        if (ApiKeyStore.Load(provider.Id) is null) { Console.WriteLine($"Chưa có khóa {provider.DisplayName}: dán khóa vào app Subio rồi bấm Lưu."); return 2; }

        int rpm = Flag(flags, "--rpm") is { } r ? int.Parse(r, Inv) : 12;
        decimal? priceIn = Flag(flags, "--gia-vao") is { } pi ? decimal.Parse(pi, Inv) : null;
        decimal? priceOut = Flag(flags, "--gia-ra") is { } po ? decimal.Parse(po, Inv) : null;
        string unit = Flag(flags, "--don-vi") ?? "VND";

        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        var client = GeminiClients.Create(provider, http, () => ApiKeyStore.Load(provider.Id));
        var auto = new AutoGeminiTranslator(client);
        string outPath = Path.Combine(TestSet.Directory, $"key-text-{provider.Id}-{string.Join("-", langs)}.tsv");
        await using var tsv = new StreamWriter(outPath, append: false, new UTF8Encoding(false));
        await tsv.WriteLineAsync("noi_ban\tmodel\tngon_ngu\tdoan\ttre_ms\ttoken_vao\ttoken_ra\tloi\tgoc\tviet");
        Console.WriteLine($"[key-text] nơi bán={provider.DisplayName}, nhịp ≤ {rpm}/phút, chữ gốc = SenseVoice (như app)" +
                          (priceIn is not null ? $", giá {priceIn}/{priceOut} {unit} / 1 triệu token vào/ra" : ", chưa có giá (chỉ đếm token)"));

        var pace = new Stopwatch();
        var all = new List<double>();
        int allErrors = 0;
        foreach (string code in langs)
        {
            var segs = await GeminiTests.SegmentsAsync(code);
            using var sense = await GeminiTests.SenseAsync(code);
            var recent = new Queue<string>();
            var ms = new List<double>();
            int errors = 0;
            long inTok = 0, outTok = 0;
            double audioSec = segs.Count == 0 ? 0 : segs[^1].EndSec;
            int shown = 0;
            foreach (var seg in segs)
            {
                string original = HallucinationFilter.Clean((await sense.TranscribeAsync(seg.Samples, default)).Text, (seg.EndSec - seg.StartSec) * 1000);
                if (string.IsNullOrWhiteSpace(original)) continue;
                var req = new TranslationRequest(original, recent.ToArray(), code);
                recent.Enqueue(original);
                while (recent.Count > TranslationQueue.ContextSize) recent.Dequeue();

                double gap = 60_000.0 / rpm;
                if (pace.IsRunning && pace.Elapsed.TotalMilliseconds < gap) await Task.Delay(TimeSpan.FromMilliseconds(gap - pace.Elapsed.TotalMilliseconds));
                pace.Restart();
                var sw = Stopwatch.StartNew();
                try
                {
                    var t = await auto.TranslateAsync(req, default);
                    double took = sw.Elapsed.TotalMilliseconds;
                    ms.Add(took); all.Add(took);
                    inTok += t.InputTokens; outTok += t.OutputTokens + t.ThoughtTokens;
                    await tsv.WriteLineAsync(string.Join('\t', provider.Id, t.Model, code, seg.Index, took.ToString("F0", Inv), t.InputTokens,
                        t.OutputTokens + t.ThoughtTokens, "", Clean(original), Clean(t.Text)));
                    if (shown++ < 5) Console.WriteLine($"  {code}#{seg.Index} ({took:F0} ms, {t.Model}): {original}\n      → {t.Text}");
                }
                catch (Exception ex)
                {
                    errors++; allErrors++;
                    string why = GeminiErrors.Explain(ex);
                    await tsv.WriteLineAsync(string.Join('\t', provider.Id, auto.CurrentModel ?? "-", code, seg.Index, sw.Elapsed.TotalMilliseconds.ToString("F0", Inv), 0, 0, Clean(why), Clean(original), ""));
                    Console.WriteLine($"  {code} đoạn {seg.Index}: LỖI {why}");
                    if (GeminiErrors.IsWrongKey(ex) || ex is GeminiException { Status: System.Net.HttpStatusCode.PaymentRequired }) { Console.WriteLine("  DỪNG: lỗi khóa."); return 3; }
                }
            }
            string cost = priceIn is { } a && priceOut is { } b && audioSec > 0
                ? $"; ước tính {((inTok * a + outTok * b) / 1_000_000m) / (decimal)audioSec * 3600:N0} {unit}/giờ video"
                : "";
            Console.WriteLine($"  {code}: {ms.Count} câu, {errors} lỗi; trễ TB {Avg(ms):F0} ms, trung vị {Median(ms):F0} ms, chậm nhất {(ms.Count == 0 ? 0 : ms.Max()):F0} ms; " +
                              $"≤ 1,5 s: {Pct(ms, 1500):F0}%; token vào/ra {inTok}/{outTok} cho {audioSec:F0} s{cost}");
        }
        Console.WriteLine($"TỔNG [{provider.DisplayName}]: {all.Count} câu, {allErrors} lỗi, trễ TB {Avg(all):F0} ms, trung vị {Median(all):F0} ms, " +
                          $"chậm nhất {(all.Count == 0 ? 0 : all.Max()):F0} ms, ≤ 1,5 s: {Pct(all, 1500):F0}%. Model cuối: {auto.CurrentModel}. Chi tiết: {outPath}");
        return 0;
    }

    private static double Avg(List<double> x) => x.Count == 0 ? 0 : x.Average();

    private static double Median(List<double> x)
    {
        if (x.Count == 0) return 0;
        var s = x.OrderBy(v => v).ToList();
        return s.Count % 2 == 1 ? s[s.Count / 2] : (s[s.Count / 2 - 1] + s[s.Count / 2]) / 2;
    }

    private static double Pct(List<double> x, double limit) => x.Count == 0 ? 0 : 100.0 * x.Count(v => v <= limit) / x.Count;

    private static string Clean(string s) => s.Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ');
}
