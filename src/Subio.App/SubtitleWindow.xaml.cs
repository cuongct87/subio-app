using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Subio.App.Interop;
using Subio.Core.Diagnostics;
using Subio.Core.Display;
using Subio.Core.Translation;

namespace Subio.App;

/// <summary>
/// Cửa sổ phụ đề: trong suốt, luôn trên cùng, chuột bấm xuyên qua.
/// Ctrl+Alt+L mở khóa để kéo đổi vị trí, bấm lần nữa để khóa lại.
/// Ctrl+Alt+M đổi kiểu phụ đề (Tiếng Việt → Tiếng gốc → Song ngữ).
/// Giữ chữ gốc và bản dịch của 2 câu gần nhất, nên đổi kiểu không cần gọi lại API.
/// </summary>
public partial class SubtitleWindow : Window
{
    private const int LockHotkeyId = 0x5B10;
    private const int ModeHotkeyId = 0x5B11;
    private HwndSource? _source;
    private IntPtr _hwnd;
    private System.Threading.Timer? _topmostTimer;
    private bool _unlocked;

    // Việc 10b: chọn chữ cho từng dòng nằm ở Subio.Core.Display.SubtitleBoard (có test).
    private readonly SubtitleBoard _board = new();
    private DispatcherTimer? _recheckTimer;
    private SubtitleMode _mode = SubtitleMode.Vietnamese;
    private bool _translationEnabled;

