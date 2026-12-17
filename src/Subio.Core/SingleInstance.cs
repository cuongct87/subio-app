namespace Subio.Core;

/// <summary>
/// Bản hoàn chỉnh (A1): chỉ một Subio chạy trong một phiên Windows. Bản đầu giữ khóa (Mutex có tên);
/// mở thêm lần nữa thì bản sau gửi tín hiệu (EventWaitHandle có tên) để bản đầu hiện cửa sổ lên, rồi bản sau thoát.
/// </summary>
public sealed class SingleInstance : IDisposable
{
    public const string DefaultName = "Subio.MotBan";

    private readonly Mutex _mutex;
    private readonly EventWaitHandle _signal;
    private readonly RegisteredWaitHandle _wait;
    private bool _disposed;

    private SingleInstance(Mutex mutex, string name)
    {
        _mutex = mutex;
        _signal = new EventWaitHandle(false, EventResetMode.AutoReset, SignalName(name));
        _wait = ThreadPool.RegisterWaitForSingleObject(_signal, (_, _) => ShowRequested?.Invoke(), null, Timeout.Infinite, executeOnlyOnce: false);
    }

    /// <summary>Một bản Subio khác vừa được mở: hiện cửa sổ của bản này lên (gọi trên luồng phụ).</summary>
    public event Action? ShowRequested;

    private static string LockName(string name) => $@"Local\{name}.Khoa";

    private static string SignalName(string name) => $@"Local\{name}.Goi";

    /// <summary>Giữ khóa "bản duy nhất". null = đã có bản khác đang chạy.</summary>
    public static SingleInstance? TryAcquire(string name = DefaultName)
    {
        var mutex = new Mutex(initiallyOwned: true, LockName(name), out bool createdNew);
        if (createdNew) return new SingleInstance(mutex, name);
        mutex.Dispose();
        return null;
    }

    /// <summary>Báo bản đang chạy hiện cửa sổ lên. false nếu không tìm thấy bản nào.</summary>
    public static bool SignalExisting(string name = DefaultName)
    {
        if (!OperatingSystem.IsWindows()) return false;
        if (!EventWaitHandle.TryOpenExisting(SignalName(name), out var handle)) return false;
        using (handle) return handle.Set();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _wait.Unregister(null);
        _signal.Dispose();
        try { _mutex.ReleaseMutex(); } catch (ApplicationException) { } // gọi từ luồng khác luồng đã giữ khóa: Windows tự nhả khi thoát
        _mutex.Dispose();
    }
}
