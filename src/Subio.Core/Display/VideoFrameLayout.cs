namespace Subio.Core.Display;

/// <summary>Vị trí phụ đề mà người dùng đã kéo, lưu tương đối theo cửa sổ app (0–1): tâm ngang và đáy khung.</summary>
public readonly record struct RelativePlacement(double CenterX, double Bottom);

/// <summary>Khung phụ đề cần đặt (điểm ảnh logic) và cỡ chữ (hệ số so với cỡ gốc).</summary>
public readonly record struct FramePlacement(double Left, double Top, double Width, double MaxHeight, double FontScale, bool Hidden);

/// <summary>
/// Việc 11 phần C: đặt phụ đề theo cửa sổ app đang phát, không phụ thuộc WPF để test được.
/// <list type="bullet">
/// <item>Cửa sổ thường: khung giữa, sát đáy bên trong cửa sổ, rộng 80% cửa sổ (tối thiểu <see cref="MinWidth"/>,
/// tối đa <see cref="MaxWidth"/>, không rộng hơn cửa sổ); cỡ chữ theo chiều cao cửa sổ.</item>
/// <item>Toàn màn hình (cửa sổ phủ kín màn hình): chữ to hơn, giữa phía dưới màn hình.</item>
/// <item>Cửa sổ thu nhỏ / quá bé: ẩn.</item>
/// <item>Người dùng đã kéo phụ đề cho app này: dùng vị trí tương đối đã nhớ.</item>
/// </list>
/// </summary>
public static class VideoFrameLayout
{
    public const double WidthFraction = 0.80;
    public const double MinWidth = 360;
    public const double MaxWidth = 1400;
    public const double MinFontScale = 0.6;
    public const double MaxFontScale = 1.5;
    /// <summary>Chiều cao cửa sổ ứng với cỡ chữ gốc (hệ số 1).</summary>
    public const double ReferenceHeight = 900;
    public const double FullscreenFontBoost = 1.2;
    /// <summary>Khoảng hở từ đáy cửa sổ (cửa sổ thường) / đáy màn hình (toàn màn hình) tới đáy khung, tính theo chiều cao.</summary>
    public const double BottomGapFraction = 0.035; // việc 14: hạ thấp để ít che hình (trước 6%)
    /// <summary>Cửa sổ nhỏ hơn thế này thì ẩn phụ đề.</summary>
    public const double MinWindowWidth = 200, MinWindowHeight = 150;

    /// <summary>Cửa sổ phủ kín màn hình (chênh ≤ 2 điểm ảnh mỗi cạnh) = toàn màn hình.</summary>
    public static bool IsFullscreen(LayoutRect window, LayoutRect monitor) =>
        Math.Abs(window.Left - monitor.Left) <= 2 && Math.Abs(window.Top - monitor.Top) <= 2
        && Math.Abs(window.Right - monitor.Right) <= 2 && Math.Abs(window.Bottom - monitor.Bottom) <= 2;

    /// <param name="window">Cửa sổ app đang phát (DIP).</param>
    /// <param name="monitor">Màn hình chứa cửa sổ đó (DIP, cả màn hình).</param>
    /// <param name="minimized">Cửa sổ đang thu nhỏ xuống taskbar.</param>
    /// <param name="frameHeight">Chiều cao hiện tại của khung phụ đề (để đặt đáy).</param>
    /// <param name="saved">Vị trí người dùng đã kéo cho app này, nếu có.</param>
    public static FramePlacement Place(LayoutRect window, LayoutRect monitor, bool minimized, double frameHeight, RelativePlacement? saved = null)
    {
        if (minimized || window.Width < MinWindowWidth || window.Height < MinWindowHeight)
            return new FramePlacement(0, 0, MinWidth, 0, 1, Hidden: true);

        bool full = IsFullscreen(window, monitor);
        var area = full ? monitor : window;
        double width = Math.Min(Math.Clamp(area.Width * WidthFraction, MinWidth, MaxWidth), area.Width);
        double scale = Math.Clamp(area.Height / ReferenceHeight, MinFontScale, MaxFontScale) * (full ? FullscreenFontBoost : 1);
        scale = Math.Min(scale, MaxFontScale);
        double maxHeight = Math.Max(60, area.Height * 0.4);

        double centerX, bottom;
        if (saved is { } s)
        {
            centerX = area.Left + Math.Clamp(s.CenterX, 0, 1) * area.Width;
            bottom = area.Top + Math.Clamp(s.Bottom, 0, 1) * area.Height;
        }
        else
        {
            centerX = area.Left + area.Width / 2;
            bottom = area.Bottom - area.Height * BottomGapFraction;
        }
        double left = Math.Clamp(centerX - width / 2, area.Left, area.Right - width);
        double top = Math.Clamp(bottom - frameHeight, area.Top, Math.Max(area.Top, area.Bottom - frameHeight));
        return new FramePlacement(left, top, width, maxHeight, scale, Hidden: false);
    }

    /// <summary>Đổi vị trí khung vừa kéo thành vị trí tương đối theo cửa sổ (hoặc màn hình nếu toàn màn hình).</summary>
    public static RelativePlacement ToRelative(LayoutRect window, LayoutRect monitor, LayoutRect frame)
    {
        var area = IsFullscreen(window, monitor) ? monitor : window;
        return new RelativePlacement(
            Math.Clamp((frame.Left + frame.Width / 2 - area.Left) / Math.Max(1, area.Width), 0, 1),
            Math.Clamp((frame.Bottom - area.Top) / Math.Max(1, area.Height), 0, 1));
    }
}
