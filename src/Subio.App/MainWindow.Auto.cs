using System.Diagnostics;
using System.Windows;
using System.Windows.Interop;
using Microsoft.Win32;
using Subio.App.Interop;
using Subio.Core.Auto;
using Subio.Core.Diagnostics;
using Subio.Core.Translation;
using Subio.Windows.Sessions;
using Forms = System.Windows.Forms;

namespace Subio.App;

/// <summary>
/// Việc 11 phần A: chế độ tự động (tự bắt app phát tiếng, tự hiện / ẩn phụ đề, tự chuyển app),
/// chạy nền ở khay hệ thống, phím Ctrl+Alt+S bật / tắt, mở cùng Windows (mặc định tắt, hỏi một lần).
/// Logic chọn app nằm ở <see cref="AutoFollower"/> (Subio.Core, có test).
/// </summary>
public partial class MainWindow
{
    public const string AutoWaitingText = "Tự động: đang chờ video có tiếng nói (mở video ở Chrome, VLC… là phụ đề tự hiện).";
    private const int AutoHotkeyId = 0x5B12;
    private const uint VK_S = 0x53;
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValue = "Subio";

    private readonly AutoFollower _follower = new(Environment.ProcessId);
    private readonly VietnameseVideoGate _vietnameseGate = new();
    private System.Windows.Threading.DispatcherTimer? _autoTimer;
    private Forms.NotifyIcon? _tray;
    private Forms.ToolStripMenuItem? _trayAutoItem;
    private bool _autoBusy;
    private bool _trayTipShown;
    private int? _autoSuppressedPid;

    private void InitAuto()
    {
        if (_autoTimer is not null) return;
        CreateTray();
        AutoBox.IsChecked = _settings.AutoMode;
        ScriptFollowBox.IsChecked = _settings.ScriptFollow;
        LoadLookIntoUi();
        EnsureSubtitleWindows(); // bản hoàn chỉnh: giữ Ctrl+Alt+L / M ngay từ lúc mở app (cửa sổ phụ đề vẫn ẩn)
        StartupBox.IsChecked = IsRunAtStartup();
        _autoTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _autoTimer.Tick += async (_, _) => await AutoTickAsync();
        _autoTimer.Start();
        if (_settings.AutoMode && _pipeline is null) StatusText.Text = AutoWaitingText;
        AskStartupOnce();
        if (Environment.GetCommandLineArgs().Contains("--tray")) HideToTray();
    }

    private void DisposeAuto()
    {
        _autoTimer?.Stop();
        if (_tray is not null)
        {
            _tray.Visible = false;
            _tray.Dispose();
            _tray = null;
        }
        if (new WindowInteropHelper(this).Handle is var h && h != IntPtr.Zero) Win32.UnregisterHotKey(h, AutoHotkeyId);
    }

    // ---- Vòng kiểm tra mỗi giây ----

    private async Task AutoTickAsync()
    {
        if (!_settings.AutoMode || _manualRun || _autoBusy || _closing) return;
        _autoBusy = true;
        try
        {
            var (apps, front) = await Task.Run(() => (AudioSessionLister.List(), AppWindows.ForegroundRootPid()));
            // Khách vừa bấm Dừng app này: bỏ qua tới khi nó im tiếng (dừng video), rồi lại theo như thường.
            if (_autoSuppressedPid is int sup)
            {
                if (apps.Any(a => a.ProcessId == sup && a.IsPlaying)) apps = apps.Where(a => a.ProcessId != sup).ToList();
                else _autoSuppressedPid = null;
            }
            var candidates = apps.Select(a => new AutoCandidate(a.ProcessId, a.Name,
                System.IO.Path.GetFileNameWithoutExtension(a.ExePath ?? a.Name).ToLowerInvariant(), a.IsPlaying, a.ProcessId == front)).ToList();
            var action = _follower.Update(candidates, DateTime.UtcNow);
            switch (action.Kind)
            {
                case AutoActionKind.Start:
                    await AutoStartAsync(apps, action.Target!);
                    break;
                case AutoActionKind.Switch:
                    await StopAsync();
                    await AutoStartAsync(apps, action.Target!);
                    break;
                case AutoActionKind.Stop:
                    await StopAsync();
                    break;
                case AutoActionKind.HideSubtitle:
                    // Founder 30/11: fullscreen mà im tiếng lâu (cảnh nhạc / thoại nhỏ VAD bỏ sót)
                    // thì phụ đề bị ẩn → "fullscreen không thấy phụ đề". Fullscreen thì giữ hiện.
                    if (_subtitle?.FollowingFullscreen != true) _subtitle?.SetWanted(false);
                    break;
                case AutoActionKind.ShowSubtitle:
                    _subtitle?.SetWanted(true);
                    break;
            }

            // 04B: cùng app nhưng tiêu đề cửa sổ đổi = video mới → nghe lại với bộ nhớ của video mới,
            // không trộn phụ đề hai video. Tiêu đề phải ổn định 2 nhịp (~2 s) mới đổi, tránh bắt nhầm
            // lúc YouTube đổi tiêu đề tạm thời khi chuyển video.
            if (_settings.AutoMode && !_manualRun && _pipeline is not null && _runningApp is { } vidApp)
            {
                string title = SubtitleMemory.NormalizeVideoTitle(VideoTitle(vidApp));
                if (_videoTitle is null) _videoTitle = title;
                else if (title != _videoTitle)
                {
                    if (_pendingVideoTitle == title)
                    {
                        _pendingVideoTitle = null;
                        var same = apps.FirstOrDefault(a => a.ProcessId == vidApp.ProcessId);
                        if (same is not null)
                        {
                            if (_settings.FastSeekReset)
                            {
                                // Việc 16 (lỗi 3): đổi video trong cùng app → xóa hàng đợi & đổi bộ nhớ ngay,
                                // KHÔNG dừng capture và KHÔNG nạp lại model.
                                SwitchVideoInPlace(VideoTitle(same), title);
                            }
                            else
                            {
                                StatusText.Text = $"Đổi video trong {same.Name}: nghe lại với bộ nhớ riêng của \"{title}\".";
                                await StopAsync();
                                await StartForAppAsync(same, auto: true);
                            }
                        }
                    }
                    else _pendingVideoTitle = title;
                }
                else _pendingVideoTitle = null;
            }
        }
        catch (Exception ex)
        {
            // Lỗi đọc danh sách âm thanh (hiếm): bỏ lượt này, lượt sau thử lại.
            ErrorLog.Write("tu dong", ex);
            StatusText.Text = "Tự động: lỗi tạm, Subio sẽ tự thử lại.";
        }
        finally
        {
            _autoBusy = false;
        }
    }

