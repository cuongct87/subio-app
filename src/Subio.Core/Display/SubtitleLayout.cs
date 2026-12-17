namespace Subio.Core.Display;

/// <summary>Hình chữ nhật theo điểm ảnh logic (DIP, 1/96 inch) – đơn vị WPF dùng.</summary>
public readonly record struct LayoutRect(double Left, double Top, double Width, double Height)
{
    public double Right => Left + Width;
    public double Bottom => Top + Height;
}

/// <summary>
/// Việc 10: tính kích thước và vị trí khung phụ đề, không phụ thuộc WPF để test được.
/// Khung luôn rộng cố định theo màn hình đang dùng (70% vùng làm việc, 600–1400 DIP),
/// chỉ chiều cao co giãn theo chữ (có trần), đặt giữa phía dưới; vị trí vô lý thì về mặc định.
/// </summary>
public static class SubtitleLayout
{
    public const double WidthFraction = 0.70;
    public const double MinFrameWidth = 600;
    public const double MaxFrameWidth = 1400;
    /// <summary>Trần chiều cao: khoảng 3 dòng chữ (1 dòng câu trước + 2 dòng câu hiện tại) cộng lề và dòng nhắc.</summary>
    public const double MaxFrameHeightDip = 200;
    /// <summary>Khoảng cách từ đáy vùng làm việc (trên thanh taskbar) tới đáy khung.</summary>
    public const double BottomMargin = 60;
    /// <summary>Chừa lề hai bên khi màn hình hẹp hơn chiều rộng tối thiểu.</summary>
    public const double EdgeMargin = 8;
    /// <summary>Khoảng cách từ góc dưới-phải tới nút đổi kiểu phụ đề (~5 px theo yêu cầu founder).</summary>
    public const double CornerButtonMargin = 5;

    /// <summary>Chiều rộng khung: 70% vùng làm việc, kẹp trong [600, 1400], nhưng không rộng hơn màn hình.</summary>
    public static double FrameWidth(LayoutRect workArea)
    {
        double width = Math.Clamp(workArea.Width * WidthFraction, MinFrameWidth, MaxFrameWidth);
        return Math.Max(1, Math.Min(width, workArea.Width - 2 * EdgeMargin));
    }

    /// <summary>Chiều cao tối đa của khung: 200 DIP, nhưng không quá nửa vùng làm việc.</summary>
    public static double MaxFrameHeight(LayoutRect workArea) =>
        Math.Max(1, Math.Min(MaxFrameHeightDip, workArea.Height / 2));

    /// <summary>Góc trên trái mặc định: giữa theo chiều ngang, đáy khung cách đáy vùng làm việc 60 DIP.</summary>
    public static (double Left, double Top) DefaultPosition(LayoutRect workArea, double width, double height)
    {
        double left = workArea.Left + (workArea.Width - width) / 2;
        double top = workArea.Bottom - height - BottomMargin;
        return (left, Math.Max(workArea.Top, top));
    }

    /// <summary>
    /// Vị trí / kích thước hiện tại có dùng được không: rộng đúng như tính (±2 DIP), cao trong khoảng hợp lý,
    /// và ít nhất 60% diện tích nằm trong vùng làm việc. Sai thì đưa về mặc định.
    /// </summary>
    public static bool IsUsable(LayoutRect workArea, LayoutRect window)
    {
        if (!double.IsFinite(window.Left) || !double.IsFinite(window.Top) ||
            !double.IsFinite(window.Width) || !double.IsFinite(window.Height)) return false;
        if (Math.Abs(window.Width - FrameWidth(workArea)) > 2) return false;
        if (window.Height <= 0 || window.Height > MaxFrameHeight(workArea) + 2) return false;
        double w = Math.Min(window.Right, workArea.Right) - Math.Max(window.Left, workArea.Left);
        double h = Math.Min(window.Bottom, workArea.Bottom) - Math.Max(window.Top, workArea.Top);
        if (w <= 0 || h <= 0) return false;
        return w * h >= 0.6 * window.Width * window.Height;
    }

    /// <summary>
    /// Nút đổi kiểu phụ đề (một nút nhỏ duy nhất): góc dưới bên phải <paramref name="bounds"/>,
    /// cách mép <see cref="CornerButtonMargin"/> — độc lập với khung phụ đề, không che chữ dịch.
    /// <paramref name="bounds"/> là toàn màn hình khi video fullscreen, vùng làm việc khi không.
    /// </summary>
    public static (double Left, double Top) CornerButtonPosition(LayoutRect bounds, double width, double height)
    {
        double left = bounds.Right - width - CornerButtonMargin;
        double top = bounds.Bottom - height - CornerButtonMargin;
        return (Math.Max(bounds.Left, left), Math.Max(bounds.Top, top));
    }
}
