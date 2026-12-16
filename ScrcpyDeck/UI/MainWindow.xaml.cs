using System.ComponentModel;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using ScrcpyDeck.Interop;
using ScrcpyDeck.Models;
using ScrcpyDeck.Services;
using ScrcpyDeck.UI.Controls;
using ScrcpyDeck.UI.Dialogs;
using ScrcpyDeck.UI.Windows;

namespace ScrcpyDeck.UI;

public partial class MainWindow : Window
{
    private readonly ConfigService _configService;
    private readonly ScrcpyProcessService _processService;
    private readonly Win32InteropService _win32Service;
    private readonly ScrcpyShortcutHookService _shortcutHookService;
    private readonly WirelessSetupService _wirelessService;
    private readonly TrayManager _trayManager;
    private readonly LogBufferService _logBuffer;
    private readonly DispatcherTimer _quickInlineSaveTimer;
    private bool _hasPendingQuickInlineSave;

    private const double MinVideoPanelHeight = 220;
    private const double MaxVideoPanelHeight = 1400;
    private const double DefaultVideoPanelHeight = 420;

    private const double MinLogPanelHeight = 120;
    private const double MaxLogPanelHeight = 1000;
    private const double DefaultLogPanelHeight = 220;

    private readonly List<TargetComboEntry> _targetEntries = [];
    private CancellationTokenSource? _windowAttachCts;

    private AndroidDisplayWindow? _detachedAndroidWindow;
    private DetachedLogWindow? _detachedLogWindow;
    private PreferencesWindow? _preferencesWindow;
    private WirelessSetupWindow? _wirelessSetupWindow;
    private ShortcutCustomizerWindow? _shortcutCustomizerWindow;
    private IntPtr _mainWindowHwnd;
    private IntPtr _activeVideoScrcpyHwnd;
    private IntPtr _activeSessionScrcpyHwnd;

    private bool _suppressUiEvents;
    private bool _isExplicitExit;
    private bool _trayHintShown;
    private bool _blockedCloseFooterShown;
    private ScrcpyOperationMode _runningOperationMode = ScrcpyOperationMode.NoVideo;
    private bool _runningSessionIsNoVideo = true;
    private bool _runningSessionIsInvisibleShield = true;
    private bool _runningSessionHasVideoDisplay;
    private bool _runningSessionUsesUhidMouse = true;
    private bool _runningSessionUsesUhidKeyboard = true;
    private bool _runningSessionUsesGamepad;
    private bool _runningSessionReadOnly;
    private bool _pendingLiveModeRestart;
    private bool _customHotkeyCurrentlyActive;
    private uint _registeredHotkeyMods;
    private uint _registeredHotkeyVk;

    private bool IsVideoDetached => _detachedAndroidWindow is not null;
    private bool IsLogDetached => _detachedLogWindow is not null;

    private sealed record TargetComboEntry(
        string Label,
        ConnectionTargetMode Mode,
        string SerialOrEndpoint);

    public MainWindow(
        ConfigService configService,
        ScrcpyProcessService processService,
        Win32InteropService win32Service,
        ScrcpyShortcutHookService shortcutHookService,
        WirelessSetupService wirelessService,
        TrayManager trayManager)
    {
        InitializeComponent();

        _configService = configService;
        _processService = processService;
        _win32Service = win32Service;
        _shortcutHookService = shortcutHookService;
        _wirelessService = wirelessService;
        _trayManager = trayManager;
        _logBuffer = new LogBufferService(
            LogBufferService.DefaultMaxLines,
            action => Dispatcher.BeginInvoke(DispatcherPriority.Background, action),
            FlushLogsToUi);
        _quickInlineSaveTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(350)
        };
        _quickInlineSaveTimer.Tick += (_, _) => FlushPendingQuickConfigSave();

