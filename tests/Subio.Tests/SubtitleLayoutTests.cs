using Subio.Core.Display;

namespace Subio.Tests;

/// <summary>Việc 10: kích thước / vị trí khung phụ đề ở nhiều độ phân giải và tỷ lệ màn hình.</summary>
public class SubtitleLayoutTests
{
    /// <summary>Vùng làm việc theo DIP của một màn hình (px vật lý, tỷ lệ, taskbar 48 px vật lý ở đáy).</summary>
    private static LayoutRect Work(int pxWidth, int pxHeight, double scale, double leftPx = 0) =>
        new(leftPx / scale, 0, pxWidth / scale, (pxHeight - 48) / scale);

    public static IEnumerable<object[]> Screens() => new[]
    {
        new object[] { 1366, 768, 1.00 },
        new object[] { 1920, 1080, 1.00 },
        new object[] { 1920, 1080, 1.25 }, // laptop founder (ASUS Vivobook)
        new object[] { 1920, 1080, 1.50 },
        new object[] { 2560, 1440, 1.25 },
        new object[] { 2560, 1600, 1.50 },
        new object[] { 3840, 2160, 1.50 },
        new object[] { 3840, 2160, 1.00 },
        new object[] { 1280, 720, 1.50 },
    };

    [Theory, MemberData(nameof(Screens))]
    public void Khung_rong_70_phan_tram_trong_600_1400_va_nam_tron_trong_man_hinh(int w, int h, double scale)
    {
        var work = Work(w, h, scale);
        double width = SubtitleLayout.FrameWidth(work);
        double expected = Math.Min(Math.Clamp(work.Width * 0.7, 600, 1400), work.Width - 16);
        Assert.Equal(expected, width, 3);
        Assert.True(width >= Math.Min(600, work.Width - 16));
        Assert.True(width <= 1400);
        Assert.True(width <= work.Width);

        double height = 120;
        var (left, top) = SubtitleLayout.DefaultPosition(work, width, height);
        Assert.Equal(work.Left + work.Width / 2, left + width / 2, 3); // giữa
        Assert.True(left >= work.Left && left + width <= work.Right);
        Assert.Equal(work.Bottom - SubtitleLayout.BottomMargin, top + height, 3); // phía dưới
        Assert.True(SubtitleLayout.IsUsable(work, new LayoutRect(left, top, width, height)));
    }

    [Fact]
    public void Laptop_founder_1920x1080_125_phan_tram()
    {
        var work = Work(1920, 1080, 1.25); // 1536 x 825.6 DIP
        Assert.Equal(1075.2, SubtitleLayout.FrameWidth(work), 3);
        Assert.Equal(200, SubtitleLayout.MaxFrameHeight(work));
    }

    [Fact]
    public void Man_hinh_hep_hon_600_thi_khung_vua_man_hinh()
    {
        var work = new LayoutRect(0, 0, 500, 400);
        Assert.Equal(484, SubtitleLayout.FrameWidth(work));
        Assert.Equal(200, SubtitleLayout.MaxFrameHeight(work));
        Assert.Equal(150, SubtitleLayout.MaxFrameHeight(new LayoutRect(0, 0, 500, 300)));
    }

    [Fact]
    public void Man_hinh_thu_hai_ben_phai_van_dat_giua_man_hinh_do()
    {
        var work = Work(2560, 1440, 1.0, leftPx: 1920);
        double width = SubtitleLayout.FrameWidth(work);
        var (left, _) = SubtitleLayout.DefaultPosition(work, width, 100);
        Assert.Equal(1920 + (2560 - width) / 2, left, 3);
    }

    [Fact]
    public void Khung_bi_co_ngang_nhu_loi_founder_la_vo_ly()
    {
        var work = Work(1920, 1080, 1.25);
        // Lỗi thật: Width = 1.6 DIP, cao 880 DIP, Top âm.
        Assert.False(SubtitleLayout.IsUsable(work, new LayoutRect(767.2, 93.6, 1.6, 881.6)));
    }

    [Fact]
    public void Vi_tri_ngoai_man_hinh_hoac_khong_phai_so_la_vo_ly()
    {
        var work = Work(1920, 1080, 1.0);
        double w = SubtitleLayout.FrameWidth(work);
        Assert.False(SubtitleLayout.IsUsable(work, new LayoutRect(5000, 500, w, 100)));        // màn hình đã rút
        Assert.False(SubtitleLayout.IsUsable(work, new LayoutRect(-w + 50, 500, w, 100)));     // gần như ra ngoài trái
        Assert.False(SubtitleLayout.IsUsable(work, new LayoutRect(double.NaN, 500, w, 100)));
        Assert.False(SubtitleLayout.IsUsable(work, new LayoutRect(100, 500, w, 0)));
        Assert.False(SubtitleLayout.IsUsable(work, new LayoutRect(100, 100, w, 900)));         // cao quá trần
        Assert.True(SubtitleLayout.IsUsable(work, new LayoutRect(100, 200, w, 120)));          // người dùng kéo lên trên: giữ
    }

    [Fact]
    public void Nut_doi_kieu_phu_de_o_goc_duoi_phai_vung_goc()
    {
        var bounds = Work(1920, 1080, 1.25);
        var (left, top) = SubtitleLayout.CornerButtonPosition(bounds, 70, 24);
        Assert.Equal(bounds.Right - 70 - SubtitleLayout.CornerButtonMargin, left, 3);
        Assert.Equal(bounds.Bottom - 24 - SubtitleLayout.CornerButtonMargin, top, 3);
        Assert.Equal(5, SubtitleLayout.CornerButtonMargin);
    }

    [Fact]
    public void Nut_doi_kieu_khong_vuot_mep_khi_vung_goc_rat_hep()
    {
        var bounds = new LayoutRect(0, 0, 40, 30);
        var (left, top) = SubtitleLayout.CornerButtonPosition(bounds, 70, 24);
        Assert.Equal(bounds.Left, left);                    // nút rộng hơn vùng: kẹp về mép trái
        Assert.Equal(bounds.Bottom - 24 - SubtitleLayout.CornerButtonMargin, top, 3); // dọc vừa: cách đáy 5 px
    }
}
