namespace Subio.Core.Auto;

/// <summary>Một app đang có phiên âm thanh, nhìn từ chế độ tự động (việc 11 phần A).</summary>
/// <param name="ProcessId">PID gốc của app.</param>
/// <param name="Name">Tên hiện cho người dùng.</param>
/// <param name="ExeName">Tên file exe, chữ thường, không đuôi (ví dụ "chrome").</param>
/// <param name="IsPlaying">Phiên âm thanh đang phát.</param>
/// <param name="IsForeground">Cửa sổ của app đang ở phía trước.</param>
public sealed record AutoCandidate(int ProcessId, string Name, string ExeName, bool IsPlaying, bool IsForeground);

/// <summary>Việc chế độ tự động cần làm sau một lần kiểm tra.</summary>
public enum AutoActionKind { None, Start, Stop, Switch, HideSubtitle, ShowSubtitle }

public readonly record struct AutoAction(AutoActionKind Kind, AutoCandidate? Target = null, string? Reason = null)
{
    public static readonly AutoAction None = new(AutoActionKind.None);
}

/// <summary>
/// Việc 11 phần A: quyết định theo dõi app nào, không phụ thuộc Windows để test được.
/// Gọi <see cref="Update"/> khoảng mỗi giây với danh sách app đang có phiên âm thanh và việc nghe có ra chữ không.
/// <list type="bullet">
/// <item>Một app phát tiếng liên tục ≥ <see cref="StartAfter"/> (tiếng "ting" thông báo ngắn hơn) → bắt đầu nghe app đó.
/// Phụ đề chỉ hiện khi đã nghe ra lời nói (nhạc, tiếng game không ra chữ thì không hiện, không dịch).</item>
/// <item>Hết tiếng / không ra lời ≥ <see cref="HideAfter"/> → ẩn phụ đề; ≥ <see cref="StopAfter"/> → dừng nghe
/// (giữ bộ nhớ phụ đề). Phát lại → tự chạy tiếp. App đóng → dừng ngay.</item>
/// <item>App khác phát tiếng trong khi app đang theo đã im ≥ <see cref="SwitchAfterSilence"/>, hoặc app khác ở phía trước
/// và đang phát còn app đang theo im → chuyển sang app đó. Nhiều app cùng phát: ưu tiên app có lời nói, rồi app ở phía trước.</item>
/// <item>Bỏ qua chính Subio và các app chỉ phát tiếng thông báo (danh sách <see cref="IgnoredExes"/>).</item>
/// </list>
/// </summary>
public sealed class AutoFollower
{
    public static readonly TimeSpan StartAfter = TimeSpan.FromSeconds(2);
    public static readonly TimeSpan HideAfter = TimeSpan.FromSeconds(10);
    public static readonly TimeSpan StopAfter = TimeSpan.FromSeconds(15);
    public static readonly TimeSpan SwitchAfterSilence = TimeSpan.FromSeconds(3);

    /// <summary>App chỉ phát tiếng thông báo / hệ thống: không bao giờ tự bật phụ đề.</summary>
    public static readonly HashSet<string> IgnoredExes = new(StringComparer.OrdinalIgnoreCase)
    {
        "subio", "zalo", "shellexperiencehost", "explorer", "systemsettings", "teams", "ms-teams", "slack", "discord",
        "telegram", "messenger", "outlook", "olk", "skype", "audiodg", "svchost",
    };

    private readonly int _selfPid;
    private readonly Dictionary<int, DateTime> _playingSince = new();
    private AutoCandidate? _current;
    private DateTime _lastSound;   // app đang theo có tiếng lần cuối
    private DateTime _lastSpeech;  // nghe ra chữ lần cuối
    private bool _subtitleShown;

    public AutoFollower(int selfPid) => _selfPid = selfPid;

    /// <summary>App đang theo (null = đang chờ).</summary>
    public AutoCandidate? Current => _current;

    /// <summary>Báo vừa nghe ra một câu có chữ từ app đang theo.</summary>
    public void NoteSpeech(DateTime now)
    {
        _lastSpeech = now;
        _lastSound = now;
    }

