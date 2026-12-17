using System.Runtime.InteropServices;
using System.Text;

namespace Subio.Windows.Sessions;

/// <summary>Cửa sổ chính của một app (theo điểm ảnh thật của màn hình).</summary>
/// <param name="Handle">HWND.</param>
/// <param name="Left">Mép trái (điểm ảnh thật, theo khung nhìn thấy, không gồm bóng đổ).</param>
/// <param name="Minimized">Đang thu nhỏ xuống taskbar.</param>
/// <param name="MonitorLeft">Màn hình chứa cửa sổ (cả màn hình, điểm ảnh thật).</param>
public sealed record AppWindow(IntPtr Handle, int Left, int Top, int Width, int Height, bool Minimized,
    int MonitorLeft, int MonitorTop, int MonitorWidth, int MonitorHeight);

/// <summary>
/// Việc 11: tìm cửa sổ của app đang phát tiếng (để phụ đề bám theo) và app nào đang ở phía trước (để ưu tiên).
/// App như Chrome có nhiều tiến trình: gộp theo tiến trình gốc cùng tên exe như <see cref="AudioSessionLister"/>.
/// </summary>
public static class AppWindows
{
    /// <summary>PID gốc (đã gộp cây tiến trình cùng exe) của cửa sổ đang ở phía trước; 0 nếu không có.</summary>
    public static int ForegroundRootPid()
    {
        IntPtr h = GetForegroundWindow();
        if (h == IntPtr.Zero) return 0;
        GetWindowThreadProcessId(h, out uint pid);
        return pid == 0 ? 0 : (int)ProcessTree.Snapshot().FindRoot(pid);
    }

