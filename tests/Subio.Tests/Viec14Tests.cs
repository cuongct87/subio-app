using Subio.Core.Display;

namespace Subio.Tests;

/// <summary>Việc 14: phụ đề không khung, chữ nhỏ hơn, tùy chọn kiểu / màu / cỡ chữ.</summary>
public class Viec14Tests
{
    [Fact]
    public void Default_IsPlainNoFrame_SmallAt75Percent()
    {
        Assert.Equal(0u, SubtitleLook.FrameBackground(SubtitleStyleKind.Plain));       // không khung
        Assert.False(SubtitleLook.HasOutline(SubtitleStyleKind.Plain));                 // không viền
        Assert.Equal(22.5, SubtitleLook.FontSize(SubtitleLook.OldBig, SubtitleTextSize.Small, 1), 1);   // 30 → 22,5
        Assert.Equal(16.5, SubtitleLook.FontSize(SubtitleLook.OldSmall, SubtitleTextSize.Small, 1), 1); // 22 → 16,5
    }

    [Fact]
    public void Options_Change_LookAsExpected()
    {
        Assert.True(SubtitleLook.HasOutline(SubtitleStyleKind.Outline));
        Assert.Equal(0u, SubtitleLook.FrameBackground(SubtitleStyleKind.Outline));
        Assert.True((SubtitleLook.FrameBackground(SubtitleStyleKind.Dim) >> 24) is > 0 and < 0xCC);
        Assert.Equal(0xCCu, SubtitleLook.FrameBackground(SubtitleStyleKind.Black) >> 24);
        Assert.Equal(0xFFFFFFFFu, SubtitleLook.TextColor(SubtitleTextColor.White));
        Assert.NotEqual(SubtitleLook.TextColor(SubtitleTextColor.White), SubtitleLook.TextColor(SubtitleTextColor.Yellow));
        Assert.True(SubtitleLook.SizeFactor(SubtitleTextSize.Small) < SubtitleLook.SizeFactor(SubtitleTextSize.Medium));
        Assert.True(SubtitleLook.SizeFactor(SubtitleTextSize.Medium) < SubtitleLook.SizeFactor(SubtitleTextSize.Large));
    }

    [Fact]
    public void Size_StillScalesWithVideoWindow()
    {
        double small = SubtitleLook.FontSize(SubtitleLook.OldBig, SubtitleTextSize.Small, 0.6);
        double full = SubtitleLook.FontSize(SubtitleLook.OldBig, SubtitleTextSize.Small, 1.44);
        Assert.True(small < full);
    }

    [Fact]
    public void Subtitle_SitsLowerInVideoWindow()
    {
        var win = new LayoutRect(0, 0, 1536, 864);
        var p = VideoFrameLayout.Place(win, win, false, 80);
        Assert.True(win.Bottom - (p.Top + 80) <= 864 * 0.04); // khoảng cách tới đáy ≤ 4%
    }
}
