using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace Subio.Core.Diagnostics;

/// <summary>Thống kê độ trễ (ms). An toàn đa luồng.</summary>
public sealed class LatencyStats
{
    private readonly object _lock = new();
    private readonly List<double> _samples = new();
    private double _sum;

    public int Count { get; private set; }
    public double Min { get; private set; } = double.NaN;
    public double Max { get; private set; } = double.NaN;
    public double Average { get { lock (_lock) return Count == 0 ? double.NaN : _sum / Count; } }

    public void Add(double ms)
    {
        lock (_lock)
        {
            _sum += ms;
            Count++;
            _samples.Add(ms);
            Min = Count == 1 ? ms : Math.Min(Min, ms);
            Max = Count == 1 ? ms : Math.Max(Max, ms);
        }
    }

    /// <summary>Phân vị (0..100). Count = 0 → NaN.</summary>
    public double Percentile(double p)
    {
        lock (_lock)
        {
            if (_samples.Count == 0) return double.NaN;
            var sorted = _samples.OrderBy(x => x).ToList();
            int rank = (int)Math.Ceiling(p / 100.0 * sorted.Count) - 1;
            return sorted[Math.Clamp(rank, 0, sorted.Count - 1)];
        }
    }

    public double P50 => Percentile(50);
    public double P95 => Percentile(95);

    public static double ElapsedMs(long fromTimestamp, long toTimestamp) =>
        (toTimestamp - fromTimestamp) * 1000.0 / Stopwatch.Frequency;
}

/// <summary>
/// Ghi log độ trễ vào file: mỗi đoạn một dòng, khi đóng ghi dòng tổng kết có số trung bình.
/// Độ trễ = từ lúc đoạn tiếng được chốt (hết im lặng chờ) tới lúc chữ hiện trên cửa sổ phụ đề.
/// </summary>
public sealed class LatencyLogger : IDisposable
{
    private readonly StreamWriter _writer;
    private readonly object _lock = new();
    private bool _disposed;

