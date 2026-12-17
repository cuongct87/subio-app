using Subio.Core.Media;
using Subio.Core.Pipeline;
using Subio.Core.Translation;
using Subio.Core.Vad;
using Xunit;

namespace Subio.Tests;

public sealed class Viec16Tests
{
    private sealed class SlowFakeTranslator(int delayMs) : ITranslator
    {
        public List<int> BatchSizes { get; } = new();

        public async Task<TranslationResult> TranslateAsync(TranslationRequest request, CancellationToken cancellationToken)
        {
            if (delayMs > 0) await Task.Delay(delayMs, cancellationToken);
            return new TranslationResult("VI:" + request.Text, 10, 10, 0, delayMs, "fake-model");
        }

        public async Task<BatchTranslationResult> TranslateBatchAsync(BatchTranslationRequest request, CancellationToken cancellationToken)
        {
            lock (BatchSizes) BatchSizes.Add(request.Texts.Count);
            if (delayMs > 0) await Task.Delay(delayMs, cancellationToken);
            return new BatchTranslationResult(
                request.Texts.Select(t => "VI:" + t).ToList(),
                10, 10, 0, delayMs, "fake-model");
        }
    }

    [Fact]
    public async Task Loi1_DropOnMaxWaitFalse_KhongVutCauKhiCham()
    {
        // Giả lập API chậm hơn MaxWaitMs (50ms) nhưng dưới HardMaxWaitMs (5000ms):
        // với DropOnMaxWait = false, mọi câu đều được dịch, không bị bỏ.
        var translator = new SlowFakeTranslator(delayMs: 120);
        var opts = new TranslationQueueOptions
        {
            MaxInFlight = 1,
            MaxBatch = 2,
            BacklogMaxBatch = 6,
            MaxWaitMs = 50,
            DropOnMaxWait = false,
            HardMaxWaitMs = 5_000,
        };
        await using var queue = new TranslationQueue(translator, memory: null, engine: "test", options: opts);
        var received = new List<TranslationEventArgs>();
        var dropped = new List<TranslationDroppedEventArgs>();
        var done = new TaskCompletionSource();
        queue.JobDropped += (_, e) => dropped.Add(e);
        queue.TranslationReady += (_, e) =>
        {
            lock (received)
            {
                received.Add(e);
                if (received.Count == 5) done.TrySetResult();
            }
        };

        for (int i = 0; i < 5; i++) queue.Enqueue(i, $"Sentence number {i}", "ja");
        await Task.Delay(30);
        Assert.True(queue.PendingCount > 0 || received.Count > 0);

        var finished = await Task.WhenAny(done.Task, Task.Delay(4000));
        Assert.Same(done.Task, finished);
        Assert.Empty(dropped);
        Assert.Equal(0, queue.DroppedCount);
        Assert.All(received, r => Assert.StartsWith("VI:", r.Vietnamese));
        Assert.Equal(0, queue.PendingCount);
        Assert.Equal(0, queue.CurrentLagMs);
    }

    [Fact]
    public async Task Loi1_HardMaxWaitVuotTran_BaoSuKienJobDroppedDeGhiLog()
    {
        // Khi mạng chết hẳn vượt HardMaxWaitMs, buộc phải bỏ nhưng PHẢI bắn JobDropped (không bỏ âm thầm).
        var translator = new SlowFakeTranslator(delayMs: 250);
        var opts = new TranslationQueueOptions
        {
            MaxInFlight = 1,
            MaxBatch = 1,
            DropOnMaxWait = false,
            HardMaxWaitMs = 80,
        };
        await using var queue = new TranslationQueue(translator, memory: null, engine: "test", options: opts);
        var dropped = new List<TranslationDroppedEventArgs>();
        var allReported = new TaskCompletionSource();
        int count = 0;
        queue.JobDropped += (_, e) => { lock (dropped) dropped.Add(e); };
        queue.TranslationReady += (_, _) =>
        {
            if (Interlocked.Increment(ref count) == 3) allReported.TrySetResult();
        };

        queue.Enqueue(0, "First slow sentence", "ja");
        queue.Enqueue(1, "Second waiting sentence", "ja");
        queue.Enqueue(2, "Third waiting sentence", "ja");

        var finished = await Task.WhenAny(allReported.Task, Task.Delay(3000));
        Assert.Same(allReported.Task, finished);
        Assert.True(queue.DroppedCount >= 1);
        Assert.NotEmpty(dropped);
    }