    /// <summary>
    /// Cửa sổ chính của app có PID gốc <paramref name="rootPid"/>: cửa sổ nhìn thấy, không phải cửa sổ công cụ;
    /// ưu tiên cửa sổ đang ở phía trước, rồi cửa sổ to nhất. null nếu không thấy.
    /// Ngoại lệ: cửa sổ "fullscreen mới" của một số player là cửa sổ sở hữu (owned) hoặc không tiêu đề —
    /// chỉ chấp nhận khi nó phủ kín màn hình; các cửa sổ owned / không tiêu đề khác vẫn bị bỏ như cũ.
    /// </summary>
    public static AppWindow? FindMain(int rootPid)
    {
        var tree = ProcessTree.Snapshot();
        IntPtr foreground = GetForegroundWindow();
        AppWindow? best = null;
        long bestArea = -1;
        bool bestIsFront = false;
        EnumWindows((h, _) =>
        {
            if (!IsWindowVisible(h)) return true;
            if ((GetWindowLongPtr(h, GWL_EXSTYLE).ToInt64() & WS_EX_TOOLWINDOW) != 0) return true;
            bool owned = GetWindow(h, GW_OWNER) != IntPtr.Zero;
            GetWindowThreadProcessId(h, out uint pid);
            bool ownedByApp = pid != 0 && tree.FindRoot(pid) == (uint)rootPid;
            // Việc 16 (lỗi 5): app UWP / WinUI như Windows Media Player (Microsoft.Media.Player) đặt cửa sổ hiển thị
            // bên trong ApplicationFrameHost.exe (class ApplicationFrameWindow) chứa CoreWindow con thuộc rootPid.
            if (!ownedByApp && IsApplicationFrameWindow(h) && HasChildForRootPid(h, rootPid, tree))
                ownedByApp = true;
            if (!ownedByApp) return true;
            if (DwmGetWindowAttribute(h, DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0) return true;
            var w = Describe(h);
            if (w is null) return true;
            bool covers = CoversMonitor(w);
            if (owned && !covers) return true;
            if (!covers && GetWindowTextLength(h) == 0) return true;
            bool front = h == foreground;
            long area = (long)w.Width * w.Height;
            if (best is null || (front && !bestIsFront) || (front == bestIsFront && area > bestArea))
            {
                best = w;
                bestArea = area;
                bestIsFront = front;
            }
            return true;
        }, IntPtr.Zero);
        return best;
    }

    /// <summary>Cửa sổ đang ở phía trước màn hình (null nếu không lấy được). Dùng làm dự phòng chẩn đoán fullscreen.</summary>
    public static AppWindow? ForegroundWindow()
    {
        IntPtr h = GetForegroundWindow();
        return h == IntPtr.Zero || !IsWindowVisible(h) ? null : Describe(h);
    }

    private static bool IsApplicationFrameWindow(IntPtr h)
    {
        var sb = new StringBuilder(64);
        int len = GetClassName(h, sb, sb.Capacity);
        return len > 0 && sb.ToString().Equals("ApplicationFrameWindow", StringComparison.OrdinalIgnoreCase);
    }

    private static bool HasChildForRootPid(IntPtr parent, int rootPid, ProcessTree tree)
    {
        bool match = false;
        EnumChildWindows(parent, (child, _) =>
        {
            GetWindowThreadProcessId(child, out uint cpid);
            if (cpid != 0 && tree.FindRoot(cpid) == (uint)rootPid)
            {
                match = true;
                return false;
            }
            return true;
        }, IntPtr.Zero);
        return match;
    }

    /// <summary>Cửa sổ còn tồn tại và đang hiển thị (thu nhỏ vẫn tính là hiển thị — xem <see cref="AppWindow.Minimized"/>).</summary>
    public static bool IsVisible(IntPtr h) => IsWindow(h) && IsWindowVisible(h);

    /// <summary>Sai số cho phép khi xét "phủ kín màn hình" (điểm ảnh vật lý; viền vô hình vài px là bình thường).</summary>
    private const int FullscreenTolerancePx = 8;

    /// <summary>Cửa sổ phủ gần kín màn hình chứa nó (toàn màn hình / fullscreen không viền), sai số <see cref="FullscreenTolerancePx"/> px mỗi cạnh.</summary>
    public static bool CoversMonitor(AppWindow w) =>
        Math.Abs(w.Left - w.MonitorLeft) <= FullscreenTolerancePx
        && Math.Abs(w.Top - w.MonitorTop) <= FullscreenTolerancePx
        && Math.Abs(w.Left + w.Width - (w.MonitorLeft + w.MonitorWidth)) <= FullscreenTolerancePx
        && Math.Abs(w.Top + w.Height - (w.MonitorTop + w.MonitorHeight)) <= FullscreenTolerancePx;

    /// <summary>
    /// True nếu <paramref name="upper"/> nằm TRÊN <paramref name="lower"/> trong z-order của cửa sổ top-level
    /// (đi từ đỉnh xuống). Dùng để kiểm tra phụ đề có thật sự nổi trên video fullscreen không.
    /// </summary>
    public static bool IsAbove(IntPtr upper, IntPtr lower)
    {
        if (upper == IntPtr.Zero || lower == IntPtr.Zero || upper == lower) return false;
        for (IntPtr h = GetTopWindow(IntPtr.Zero); h != IntPtr.Zero; h = GetWindow(h, GW_HWNDNEXT))
        {
            if (h == upper) return true;
            if (h == lower) return false;
        }
        return false;
    }

    /// <summary>Vị trí hiện tại của một cửa sổ đã biết (gọi vài lần mỗi giây). null nếu cửa sổ đã đóng.</summary>
    public static AppWindow? Describe(IntPtr h)
    {
        if (!IsWindow(h)) return null;
        bool minimized = IsIconic(h);
        RECT r;
        if (DwmGetWindowAttribute(h, DWMWA_EXTENDED_FRAME_BOUNDS, out r, Marshal.SizeOf<RECT>()) != 0 && !GetWindowRect(h, out r)) return null;
        var info = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        if (!GetMonitorInfo(MonitorFromWindow(h, MONITOR_DEFAULTTONEAREST), ref info)) return null;
        var m = info.rcMonitor;
        return new AppWindow(h, r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top, minimized,
            m.Left, m.Top, m.Right - m.Left, m.Bottom - m.Top);
    }

    /// <summary>Tiêu đề cửa sổ (ví dụ tên tab YouTube).</summary>
    public static string Title(IntPtr h)
    {
        var sb = new StringBuilder(512);
        GetWindowText(h, sb, sb.Capacity);
        return sb.ToString();
    }

    private delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO { public int cbSize; public RECT rcMonitor; public RECT rcWork; public uint dwFlags; }

    private const int GWL_EXSTYLE = -20;
    private const long WS_EX_TOOLWINDOW = 0x80;
    private const uint GW_OWNER = 4;
    private const uint GW_HWNDNEXT = 2;
    private const uint MONITOR_DEFAULTTONEAREST = 2;
    private const int DWMWA_EXTENDED_FRAME_BOUNDS = 9;
    private const int DWMWA_CLOAKED = 14;

    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc proc, IntPtr lParam);
    [DllImport("user32.dll")] private static extern bool EnumChildWindows(IntPtr hWndParent, EnumWindowsProc proc, IntPtr lParam);
    [DllImport("user32.dll", EntryPoint = "GetClassNameW", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr h, uint cmd);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern IntPtr GetTopWindow(IntPtr h);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] private static extern int GetWindowTextLength(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetWindowLongPtr(IntPtr h, int index);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);
    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW")] private static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFO info);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr h, int attr, out RECT value, int size);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int value, int size);
}
