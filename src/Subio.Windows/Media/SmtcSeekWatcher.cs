using Windows.Media.Control;

namespace Subio.Windows.Media;

/// <summary>
/// Việc 16 (lỗi 3): đọc mẫu vị trí phát qua SMTC (Windows GlobalSystemMediaTransportControls).
/// Khác bản cũ: trả cả <c>LastUpdatedUtc</c> và <c>SessionKey</c>, ưu tiên đúng app đang nghe
/// (khớp <c>SourceAppUserModelId</c>) để không nhảy nhầm sang tab/app khác và không báo tua giả mỗi 5 giây.
/// </summary>
public sealed class SmtcSeekWatcher : IAsyncDisposable
{
    public readonly record struct Sample(string SessionKey, double PositionMs, DateTimeOffset LastUpdatedUtc, bool Playing);

    private GlobalSystemMediaTransportControlsSessionManager? _manager;
    private readonly object _lock = new();

    public async Task<Sample?> TryReadAsync(string? targetAppHint)
    {
        try
        {
            var manager = await GetManagerAsync();
            if (manager is null) return null;

            GlobalSystemMediaTransportControlsSession? best = null;
            Sample? bestSample = null;
            int bestScore = int.MinValue;
            string hint = (targetAppHint ?? "").Trim().ToLowerInvariant();

            foreach (var session in manager.GetSessions())
            {
                GlobalSystemMediaTransportControlsSessionTimelineProperties tl;
                GlobalSystemMediaTransportControlsSessionPlaybackInfo pb;
                try
                {
                    tl = session.GetTimelineProperties();
                    pb = session.GetPlaybackInfo();
                }
                catch (Exception)
                {
                    continue;
                }

                string appId = session.SourceAppUserModelId ?? "";
                bool playing = pb.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                bool hasTimeline = tl.LastUpdatedTime != DateTimeOffset.MinValue;
                if (!hasTimeline) continue;

                int score = playing ? 100 : 10;
                if (hint.Length > 0 && MatchesApp(appId, hint)) score += 1000;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = session;
                    bestSample = new Sample(appId, tl.Position.TotalMilliseconds, tl.LastUpdatedTime.ToUniversalTime(), playing);
                }
            }
            return best is null ? null : bestSample;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static bool MatchesApp(string appId, string exeHint)
    {
        string id = appId.ToLowerInvariant();
        if (id.Contains(exeHint)) return true;
        // Windows 11 Media Player có exe "microsoft.media.player" nhưng AUMID thường là "Microsoft.ZuneVideo_..."
        if (exeHint.Contains("media.player") && id.Contains("zunevideo")) return true;
        if (exeHint == "msedge" && id.Contains("edge")) return true;
        return false;
    }

    private async Task<GlobalSystemMediaTransportControlsSessionManager?> GetManagerAsync()
    {
        lock (_lock)
        {
            if (_manager is not null) return _manager;
        }
        try
        {
            var m = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
            lock (_lock) _manager = m;
            return m;
        }
        catch (Exception)
        {
            return null;
        }
    }

    public ValueTask DisposeAsync()
    {
        lock (_lock) _manager = null;
        return ValueTask.CompletedTask;
    }
}