    [Fact]
    public void Loi2_CongTiengViet_KhongKhoaKhiCoKanaHoacChuHanHoacMaJaZhKo()
    {
        var gate = new VietnameseVideoGate { SmartProtection = true };
        var t0 = new DateTime(2026, 12, 12, 10, 0, 0, DateTimeKind.Utc);

        // Khóa cổng bằng 3 câu tiếng Việt
        Assert.True(gate.Add("Xin chào các bạn hôm nay", null, t0));
        Assert.True(gate.Add("Hôm nay trời rất đẹp luôn", null, t0.AddSeconds(1)));
        Assert.True(gate.Add("Chúng ta bắt đầu bài học nhé", null, t0.AddSeconds(2)));
        Assert.True(gate.IsLocked(t0.AddSeconds(3)));

        // Ngay khi gặp câu có kana / chữ Hán → KHÔNG bị khóa, phải trả false (cho phép dịch) và mở khóa cổng
        Assert.False(gate.Add("ありがとう", null, t0.AddSeconds(4)));
        Assert.False(gate.IsLocked(t0.AddSeconds(4)));

        // Khóa lại lần nữa rồi kiểm tra trường hợp chữ Latinh nhưng máy nghe nhận là ja/zh/ko
        Assert.True(gate.Add("Xin chào các bạn hôm nay", null, t0.AddSeconds(10)));
        Assert.True(gate.Add("Hôm nay trời rất đẹp luôn", null, t0.AddSeconds(11)));
        Assert.True(gate.Add("Chúng ta bắt đầu bài học nhé", null, t0.AddSeconds(12)));
        Assert.True(gate.IsLocked(t0.AddSeconds(13)));

        Assert.False(gate.Add("arigato", "ja", t0.AddSeconds(14)));
        Assert.False(gate.IsLocked(t0.AddSeconds(14)));
    }

    [Fact]
    public void Loi2_CongTiengViet_TuMoLaiSauThoiGianCho()
    {
        var gate = new VietnameseVideoGate { SmartProtection = true };
        var t0 = new DateTime(2026, 12, 12, 10, 0, 0, DateTimeKind.Utc);

        Assert.True(gate.Add("Xin chào các bạn hôm nay", null, t0));
        Assert.True(gate.Add("Hôm nay trời rất đẹp luôn", null, t0.AddSeconds(1)));
        Assert.True(gate.Add("Chúng ta bắt đầu bài học nhé", null, t0.AddSeconds(2)));
        Assert.True(gate.IsLocked(t0.AddSeconds(10)));

        // Sau 46 giây (> AutoReopenAfter = 45s), cổng tự mở lại
        Assert.False(gate.IsLocked(t0.AddSeconds(48)));
        Assert.False(gate.Add("Hello everyone", "en", t0.AddSeconds(49)));
    }

    [Fact]
    public void Loi2_CongTiengViet_TatSmartProtectionVeHanhVi3011()
    {
        var gate = new VietnameseVideoGate { SmartProtection = false };
        var t0 = new DateTime(2026, 12, 12, 10, 0, 0, DateTimeKind.Utc);
        Assert.True(gate.Add("Xin chào các bạn hôm nay", null, t0));
        Assert.True(gate.Add("Hôm nay trời rất đẹp luôn", null, t0.AddSeconds(1)));
        Assert.True(gate.Add("Chúng ta bắt đầu bài học nhé", null, t0.AddSeconds(2)));
        // Khi tắt bảo vệ thông minh: hành vi 30/11 vẫn giữ khóa 3/5 kể cả khi qua 48s
        Assert.True(gate.IsLocked(t0.AddSeconds(60)));
    }

    [Fact]
    public void Loi3_SeekDetector_KhongBaoTuaGiaKhiSmtcCapNhatMoi5Giay()
    {
        var det = new SeekDetector();
        var t0 = new DateTimeOffset(2026, 12, 12, 10, 0, 0, TimeSpan.Zero);

        // Mẫu đầu tiên: khởi tạo mốc
        Assert.Null(det.Observe("chrome", 10_000, t0, true, t0.UtcDateTime));
        // 4 giây sau, Chrome chưa cập nhật SMTC (Position & LastUpdatedUtc y nguyên): KHÔNG báo tua
        Assert.Null(det.Observe("chrome", 10_000, t0, true, t0.UtcDateTime.AddSeconds(2)));
        Assert.Null(det.Observe("chrome", 10_000, t0, true, t0.UtcDateTime.AddSeconds(4)));
        // Giây thứ 5, Chrome đẩy báo cáo mới (+5000ms vị trí, +5000ms LastUpdatedUtc): phát bình thường → KHÔNG báo tua!
        Assert.Null(det.Observe("chrome", 15_000, t0.AddSeconds(5), true, t0.UtcDateTime.AddSeconds(5)));

        // Tua tới +25 giây trong 1 giây tường → PHÁT HIỆN TUA!
        string? forward = det.Observe("chrome", 40_000, t0.AddSeconds(6), true, t0.UtcDateTime.AddSeconds(6));
        Assert.NotNull(forward);

        // Tua lùi -10 giây (sau cooldown 2 giây) → PHÁT HIỆN TUA!
        string? backward = det.Observe("chrome", 30_000, t0.AddSeconds(8), true, t0.UtcDateTime.AddSeconds(8));
        Assert.NotNull(backward);
    }

