using Subio.Core.Auto;
using Subio.Core.Display;
using Subio.Core.Translation;

namespace Subio.Tests;

/// <summary>Việc 11: chọn app tự động, đặt phụ đề theo cửa sổ video, bỏ qua video tiếng Việt.</summary>
public class Viec11Tests
{
    private static readonly DateTime T0 = new(2026, 11, 21, 12, 0, 0, DateTimeKind.Utc);
    private const int Self = 999;

    private static AutoCandidate App(int pid, string exe, bool playing = true, bool front = false) => new(pid, exe, exe, playing, front);

    // ---------- Phần A: tự bắt / tự dừng / chuyển app ----------

    [Fact]
    public void Starts_AfterTwoSecondsOfSound_NotForShortDing()
    {
        var f = new AutoFollower(Self);
        Assert.Equal(AutoActionKind.None, f.Update([App(1, "chrome")], T0).Kind);
        Assert.Equal(AutoActionKind.None, f.Update([App(1, "chrome")], T0.AddSeconds(1)).Kind);
        var a = f.Update([App(1, "chrome")], T0.AddSeconds(2));
        Assert.Equal(AutoActionKind.Start, a.Kind);
        Assert.Equal(1, a.Target!.ProcessId);

        // Tiếng "ting" 1 giây rồi tắt: không bắt.
        var g = new AutoFollower(Self);
        g.Update([App(2, "vlc")], T0);
        g.Update([App(2, "vlc", playing: false)], T0.AddSeconds(1));
        Assert.Equal(AutoActionKind.None, g.Update([App(2, "vlc")], T0.AddSeconds(2)).Kind);
    }

    [Fact]
    public void IgnoresSelfAndNotificationApps()
    {
        var f = new AutoFollower(Self);
        var apps = new[] { App(Self, "subio"), App(5, "Zalo"), App(6, "explorer") };
        f.Update(apps, T0);
        Assert.Equal(AutoActionKind.None, f.Update(apps, T0.AddSeconds(5)).Kind);
    }

    [Fact]
    public void Subtitle_ShownOnlyAfterSpeech_HiddenAfterSilence_StoppedLater()
    {
        var f = new AutoFollower(Self);
        f.Update([App(1, "chrome")], T0);
        Assert.Equal(AutoActionKind.Start, f.Update([App(1, "chrome")], T0.AddSeconds(2)).Kind);
        // Nhạc: có tiếng nhưng không ra chữ → không hiện phụ đề.
        Assert.Equal(AutoActionKind.None, f.Update([App(1, "chrome")], T0.AddSeconds(4)).Kind);
        f.NoteSpeech(T0.AddSeconds(5));
        Assert.Equal(AutoActionKind.ShowSubtitle, f.Update([App(1, "chrome")], T0.AddSeconds(5.5)).Kind);
        // Dừng video ở giây 6.
        Assert.Equal(AutoActionKind.None, f.Update([App(1, "chrome", playing: false)], T0.AddSeconds(10)).Kind);
        Assert.Equal(AutoActionKind.HideSubtitle, f.Update([App(1, "chrome", playing: false)], T0.AddSeconds(15.5)).Kind);
        Assert.Equal(AutoActionKind.Stop, f.Update([App(1, "chrome", playing: false)], T0.AddSeconds(21)).Kind);
        Assert.Null(f.Current);
        // Phát lại → tự chạy tiếp.
        f.Update([App(1, "chrome")], T0.AddSeconds(30));
        Assert.Equal(AutoActionKind.Start, f.Update([App(1, "chrome")], T0.AddSeconds(32)).Kind);
    }

    [Fact]
    public void AppClosed_StopsImmediately()
    {
        var f = new AutoFollower(Self);
        f.Update([App(1, "vlc")], T0);
        f.Update([App(1, "vlc")], T0.AddSeconds(2));
        var a = f.Update([], T0.AddSeconds(3));
        Assert.Equal(AutoActionKind.Stop, a.Kind);
    }

    [Fact]
    public void Switches_WhenCurrentSilentAndOtherPlays()
    {
        var f = new AutoFollower(Self);
        f.Update([App(1, "chrome")], T0);
        f.Update([App(1, "chrome")], T0.AddSeconds(2));
        // Chrome dừng ở giây 3, VLC phát từ giây 4.
        f.Update([App(1, "chrome", false), App(2, "vlc")], T0.AddSeconds(4));
        Assert.Equal(AutoActionKind.None, f.Update([App(1, "chrome", false), App(2, "vlc")], T0.AddSeconds(5)).Kind);
        var a = f.Update([App(1, "chrome", false), App(2, "vlc")], T0.AddSeconds(6.5));
        Assert.Equal(AutoActionKind.Switch, a.Kind);
        Assert.Equal(2, a.Target!.ProcessId);
    }

    [Fact]
    public void PrefersForegroundApp_WhenSeveralPlay()
    {
        var f = new AutoFollower(Self);
        var apps = new[] { App(1, "chrome"), App(2, "vlc", front: true) };
        f.Update(apps, T0);
        var a = f.Update(apps, T0.AddSeconds(2));
        Assert.Equal(2, a.Target!.ProcessId);
    }

    [Fact]
    public void DoesNotSwitch_WhileCurrentStillSpeaking()
    {
        var f = new AutoFollower(Self);
        f.Update([App(1, "chrome", front: true)], T0);
        f.Update([App(1, "chrome", front: true)], T0.AddSeconds(2));
        for (int s = 3; s <= 10; s++)
        {
            f.NoteSpeech(T0.AddSeconds(s));
            var a = f.Update([App(1, "chrome", front: true), App(2, "spotify")], T0.AddSeconds(s));
            Assert.NotEqual(AutoActionKind.Switch, a.Kind);
        }
    }

