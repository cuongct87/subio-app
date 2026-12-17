using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;
using Subio.Core;
using Subio.Core.Diagnostics;

namespace Subio.App;

/// <summary>
/// Bản hoàn chỉnh (A1): chỉ một Subio chạy. Mở thêm lần nữa → bản đang chạy hiện cửa sổ lên, bản mới thoát.
/// Bản cũ (trước bản hoàn chỉnh, chưa có khóa "bản duy nhất") còn chạy ngầm → hỏi khách có tắt không.
/// Lỗi không lường trước: báo tiếng Việt, chi tiết ghi log, không tắt app.
/// </summary>
public partial class App : Application
{
    private SingleInstance? _instance;
    private DateTime _lastErrorBox = DateTime.MinValue;

    [DllImport("user32.dll")]
    private static extern bool AllowSetForegroundWindow(int processId);

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnUnhandled;

        _instance = SingleInstance.TryAcquire();
        if (_instance is null)
        {
            // Cho phép bản đang chạy đưa cửa sổ của nó lên trước (Windows chặn nếu không cho phép).
            AllowSetForegroundWindow(-1);
            SingleInstance.SignalExisting();
            Shutdown();
            return;
        }

        CloseOldVersions();

        var main = new MainWindow();
        MainWindow = main;
        _instance.ShowRequested += () => Dispatcher.BeginInvoke(main.ShowFromTray);
        main.Show();
    }

    /// <summary>Subio bản cũ (không giữ khóa) đang chạy: hỏi một lần, đồng ý thì tắt bản cũ.</summary>
    private static void CloseOldVersions()
    {
        var old = Process.GetProcessesByName("Subio").Where(p => p.Id != Environment.ProcessId).ToList();
        if (old.Count == 0) return;
        var answer = MessageBox.Show(
            "Đang có một Subio khác chạy (thường là bản cũ, nằm ở góc phải thanh taskbar).\n\n" +
            "Hai Subio cùng chạy sẽ tranh nhau file và phụ đề. Tắt Subio kia để dùng bản này?",
            "Subio", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.Yes);
        if (answer != MessageBoxResult.Yes) return;
        foreach (var p in old)
        {
            try
            {
                p.Kill();
                p.WaitForExit(3000);
            }
            catch (Exception ex)
            {
                ErrorLog.Write($"tat Subio cu PID {p.Id}", ex);
            }
        }
    }

    private void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        ErrorLog.Write("loi khong luong truoc", e.Exception);
        e.Handled = true;
        // Lỗi lặp lại liên tục (ví dụ mỗi lần vẽ): chỉ báo một lần mỗi 30 giây.
        if (DateTime.UtcNow - _lastErrorBox < TimeSpan.FromSeconds(30)) return;
        _lastErrorBox = DateTime.UtcNow;
        MessageBox.Show(UserErrors.Explain(e.Exception), "Subio", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _instance?.Dispose();
        base.OnExit(e);
    }
}