    private async Task AutoStartAsync(IReadOnlyList<AudioApp> apps, AutoCandidate target)
    {
        var app = apps.FirstOrDefault(a => a.ProcessId == target.ProcessId);
        if (app is null) { _follower.Reset(); return; }
        // 04B/06: phiên nghe mới do AutoFollower chọn (Start/Switch) → reset bộ đếm tự thử lại sau lỗi.
        // (Không reset trong StartForAppAsync vì chính đường retry lỗi cũng đi qua đó.)
        _pipelineFaultRetries = 0;
        if (!await StartForAppAsync(app, auto: true)) _follower.Reset();
    }

    /// <summary>Nghe ra một câu có chữ (gọi trên luồng giao diện).</summary>
    private void OnSpeechHeard()
    {
        _follower.NoteSpeech(DateTime.UtcNow);
        // Hiện phụ đề ngay, không chờ lượt kiểm tra sau.
        if (_settings.AutoMode && !_manualRun && _pipeline is not null) _subtitle?.SetWanted(true);
    }

    // ---- Ô chọn trên màn hình chính / Nâng cao ----

    private async void OnAutoChanged(object sender, RoutedEventArgs e)
    {
        bool on = AutoBox.IsChecked == true;
        if (_settings.AutoMode == on) return;
        await SetAutoModeAsync(on);
    }

    private async Task SetAutoModeAsync(bool on)
    {
        _settings.AutoMode = on;
        _settings.Save();
        if (AutoBox.IsChecked != on) AutoBox.IsChecked = on;
        if (_trayAutoItem is not null) _trayAutoItem.Checked = !on;
        _follower.Reset();
        if (!on && _pipeline is not null && !_manualRun) await StopAsync();
        StatusText.Text = on ? (_pipeline is null ? AutoWaitingText : StatusText.Text) : "Đã tắt tự động. Chọn app rồi bấm \"Bắt đầu\".";
        _subtitle?.ShowNotice(on ? "Subio: đã bật tự động (Ctrl+Alt+S để tắt)." : "Subio: đã tắt tự động (Ctrl+Alt+S để bật).", TimeSpan.FromSeconds(3));
    }

    // ---- Việc 14: kiểu chữ phụ đề ----

    private bool _lookLoading;

    private void LoadLookIntoUi()
    {
        _lookLoading = true;
        LookStyleBox.SelectedIndex = (int)_settings.SubtitleStyle;
        // Bản hoàn chỉnh: ô Màu có thêm "Tự động" đứng đầu, nên chọn theo Tag thay vì số thứ tự.
        LookColorBox.SelectedItem = LookColorBox.Items.Cast<System.Windows.Controls.ComboBoxItem>()
            .FirstOrDefault(i => (string)i.Tag == _settings.SubtitleColor.ToString()) ?? LookColorBox.Items[0];
        LookSizeBox.SelectedIndex = (int)_settings.SubtitleSize;
        _lookLoading = false;
    }

