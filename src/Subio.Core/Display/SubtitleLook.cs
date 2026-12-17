namespace Subio.Core.Display;

/// <summary>Việc 14 + Việc 17: kiểu chữ phụ đề. Mặc định chữ viền đen (không nền mờ) để đọc rõ trên cả nền sáng lẫn tối.</summary>
public enum SubtitleStyleKind
{
    /// <summary>Chữ trơn, không khung, không viền.</summary>
    Plain,
    /// <summary>Chữ có viền đen, không nền mờ (mặc định từ Việc 17, founder 12/12/2026).</summary>
    Outline,
    /// <summary>Nền đen mờ sau chữ.</summary>
    Dim,
    /// <summary>Nền đen đặc (như trước việc 14).</summary>
    Black,
}

/// <summary>Màu chữ. Số thứ tự được lưu trong settings.json: chỉ thêm vào cuối, không đổi thứ tự.</summary>
public enum SubtitleTextColor
{
    White,
    /// <summary>Màu vàng (mặc định từ Việc 17, đi kèm Chữ viền đen).</summary>
    Yellow,
    /// <summary>Bản hoàn chỉnh (A5): nền sau phụ đề sáng thì chữ đậm, nền tối thì chữ trắng.</summary>
    Auto,
}

public enum SubtitleTextSize { Small, Medium, Large }

/// <summary>Cách vẽ phụ đề: tính từ lựa chọn của khách (không phụ thuộc WPF, có test).</summary>
public static class SubtitleLook
{
    /// <summary>Cỡ chữ gốc trước việc 14: câu đang nói 30, câu trước 22, chữ gốc nhỏ (Song ngữ) 20, dòng nhắc 13.</summary>
    public const double OldBig = 30, OldSmall = 22, OldOriginal = 20, OldNotice = 13;

    /// <summary>Nhỏ = 75% cỡ cũ (mặc định, founder), Vừa = 90%, Lớn = 110%.</summary>
    public static double SizeFactor(SubtitleTextSize size) => size switch
    {
        SubtitleTextSize.Medium => 0.9,
        SubtitleTextSize.Large => 1.1,
        _ => 0.75,
    };

    /// <summary>Màu nền khung (ARGB). Chữ trơn / chữ viền: trong suốt. Nền mờ: đen 45%. Nền đen: đen 80% (như cũ).</summary>
    public static uint FrameBackground(SubtitleStyleKind style) => style switch
    {
        SubtitleStyleKind.Dim => 0x73000000,
        SubtitleStyleKind.Black => 0xCC000000,
        _ => 0x00000000,
    };

    /// <summary>Khi mở khóa để kéo (Ctrl+Alt+L) cần nền gần trong suốt nhưng vẫn bắt được chuột.</summary>
    public const uint DragBackground = 0x14000000;

    public static bool HasOutline(SubtitleStyleKind style) => style == SubtitleStyleKind.Outline;

    /// <summary>Màu chữ chính thức (ARGB). Tự động: trắng khi nền tối (<paramref name="autoDark"/> = false), xanh đen khi nền sáng.</summary>
    public static uint TextColor(SubtitleTextColor color, bool autoDark = false) => color switch
    {
        SubtitleTextColor.Yellow => 0xFFFFE600,
        SubtitleTextColor.Auto when autoDark => AutoDarkText,
        _ => 0xFFFFFFFF,
    };

    /// <summary>Chữ đậm trên nền sáng: xanh đen (founder: "đen / xanh đậm").</summary>
    public const uint AutoDarkText = 0xFF0B1A33;

    /// <summary>Chữ gốc nhỏ ở chế độ Song ngữ: vàng nhạt trên nền tối, nâu đậm trên nền sáng.</summary>
    public static uint OriginalColor(bool autoDark) => autoDark ? 0xFF5A3200 : 0xFFFFE082;

    /// <summary>
    /// Màu tự động chỉ có nghĩa khi chữ nằm thẳng trên hình (chữ trơn / chữ viền).
    /// Nền mờ / nền đen thì sau chữ luôn tối: giữ chữ trắng, khỏi đo độ sáng.
    /// </summary>
    public static bool UsesAutoColor(SubtitleStyleKind style, SubtitleTextColor color) =>
        color == SubtitleTextColor.Auto && style is SubtitleStyleKind.Plain or SubtitleStyleKind.Outline;

    /// <summary>Việc 17: mặc định mới = Chữ viền đen + màu Vàng, giữ nguyên cỡ Nhỏ (không dùng nền mờ).</summary>
    public const SubtitleStyleKind DefaultStyle = SubtitleStyleKind.Outline;
    public const SubtitleTextColor DefaultColor = SubtitleTextColor.Yellow;
    public const SubtitleTextSize DefaultSize = SubtitleTextSize.Small;

    /// <summary>
    /// Việc 17: độ dày viền đen 2 lớp cho kiểu Chữ viền đen (không thêm nền mờ).
    /// Bản cũ dùng 1 lớp BlurRadius = 4 hơi mỏng khi chữ vàng nằm trên nền trắng/hồng/trời sáng;
    /// tăng lên 2 lớp: lớp trong 3,5 (ôm sát nét chữ) + lớp ngoài 5,5 (đặc viền đen).
    /// </summary>
    public const double OutlineInnerBlur = 3.5;
    public const double OutlineOuterBlur = 5.5;

    /// <summary>Phiên bản lựa chọn kiểu chữ trong settings.json. 1 = màu Tự động; 2 = mặc định Chữ viền đen + Vàng (Việc 17).</summary>
    public const int LookVersion = 2;

    /// <summary>
    /// Đọc settings cũ (v0 → v1): ai đang để màu Trắng mặc định thì chuyển sang Tự động.
    /// Ai đã chọn Vàng thì giữ Vàng.
    /// </summary>
    public static SubtitleTextColor MigrateColor(int savedVersion, SubtitleTextColor saved) =>
        savedVersion < 1 && saved == SubtitleTextColor.White ? SubtitleTextColor.Auto : saved;

    /// <summary>
    /// Việc 17: chuyển đổi người dùng cũ lên mặc định mới (Chữ viền đen + Vàng) CHỈ KHI họ vẫn đang để đúng mặc định cũ
    /// (v1: Chữ trơn + Tự động; hoặc v0: Chữ trơn + Trắng). Ai đã tự chọn kiểu / màu khác thì giữ nguyên.
    /// </summary>
    public static (SubtitleStyleKind Style, SubtitleTextColor Color) MigrateLook(
        int savedVersion, SubtitleStyleKind savedStyle, SubtitleTextColor savedColor)
    {
        if (savedVersion < 1) savedColor = MigrateColor(savedVersion, savedColor);
        if (savedVersion < 2 && savedStyle == SubtitleStyleKind.Plain && savedColor == SubtitleTextColor.Auto)
            return (DefaultStyle, DefaultColor);
        return (savedStyle, savedColor);
    }

    /// <summary>Cỡ chữ thật = cỡ cũ × hệ số cỡ chữ khách chọn × hệ số theo cửa sổ video (việc 11).</summary>
    public static double FontSize(double oldSize, SubtitleTextSize size, double windowScale) =>
        Math.Round(oldSize * SizeFactor(size) * windowScale, 1);
}
