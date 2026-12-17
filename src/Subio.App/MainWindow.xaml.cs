using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Subio.App.Interop;
using Subio.Core;
using Subio.Core.Asr;
using Subio.Core.Diagnostics;
using Subio.Core.Download;
using Subio.Core.Media;
using Subio.Core.Pipeline;
using Subio.Core.Translation;
using Subio.Core.Vad;
using Subio.Windows.Audio;
using Subio.Windows.Media;
using Subio.Windows.Security;
using Subio.Windows.Sessions;

namespace Subio.App;

public sealed record AppListItem(AudioApp App, ImageSource? Icon)
{
    public string Name => App.Name;
    public string Detail => $"PID {App.ProcessId} · {(App.IsPlaying ? "đang phát" : "đang im")}";
}

public partial class MainWindow : Window
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(30) };
    private static readonly HttpClient GeminiHttp = new() { Timeout = TimeSpan.FromSeconds(20) };

    private readonly AppSettings _settings = AppSettings.Load();
    private SileroVad? _vad;
    private ITranscriber? _transcriber;
    private string? _transcriberKey; // model + ngôn ngữ + kiểu chữ của _transcriber hiện tại
    private AsrEngine _engine;
    private bool _usingGpu;
    private TranscriptionPipeline? _pipeline;
    private TranslationQueue? _translation;
    private SubtitleMemory? _memory;
    private LatencyLogger? _logger;
    private SubtitleWindow? _subtitle;
    private SubtitleToolbar? _toolbar;
    private int _shownFinalIndex = -1;
    private bool _closing;
    private bool _loadingSettings;

    public MainWindow()
    {
        // Phải đặt trước khi tạo Whisper lần đầu: thử card đồ họa (Vulkan), không được thì CPU.
        WhisperRuntime.Configure(preferGpu: true);

        InitializeComponent();
        LoadSettingsIntoUi();
        Loaded += (_, _) => RefreshList();
        Loaded += (_, _) => InitAuto();
        SourceInitialized += (_, _) => RegisterAutoHotkey();
        Closing += OnClosing;
    }

    private void LoadSettingsIntoUi()
    {
        _loadingSettings = true;
        LanguageBox.ItemsSource = VideoLanguage.All;
        LanguageBox.SelectedItem = VideoLanguage.All.First(l => l.Code == _settings.Language);
        ScriptBox.SelectedIndex = _settings.ChineseScript == ChineseScript.Traditional ? 1 : 0;
        ModeBox.SelectedIndex = (int)_settings.SubtitleMode;
        FillModelBox();
        FillProviderBox();
        // Không có khóa: phụ đề chỉ có tiếng gốc (việc 07, mục 7).
        if (!ApiKeyStore.HasKey) SetMode(SubtitleMode.Original, save: true);
        UpdateScriptVisibility();
        UpdateKeyStatus();
        KeepSlowBox.IsChecked = _settings.KeepSlowSubtitles;
        SmartViGateBox.IsChecked = _settings.SmartVietnameseGate;
        FastSeekBox.IsChecked = _settings.FastSeekReset;
        VadSensitivityBox.ItemsSource = VadSensitivityPresets.All;
        VadSensitivityBox.SelectedItem = VadSensitivityPresets.Find(_settings.VadSensitivity);
        MergeFragmentsBox.IsChecked = _settings.MergeShortFragments;
        FullscreenTopmostBox.IsChecked = _settings.AggressiveFullscreenTopmost;
        _vietnameseGate.SmartProtection = _settings.SmartVietnameseGate;
        _vietnameseGate.GateStateChanged += msg => ErrorLog.WriteInfo("cong-tieng-viet", msg);
        _loadingSettings = false;
    }

    private void OnVadSensitivityChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingSettings || VadSensitivityBox.SelectedItem is not VadSensitivityPreset p) return;
        _settings.VadSensitivity = p.Id;
        _settings.Save();
    }

    private void OnMergeFragmentsChanged(object sender, RoutedEventArgs e)
    {
        if (_loadingSettings) return;
        _settings.MergeShortFragments = MergeFragmentsBox.IsChecked == true;
        _settings.Save();
    }

    private void OnFullscreenTopmostChanged(object sender, RoutedEventArgs e)
    {
        if (_loadingSettings) return;
        _settings.AggressiveFullscreenTopmost = FullscreenTopmostBox.IsChecked == true;
        if (_subtitle is not null) _subtitle.AggressiveFullscreenTopmost = _settings.AggressiveFullscreenTopmost;
        _settings.Save();
    }

    private void OnKeepSlowChanged(object sender, RoutedEventArgs e)
    {
        if (_loadingSettings) return;
        _settings.KeepSlowSubtitles = KeepSlowBox.IsChecked == true;
        _settings.Save();
    }

    private void OnSmartViGateChanged(object sender, RoutedEventArgs e)
    {
        if (_loadingSettings) return;
        _settings.SmartVietnameseGate = SmartViGateBox.IsChecked == true;
        _vietnameseGate.SmartProtection = _settings.SmartVietnameseGate;
        _vietnameseGate.Reset();
        _settings.Save();
    }

    private void OnFastSeekChanged(object sender, RoutedEventArgs e)
    {
        if (_loadingSettings) return;
        _settings.FastSeekReset = FastSeekBox.IsChecked == true;
        if (!_settings.FastSeekReset) _seekTimer?.Stop();
        else if (_pipeline is not null) StartSeekTimer();
        _settings.Save();
    }

    private void OnLanguageChanged(object sender, SelectionChangedEventArgs e)
    {
        if (LanguageBox.SelectedItem is not VideoLanguage lang) return;
        UpdateScriptVisibility();
        if (_loadingSettings) return;
        _settings.Language = lang.Code;
        _settings.Save();
    }

    private void OnScriptChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingSettings || ScriptBox.SelectedItem is not ComboBoxItem item) return;
        _settings.ChineseScript = Enum.Parse<ChineseScript>((string)item.Tag);
        _settings.Save();
    }

    private void OnModeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ModeBox.SelectedItem is not ComboBoxItem item) return;
        SetMode(Enum.Parse<SubtitleMode>((string)item.Tag), save: !_loadingSettings);
    }

    private void OnModelChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingSettings || ModelBox.SelectedItem is not ComboBoxItem { Tag: string model }) return;
        _settings.TranslationModelChoice = model;
        _settings.Save();
    }

    /// <summary>
    /// 04B/GPT-6: translator của phiên — nếu bật dịch cục bộ thì thử NLLB trên máy trước,
    /// lỗi/thiếu → về API Gemini như cũ. Không có khóa API nhưng có model local → vẫn dịch được.
    /// </summary>
    private ITranslator? CreateSessionTranslator(bool hasApiKey)
    {
        // GPT review 04B vòng 3 — chế độ chỉ-dịch-trên-máy: TUYỆT ĐỐI không đụng API,
        // không fallback, không EarlyTranslator. Thiếu model → null (chỉ hiện chữ gốc).
        if (_settings.OfflineOnly)
        {
            var localOnly = CreateLocalTranslator();
            if (localOnly is null) return null;
            _localTranslator = localOnly;
            return localOnly;
        }
        ITranslator? api = hasApiKey ? CreateTranslator() : null;
        if (!_settings.UseLocalTranslation) return api;
        var local = CreateLocalTranslator();
        if (local is null) return api;
        _localTranslator = local;
        return api is null ? local : new LocalFirstTranslator(local, api, _rateLimiter);
    }

    /// <summary>Dựng LocalTranslator nếu đủ python + script + model; thiếu → null (rơi về API).</summary>
    private LocalTranslator? CreateLocalTranslator()
    {
        try
        {
            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string python = Path.Combine(localApp, "Subio", "venv-dich", "Scripts", "python.exe");
            string script = Path.Combine(AppContext.BaseDirectory, "local-dich", "server.py");
            string modelDir = Path.Combine(localApp, "Subio", "models", "dich-thu");
            var local = new LocalTranslator(python, script, modelDir, _settings.LocalTranslationModel);
            if (!local.IsAvailable)
            {
                local.Dispose();
                return null;
            }
            return local;
        }
        catch (Exception ex)
        {
            ErrorLog.Write("dich cuc bo: khong dung duoc", ex);
            return null;
        }
    }

    /// <summary>Bộ dịch cho khóa đang dùng (việc 08: Google hoặc shop, tự chọn đúng kiểu gọi).</summary>
    private ITranslator CreateTranslator() => CreateTranslator(ApiKeyStore.ActiveProvider, ApiKeyStore.Load);

    private ITranslator CreateTranslator(KeyProvider provider, Func<string?> key)
    {
        // Model cố định (mục Nâng cao) chỉ áp khi model đó thuộc nơi bán này; không thì tự động.
        string model = provider.PreferredModels.Contains(_settings.TranslationModelChoice) ? _settings.TranslationModelChoice : AutoGeminiTranslator.Auto;
        return new AutoGeminiTranslator(GeminiClients.Create(provider, GeminiHttp, key), model);
    }

    /// <summary>Ô "Model dịch" trong Nâng cao: Tự động + model ưu tiên của nơi bán khóa đang dùng.</summary>
    private void FillModelBox()
    {
        bool loading = _loadingSettings;
        _loadingSettings = true;
        ModelBox.Items.Clear();
        ModelBox.Items.Add(new ComboBoxItem { Content = "Tự động (khuyên dùng)", Tag = AutoGeminiTranslator.Auto });
        foreach (var m in ApiKeyStore.ActiveProvider.PreferredModels) ModelBox.Items.Add(new ComboBoxItem { Content = m, Tag = m });
        ModelBox.SelectedItem = ModelBox.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == _settings.TranslationModelChoice)
                                ?? ModelBox.Items[0];
        _loadingSettings = loading;
    }

    /// <summary>Ô "Khóa của" trong Nâng cao: Tự nhận + từng nơi bán (việc 08).</summary>
    private void FillProviderBox()
    {
        bool loading = _loadingSettings;
        _loadingSettings = true;
        ProviderBox.Items.Clear();
        ProviderBox.Items.Add(new ComboBoxItem { Content = "Tự nhận khi bấm Lưu", Tag = KeyProviders.Auto });
        foreach (var p in KeyProviders.All) ProviderBox.Items.Add(new ComboBoxItem { Content = p.DisplayName, Tag = p.Id });
        ProviderBox.SelectedItem = ProviderBox.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == _settings.KeyProviderChoice)
                                   ?? ProviderBox.Items[0];
        _loadingSettings = loading;
        UpdateProviderInfo();
    }

    private void OnProviderChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingSettings || ProviderBox.SelectedItem is not ComboBoxItem { Tag: string id }) return;
        _settings.KeyProviderChoice = id;
        _settings.Save();
        // Chọn tay một nơi đã có khóa: dùng ngay khóa đó (đổi qua lại không phải dán lại).
        if (id != KeyProviders.Auto && ApiKeyStore.Load(id) is not null)
        {
            ApiKeyStore.ActiveProviderId = id;
            FillModelBox();
            UpdateKeyStatus();
        }
        UpdateProviderInfo();
    }

    private void UpdateProviderInfo()
    {
        ProviderInfo.Text = ApiKeyStore.HasKey ? $"Khóa đang dùng là của: {ApiKeyStore.ActiveProvider.DisplayName}" : "Chưa có khóa.";
        UpdateKeyMask();
        UpdateEarlyBox();
        UpdateLocalBox();
    }

    /// <summary>Việc 10b: dịch sớm có bật không (người dùng chọn, hoặc tự động: bật với khóa shop).</summary>
    private bool EarlyEnabled => _settings.EarlyTranslation ?? ApiKeyStore.ActiveProvider.IsShop;

    private void UpdateEarlyBox()
    {
        bool loading = _loadingSettings;
        _loadingSettings = true;
        EarlyBox.IsChecked = EarlyEnabled;
        _loadingSettings = loading;
    }

    private void OnEarlyChanged(object sender, RoutedEventArgs e)
    {
        if (_loadingSettings) return;
        _settings.EarlyTranslation = EarlyBox.IsChecked == true;
        _settings.Save();
    }

    /// <summary>04B/GPT-6: bật/tắt dịch cục bộ (áp dụng từ phiên nghe tiếp theo).</summary>
    private void OnLocalChanged(object sender, RoutedEventArgs e)
    {
        if (_loadingSettings) return;
        _settings.UseLocalTranslation = LocalBox.IsChecked == true;
        // Tắt "dịch trên máy" thì chế độ chỉ-online cũng phải tắt (offline hàm ý local).
        if (!_settings.UseLocalTranslation && _settings.OfflineOnly)
        {
            _settings.OfflineOnly = false;
            OfflineBox.IsChecked = false;
        }
        _settings.Save();
    }

    /// <summary>GPT review: bật/tắt chế độ chỉ-dịch-trên-máy (không gọi API chút nào).</summary>
    private void OnOfflineChanged(object sender, RoutedEventArgs e)
    {
        if (_loadingSettings) return;
        _settings.OfflineOnly = OfflineBox.IsChecked == true;
        // Chế độ offline hàm ý "dịch trên máy" — bật luôn để UI khớp hành vi.
        if (_settings.OfflineOnly) { _settings.UseLocalTranslation = true; LocalBox.IsChecked = true; }
        _settings.Save();
    }

    private void UpdateLocalBox()
    {
        bool loading = _loadingSettings;
        _loadingSettings = true;
        LocalBox.IsChecked = _settings.UseLocalTranslation;
        OfflineBox.IsChecked = _settings.OfflineOnly;
        _loadingSettings = loading;
    }

    /// <summary>Việc 10 mục 5: ô khóa trống mà đã có khóa thì hiện khóa che bớt; đang gõ / dán thì ẩn.</summary>
    private void UpdateKeyMask()
    {
        bool show = KeyBox.Password.Length == 0 && !KeyBox.IsKeyboardFocusWithin && ApiKeyStore.HasKey;
        KeyMask.Text = show ? Subio.Core.Translation.KeyMask.Display(ApiKeyStore.Load(), ApiKeyStore.ActiveProvider.DisplayName) : "";
        KeyMask.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnKeyBoxFocusChanged(object sender, System.Windows.Input.KeyboardFocusChangedEventArgs e) => UpdateKeyMask();

    private void OnKeyBoxPasswordChanged(object sender, RoutedEventArgs e) => UpdateKeyMask();

    private void ShowBuyButton(bool show)
    {
        var shop = KeyProviders.SuggestedShop;
        BuyButton.Content = $"Mua khóa ở {shop.DisplayName}";
        BuyButton.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>
    /// Việc 08: gợi ý shop khi khóa lỗi. Chỉ mở trang của shop; Subio không bán khóa, không giữ tiền, không có hoa hồng.
    /// </summary>
    private void OnBuyKey(object sender, RoutedEventArgs e) =>
        Process.Start(new ProcessStartInfo(KeyProviders.SuggestedShop.BuyUrl) { UseShellExecute = true });

    /// <summary>Đổi kiểu phụ đề (ô chọn, nút trên thanh phụ đề, Ctrl+Alt+M). Không gọi lại API.</summary>
    private void SetMode(SubtitleMode mode, bool save)
    {
        if (ModeBox.SelectedIndex != (int)mode) ModeBox.SelectedIndex = (int)mode;
        if (_subtitle is not null) _subtitle.Mode = mode;
        _toolbar?.SetMode(mode);
        if (!save || _settings.SubtitleMode == mode) return;
        _settings.SubtitleMode = mode;
        _settings.Save();
    }

    private void UpdateScriptVisibility()
    {
        var visible = (LanguageBox.SelectedItem as VideoLanguage)?.Code == "zh" ? Visibility.Visible : Visibility.Collapsed;
        ScriptLabel.Visibility = visible;
        ScriptBox.Visibility = visible;
    }

    private static readonly Brush OkBrush = new SolidColorBrush(Color.FromRgb(0x2E, 0x7D, 0x32));
    private static readonly Brush ErrorBrush = new SolidColorBrush(Color.FromRgb(0xC6, 0x28, 0x28));

    /// <summary>
    /// Việc 07 + 08: kiểm tra khóa vừa dán bằng một câu thử, tự nhận khóa của Google hay shop (khách dán khóa nào cũng chạy),
    /// chỉ lưu khi khóa dùng được. Khóa sai / hết tiền / hết lượt thì hiện nút gợi ý mua khóa ở shop.
    /// </summary>
    private async void OnSaveKey(object sender, RoutedEventArgs e)
    {
        string key = KeyBox.Password.Trim();
        if (key.Length == 0) { SetKeyStatus("Hãy dán khóa vào ô trước khi bấm Lưu.", ErrorBrush); return; }
        bool hadKey = ApiKeyStore.HasKey;
        KeyBox.Clear();
        SaveKeyButton.IsEnabled = false;
        ShowBuyButton(false);
        SetKeyStatus("Đang kiểm tra khóa…", Brushes.DimGray);
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(40));
            var order = KeyProviders.DetectOrder(key, _settings.KeyProviderChoice);
            var (provider, check) = await GeminiErrors.DetectAsync(order, async (p, ct) =>
            {
                // Mỗi nơi thử tối đa 20 s, để còn thời gian thử nơi sau.
                using var one = CancellationTokenSource.CreateLinkedTokenSource(ct);
                one.CancelAfter(TimeSpan.FromSeconds(20));
                return await GeminiErrors.CheckKeyAsync(CreateTranslator(p, () => key), one.Token);
            }, cts.Token);

            if (!check.Usable)
            {
                SetKeyStatus(check.Message + (hadKey ? " Vẫn dùng khóa cũ." : " Khóa chưa được lưu."), ErrorBrush);
                ShowBuyButton(check.SuggestBuy);
                return;
            }
            ApiKeyStore.Save(provider.Id, key);
            FillModelBox();
            UpdateProviderInfo();
            bool verified = check.Message.StartsWith("Khóa dùng được", StringComparison.Ordinal) && !check.Message.Contains("nhưng");
            SetKeyStatus(check.Message + (verified ? " Phụ đề sẽ được dịch sang tiếng Việt." : "") +
                         (_pipeline is not null ? " Khóa mới dùng từ lần bấm Bắt đầu sau." : "") +
                         (KeyProviders.DataNotice(provider) is { } notice ? "\n" + notice : ""), verified ? OkBrush : Brushes.DarkGoldenrod);
            ShowBuyButton(check.SuggestBuy);
            if (!hadKey && _settings.SubtitleMode == SubtitleMode.Original) SetMode(SubtitleMode.Vietnamese, save: true);
        }
        catch (Exception ex)
        {
            // Lưới an toàn (phản hồi sau việc 07): lỗi trong hàm async void sẽ làm WPF tắt app.
            SetKeyStatus($"Chưa kiểm tra được khóa ({GeminiErrors.Explain(ex)}). Khóa chưa được lưu, thử bấm Lưu lại.", Brushes.DarkGoldenrod);
        }
        finally
        {
            SaveKeyButton.IsEnabled = true;
        }
    }

    private void OnGetKey(object sender, RoutedEventArgs e)
    {
        KeyHelpWindow.OpenPage();
        new KeyHelpWindow { Owner = this }.Show();
    }

    private void OnDeleteKey(object sender, RoutedEventArgs e)
    {
        ApiKeyStore.Delete();
        // Còn khóa của nơi khác (ví dụ xóa khóa shop, vẫn còn khóa Google) thì dùng khóa đó.
        if (KeyProviders.All.FirstOrDefault(p => ApiKeyStore.Load(p.Id) is not null) is { } other) ApiKeyStore.ActiveProviderId = other.Id;
        KeyBox.Clear();
        if (!ApiKeyStore.HasKey) SetMode(SubtitleMode.Original, save: true);
        FillModelBox();
        UpdateProviderInfo();
        UpdateKeyStatus();
    }

    private void SetKeyStatus(string text, Brush brush)
    {
        KeyStatus.Text = text;
        KeyStatus.Foreground = brush;
    }

    private void UpdateKeyStatus()
    {
        if (ApiKeyStore.HasKey)
            SetKeyStatus("Đã có khóa (mã hóa bằng Windows, chỉ lưu trên máy này). Phụ đề sẽ được dịch sang tiếng Việt." +
                         (KeyProviders.DataNotice(ApiKeyStore.ActiveProvider) is { } notice ? "\n" + notice : ""), Brushes.DimGray);
        else
            SetKeyStatus("Chưa có khóa: phụ đề chỉ hiện tiếng gốc. Bấm \"Lấy khóa miễn phí\" để tạo khóa trong 1 phút.", Brushes.DimGray);
    }

    private void OnRefresh(object sender, RoutedEventArgs e) => RefreshList();

    private void RefreshList()
    {
        try
        {
            // Bản hoàn chỉnh (A2): không liệt kê chính Subio (kể cả bản Subio khác đang chạy).
            var apps = AudioSessionLister.List()
                .Where(a => Subio.Core.Auto.AutoFollower.ShowInList(a.ProcessId, ExeKey(a), Environment.ProcessId)).ToList();
            AppList.ItemsSource = apps.Select(a => new AppListItem(a, Win32.GetIcon(a.ExePath))).ToList();
            StatusText.Text = apps.Count == 0
                ? "Chưa thấy app nào có tiếng. Hãy cho video chạy rồi bấm \"Làm mới danh sách\"."
                : "Chọn một app rồi bấm \"Bắt đầu\".";
        }
        catch (Exception ex)
        {
            ErrorLog.Write("danh sach app", ex);
            StatusText.Text = "Không đọc được danh sách app có tiếng. Bấm \"Làm mới danh sách\" để thử lại.";
        }
        UpdateButtons();
    }

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateButtons();

    private void UpdateButtons(bool busy = false)
    {
        bool running = _pipeline is not null;
        StartButton.IsEnabled = !busy && !running && AppList.SelectedItem is AppListItem;
        StopButton.IsEnabled = !busy && running;
        RefreshButton.IsEnabled = !busy && !running;
        AppList.IsEnabled = !busy && !running;
        // Đổi ngôn ngữ / model cần nạp lại model nghe, nên chỉ cho đổi khi đang dừng. Kiểu phụ đề đổi lúc nào cũng được.
        LanguageBox.IsEnabled = !busy && !running;
        ScriptBox.IsEnabled = !busy && !running;
        ModelBox.IsEnabled = !busy && !running;
        ProviderBox.IsEnabled = !busy && !running;
    }

    private async void OnStart(object sender, RoutedEventArgs e)
    {
        if (AppList.SelectedItem is not AppListItem item) return;
        // Việc 11: tự chọn app thì tắt chế độ tự động cho lượt này (không tự chuyển sang app khác).
        _manualRun = true;
        _follower.Reset();
        await StartForAppAsync(item.App, auto: false);
    }

    private bool _manualRun;
    private AudioApp? _runningApp;

    /// <summary>Bắt đầu nghe một app (nút Bắt đầu, hoặc chế độ tự động). Trả true nếu chạy được.</summary>
    private async Task<bool> StartForAppAsync(AudioApp app, bool auto)
    {
        var item = new AppListItem(app, null);
        UpdateButtons(busy: true);
        bool ok = false;
        try
        {
            await EnsureEnginesAsync();

            string video = VideoTitle(item.App);
            _memory = SubtitleMemory.Open(video);
            _sessionMemoryPath = _memory.FilePath;
            _videoTitle = SubtitleMemory.NormalizeVideoTitle(video);
            _pendingVideoTitle = null;
            lock (_sessionSubs) _sessionSubs.Clear();
            _sessionStartedAt = DateTime.Now;
            string? key = ApiKeyStore.Load();
            // Nhiệm vụ 04B + Việc 16 (lỗi 1): khi bật "Không bỏ câu khi chậm", khóa shop (trả phí) không bị bó ở 14 lượt/phút;
            // khóa Google miễn phí giữ 14 lượt/phút, không vứt câu sau 15 s mà gộp tối đa 6 câu khi dồn.
            bool keepSlow = _settings.KeepSlowSubtitles;
            int maxReqPerMin = keepSlow && ApiKeyStore.ActiveProvider.IsShop ? 30 : 14;
            _rateLimiter = new TranslationRateLimiter(maxInFlight: 3, maxRequestsPerWindow: maxReqPerMin);
            ITranslator? translator = CreateSessionTranslator(key is not null);
            _drafts = new DraftReuseStore();
            _shared = SharedTranslationMemory.Open();
            var queueOptions = keepSlow
                ? new TranslationQueueOptions
                {
                    MaxRequestsPerWindow = maxReqPerMin,
                    DropOnMaxWait = false,
                    BacklogMaxBatch = 6,
                    HardMaxWaitMs = 120_000,
                }
                : new TranslationQueueOptions();
            var translation = new TranslationQueue(translator, _memory, _engine.ToString(),
                options: queueOptions, rateLimiter: _rateLimiter, shared: _shared, drafts: _drafts);
            translation.TranslationReady += OnTranslation;
            translation.JobDropped += OnTranslationDropped;
            _translation = translation;
            // Việc 10b: dịch sớm (khóa shop / người dùng bật) và gộp câu cụt trước khi dịch chốt.
            _timing.Clear();
            _audioTiming.Clear();
            _lastFinalAtMs = -1;
            _generation = 0;
            _seekDetector.Reset();
            // GPT review: chế độ chỉ-dịch-trên-máy → KHÔNG tạo EarlyTranslator (nó gọi API).
            if (translator is not null && EarlyEnabled && !_settings.OfflineOnly)
            {
                _early = new EarlyTranslator(CreateTranslator(), _memory, _rateLimiter, _drafts) { Generation = _generation };
                _early.DraftReady += OnDraft;
            }
            _joiner = _settings.MergeShortFragments
                ? new FragmentJoiner(minLatinWords: 5, minCjkChars: 8, maxHoldMs: 2800)
                : new FragmentJoiner();
            _joinTimer = new System.Threading.Timer(_ => OnJoinTick(), null, 250, 250);

            var capture = new ProcessLoopbackCapture(item.App.ProcessId);
            var vadPreset = VadSensitivityPresets.Find(_settings.VadSensitivity);
            var options = PipelineOptions.Recommended(PipelineOptions.PartialTextFor(_engine, _usingGpu)) with
            {
                Segmenter = vadPreset.ToSegmenterOptions(),
            };
            if (keepSlow) options = options with { MaxStaleMs = 120_000 };
            ErrorLog.WriteInfo("vad-cau-hinh",
                $"preset={vadPreset.Id} start={vadPreset.StartThreshold:0.00} end={vadPreset.EndThreshold:0.000} " +
                $"minSilence={vadPreset.MinSilenceMs}ms minSpeech={vadPreset.MinSpeechMs}ms pad={vadPreset.PadMs}ms " +
                $"ghepCauVun={_settings.MergeShortFragments}");
            var pipeline = new TranscriptionPipeline(capture, _vad!, _transcriber!, options);
            _shownFinalIndex = -1;
            _reportedAudioDrops = 0;
            Interlocked.Exchange(ref _lastSpeechTicks, DateTime.UtcNow.Ticks);
            _silenceTimer ??= CreateSilenceTimer();
            _silenceTimer.Start();
            _logger = new LatencyLogger(AppPaths.Logs,
                $"{item.App.Name} (PID {item.App.ProcessId}), ngôn ngữ {_settings.Language}, " +
                $"{EngineLabel()}, chữ hiện dần {(options.PartialIntervalMs > 0 ? "bật" : "tắt")}, " +
                $"dịch {(translator is null ? "tắt (chưa có khóa)" : $"Gemini qua {ApiKeyStore.ActiveProvider.DisplayName}, model " + _settings.TranslationModelChoice)}, " +
                $"gộp tối đa {(keepSlow ? queueOptions.BacklogMaxBatch : queueOptions.MaxBatch)} câu / lần, ≤ {maxReqPerMin} lần / phút, " +
                $"không bỏ câu sớm {(keepSlow ? "bật (trần 120s)" : "tắt (30/11: 15s/20s)")}");
            pipeline.TranscriptReady += OnTranscript;
            // Việc 13: xem lại video → đi theo kịch bản đã lưu.
            StartScript(_memory, pipeline);
            pipeline.SegmentDropped += OnSegmentDropped;
            pipeline.Faulted += OnPipelineFaulted;
            // Giai đoạn 1 (30/11): nguồn âm thanh treo đã được pipeline tự re-arm — ghi log
            // và bỏ mẩu câu cụt đang giữ (âm thanh trước/sau chỗ treo không liền mạch).
            pipeline.AudioStalled += (_, _) =>
            {
                ErrorLog.WriteInfo("audio treo", "Watchdog: không có mẫu âm thanh >1,5 s — đã re-arm nguồn bắt.");
                _joiner?.Discard();
            };

            EnsureSubtitleWindows();
            _subtitle!.ResetText();
            _subtitle.TranslationEnabled = translator is not null || _memory.HasTranslations;
            _subtitle.Mode = _settings.SubtitleMode;
            _toolbar!.SetMode(_settings.SubtitleMode);
            _vietnameseGate.Reset();
            // Việc 11 phần C: phụ đề bám theo cửa sổ của app đang phát.
            int rootPid = item.App.ProcessId;
            string exeKey = ExeKey(item.App);
            var tracker = new VideoWindowTracker(rootPid, exeKey);
            _subtitle.StartFollowing(() => tracker.Current(), k => _settings.Placements.TryGetValue(k, out var p) ? p : null);
            // Tự động: chỉ hiện phụ đề khi đã nghe ra lời nói. Tự chọn app: hiện ngay như cũ.
            _subtitle.SetWanted(!auto);

            await Task.Run(pipeline.Start);
            _pipeline = pipeline;
            _runningApp = item.App;
            if (_settings.FastSeekReset)
            {
                _smtcWatcher ??= new SmtcSeekWatcher();
                StartSeekTimer();
            }
            ok = true;

            StatusText.Text = (auto ? "Tự động: " : "") + $"Đang nghe {item.App.Name}. Phụ đề lưu theo video: \"{video}\"" +
                (_memory.Count > 0 ? $" (đã có {_memory.Count} câu từ lần trước)." : ".") +
                (_memory.ReadOnly ? " (Lưu ý: một Subio khác đang giữ file phụ đề của video này, lượt này không lưu thêm câu mới.)" : "") +
                (_subtitle.HotkeyRegistered ? "" : " (Lưu ý: Ctrl+Alt+L đang bị app khác dùng, chưa kéo được phụ đề.)") +
                (_subtitle.ModeHotkeyRegistered ? "" : " (Lưu ý: Ctrl+Alt+M đang bị app khác dùng; đổi kiểu phụ đề bằng nút trên thanh phụ đề.)");
            LatencyText.Text = $"Log độ trễ: {_logger.FilePath}";

            // Yêu cầu founder: bấm Bắt đầu thì cửa sổ chính tự thu nhỏ, chỉ còn thanh phụ đề.
            // Việc 11: tự động bắt đầu thì cũng thu nhỏ (cửa sổ chính không che video), trừ khi khách đang gõ khóa.
            if (!auto || !KeyBox.IsKeyboardFocusWithin) WindowState = WindowState.Minimized;
            MaybeShowBrowserHint(item.App);
        }
        catch (Exception ex)
        {
            ErrorLog.Write("bat dau", ex);
            StatusText.Text = $"Không bắt đầu được: {UserErrors.Explain(ex)}";
            _logger?.Dispose();
            _logger = null;
            await DisposeTranslationAsync();
            _subtitle?.StopFollowing();
            _subtitle?.SetWanted(false);
        }
        UpdateButtons();
        return ok;
    }

    /// <summary>Tên exe chữ thường không đuôi (để nhớ vị trí phụ đề theo app).</summary>
    private static string ExeKey(AudioApp app) =>
        System.IO.Path.GetFileNameWithoutExtension(app.ExePath ?? app.Name).ToLowerInvariant();

    private static readonly HashSet<string> Browsers = new(StringComparer.OrdinalIgnoreCase)
        { "chrome", "msedge", "firefox", "browser", "coccoc", "opera", "brave", "vivaldi" };

    public const string BrowserHintText =
        "Xem YouTube: phụ đề lệch khung video? Bấm Ctrl+Alt+L, kéo phụ đề vào khung video rồi bấm Ctrl+Alt+L lần nữa – Subio sẽ nhớ. Hoặc xem toàn màn hình (phím F) cho vừa nhất.";

    /// <summary>Việc 11 mục 14: lần đầu chạy với trình duyệt, nhắc cách chỉnh vị trí (1 lần, ~10 giây).</summary>
    private void MaybeShowBrowserHint(AudioApp app)
    {
        if (_settings.BrowserHintShown || !Browsers.Contains(ExeKey(app))) return;
        _settings.BrowserHintShown = true;
        _settings.Save();
        _subtitle?.ShowNotice(BrowserHintText, TimeSpan.FromSeconds(10));
    }

    /// <summary>
    /// Tên "video" để ghi nhớ phụ đề: tên app + tiêu đề cửa sổ (tab trình duyệt / tên phim trong VLC).
    /// Founder 30/11: ưu tiên tiêu đề của ĐÚNG cửa sổ phụ đề đang bám (Media Player có MainWindowTitle rỗng
    /// nên trước đây mọi video dùng chung một bộ nhớ và không nhận ra khi đổi video).
    /// </summary>
    private string VideoTitle(AudioApp app)
    {
        string title = "";
        try
        {
            if (_subtitle?.FollowedWindowHandle is { } h && h != IntPtr.Zero
                && AppWindows.IsVisible(h))
                title = AppWindows.Title(h);
        }
        catch (Exception) { }
        if (string.IsNullOrWhiteSpace(title))
        {
            try { title = Process.GetProcessById(app.ProcessId).MainWindowTitle; } catch (Exception) { }
        }
        if (string.IsNullOrWhiteSpace(title))
        {
            try { if (AppWindows.FindMain(app.ProcessId) is { } w) title = AppWindows.Title(w.Handle); } catch (Exception) { }
        }
        return string.IsNullOrWhiteSpace(title) ? app.Name : $"{app.Name} | {title.Trim()}";
    }

    private void EnsureSubtitleWindows()
    {
        if (_subtitle is not null) return;
        _subtitle = new SubtitleWindow { AggressiveFullscreenTopmost = _settings.AggressiveFullscreenTopmost };
        // Bản hoàn chỉnh: tạo cửa sổ (chưa hiện) để đăng ký Ctrl+Alt+L / M ngay. Trước đây chế độ tự động chưa hiện phụ đề
        // nên chưa đăng ký, và dòng trạng thái báo nhầm "Ctrl+Alt+L đang bị app khác dùng".
        new System.Windows.Interop.WindowInteropHelper(_subtitle).EnsureHandle();
        _subtitle.ModeCycleRequested += (_, _) => SetMode(SubtitleModes.Next(_settings.SubtitleMode), save: true);
        _subtitle.PlacementChanged += OnSubtitlePlacementChanged;
        ApplyLookToSubtitle();
        _toolbar = new SubtitleToolbar(_subtitle);
        _toolbar.ModeClicked += (_, _) => SetMode(SubtitleModes.Next(_settings.SubtitleMode), save: true);
    }

    private void ShowMainWindow()
    {
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Show();
        Activate();
    }

    private async Task EnsureEnginesAsync()
    {
        var downloader = new ModelDownloader(Http, AppPaths.Models);

        if (_vad is null)
        {
            string path = await downloader.EnsureAsync(ModelCatalog.SileroVad, Progress(ModelCatalog.SileroVad), CancellationToken.None);
            _vad = new SileroVad(path);
        }

        string language = _settings.Language;
        var script = _settings.ChineseScript;
        var wanted = AsrEngineChooser.Choose(language, script);
        string key = $"{wanted}-{language}-{(language == "zh" ? script : "")}";
        if (_transcriber is not null && _transcriberKey == key) return;

        (_transcriber as IDisposable)?.Dispose();
        _transcriber = null;
        _transcriberKey = null;
        string? note = null;

        if (wanted == AsrEngine.SenseVoice)
        {
            StatusText.Text = "Đang kiểm tra model SenseVoice…";
            (string Model, string Tokens)? files = null;
            try
            {
                files = await SenseVoiceModel.EnsureAsync(Http, Progress(SenseVoiceModel.Model, SenseVoiceModel.Model.ExpectedBytes + SenseVoiceModel.Tokens.ExpectedBytes), CancellationToken.None);
            }
            catch (HttpRequestException ex)
            {
                ErrorLog.Write("tai SenseVoice", ex);
                note = "Không tải được model SenseVoice (mất mạng hoặc máy chủ lỗi). Đang dùng Whisper; lần Bắt đầu sau app sẽ thử tải lại.";
            }
            catch (TaskCanceledException)
            {
                note = "Tải model SenseVoice quá lâu (mạng chậm). Đang dùng Whisper; lần Bắt đầu sau app sẽ thử tải lại.";
            }
            catch (System.IO.InvalidDataException ex)
            {
                note = $"{ex.Message} Đang dùng Whisper.";
            }
            if (files is { } f)
            {
                try
                {
                    StatusText.Text = "Đang nạp model SenseVoice…";
                    _transcriber = await Task.Run(() => new SenseVoiceTranscriber(f.Model, f.Tokens, language, ChineseConverterFor(language, script)));
                    _engine = AsrEngine.SenseVoice;
                    _usingGpu = false;
                }
                catch (Exception ex)
                {
                    ErrorLog.Write("nap SenseVoice", ex);
                    note = $"SenseVoice lỗi khi nạp ({UserErrors.Explain(ex)}). Đang dùng Whisper.";
                }
            }
        }

        if (_transcriber is null)
        {
            string path = await downloader.EnsureAsync(ModelCatalog.WhisperBase, Progress(ModelCatalog.WhisperBase), CancellationToken.None);
            StatusText.Text = "Đang nạp model Whisper…";
            var decode = RecognitionSettings.DecodeOptions(language, script);
            _transcriber = await Task.Run(() => new WhisperTranscriber(path, language, decode));
            _engine = AsrEngine.Whisper;
            _usingGpu = WhisperRuntime.IsGpuLoaded();
        }

        _transcriberKey = key;
        bool partial = PipelineOptions.PartialTextFor(_engine, _usingGpu);
        BackendText.Text = $"Model nghe: {EngineLabel()}. Chữ hiện dần: {(partial ? "bật (chữ tạm màu nhạt)" : "tắt")}."
            + (note is null ? "" : $"\n{note}");
    }

    private string EngineLabel() => _engine switch
    {
        AsrEngine.SenseVoice => "SenseVoice-Small (CPU)",
        _ => _usingGpu ? "Whisper base (card đồ họa, Vulkan)" : "Whisper base (CPU)",
    };

    private IProgress<double> Progress(ModelInfo model, long? totalBytes = null)
    {
        int lastPercent = -1;
        long bytes = totalBytes ?? model.ExpectedBytes;
        return new Progress<double>(p =>
        {
            int percent = (int)(p * 100);
            if (percent == lastPercent) return;
            lastPercent = percent;
            StatusText.Text = $"Đang tải {model.DisplayName} (chỉ lần đầu, {bytes / 1_000_000.0:F0} MB): {percent}%";
        });
    }

    /// <summary>Tiếng Trung phồn thể: SenseVoice ra chữ giản thể, đổi sang phồn thể kiểu Đài Loan bằng OpenCC.</summary>
    private static Func<string, string>? ChineseConverterFor(string language, ChineseScript script) =>
        language == "zh" && script == ChineseScript.Traditional ? ChineseConverter.ToTraditional : null;

    private void OnTranscript(object? sender, TranscriptEventArgs e)
    {
        if (_settings.FastSeekReset && _pipeline is { } p && e.Generation != p.AudioGeneration) return;
        Interlocked.Exchange(ref _lastSpeechTicks, DateTime.UtcNow.Ticks);
        Dispatcher.BeginInvoke(() =>
        {
            if (e.IsPartial)
            {
                // Chữ tạm của đoạn đã chốt rồi thì bỏ (đến muộn).
                if (e.SegmentIndex > _shownFinalIndex) _subtitle?.ShowPartial(e.SegmentIndex, e.Text);
                return;
            }

            _shownFinalIndex = Math.Max(_shownFinalIndex, e.SegmentIndex);
            _subtitle?.ShowFinal(e.SegmentIndex, e.Text);
            if (string.IsNullOrWhiteSpace(e.Text)) return; // đoạn toàn chữ bịa đã lọc: không ghi độ trễ

            // Ưu tiên Loaded chạy sau bước vẽ (Render) nên lúc này chữ đã lên màn hình.
            Dispatcher.BeginInvoke(() =>
            {
                double latency = LatencyStats.ElapsedMs(e.SegmentEndTimestamp, Stopwatch.GetTimestamp());
                if (_logger is null) return;
                _logger.Record(latency, e.AsrMs, e.SegmentDurationMs, e.Language, e.Text);
                LatencyText.Text = $"Đoạn vừa rồi: {latency:F0} ms. {_logger.Summary()}\n{_logger.TranslationSummary()}\nLog: {_logger.FilePath}";
            }, DispatcherPriority.Loaded);
        });

        // Gửi dịch ngay trên luồng nhận dạng (không chờ vẽ), theo đúng thứ tự câu. Gọi sau BeginInvoke ở trên
        // để bản dịch (kể cả lấy từ bộ nhớ, rất nhanh) không bao giờ tới cửa sổ phụ đề trước chữ gốc.
        if (e.IsPartial)
        {
            if (ScriptPartial(e.SegmentIndex, e.Text)) return; // đang đi theo kịch bản: câu đã đoán đúng, khỏi dịch sớm
            if (!_vietnameseGate.IsVietnameseVideo) _early?.OnPartial(e.SegmentIndex, e.Text, e.SegmentDurationMs, _settings.Language);
            return;
        }
        if (string.IsNullOrWhiteSpace(e.Text)) return;
        // Founder 30/11 (tua phim): khoảng lặng dài giữa hai câu chốt thường là dấu hiệu vừa tua —
        // mẩu câu cụt đang giữ thuộc vị trí cũ, bỏ để không ghép nhầm vào câu ở vị trí mới.
        double finalNowMs = NowMs();
        if (_lastFinalAtMs >= 0 && finalNowMs - _lastFinalAtMs > ResyncGapMs) _joiner?.Discard();
        _lastFinalAtMs = finalNowMs;
        Dispatcher.BeginInvoke(() => OnSpeechHeard());
        // Việc 11 mục 9 + Việc 16 (lỗi 2): video tiếng Việt → không gọi API dịch.
        // Khi bật Cổng tiếng Việt thông minh: người dùng đã chọn sẵn ngôn ngữ nguồn (ja/zh/ko/en/es) thì KHÔNG khóa cổng;
        // ở chế độ Tự động, truyền thêm mã ngôn ngữ từ máy nghe để không khóa nhầm tiếng Nhật/Trung/Hàn và tự mở lại sau 45 s.
        bool skipViGate = _settings.SmartVietnameseGate && _settings.Language != VideoLanguage.Auto;
        string? detectedLang = e.Language ?? (_settings.Language == VideoLanguage.Auto ? null : _settings.Language);
        if (!skipViGate && _vietnameseGate.Add(e.Text, detectedLang))
        {
            _early?.OnFinal(e.SegmentIndex, e.Text);
            Dispatcher.BeginInvoke(() => _subtitle?.ShowTranslation(e.SegmentIndex, e.Text), DispatcherPriority.Background);
            return;
        }
        lock (_timing) _timing[e.SegmentIndex] = (e.SegmentEndTimestamp, _timing.TryGetValue(e.SegmentIndex, out var t0) ? t0.FirstVi : 0);
        if (e.AudioStartMs is { } a0 && e.AudioEndMs is { } a1)
            lock (_audioTiming) _audioTiming[e.SegmentIndex] = (a0, a1);
        _early?.OnFinal(e.SegmentIndex, e.Text);
        // Việc 13: câu có trong kịch bản của video → hiện bản đã lưu, không gọi API.
        if (ScriptFinal(e.SegmentIndex, e.Text)) return;
        if (_joiner is not { } joiner) return;
        foreach (var job in joiner.Add(e.SegmentIndex, e.Text, NowMs())) SendForTranslation(job);
    }

    // ---- Việc 10b: dịch sớm, gộp câu cụt, đo thời gian tiếng Việt hiện ----

    private EarlyTranslator? _early;
    private FragmentJoiner? _joiner;
    /// <summary>Mốc câu chốt gần nhất (ms, <see cref="NowMs"/>) — phát hiện khoảng lặng dài = có thể vừa tua phim.</summary>
    private double _lastFinalAtMs = -1;
    /// <summary>Hai câu chốt cách nhau quá mức này → coi như đã tua / đổi đoạn, reset phần trạng thái nhỏ.</summary>
    private const double ResyncGapMs = 10_000;
    private TranslationRateLimiter? _rateLimiter;
    private DraftReuseStore? _drafts;
    private SharedTranslationMemory? _shared;
    private System.Threading.Timer? _joinTimer;
    private readonly object _enqueueLock = new();
    /// <summary>Theo câu: lúc hết đoạn tiếng (Stopwatch) và lúc tiếng Việt hiện lần đầu (0 = chưa).</summary>
    private readonly Dictionary<int, (long SegmentEnd, long FirstVi)> _timing = new();

    /// <summary>Theo đoạn: mốc bắt đầu/kết thúc trên đồng hồ âm thanh (ms), để ghi vào bộ nhớ phụ đề (04B).</summary>
    private readonly Dictionary<int, (double Start, double End)> _audioTiming = new();

    /// <summary>04B: các câu đã có bản dịch trong phiên này (kèm mốc âm thanh) — xuất SRT/VTT khi dừng.</summary>
    private readonly List<TimedSubtitle> _sessionSubs = new();
    /// <summary>Lúc bắt đầu phiên nghe hiện tại — gắn vào tên file SRT/VTT để không ghi đè phiên trước.</summary>
    private DateTime _sessionStartedAt;
    private string? _sessionMemoryPath;
    /// <summary>04B/GPT-6: server dịch cục bộ của phiên (process python) — dừng cùng phiên nghe.</summary>
    private LocalTranslator? _localTranslator;

    /// <summary>04B: tiêu đề video (đã chuẩn hóa) đang nghe; đổi tiêu đề ổn định 2 nhịp = video mới trong cùng app.</summary>
    private string? _videoTitle;
    private string? _pendingVideoTitle;

    // Việc 16 (lỗi 3): phần tối thiểu của HandleSeek + phát hiện tua SMTC có kiểm LastUpdatedUtc (tránh tua giả).
    private int _generation;
    private readonly SeekDetector _seekDetector = new();
    private SmtcSeekWatcher? _smtcWatcher;
    private DispatcherTimer? _seekTimer;

    private static double NowMs() => Stopwatch.GetTimestamp() * 1000.0 / Stopwatch.Frequency;

    private void StartSeekTimer()
    {
        _seekTimer?.Stop();
        _seekTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
        _seekTimer.Tick += async (_, _) => await PollSeekAsync();
        _seekTimer.Start();
    }

    private async Task PollSeekAsync()
    {
        if (!_settings.FastSeekReset || _smtcWatcher is null || _pipeline is null) return;
        string? hint = _runningApp is { } a ? ExeKey(a) : null;
        var sample = await _smtcWatcher.TryReadAsync(hint);
        if (sample is not { } s) return;
        if (_seekDetector.Observe(s.SessionKey, s.PositionMs, s.LastUpdatedUtc, s.Playing) is { } reason)
            HandleSeek(reason);
    }

    /// <summary>
    /// Việc 16 (lỗi 3): xóa sạch hàng đợi âm thanh/ASR/dịch và ngữ cảnh cũ ngay khi tua hoặc đổi video.
    /// Không dừng capture, không nạp lại model.
    /// </summary>
    private void HandleSeek(string why)
    {
        int newGen = _pipeline?.RequestAudioReset() ?? (_generation + 1);
        _generation = newGen;
        _early?.Reset(newGen);
        _joiner?.Discard();
        _translation?.ResetForSeek(newGen);
        _lastFinalAtMs = -1;
        _shownFinalIndex = -1;
        lock (_timing) _timing.Clear();
        lock (_audioTiming) _audioTiming.Clear();
        _subtitle?.ResetText();
        lock (_scriptLock)
        {
            _speechStart.Clear();
            _guessShownAt.Clear();
            if (_memory is not null)
                _script = _settings.ScriptFollow ? new ScriptFollower(_memory.Script()) : null;
        }
        ErrorLog.WriteInfo("tua-phim", $"{why} — đã xóa hàng đợi & ngữ cảnh cũ ngay (gen={newGen}, không nạp lại model).");
    }

    /// <summary>
    /// Việc 16 (lỗi 3): đổi video trong cùng app — xóa hàng đợi & chuyển sang bộ nhớ video mới ngay tại chỗ,
    /// KHÔNG dừng pipeline và KHÔNG nạp lại model nghe.
    /// </summary>
    private void SwitchVideoInPlace(string rawVideoTitle, string normalizedTitle)
    {
        _videoTitle = normalizedTitle;
        var oldMem = _memory;
        var newMem = SubtitleMemory.Open(rawVideoTitle);
        _memory = newMem;
        _sessionMemoryPath = newMem.FilePath;
        _translation?.SetMemory(newMem);
        _early?.SetMemory(newMem);
        _vietnameseGate.Reset();
        _seekDetector.Reset();
        HandleSeek($"đổi video → \"{normalizedTitle}\"");
        oldMem?.Dispose();
        StatusText.Text = $"Đổi video: \"{normalizedTitle}\" (đã xóa hàng đợi cũ, giữ nguyên model nghe).";
    }

    private void OnJoinTick()
    {
        if (_joiner?.Tick(NowMs()) is { } job) SendForTranslation(job);
    }

    private void SendForTranslation(FragmentJoiner.Job job)
    {
        if (job.MergedIndices.Count > 0)
            Dispatcher.BeginInvoke(() =>
            {
                foreach (int i in job.MergedIndices) _subtitle?.MarkMerged(i);
                _subtitle?.ShowJoinedOriginal(job.Index, job.Text);
            });
        // TranslationQueue.Enqueue chỉ an toàn trên một luồng: luồng nhận dạng và đồng hồ gộp câu dùng chung khóa này.
        // Câu gộp nhiều đoạn: lấy khoảng âm thanh từ đoạn đầu tới đoạn cuối đã gộp.
        double? audioStart = null, audioEnd = null;
        lock (_audioTiming)
        {
            var indices = job.MergedIndices.Append(job.Index).ToList();
            var hits = indices.Where(_audioTiming.ContainsKey).Select(i => _audioTiming[i]).ToList();
            foreach (int i in indices) _audioTiming.Remove(i);
            if (hits.Count > 0)
            {
                audioStart = hits.Min(h => h.Start);
                audioEnd = hits.Max(h => h.End);
            }
        }
        lock (_enqueueLock) _translation?.Enqueue(job.Index, job.Text, _settings.Language, audioStart, audioEnd, _generation);
    }

    private void NoteFirstVietnamese(int index)
    {
        lock (_timing)
        {
            var t = _timing.TryGetValue(index, out var v) ? v : (0, 0);
            if (t.Item2 == 0) _timing[index] = (t.Item1, Stopwatch.GetTimestamp());
        }
    }

    private void OnDraft(object? sender, DraftEventArgs e)
    {
        if (_settings.FastSeekReset && e.Generation != _generation) return;
        Dispatcher.BeginInvoke(() =>
        {
            if (_subtitle is null) return;
            _subtitle.ShowDraft(e.SegmentIndex, e.Vietnamese);
            NoteFirstVietnamese(e.SegmentIndex);
            var api = e.Api;
            _logger?.RecordDraft(api?.ElapsedMs, api?.InputTokens ?? 0, (api?.OutputTokens ?? 0) + (api?.ThoughtTokens ?? 0),
                api?.CostUsd ?? 0m, api?.Model, e.Vietnamese);
        });
    }

    /// <summary>Ghi dòng "hien": từ lúc dứt câu tới lúc tiếng Việt hiện lần đầu / bản chốt hiện.</summary>
    private void RecordShown(int index, bool fromMemory)
    {
        long now = Stopwatch.GetTimestamp();
        (long End, long First) t;
        lock (_timing)
        {
            if (!_timing.TryGetValue(index, out var v) || v.SegmentEnd == 0) return;
            t = v;
            _timing.Remove(index);
            foreach (int old in _timing.Keys.Where(k => k < index - 20).ToList()) _timing.Remove(old);
        }
        double first = LatencyStats.ElapsedMs(t.End, t.First != 0 ? t.First : now);
        double final = LatencyStats.ElapsedMs(t.End, now);
        _logger?.RecordShown(index, first, final, fromMemory);
    }

    private void OnTranslation(object? sender, TranslationEventArgs e)
    {
        if (_settings.FastSeekReset && e.Generation != _generation) return;
        Dispatcher.BeginInvoke(() =>
        {
            _subtitle?.ShowTranslation(e.SegmentIndex, e.Vietnamese);
            if (e.Vietnamese is not null) ScriptTranslated(e.SegmentIndex, e.Vietnamese, e.FromMemory);
            if (e.Vietnamese is not null) RecordShown(e.SegmentIndex, e.FromMemory);
            // 04B: gom câu đã dịch của phiên để xuất SRT/VTT khi dừng (chỉ câu có mốc âm thanh).
            if (e.Vietnamese is not null && e.AudioStartMs is { } subStart && e.AudioEndMs is { } subEnd)
                lock (_sessionSubs) _sessionSubs.Add(new TimedSubtitle(subStart, subEnd, e.Original, e.Vietnamese));
            if (e.Vietnamese is null && e.Error is null) return; // không có khóa và câu chưa có trong bộ nhớ: không ghi log
            var api = e.Api;
            // GPT review: bản dịch model trên máy đếm nguồn "may" riêng, không gộp vào "api".
            _logger?.RecordTranslation(e.TotalMs, api?.ElapsedMs, api?.InputTokens ?? 0, (api?.OutputTokens ?? 0) + (api?.ThoughtTokens ?? 0),
                api?.CostUsd ?? 0m, e.FromMemory, api?.Model, e.Error, e.Vietnamese, e.FromLocal ? "may" : e.Via);
            if (e.Error is not null) StatusText.Text = $"Dịch lỗi (vẫn hiện chữ gốc): {e.Error}";
            if (e.KeyProblem)
            {
                // Việc 08: lỗi do khóa → hiện nút gợi ý shop ngay dưới ô khóa (thấy khi mở lại cửa sổ chính bằng "Mở Subio").
                SetKeyStatus(e.Error ?? "Khóa đang lỗi.", ErrorBrush);
                ShowBuyButton(true);
            }
            if (!e.FromMemory && e.Vietnamese is not null) NoteTranslationDelay(e.TotalMs);
        });
    }

    // Việc 07, mục 6: bản dịch về chậm (> 3 s) nhiều lần thì báo một dòng nhỏ, không làm phiền liên tục.
    public const double SlowTranslationMs = 3000;
    private const int SlowWindow = 5, SlowNeeded = 3;
    private static readonly TimeSpan SlowNoticeEvery = TimeSpan.FromMinutes(3);
    public const string SlowNoticeText = "Khóa miễn phí của Google đang đông, bản dịch có thể chậm vài giây.";
    private readonly Queue<double> _recentTranslationMs = new();
    private DateTime _lastSlowNotice = DateTime.MinValue;

    private void NoteTranslationDelay(double totalMs)
    {
        _recentTranslationMs.Enqueue(totalMs);
        while (_recentTranslationMs.Count > SlowWindow) _recentTranslationMs.Dequeue();
        if (_recentTranslationMs.Count(ms => ms > SlowTranslationMs) < SlowNeeded) return;
        if (DateTime.UtcNow - _lastSlowNotice < SlowNoticeEvery) return;
        _lastSlowNotice = DateTime.UtcNow;
        // Việc 10: khóa shop thì không nói "khóa miễn phí của Google" (founder thấy câu này khi dùng ShopAIKey).
        var provider = ApiKeyStore.ActiveProvider;
        string text = provider.IsShop ? $"Máy chủ của {provider.DisplayName} đang chậm, bản dịch có thể chậm vài giây." : SlowNoticeText;
        _subtitle?.ShowNotice(text, TimeSpan.FromSeconds(8));
        StatusText.Text = text;
    }

    /// <summary>Pipeline bỏ một đoạn vì chờ ASR quá cũ: ghi log cả latency lẫn loi-*.log, không nuốt im lặng.</summary>
    private void OnSegmentDropped(object? sender, SegmentDroppedEventArgs e)
    {
        _logger?.RecordDroppedSegment(e.SegmentIndex, e.LagMs);
        ErrorLog.WriteInfo("bo-cau-asr", $"Bỏ đoạn ASR #{e.SegmentIndex} vì trễ {e.LagMs / 1000:F1} s so với âm thanh.");
        Dispatcher.BeginInvoke(() =>
            LatencyText.Text = $"Quá tải: bỏ 1 đoạn đã trễ {e.LagMs / 1000:F0} s so với âm thanh. {_logger?.Summary()}\nLog: {_logger?.FilePath}");
    }

    /// <summary>Việc 16 (lỗi 1): ghi log rõ ràng vào loi-*.log nếu hàng dịch buộc phải bỏ câu.</summary>
    private void OnTranslationDropped(object? sender, TranslationDroppedEventArgs e)
    {
        ErrorLog.WriteInfo("bo-cau-dich", $"Bỏ câu dịch #{e.SegmentIndex} sau khi chờ {e.WaitMs / 1000:F1} s: {e.Reason}");
    }

    /// <summary>04B/06: im lặng lâu → xóa phụ đề câu cũ (trước đây chữ cuối đứng im vô hạn khi pause/ngừng nói).</summary>
    public static readonly TimeSpan SilenceClearAfter = TimeSpan.FromSeconds(15);
    private long _lastSpeechTicks;
    private int _reportedAudioDrops;
    private DispatcherTimer? _silenceTimer;

    private DispatcherTimer CreateSilenceTimer()
    {
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        t.Tick += (_, _) =>
        {
            if (_pipeline is null) { t.Stop(); _subtitle?.SetLagStatus(null); return; }
            // GPT review 04B: báo rõ khi VAD không kịp → mẫu âm thanh bị ném (trước đây mất im lặng).
            int drops = _pipeline.DroppedAudioChunks;
            if (drops > _reportedAudioDrops)
            {
                int delta = drops - _reportedAudioDrops;
                _reportedAudioDrops = drops;
                _logger?.RecordDroppedAudio(delta);
                ErrorLog.WriteInfo("bo-am-thanh", $"Quá tải VAD: mất {delta} khối âm thanh (tổng {drops}).");
                StatusText.Text = $"Quá tải: mất {delta} khối âm thanh ({drops} tổng). Phụ đề có thể hụt vài từ.";
            }
            // Việc 16 (lỗi 1): báo "Đang chậm N giây" khi hàng dịch bị dồn ≥ 5 giây, tự tắt khi đuổi kịp.
            double lagMs = _translation?.CurrentLagMs ?? 0;
            if (_settings.KeepSlowSubtitles && lagMs >= 5_000)
            {
                int lagSec = Math.Max(1, (int)Math.Round(lagMs / 1000.0));
                _subtitle?.SetLagStatus(lagSec);
                StatusText.Text = $"Đang chậm {lagSec} giây (còn {_translation?.PendingCount ?? 0} câu chờ dịch, đang gộp câu để đuổi kịp)…";
            }
            else
            {
                _subtitle?.SetLagStatus(null);
            }
            if ((_translation?.PendingCount ?? 0) > 0) return; // còn câu đang chờ dịch thì không xóa sớm
            if (DateTime.UtcNow.Ticks - Interlocked.Read(ref _lastSpeechTicks) < SilenceClearAfter.Ticks) return;
            _subtitle?.ResetText(); // xóa chữ cũ; người nói lại thì phụ đề mới hiện như thường
        };
        return t;
    }

    /// <summary>04B/06: số lần tự thử lại pipeline sau lỗi (chế độ tự động), tối đa 2 lần mỗi phiên.</summary>
    private int _pipelineFaultRetries;

    private void OnPipelineFaulted(object? sender, Exception ex)
    {
        Dispatcher.BeginInvoke(async () =>
        {
            ErrorLog.Write("dang nghe", ex);
            var app = _runningApp;
            // Chế độ tự động: pipeline chết giữa chừng thì tự nghe lại (tối đa 2 lần), không bắt founder
            // bấm Dừng/Bắt đầu. Chế độ tay: giữ hành vi cũ — dừng và báo lỗi rõ ràng.
            if (_settings.AutoMode && !_manualRun && app is not null && _pipelineFaultRetries < 2)
            {
                _pipelineFaultRetries++;
                await StopAsync();
                await Task.Delay(1500);
                if (!_closing && _settings.AutoMode && !_manualRun)
                {
                    StatusText.Text = $"Nghe bị gián đoạn, tự thử lại ({_pipelineFaultRetries}/2)…";
                    await StartForAppAsync(app, auto: true);
                }
                return;
            }
            ShowMainWindow();
            await StopAsync();
            StatusText.Text = $"Lỗi khi đang nghe: {UserErrors.Explain(ex)}";
        });
    }

    private async void OnStop(object sender, RoutedEventArgs e)
    {
        // Việc 11: khách tự bấm Dừng → chế độ tự động không bắt lại app này ngay, chờ app đó im tiếng đã.
        if (_runningApp is { } app) _autoSuppressedPid = app.ProcessId;
        _follower.Reset();
        await StopAsync();
    }

    private async Task StopAsync()
    {
        var pipeline = _pipeline;
        if (pipeline is null) return;
        _pipeline = null;
        _runningApp = null;
        _manualRun = false;
        pipeline.SpeechStarted -= OnSpeechStarted;
        lock (_scriptLock) _script = null;
        _subtitle?.StopFollowing();
        UpdateButtons(busy: true);

        await pipeline.DisposeAsync();
        pipeline.TranscriptReady -= OnTranscript;
        pipeline.SegmentDropped -= OnSegmentDropped;
        pipeline.Faulted -= OnPipelineFaulted;
        await DisposeTranslationAsync();

        if (_logger is not null)
        {
            string summary = _logger.Summary();
            string translation = _logger.TranslationSummary();
            string path = _logger.FilePath;
            _logger.Dispose();
            _logger = null;
            LatencyText.Text = $"{summary}\n{translation}\nLog: {path}";
        }
        ExportSessionSubtitles();
        _subtitle?.SetWanted(false);
        if (!_closing) StatusText.Text = _settings.AutoMode ? AutoWaitingText : "Đã dừng.";
        UpdateButtons();
    }

    /// <summary>
    /// 04B: xuất phụ đề phiên này ra .srt + .vtt cạnh file bộ nhớ. Mốc thời gian là đồng hồ âm thanh
    /// (không phải playhead video) — chỉ đồng bộ khi video phát liên tục 1×; xem lại / tua sẽ lệch.
    /// </summary>
    private void ExportSessionSubtitles()
    {
        if (_sessionMemoryPath is null) return;
        List<TimedSubtitle> subs;
        lock (_sessionSubs) subs = _sessionSubs.ToList();
        if (subs.Count(s => s.Translation.Length > 0 && s.EndMs > s.StartMs) < 2) return;
        try
        {
            // GPT review 04B: mỗi phiên một file SRT/VTT riêng (đóng dấu giờ bắt đầu) — phiên xem
            // một phần không ghi đè bản đầy đủ của phiên trước; timeline chỉ đúng trong một phiên.
            string srt = SubtitleFileExporter.WriteBoth(_sessionMemoryPath, subs, _sessionStartedAt.ToString("yyyyMMdd-HHmmss"));
            if (_logger is null && LatencyText is not null)
                LatencyText.Text += $"\nPhụ đề phiên này: {srt}";
        }
        catch (Exception ex)
        {
            ErrorLog.Write("xuat phu de", ex);
        }
    }

    private async Task DisposeTranslationAsync()
    {
        _seekTimer?.Stop();
        _seekTimer = null;
        _silenceTimer?.Stop();
        _localTranslator?.Dispose();
        _localTranslator = null;
        _joinTimer?.Dispose();
        _joinTimer = null;
        if (_joiner?.FlushAll() is { } last) SendForTranslation(last);
        _joiner = null;
        if (_early is { } early)
        {
            _early = null;
            early.DraftReady -= OnDraft;
            early.Dispose();
        }
        if (_translation is { } t)
        {
            _translation = null;
            await t.DisposeAsync();
            t.TranslationReady -= OnTranslation;
            t.JobDropped -= OnTranslationDropped;
        }
        _memory?.Dispose();
        _memory = null;
        // Bộ giới hạn request: hàng dịch không sở hữu (mình tạo) nên không tự dispose — dispose ở đây.
        _rateLimiter?.Dispose();
        _rateLimiter = null;
        _drafts = null;
        _shared?.Dispose();
        _shared = null;
    }

    private void OnOpenLogs(object sender, RoutedEventArgs e) => OpenFolder(AppPaths.Logs);

    private void OnOpenMemory(object sender, RoutedEventArgs e) => OpenFolder(SubtitleMemory.Directory);

    private static void OpenFolder(string path)
    {
        System.IO.Directory.CreateDirectory(path);
        Process.Start(new ProcessStartInfo("explorer.exe", path) { UseShellExecute = true });
    }

    private void OnAbout(object sender, RoutedEventArgs e) => new AboutWindow { Owner = this }.ShowDialog();

    private async void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        // Founder (29/11): bấm dấu X = thoát hẳn Subio — dừng nhận dạng/dịch, ẩn toàn bộ phụ đề,
        // lưu dữ liệu phụ đề trước khi đóng (StopAsync đã xuất SRT/VTT + flush bộ nhớ).
        // Thu nhỏ (–) không đi qua đây nên vẫn chạy nền; thoát từ menu khay cũng đi cùng đường này.
        if (_pipeline is not null)
        {
            // Dừng bắt tiếng và ghi tổng kết log trước, rồi mới đóng thật.
            e.Cancel = true;
            if (_closing) return;
            _closing = true;
            await StopAsync();
            Close();
            return;
        }
        Cleanup();
    }

    private void Cleanup()
    {
        DisposeAuto();
        _toolbar?.Close();
        _subtitle?.Close();
        (_transcriber as IDisposable)?.Dispose();
        _vad?.Dispose();
    }
}
