namespace Subio.Core.Media;

/// <summary>
/// Việc 16 (lỗi 3): phát hiện tua video từ mẫu SMTC (GlobalSystemMediaTransportControls).
/// Khác bản cũ: chỉ kiểm tra khi trình phát thực sự cập nhật <c>LastUpdatedUtc</c> hoặc đổi vị trí,
/// tránh báo nhầm "tua phim" mỗi 5 giây khi Chrome/Media Player chỉ đẩy mốc thời gian theo chu kỳ.
/// Thuần C# (không phụ thuộc WinRT) để dễ kiểm thử đơn vị.
/// </summary>
public sealed class SeekDetector
{
    public const double ForwardJumpThresholdMs = 3_000;
    public const double BackwardJumpThresholdMs = 1_500;
    public const double PausedScrubThresholdMs = 1_500;
    public static readonly TimeSpan Cooldown = TimeSpan.FromMilliseconds(1_500);

    private readonly object _lock = new();
    private string? _sessionKey;
    private double _lastPosMs;
    private DateTimeOffset _lastUpdatedUtc;
    private bool _lastPlaying;
    private bool _hasSample;
    private DateTime _lastSeekAtUtc = DateTime.MinValue;

    /// <summary>
    /// Nạp một mẫu SMTC mới. Trả về lý do tua (chuỗi khác null) nếu phát hiện tua thật; null nếu bình thường.
    /// </summary>
    public string? Observe(string? sessionKey, double rawPositionMs, DateTimeOffset lastUpdatedUtc, bool isPlaying, DateTime? nowUtc = null)
    {
        if (lastUpdatedUtc == DateTimeOffset.MinValue || double.IsNaN(rawPositionMs) || rawPositionMs < 0)
            return null;

        var now = nowUtc ?? DateTime.UtcNow;
        lock (_lock)
        {
            // Đổi session (ví dụ mở tab/app khác): đặt lại mốc, không báo tua nhầm.
            if (!_hasSample || !string.Equals(_sessionKey, sessionKey, StringComparison.OrdinalIgnoreCase))
            {
                _sessionKey = sessionKey;
                _lastPosMs = rawPositionMs;
                _lastUpdatedUtc = lastUpdatedUtc;
                _lastPlaying = isPlaying;
                _hasSample = true;
                return null;
            }

            // Trình phát chưa gửi báo cáo timeline mới (LastUpdatedUtc và Position giữ nguyên): bỏ qua.
            if (lastUpdatedUtc == _lastUpdatedUtc && Math.Abs(rawPositionMs - _lastPosMs) < 1.0)
            {
                _lastPlaying = isPlaying;
                return null;
            }

            double deltaPos = rawPositionMs - _lastPosMs;
            double deltaUpdated = (lastUpdatedUtc - _lastUpdatedUtc).TotalMilliseconds;

            string? reason = null;
            if (deltaPos < -BackwardJumpThresholdMs)
            {
                reason = $"tua lùi {deltaPos / 1000:F1} s (SMTC)";
            }
            else if (!_lastPlaying && Math.Abs(deltaPos) > PausedScrubThresholdMs)
            {
                reason = $"kéo thanh thời gian lúc tạm dừng {deltaPos / 1000:+0.0;-0.0} s (SMTC)";
            }
            else if (_lastPlaying && isPlaying)
            {
                // Khi đang phát bình thường (tốc độ 0,5x..2,5x), độ tiến của Position xấp xỉ deltaUpdated.
                double maxNormal = Math.Max(0, deltaUpdated) * 2.5 + ForwardJumpThresholdMs;
                if (deltaPos > maxNormal)
                    reason = $"tua tới +{deltaPos / 1000:F1} s (SMTC)";
            }

            _lastPosMs = rawPositionMs;
            _lastUpdatedUtc = lastUpdatedUtc;
            _lastPlaying = isPlaying;

            if (reason is not null && now - _lastSeekAtUtc >= Cooldown)
            {
                _lastSeekAtUtc = now;
                return reason;
            }
            return null;
        }
    }

    public void Reset()
    {
        lock (_lock)
        {
            _hasSample = false;
            _sessionKey = null;
        }
    }
}
