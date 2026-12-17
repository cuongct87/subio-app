using Subio.Windows.Sessions;

namespace Subio.App;

/// <summary>
/// Sửa fullscreen: theo dõi cửa sổ video của một app và TỰ NHẬN DIỆN LẠI định kỳ.
/// Trước đây chỉ nhớ một HWND: khi player mở cửa sổ fullscreen MỚI (HWND khác — một số app
/// tạo cửa sổ riêng cho fullscreen) thì phụ đề vẫn bám cửa sổ cũ đã ẩn/đóng.
/// Giờ: cửa sổ đang bám bị đóng / ẩn thì tìm lại ngay; cứ ~2 giây kiểm tra lại một lần,
/// và chuyển sang cửa sổ mới khi cửa sổ đó phủ kín màn hình còn cửa sổ cũ thì không
/// (tức app vừa mở bề mặt fullscreen mới). Không đổi cửa sổ khi cả hai đều thường —
/// tránh nhảy qua lại giữa nhiều cửa sổ của cùng app.
/// </summary>
public sealed class VideoWindowTracker
{
    /// <summary>Số nhịp (~400 ms/nhịp) giữa hai lần tự nhận diện lại ≈ 2 giây.</summary>
    private const int RecheckEvery = 5;

    private readonly int _rootPid;
    private readonly string _key;
    private IntPtr _hwnd;
    private int _ticks;

    public VideoWindowTracker(int rootPid, string key)
    {
        _rootPid = rootPid;
        _key = key;
    }

    /// <summary>Cửa sổ cần bám hiện tại (null = không thấy; gọi từ timer phụ đề ~2,5 lần/giây).</summary>
    public SubtitleWindow.FollowTarget? Current()
    {
        var w = _hwnd != IntPtr.Zero ? AppWindows.Describe(_hwnd) : null;
        // Cửa sổ đang bám đã đóng hoặc bị ẩn → bỏ ngay, tìm cửa sổ khác của app.
        if (w is not null && !w.Minimized && !AppWindows.IsVisible(_hwnd))
        {
            w = null;
            _hwnd = IntPtr.Zero;
        }
        if (w is null || ++_ticks >= RecheckEvery)
        {
            _ticks = 0;
            var found = AppWindows.FindMain(_rootPid);
            if (found is not null && ShouldAdopt(w, found))
            {
                _hwnd = found.Handle;
                w = found;
            }
            else if (w is null) _hwnd = IntPtr.Zero;
        }
        return w is null ? null : new SubtitleWindow.FollowTarget(_key, w);
    }

    private bool ShouldAdopt(AppWindow? current, AppWindow found)
    {
        if (current is null) return true;                       // chưa bám / vừa mất cửa sổ
        if (found.Handle == _hwnd) return true;                 // cùng cửa sổ: làm mới số liệu
        // Chỉ đổi HWND khi cửa sổ mới phủ kín màn hình còn cửa sổ cũ thì không —
        // dấu hiệu app vừa mở bề mặt fullscreen riêng. Trường hợp thường giữ nguyên để không nhảy cửa sổ.
        return AppWindows.CoversMonitor(found) && !AppWindows.CoversMonitor(current);
    }
}