        WireEvents();
        EmbeddedVideoHost.ClipViewportElement = MainContentScrollViewer;
        UpdateComputerIdentityHeader();
    }

    public void InitializeAndPresent()
    {
        // Ensure HWND exists immediately so RegisterHotKey works even when StartMinimizedToTray = true
        _mainWindowHwnd = new WindowInteropHelper(this).EnsureHandle();
        _win32Service.AttachWindowHandle(_mainWindowHwnd);

        _shortcutHookService.UpdateWindowHandles(_mainWindowHwnd, IntPtr.Zero, IntPtr.Zero);

        if (_configService.Current.UseBundledEngine)
        {
            if (BundledEngineService.EnsureExtracted(out var engineErr))
            {
                _processService.AppendLog("ENGINE", LocalizationManager.Tr(
                    $"Bundled scrcpy runtime {BundledEngineService.BundledVersionTag} is ready.",
                    $"Runtime internal scrcpy {BundledEngineService.BundledVersionTag} siap digunakan."));
            }
            else if (!string.IsNullOrEmpty(engineErr))
            {
                _processService.AppendLog("WARN", engineErr);
            }
        }

        SyncUiFromConfig(initialLoad: true);
        SyncGlobalHotkeyState(logChanges: true);
        SyncShortcutHookConfiguration();

        var cfg = _configService.Current;
        RefreshRuntimeIndicators();
        _ = RefreshTargetDevicesComboAsync();

        if (cfg.StartMinimizedToTray)
        {
            HideToSystemTray(showBalloon: false);
            _processService.AppendLog("INIT", LocalizationManager.Tr(
                "ScrcpyDeck launched in the System Tray (Start Minimized to Tray).",
                "ScrcpyDeck dijalankan langsung di System Tray."));
        }
        else
        {
            Show();
            Activate();
        }
    }

    private void WireEvents()
    {
        LocalizationManager.LanguageChanged += OnLanguageChangedHandler;
        _processService.LogReceived += OnProcessLogReceived;
        _processService.ConnectionStateChanged += isConnected => Dispatcher.BeginInvoke(async () =>
        {
            if (isConnected)
            {
                var cfg = _configService.Current;
                cfg.NormalizeAndSync();

                _pendingLiveModeRestart = false;
                _runningOperationMode = cfg.EffectiveOperationMode;
                _runningSessionHasVideoDisplay = cfg.IsVideoDisplayExpected;
                _runningSessionIsInvisibleShield = cfg.IsInvisibleInputShieldMode;
                _runningSessionIsNoVideo = !_runningSessionHasVideoDisplay;
                _runningSessionReadOnly = cfg.ReadOnlyNoControl || _runningOperationMode == ScrcpyOperationMode.Camera;
                _runningSessionUsesUhidMouse = !_runningSessionReadOnly && cfg.UseUhidMouse;
                _runningSessionUsesUhidKeyboard = !_runningSessionReadOnly && cfg.UseUhidKeyboard;
                _runningSessionUsesGamepad = !_runningSessionReadOnly && cfg.GamepadEnabled;

                if (!_runningSessionHasVideoDisplay)
                {
                    CloseDetachedAndroidWindowSafely();
                }

                SyncGlobalHotkeyState(logChanges: false);
                _shortcutHookService.UpdateSessionState(
                    isRunning: true,
                    isCameraMode: _runningOperationMode == ScrcpyOperationMode.Camera,
                    isOtgMode: _runningOperationMode == ScrcpyOperationMode.Otg);
                SyncShortcutHookConfiguration();

                ApplyStageAndLogLayout();
                RefreshRuntimeIndicators();
                await IntegrateRunningScrcpyWindowNativelyAsync();
            }
            else
            {
                _windowAttachCts?.Cancel();
                _pendingLiveModeRestart = false;
                _activeSessionScrcpyHwnd = IntPtr.Zero;
                ClearAttachedVideoState();
                _win32Service.ResetControlState();
                _shortcutHookService.UpdateSessionState(isRunning: false, isCameraMode: false, isOtgMode: false);
                SyncShortcutHookHandles();
                SyncGlobalHotkeyState(logChanges: false);
                ApplyStageAndLogLayout();
                RefreshRuntimeIndicators();
            }
        });

        _win32Service.HotkeyPressed += () => Dispatcher.BeginInvoke(async () => await ExecuteToggleAndroidControlAsync());
        _win32Service.ControlTargetChanged += _ => Dispatcher.BeginInvoke(RefreshRuntimeIndicators);
        _win32Service.PrepareVideoHostForCapture = PrepareActiveVideoHostForUhidCapture;
        _win32Service.RestoreVideoHostAfterCapture = RestoreActiveVideoHostAfterUhidCapture;

        _shortcutHookService.IsWpfTextInputFocused = () =>
        {
            try
            {
                return Dispatcher.CheckAccess() && Keyboard.FocusedElement is TextBoxBase or ComboBox or PasswordBox;
            }
            catch
            {
                return false;
            }
        };
        _shortcutHookService.DiagnosticLog += msg => _processService.AppendLog("SHORTCUT", msg);
        _shortcutHookService.NativeActionTriggered += action => Dispatcher.BeginInvoke(async () =>
        {
            switch (action)
            {
                case ScrcpyShortcutAction.Fullscreen:
                    if (IsVideoViewEnabled())
                    {
                        ToggleFullscreenAndroidDisplay();
                    }
                    break;
                case ScrcpyShortcutAction.Quit:
                    if (_processService.IsRunning)
                    {
                        await ExecuteStartOrStopAsync();
                    }
                    break;
            }
        });

        // System Tray right-click & double-click events
        _trayManager.ShowMainWindowRequested += RestoreFromTray;
        _trayManager.OpenSettingsRequested += () =>
        {
            RestoreFromTray();
            OpenPreferencesDialog();
        };
        _trayManager.ToggleAndroidControlRequested += async () => await ExecuteToggleAndroidControlAsync();
        _trayManager.ConnectOrDisconnectRequested += async () => await ExecuteStartOrStopAsync();
        _trayManager.ReconnectRequested += async () => await ExecuteRestartAsync();
        _trayManager.ExitRequested += async () => await ShutdownApplicationCleanlyAsync();

        Activated += (_, _) =>
        {
            if (_blockedCloseFooterShown && WindowPlacementHelper.GetOpenBlockingPopups().Count == 0)
            {
                _blockedCloseFooterShown = false;
                RefreshRuntimeIndicators();
            }
        };
    }

    private void SyncShortcutHookConfiguration()
    {
        _shortcutHookService.UpdateConfiguration(_configService.Current, _customHotkeyCurrentlyActive);
        _detachedAndroidWindow?.RefreshF11HotkeyRegistration();
    }

    private void SyncShortcutHookHandles()
    {
        var detachedHwnd = _detachedAndroidWindow?.WindowHandle ?? IntPtr.Zero;
        var scrcpyHwnd = _activeVideoScrcpyHwnd != IntPtr.Zero ? _activeVideoScrcpyHwnd : _activeSessionScrcpyHwnd;
        _shortcutHookService.UpdateWindowHandles(_mainWindowHwnd, detachedHwnd, scrcpyHwnd);
    }

    private bool ShouldAllowDefaultF11Fullscreen()
    {
        var fsBinding = _configService.Current.GetShortcutBinding(ScrcpyShortcutAction.Fullscreen);
        // If user disabled Fullscreen or remapped it to a custom shortcut, don't fire default F11!
        return fsBinding.Enabled && !fsBinding.UseCustom;
    }

    /// <summary>
    /// Natively integrates the running scrcpy session so ZERO external scrcpy application window ever appears:
    /// - In No-Video / OTG / No-Video-Playback modes: cloaks the SDL surface invisibly (alpha=1 active shield or alpha=0 pass-through).
    /// - In Video / Virtual Display / Camera modes: embeds the SDL video surface directly inside ScrcpyDeck's NativeVideoHost (WS_CHILD).
    /// </summary>
    private async Task IntegrateRunningScrcpyWindowNativelyAsync()
    {
        _windowAttachCts?.Cancel();
        _windowAttachCts = new CancellationTokenSource();
        var ct = _windowAttachCts.Token;

        var pid = _processService.ActiveProcessId;
        if (pid is null or <= 0)
        {
            return;
        }

        var cfg = _configService.Current;
        bool expectsVideoDisplay = _runningSessionHasVideoDisplay;
        bool expectsInvisibleShield = _runningSessionIsInvisibleShield;
        bool expectsPassiveRecordingWindow = !expectsVideoDisplay && !expectsInvisibleShield && cfg.EnableRecording;

        if (!expectsVideoDisplay && !expectsInvisibleShield && !expectsPassiveRecordingWindow)
        {
            // Pure headless audio-only session (--no-window): zero HWND exists by design
            return;
        }

        try
        {
            bool preCloakInvisible = !expectsVideoDisplay;
            var scrcpyHwnd = await _win32Service.WaitForScrcpyWindowReadyAsync(
                pid.Value,
                preCloakInvisible: preCloakInvisible,
                usesUhidMouse: expectsInvisibleShield && _runningSessionUsesUhidMouse,
                timeoutMs: 22000,
                ct);
            if (ct.IsCancellationRequested || scrcpyHwnd == IntPtr.Zero)
            {
                return;
            }

            _activeSessionScrcpyHwnd = scrcpyHwnd;
            SyncShortcutHookHandles();

            if (!expectsVideoDisplay)
            {
                if (expectsInvisibleShield && (_runningSessionUsesUhidMouse || _runningSessionUsesUhidKeyboard))
                {
                    var engaged = await _win32Service.EngageInitialAndroidControlAsync(
                        scrcpyHwnd,
                        pid.Value,
                        usesUhidMouse: _runningSessionUsesUhidMouse);
                    var hk = Win32WindowHelper.FormatHotkeyText(cfg.HotkeyModifiers, cfg.HotkeyVirtualKey);
                    var modLabel = ScrcpyShortcutCatalog.GetPrimaryModDisplayName(cfg.ScrcpyShortcutMod);
                    _processService.AppendLog(
                        engaged ? "NATIVE" : "WARN",
                        engaged
                            ? LocalizationManager.Tr(
                                $"Control is now active on ANDROID ({GetModeShortLabel(_runningOperationMode)} — press {hk} or {modLabel} to return to PC).",
                                $"Kontrol langsung aktif di ANDROID ({GetModeShortLabel(_runningOperationMode)} — tekan {hk} atau {modLabel} untuk kembali ke PC).")
                            : LocalizationManager.Tr(
                                "Could not lock initial control to Android; press your Global Hotkey to switch.",
                                "Gagal mengunci kontrol awal ke Android; tekan Global Hotkey untuk beralih."));
                    RefreshRuntimeIndicators();
                }
                else
                {
                    // Gamepad-only / Background Recording invisible pass-through window (0% visual, supports clean WM_CLOSE)
                    _processService.AppendLog(
                        "NATIVE",
                        cfg.EnableRecording
                            ? LocalizationManager.Tr(
                                $"Background recording running without a window ({_processService.ActiveRecordingPath}).",
                                $"Perekaman latar belakang berjalan tanpa jendela ({_processService.ActiveRecordingPath}).")
                            : LocalizationManager.Tr(
                                $"Background session active ({GetModeShortLabel(_runningOperationMode)}).",
                                $"Sesi latar belakang aktif ({GetModeShortLabel(_runningOperationMode)})."));
                }
            }
            else
            {
                bool videoUsesUhidMouse = _runningSessionUsesUhidMouse && _runningOperationMode != ScrcpyOperationMode.Camera;
                if (videoUsesUhidMouse)
                {
                    await _win32Service.DisengageCaptureForEmbeddedVideoAsync(
                        scrcpyHwnd,
                        pid.Value,
                        usesUhidMouse: true);
                }
                else
                {
                    _win32Service.ResetControlState();
                }

                _activeVideoScrcpyHwnd = scrcpyHwnd;
                SyncShortcutHookHandles();

                var modeTag = GetModeShortLabel(_runningOperationMode);
                var stageLabel = LocalizationManager.Tr(
                    $"{modeTag} Active — {_processService.ActiveTargetDescription}",
                    $"{modeTag} Aktif — {_processService.ActiveTargetDescription}");
                var hk = Win32WindowHelper.FormatHotkeyText(cfg.HotkeyModifiers, cfg.HotkeyVirtualKey);
                var hoverAutoFocus = !videoUsesUhidMouse;

                if (_detachedAndroidWindow is not null)
                {
                    _detachedAndroidWindow.VideoHost.HoverAutoFocusEnabled = hoverAutoFocus;
                    _detachedAndroidWindow.SetStageStatus(stageLabel, hasActiveVideo: true);
                    _detachedAndroidWindow.UpdateLayout();
                    if (_detachedAndroidWindow.VideoHost.AttachScrcpyWindow(scrcpyHwnd))
                    {
                        _processService.AppendLog(
                            "NATIVE",
                            videoUsesUhidMouse
                                ? LocalizationManager.Tr(
                                    $"{modeTag} active in a separate window (Mouse UHID — press {hk} to lock control to Android).",
                                    $"{modeTag} aktif di jendela terpisah (Mouse UHID — tekan {hk} untuk mengunci kontrol ke Android).")
                                : LocalizationManager.Tr(
                                    $"{modeTag} active in a separate window (Touch Mode — move cursor over screen to control directly).",
                                    $"{modeTag} aktif di jendela terpisah (Mode Sentuh — arahkan kursor ke layar untuk kontrol langsung)."));
                    }
                }
                else
                {
                    EmbeddedVideoHost.HoverAutoFocusEnabled = hoverAutoFocus;
                    EmbeddedVideoStageContainer.Visibility = Visibility.Visible;
                    EmbeddedVideoHost.Visibility = Visibility.Visible;
                    VideoPlaceholderText.Visibility = Visibility.Collapsed;
                    UpdateLayout();

                    if (EmbeddedVideoHost.AttachScrcpyWindow(scrcpyHwnd))
                    {
                        EmbeddedStageStatusText.Text = stageLabel;
                        EmbeddedVideoStageContainer.BringIntoView();
                        EmbeddedVideoHost.RefreshViewportClip();
                        _processService.AppendLog(
                            "NATIVE",
                            _runningOperationMode == ScrcpyOperationMode.Camera
                                ? LocalizationManager.Tr(
                                    "Android camera active inside ScrcpyDeck (use Torch/Zoom buttons or camera shortcuts).",
                                    "Kamera Android aktif di dalam ScrcpyDeck (gunakan tombol Torch/Zoom atau shortcut kamera).")
                                : videoUsesUhidMouse
                                    ? LocalizationManager.Tr(
                                        $"{modeTag} active (Mouse UHID — press {hk} to lock cursor & keyboard to Android).",
                                        $"{modeTag} aktif (Mouse UHID — tekan {hk} untuk mengunci kursor & keyboard ke Android).")
                                    : LocalizationManager.Tr(
                                        $"{modeTag} active (Touch Mode — move cursor over the screen for direct mouse & keyboard control).",
                                        $"{modeTag} aktif (Mode Sentuh — arahkan kursor ke layar untuk kontrol mouse & keyboard langsung)."));
                    }
                }

                if (cfg.StartInFullscreen && !(_detachedAndroidWindow?.IsFullscreen ?? false))
                {
                    ToggleFullscreenAndroidDisplay();
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Session stopped before window arrived
        }
    }

    private static string GetModeShortLabel(ScrcpyOperationMode mode) => mode switch
    {
        ScrcpyOperationMode.Display => LocalizationManager.Tr("Android Screen", "Layar Android"),
        ScrcpyOperationMode.VirtualDisplay => "Virtual Display",
        ScrcpyOperationMode.Camera => LocalizationManager.Tr("Android Camera", "Kamera Android"),
        ScrcpyOperationMode.NoVideo => "No Video",
        ScrcpyOperationMode.Otg => "OTG USB",
        _ => "Scrcpy"
    };

    private void UpdateComputerIdentityHeader()
    {
        string? primaryIp = UiControlHelpers.DetectPrimaryLocalIpv4();
        string prefix = LocalizationManager.Tr("This computer:", "Nama komputer ini:");
        ComputerIdentityText.Text = string.IsNullOrEmpty(primaryIp)
            ? $"{prefix} {Environment.MachineName}"
            : $"{prefix} {Environment.MachineName} ({primaryIp})";
    }

    private void OnLanguageChangedHandler(AppLanguage _)
    {
        Dispatcher.BeginInvoke(() =>
        {
            _suppressUiEvents = true;
            try
            {
                InputFilterHelper.RefreshComboSelectionDisplay(OperationModeQuickCombo);
                InputFilterHelper.RefreshComboSelectionDisplay(CameraQuickFacingCombo);

                if (_targetEntries.Count > 0 &&
                    _targetEntries[0].Mode == ConnectionTargetMode.AutoOrSerial &&
                    string.IsNullOrEmpty(_targetEntries[0].SerialOrEndpoint))
                {
                    var autoLabel = LocalizationManager.Tr(
                        "Automatic (Use active ADB device)",
                        "Otomatis (Gunakan perangkat ADB aktif)");
                    _targetEntries[0] = new TargetComboEntry(autoLabel, ConnectionTargetMode.AutoOrSerial, string.Empty);
                    var selectedIdx = TargetDeviceCombo.SelectedIndex;
                    if (TargetDeviceCombo.Items.Count > 0)
                    {
                        TargetDeviceCombo.Items[0] = autoLabel;
                        TargetDeviceCombo.SelectedIndex = selectedIdx;
                    }
                }
            }
            finally
            {
                _suppressUiEvents = false;
            }

            UpdateComputerIdentityHeader();
            UpdateModeCardContextualControls(_configService.Current);
            ApplyStageAndLogLayout();
            RefreshRuntimeIndicators();
        });
    }

    private void SyncUiFromConfig(bool initialLoad)
    {
        var cfg = _configService.Current;
        cfg.NormalizeAndSync();

        _quickInlineSaveTimer.Stop();
        _hasPendingQuickInlineSave = false;

        _suppressUiEvents = true;
        try
        {
            ShowInTaskbar = cfg.DisplayMode == DisplayBarMode.TaskbarAndTray;

            UiControlHelpers.SelectComboByTag(OperationModeQuickCombo, cfg.EffectiveOperationMode.ToString());
            RecordQuickCheck.IsChecked = cfg.EnableRecording;
            ReadOnlyQuickCheck.IsChecked = cfg.ReadOnlyNoControl;

            VdQuickSpecBox.Text = cfg.VirtualDisplaySpec;
            VdQuickAppBox.Text = cfg.StartApp;
            FlexDisplayQuickCheck.IsChecked = cfg.FlexDisplay;

            UiControlHelpers.SelectComboByTag(CameraQuickFacingCombo, cfg.CameraFacing);
            CameraQuickSizeBox.Text = cfg.CameraSize;
            CameraQuickTorchCheck.IsChecked = cfg.CameraTorch;

            RecordQuickPathBox.Text = cfg.RecordFilePath;
            NoPlaybackQuickCheck.IsChecked = cfg.NoVideoPlayback && cfg.NoAudioPlayback;

            NoAudioModeCheck.IsChecked = cfg.NoAudio;
            GamepadModeCheck.IsChecked = cfg.GamepadEnabled;
            UhidKeyboardModeCheck.IsChecked = cfg.UseUhidKeyboard;
            UhidMouseModeCheck.IsChecked = cfg.UseUhidMouse;
            TurnScreenOffModeCheck.IsChecked = cfg.TurnScreenOff;
            StayAwakeModeCheck.IsChecked = cfg.StayAwake;

            UpdateModeCardContextualControls(cfg);

            MenuShowLogItem.IsChecked = cfg.ShowConsoleLog;
            MenuDarkThemeItem.IsChecked = cfg.Theme == AppThemeMode.Dark;
            MenuLightThemeItem.IsChecked = cfg.Theme == AppThemeMode.Light;

            if (initialLoad)
            {
                EmbeddedVideoStageCard.Height = Math.Clamp(cfg.VideoPanelHeight, MinVideoPanelHeight, MaxVideoPanelHeight);
                LogSectionGrid.Height = Math.Clamp(cfg.LogPanelHeight, MinLogPanelHeight, MaxLogPanelHeight);
            }

            ApplyStageAndLogLayout();
        }
        finally
        {
            _suppressUiEvents = false;
        }

        ThemeManager.ApplyTheme(cfg.Theme);
        var hwnd = new WindowInteropHelper(this).Handle;
        Win32WindowHelper.ApplyImmersiveDarkTitleBar(hwnd, cfg.Theme == AppThemeMode.Dark);
        _detachedAndroidWindow?.ApplyTheme(cfg.Theme);
        _detachedLogWindow?.ApplyTheme(cfg.Theme);
    }

    private void UpdateModeCardContextualControls(AppConfig cfg)
    {
        var mode = cfg.EffectiveOperationMode;
        bool isOtg = mode == ScrcpyOperationMode.Otg;
        bool isCamera = mode == ScrcpyOperationMode.Camera;
        bool isVirtualDisplay = mode == ScrcpyOperationMode.VirtualDisplay;
        bool isNoVideo = mode == ScrcpyOperationMode.NoVideo;
        bool readOnly = cfg.ReadOnlyNoControl && !isOtg;

        VirtualDisplayQuickPanel.Visibility = isVirtualDisplay ? Visibility.Visible : Visibility.Collapsed;
        CameraQuickPanel.Visibility = isCamera ? Visibility.Visible : Visibility.Collapsed;
        RecordQuickPanel.Visibility = (cfg.EnableRecording && !isOtg) ? Visibility.Visible : Visibility.Collapsed;

        // Enable/disable controls that scrcpy disallows in specific modes
        RecordQuickCheck.IsEnabled = !isOtg;
        ReadOnlyQuickCheck.IsEnabled = !isOtg;
        NoAudioModeCheck.IsEnabled = !isOtg;
        TurnScreenOffModeCheck.IsEnabled = !isOtg && !readOnly;
        StayAwakeModeCheck.IsEnabled = !isOtg && !readOnly;

        bool canUseInputs = !isCamera && !readOnly;
        UhidKeyboardModeCheck.IsEnabled = canUseInputs;
        UhidMouseModeCheck.IsEnabled = canUseInputs;
        GamepadModeCheck.IsEnabled = canUseInputs;

        // Dynamic titles & subtitles so every mode combination is self-explanatory
        UhidKeyboardTitleText.Text = isOtg
            ? LocalizationManager.Tr("PC Keyboard (AOA USB)", "Keyboard PC (AOA USB)")
            : LocalizationManager.Tr("PC Keyboard (UHID)", "Keyboard PC (UHID)");
        UhidMouseTitleText.Text = isOtg
            ? LocalizationManager.Tr("PC Mouse (AOA USB)", "Mouse PC (AOA USB)")
            : LocalizationManager.Tr("PC Mouse (UHID)", "Mouse PC (UHID)");
        GamepadTitleText.Text = isOtg
            ? LocalizationManager.Tr("PC Gamepad (AOA USB)", "Gamepad PC (AOA USB)")
            : LocalizationManager.Tr("PC Gamepad (UHID)", "Gamepad PC (UHID)");

        if (isOtg)
        {
            UhidKeyboardSubtitleText.Text = LocalizationManager.Tr("Simulate a physical USB OTG keyboard without ADB", "Simulasi keyboard USB OTG fisik tanpa ADB");
            UhidMouseSubtitleText.Text = LocalizationManager.Tr("Physical USB OTG mouse cursor with hotkey toggle", "Kursor mouse USB OTG fisik dengan tombol toggle");
            GamepadSubtitleText.Text = LocalizationManager.Tr("Simulate a USB OTG controller (AOAv2)", "Simulasi controller USB OTG fisik (AOAv2)");
            NoAudioSubtitleText.Text = LocalizationManager.Tr("Not available in USB OTG mode", "Tidak tersedia di mode OTG USB");
        }
        else if (isCamera)
        {
            UhidKeyboardSubtitleText.Text = LocalizationManager.Tr("Input is turned off automatically in Camera mode", "Input dinonaktifkan otomatis di mode Kamera");
            UhidMouseSubtitleText.Text = LocalizationManager.Tr("Use Torch / Zoom controls or camera shortcuts", "Gunakan kontrol Torch / Zoom atau shortcut kamera");
            GamepadSubtitleText.Text = LocalizationManager.Tr("Not available in Camera mode", "Tidak tersedia di mode Kamera");
            NoAudioSubtitleText.Text = cfg.NoAudio
                ? LocalizationManager.Tr("Uncheck to capture your phone microphone", "Matikan centang untuk menangkap suara mikrofon ponsel")
                : cfg.AudioDup
                    ? LocalizationManager.Tr("On — Duplicate phone & PC audio (--audio-dup)", "Aktif — Putar audio ponsel & PC bersamaan (--audio-dup)")
                    : LocalizationManager.Tr(
                        $"On — Audio source: {(cfg.AudioSource == "auto" ? "mic (camera)" : cfg.AudioSource)}",
                        $"Aktif — Sumber audio: {(cfg.AudioSource == "auto" ? "mic (kamera)" : cfg.AudioSource)}");
        }
        else
        {
            UhidKeyboardSubtitleText.Text = cfg.UseUhidKeyboard
                ? LocalizationManager.Tr("Simulate a physical hardware keyboard on Android", "Simulasi keyboard fisik langsung ke Android")
                : cfg.DisableKeyboardInput
                    ? LocalizationManager.Tr("Keyboard is disabled in Preferences", "Keyboard dinonaktifkan di Pengaturan")
                    : LocalizationManager.Tr("Active via Android SDK API (--keyboard=sdk)", "Aktif lewat Android SDK API (--keyboard=sdk)");

            bool isVideoScreenMode = !isNoVideo && !cfg.NoVideoPlayback;
            UhidMouseSubtitleText.Text = !isVideoScreenMode
                ? LocalizationManager.Tr("Lock & steer the PC cursor across the Android screen", "Kunci dan arahkan kursor PC ke layar Android")
                : cfg.UseUhidMouse
                    ? LocalizationManager.Tr("Active — relative Android cursor with Hotkey / MOD control", "Aktif — kursor mouse Android dengan kontrol Hotkey / MOD")
                    : cfg.DisableMouseInput
                        ? LocalizationManager.Tr("Mouse is disabled in Preferences", "Mouse dinonaktifkan di Pengaturan")
                        : LocalizationManager.Tr("Off — direct touch follows your cursor over the screen", "Nonaktif — mode sentuh langsung mengikuti kursor di atas layar");

            GamepadSubtitleText.Text = LocalizationManager.Tr("Forward a PC controller directly to Android", "Teruskan controller atau stik PC langsung ke Android");
            NoAudioSubtitleText.Text = cfg.NoAudio
                ? LocalizationManager.Tr("Uncheck to stream device audio to this PC", "Matikan centang untuk mengalirkan audio perangkat ke PC")
                : cfg.AudioDup
                    ? LocalizationManager.Tr("On — Duplicate sound on phone & PC (--audio-dup)", "Aktif — Putar suara di ponsel & PC bersamaan (--audio-dup)")
                    : LocalizationManager.Tr(
                        $"On — Source: {(cfg.AudioSource == "auto" ? "output" : cfg.AudioSource)} ({cfg.AudioCodec})",
                        $"Aktif — Sumber: {(cfg.AudioSource == "auto" ? "output" : cfg.AudioSource)} ({cfg.AudioCodec})");
        }

        // Update embedded stage navigation vs camera toolbar
        bool showCameraStageToolbar = (_processService.IsRunning ? _runningOperationMode : mode) == ScrcpyOperationMode.Camera;
        DisplayNavButtonsPanel.Visibility = showCameraStageToolbar ? Visibility.Collapsed : Visibility.Visible;
        CameraControlsButtonsPanel.Visibility = showCameraStageToolbar ? Visibility.Visible : Visibility.Collapsed;
    }

    private bool IsCustomHotkeyEnabledForCurrentMode()
    {
        var cfg = _configService.Current;
        var mode = _processService.IsRunning ? _runningOperationMode : cfg.EffectiveOperationMode;
        bool hasVideoDisplay = _processService.IsRunning ? _runningSessionHasVideoDisplay : cfg.IsVideoDisplayExpected;
        bool readOnly = _processService.IsRunning ? _runningSessionReadOnly : (cfg.ReadOnlyNoControl || mode == ScrcpyOperationMode.Camera);
        bool usesUhidMouse = _processService.IsRunning ? _runningSessionUsesUhidMouse : (!readOnly && cfg.UseUhidMouse);
        bool usesUhidKeyboard = _processService.IsRunning ? _runningSessionUsesUhidKeyboard : (!readOnly && cfg.UseUhidKeyboard);

        if (readOnly || mode == ScrcpyOperationMode.Camera)
        {
            return false;
        }

        if (!hasVideoDisplay)
        {
            // No-Video, OTG, or No-Video-Playback input shield modes: Global Hotkey active if keyboard or mouse is enabled
            return usesUhidMouse || usesUhidKeyboard;
        }

        // In Video Display / Virtual Display mode (revisi #14):
        // Custom Global Hotkey is active ONLY when Mouse PC (UHID) is enabled;
        // when Mouse PC (UHID) is unchecked, hotkey is turned off and direct touch/hover mode takes over.
        return usesUhidMouse;
    }

    private void SyncGlobalHotkeyState(bool logChanges)
    {
        var cfg = _configService.Current;
        bool shouldEnableCustomHotkey = IsCustomHotkeyEnabledForCurrentMode();

        if (!shouldEnableCustomHotkey)
        {
            if (_customHotkeyCurrentlyActive)
            {
                _win32Service.UnregisterGlobalHotkey();
                _customHotkeyCurrentlyActive = false;
            }

            if (logChanges)
            {
                _processService.AppendLog("INIT", LocalizationManager.Tr(
                    "Global Toggle Hotkey is inactive for the current mode (Touch / Camera / Read-Only).",
                    "Global Toggle Hotkey tidak aktif untuk mode saat ini (Mode Sentuh / Kamera / Read-Only)."));
            }
            SyncShortcutHookConfiguration();
            return;
        }

        if (!_customHotkeyCurrentlyActive ||
            _registeredHotkeyMods != cfg.HotkeyModifiers ||
            _registeredHotkeyVk != cfg.HotkeyVirtualKey)
        {
            var (hkOk, hkMsg) = _win32Service.RegisterGlobalHotkey(cfg.HotkeyModifiers, cfg.HotkeyVirtualKey);
            _customHotkeyCurrentlyActive = hkOk;
            _registeredHotkeyMods = cfg.HotkeyModifiers;
            _registeredHotkeyVk = cfg.HotkeyVirtualKey;

            if (logChanges)
            {
                _processService.AppendLog(hkOk ? "HOTKEY" : "WARN", hkMsg);
            }
        }

        SyncShortcutHookConfiguration();
    }

    private IntPtr PrepareActiveVideoHostForUhidCapture()
    {
        if (_detachedAndroidWindow is not null)
        {
            if (_detachedAndroidWindow.WindowState == WindowState.Minimized)
            {
                _detachedAndroidWindow.WindowState = WindowState.Normal;
            }
            _detachedAndroidWindow.UpdateLayout();
            _detachedAndroidWindow.VideoHost.DetachScrcpyWindow();
            return _detachedAndroidWindow.VideoHost.HostHwnd;
        }

        if (!IsVisible)
        {
            RestoreFromTray();
        }
        else if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        EmbeddedVideoStageContainer.BringIntoView();
        UpdateLayout();
        EmbeddedVideoHost.DetachScrcpyWindow();
        return EmbeddedVideoHost.HostHwnd;
    }

    private void RestoreActiveVideoHostAfterUhidCapture(IntPtr scrcpyHwnd)
    {
        if (scrcpyHwnd == IntPtr.Zero)
        {
            return;
        }

        bool hoverAutoFocus = !_runningSessionUsesUhidMouse || _runningOperationMode == ScrcpyOperationMode.Camera;
        if (_detachedAndroidWindow is not null)
        {
            _detachedAndroidWindow.VideoHost.HoverAutoFocusEnabled = hoverAutoFocus;
            _detachedAndroidWindow.VideoHost.AttachScrcpyWindow(scrcpyHwnd);
        }
        else
        {
            EmbeddedVideoHost.HoverAutoFocusEnabled = hoverAutoFocus;
            EmbeddedVideoHost.AttachScrcpyWindow(scrcpyHwnd);
            EmbeddedVideoHost.RefreshViewportClip();
        }

        SyncShortcutHookHandles();
    }

    private bool IsVideoViewEnabled()
    {
        return _processService.IsRunning
            ? _runningSessionHasVideoDisplay
            : _configService.Current.IsVideoDisplayExpected;
    }

    private string GetCurrentVideoStageLabel()
    {
        var mode = _processService.IsRunning ? _runningOperationMode : _configService.Current.EffectiveOperationMode;
        var modeTag = GetModeShortLabel(mode);
        return _activeVideoScrcpyHwnd != IntPtr.Zero
            ? LocalizationManager.Tr(
                $"{modeTag} Active — {_processService.ActiveTargetDescription}",
                $"{modeTag} Aktif — {_processService.ActiveTargetDescription}")
            : LocalizationManager.Tr(
                $"{modeTag} Embedded View (Click Start to launch)",
                $"{modeTag} Terintegrasi (Klik Mulai untuk menampilkan)");
    }

    private void ApplyStageAndLogLayout()
    {
        var cfg = _configService.Current;
        var videoEnabled = IsVideoViewEnabled();
        var showLog = cfg.ShowConsoleLog;

        if (!videoEnabled && !_processService.IsRunning && _detachedAndroidWindow is not null)
        {
            CloseDetachedAndroidWindowSafely();
        }

        if (!videoEnabled)
        {
            EmbeddedVideoStageContainer.Visibility = Visibility.Collapsed;
            DetachedVideoNoticeCard.Visibility = Visibility.Collapsed;
        }
        else if (IsVideoDetached)
        {
            EmbeddedVideoStageContainer.Visibility = Visibility.Collapsed;
            DetachedVideoNoticeCard.Visibility = Visibility.Visible;
            DetachedVideoNoticeText.Text = _detachedAndroidWindow?.IsFullscreen == true
                ? LocalizationManager.Tr(
                    "Android screen is in Fullscreen mode (press F11 or Esc to exit)",
                    "Layar Android sedang dalam Mode Layar Penuh (tekan F11 atau Esc untuk keluar)")
                : LocalizationManager.Get("Str_Stage_DetachedNotice");
        }
        else
        {
            DetachedVideoNoticeCard.Visibility = Visibility.Collapsed;
            EmbeddedVideoStageContainer.Visibility = Visibility.Visible;
            EmbeddedStageStatusText.Text = GetCurrentVideoStageLabel();
        }

        bool wasLogVisible = LogSectionContainer.Visibility == Visibility.Visible;
        if (!showLog)
        {
            LogSectionContainer.Visibility = Visibility.Collapsed;
            DetachedLogNoticeCard.Visibility = Visibility.Collapsed;
        }
        else if (IsLogDetached)
        {
            LogSectionContainer.Visibility = Visibility.Collapsed;
            DetachedLogNoticeCard.Visibility = Visibility.Visible;
        }
        else
        {
            DetachedLogNoticeCard.Visibility = Visibility.Collapsed;
            LogSectionContainer.Visibility = Visibility.Visible;
            if (!wasLogVisible)
            {
                FlushLogsToUi();
            }
        }

        var prevSuppress = _suppressUiEvents;
        _suppressUiEvents = true;
        try
        {
            MenuShowLogItem.IsChecked = showLog;
            MenuDetachLogItem.IsChecked = IsLogDetached;
            MenuDetachVideoItem.IsEnabled = videoEnabled;
            MenuDetachVideoItem.IsChecked = IsVideoDetached;
            MenuFullscreenVideoItem.IsEnabled = videoEnabled;
            MenuFullscreenVideoItem.Header = _detachedAndroidWindow?.IsFullscreen == true
                ? LocalizationManager.Get("Str_Menu_ExitFullscreenVideo")
                : LocalizationManager.Get("Str_Menu_FullscreenVideo");
        }
        finally
        {
            _suppressUiEvents = prevSuppress;
        }

        UpdateModeCardContextualControls(cfg);
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => EmbeddedVideoHost.RefreshViewportClip());
    }

    private void ClearAttachedVideoState()
    {
        _activeVideoScrcpyHwnd = IntPtr.Zero;
        EmbeddedVideoHost.DetachScrcpyWindow();
        EmbeddedVideoHost.Visibility = Visibility.Hidden;
        VideoPlaceholderText.Visibility = Visibility.Visible;
        EmbeddedStageStatusText.Text = GetCurrentVideoStageLabel();

        if (_detachedAndroidWindow is not null)
        {
            _detachedAndroidWindow.VideoHost.DetachScrcpyWindow();
            if (_detachedAndroidWindow.IsFullscreen)
            {
                _detachedAndroidWindow.ExitFullscreen(forceStayDetached: true);
            }
            _detachedAndroidWindow.SetStageStatus(
                LocalizationManager.Tr(
                    "Android Screen (Session stopped — click Start in the main window)",
                    "Layar Android (Sesi berhenti — klik Mulai di jendela utama)"),
                hasActiveVideo: false);
        }
    }

    private AndroidDisplayWindow EnsureDetachedAndroidWindowCreated()
    {
        if (_detachedAndroidWindow is not null)
        {
            return _detachedAndroidWindow;
        }

        var win = new AndroidDisplayWindow(_configService.Current.Theme)
        {
            ShouldUseDefaultF11Hotkey = ShouldAllowDefaultF11Fullscreen
        };
        win.BackRequested += async () => await SendAndroidNavigationKeyAsync("KEYCODE_BACK");
        win.HomeRequested += async () => await SendAndroidNavigationKeyAsync("KEYCODE_HOME");
        win.AppSwitchRequested += async () => await SendAndroidNavigationKeyAsync("KEYCODE_APP_SWITCH");
        win.DockRequested += windowAlreadyClosing => DockAndroidDisplayToMain(windowAlreadyClosing);
        win.FullscreenStateChanged += _ =>
        {
            ApplyStageAndLogLayout();
            RefreshRuntimeIndicators();
        };

        _detachedAndroidWindow = win;
        win.SetStageStatus(GetCurrentVideoStageLabel(), hasActiveVideo: _activeVideoScrcpyHwnd != IntPtr.Zero);
        win.Show();
        win.UpdateLayout();
        SyncShortcutHookHandles();
        return win;
    }

    private void DetachAndroidDisplayToWindow()
    {
        if (!IsVideoViewEnabled())
        {
            return;
        }

        var win = EnsureDetachedAndroidWindowCreated();
        bool useUhidMouse = _processService.IsRunning
            ? (_runningSessionUsesUhidMouse && _runningOperationMode != ScrcpyOperationMode.Camera)
            : (_configService.Current.UseUhidMouse && _configService.Current.EffectiveOperationMode != ScrcpyOperationMode.Camera && !_configService.Current.ReadOnlyNoControl);
        win.VideoHost.HoverAutoFocusEnabled = !useUhidMouse;

        if (_activeVideoScrcpyHwnd != IntPtr.Zero)
        {
            EmbeddedVideoHost.DetachScrcpyWindow();
            EmbeddedVideoHost.Visibility = Visibility.Hidden;
            VideoPlaceholderText.Visibility = Visibility.Visible;

            win.SetStageStatus(GetCurrentVideoStageLabel(), hasActiveVideo: true);
            win.UpdateLayout();
            win.VideoHost.AttachScrcpyWindow(_activeVideoScrcpyHwnd);
        }
        else
        {
            win.SetStageStatus(GetCurrentVideoStageLabel(), hasActiveVideo: false);
        }

        SyncShortcutHookHandles();
        ApplyStageAndLogLayout();
        if (!win.IsFullscreen)
        {
            if (win.WindowState == WindowState.Minimized)
            {
                win.WindowState = WindowState.Normal;
            }
            win.Activate();
        }
    }

    private void DockAndroidDisplayToMain(bool windowAlreadyClosing)
    {
        var win = _detachedAndroidWindow;
        if (win is null)
        {
            return;
        }

        _detachedAndroidWindow = null;
        SyncShortcutHookHandles();

        if (IsVideoViewEnabled())
        {
            DetachedVideoNoticeCard.Visibility = Visibility.Collapsed;
            EmbeddedVideoStageContainer.Visibility = Visibility.Visible;
            UpdateLayout();
        }

        bool useUhidMouse = _processService.IsRunning
            ? (_runningSessionUsesUhidMouse && _runningOperationMode != ScrcpyOperationMode.Camera)
            : (_configService.Current.UseUhidMouse && _configService.Current.EffectiveOperationMode != ScrcpyOperationMode.Camera && !_configService.Current.ReadOnlyNoControl);
        EmbeddedVideoHost.HoverAutoFocusEnabled = !useUhidMouse;

        if (_activeVideoScrcpyHwnd != IntPtr.Zero)
        {
            win.VideoHost.DetachScrcpyWindow();
            EmbeddedVideoHost.Visibility = Visibility.Visible;
            VideoPlaceholderText.Visibility = Visibility.Collapsed;
            EmbeddedVideoHost.UpdateLayout();
            EmbeddedVideoHost.AttachScrcpyWindow(_activeVideoScrcpyHwnd);
            EmbeddedStageStatusText.Text = GetCurrentVideoStageLabel();
            EmbeddedVideoHost.RefreshViewportClip();
        }
        else
        {
            EmbeddedVideoHost.Visibility = Visibility.Hidden;
            VideoPlaceholderText.Visibility = Visibility.Visible;
            EmbeddedStageStatusText.Text = GetCurrentVideoStageLabel();
        }

        if (!windowAlreadyClosing)
        {
            win.CloseWithoutDocking();
        }

        ApplyStageAndLogLayout();
        if (!windowAlreadyClosing && !IsVisible)
        {
            RestoreFromTray();
        }
    }

    private void CloseDetachedAndroidWindowSafely()
    {
        var win = _detachedAndroidWindow;
        if (win is null)
        {
            return;
        }

        _detachedAndroidWindow = null;
        SyncShortcutHookHandles();
        win.VideoHost.DetachScrcpyWindow();
        win.CloseWithoutDocking();
    }

    private void ToggleFullscreenAndroidDisplay()
    {
        if (!IsVideoViewEnabled())
        {
            return;
        }

        if (_detachedAndroidWindow is { IsFullscreen: true })
        {
            _detachedAndroidWindow.ExitFullscreen(forceStayDetached: false);
            ApplyStageAndLogLayout();
            return;
        }

        bool wasDocked = !IsVideoDetached;
        var mainHwnd = new WindowInteropHelper(this).Handle;

        if (wasDocked)
        {
            DetachAndroidDisplayToWindow();
        }

        _detachedAndroidWindow?.EnterFullscreen(
            returnToDockedOnExit: wasDocked,
            preferredMonitorReferenceHwnd: wasDocked ? mainHwnd : IntPtr.Zero);
        ApplyStageAndLogLayout();
    }

    private void DetachLogToWindow()
    {
        if (!_configService.Current.ShowConsoleLog)
        {
            _configService.Current.ShowConsoleLog = true;
            _configService.Save();
        }

        if (_detachedLogWindow is null)
        {
            var win = new DetachedLogWindow(_configService.Current.Theme);
            win.ClearLogsRequested += ClearAllLogs;
            win.DockRequested += windowAlreadyClosing => DockLogToMain(windowAlreadyClosing);
            _detachedLogWindow = win;
            win.UpdateLogs(_logBuffer.GetSnapshot());
            win.Show();
        }

        if (_detachedLogWindow.WindowState == WindowState.Minimized)
        {
            _detachedLogWindow.WindowState = WindowState.Normal;
        }
        _detachedLogWindow.Activate();
        ApplyStageAndLogLayout();
    }

    private void DockLogToMain(bool windowAlreadyClosing)
    {
        var win = _detachedLogWindow;
        if (win is null)
        {
            return;
        }

        _detachedLogWindow = null;
        if (!windowAlreadyClosing)
        {
            win.CloseWithoutDocking();
        }

        ApplyStageAndLogLayout();
        FlushLogsToUi();
    }

    private void CloseDetachedLogWindowSafely()
    {
        var win = _detachedLogWindow;
        if (win is null)
        {
            return;
        }

        _detachedLogWindow = null;
        win.CloseWithoutDocking();
    }

    private void ClearAllLogs()
    {
        _logBuffer.Clear();
        ConsoleOutputBox.Clear();
        _detachedLogWindow?.UpdateLogs([]);
    }

    private async Task RefreshTargetDevicesComboAsync()
    {
        var devices = await _wirelessService.GetConnectedDevicesAsync();
        var cfg = _configService.Current;

        _suppressUiEvents = true;
        try
        {
            _targetEntries.Clear();
            TargetDeviceCombo.Items.Clear();

            _targetEntries.Add(new TargetComboEntry(
                LocalizationManager.Tr("Automatic (Use active ADB device)", "Otomatis (Gunakan perangkat ADB aktif)"),
                ConnectionTargetMode.AutoOrSerial,
                string.Empty));

            if (!string.IsNullOrWhiteSpace(cfg.LastTcpIpEndpoint))
            {
                _targetEntries.Add(new TargetComboEntry(
                    $"[Wireless --tcpip] {cfg.LastTcpIpEndpoint}",
                    ConnectionTargetMode.WirelessTcpIp,
                    cfg.LastTcpIpEndpoint));
            }

            foreach (var dev in devices)
            {
                _targetEntries.Add(new TargetComboEntry(
                    dev.DisplayName,
                    ConnectionTargetMode.AutoOrSerial,
                    dev.Serial));
            }

            int selectedIndex = 0;
            for (int i = 0; i < _targetEntries.Count; i++)
            {
                var entry = _targetEntries[i];
                TargetDeviceCombo.Items.Add(entry.Label);

                if (cfg.ConnectionMode == ConnectionTargetMode.WirelessTcpIp &&
                    entry.Mode == ConnectionTargetMode.WirelessTcpIp &&
                    string.Equals(entry.SerialOrEndpoint, cfg.LastTcpIpEndpoint, StringComparison.OrdinalIgnoreCase))
                {
                    selectedIndex = i;
                }
                else if (cfg.ConnectionMode == ConnectionTargetMode.AutoOrSerial &&
                         !string.IsNullOrEmpty(cfg.SelectedDeviceSerial) &&
                         string.Equals(entry.SerialOrEndpoint, cfg.SelectedDeviceSerial, StringComparison.OrdinalIgnoreCase))
                {
                    selectedIndex = i;
                }
            }

            TargetDeviceCombo.SelectedIndex = selectedIndex;
        }
        finally
        {
            _suppressUiEvents = false;
        }
    }

    private void RefreshRuntimeIndicators()
    {
        var cfg = _configService.Current;
        var connected = _processService.IsRunning;
        var activeMode = connected ? _runningOperationMode : cfg.EffectiveOperationMode;
        var hasVideo = connected ? _runningSessionHasVideoDisplay : cfg.IsVideoDisplayExpected;
        var usesUhidMouse = connected ? _runningSessionUsesUhidMouse : cfg.UseUhidMouse;
        var isCamera = activeMode == ScrcpyOperationMode.Camera;
        var isReadOnly = connected ? _runningSessionReadOnly : cfg.ReadOnlyNoControl;
        var isDirectTouchVideoMode = hasVideo && !isCamera && !isReadOnly && !usesUhidMouse;
        var customHotkeyActive = IsCustomHotkeyEnabledForCurrentMode();
        var androidControl = connected && customHotkeyActive && _win32Service.IsAndroidControlActive;
        var hotkeyLabel = Win32WindowHelper.FormatHotkeyText(cfg.HotkeyModifiers, cfg.HotkeyVirtualKey);
        var modLabel = ScrcpyShortcutCatalog.GetPrimaryModDisplayName(cfg.ScrcpyShortcutMod);

        int customShortcutCount = cfg.ScrcpyCustomShortcuts?.Count ?? 0;
        var shortcutSuffix = customShortcutCount > 0
            ? LocalizationManager.Tr($" • {customShortcutCount} custom", $" • {customShortcutCount} kustom")
            : string.Empty;

        HeaderHotkeyText.Text = customHotkeyActive
            ? LocalizationManager.Tr($"Hotkey: {hotkeyLabel} | Primary: {modLabel}{shortcutSuffix}", $"Hotkey: {hotkeyLabel} | Kombinasi: {modLabel}{shortcutSuffix}")
            : isDirectTouchVideoMode
                ? LocalizationManager.Tr($"Touch Mode | Primary: {modLabel}{shortcutSuffix}", $"Mode Sentuh | Kombinasi: {modLabel}{shortcutSuffix}")
                : isCamera
                    ? LocalizationManager.Tr($"Camera Mode | Primary: {modLabel}{shortcutSuffix}", $"Mode Kamera | Kombinasi: {modLabel}{shortcutSuffix}")
                    : LocalizationManager.Tr($"Toggle: Off | Primary: {modLabel}{shortcutSuffix}", $"Toggle: Nonaktif | Kombinasi: {modLabel}{shortcutSuffix}");

        StartStopButton.Content = connected ? LocalizationManager.Get("Str_Common_Stop") : LocalizationManager.Get("Str_Common_Start");
        StartStopButton.Style = (Style)FindResource(connected ? "DeskButtonStyle" : "AccentButtonStyle");
        MenuStartStopItem.Header = connected ? LocalizationManager.Get("Str_Menu_Stop") : LocalizationManager.Get("Str_Menu_Start");
        ToggleFocusQuickButton.Visibility = (connected && customHotkeyActive) ? Visibility.Visible : Visibility.Collapsed;

        if (connected)
        {
            StatusBadgeWave.Stroke = (Brush)FindResource("AccentBrush");
            FooterStatusText.Foreground = (Brush)FindResource("TextPrimaryBrush");

            if (_pendingLiveModeRestart)
            {
                ModeStatusHintText.Text = LocalizationManager.Tr(
                    "Mode changed — click ↻ to apply the new combination",
                    "Mode diubah — klik tombol ↻ untuk menerapkan kombinasi baru");
            }
            else if (isCamera)
            {
                ModeStatusHintText.Text = LocalizationManager.Tr(
                    "Camera mode active — use Torch/Zoom in the header or camera shortcuts",
                    "Mode Kamera aktif — gunakan Torch/Zoom di header atau shortcut kamera");
            }
            else if (isDirectTouchVideoMode)
            {
                ModeStatusHintText.Text = LocalizationManager.Tr(
                    "Touch mode — move your cursor over the Android screen for direct mouse & keyboard control",
                    "Mode Sentuh — arahkan kursor ke layar Android untuk kontrol mouse & keyboard langsung");
            }
            else if (androidControl)
            {
                ModeStatusHintText.Text = LocalizationManager.Tr(
                    $"Control locked to ANDROID ({hotkeyLabel} or {modLabel} to return to PC)",
                    $"Kontrol terkunci ke ANDROID ({hotkeyLabel} atau {modLabel} untuk kembali ke PC)");
            }
            else
            {
                string activeCombo = ScrcpyCommandBuilder.DescribeActiveCombination(cfg);
                ModeStatusHintText.Text = customHotkeyActive
                    ? LocalizationManager.Tr(
                        $"Active ({activeCombo}) — Press {hotkeyLabel} to control Android",
                        $"Aktif ({activeCombo}) — Tekan {hotkeyLabel} untuk kontrol Android")
                    : LocalizationManager.Tr(
                        $"Active ({activeCombo})",
                        $"Aktif ({activeCombo})");
            }

            FooterStatusText.Text = isDirectTouchVideoMode
                ? LocalizationManager.Tr(
                    $"ScrcpyDeck active — Touch Mode ({_processService.ActiveTargetDescription})",
                    $"ScrcpyDeck aktif — Mode Sentuh ({_processService.ActiveTargetDescription})")
                : androidControl
                    ? LocalizationManager.Tr(
                        $"ScrcpyDeck active — Controlling ANDROID ({_processService.ActiveTargetDescription})",
                        $"ScrcpyDeck aktif — Mengontrol ANDROID ({_processService.ActiveTargetDescription})")
                    : LocalizationManager.Tr(
                        $"ScrcpyDeck running — {GetModeShortLabel(activeMode)} ({_processService.ActiveTargetDescription})",
                        $"ScrcpyDeck berjalan — {GetModeShortLabel(activeMode)} ({_processService.ActiveTargetDescription})");
        }
        else
        {
            StatusBadgeWave.Stroke = (Brush)FindResource("TextMutedBrush");
            FooterStatusText.Foreground = (Brush)FindResource("TextSecondaryBrush");
            string profileCombo = ScrcpyCommandBuilder.DescribeActiveCombination(cfg);
            ModeStatusHintText.Text = LocalizationManager.Tr(
                $"Profile: {profileCombo}",
                $"Kombinasi: {profileCombo}");
            FooterStatusText.Text = LocalizationManager.Get("Str_Footer_NotRunning");
        }

        _trayManager.UpdateState(
            connected,
            _processService.ActiveTargetDescription,
            androidControl,
            hotkeyLabel,
            isDirectTouchVideoMode || !customHotkeyActive);
    }

    private void OpenShortcutCustomizerDialog()
    {
        FlushPendingQuickConfigSave();
        if (_shortcutCustomizerWindow is { IsLoaded: true })
        {
            WindowPlacementHelper.FocusExistingWindow(_shortcutCustomizerWindow);
            return;
        }

        var prevMods = _configService.Current.HotkeyModifiers;
        var prevVk = _configService.Current.HotkeyVirtualKey;
        var prevScrcpyMod = _configService.Current.ScrcpyShortcutMod;
        var prevMouseBind = _configService.Current.MouseBind;

        var dlg = new ShortcutCustomizerWindow(_configService);
        WindowPlacementHelper.PositionCenteredOnReferenceOrScreen(dlg, this);
        _shortcutCustomizerWindow = dlg;

        dlg.Closed += (_, _) =>
        {
            if (ReferenceEquals(_shortcutCustomizerWindow, dlg))
            {
                _shortcutCustomizerWindow = null;
            }

            if (_isExplicitExit || !dlg.IsSaved)
            {
                return;
            }

            var cfg = _configService.Current;
            SyncGlobalHotkeyState(logChanges: cfg.HotkeyModifiers != prevMods || cfg.HotkeyVirtualKey != prevVk);
            SyncShortcutHookConfiguration();

            bool cliFlagChanged =
                !string.Equals(cfg.ScrcpyShortcutMod, prevScrcpyMod, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(cfg.MouseBind, prevMouseBind, StringComparison.OrdinalIgnoreCase);

            if (_processService.IsRunning && cliFlagChanged)
            {
                _pendingLiveModeRestart = true;
                _processService.AppendLog("HOTKEY", LocalizationManager.Tr(
                    "Primary key or mouse button changes saved. Click ↻ to apply them to the active session.",
                    "Perubahan tombol kombinasi utama atau tombol mouse disimpan. Klik ↻ untuk menerapkan ulang ke sesi aktif."));
            }
            else
            {
                _processService.AppendLog("HOTKEY", LocalizationManager.Tr(
                    "scrcpy shortcut customizations applied immediately.",
                    "Kustomisasi hotkey bawaan scrcpy langsung aktif."));
            }

            RefreshRuntimeIndicators();
        };

        dlg.Show();
    }

    private void OpenPreferencesDialog(int initialTabIndex = 0)
    {
        FlushPendingQuickConfigSave();
        if (_preferencesWindow is { IsLoaded: true })
        {
            _preferencesWindow.SelectTab(initialTabIndex);
            WindowPlacementHelper.FocusExistingWindow(_preferencesWindow);
            return;
        }

        var prevMods = _configService.Current.HotkeyModifiers;
        var prevVk = _configService.Current.HotkeyVirtualKey;

        bool openWirelessAfter = false;
        bool openShortcutsAfter = false;

        var dlg = new PreferencesWindow(_configService, _processService, initialTabIndex);
        WindowPlacementHelper.PositionCenteredOnReferenceOrScreen(dlg, this);
        _preferencesWindow = dlg;

        dlg.OpenWirelessWizardRequested += () =>
        {
            openWirelessAfter = true;
            dlg.Close();
        };
        dlg.OpenShortcutCustomizerRequested += () =>
        {
            openShortcutsAfter = true;
            dlg.Close();
        };
        dlg.Closed += (_, _) =>
        {
            if (ReferenceEquals(_preferencesWindow, dlg))
            {
                _preferencesWindow = null;
            }

            if (_isExplicitExit)
            {
                return;
            }

            if (dlg.IsSaved)
            {
                SyncUiFromConfig(initialLoad: false);
                var cfg = _configService.Current;
                SyncGlobalHotkeyState(logChanges: cfg.HotkeyModifiers != prevMods || cfg.HotkeyVirtualKey != prevVk);
                SyncShortcutHookConfiguration();

                if (_processService.IsRunning)
                {
                    _pendingLiveModeRestart = true;
                }

                _ = RefreshTargetDevicesComboAsync();
                RefreshRuntimeIndicators();
            }
            else
            {
                SyncUiFromConfig(initialLoad: false);
            }

            if (openWirelessAfter)
            {
                OpenWirelessSetupDialog();
            }
            else if (openShortcutsAfter)
            {
                OpenShortcutCustomizerDialog();
            }
        };

        dlg.Show();
    }

    private void OpenWirelessSetupDialog()
    {
        FlushPendingQuickConfigSave();
        if (_wirelessSetupWindow is { IsLoaded: true })
        {
            WindowPlacementHelper.FocusExistingWindow(_wirelessSetupWindow);
            return;
        }

        var dlg = new WirelessSetupWindow(_configService, _processService, _wirelessService);
        WindowPlacementHelper.PositionCenteredOnReferenceOrScreen(dlg, this);
        _wirelessSetupWindow = dlg;

        dlg.ConnectionStateUpdated += () =>
        {
            if (!_isExplicitExit)
            {
                _ = RefreshTargetDevicesComboAsync();
                RefreshRuntimeIndicators();
            }
        };
        dlg.Closed += (_, _) =>
        {
            if (ReferenceEquals(_wirelessSetupWindow, dlg))
            {
                _wirelessSetupWindow = null;
            }

            if (!_isExplicitExit && dlg.ConnectionChanged)
            {
                _ = RefreshTargetDevicesComboAsync();
                RefreshRuntimeIndicators();
            }
        };

        dlg.Show();
    }

    private IntPtr ResolveRunningScrcpyHwndForGracefulClose()
    {
        if (_activeVideoScrcpyHwnd != IntPtr.Zero)
        {
            return _activeVideoScrcpyHwnd;
        }
        if (_activeSessionScrcpyHwnd != IntPtr.Zero)
        {
            return _activeSessionScrcpyHwnd;
        }
        var pid = _processService.ActiveProcessId;
        return pid is > 0 ? _win32Service.FindScrcpyWindowHandle(pid.Value) : IntPtr.Zero;
    }

    private async Task ExecuteStartOrStopAsync()
    {
        FlushPendingQuickConfigSave();
        StartStopButton.IsEnabled = false;
        try
        {
            if (_processService.IsRunning)
            {
                FooterStatusText.Text = LocalizationManager.Tr("Stopping session…", "Menghentikan sesi…");
                _windowAttachCts?.Cancel();
                var knownHwnd = ResolveRunningScrcpyHwndForGracefulClose();
                await _win32Service.ReleaseControlIfActiveAsync();
                ClearAttachedVideoState();
                _win32Service.ResetControlState();
                await _processService.StopScrcpyAsync(knownHwnd);
                ApplyStageAndLogLayout();
            }
            else
            {
                if (!ScrcpyConfigValidator.ValidateConfiguration(_configService.Current, out var err))
                {
                    InfoDialogWindow.ShowInfo(
                        this,
                        LocalizationManager.Tr("Invalid Mode Combination", "Kombinasi Mode Tidak Valid"),
                        LocalizationManager.Tr("Check your scrcpy mode settings", "Periksa pengaturan mode scrcpy"),
                        err,
                        _configService.Current.Theme);
                    return;
                }

                FooterStatusText.Text = LocalizationManager.Tr("Starting session…", "Memulai sesi…");
                var (ok, msg) = await _processService.StartScrcpyAsync();
                if (!ok)
                {
                    if (IsVisible)
                    {
                        InfoDialogWindow.ShowInfo(
                            this,
                            LocalizationManager.Tr("Connection Failed", "Koneksi Gagal"),
                            LocalizationManager.Tr("Could not start the scrcpy session", "Tidak dapat memulai sesi scrcpy"),
                            msg,
                            _configService.Current.Theme);
                    }
                    else
                    {
                        _trayManager.ShowBalloonNotification(
                            LocalizationManager.Tr("ScrcpyDeck — Connection Failed", "ScrcpyDeck — Koneksi Gagal"),
                            msg);
                    }
                }
            }
        }
        finally
        {
            StartStopButton.IsEnabled = true;
            RefreshRuntimeIndicators();
        }
    }

    private async Task ExecuteRestartAsync()
    {
        FlushPendingQuickConfigSave();
        RefreshOrRestartButton.IsEnabled = false;
        try
        {
            if (_processService.IsRunning)
            {
                if (!ScrcpyConfigValidator.ValidateConfiguration(_configService.Current, out var err))
                {
                    InfoDialogWindow.ShowInfo(
                        this,
                        LocalizationManager.Tr("Invalid Mode Combination", "Kombinasi Mode Tidak Valid"),
                        LocalizationManager.Tr("Check your scrcpy mode settings", "Periksa pengaturan mode scrcpy"),
                        err,
                        _configService.Current.Theme);
                    return;
                }

                FooterStatusText.Text = LocalizationManager.Tr("Applying new mode profile…", "Menerapkan kombinasi mode baru…");
                _windowAttachCts?.Cancel();
                var knownHwnd = ResolveRunningScrcpyHwndForGracefulClose();
                await _win32Service.ReleaseControlIfActiveAsync();
                ClearAttachedVideoState();
                _win32Service.ResetControlState();
                await _processService.StopScrcpyAsync(knownHwnd);
                ApplyStageAndLogLayout();
                await _processService.StartScrcpyAsync();
            }
            else
            {
                UpdateComputerIdentityHeader();
                await RefreshTargetDevicesComboAsync();
                _processService.AppendLog("INFO", LocalizationManager.Tr("ADB device list refreshed.", "Daftar perangkat ADB diperbarui."));
            }
        }
        finally
        {
            RefreshOrRestartButton.IsEnabled = true;
            RefreshRuntimeIndicators();
        }
    }

    private async Task ExecuteToggleAndroidControlAsync()
    {
        if (!IsCustomHotkeyEnabledForCurrentMode())
        {
            return;
        }

        var pid = _processService.ActiveProcessId;
        var hideOnRelease = _configService.Current.HideScrcpyWindowOnRelease;
        var (ok, _, msg) = await _win32Service.ToggleAndroidControlAsync(
            pid,
            _runningSessionIsNoVideo,
            _runningSessionUsesUhidMouse,
            hideOnRelease);
        _processService.AppendLog(ok ? "HOTKEY" : "WARN", msg);
        RefreshRuntimeIndicators();
    }

    private async Task SendAndroidNavigationKeyAsync(string keyEventCode)
    {
        List<string> args = ScrcpyCommandBuilder.BuildAdbTargetPrefix(_configService.Current);
        args.AddRange(["shell", "input", "keyevent", keyEventCode]);
        await _processService.RunAdbAsync(args, timeoutMs: 5000, logCommand: false);
    }

    private void OnProcessLogReceived(string line) => _logBuffer.Append(line);

    private void FlushLogsToUi()
    {
        if (LogSectionContainer.Visibility == Visibility.Visible)
        {
            string filter = LogSearchBox.Visibility == Visibility.Visible
                ? LogSearchBox.Text.Trim()
                : string.Empty;

            ConsoleOutputBox.Text = _logBuffer.GetJoinedText(filter);
            ConsoleOutputBox.ScrollToEnd();
        }

        if (_detachedLogWindow is not null)
        {
            _detachedLogWindow.UpdateLogs(_logBuffer.GetSnapshot());
        }
    }

    private void HideToSystemTray(bool showBalloon = true)
    {
        Hide();

        if (showBalloon && !_trayHintShown)
        {
            _trayHintShown = true;
            string hk = Win32WindowHelper.FormatHotkeyText(
                _configService.Current.HotkeyModifiers,
                _configService.Current.HotkeyVirtualKey);
            _trayManager.ShowBalloonNotification(
                LocalizationManager.Tr("ScrcpyDeck is Running in System Tray", "ScrcpyDeck Berjalan di System Tray"),
                LocalizationManager.Tr(
                    $"Press {hk} to switch Android/PC control, or right-click the tray icon.",
                    $"Tekan {hk} untuk beralih kontrol Android/PC, atau klik kanan ikon tray."));
        }
    }

    public void RestoreFromTray()
    {
        ShowInTaskbar = _configService.Current.DisplayMode == DisplayBarMode.TaskbarAndTray;
        Show();
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Win32WindowHelper.ForceForegroundWindow(_mainWindowHwnd);
        Activate();
        Focus();

        var ownedVisibleDialog = OwnedWindows.OfType<Window>().LastOrDefault(w => w.IsVisible);
        if (ownedVisibleDialog is not null)
        {
            ownedVisibleDialog.Activate();
        }
    }

    private bool TryBlockCloseForOpenPopups(bool invokedFromTray)
    {
        List<Window> openPopups = WindowPlacementHelper.GetOpenBlockingPopups();
        if (openPopups.Count == 0)
        {
            return false;
        }

        Window targetPopup = openPopups[^1];
        WindowPlacementHelper.FocusAndFlashPopup(targetPopup);

        string title = string.IsNullOrWhiteSpace(targetPopup.Title)
            ? LocalizationManager.Tr("Pop-up Window", "Jendela Pop-up")
            : targetPopup.Title;

        string message = openPopups.Count == 1
            ? LocalizationManager.Tr(
                $"Close \"{title}\" first before closing ScrcpyDeck.",
                $"Tutup \"{title}\" terlebih dahulu sebelum menutup ScrcpyDeck.")
            : LocalizationManager.Tr(
                $"Close all {openPopups.Count} open pop-up windows first (e.g. \"{title}\") before closing ScrcpyDeck.",
                $"Tutup semua {openPopups.Count} jendela pop-up terlebih dahulu (mis. \"{title}\") sebelum menutup ScrcpyDeck.");

        _blockedCloseFooterShown = true;
        FooterStatusText.Text = message;
        FooterStatusText.Foreground = (Brush)FindResource("WarningBrush");
        _processService.AppendLog("WARN", message);

        if (invokedFromTray)
        {
            _trayManager.ShowBalloonNotification(
                LocalizationManager.Tr("Close Pop-up Windows First", "Tutup Jendela Pop-up Terlebih Dahulu"),
                message);
        }

        return true;
    }

    private async Task ShutdownApplicationCleanlyAsync()
    {
        if (_isExplicitExit)
        {
            return;
        }

        if (TryBlockCloseForOpenPopups(invokedFromTray: !IsVisible))
        {
            return;
        }

        _isExplicitExit = true;
        FlushPendingQuickConfigSave();
        LocalizationManager.LanguageChanged -= OnLanguageChangedHandler;
        _windowAttachCts?.Cancel();
        var knownHwnd = ResolveRunningScrcpyHwndForGracefulClose();
        _shortcutHookService.Uninstall();
        await _win32Service.ReleaseControlIfActiveAsync();
        ClearAttachedVideoState();
        CloseDetachedAndroidWindowSafely();
        CloseDetachedLogWindowSafely();
        if (Application.Current is not null)
        {
            foreach (var win in Application.Current.Windows.OfType<Window>().Where(w => !ReferenceEquals(w, this)).ToList())
            {
                try
                {
                    win.Close();
                }
                catch
                {
                    // Ignored
                }
            }
        }
        _win32Service.UnregisterGlobalHotkey();
        await _processService.StopScrcpyAsync(knownHwnd);
        _trayManager.Dispose();

        Close();
        Application.Current?.Shutdown();
    }

    private void OnOperationModeQuickChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressUiEvents)
        {
            return;
        }

        if (Enum.TryParse<ScrcpyOperationMode>(UiControlHelpers.GetSelectedTag(OperationModeQuickCombo, "NoVideo"), out var newMode))
        {
            var cfg = _configService.Current;
            var prevVideoExpected = cfg.IsVideoDisplayExpected;

            cfg.OperationMode = newMode;
            cfg.NoVideo = newMode == ScrcpyOperationMode.NoVideo;
            _configService.Save();

            UpdateModeCardContextualControls(cfg);

            if (_processService.IsRunning)
            {
                _pendingLiveModeRestart = true;
            }
            else
            {
                SyncGlobalHotkeyState(logChanges: false);
                if (prevVideoExpected != cfg.IsVideoDisplayExpected)
                {
                    ApplyStageAndLogLayout();
                }
            }

            RefreshRuntimeIndicators();
        }
    }

    private void OnCameraQuickFacingChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressUiEvents)
        {
            return;
        }

        var cfg = _configService.Current;
        cfg.CameraFacing = UiControlHelpers.GetSelectedTag(CameraQuickFacingCombo, "back");
        if (cfg.CameraFacing != "any")
        {
            cfg.CameraId = string.Empty;
        }
        _configService.Save();

        if (_processService.IsRunning)
        {
            _pendingLiveModeRestart = true;
        }
        RefreshRuntimeIndicators();
    }

    private void OnQuickInlineOptionTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppressUiEvents)
        {
            return;
        }

        _hasPendingQuickInlineSave = true;
        _quickInlineSaveTimer.Stop();
        _quickInlineSaveTimer.Start();

        if (_processService.IsRunning && !_pendingLiveModeRestart)
        {
            _pendingLiveModeRestart = true;
            RefreshRuntimeIndicators();
        }
    }

    private void FlushPendingQuickConfigSave()
    {
        _quickInlineSaveTimer.Stop();
        if (!_hasPendingQuickInlineSave)
        {
            return;
        }

        _hasPendingQuickInlineSave = false;
        AppConfig cfg = _configService.Current;
        cfg.VirtualDisplaySpec = VdQuickSpecBox.Text.Trim();
        cfg.StartApp = VdQuickAppBox.Text.Trim();
        cfg.CameraSize = CameraQuickSizeBox.Text.Trim();
        cfg.RecordFilePath = RecordQuickPathBox.Text.Trim();
        _configService.Save();
    }

    private void OnBrowseQuickRecordClicked(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog
        {
            Title = LocalizationManager.Tr("Save scrcpy Recording File", "Simpan File Rekaman scrcpy"),
            FileName = $"ScrcpyDeck_{DateTime.Now:yyyyMMdd_HHmmss}.mp4",
            Filter = "MP4 Video (*.mp4)|*.mp4|MKV Video (*.mkv)|*.mkv|M4A Audio (*.m4a)|*.m4a|Opus Audio (*.opus)|*.opus|FLAC Audio (*.flac)|*.flac|WAV Audio (*.wav)|*.wav"
        };

        if (dlg.ShowDialog(this) == true)
        {
            RecordQuickPathBox.Text = dlg.FileName;
        }
    }

    private void OnCombinableModeChanged(object sender, RoutedEventArgs e)
    {
        if (_suppressUiEvents)
        {
            return;
        }

        var cfg = _configService.Current;
        var prevVideoExpected = cfg.IsVideoDisplayExpected;

        cfg.EnableRecording = RecordQuickCheck.IsChecked == true;
        cfg.ReadOnlyNoControl = ReadOnlyQuickCheck.IsChecked == true;
        cfg.FlexDisplay = FlexDisplayQuickCheck.IsChecked == true;
        cfg.CameraTorch = CameraQuickTorchCheck.IsChecked == true;

        bool noPlayback = NoPlaybackQuickCheck.IsChecked == true;
        if (sender == NoPlaybackQuickCheck)
        {
            cfg.NoVideoPlayback = noPlayback;
            cfg.NoAudioPlayback = noPlayback;
        }

        cfg.NoAudio = NoAudioModeCheck.IsChecked == true;
        cfg.GamepadEnabled = GamepadModeCheck.IsChecked == true;
        cfg.UseUhidKeyboard = UhidKeyboardModeCheck.IsChecked == true;
        cfg.UseUhidMouse = UhidMouseModeCheck.IsChecked == true;
        cfg.TurnScreenOff = TurnScreenOffModeCheck.IsChecked == true;
        cfg.StayAwake = StayAwakeModeCheck.IsChecked == true;
        _configService.Save();

        UpdateModeCardContextualControls(cfg);

        if (_processService.IsRunning)
        {
            _pendingLiveModeRestart = true;
        }
        else
        {
            SyncGlobalHotkeyState(logChanges: false);
            if (prevVideoExpected != cfg.IsVideoDisplayExpected)
            {
                ApplyStageAndLogLayout();
            }
        }

        RefreshRuntimeIndicators();
    }

    private void OnTargetDeviceSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressUiEvents)
        {
            return;
        }

        var idx = TargetDeviceCombo.SelectedIndex;
        if (idx < 0 || idx >= _targetEntries.Count)
        {
            return;
        }

        var chosen = _targetEntries[idx];
        _configService.Current.ConnectionMode = chosen.Mode;
        if (chosen.Mode == ConnectionTargetMode.AutoOrSerial)
        {
            _configService.Current.SelectedDeviceSerial = chosen.SerialOrEndpoint;
        }
        else
        {
            _configService.Current.LastTcpIpEndpoint = chosen.SerialOrEndpoint;
        }

        _configService.Save();
    }

    private async void OnStartStopClicked(object sender, RoutedEventArgs e) => await ExecuteStartOrStopAsync();
    private async void OnRefreshOrRestartClicked(object sender, RoutedEventArgs e) => await ExecuteRestartAsync();
    private async void OnToggleControlClicked(object sender, RoutedEventArgs e) => await ExecuteToggleAndroidControlAsync();

    private async void OnAndroidBackClicked(object sender, RoutedEventArgs e) => await SendAndroidNavigationKeyAsync("KEYCODE_BACK");
    private async void OnAndroidHomeClicked(object sender, RoutedEventArgs e) => await SendAndroidNavigationKeyAsync("KEYCODE_HOME");
    private async void OnAndroidAppSwitchClicked(object sender, RoutedEventArgs e) => await SendAndroidNavigationKeyAsync("KEYCODE_APP_SWITCH");

    private async void OnCameraTorchOnClicked(object sender, RoutedEventArgs e) =>
        await _shortcutHookService.TriggerScrcpyActionAsync(ScrcpyShortcutAction.CameraTorchOn);

    private async void OnCameraTorchOffClicked(object sender, RoutedEventArgs e) =>
        await _shortcutHookService.TriggerScrcpyActionAsync(ScrcpyShortcutAction.CameraTorchOff);

    private async void OnCameraZoomInClicked(object sender, RoutedEventArgs e) =>
        await _shortcutHookService.TriggerScrcpyActionAsync(ScrcpyShortcutAction.CameraZoomIn);

    private async void OnCameraZoomOutClicked(object sender, RoutedEventArgs e) =>
        await _shortcutHookService.TriggerScrcpyActionAsync(ScrcpyShortcutAction.CameraZoomOut);

    private void OnOpenPreferencesPopupClicked(object sender, RoutedEventArgs e) => OpenPreferencesDialog();
    private void OnOpenShortcutCustomizerPopupClicked(object sender, RoutedEventArgs e) => OpenShortcutCustomizerDialog();
    private void OnOpenWirelessPopupClicked(object sender, RoutedEventArgs e) => OpenWirelessSetupDialog();

    private void OnMenuShowLogToggled(object sender, RoutedEventArgs e)
    {
        if (_suppressUiEvents) return;

        var show = MenuShowLogItem.IsChecked;
        _configService.Current.ShowConsoleLog = show;
        _configService.Save();
        if (!show && IsLogDetached)
        {
            CloseDetachedLogWindowSafely();
        }
        ApplyStageAndLogLayout();
    }

    private void OnMenuDetachLogToggled(object sender, RoutedEventArgs e)
    {
        if (_suppressUiEvents) return;

        if (MenuDetachLogItem.IsChecked) DetachLogToWindow();
        else DockLogToMain(windowAlreadyClosing: false);
    }

    private void OnMenuDetachVideoToggled(object sender, RoutedEventArgs e)
    {
        if (_suppressUiEvents) return;

        if (MenuDetachVideoItem.IsChecked) DetachAndroidDisplayToWindow();
        else DockAndroidDisplayToMain(windowAlreadyClosing: false);
    }

    private void OnDetachAndroidDisplayClicked(object sender, RoutedEventArgs e) => DetachAndroidDisplayToWindow();
    private void OnDockAndroidDisplayClicked(object sender, RoutedEventArgs e) => DockAndroidDisplayToMain(windowAlreadyClosing: false);

    private void OnFocusDetachedAndroidDisplayClicked(object sender, RoutedEventArgs e)
    {
        if (_detachedAndroidWindow is null) return;
        if (_detachedAndroidWindow.WindowState == WindowState.Minimized) _detachedAndroidWindow.WindowState = WindowState.Normal;
        _detachedAndroidWindow.Activate();
    }

    private void OnFullscreenAndroidDisplayClicked(object sender, RoutedEventArgs e) => ToggleFullscreenAndroidDisplay();
    private void OnDetachLogClicked(object sender, RoutedEventArgs e) => DetachLogToWindow();
    private void OnDockLogClicked(object sender, RoutedEventArgs e) => DockLogToMain(windowAlreadyClosing: false);

    private void OnFocusDetachedLogClicked(object sender, RoutedEventArgs e)
    {
        if (_detachedLogWindow is null) return;
        if (_detachedLogWindow.WindowState == WindowState.Minimized) _detachedLogWindow.WindowState = WindowState.Normal;
        _detachedLogWindow.Activate();
    }

    private void OnVideoResizeDragDelta(object sender, DragDeltaEventArgs e)
    {
        var current = double.IsNaN(EmbeddedVideoStageCard.Height) ? EmbeddedVideoStageCard.ActualHeight : EmbeddedVideoStageCard.Height;
        EmbeddedVideoStageCard.Height = Math.Clamp(current + e.VerticalChange, MinVideoPanelHeight, MaxVideoPanelHeight);
        EmbeddedVideoHost.RefreshViewportClip();
    }

    private void OnVideoResizeDragCompleted(object sender, DragCompletedEventArgs e)
    {
        _configService.Current.VideoPanelHeight = Math.Clamp(EmbeddedVideoStageCard.Height, MinVideoPanelHeight, MaxVideoPanelHeight);
        _configService.Save();
        EmbeddedVideoHost.RefreshViewportClip();
    }

    private void OnVideoResizeDoubleClick(object sender, MouseButtonEventArgs e)
    {
        EmbeddedVideoStageCard.Height = DefaultVideoPanelHeight;
        _configService.Current.VideoPanelHeight = DefaultVideoPanelHeight;
        _configService.Save();
        EmbeddedVideoHost.RefreshViewportClip();
    }

    private void OnLogResizeDragDelta(object sender, DragDeltaEventArgs e)
    {
        var current = double.IsNaN(LogSectionGrid.Height) ? LogSectionGrid.ActualHeight : LogSectionGrid.Height;
        LogSectionGrid.Height = Math.Clamp(current + e.VerticalChange, MinLogPanelHeight, MaxLogPanelHeight);
    }

    private void OnLogResizeDragCompleted(object sender, DragCompletedEventArgs e)
    {
        _configService.Current.LogPanelHeight = Math.Clamp(LogSectionGrid.Height, MinLogPanelHeight, MaxLogPanelHeight);
        _configService.Save();
    }

    private void OnLogResizeDoubleClick(object sender, MouseButtonEventArgs e)
    {
        LogSectionGrid.Height = DefaultLogPanelHeight;
        _configService.Current.LogPanelHeight = DefaultLogPanelHeight;
        _configService.Save();
    }

    private void OnMainScrollChanged(object sender, ScrollChangedEventArgs e) => EmbeddedVideoHost.RefreshViewportClip();
    private void OnMainScrollViewerSizeChanged(object sender, SizeChangedEventArgs e) => EmbeddedVideoHost.RefreshViewportClip();

    private void OnConsolePreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        bool canScrollUp = ConsoleOutputBox.VerticalOffset > 0.5;
        bool canScrollDown = ConsoleOutputBox.ExtentHeight > ConsoleOutputBox.ViewportHeight + 1 &&
                             ConsoleOutputBox.VerticalOffset + ConsoleOutputBox.ViewportHeight < ConsoleOutputBox.ExtentHeight - 0.5;

        bool scrollingUp = e.Delta > 0;
        if ((scrollingUp && !canScrollUp) || (!scrollingUp && !canScrollDown))
        {
            e.Handled = true;
            MainContentScrollViewer.ScrollToVerticalOffset(MainContentScrollViewer.VerticalOffset - (e.Delta * 0.45));
        }
    }

    private void OnMainWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (!IsVideoViewEnabled() || _processService.IsRunning)
        {
            // While scrcpy is running, ScrcpyShortcutHookService handles both default and custom Fullscreen shortcuts
            return;
        }

        var fsBinding = _configService.Current.GetShortcutBinding(ScrcpyShortcutAction.Fullscreen);
        if (!fsBinding.Enabled)
        {
            return;
        }

        if (!fsBinding.UseCustom)
        {
            if (e.Key == Key.F11)
            {
                e.Handled = true;
                ToggleFullscreenAndroidDisplay();
            }
            return;
        }

        Key key = e.Key == Key.System ? e.SystemKey : e.Key;
        uint mods = Win32WindowHelper.ToWin32Modifiers(Keyboard.Modifiers);
        uint vk = (uint)KeyInterop.VirtualKeyFromKey(key);
        if (vk == fsBinding.VirtualKey && mods == fsBinding.Modifiers)
        {
            e.Handled = true;
            ToggleFullscreenAndroidDisplay();
        }
    }

    private void OnSwitchDarkThemeClicked(object sender, RoutedEventArgs e) => ApplySelectedTheme(AppThemeMode.Dark);
    private void OnSwitchLightThemeClicked(object sender, RoutedEventArgs e) => ApplySelectedTheme(AppThemeMode.Light);

    private void ApplySelectedTheme(AppThemeMode mode)
    {
        _configService.Current.Theme = mode;
        _configService.Save();
        SyncUiFromConfig(initialLoad: false);
    }

    private void OnToggleLogSearchClicked(object sender, RoutedEventArgs e)
    {
        if (LogSearchBox.Visibility == Visibility.Visible)
        {
            LogSearchBox.Clear();
            LogSearchBox.Visibility = Visibility.Collapsed;
            FlushLogsToUi();
        }
        else
        {
            LogSearchBox.Visibility = Visibility.Visible;
            LogSearchBox.Focus();
        }
    }

    private void OnLogSearchTextChanged(object sender, TextChangedEventArgs e) => FlushLogsToUi();

    private void OnCopyCliCommandClicked(object sender, RoutedEventArgs e)
    {
        FlushPendingQuickConfigSave();
        try
        {
            List<string> args = ScrcpyCommandBuilder.BuildScrcpyArguments(_configService.Current);
            var cli = ScrcpyCommandBuilder.SerializeWindowsCommandLine("scrcpy", args);
            Clipboard.SetText(cli);
            _processService.AppendLog("INFO", LocalizationManager.Tr(
                $"Active parameters copied: {cli}",
                $"Parameter aktif disalin: {cli}"));
        }
        catch
        {
            // Ignored
        }
    }

    private void OnShowShortcutsPopupClicked(object sender, RoutedEventArgs e)
    {
        var cfg = _configService.Current;
        var hk = Win32WindowHelper.FormatHotkeyText(cfg.HotkeyModifiers, cfg.HotkeyVirtualKey);
        var modReadable = ScrcpyShortcutCatalog.FormatShortcutModReadable(cfg.ScrcpyShortcutMod);

        var sb = new StringBuilder();
        sb.AppendLine($"• Global Toggle : {hk}");
        sb.AppendLine(LocalizationManager.Tr(
            $"• Primary Shortcut Keys : {modReadable}",
            $"• Tombol Kombinasi Utama : {modReadable}"));
        sb.AppendLine(LocalizationManager.Tr(
            $"• Mouse Buttons : {(string.IsNullOrWhiteSpace(cfg.MouseBind) ? "scrcpy automatic default" : cfg.MouseBind)}",
            $"• Tombol Mouse : {(string.IsNullOrWhiteSpace(cfg.MouseBind) ? "Otomatis bawaan scrcpy" : cfg.MouseBind)}"));
        sb.AppendLine();
        sb.AppendLine(LocalizationManager.Tr(
            "scrcpy Shortcuts — change via Edit → Customize scrcpy Shortcuts…:",
            "Daftar Pintasan scrcpy — ubah lewat Edit → Kustomisasi Hotkey scrcpy…:"));

        foreach (var def in ScrcpyShortcutCatalog.All)
        {
            var binding = cfg.GetShortcutBinding(def.Action);
            string keyLabel = !binding.Enabled
                ? LocalizationManager.Tr("Disabled", "Nonaktif")
                : binding.UseCustom && binding.VirtualKey != 0
                    ? LocalizationManager.Tr(
                        $"{Win32WindowHelper.FormatHotkeyText(binding.Modifiers, binding.VirtualKey)} — Custom",
                        $"{Win32WindowHelper.FormatHotkeyText(binding.Modifiers, binding.VirtualKey)} — Kustom")
                    : ScrcpyShortcutCatalog.FormatDefaultWithMod(def, cfg.ScrcpyShortcutMod);
            sb.AppendLine($"• {def.DisplayName} : {keyLabel}");
        }

        InfoDialogWindow.ShowInfo(
            this,
            LocalizationManager.Tr("Keyboard & Mouse Shortcuts", "Pintasan Keyboard & Mouse"),
            LocalizationManager.Tr($"Active Shortcuts — ScrcpyDeck & scrcpy {BundledEngineService.BundledVersionTag}", $"Pintasan Aktif — ScrcpyDeck & scrcpy {BundledEngineService.BundledVersionTag}"),
            sb.ToString().TrimEnd(),
            cfg.Theme);
    }

    private void OnShowAboutPopupClicked(object sender, RoutedEventArgs e)
    {
        InfoDialogWindow.ShowInfo(
            this,
            LocalizationManager.Get("Str_About_Title"),
            LocalizationManager.Get("Str_About_Heading"),
            LocalizationManager.Get("Str_About_Body"),
            _configService.Current.Theme,
            secondaryActionText: LocalizationManager.Get("Str_About_ViewLicensesBtn"),
            secondaryAction: ShowLicensesPopup);
    }

    private void ShowLicensesPopup()
    {
        InfoDialogWindow.ShowRichDocument(
            this,
            LocalizationManager.Get("Str_Licenses_Title"),
            LocalizationManager.Get("Str_Licenses_Heading"),
            LicenseDocumentBuilder.BuildLicensesDocument(),
            _configService.Current.Theme);
    }

    private void OnWindowStateChanged(object? sender, EventArgs e)
    {
        if (WindowState == WindowState.Minimized)
        {
            var cfg = _configService.Current;
            if (cfg.MinimizeToTray || cfg.DisplayMode == DisplayBarMode.SystemTrayOnly)
            {
                HideToSystemTray();
            }
        }
    }

    private async void OnWindowClosing(object? sender, CancelEventArgs e)
    {
        if (_isExplicitExit)
        {
            return;
        }

        if (TryBlockCloseForOpenPopups(invokedFromTray: false))
        {
            e.Cancel = true;
            return;
        }

        var cfg = _configService.Current;
        if (cfg.MinimizeToTray || cfg.DisplayMode == DisplayBarMode.SystemTrayOnly)
        {
            e.Cancel = true;
            HideToSystemTray();
            return;
        }

        e.Cancel = true;
        await ShutdownApplicationCleanlyAsync();
    }

    private void OnHideToTrayClicked(object sender, RoutedEventArgs e) => HideToSystemTray();
    private async void OnExplicitExitClicked(object sender, RoutedEventArgs e) => await ShutdownApplicationCleanlyAsync();

    private void OnCopyLogsClicked(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(ConsoleOutputBox.Text))
            {
                Clipboard.SetText(ConsoleOutputBox.Text);
            }
        }
        catch
        {
            // Ignored
        }
    }

    private void OnClearLogsClicked(object sender, RoutedEventArgs e) => ClearAllLogs();
}
