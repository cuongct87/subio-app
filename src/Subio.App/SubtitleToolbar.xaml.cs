using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Subio.App.Interop;
using Subio.Core.Display;
using Subio.Core.Translation;

namespace Subio.App;

/// <summary>
/// Nút nhỏ đổi kiểu phụ đề, dính góc dưới bên phải vùng làm việc (~10 px từ mép),
/// độc lập với khung phụ đề chính. Hiện/ẩn theo khung phụ đề; tự khẳng định topmost
/// trên luồng riêng để không bị video fullscreen che (cùng lỗi với khung phụ đề).
/// </summary>
public partial class SubtitleToolbar : Window
{
    private readonly SubtitleWindow _subtitle;
    private IntPtr _hwnd;
    private System.Threading.Timer? _topmostTimer;
    private readonly DispatcherTimer _posTimer = new() { Interval = TimeSpan.FromMilliseconds(700) };

    public SubtitleToolbar(SubtitleWindow subtitle)
    {
        InitializeComponent();
        _subtitle = subtitle;
        // Bấm nút không lấy focus khỏi video (ví dụ video đang toàn màn hình).
        SourceInitialized += (_, _) =>
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            Win32.SetExStyle(this, Win32.WS_EX_TOOLWINDOW | Win32.WS_EX_NOACTIVATE, 0);
            _topmostTimer = new System.Threading.Timer(_ =>
            {
                if (_hwnd != IntPtr.Zero && Subio.Windows.Sessions.AppWindows.IsVisible(_hwnd))
                    Win32.KeepTopmost(_hwnd);
            }, null, TimeSpan.FromMilliseconds(300), TimeSpan.FromMilliseconds(300));
        };
        Closed += (_, _) => _topmostTimer?.Dispose();
        // Vị trí góc màn hình có thể đổi khi video đổi màn hình / fullscreen / taskbar ẩn —
        // kiểm tra lại định kỳ, không chỉ khi khung phụ đề đổi chỗ.
        _posTimer.Tick += (_, _) => FollowSubtitle();
        _posTimer.Start();
        // SizeToContent bị bỏ: cửa sổ AllowsTransparency tự phóng to gấp ~2,3 lần nội dung
        // (đo thực tế 56×15 DIP thành 133×38). Tự đo DesiredSize của nút rồi đặt Width/Height tay.
        DpiChanged += (_, _) => FitToContent();
        ContentRendered += (_, _) => FitToContent();
        FitToContent();
        subtitle.LocationChanged += (_, _) => FollowSubtitle();
        subtitle.SizeChanged += (_, _) => FollowSubtitle();
        subtitle.IsVisibleChanged += (_, _) =>
        {
            // Việc 10: KHÔNG gọi Show() ngay trong sự kiện này. Sự kiện bắn ra giữa lúc khung phụ đề đang Show(),
            // Show() chen vào làm khung phụ đề bị ghi đè Width = 1.6 (khung co còn một đường dọc mảnh).
            // Chờ khung phụ đề dàn trang xong rồi mới hiện thanh nút.
            if (subtitle.IsVisible)
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
                {
                    if (!_subtitle.IsVisible) return;
                    Show();
                    FollowSubtitle();
                });
            else Hide();
        };
        SizeChanged += (_, _) => FollowSubtitle();
    }

    public event EventHandler? ModeClicked;

    public void SetMode(SubtitleMode mode)
    {
        ModeButton.Content = SubtitleModes.DisplayName(mode);
        FitToContent();
    }

    /// <summary>Đặt Width/Height đúng bằng kích thước mong muốn của nút (DIP).</summary>
    private void FitToContent()
    {
        ModeButton.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var d = ModeButton.DesiredSize;
        if (d.Width <= 0 || d.Height <= 0) return;
        Width = Math.Ceiling(d.Width);
        Height = Math.Ceiling(d.Height);
    }

    private void FollowSubtitle()
    {
        if (!_subtitle.IsVisible || !IsVisible) return;
        var (left, top) = SubtitleLayout.CornerButtonPosition(_subtitle.ButtonCornerBounds, ActualWidth, ActualHeight);
        Left = left;
        Top = top;
    }

    private void OnModeClick(object sender, RoutedEventArgs e) => ModeClicked?.Invoke(this, EventArgs.Empty);
}