    public SubtitleWindow()
    {
        InitializeComponent();
        SourceInitialized += OnSourceInitialized;
        // Việc 10: mỗi lần hiện lại thì kiểm tra kích thước / vị trí (sau khi WPF dàn trang xong).
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible) Dispatcher.BeginInvoke(DispatcherPriority.Loaded, EnsureLayout);
        };
        SizeChanged += OnSizeChanged;
        DpiChanged += (_, _) => Dispatcher.BeginInvoke(DispatcherPriority.Loaded, EnsureLayout);
        MouseLeftButtonDown += OnMouseLeftButtonDown;
        Closed += OnClosed;
    }

    /// <summary>Báo kết quả đăng ký phím tắt Ctrl+Alt+L (false nếu app khác đã chiếm).</summary>
    public bool HotkeyRegistered { get; private set; }

    /// <summary>false nếu app khác đã chiếm Ctrl+Alt+M.</summary>
    public bool ModeHotkeyRegistered { get; private set; }

    /// <summary>Người dùng bấm Ctrl+Alt+M.</summary>
    public event EventHandler? ModeCycleRequested;


    public SubtitleMode Mode
    {
        get => _mode;
        set { _mode = value; Render(); }
    }

    /// <summary>Có dịch không (có khóa Gemini). Không dịch thì chế độ Tiếng Việt hiện chữ gốc như thường.</summary>
    public bool TranslationEnabled
    {
        get => _translationEnabled;
        set { _translationEnabled = value; Render(); }
    }

    /// <summary>Chữ chính thức khi chốt đoạn. Rỗng = đoạn đó không có chữ (xóa chữ tạm nếu có).</summary>
    public void ShowFinal(int index, string text)
    {
        _board.SetFinal(index, text);
        Render();
    }

    /// <summary>Chữ tạm (màu nhạt) của đoạn đang nói dở; chữ chính thức sẽ thay thế khi chốt đoạn.</summary>
    public void ShowPartial(int index, string text)
    {
        _board.SetPartial(index, text);
        Render();
    }

    /// <summary>Bản dịch chốt của một câu. null = dịch lỗi.</summary>
    public void ShowTranslation(int index, string? vietnamese)
    {
        _board.SetTranslation(index, vietnamese);
        Render();
    }

    /// <summary>Việc 10b: bản dịch sớm (nhạt) của câu đang nói.</summary>
    public void ShowDraft(int index, string vietnamese)
    {
        _board.SetDraft(index, vietnamese);
        Render();
    }

    /// <summary>Việc 10b: câu này được gộp vào câu sau để dịch chung.</summary>
    public void MarkMerged(int index)
    {
        _board.SetMerged(index);
        Render();
    }

    public bool HasVietnamese(int index) => _board.HasVietnamese(index);

    /// <summary>Việc 13: câu đoán từ kịch bản (hiện ngay khi bắt đầu nói).</summary>
    public void ShowGuess(int index, string vietnamese)
    {
        _board.SetGuess(index, vietnamese);
        Render();
    }

    /// <summary>Việc 13: câu đoán sai – ẩn ngay.</summary>
    public void ClearTranslation(int index)
    {
        _board.ClearTranslation(index);
        Render();
    }

    /// <summary>Việc 10b: câu gộp – chữ gốc hiện là cả câu đã ghép.</summary>
    public void ShowJoinedOriginal(int index, string joined)
    {
        _board.SetJoinedOriginal(index, joined);
        Render();
    }

    private System.Windows.Threading.DispatcherTimer? _noticeTimer;

    /// <summary>Dòng nhắc nhỏ màu vàng dưới phụ đề, tự ẩn sau <paramref name="duration"/>.</summary>
    public void ShowNotice(string text, TimeSpan duration)
    {
        NoticeLine.Text = text;
        NoticeLine.Visibility = Visibility.Visible;
        _noticeTimer?.Stop();
        _noticeTimer = new System.Windows.Threading.DispatcherTimer { Interval = duration };
        _noticeTimer.Tick += (_, _) => { NoticeLine.Visibility = Visibility.Collapsed; _noticeTimer?.Stop(); };
        _noticeTimer.Start();
    }

    /// <summary>Việc 16 (lỗi 1): hiện dòng trạng thái "Đang chậm N giây…" khi hàng dịch bị dồn; null để ẩn.</summary>
    public void SetLagStatus(int? lagSeconds)
    {
        if (lagSeconds is { } s && s > 0)
        {
            LagLine.Text = $"Đang chậm {s} giây (đang gộp câu để đuổi kịp)…";
            LagLine.Visibility = Visibility.Visible;
        }
        else if (LagLine.Visibility != Visibility.Collapsed)
        {
            LagLine.Text = "";
            LagLine.Visibility = Visibility.Collapsed;
        }
    }

    public void ResetText()
    {
        NoticeLine.Visibility = Visibility.Collapsed;
        LagLine.Visibility = Visibility.Collapsed;
        _board.Reset();
        Render();
    }

    private void Render()
    {
        if (!IsInitialized) return;
        var frame = _board.Compose(_mode, _translationEnabled, DateTime.UtcNow);
        Set(PreviousLine, frame.Top, _fontScale);
        Set(CurrentLine, frame.Bottom, _fontScale);
        // Việc 14: không khung thì khỏi bo góc / đệm thừa; có nền thì giữ như cũ.
        // Câu tiếng Việt đang được giữ cho kịp đọc: vẽ lại khi hết giờ giữ.
        _recheckTimer?.Stop();
        if (frame.RecheckAt is { } at)
        {
            var wait = at - DateTime.UtcNow;
            _recheckTimer ??= CreateRecheckTimer();
            _recheckTimer.Interval = wait > TimeSpan.FromMilliseconds(20) ? wait : TimeSpan.FromMilliseconds(20);
            _recheckTimer.Start();
        }
    }

    private DispatcherTimer CreateRecheckTimer()
    {
        var t = new DispatcherTimer();
        t.Tick += (_, _) => { t.Stop(); Render(); };
        return t;
    }

    // ---- Việc 14 + Việc 17: kiểu chữ (mặc định Chữ viền đen + màu Vàng, cỡ Nhỏ, không nền mờ) ----

    private SubtitleStyleKind _style = SubtitleLook.DefaultStyle;
    private SubtitleTextColor _color = SubtitleLook.DefaultColor;
    private SubtitleTextSize _size = SubtitleLook.DefaultSize;
    // Bút vẽ chữ dùng lại (không đóng băng) để đổi màu ngay khi người dùng đổi tùy chọn.
    private readonly SolidColorBrush _finalBrush = new(ToColor(SubtitleLook.TextColor(SubtitleLook.DefaultColor)));
    private readonly SolidColorBrush _draftBrush = new(ToColor(SubtitleLook.TextColor(SubtitleLook.DefaultColor), 0xA0));
    private readonly SolidColorBrush _previousBrush = new(ToColor(SubtitleLook.TextColor(SubtitleLook.DefaultColor), 0xC8));
    private readonly SolidColorBrush _originalBrush = new(Color.FromRgb(0xFF, 0xE0, 0x82));

    // Việc 17: viền đen 2 lớp (3,5 trên chữ + 5,5 trên khung chữ, không nền mờ) thay vì 1 lớp 4 như bản cũ,
    // giúp chữ vàng nổi rõ trên nền trắng, hồng, bầu trời sáng.
    private static readonly System.Windows.Media.Effects.DropShadowEffect OutlineEffect = CreateOutline(Colors.Black, SubtitleLook.OutlineInnerBlur);
    private static readonly System.Windows.Media.Effects.DropShadowEffect OutlineOuterEffect = CreateOutline(Colors.Black, SubtitleLook.OutlineOuterBlur);
    private static readonly System.Windows.Media.Effects.DropShadowEffect OutlineLightEffect = CreateOutline(Colors.White, SubtitleLook.OutlineInnerBlur);
    private static readonly System.Windows.Media.Effects.DropShadowEffect OutlineOuterLightEffect = CreateOutline(Colors.White, SubtitleLook.OutlineOuterBlur);
    // 04B/05: viền MỎNG cho kiểu chữ trơn khi độ sáng nền không rõ (AutoTextColor.Uncertain).
    private static readonly System.Windows.Media.Effects.DropShadowEffect OutlineThinEffect = CreateOutline(Colors.Black, 2);
    private static readonly System.Windows.Media.Effects.DropShadowEffect OutlineThinLightEffect = CreateOutline(Colors.White, 2);

    private static System.Windows.Media.Effects.DropShadowEffect CreateOutline(Color color, double blur)
    {
        // WPF không có viền chữ sẵn: bóng sát chữ (ShadowDepth = 0) tạo viền ôm nét chữ, không có nền mờ.
        var e = new System.Windows.Media.Effects.DropShadowEffect
        {
            Color = color,
            ShadowDepth = 0,
            BlurRadius = blur,
            Opacity = 1,
            RenderingBias = System.Windows.Media.Effects.RenderingBias.Quality,
        };
        e.Freeze();
        return e;
    }

    private static SolidColorBrush Argb(uint argb, byte? alpha = null)
    {
        var b = new SolidColorBrush(ToColor(argb, alpha));
        b.Freeze();
        return b;
    }

    private static Color ToColor(uint argb, byte? alpha = null) =>
        Color.FromArgb(alpha ?? (byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb);

    /// <summary>Áp dụng kiểu chữ khách chọn (gọi lúc nào cũng được, có hiệu lực ngay).</summary>
    public void ApplyLook(SubtitleStyleKind style, SubtitleTextColor color, SubtitleTextSize size)
    {
        _style = style;
        _color = color;
        _size = size;
        if (SubtitleLook.UsesAutoColor(style, color))
        {
            _sampleTimer ??= CreateSampleTimer();
            _sampleTimer.Start();
            SampleOnce(); // đổi sang Tự động: đo ngay, khỏi chờ
        }
        else
        {
            _sampleTimer?.Stop();
            _autoColor.Reset();
        }
        SetTextColors(animate: false);
        NoticeLine.FontSize = Math.Round(SubtitleLook.OldNotice * Math.Max(1, SubtitleLook.SizeFactor(size)), 1);
        UpdateFrameBackground();
        Render();
    }

    // ---- Bản hoàn chỉnh (A5): màu chữ Tự động theo độ sáng hình quanh phụ đề ----

    private readonly AutoTextColor _autoColor = new();
    private DispatcherTimer? _sampleTimer;

    /// <summary>Đang dùng chữ đậm (màu Tự động, nền sáng). Để script đo / chụp ảnh đọc.</summary>
    public bool AutoDark => SubtitleLook.UsesAutoColor(_style, _color) && _autoColor.Dark;

    /// <summary>Độ sáng đo lần gần nhất (0–255, NaN = chưa đo được).</summary>
    public double LastLuma { get; private set; } = double.NaN;

    private DispatcherTimer CreateSampleTimer()
    {
        // 400 ms = 2,5 lần / giây (founder: 2–3 lần / giây).
        var t = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(400) };
        t.Tick += (_, _) => SampleOnce();
        return t;
    }

    private void SampleOnce()
    {
        if (!IsVisible || _unlocked) return;
        if (string.IsNullOrEmpty(CurrentLine.Text) && string.IsNullOrEmpty(PreviousLine.Text)) return;
        LastLuma = MeasureBackground();
        if (_autoColor.Update(LastLuma)) SetTextColors(animate: true);
    }

    private void SetTextColors(bool animate)
    {
        bool dark = AutoDark;
        uint c = SubtitleLook.TextColor(_color, dark);
        // 04B/05: đổi màu DỨT KHOÁT, không nội suy — ColorAnimation 350 ms đi qua màu xám trung gian
        // (trắng→đen hay ngược lại đều loang xám, đúng lỗi founder báo). Chống nhấp nháy đã có ở
        // AutoTextColor (hai ngưỡng + 2 mẫu xác nhận), không cần hiệu ứng.
        SetBrush(_finalBrush, ToColor(c));
        // Nền sáng (chữ đậm): alpha thấp làm chữ chìm về màu xám của nền → tăng alpha cho dễ đọc.
        SetBrush(_draftBrush, ToColor(c, dark ? (byte)0xD8 : (byte)0xA0));
        SetBrush(_previousBrush, ToColor(c, dark ? (byte)0xFF : (byte)0xC8));
        SetBrush(_originalBrush, ToColor(SubtitleLook.OriginalColor(dark)));
        // Việc 17: kiểu Chữ viền đen dùng 2 lớp viền (trong 3,5 trên từng dòng + ngoài 5,5 trên LinesStack),
        // không thêm nền mờ; các kiểu khác tắt lớp viền ngoài.
        System.Windows.Media.Effects.DropShadowEffect? thin = dark ? OutlineThinLightEffect : OutlineThinEffect;
        bool hasOutline = SubtitleLook.HasOutline(_style);
        var effect = hasOutline
            ? (dark ? OutlineLightEffect : OutlineEffect)
            : SubtitleLook.UsesAutoColor(_style, _color) && _autoColor.Uncertain ? thin : null;
        foreach (var t in new[] { PreviousLine, CurrentLine, NoticeLine, LagLine, UnlockHint }) t.Effect = effect;
        LinesStack.Effect = hasOutline ? (dark ? OutlineOuterLightEffect : OutlineOuterEffect) : null;
    }

    private static void SetBrush(SolidColorBrush brush, Color target)
    {
        brush.BeginAnimation(SolidColorBrush.ColorProperty, null);
        brush.Color = target;
    }

    /// <summary>
    /// Độ sáng trung bình của vùng hình ngay sau chữ phụ đề (khoảng giữa 25–75% chiều ngang khung, cả chiều cao).
    /// Không giấu phụ đề khỏi ảnh chụp (SetWindowDisplayAffinity) vì như vậy founder quay màn hình báo lỗi sẽ không thấy phụ đề;
    /// chữ của Subio chỉ chiếm phần nhỏ vùng đo (chữ trơn, khung trong suốt), làm lệch số đo vài chục đơn vị,
    /// vẫn xa hai ngưỡng của <see cref="AutoTextColor"/>. Phụ đề vắt qua mép video thì lấy trung bình cả hai phần.
    /// </summary>
    private double MeasureBackground()
    {
        if (PresentationSource.FromVisual(this) is not HwndSource { CompositionTarget: { } target }) return double.NaN;
        var toPx = target.TransformToDevice;
        // 04B/05: nới vùng đo ra TRÊN/DƯỚI khung phụ đề (tối đa ±50% chiều cao) để ảnh chữ phụ đề
        // chỉ chiếm phần nhỏ mẫu hơn — giảm ảnh hưởng của chính chữ trắng/đen đang hiển thị
        // lên phép đo nền. Vẫn lấy dải giữa 25–75% chiều ngang như cũ.
        double frameH = ActualHeight, pad = frameH * 0.5;
        var a = toPx.Transform(new Point(Left + ActualWidth * 0.25, Top - pad));
        var b = toPx.Transform(new Point(Left + ActualWidth * 0.75, Top + frameH + pad));
        var screen = System.Windows.Forms.SystemInformation.VirtualScreen;
        int x = Math.Max(screen.Left, (int)Math.Round(a.X)), y = Math.Max(screen.Top, (int)Math.Round(a.Y));
        int w = Math.Min(screen.Right, (int)Math.Round(b.X)) - x, h = Math.Min(screen.Bottom, (int)Math.Round(b.Y)) - y;
        return w < 16 || h < 8 ? double.NaN : CaptureLuma(x, y, w, h);
    }

    private static double CaptureLuma(int x, int y, int w, int h)
    {
        try
        {
            using var bmp = new System.Drawing.Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (var g = System.Drawing.Graphics.FromImage(bmp)) g.CopyFromScreen(x, y, 0, 0, new System.Drawing.Size(w, h));
            var data = bmp.LockBits(new System.Drawing.Rectangle(0, 0, w, h), System.Drawing.Imaging.ImageLockMode.ReadOnly,
                System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            try
            {
                var buf = new byte[w * 4 * h];
                for (int row = 0; row < h; row++)
                    System.Runtime.InteropServices.Marshal.Copy(data.Scan0 + row * data.Stride, buf, row * w * 4, w * 4);
                return AutoTextColor.MeanLuma(buf);
            }
            finally
            {
                bmp.UnlockBits(data);
            }
        }
        catch (Exception)
        {
            // Màn hình khóa / màn hình bảo mật: không chụp được, giữ màu đang dùng.
            return double.NaN;
        }
    }

    private void UpdateFrameBackground()
    {
        // Đang mở khóa để kéo: nền gần trong suốt nhưng bắt được chuột (nền trong suốt hẳn thì chuột bấm xuyên qua).
        Frame.Background = _unlocked && SubtitleLook.FrameBackground(_style) == 0
            ? Argb(SubtitleLook.DragBackground)
            : Argb(SubtitleLook.FrameBackground(_style));
    }

    private void Set(System.Windows.Controls.TextBlock block, BoardLine line, double scale)
    {
        block.Text = line.Text;
        block.Foreground = line.Style switch
        {
            LineStyle.Final => _finalBrush,
            LineStyle.Draft => _draftBrush,
            LineStyle.SmallOriginal => _originalBrush,
            _ => _previousBrush,
        };
        block.FontStyle = line.Italic ? FontStyles.Italic : FontStyles.Normal;
        // Dòng to (cỡ cũ 30), tối đa 2 dòng. Dòng nhỏ: câu trước (22) / chữ gốc ở Song ngữ (20), 1 dòng.
        // Việc 14: × cỡ chữ khách chọn (mặc định Nhỏ = 75%). Việc 11: × hệ số theo chiều cao cửa sổ video.
        double old = line.Big ? SubtitleLook.OldBig : line.Style == LineStyle.SmallOriginal ? SubtitleLook.OldOriginal : SubtitleLook.OldSmall;
        double size = SubtitleLook.FontSize(old, _size, scale);
        block.FontSize = size;
        block.FontWeight = line.Big ? FontWeights.SemiBold : FontWeights.Normal;
        block.LineHeight = Math.Round(size * 1.33);
        block.MaxHeight = block.LineHeight * (line.Big ? 2 : 1);
        block.Visibility = string.IsNullOrEmpty(line.Text) ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        Win32.SetExStyle(this, Win32.WS_EX_TRANSPARENT | Win32.WS_EX_LAYERED | Win32.WS_EX_TOOLWINDOW | Win32.WS_EX_NOACTIVATE, 0);
        var mainHandle = Application.Current?.MainWindow is { } main && main != this ? new WindowInteropHelper(main).Handle : IntPtr.Zero;
        ApplySize(WorkAreaOf(mainHandle != IntPtr.Zero ? mainHandle : new WindowInteropHelper(this).Handle));

        _hwnd = new WindowInteropHelper(this).Handle;
        _source = HwndSource.FromHwnd(_hwnd);
        _source.AddHook(WndProc);
        HotkeyRegistered = Win32.RegisterHotKey(_hwnd, LockHotkeyId, Win32.MOD_CONTROL | Win32.MOD_ALT | Win32.MOD_NOREPEAT, Win32.VK_L);
        ModeHotkeyRegistered = Win32.RegisterHotKey(_hwnd, ModeHotkeyId, Win32.MOD_CONTROL | Win32.MOD_ALT | Win32.MOD_NOREPEAT, Win32.VK_M);
        // Sửa fullscreen: khẳng định topmost trên LUỒNG RIÊNG, không phụ thuộc Dispatcher —
        // lúc đang phiên nhiều luồng UI có thể nghẽn, video fullscreen sẽ không kịp bị đẩy lên trên.
        _topmostTimer = new System.Threading.Timer(_ =>
        {
            if (_hwnd != IntPtr.Zero && Subio.Windows.Sessions.AppWindows.IsVisible(_hwnd))
                Win32.KeepTopmost(_hwnd);
        }, null, TimeSpan.FromMilliseconds(300), TimeSpan.FromMilliseconds(300));
        Render();
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == Win32.WM_HOTKEY && wParam.ToInt32() == LockHotkeyId)
        {
            ToggleLock();
            handled = true;
        }
        else if (msg == Win32.WM_HOTKEY && wParam.ToInt32() == ModeHotkeyId)
        {
            ModeCycleRequested?.Invoke(this, EventArgs.Empty);
            handled = true;
        }
        return IntPtr.Zero;
    }

    private void ToggleLock()
    {
        _unlocked = !_unlocked;
        UpdateFrameBackground();
        if (_unlocked)
        {
            Win32.SetExStyle(this, 0, Win32.WS_EX_TRANSPARENT);
            Frame.BorderBrush = new SolidColorBrush(Color.FromRgb(0xFF, 0xD5, 0x4F));
            UnlockHint.Visibility = Visibility.Visible;
            Cursor = Cursors.SizeAll;
        }
        else
        {
            Win32.SetExStyle(this, Win32.WS_EX_TRANSPARENT, 0);
            Frame.BorderBrush = Brushes.Transparent;
            UnlockHint.Visibility = Visibility.Collapsed;
            Cursor = null;
            OnDragFinishedLocked();
        }
    }

    private void OnMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (!_unlocked) return;
        DragMove(); // chạy tới khi thả chuột
        _bottom = Top + ActualHeight;
    }

    // ---- Việc 10: kích thước / vị trí ----
    // Lỗi cũ: thanh nút gọi Show() ngay trong lúc cửa sổ này đang Show() (sự kiện IsVisibleChanged),
    // lượt dàn trang chen vào làm cửa sổ nhận WM_SIZE với kích thước tạm ~2 px và WPF ghi đè Width = 1.6.
    // Giờ: chiều rộng tính theo màn hình và luôn được đặt lại nếu bị đổi; đáy khung giữ cố định khi chữ dài ra.

    private double _frameWidth = 960;
    private double _bottom = double.NaN;
    private bool _placed;

    /// <summary>Vùng làm việc (DIP) của màn hình đang chứa khung phụ đề.</summary>
    public LayoutRect WorkArea => WorkAreaOf(new WindowInteropHelper(this).Handle);

    private LayoutRect WorkAreaOf(IntPtr hwnd)
    {
        if (PresentationSource.FromVisual(this) is HwndSource { CompositionTarget: { } target } &&
            Win32.TryGetWorkArea(hwnd, out var px))
        {
            var toDip = target.TransformFromDevice;
            var tl = toDip.Transform(new Point(px.Left, px.Top));
            var br = toDip.Transform(new Point(px.Right, px.Bottom));
            return new LayoutRect(tl.X, tl.Y, br.X - tl.X, br.Y - tl.Y);
        }
        var a = SystemParameters.WorkArea;
        return new LayoutRect(a.Left, a.Top, a.Width, a.Height);
    }

    // ---- Việc 11 phần C: bám theo cửa sổ app đang phát ----

    /// <summary>Cửa sổ cần bám theo (null = đặt theo màn hình như việc 10). <c>Key</c> = tên exe, để nhớ vị trí theo app.</summary>
    public sealed record FollowTarget(string Key, Subio.Windows.Sessions.AppWindow Window);

    private Func<FollowTarget?>? _follow;
    private Func<string, RelativePlacement?>? _savedPlacement;
    private DispatcherTimer? _followTimer;
    private FollowTarget? _lastTarget;
    private LayoutRect? _followMonitor;   // toàn màn hình (DIP) đang theo dõi
    private bool _followFullscreen;       // cửa sổ video đang phủ kín màn hình
    private bool _wanted;          // chế độ tự động / người dùng muốn phụ đề hiện
    private bool _followHidden;    // cửa sổ video đang thu nhỏ → tạm ẩn
    private double _fontScale = 1;

    /// <summary>
    /// Vùng góc dưới-phải cho nút đổi kiểu phụ đề (DIP): TOÀN MÀN HÌNH khi video fullscreen
    /// (nút sát đáy màn hình thật), còn lại là vùng làm việc (không đè taskbar).
    /// </summary>
    public LayoutRect ButtonCornerBounds => _followFullscreen && _followMonitor is { } m ? m : WorkArea;

    /// <summary>Người dùng kéo xong phụ đề (Ctrl+Alt+L lần hai) khi đang bám theo một app: vị trí tương đối mới.</summary>
    public event Action<string, RelativePlacement>? PlacementChanged;

    /// <summary>HWND cửa sổ video đang bám theo (null = chưa bám / không thấy). Để đọc tiêu đề thật của cửa sổ đó.</summary>
    public IntPtr? FollowedWindowHandle => _lastTarget?.Window.Handle;

    /// <summary>Video đang phủ kín màn hình — chế độ tự động không ẩn phụ đề trong lúc này (founder 30/11: fullscreen không thấy phụ đề).</summary>
    public bool FollowingFullscreen => _followFullscreen;

    /// <summary>Việc 16 (lỗi 5): công tắc trong Nâng cao — đẩy mạnh z-order (NOTOPMOST → TOPMOST) khi bị video toàn màn hình che.</summary>
    public bool AggressiveFullscreenTopmost { get; set; } = true;

    /// <summary>Bật bám theo cửa sổ: <paramref name="follow"/> trả cửa sổ app đang phát (gọi ~2 lần / giây).</summary>
    public void StartFollowing(Func<FollowTarget?> follow, Func<string, RelativePlacement?> saved)
    {
        _follow = follow;
        _savedPlacement = saved;
        _followTimer ??= CreateFollowTimer();
        _followTimer.Start();
        ApplyFollow();
    }

    public void StopFollowing()
    {
        _followTimer?.Stop();
        _follow = null;
        _lastTarget = null;
        _followHidden = false;
        _followMonitor = null;
        _followFullscreen = false;
        SetFontScale(1);
    }

    /// <summary>Hiện / ẩn phụ đề theo ý chế độ tự động (cửa sổ video thu nhỏ thì vẫn ẩn).</summary>
    public void SetWanted(bool show)
    {
        _wanted = show;
        UpdateVisibility();
    }

    private void UpdateVisibility()
    {
        bool show = _wanted && !_followHidden;
        if (show && !IsVisible) Show();
        else if (!show && IsVisible) Hide();
    }

    private DispatcherTimer CreateFollowTimer()
    {
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        t.Tick += (_, _) => ApplyFollow();
        return t;
    }

    private Matrix ToDip()
    {
        if (PresentationSource.FromVisual(this) is HwndSource { CompositionTarget: { } target }) return target.TransformFromDevice;
        var m = Matrix.Identity;
        double s = 96.0 / Math.Max(96, VisualTreeHelper.GetDpi(this).PixelsPerInchX);
        m.Scale(s, s);
        return m;
    }

    private (LayoutRect Window, LayoutRect Monitor) ToDipRects(Subio.Windows.Sessions.AppWindow w)
    {
        // Founder 30/11: ưu tiên DPI của chính cửa sổ video. CompositionTarget.TransformFromDevice
        // dùng DPI của màn hình chứa cửa sổ PHỤ ĐỀ — khi video fullscreen ở màn hình khác DPI,
        // toạ độ bị lệch và phụ đề rơi ra ngoài vùng nhìn thấy ("fullscreen mất phụ đề").
        uint dpi = Win32.GetDpiForWindow(w.Handle);
        if (dpi > 0)
        {
            double s = 96.0 / dpi;
            return (new LayoutRect(w.Left * s, w.Top * s, w.Width * s, w.Height * s),
                    new LayoutRect(w.MonitorLeft * s, w.MonitorTop * s, w.MonitorWidth * s, w.MonitorHeight * s));
        }
        var d = ToDip();
        var a = d.Transform(new Point(w.Left, w.Top));
        var b = d.Transform(new Point(w.Left + w.Width, w.Top + w.Height));
        var c = d.Transform(new Point(w.MonitorLeft, w.MonitorTop));
        var e = d.Transform(new Point(w.MonitorLeft + w.MonitorWidth, w.MonitorTop + w.MonitorHeight));
        return (new LayoutRect(a.X, a.Y, b.X - a.X, b.Y - a.Y), new LayoutRect(c.X, c.Y, e.X - c.X, e.Y - c.Y));
    }

    private void ApplyFollow()
    {
        // 04B/08 + sửa fullscreen: khẳng định lại topmost mỗi nhịp — video vào fullscreen (Chrome/Edge/VLC)
        // có thể đẩy phụ đề xuống dưới dù thuộc tính Topmost vẫn bật. SWP_NOACTIVATE: không cướp focus,
        // WS_EX_TRANSPARENT vẫn cho chuột bấm xuyên qua. Timer nền (_topmostTimer) lo phần lớn; đây là nhịp dự phòng.
        Win32.KeepTopmost(_hwnd);
        if (_follow is null || _unlocked) return; // đang kéo tay: không giành vị trí
        var target = _follow();
        _lastTarget = target;
        // Fullscreen: thuộc tính Topmost của WPF có thể bị cửa sổ video đẩy mất — khẳng định lại.
        if (!Topmost) Topmost = true;
        if (target is null)
        {
            // Không thấy cửa sổ của đúng app: kiểm tra dự phòng xem cửa sổ phía trước có đang fullscreen không
            // để không bị auto-ẩn hoặc tụt xuống dưới khi bật AggressiveFullscreenTopmost.
            var fg = AggressiveFullscreenTopmost ? Subio.Windows.Sessions.AppWindows.ForegroundWindow() : null;
            bool fgFull = fg is not null && Subio.Windows.Sessions.AppWindows.CoversMonitor(fg);
            _followHidden = false;
            _followMonitor = fgFull && fg is not null ? ToDipRects(fg).Monitor : null;
            _followFullscreen = fgFull;
            UpdateVisibility();
            if (_fontScale != 1) { SetFontScale(1); EnsureLayout(); }
            if (fgFull && fg is not null) VerifyAboveVideo(fg.Handle);
            return;
        }
        var (win, mon) = ToDipRects(target.Window);
        _followMonitor = mon;
        // Founder 30/11: "fullscreen" xét theo CoversMonitor (điểm ảnh thật, sai số 8 px) — rộng hơn
        // IsFullscreen (2 DIP) nên bắt được cả fullscreen sát viền / còn taskbar; chỉ dùng cho
        // hiển thị UI (nút, không auto-ẩn), còn bố cục vẫn theo VideoFrameLayout.IsFullscreen.
        bool covers = Subio.Windows.Sessions.AppWindows.CoversMonitor(target.Window);
        bool full = VideoFrameLayout.IsFullscreen(win, mon);
        _followFullscreen = covers || full;
        var p = VideoFrameLayout.Place(win, mon, target.Window.Minimized, Math.Max(40, ActualHeight), _savedPlacement?.Invoke(target.Key));
        _followHidden = p.Hidden;
        UpdateVisibility();
        // Giai đoạn 1 (30/11): chẩn đoán fullscreen bằng dữ liệu thật — ghi khi trạng thái đổi
        // và mỗi 15 s trong lúc fullscreen, để lần kiểm thử tới của founder cho biết chính xác
        // phụ đề bị ẩn, đặt sai chỗ, hay bị video che.
        MaybeLogFollowDiag(target.Window, win, mon, covers, full, p);
        if (p.Hidden) return;
        SetFontScale(p.FontScale);
        _frameWidth = p.Width;
        MaxHeight = p.MaxHeight;
        if (Math.Abs(Width - p.Width) > 0.5) Width = p.Width;
        if (Math.Abs(Left - p.Left) > 1) Left = p.Left;
        if (Math.Abs(Top - p.Top) > 1) Top = p.Top;
        _bottom = Top + ActualHeight;
        _placed = true;
        VerifyAboveVideo(target.Window.Handle);
    }

    private DateTime _lastFollowDiag = DateTime.MinValue;
    private string? _diagKey;

    /// <summary>
    /// Giai đoạn 1 (founder 30/11): ghi chẩn đoán trạng thái bám cửa sổ vào loi-*.log khi trạng thái
    /// (fullscreen / ẩn / muốn hiện / đang hiện) đổi, và lặp lại mỗi 15 s trong lúc fullscreen.
    /// Mục đích: lần kiểm thử thật tới sẽ cho biết phụ đề fullscreen bị ẩn, đặt sai tọa độ,
    /// hay bị video che — thay vì đoán.
    /// </summary>
    private void MaybeLogFollowDiag(Subio.Windows.Sessions.AppWindow w, LayoutRect win, LayoutRect mon,
        bool covers, bool full, FramePlacement p)
    {
        bool fs = covers || full;
        string key = $"{covers}/{full}/{p.Hidden}/{_wanted}/{IsVisible}/{(int)Left},{(int)Top}";
        if (key == _diagKey && (!fs || DateTime.UtcNow - _lastFollowDiag < TimeSpan.FromSeconds(15))) return;
        _diagKey = key;
        _lastFollowDiag = DateTime.UtcNow;
        bool above = _hwnd != IntPtr.Zero && w.Handle != IntPtr.Zero
            && Subio.Windows.Sessions.AppWindows.IsAbove(_hwnd, w.Handle);
        ErrorLog.WriteInfo("chan-doan-phu-de",
            $"hwnd={w.Handle} vatLy=({w.Left},{w.Top},{w.Width}x{w.Height}) manHinhVatLy=({w.MonitorLeft},{w.MonitorTop},{w.MonitorWidth}x{w.MonitorHeight}) " +
            $"dpi={Win32.GetDpiForWindow(w.Handle)} dip=({win.Left:F0},{win.Top:F0},{win.Width:F0}x{win.Height:F0}) " +
            $"manHinhDip=({mon.Left:F0},{mon.Top:F0},{mon.Width:F0}x{mon.Height:F0}) " +
            $"covers={covers} full2px={full} an={p.Hidden} muonHien={_wanted} hienThi={IsVisible} " +
            $"phuDe=({Left:F0},{Top:F0},{Width:F0}x{ActualHeight:F0}) trenVideo={above}");
    }

    private DateTime _lastTopmostLog = DateTime.MinValue;

    /// <summary>
    /// Kiểm tra THẬT trong z-order: phụ đề có nằm trên cửa sổ video không (đọc từ đỉnh xuống).
    /// Bị đẩy xuống thì kéo lên ngay và ghi log (tối đa 1 lần / 30 s) để chẩn đoán khi founder báo lỗi.
    /// </summary>
    private void VerifyAboveVideo(IntPtr videoHwnd)
    {
        if (videoHwnd == IntPtr.Zero || _hwnd == IntPtr.Zero) return;
        if (Subio.Windows.Sessions.AppWindows.IsAbove(_hwnd, videoHwnd)) return;
        Win32.KeepTopmost(_hwnd);
        if (Subio.Windows.Sessions.AppWindows.IsAbove(_hwnd, videoHwnd)) return;
        // Việc 16 (lỗi 5): khi KeepTopmost thường không đưa được lên trên video toàn màn hình,
        // thử ép xếp lại lớp TOPMOST (NOTOPMOST → TOPMOST + SWP_SHOWWINDOW, không cướp focus).
        if (AggressiveFullscreenTopmost)
        {
            Win32.ForceReassertTopmost(_hwnd);
            if (Subio.Windows.Sessions.AppWindows.IsAbove(_hwnd, videoHwnd))
            {
                ErrorLog.WriteInfo("phu-de-toan-man-hinh", $"Đã đẩy lại phụ đề lên trên cửa sổ video hwnd={videoHwnd} bằng ForceReassertTopmost.");
                return;
            }
        }
        if (DateTime.UtcNow - _lastTopmostLog < TimeSpan.FromSeconds(30)) return;
        _lastTopmostLog = DateTime.UtcNow;
        ErrorLog.Write("phu de bi video che", new InvalidOperationException(
            $"Phụ đề không nổi lên trên cửa sổ video hwnd={videoHwnd} (Exclusive Fullscreen / MPO?): SetWindowPos HWND_TOPMOST không đưa được lên."));
    }

    private void SetFontScale(double scale)
    {
        if (Math.Abs(scale - _fontScale) < 0.02) return;
        _fontScale = scale;
        Render();
    }

    /// <summary>Kéo xong (khóa lại): nhớ vị trí tương đối theo cửa sổ app đang theo.</summary>
    private void OnDragFinishedLocked()
    {
        if (_follow is null || _lastTarget is not { } t || t.Window.Minimized) return;
        var (win, mon) = ToDipRects(t.Window);
        PlacementChanged?.Invoke(t.Key, VideoFrameLayout.ToRelative(win, mon, new LayoutRect(Left, Top, ActualWidth, ActualHeight)));
    }

    /// <summary>Đặt chiều rộng / trần chiều cao theo màn hình; vị trí chưa đặt hoặc vô lý thì về giữa phía dưới.</summary>
    private void EnsureLayout()
    {
        if (!IsVisible) return;
        if (_follow is not null && _lastTarget is not null) { ApplyFollow(); return; }
        // Lần đầu: lấy màn hình đang có cửa sổ chính (người dùng vừa bấm Bắt đầu ở đó).
        var reference = !_placed && Application.Current?.MainWindow is { } main && main != this
            ? new WindowInteropHelper(main).Handle
            : new WindowInteropHelper(this).Handle;
        var work = WorkAreaOf(reference);
        ApplySize(work);
        UpdateLayout();

        var current = new LayoutRect(Left, Top, ActualWidth, ActualHeight);
        if (!_placed || !SubtitleLayout.IsUsable(work, current))
        {
            var (left, top) = SubtitleLayout.DefaultPosition(work, _frameWidth, ActualHeight);
            Left = left;
            Top = top;
            _placed = true;
        }
        _bottom = Top + ActualHeight;
    }

    private void ApplySize(LayoutRect work)
    {
        _frameWidth = SubtitleLayout.FrameWidth(work);
        MaxHeight = SubtitleLayout.MaxFrameHeight(work);
        if (Math.Abs(Width - _frameWidth) > 0.5) Width = _frameWidth;
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        // Chặn mọi lần chiều rộng bị đổi khác giá trị đã tính (nguyên nhân lỗi khung co còn 1 đường dọc).
        if (Math.Abs(e.NewSize.Width - _frameWidth) > 0.5)
        {
            Width = _frameWidth;
            return;
        }
        // Chữ dài / ngắn đi: giữ đáy khung đứng yên, khung nở lên trên như phụ đề phim.
        if (_placed && e.HeightChanged && double.IsFinite(_bottom))
            Top = _bottom - e.NewSize.Height;
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _topmostTimer?.Dispose();
        if (_source is not null)
        {
            Win32.UnregisterHotKey(_source.Handle, LockHotkeyId);
            Win32.UnregisterHotKey(_source.Handle, ModeHotkeyId);
            _source.RemoveHook(WndProc);
        }
    }
}