    public LatencyLogger(string directory, string appName)
    {
        Directory.CreateDirectory(directory);
        // Bản hoàn chỉnh (A3): hai Subio bắt đầu cùng giây không được tranh một file: thêm "-2", "-3"… vào tên.
        string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        FileStream? fs = null;
        string path = "";
        for (int n = 1; fs is null; n++)
        {
            path = Path.Combine(directory, n == 1 ? $"latency-{stamp}.log" : $"latency-{stamp}-{n}.log");
            try { fs = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete); }
            catch (IOException) when (n < 50) { }
        }
        FilePath = path;
        _writer = new StreamWriter(fs, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true)) { AutoFlush = true };
        _writer.WriteLine($"# Subio – log độ trễ. App: {appName}. Bắt đầu: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        _writer.WriteLine("# gio\tdo_tre_ms\tnghe_ra_chu_ms\tdo_dai_doan_ms\tngon_ngu\tchu");
    }

    public string FilePath { get; }

    public LatencyStats Stats { get; } = new();

    public void Record(double latencyMs, double asrMs, double segmentMs, string? language, string text)
    {
        Stats.Add(latencyMs);
        var c = CultureInfo.InvariantCulture;
        lock (_lock)
        {
            if (_disposed) return;
            _writer.WriteLine(string.Join('\t',
                DateTime.Now.ToString("HH:mm:ss.fff", c),
                latencyMs.ToString("F0", c),
                asrMs.ToString("F0", c),
                segmentMs.ToString("F0", c),
                language ?? "?",
                text.Replace('\t', ' ').Replace('\n', ' ')));
        }
    }

    /// <summary>Số đoạn chính thức bị pipeline bỏ vì chờ ASR quá cũ (câu "thiếu" do quá tải).</summary>
    private int _droppedSegments;

    /// <summary>Ghi một đoạn bị bỏ. <paramref name="lagMs"/> = độ trễ so với âm thanh đang chạy.</summary>
    public void RecordDroppedSegment(int segmentIndex, double lagMs)
    {
        var c = CultureInfo.InvariantCulture;
        lock (_lock)
        {
            if (_disposed) return;
            _droppedSegments++;
            _writer.WriteLine(string.Join('\t',
                DateTime.Now.ToString("HH:mm:ss.fff", c), "bo-doan", segmentIndex.ToString(c),
                "qua-cu", lagMs.ToString("F0", c)));
        }
    }

    /// <summary>Số khối âm thanh bị DropOldest ném khi hàng đầy (quá tải VAD) — GPT review 04B.</summary>
    private int _droppedAudioChunks;

    /// <summary>Ghi số khối âm thanh mất do quá tải. <paramref name="chunks"/> = số MỚI kể từ lần trước.</summary>
    public void RecordDroppedAudio(int chunks)
    {
        if (chunks <= 0) return;
        var c = CultureInfo.InvariantCulture;
        lock (_lock)
        {
            if (_disposed) return;
            _droppedAudioChunks += chunks;
            _writer.WriteLine(string.Join('\t',
                DateTime.Now.ToString("HH:mm:ss.fff", c), "bo-am-thanh", chunks.ToString(c)));
        }
    }

    /// <summary>Số câu bị gộp / khử trùng, không gửi API riêng (câu "trùng")).</summary>
    private int _duplicates;

    /// <summary>Ghi một câu không phải gọi API vì trùng với câu khác đang chờ / đã có.</summary>
    public void RecordDuplicate()
    {
        lock (_lock)
        {
            if (_disposed) return;
            _duplicates++;
        }
    }

    /// <summary>Trễ thêm của bước dịch (từ lúc chữ gốc chốt tới lúc có bản dịch), chỉ tính câu gọi API.</summary>
    public LatencyStats TranslationStats { get; } = new();

    private long _inTokens, _outTokens;
    private decimal _costUsd;
    private int _fromMemory;
    /// <summary>04B/04: số câu theo nguồn bản dịch — để báo cáo biết bao nhiêu câu đi API thật.</summary>
    private readonly Dictionary<string, int> _viaCounts = new();

    /// <summary>
    /// Ghi một dòng "dich". Không ghi khóa API, chỉ ghi số token và tiền ước tính.
    /// <paramref name="via"/>: nguồn bản dịch — null = gọi API, "bo-nho" = bộ nhớ video,
    /// "bo-nho-chung" = bộ nhớ dịch dùng chung, "nhap" = bản dịch sớm được tái dùng, "trung" = câu trùng khử.
    /// </summary>
    public void RecordTranslation(double totalMs, double? apiMs, int inTokens, int outTokens, decimal costUsd,
        bool fromMemory, string? model, string? error, string? vietnamese, string? via = null)
    {
        var c = CultureInfo.InvariantCulture;
        lock (_lock)
        {
            if (_disposed) return;
            if (via == "trung") _duplicates++;
            else if (fromMemory) _fromMemory++;
            else if (vietnamese is not null) TranslationStats.Add(totalMs);
            // 04B: đếm theo nguồn — api (không via), bo-nho (video), bo-nho-chung, nhap (dịch sớm), trung (trùng), local (model máy).
            string src = via ?? (vietnamese is null ? "loi" : "api");
            _viaCounts[src] = _viaCounts.GetValueOrDefault(src) + 1;
            _inTokens += inTokens;
            _outTokens += outTokens;
            _costUsd += costUsd;
            _writer.WriteLine(string.Join('\t',
                DateTime.Now.ToString("HH:mm:ss.fff", c),
                "dich",
                totalMs.ToString("F0", c),
                apiMs?.ToString("F0", c) ?? "-",
                via ?? (fromMemory ? "bo-nho" : model ?? "-"),
                $"token {inTokens}/{outTokens}",
                $"${costUsd.ToString("0.000000", c)}",
                (error ?? vietnamese ?? "").Replace('\t', ' ').Replace('\n', ' ')));
        }
    }

    public string TranslationSummary()
    {
        lock (_lock)
        {
            var t = TranslationStats;
            if (t.Count == 0 && _fromMemory == 0 && _duplicates == 0 && _viaCounts.Count == 0) return "Chưa dịch câu nào.";
            // 04B: chi tiết nguồn bản dịch — api = gọi API thật, bo-nho = phụ đề video đã lưu,
            // bo-nho-chung = bộ nhớ dịch dùng chung, nhap = bản dịch sớm tái dùng, trung = câu trùng, local = model trên máy.
            string viaText = string.Join(", ", _viaCounts.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key} {kv.Value}"));
            return string.Format(CultureInfo.InvariantCulture,
                "Dịch: trễ thêm TB {0:F0} ms, p95 {1:F0} ms ({2} câu gọi API, {3} câu lấy từ bộ nhớ{7}, {8} câu trùng khử); token vào/ra {4}/{5}; ước tính ${6:0.0000}; nguồn: {9}",
                t.Count == 0 ? 0 : t.Average, t.P95, t.Count, _fromMemory, _inTokens, _outTokens, _costUsd,
                _drafts > 0 ? $", {_drafts} lần dịch sớm" : "", _duplicates, viaText);
        }
    }

    private int _drafts;

    /// <summary>
    /// Việc 13: dòng "kichban" – xem lại theo kịch bản. <paramref name="kind"/>: doan-dung (câu đoán lúc bắt đầu nói là đúng),
    /// doan-sai (đoán sai, đã ẩn), khop-sau (không đoán kịp, khớp kịch bản khi chốt câu), moi (câu chưa có, dịch như thường).
    /// <paramref name="msFromSpeechStart"/>: từ lúc người bắt đầu nói tới lúc tiếng Việt (đúng) hiện; -1 = không hiện.
    /// </summary>
    public void RecordScript(int segmentIndex, string kind, double msFromSpeechStart)
    {
        var c = CultureInfo.InvariantCulture;
        lock (_lock)
        {
            if (_disposed) return;
            _writer.WriteLine(string.Join('\t',
                DateTime.Now.ToString("HH:mm:ss.fff", c), "kichban", segmentIndex.ToString(c), kind, msFromSpeechStart.ToString("F0", c)));
        }
    }

    /// <summary>Việc 10b: một lần dịch sớm (từ chữ tạm). Dòng "nhap": giờ, thời gian gọi API, model, token, tiền, bản dịch.</summary>
    public void RecordDraft(double? apiMs, int inTokens, int outTokens, decimal costUsd, string? model, string vietnamese)
    {
        var c = CultureInfo.InvariantCulture;
        lock (_lock)
        {
            if (_disposed) return;
            _drafts++;
            _inTokens += inTokens;
            _outTokens += outTokens;
            _costUsd += costUsd;
            _writer.WriteLine(string.Join('\t',
                DateTime.Now.ToString("HH:mm:ss.fff", c), "nhap", apiMs?.ToString("F0", c) ?? "-", model ?? "-",
                $"token {inTokens}/{outTokens}", $"${costUsd.ToString("0.000000", c)}", vietnamese.Replace('\t', ' ').Replace('\n', ' ')));
        }
    }

    /// <summary>
    /// Việc 10b mục 6: dòng "hien" khi bản dịch chốt của một câu lên màn hình: thời gian từ lúc người nói dứt câu
    /// (hết đoạn tiếng) tới lúc tiếng Việt hiện LẦN ĐẦU (bản sớm hoặc chốt; âm = hiện trước khi dứt câu) và tới lúc bản CHỐT hiện.
    /// </summary>
    public void RecordShown(int segmentIndex, double firstVietnameseMs, double finalVietnameseMs, bool fromMemory)
    {
        var c = CultureInfo.InvariantCulture;
        lock (_lock)
        {
            if (_disposed) return;
            _writer.WriteLine(string.Join('\t',
                DateTime.Now.ToString("HH:mm:ss.fff", c), "hien", segmentIndex.ToString(c),
                firstVietnameseMs.ToString("F0", c), finalVietnameseMs.ToString("F0", c), fromMemory ? "bo-nho" : "api"));
        }
    }

    public string Summary()
    {
        var s = Stats;
        return s.Count == 0
            ? "Chưa có đoạn nào."
            : string.Format(CultureInfo.InvariantCulture,
                "Độ trễ TB: {0:F0} ms, p50 {4:F0} ms, p95 {5:F0} ms ({1} đoạn; nhanh nhất {2:F0} ms; chậm nhất {3:F0} ms; bỏ {6} đoạn quá cũ, {7} câu trùng khử, mất {8} khối âm thanh do quá tải)",
                s.Average, s.Count, s.Min, s.Max, s.P50, s.P95, _droppedSegments, _duplicates, _droppedAudioChunks);
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed) return;
            _writer.WriteLine($"# TỔNG KẾT: {Summary()}");
            _writer.WriteLine($"# TỔNG KẾT DỊCH: {TranslationSummary()}");
            _writer.Dispose();
            _disposed = true;
        }
    }
}