    // ---------- Phần C: phụ đề bám khung video ----------

    private static readonly LayoutRect Monitor = new(0, 0, 1536, 864); // 1920×1080 ở 125%

    [Fact]
    public void SmallWindow_SubtitleInsideBottomCentre()
    {
        var win = new LayoutRect(100, 100, 800, 500);
        var p = VideoFrameLayout.Place(win, Monitor, minimized: false, frameHeight: 80);
        Assert.False(p.Hidden);
        Assert.Equal(640, p.Width, 3);                    // 80%
        Assert.Equal(win.Left + win.Width / 2, p.Left + p.Width / 2, 3);
        Assert.True(p.Top + 80 <= win.Bottom && p.Top >= win.Top);
        Assert.True(p.FontScale < 1);                     // cửa sổ thấp → chữ nhỏ
        Assert.True(p.FontScale >= VideoFrameLayout.MinFontScale);
    }

    [Fact]
    public void Fullscreen_BiggerFont_BottomOfScreen()
    {
        var p = VideoFrameLayout.Place(Monitor, Monitor, false, 100);
        var small = VideoFrameLayout.Place(new LayoutRect(0, 0, 1536, 820), Monitor, false, 100); // phóng to, chưa toàn màn hình
        Assert.True(VideoFrameLayout.IsFullscreen(Monitor, Monitor));
        Assert.False(VideoFrameLayout.IsFullscreen(new LayoutRect(0, 0, 1536, 820), Monitor));
        Assert.True(p.FontScale > small.FontScale);
        Assert.Equal(Monitor.Bottom - Monitor.Height * VideoFrameLayout.BottomGapFraction, p.Top + 100, 3);
    }

    [Fact]
    public void Width_ClampedAndNeverWiderThanWindow()
    {
        Assert.Equal(1228.8, VideoFrameLayout.Place(Monitor, Monitor, false, 100).Width, 3);
        Assert.Equal(1400, VideoFrameLayout.Place(new LayoutRect(0, 0, 2560, 1400), new LayoutRect(0, 0, 2560, 1440), false, 100).Width, 3);
        Assert.Equal(360, VideoFrameLayout.Place(new LayoutRect(0, 0, 400, 300), Monitor, false, 60).Width, 3);
        Assert.Equal(250, VideoFrameLayout.Place(new LayoutRect(0, 0, 250, 200), Monitor, false, 60).Width, 3);
    }

    [Fact]
    public void Minimized_OrTiny_Hidden()
    {
        Assert.True(VideoFrameLayout.Place(new LayoutRect(0, 0, 800, 600), Monitor, minimized: true, 80).Hidden);
        Assert.True(VideoFrameLayout.Place(new LayoutRect(0, 0, 150, 100), Monitor, false, 80).Hidden);
    }

    [Fact]
    public void SavedRelativePosition_FollowsWindow()
    {
        var win = new LayoutRect(100, 100, 1000, 600);
        var frame = new LayoutRect(200, 500, 800, 80);   // người dùng kéo lên trên khung video YouTube
        var rel = VideoFrameLayout.ToRelative(win, Monitor, frame);
        // Cửa sổ di chuyển và to ra: phụ đề đi theo, cùng tỷ lệ.
        var moved = new LayoutRect(300, 50, 1200, 720);
        var p = VideoFrameLayout.Place(moved, Monitor, false, 80, rel);
        Assert.Equal(moved.Left + rel.CenterX * moved.Width, p.Left + p.Width / 2, 3);
        Assert.Equal(moved.Top + rel.Bottom * moved.Height, p.Top + 80, 3);
    }

    [Fact]
    public void SecondMonitor_StaysOnThatMonitor()
    {
        var mon2 = new LayoutRect(1536, 0, 1920, 1080);
        var win = new LayoutRect(1700, 100, 1200, 700);
        var p = VideoFrameLayout.Place(win, mon2, false, 80);
        Assert.True(p.Left >= win.Left && p.Left + p.Width <= win.Right);
    }

    // ---------- Phần B: video tiếng Việt không dịch ----------

    [Theory]
    [InlineData("Xin chào các bạn, hôm nay mình sẽ hướng dẫn nấu phở.", true)]
    [InlineData("Video này giúp bạn học tiếng Anh nhanh hơn", true)]
    [InlineData("And to practice your listening comprehension.", false)]
    [InlineData("大座と航民間へ行きたいです。", false)]
    [InlineData("Café latte", false)]
    [InlineData("I went to the café near my résumé office yesterday", false)]
    public void Detects_Vietnamese(string text, bool expected) => Assert.Equal(expected, VietnameseDetector.IsVietnamese(text));

    [Fact]
    public void Gate_SticksToVietnameseVideo_EvenForShortLines()
    {
        var g = new VietnameseVideoGate();
        Assert.True(g.Add("Xin chào các bạn, hôm nay mình nấu phở."));
        Assert.True(g.Add("Đầu tiên là nước dùng thật ngon."));
        Assert.True(g.Add("Rồi thêm hành lá vào nhé các bạn."));
        Assert.True(g.Add("OK"));                         // câu ngắn không dấu vẫn coi là video tiếng Việt
        var e = new VietnameseVideoGate();
        Assert.False(e.Add("OK"));
        Assert.False(e.Add("This is my second video."));
    }
}
