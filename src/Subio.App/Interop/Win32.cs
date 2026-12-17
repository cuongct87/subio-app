using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Subio.App.Interop;

internal static class Win32
{
    public const int GWL_EXSTYLE = -20;
    public const int WS_EX_TRANSPARENT = 0x00000020;
    public const int WS_EX_TOOLWINDOW = 0x00000080;
    public const int WS_EX_LAYERED = 0x00080000;
    public const int WS_EX_NOACTIVATE = 0x08000000;

    public const int WM_HOTKEY = 0x0312;
    public const uint MOD_ALT = 0x1;
    public const uint MOD_CONTROL = 0x2;
    public const uint MOD_NOREPEAT = 0x4000;
    public const uint VK_L = 0x4C;
    public const uint VK_M = 0x4D;

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    public static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    public static extern IntPtr SetWindowLongPtr(IntPtr hwnd, int index, IntPtr value);

    public const uint MONITOR_DEFAULTTONEAREST = 2;

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    public struct MONITORINFO { public int cbSize; public RECT rcMonitor; public RECT rcWork; public uint dwFlags; }

    [DllImport("user32.dll")]
    public static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")]
    public static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFO info);

    /// <summary>DPI của màn hình chứa cửa sổ (0 nếu lỗi). Founder 30/11: quy đổi toạ độ video theo DPI
    /// của CHÍNH cửa sổ video — khác DPI giữa các màn hình thì CompositionTarget của cửa sổ phụ đề cho sai vị trí.</summary>
    [DllImport("user32.dll")]
    public static extern uint GetDpiForWindow(IntPtr hWnd);

    /// <summary>Vùng làm việc (trừ taskbar) của màn hình chứa cửa sổ, theo điểm ảnh vật lý. false nếu không lấy được.</summary>
    public static bool TryGetWorkArea(IntPtr hwnd, out RECT work)
    {
        work = default;
        if (hwnd == IntPtr.Zero) return false;
        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        if (!GetMonitorInfo(MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST), ref info)) return false;
        work = info.rcWork;
        return work.Right > work.Left && work.Bottom > work.Top;
    }

    /// <summary>
    /// Đặt lại thứ tự topmost (04B/08 + sửa fullscreen): video vào fullscreen có thể đẩy phụ đề xuống dưới —
    /// gọi định kỳ. Trả false nếu <c>SetWindowPos</c> thất bại (caller quyết định ghi log).
    /// </summary>
    public static bool KeepTopmost(Window window) => KeepTopmost(new WindowInteropHelper(window).Handle);

    /// <summary>Bản theo HWND — gọi được từ luồng bất kỳ (timer nền), không đụng thuộc tính WPF.</summary>
    public static bool KeepTopmost(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return false;
        return SetWindowPos(hwnd, new IntPtr(HWND_TOPMOST), 0, 0, 0, 0,
            SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER);
    }

    /// <summary>
    /// Việc 16 (lỗi 5): ép đẩy cửa sổ phụ đề lên đỉnh lớp TOPMOST khi video toàn màn hình đã đẩy nó xuống dưới.
    /// Chỉ gọi khi đã kiểm chứng <c>IsAbove == false</c>: hạ NOTOPMOST rồi nâng lại TOPMOST + SWP_SHOWWINDOW
    /// (không cướp focus) để DWM xếp lại thứ tự z-order trên Chrome/Edge/Media Player/VLC borderless fullscreen.
    /// </summary>
    public static bool ForceReassertTopmost(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return false;
        SetWindowPos(hwnd, new IntPtr(HWND_NOTOPMOST), 0, 0, 0, 0,
            SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER);
        return SetWindowPos(hwnd, new IntPtr(HWND_TOPMOST), 0, 0, 0, 0,
            SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER | SWP_SHOWWINDOW);
    }

    private const int HWND_TOPMOST = -1;
    private const int HWND_NOTOPMOST = -2;
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint SWP_SHOWWINDOW = 0x0040;
    private const uint SWP_NOOWNERZORDER = 0x0200;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint flags);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint vk);

    [DllImport("user32.dll")]
    public static extern bool UnregisterHotKey(IntPtr hwnd, int id);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHFILEINFOW
    {
        public IntPtr hIcon;
        public int iIcon;
        public uint dwAttributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szDisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string szTypeName;
    }

    private const uint SHGFI_ICON = 0x100;
    private const uint SHGFI_LARGEICON = 0x0;

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SHGetFileInfoW(string path, uint attributes, ref SHFILEINFOW info, uint size, uint flags);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr icon);

    public static void SetExStyle(Window window, int add, int remove)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        long style = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
        style = (style | (uint)add) & ~(long)(uint)remove;
        SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(style));
    }

    /// <summary>Lấy biểu tượng của file exe; null nếu không lấy được.</summary>
    public static ImageSource? GetIcon(string? exePath)
    {
        if (string.IsNullOrEmpty(exePath)) return null;
        var info = new SHFILEINFOW();
        SHGetFileInfoW(exePath, 0, ref info, (uint)Marshal.SizeOf<SHFILEINFOW>(), SHGFI_ICON | SHGFI_LARGEICON);
        if (info.hIcon == IntPtr.Zero) return null;
        try
        {
            var image = Imaging.CreateBitmapSourceFromHIcon(info.hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
            image.Freeze();
            return image;
        }
        finally
        {
            DestroyIcon(info.hIcon);
        }
    }
}