    private bool Eligible(AutoCandidate c) => c.ProcessId != _selfPid && !IgnoredExes.Contains(c.ExeName);

    /// <summary>
    /// Bản hoàn chỉnh (A2): app nào được hiện trong danh sách chọn app. Bỏ chính Subio (mọi bản Subio, kể cả bản cũ đang chạy):
    /// nghe tiếng của Subio không ra phụ đề gì.
    /// </summary>
    public static bool ShowInList(int processId, string exeName, int selfPid) =>
        processId != selfPid && !string.Equals(exeName, "subio", StringComparison.OrdinalIgnoreCase);

    /// <summary>Một lần kiểm tra. Trả việc cần làm (tối đa một việc mỗi lần).</summary>
    public AutoAction Update(IReadOnlyList<AutoCandidate> apps, DateTime now)
    {
        // Thời điểm mỗi app bắt đầu phát liên tục.
        var playingNow = apps.Where(a => a.IsPlaying && Eligible(a)).ToList();
        foreach (int pid in _playingSince.Keys.Where(p => playingNow.All(a => a.ProcessId != p)).ToList()) _playingSince.Remove(pid);
        foreach (var a in playingNow) _playingSince.TryAdd(a.ProcessId, now);
        bool Steady(AutoCandidate a) => _playingSince.TryGetValue(a.ProcessId, out var since) && now - since >= StartAfter;

        if (_current is { } cur)
        {
            var mine = apps.FirstOrDefault(a => a.ProcessId == cur.ProcessId);
            if (mine is null)
            {
                _current = null;
                _subtitleShown = false;
                return new AutoAction(AutoActionKind.Stop, cur, "app đã đóng");
            }
            if (mine.IsPlaying) _lastSound = now;
            _current = mine;

            // App khác đang phát ổn định trong khi app này im → chuyển.
            var other = Best(playingNow.Where(a => a.ProcessId != cur.ProcessId && Steady(a)));
            bool mineSilent = now - _lastSound >= SwitchAfterSilence;
            if (other is not null && (mineSilent || (other.IsForeground && !mine.IsForeground && now - _lastSpeech >= SwitchAfterSilence)))
            {
                _current = other;
                ResetTimers(now);
                return new AutoAction(AutoActionKind.Switch, other, mineSilent ? "app cũ đã im" : "app mới ở phía trước");
            }

            var quiet = now - Max(_lastSound, _lastSpeech);
            var noSpeech = now - _lastSpeech;
            if (quiet >= StopAfter)
            {
                _current = null;
                _subtitleShown = false;
                return new AutoAction(AutoActionKind.Stop, cur, "hết tiếng");
            }
            if (_subtitleShown && (noSpeech >= HideAfter || quiet >= HideAfter))
            {
                _subtitleShown = false;
                return new AutoAction(AutoActionKind.HideSubtitle, cur);
            }
            if (!_subtitleShown && now - _lastSpeech < TimeSpan.FromSeconds(1.5))
            {
                _subtitleShown = true;
                return new AutoAction(AutoActionKind.ShowSubtitle, cur);
            }
            return AutoAction.None;
        }

        var pick = Best(playingNow.Where(Steady));
        if (pick is null) return AutoAction.None;
        _current = pick;
        ResetTimers(now);
        return new AutoAction(AutoActionKind.Start, pick, "phát tiếng liên tục");
    }

    /// <summary>Người dùng tự bấm Dừng / tắt tự động: quên app đang theo.</summary>
    public void Reset()
    {
        _current = null;
        _subtitleShown = false;
        _playingSince.Clear();
    }

    private void ResetTimers(DateTime now)
    {
        _lastSound = now;
        _lastSpeech = DateTime.MinValue;
        _subtitleShown = false;
    }

    /// <summary>Ưu tiên app ở phía trước, rồi app phát lâu nhất.</summary>
    private AutoCandidate? Best(IEnumerable<AutoCandidate> list) =>
        list.OrderByDescending(a => a.IsForeground)
            .ThenBy(a => _playingSince.TryGetValue(a.ProcessId, out var s) ? s : DateTime.MaxValue)
            .FirstOrDefault();

    private static DateTime Max(DateTime a, DateTime b) => a > b ? a : b;
}