    [Fact]
    public async Task Loi3_TranslationQueue_ResetForSeekXoaHangCuVaNguCanh()
    {
        var translator = new SlowFakeTranslator(delayMs: 120);
        var opts = new TranslationQueueOptions { MaxInFlight = 1, MaxBatch = 1, DropOnMaxWait = false };
        await using var queue = new TranslationQueue(translator, memory: null, engine: "test", options: opts);
        var results = new List<TranslationEventArgs>();
        var gotNew = new TaskCompletionSource();
        queue.TranslationReady += (_, e) =>
        {
            lock (results)
            {
                results.Add(e);
                if (e.Generation == 1) gotNew.TrySetResult();
            }
        };

        // Đẩy 3 câu thế hệ 0, lập tức tua sang thế hệ 1 và đẩy câu mới
        queue.Enqueue(0, "Old sentence zero", "ja", generation: 0);
        queue.Enqueue(1, "Old sentence one", "ja", generation: 0);
        queue.Enqueue(2, "Old sentence two", "ja", generation: 0);
        queue.ResetForSeek(newGeneration: 1);
        queue.Enqueue(3, "New sentence after seek", "ja", generation: 1);

        var finished = await Task.WhenAny(gotNew.Task, Task.Delay(3000));
        Assert.Same(gotNew.Task, finished);
        // Kết quả báo ra chỉ có câu thế hệ 1 — câu thế hệ 0 đã bị loại sạch
        Assert.All(results, r => Assert.Equal(1, r.Generation));
        Assert.Contains(results, r => r.Original == "New sentence after seek");
    }

    [Fact]
    public void Loi4_VadPresetMacDinhGiuNguyenThongSo3011_VaMucNhayHaNguong()
    {
        var rec = PipelineOptions.Recommended(partialText: true).Segmenter;
        var def = VadSensitivityPresets.Find(VadSensitivityPresets.DefaultId).ToSegmenterOptions();
        Assert.Equal(rec.StartThreshold, def.StartThreshold);
        Assert.Equal(rec.EndThreshold, def.EndThreshold);
        Assert.Equal(rec.MinSilenceMs, def.MinSilenceMs);
        Assert.Equal(rec.MinSpeechMs, def.MinSpeechMs);
        Assert.Equal(rec.PadMs, def.PadMs);

        var high = VadSensitivityPresets.Find(VadSensitivityPresets.HighId).ToSegmenterOptions();
        var veryHigh = VadSensitivityPresets.Find(VadSensitivityPresets.VeryHighId).ToSegmenterOptions();
        Assert.True(high.StartThreshold < def.StartThreshold);
        Assert.True(veryHigh.StartThreshold < high.StartThreshold);
    }

    [Fact]
    public void Loi4_GhepCauVunNganKhiBatTuyChonGiongNho()
    {
        // Mặc định 30/11: 5 chữ Nhật là đủ gửi ngay (MinCjkChars = 4)
        var defJoiner = new FragmentJoiner();
        var outDef = defJoiner.Add(0, "ありがとう", 1000);
        Assert.Single(outDef);

        // Bật ghép câu vụn (minCjkChars = 8): giữ lại mẩu 5 chữ và ghép với mẩu tiếp theo
        var softJoiner = new FragmentJoiner(minLatinWords: 5, minCjkChars: 8, maxHoldMs: 2800);
        Assert.Empty(softJoiner.Add(0, "ありがとう", 1000));
        var merged = softJoiner.Add(1, "ございます", 1500);
        Assert.Single(merged);
        Assert.Equal("ありがとうございます", merged[0].Text);
        Assert.Equal([0], merged[0].MergedIndices);
    }
}
