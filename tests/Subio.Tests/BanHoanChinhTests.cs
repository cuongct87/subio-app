using System.Text;
using Subio.Core;
using Subio.Core.Auto;
using Subio.Core.Diagnostics;
using Subio.Core.Display;
using Subio.Core.Translation;

namespace Subio.Tests;

/// <summary>Bản hoàn chỉnh (phản hồi 21/11 15:18): một Subio, bỏ Subio khỏi danh sách, lỗi file đang dùng, màu chữ Tự động.</summary>
public class BanHoanChinhTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "subio-test-hoanchinh-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch (IOException) { }
    }

    // ---- A1: chỉ một Subio ----

    [Fact]
    public void SingleInstance_SecondCopy_IsRefused_AndWakesTheFirst()
    {
        string name = "Subio.Test." + Guid.NewGuid().ToString("N");
        using var first = SingleInstance.TryAcquire(name);
        Assert.NotNull(first);
        using var woke = new ManualResetEventSlim();
        first!.ShowRequested += woke.Set;

        Assert.Null(SingleInstance.TryAcquire(name));   // mở thêm lần nữa: không được chạy bản thứ hai
        Assert.True(SingleInstance.SignalExisting(name)); // bản sau gọi bản đầu hiện cửa sổ
        Assert.True(woke.Wait(TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public void SingleInstance_AfterFirstExits_CanStartAgain()
    {
        string name = "Subio.Test." + Guid.NewGuid().ToString("N");
        var first = SingleInstance.TryAcquire(name);
        Assert.NotNull(first);
        first!.Dispose();
        using var again = SingleInstance.TryAcquire(name);
        Assert.NotNull(again);
    }

    [Fact]
    public void SingleInstance_NothingRunning_SignalReturnsFalse() =>
        Assert.False(SingleInstance.SignalExisting("Subio.Test." + Guid.NewGuid().ToString("N")));

    // ---- A2: không liệt kê Subio ----

    [Theory]
    [InlineData(100, "subio", false)]
    [InlineData(100, "Subio", false)]
    [InlineData(42, "chrome", false)]   // chính tiến trình này
    [InlineData(100, "chrome", true)]
    [InlineData(100, "wmplayer", true)]
    public void AppList_HidesSubio(int pid, string exe, bool shown) =>
        Assert.Equal(shown, AutoFollower.ShowInList(pid, exe, selfPid: 42));

    [Fact]
    public void Auto_NeverFollowsAnotherSubio()
    {
        var f = new AutoFollower(selfPid: 1);
        var t0 = DateTime.UtcNow;
        var apps = new[] { new AutoCandidate(3080, "Subio", "subio", true, true) };
        Assert.Equal(AutoActionKind.None, f.Update(apps, t0).Kind);
        Assert.Equal(AutoActionKind.None, f.Update(apps, t0.AddSeconds(5)).Kind);
    }

    // ---- A3: file đang bị dùng, lời báo tiếng Việt ----

    [Fact]
    public void FileInUse_IsExplainedInVietnamese()
    {
        var sharing = new IOException("The process cannot access the file because it is being used by another process.", unchecked((int)0x80070020));
        Assert.True(UserErrors.IsFileInUse(sharing));
        Assert.Equal(UserErrors.AnotherSubio, UserErrors.Explain(sharing));
        Assert.Equal(UserErrors.AnotherSubio, UserErrors.Explain(new AggregateException(sharing)));
    }

    [Fact]
    public void Errors_NeverShowEnglishDetail()
    {
        Exception[] all =
        [
            new InvalidOperationException("Something broke"),
            new UnauthorizedAccessException("Access denied"),
            new HttpRequestException("No such host"),
            new TaskCanceledException("A task was canceled"),
            new System.Runtime.InteropServices.COMException("Element not found", unchecked((int)0x80070490)),
            new DllNotFoundException("onnxruntime"),
            new IOException("Disk full"),
            new OutOfMemoryException(),
        ];
        foreach (var ex in all)
        {
            string text = UserErrors.Explain(ex);
            Assert.DoesNotContain(ex.Message, text);
            Assert.Matches("[ăâđêôơưạảấầẩậắằẳặẹẻẽếềểệỉịọỏốồổộớờởợụủứừửựỳỵỷỹ]", text); // có dấu tiếng Việt
        }
    }

    [Fact]
    public void ErrorLog_WritesDetail_ToLogFolder()
    {
        ErrorLog.Write("thu", new IOException("chi tiet ky thuat"), _dir);
        string text = File.ReadAllText(ErrorLog.FileFor(_dir, DateTime.Now));
        Assert.Contains("chi tiet ky thuat", text);
        Assert.Contains("[thu]", text);
    }

    [Fact]
    public void Memory_OpensEvenWhenAnotherSubioHoldsTheFile()
    {
        using var first = SubtitleMemory.Open("chrome | Video thu", _dir);
        first.Add(new SubtitleEntry(DateTimeOffset.Now, "en", "SenseVoice", "Hello there.", "Xin chào.", null));
        // Bản hoàn chỉnh mở chung được: bản thứ hai vẫn đọc + ghi.
        using var second = SubtitleMemory.Open("chrome | Video thu", _dir);
        Assert.False(second.ReadOnly);
        Assert.Equal("Xin chào.", second.Lookup("Hello there."));
    }

    [Fact]
    public void Memory_OldSubioLockingTheFile_StillStarts_ReadOnly()
    {
        Directory.CreateDirectory(_dir);
        string path = Path.Combine(_dir, SubtitleMemory.FileNameFor("chrome | Video cu"));
        File.WriteAllText(path, "{\"at\":\"2026-11-21T10:00:00+07:00\",\"language\":\"en\",\"engine\":\"x\",\"original\":\"Good morning.\",\"vietnamese\":\"Chào buổi sáng.\",\"model\":null}\n", new UTF8Encoding(false));
        // Bản cũ (trước bản hoàn chỉnh) giữ file kiểu này: chỉ cho tiến trình khác đọc.
        using var old = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.Read);
        using var mem = SubtitleMemory.Open("chrome | Video cu", _dir);
        Assert.True(mem.ReadOnly);
        Assert.Equal("Chào buổi sáng.", mem.Lookup("Good morning."));
        mem.Add(new SubtitleEntry(DateTimeOffset.Now, "en", "x", "New line.", "Câu mới.", null)); // không ném lỗi
        Assert.Equal("Câu mới.", mem.Lookup("New line."));
    }

    [Fact]
    public void LatencyLogs_StartedSameSecond_GetDifferentFiles()
    {
        using var a = new LatencyLogger(_dir, "A");
        using var b = new LatencyLogger(_dir, "B");
        Assert.NotEqual(a.FilePath, b.FilePath);
    }

    // ---- A5: màu chữ Tự động ----

    [Fact]
    public void AutoColor_IsNewDefault_AndOldWhiteMigrates()
    {
        Assert.Equal(SubtitleTextColor.Auto, SubtitleLook.MigrateColor(0, SubtitleTextColor.White));
        Assert.Equal(SubtitleTextColor.Yellow, SubtitleLook.MigrateColor(0, SubtitleTextColor.Yellow)); // ai chọn Vàng thì giữ
        Assert.Equal(SubtitleTextColor.White, SubtitleLook.MigrateColor(1, SubtitleTextColor.White));   // chọn Trắng sau bản này: giữ
        Assert.Equal(1, (int)SubtitleTextColor.Yellow); // số đã lưu trong settings.json không đổi nghĩa
    }

    [Fact]
    public void AutoColor_OnlyForTextWithoutBackground()
    {
        Assert.True(SubtitleLook.UsesAutoColor(SubtitleStyleKind.Plain, SubtitleTextColor.Auto));
        Assert.True(SubtitleLook.UsesAutoColor(SubtitleStyleKind.Outline, SubtitleTextColor.Auto));
        Assert.False(SubtitleLook.UsesAutoColor(SubtitleStyleKind.Dim, SubtitleTextColor.Auto));
        Assert.False(SubtitleLook.UsesAutoColor(SubtitleStyleKind.Plain, SubtitleTextColor.Yellow));
        Assert.Equal(0xFFFFFFFFu, SubtitleLook.TextColor(SubtitleTextColor.Auto, autoDark: false));
        Assert.Equal(SubtitleLook.AutoDarkText, SubtitleLook.TextColor(SubtitleTextColor.Auto, autoDark: true));
        Assert.Equal(0xFFFFE600u, SubtitleLook.TextColor(SubtitleTextColor.Yellow, autoDark: true)); // màu chọn tay không đổi
    }

    [Fact]
    public void AutoColor_BrightBackground_TurnsDark_AfterTwoSamples()
    {
        var c = new AutoTextColor();
        Assert.False(c.Dark);
        Assert.False(c.Update(230)); // nền kem: lần 1 chưa đổi
        Assert.True(c.Update(230));  // lần 2 liền: đổi sang chữ đậm
        Assert.True(c.Dark);
    }

    [Fact]
    public void AutoColor_DoesNotFlicker_OnOneOddFrame_OrBetweenThresholds()
    {
        var c = new AutoTextColor();
        c.Update(230); c.Update(230);
        Assert.True(c.Dark);
        Assert.False(c.Update(40));  // một khung tối lẻ (chuyển cảnh): chưa đổi
        Assert.False(c.Update(230)); // sáng lại: bỏ đếm
        Assert.False(c.Update(40));
        Assert.True(c.Dark);
        // Vùng giữa hai ngưỡng: giữ màu đang dùng, không đổi qua lại.
        for (int i = 0; i < 10; i++) Assert.False(c.Update(i % 2 == 0 ? 140 : 160));
        Assert.True(c.Dark);
        Assert.False(c.Update(60));
        Assert.True(c.Update(60));
        Assert.False(c.Dark);
        for (int i = 0; i < 10; i++) Assert.False(c.Update(i % 2 == 0 ? 140 : 160));
        Assert.False(c.Dark);
    }

    [Fact]
    public void AutoColor_CannotMeasure_KeepsColor()
    {
        var c = new AutoTextColor();
        Assert.False(c.Update(double.NaN));
        Assert.False(c.Update(double.NaN));
        Assert.False(c.Dark);
    }

    [Theory]
    [InlineData(240, 0x0B, 0x1A, 0x33, true)]  // nền kem, đang chữ xanh đen: vẫn giữ chữ đậm
    [InlineData(240, 0xFF, 0xFF, 0xFF, true)]  // nền kem, đang chữ trắng: đổi sang chữ đậm
    [InlineData(30, 0xFF, 0xFF, 0xFF, false)]  // nền tối, đang chữ trắng: giữ chữ trắng
    [InlineData(30, 0x0B, 0x1A, 0x33, false)]  // nền tối, đang chữ đậm: về chữ trắng
    public void AutoColor_OwnTextInsideMeasuredArea_DoesNotFoolIt(byte background, byte r, byte g, byte b, bool dark)
    {
        // Vùng đo nằm sau chữ: 25% điểm ảnh là chữ của chính Subio (chữ phụ đề thường chiếm ít hơn).
        var px = new byte[400 * 4];
        for (int i = 0; i < 400; i++)
        {
            bool text = i % 4 == 0;
            px[i * 4] = text ? b : background; px[i * 4 + 1] = text ? g : background; px[i * 4 + 2] = text ? r : background; px[i * 4 + 3] = 255;
        }
        var c = new AutoTextColor();
        if (r < 0x80) { c.Update(255); c.Update(255); } // đang chữ đậm
        double luma = AutoTextColor.MeanLuma(px);
        c.Update(luma); c.Update(luma);
        Assert.Equal(dark, c.Dark);
    }

    [Fact]
    public void AutoColor_Uncertain_FlagsMidLuma_AndResets()
    {
        // GPT review 04B: độ sáng giữa hai ngưỡng → Uncertain=true để SubtitleWindow thêm viền mỏng.
        var c = new AutoTextColor();
        Assert.False(c.Uncertain);
        Assert.False(c.Update(230)); // nền sáng rõ → không uncertain
        Assert.False(c.Uncertain);
        Assert.False(c.Update(140)); // giữa 125–165 → uncertain (lần 1)
        Assert.True(c.Uncertain);
        Assert.False(c.Update(30));  // nền tối rõ → hết uncertain
        Assert.False(c.Uncertain);
        Assert.False(c.Update(double.NaN)); // không đo được → cũng không uncertain
        Assert.False(c.Uncertain);
        c.Reset();
        Assert.False(c.Uncertain);
        Assert.False(c.Dark);
    }

    [Fact]
    public void MeanLuma_FromBgraPixels()
    {
        Assert.Equal(255, AutoTextColor.MeanLuma(new byte[] { 255, 255, 255, 255 }), 1);
        Assert.Equal(0, AutoTextColor.MeanLuma(new byte[] { 0, 0, 0, 255 }), 1);
        // Một điểm trắng + một điểm đen = 127,5. Kem (B 200, G 235, R 250) sáng hơn ngưỡng đổi chữ đậm.
        Assert.Equal(127.5, AutoTextColor.MeanLuma(new byte[] { 255, 255, 255, 255, 0, 0, 0, 255 }), 1);
        Assert.True(AutoTextColor.MeanLuma(new byte[] { 200, 235, 250, 255 }) >= AutoTextColor.DarkFrom);
        Assert.True(double.IsNaN(AutoTextColor.MeanLuma(ReadOnlySpan<byte>.Empty)));
    }
}