    private void OnLookChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (_lookLoading || LookStyleBox is null || LookColorBox is null || LookSizeBox is null) return;
        if (LookStyleBox.SelectedIndex >= 0) _settings.SubtitleStyle = (Subio.Core.Display.SubtitleStyleKind)LookStyleBox.SelectedIndex;
        if (LookColorBox.SelectedItem is System.Windows.Controls.ComboBoxItem { Tag: string colorTag }
            && Enum.TryParse<Subio.Core.Display.SubtitleTextColor>(colorTag, out var color)) _settings.SubtitleColor = color;
        if (LookSizeBox.SelectedIndex >= 0) _settings.SubtitleSize = (Subio.Core.Display.SubtitleTextSize)LookSizeBox.SelectedIndex;
        _settings.Save();
        ApplyLookToSubtitle();
    }

    private void ApplyLookToSubtitle() =>
        _subtitle?.ApplyLook(_settings.SubtitleStyle, _settings.SubtitleColor, _settings.SubtitleSize);

    /// <summary>Việc 13: ô "Xem lại: hiện đúng lúc nói" (áp dụng từ lần nghe sau).</summary>
    private void OnScriptFollowChanged(object sender, RoutedEventArgs e)
    {
        bool on = ScriptFollowBox.IsChecked == true;
        if (_settings.ScriptFollow == on) return;
        _settings.ScriptFollow = on;
        _settings.Save();
    }

    private void OnResetPlacement(object sender, RoutedEventArgs e)
    {
        _settings.Placements.Clear();
        _settings.Save();
        StatusText.Text = "Đã đặt lại vị trí phụ đề cho mọi app (giữa, sát đáy cửa sổ video).";
    }

    private void OnSubtitlePlacementChanged(string app, Subio.Core.Display.RelativePlacement p)
    {
        _settings.Placements[app] = p;
        _settings.Save();
    }

    // ---- Phím Ctrl+Alt+S ----

    private void RegisterAutoHotkey()
    {
        var h = new WindowInteropHelper(this).Handle;
        if (!Win32.RegisterHotKey(h, AutoHotkeyId, Win32.MOD_CONTROL | Win32.MOD_ALT | Win32.MOD_NOREPEAT, VK_S)) return;
        HwndSource.FromHwnd(h)?.AddHook((IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled) =>
        {
            if (msg == Win32.WM_HOTKEY && wParam.ToInt32() == AutoHotkeyId)
            {
                _ = SetAutoModeAsync(!_settings.AutoMode);
                handled = true;
            }
            return IntPtr.Zero;
        });
    }

    // ---- Khay hệ thống ----

    private void CreateTray()
    {
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Mở Subio", null, (_, _) => Dispatcher.Invoke(ShowFromTray));
        _trayAutoItem = new Forms.ToolStripMenuItem("Tạm tắt tự động") { CheckOnClick = false, Checked = !_settings.AutoMode };
        _trayAutoItem.Click += (_, _) => Dispatcher.Invoke(() => _ = SetAutoModeAsync(!_settings.AutoMode));
        menu.Items.Add(_trayAutoItem);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Thoát", null, (_, _) => Dispatcher.Invoke(ExitApp));
        System.Drawing.Icon? icon = null;
        try { if (Environment.ProcessPath is { } p) icon = System.Drawing.Icon.ExtractAssociatedIcon(p); } catch (Exception) { }
        _tray = new Forms.NotifyIcon
        {
            Icon = icon ?? System.Drawing.SystemIcons.Application,
            Text = "Subio – phụ đề tiếng Việt",
            ContextMenuStrip = menu,
            Visible = true,
        };
        _tray.MouseClick += (_, e) => { if (e.Button == Forms.MouseButtons.Left) Dispatcher.Invoke(ShowFromTray); };
    }

    private void HideToTray()
    {
        Hide();
        if (_trayTipShown || _tray is null) return;
        _trayTipShown = true;
        _tray.ShowBalloonTip(4000, "Subio vẫn chạy", "Subio chạy nền ở đây và tự hiện phụ đề khi có video. Bấm chuột phải để Thoát.", Forms.ToolTipIcon.Info);
    }

    /// <summary>Hiện cửa sổ chính (menu khay, hoặc khách mở Subio thêm lần nữa – bản hoàn chỉnh A1).</summary>
    internal void ShowFromTray()
    {
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
    }

    private void ExitApp() => Close();

    // ---- Mở cùng Windows (mặc định tắt) ----

    private static bool IsRunAtStartup()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(RunValue) is string;
    }

    private static void SetRunAtStartup(bool on)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (on && Environment.ProcessPath is { } exe) key.SetValue(RunValue, $"\"{exe}\" --tray");
        else key.DeleteValue(RunValue, throwOnMissingValue: false);
    }

    private void OnStartupChanged(object sender, RoutedEventArgs e)
    {
        try
        {
            SetRunAtStartup(StartupBox.IsChecked == true);
        }
        catch (Exception ex)
        {
            ErrorLog.Write("mo cung Windows", ex);
            StatusText.Text = "Không đổi được \"Mở cùng Windows\" (Windows không cho ghi). Thử lại sau.";
        }
    }

    private void AskStartupOnce()
    {
        if (_settings.StartupAsked) return;
        _settings.StartupAsked = true;
        _settings.Save();
        var answer = MessageBox.Show(this,
            "Mở Subio cùng Windows?\n\nSubio sẽ chạy nền ở góc phải thanh taskbar và tự hiện phụ đề khi bạn mở video. Đổi lại được trong mục Nâng cao.",
            "Subio", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No);
        bool on = answer == MessageBoxResult.Yes;
        try { SetRunAtStartup(on); } catch (Exception) { on = false; }
        StartupBox.IsChecked = on;
    }
}
