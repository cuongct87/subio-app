using System.Collections.Concurrent;
using System.Diagnostics;

namespace Subio.Core.Translation;

/// <summary>
/// Giới hạn gọi API dịch DÙNG CHUNG giữa các thành phần (hàng dịch câu chốt, dịch sớm từ chữ tạm,
/// và sau này bộ nhớ dịch). Hai lớp giới hạn:
/// - <see cref="MaxInFlight"/>: số request đang bay cùng lúc (mặc định 3 — đủ cho 2 nhóm câu chốt + 1 dịch sớm).
/// - <see cref="MaxRequestsPerWindow"/>/<see cref="RateWindow"/>: nhịp request (khóa Gemini miễn phí ~15/phút, để dư 1).
/// Mỗi <see cref="AcquireAsync"/> chiếm một "lượt" trong cửa sổ ngay khi được trả về và một slot đồng thời;
/// caller phải Dispose đối tượng trả về sau khi gọi API xong.
/// </summary>
public sealed class TranslationRateLimiter : IDisposable
{
    private readonly int _maxInFlight;
    private readonly int _maxPerWindow;
    private readonly TimeSpan _window;
    private readonly SemaphoreSlim _slots;
    private readonly Queue<long> _sent = new();
    private readonly object _lock = new();
    private readonly CancellationTokenSource _cts = new();

    public TranslationRateLimiter(int maxInFlight = 3, int maxRequestsPerWindow = 14, TimeSpan? window = null)
    {
        _maxInFlight = Math.Max(1, maxInFlight);
        _maxPerWindow = Math.Max(1, maxRequestsPerWindow);
        _window = window ?? TimeSpan.FromMinutes(1);
        _slots = new SemaphoreSlim(_maxInFlight);
    }

    /// <summary>Số request đã được phép đi trong cửa sổ hiện tại (để test / log).</summary>
    public int SentInWindow { get { lock (_lock) Prune(Stopwatch.GetTimestamp()); return _sent.Count; } }

    /// <summary>
    /// Chờ tới lượt rồi chiếm một suất gọi API. Ném <see cref="OperationCanceledException"/> khi hủy.
    /// </summary>
    public async Task<IDisposable> AcquireAsync(CancellationToken cancellationToken = default)
    {
        await WaitForWindowAsync(cancellationToken);
        await _slots.WaitAsync(cancellationToken);
        return new Lease(this);
    }

    private async Task WaitForWindowAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            TimeSpan wait;
            lock (_lock)
            {
                long now = Stopwatch.GetTimestamp();
                Prune(now);
                if (_sent.Count < _maxPerWindow)
                {
                    _sent.Enqueue(now);
                    return;
                }
                wait = _window - Stopwatch.GetElapsedTime(_sent.Peek(), now);
            }
            await Task.Delay(wait > TimeSpan.Zero ? wait : TimeSpan.FromMilliseconds(10), cancellationToken);
        }
    }

    private void Prune(long now)
    {
        while (_sent.Count > 0 && Stopwatch.GetElapsedTime(_sent.Peek(), now) >= _window) _sent.Dequeue();
    }

    private void Release() => _slots.Release();

    private sealed class Lease(TranslationRateLimiter owner) : IDisposable
    {
        private int _done;
        public void Dispose()
        {
            if (Interlocked.Exchange(ref _done, 1) == 0) owner.Release();
        }
    }

    public void Dispose()
    {
        _cts.Cancel();
        _cts.Dispose();
        _slots.Dispose();
    }
}
