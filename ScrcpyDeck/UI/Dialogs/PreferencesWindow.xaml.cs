using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;
using ScrcpyDeck.Interop;
using ScrcpyDeck.Models;
using ScrcpyDeck.Services;
using ScrcpyDeck.UI.Controls;
using ScrcpyDeck.Validation;

namespace ScrcpyDeck.UI.Dialogs;

public partial class PreferencesWindow : Window
{
    private readonly ConfigService _configService;
    private readonly ScrcpyProcessService? _processService;
    private readonly AppThemeMode _initialTheme;
    private readonly AppLanguage _initialLanguage;

    private uint _draftHotkeyMods;
    private uint _draftHotkeyVk;
    private bool _isRecordingHotkey;
    private bool _suppressThemePreview;
    private bool _suppressLanguagePreview;
    private bool _saved;

    public event Action? OpenWirelessWizardRequested;
    public event Action? OpenShortcutCustomizerRequested;

    public PreferencesWindow(ConfigService configService, ScrcpyProcessService? processService = null, int initialTabIndex = 0)
    {
        InitializeComponent();

        _configService = configService;
        _processService = processService;
        _initialTheme = configService.Current.Theme;
        _initialLanguage = configService.Current.Language;

        InputFilterHelper.AttachIpPortFilter(LastTcpIpBox);
        InputFilterHelper.AttachDigitsOnlyFilter(VideoBufferBox, maxLength: 6);
        InputFilterHelper.AttachDigitsOnlyFilter(AudioBufferBox, maxLength: 6);
        InputFilterHelper.AttachDigitsOnlyFilter(AudioOutBufferBox, maxLength: 6);
        InputFilterHelper.AttachDigitsOnlyFilter(TimeLimitBox, maxLength: 7);
        InputFilterHelper.AttachDigitsOnlyFilter(ScreenOffTimeoutBox, maxLength: 7);
        InputFilterHelper.AttachDigitsOnlyFilter(TunnelPortBox, maxLength: 5);

        SourceInitialized += (_, _) => ApplyWindowTitleBarTheme(_configService.Current.Theme);

        LoadFromConfig(_configService.Current);
        if (initialTabIndex >= 0 && initialTabIndex < MainTabs.Items.Count)
        {
            MainTabs.SelectedIndex = initialTabIndex;
        }
    }

    public bool IsSaved => _saved;

    public void SelectTab(int tabIndex)
    {
        if (tabIndex >= 0 && tabIndex < MainTabs.Items.Count)
        {
            MainTabs.SelectedIndex = tabIndex;
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        if (!_saved && ThemeCombo.SelectedIndex == 1 != (_initialTheme == AppThemeMode.Light))
        {
            ThemeManager.ApplyTheme(_initialTheme);
        }
        if (!_saved && LocalizationManager.CurrentLanguage != _initialLanguage)
        {
            LocalizationManager.ApplyLanguage(_initialLanguage);
        }

        base.OnClosed(e);
    }

    private void ApplyWindowTitleBarTheme(AppThemeMode mode)
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        Win32WindowHelper.ApplyImmersiveDarkTitleBar(hwnd, mode == AppThemeMode.Dark);
    }

    private void LoadFromConfig(AppConfig cfg)
    {
        cfg.NormalizeAndSync();

        _suppressLanguagePreview = true;
        LanguageCombo.SelectedIndex = cfg.Language == AppLanguage.Indonesian ? 1 : 0;
        _suppressLanguagePreview = false;

        _suppressThemePreview = true;
        ThemeCombo.SelectedIndex = cfg.Theme == AppThemeMode.Light ? 1 : 0;
        _suppressThemePreview = false;

        // Tab 1: General
        _draftHotkeyMods = cfg.HotkeyModifiers;
        _draftHotkeyVk = cfg.HotkeyVirtualKey;
        HotkeyRecorderBox.Text = Win32WindowHelper.FormatHotkeyText(_draftHotkeyMods, _draftHotkeyVk);
        RecordHotkeyButton.SetResourceReference(ContentControl.ContentProperty, "Str_Pref_RecordBtn");
        HotkeyHintText.SetResourceReference(TextBlock.TextProperty, "Str_Pref_HotkeyHint");
        HotkeyHintText.SetResourceReference(TextBlock.ForegroundProperty, "TextMutedBrush");
        UiControlHelpers.SelectComboByTag(VerbosityCombo, cfg.Verbosity, fallbackIndex: 0);
        StartInFullscreenCheck.IsChecked = cfg.StartInFullscreen;
        HideWindowOnReleaseCheck.IsChecked = cfg.HideScrcpyWindowOnRelease;
        StayAwakeCheck.IsChecked = cfg.StayAwake;

        // Tab 2: Video
        UiControlHelpers.SelectComboByTag(OperationModeCombo, cfg.EffectiveOperationMode.ToString(), fallbackIndex: 0);
        DisplayIdBox.Text = cfg.DisplayId;
        MaxSizeCombo.Text = cfg.MaxSize > 0 ? cfg.MaxSize.ToString() : "0";
        VideoBitRateCombo.Text = cfg.VideoBitRate;
        MaxFpsCombo.Text = cfg.MaxFps;
        UiControlHelpers.SelectComboByTag(VideoCodecCombo, cfg.VideoCodec, fallbackIndex: 0);
        VideoEncoderBox.Text = cfg.VideoEncoder;
        VideoCodecOptionsBox.Text = cfg.VideoCodecOptions;
        CropBox.Text = cfg.Crop;
        CustomAngleBox.Text = cfg.CustomAngle;
        UiControlHelpers.SelectComboByTag(CaptureOrientationCombo, cfg.CaptureOrientation, fallbackIndex: 0);
        CaptureOrientationLockCheck.IsChecked = cfg.CaptureOrientationLock;
        UiControlHelpers.SelectComboByTag(DisplayOrientationCombo, cfg.DisplayOrientation, fallbackIndex: 0);
        UiControlHelpers.SelectComboByTag(RenderFitCombo, cfg.RenderFit, fallbackIndex: 0);
        UiControlHelpers.SelectComboByTag(HwDecCombo, cfg.HwDec, fallbackIndex: 0);
        UiControlHelpers.SelectComboByTag(RenderDriverCombo, cfg.RenderDriver, fallbackIndex: 0);
        VideoBufferBox.Text = cfg.VideoBufferMs > 0 ? cfg.VideoBufferMs.ToString() : "0";
        UiControlHelpers.SelectComboByTag(MinSizeAlignCombo, cfg.MinSizeAlignment.ToString(), fallbackIndex: 0);
        PrintFpsCheck.IsChecked = cfg.PrintFps;
        NoVideoPlaybackCheck.IsChecked = cfg.NoVideoPlayback;
        NoMipmapsCheck.IsChecked = cfg.NoMipmaps;
        NoDownsizeCheck.IsChecked = cfg.NoDownsizeOnError;
        IgnoreEncoderConstraintsCheck.IsChecked = cfg.IgnoreVideoEncoderConstraints;

        // Tab 3: Virtual Display & Camera
        VdSpecBox.Text = cfg.VirtualDisplaySpec;
        FlexDisplayCheck.IsChecked = cfg.FlexDisplay;
        StartAppBox.Text = cfg.StartApp;
        StartAppForceStopCheck.IsChecked = cfg.StartAppForceStop;
        StartAppFuzzyCheck.IsChecked = cfg.StartAppFuzzySearch;
        VdNameBox.Text = cfg.VirtualDisplayName;
        UiControlHelpers.SelectComboByTag(DisplayImePolicyCombo, cfg.DisplayImePolicy, fallbackIndex: 0);
        NoVdDecorationsCheck.IsChecked = cfg.NoVdSystemDecorations;
        NoVdDestroyContentCheck.IsChecked = cfg.NoVdDestroyContent;

        CameraIdBox.Text = cfg.CameraId;
        UiControlHelpers.SelectComboByTag(CameraFacingCombo, cfg.CameraFacing, fallbackIndex: 0);
        CameraSizeBox.Text = cfg.CameraSize;
        CameraArBox.Text = cfg.CameraAspectRatio;
        CameraFpsBox.Text = cfg.CameraFps;
        CameraZoomBox.Text = cfg.CameraZoom;
        CameraTorchCheck.IsChecked = cfg.CameraTorch;
        CameraHighSpeedCheck.IsChecked = cfg.CameraHighSpeed;

        // Tab 4: Audio & Record
        NoAudioCheck.IsChecked = cfg.NoAudio;
        AudioDupCheck.IsChecked = cfg.AudioDup;
        RequireAudioCheck.IsChecked = cfg.RequireAudio;
        NoAudioPlaybackCheck.IsChecked = cfg.NoAudioPlayback;
        UiControlHelpers.SelectComboByTag(AudioSourceCombo, cfg.AudioSource, fallbackIndex: 0);
        UiControlHelpers.SelectComboByTag(AudioCodecCombo, cfg.AudioCodec, fallbackIndex: 0);
        AudioBitRateBox.Text = cfg.AudioBitRate;
        AudioBufferBox.Text = cfg.AudioBufferMs > 0 ? cfg.AudioBufferMs.ToString() : "0";
        AudioOutBufferBox.Text = cfg.AudioOutputBufferMs > 0 ? cfg.AudioOutputBufferMs.ToString() : "0";
        AudioEncoderBox.Text = cfg.AudioEncoder;
        AudioCodecOptionsBox.Text = cfg.AudioCodecOptions;

        EnableRecordingCheck.IsChecked = cfg.EnableRecording;
        RecordPathBox.Text = cfg.RecordFilePath;
        UiControlHelpers.SelectComboByTag(RecordFormatCombo, cfg.RecordFormat, fallbackIndex: 0);
        UiControlHelpers.SelectComboByTag(RecordOrientationCombo, cfg.RecordOrientation, fallbackIndex: 0);
        TimeLimitBox.Text = cfg.TimeLimitSeconds > 0 ? cfg.TimeLimitSeconds.ToString() : "0";

        // Tab 5: Input & Device
        ReadOnlyCheck.IsChecked = cfg.ReadOnlyNoControl;
        GamepadCheck.IsChecked = cfg.GamepadEnabled;

        var kbTag = cfg.UseUhidKeyboard ? "uhid" : cfg.DisableKeyboardInput ? "disabled" : "sdk";
        UiControlHelpers.SelectComboByTag(KeyboardModeCombo, kbTag, fallbackIndex: 0);

        var mouseTag = cfg.UseUhidMouse ? "uhid" : cfg.DisableMouseInput ? "disabled" : "sdk";
        UiControlHelpers.SelectComboByTag(MouseModeCombo, mouseTag, fallbackIndex: 0);

        UiControlHelpers.SelectComboByTag(SdkKeyInjectCombo, cfg.KeyboardSdkInjectMode.ToString(), fallbackIndex: 0);
        MouseBindPrefBox.Text = cfg.MouseBind;
        NoKeyRepeatCheck.IsChecked = cfg.NoKeyRepeat;
        NoMouseHoverCheck.IsChecked = cfg.NoMouseHover;
        NoClipboardAutosyncCheck.IsChecked = cfg.NoClipboardAutosync;
        LegacyPasteCheck.IsChecked = cfg.LegacyPaste;
        ShowTouchesCheck.IsChecked = cfg.ShowTouches;

        TurnScreenOffCheck.IsChecked = cfg.TurnScreenOff;
        KeepActiveCheck.IsChecked = cfg.KeepActive;
        PowerOffOnCloseCheck.IsChecked = cfg.PowerOffOnClose;
        NoPowerOnCheck.IsChecked = cfg.NoPowerOn;
        DisableScreensaverCheck.IsChecked = cfg.DisableScreensaver;
        NoCleanupCheck.IsChecked = cfg.NoCleanup;
        KillAdbOnCloseCheck.IsChecked = cfg.KillAdbOnClose;
        ScreenOffTimeoutBox.Text = cfg.ScreenOffTimeoutSeconds > 0 ? cfg.ScreenOffTimeoutSeconds.ToString() : "0";
        PushTargetBox.Text = cfg.PushTarget;

        // Tab 6: Window & Network
        var trayOnly = cfg.DisplayMode == DisplayBarMode.SystemTrayOnly;
        TaskbarModeRadio.IsChecked = !trayOnly;
        TrayOnlyModeRadio.IsChecked = trayOnly;
        StartMinimizedCheck.IsChecked = cfg.StartMinimizedToTray;
        MinimizeToTrayCheck.IsChecked = cfg.MinimizeToTray;
        AlwaysOnTopCheck.IsChecked = cfg.AlwaysOnTop;

        ConnectionModeCombo.SelectedIndex = cfg.ConnectionMode == ConnectionTargetMode.WirelessTcpIp ? 1 : 0;
        UiControlHelpers.SelectComboByTag(DeviceSelectorCombo, cfg.DeviceSelector.ToString(), fallbackIndex: 0);
        LastTcpIpBox.Text = cfg.LastTcpIpEndpoint;
        PortRangeBox.Text = cfg.PortRange;
        TunnelHostBox.Text = cfg.TunnelHost;
        TunnelPortBox.Text = cfg.TunnelPort > 0 ? cfg.TunnelPort.ToString() : "0";
        ForceAdbForwardCheck.IsChecked = cfg.ForceAdbForward;

        // Tab 7: Advanced
        UseBundledEngineCheck.IsChecked = cfg.UseBundledEngine;
        ScrcpyPathBox.Text = cfg.ScrcpyPath;
        AdbPathBox.Text = cfg.AdbPath;
        ExtraArgsBox.Text = cfg.ExtraArguments;

        ApplyBundledEngineRowStates();
        UpdateBinaryValidationStatus();
    }

    private async Task RunDeviceQueryAndShowAsync(string title, string subtitle, params string[] queryFlags)
    {
        if (_processService is null)
        {
            InfoDialogWindow.ShowInfo(
                this,
                title,
                subtitle,
                LocalizationManager.Tr("scrcpy engine service is not ready yet.", "Layanan engine scrcpy belum tersedia."),
                _configService.Current.Theme);
            return;
        }

        Cursor = Cursors.Wait;
        try
        {
            var res = await _processService.RunScrcpyQueryAsync(queryFlags);
            var body = string.IsNullOrWhiteSpace(res.CombinedOutput)
                ? LocalizationManager.Tr(
                    "(No output from device — make sure your device is connected over USB or Wireless ADB.)",
                    "(Tidak ada output dari perangkat — pastikan perangkat terhubung lewat USB atau Wireless ADB.)")
                : res.CombinedOutput;

            InfoDialogWindow.ShowInfo(this, title, subtitle, body, _configService.Current.Theme);
        }
        finally
        {
            Cursor = Cursors.Arrow;
        }
    }

    private async void OnScanDisplaysClicked(object sender, RoutedEventArgs e) =>
        await RunDeviceQueryAndShowAsync(
            LocalizationManager.Tr("Connected Displays", "Daftar Display Perangkat"),
            LocalizationManager.Tr("Output from scrcpy --list-displays", "Hasil scrcpy --list-displays"),
            "--list-displays");

    private async void OnScanEncodersClicked(object sender, RoutedEventArgs e) =>
        await RunDeviceQueryAndShowAsync(
            LocalizationManager.Tr("Video & Audio Encoders", "Daftar Video & Audio Encoder"),
            LocalizationManager.Tr("Output from scrcpy --list-encoders", "Hasil scrcpy --list-encoders"),
            "--list-encoders");

    private async void OnScanAppsClicked(object sender, RoutedEventArgs e) =>
        await RunDeviceQueryAndShowAsync(
            LocalizationManager.Tr("Installed Apps", "Daftar Aplikasi Terpasang"),
            LocalizationManager.Tr("Output from scrcpy --list-apps (use package name or ?name)", "Hasil scrcpy --list-apps (gunakan nama paket atau ?nama)"),
            "--list-apps");

    private async void OnScanCamerasClicked(object sender, RoutedEventArgs e) =>
        await RunDeviceQueryAndShowAsync(
            LocalizationManager.Tr("Device Cameras", "Daftar Kamera Perangkat"),
            LocalizationManager.Tr("Output from scrcpy --list-cameras (Android 12+)", "Hasil scrcpy --list-cameras (Android 12+)"),
            "--list-cameras");

    private async void OnScanCameraSizesClicked(object sender, RoutedEventArgs e) =>
        await RunDeviceQueryAndShowAsync(
            LocalizationManager.Tr("Camera Sizes & FPS", "Daftar Ukuran & FPS Kamera"),
            LocalizationManager.Tr("Output from scrcpy --list-camera-sizes", "Hasil scrcpy --list-camera-sizes"),
            "--list-camera-sizes");

    private void OnBrowseRecordPathClicked(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog
        {
            Title = LocalizationManager.Tr("Choose Recording Output File", "Pilih Lokasi File Rekaman"),
            FileName = $"ScrcpyDeck_{DateTime.Now:yyyyMMdd_HHmmss}.mp4",
            Filter = LocalizationManager.Tr(
                "MP4 Video (*.mp4)|*.mp4|MKV Video (*.mkv)|*.mkv|M4A Audio (*.m4a)|*.m4a|Opus Audio (*.opus)|*.opus|FLAC Audio (*.flac)|*.flac|WAV Audio (*.wav)|*.wav|All Files (*.*)|*.*",
                "MP4 Video (*.mp4)|*.mp4|MKV Video (*.mkv)|*.mkv|M4A Audio (*.m4a)|*.m4a|Opus Audio (*.opus)|*.opus|FLAC Audio (*.flac)|*.flac|WAV Audio (*.wav)|*.wav|Semua File (*.*)|*.*")
        };

        if (dlg.ShowDialog(this) == true)
        {
            RecordPathBox.Text = dlg.FileName;
        }
    }

    private void ApplyBundledEngineRowStates()
    {
        var customEnabled = UseBundledEngineCheck.IsChecked != true;
        CustomScrcpyRow.IsEnabled = customEnabled;
        CustomAdbRow.IsEnabled = customEnabled;
        AutoDetectButton.IsEnabled = customEnabled;
    }

    private void OnUseBundledEngineToggled(object sender, RoutedEventArgs e)
    {
        ApplyBundledEngineRowStates();
        UpdateBinaryValidationStatus();
    }

    private void UpdateBinaryValidationStatus()
    {
        if (UseBundledEngineCheck.IsChecked == true)
        {
            if (BundledEngineService.EnsureExtracted(out var err))
            {
                BinaryValidationText.Text = LocalizationManager.Tr(
                    $"✓ Bundled engine ready (scrcpy {BundledEngineService.BundledVersionTag} + scrcpy-server + adb).",
                    $"✓ Engine internal siap (scrcpy {BundledEngineService.BundledVersionTag} + scrcpy-server + adb).");
                BinaryValidationText.Foreground = (Brush)FindResource("SuccessBrush");
            }
            else
            {
                BinaryValidationText.Text = $"⚠ {err}";
                BinaryValidationText.Foreground = (Brush)FindResource("DangerBrush");
            }
            return;
        }

        var scrcpyCandidate = string.IsNullOrWhiteSpace(ScrcpyPathBox.Text)
            ? ConfigService.DetectScrcpyBinary()
            : ScrcpyPathBox.Text.Trim();
        var adbCandidate = string.IsNullOrWhiteSpace(AdbPathBox.Text)
            ? ConfigService.DetectAdbBinary(scrcpyCandidate)
            : AdbPathBox.Text.Trim();

        var sOk = !string.IsNullOrEmpty(scrcpyCandidate) && File.Exists(scrcpyCandidate);
        var aOk = !string.IsNullOrEmpty(adbCandidate) && File.Exists(adbCandidate);

        if (sOk && aOk)
        {
            BinaryValidationText.Text = LocalizationManager.Tr(
                "✓ Both scrcpy.exe and adb.exe were found.",
                "✓ File scrcpy.exe dan adb.exe terdeteksi.");
            BinaryValidationText.Foreground = (Brush)FindResource("SuccessBrush");
        }
        else if (!sOk && aOk)
        {
            BinaryValidationText.Text = LocalizationManager.Tr(
                "⚠ adb.exe is ready, but scrcpy.exe was not found.",
                "⚠ adb.exe siap, namun scrcpy.exe belum ditemukan.");
            BinaryValidationText.Foreground = (Brush)FindResource("WarningBrush");
        }
        else if (sOk && !aOk)
        {
            BinaryValidationText.Text = LocalizationManager.Tr(
                "⚠ scrcpy.exe is ready, but adb.exe was not found.",
                "⚠ scrcpy.exe siap, namun adb.exe belum ditemukan.");
            BinaryValidationText.Foreground = (Brush)FindResource("WarningBrush");
        }
        else
        {
            BinaryValidationText.Text = LocalizationManager.Tr(
                "⚠ Neither scrcpy.exe nor adb.exe was found.",
                "⚠ scrcpy.exe dan adb.exe belum ditemukan.");
            BinaryValidationText.Foreground = (Brush)FindResource("DangerBrush");
        }
    }

    private void OnLanguagePreviewChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressLanguagePreview || LanguageCombo.SelectedIndex < 0)
        {
            return;
        }

        var previewLanguage = LanguageCombo.SelectedIndex == 1 ? AppLanguage.Indonesian : AppLanguage.English;
        LocalizationManager.ApplyLanguage(previewLanguage);
        RefreshAllComboBoxDisplays();
        UpdateBinaryValidationStatus();
    }

    private void RefreshAllComboBoxDisplays()
    {
        _suppressLanguagePreview = true;
        _suppressThemePreview = true;
        try
        {
            ComboBox[] boxes =
            [
                LanguageCombo,
                ThemeCombo,
                VerbosityCombo,
                OperationModeCombo,
                VideoCodecCombo,
                CaptureOrientationCombo,
                DisplayOrientationCombo,
                RenderFitCombo,
                HwDecCombo,
                RenderDriverCombo,
                MinSizeAlignCombo,
                DisplayImePolicyCombo,
                CameraFacingCombo,
                AudioSourceCombo,
                AudioCodecCombo,
                RecordFormatCombo,
                RecordOrientationCombo,
                KeyboardModeCombo,
                MouseModeCombo,
                SdkKeyInjectCombo,
                ConnectionModeCombo,
                DeviceSelectorCombo
            ];

            foreach (var box in boxes)
            {
                InputFilterHelper.RefreshComboSelectionDisplay(box);
            }
        }
        finally
        {
            _suppressLanguagePreview = false;
            _suppressThemePreview = false;
        }
    }

    private void OnThemePreviewChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressThemePreview || ThemeCombo.SelectedIndex < 0)
        {
            return;
        }

        var previewMode = ThemeCombo.SelectedIndex == 1 ? AppThemeMode.Light : AppThemeMode.Dark;
        ThemeManager.ApplyTheme(previewMode);
        ApplyWindowTitleBarTheme(previewMode);
    }

    private void OnRecordHotkeyClicked(object sender, RoutedEventArgs e)
    {
        _isRecordingHotkey = true;
        RecordHotkeyButton.Content = LocalizationManager.Tr("Press…", "Tekan…");
        HotkeyRecorderBox.Text = LocalizationManager.Tr("Press a key combination…", "Tekan kombinasi tombol…");
        HotkeyRecorderBox.Focus();
    }

    private void OnHotkeyBoxLostFocus(object sender, RoutedEventArgs e)
    {
        if (!_isRecordingHotkey)
        {
            return;
        }

        _isRecordingHotkey = false;
        RecordHotkeyButton.SetResourceReference(ContentControl.ContentProperty, "Str_Pref_RecordBtn");
        HotkeyRecorderBox.Text = Win32WindowHelper.FormatHotkeyText(_draftHotkeyMods, _draftHotkeyVk);
    }

    private void OnHotkeyBoxPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (!_isRecordingHotkey)
        {
            return;
        }

        if (!UiControlHelpers.TryCaptureHotkey(e, out bool canceled, out bool missingModifier, out uint mods, out uint vk))
        {
            if (canceled)
            {
                _isRecordingHotkey = false;
                RecordHotkeyButton.SetResourceReference(ContentControl.ContentProperty, "Str_Pref_RecordBtn");
                HotkeyRecorderBox.Text = Win32WindowHelper.FormatHotkeyText(_draftHotkeyMods, _draftHotkeyVk);
            }
            else if (missingModifier)
            {
                HotkeyHintText.Text = LocalizationManager.Tr(
                    "Use at least one modifier key (Ctrl / Alt / Shift / Win) or F1-F12.",
                    "Gunakan minimal satu modifier (Ctrl / Alt / Shift / Win) atau F1-F12.");
                HotkeyHintText.Foreground = (Brush)FindResource("WarningBrush");
            }
            return;
        }

        _isRecordingHotkey = false;
        RecordHotkeyButton.SetResourceReference(ContentControl.ContentProperty, "Str_Pref_RecordBtn");
        _draftHotkeyMods = mods;
        _draftHotkeyVk = vk;
        HotkeyRecorderBox.Text = Win32WindowHelper.FormatHotkeyText(_draftHotkeyMods, _draftHotkeyVk);
        HotkeyHintText.Text = LocalizationManager.Tr(
            "Click Save to apply your new Global Hotkey.",
            "Klik Simpan untuk menerapkan Global Hotkey baru.");
        HotkeyHintText.Foreground = (Brush)FindResource("SuccessBrush");
    }

    private void OnDefaultHotkeyClicked(object sender, RoutedEventArgs e)
    {
        _draftHotkeyMods = NativeConstants.MOD_CONTROL | NativeConstants.MOD_ALT;
        _draftHotkeyVk = 0x41; // A
        HotkeyRecorderBox.Text = Win32WindowHelper.FormatHotkeyText(_draftHotkeyMods, _draftHotkeyVk);
    }

    private void OnBinaryPathChanged(object sender, TextChangedEventArgs e) => UpdateBinaryValidationStatus();

    private void OnBrowseScrcpyClicked(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = LocalizationManager.Tr("Select scrcpy.exe binary", "Pilih file scrcpy.exe"),
            Filter = "scrcpy Executable (scrcpy.exe)|scrcpy.exe|Executable (*.exe)|*.exe"
        };
        if (dlg.ShowDialog(this) == true) ScrcpyPathBox.Text = dlg.FileName;
    }

    private void OnBrowseAdbClicked(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = LocalizationManager.Tr("Select adb.exe binary", "Pilih file adb.exe"),
            Filter = "ADB Executable (adb.exe)|adb.exe|Executable (*.exe)|*.exe"
        };
        if (dlg.ShowDialog(this) == true) AdbPathBox.Text = dlg.FileName;
    }

    private void OnAutoDetectClicked(object sender, RoutedEventArgs e)
    {
        var scrcpy = ConfigService.DetectScrcpyBinary();
        var adb = ConfigService.DetectAdbBinary(scrcpy);
        if (!string.IsNullOrEmpty(scrcpy)) ScrcpyPathBox.Text = scrcpy;
        if (!string.IsNullOrEmpty(adb)) AdbPathBox.Text = adb;
        UpdateBinaryValidationStatus();
    }

    private void OnOpenConfigFolderClicked(object sender, RoutedEventArgs e)
    {
        var folder = Path.GetDirectoryName(_configService.ConfigFilePath);
        if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder))
        {
            Process.Start(new ProcessStartInfo { FileName = folder, UseShellExecute = true });
        }
    }

    private void OnOpenWirelessWizardClicked(object sender, RoutedEventArgs e) =>
        OpenWirelessWizardRequested?.Invoke();

    private void OnOpenShortcutCustomizerClicked(object sender, RoutedEventArgs e) =>
        OpenShortcutCustomizerRequested?.Invoke();

    private void OnResetClicked(object sender, RoutedEventArgs e)
    {
        LocalizationManager.ApplyLanguage(_configService.Current.Language);
        LoadFromConfig(_configService.Current);
        ThemeManager.ApplyTheme(_configService.Current.Theme);
        ApplyWindowTitleBarTheme(_configService.Current.Theme);
        RefreshAllComboBoxDisplays();
        UpdateBinaryValidationStatus();
    }

    private void OnRestoreDefaultsClicked(object sender, RoutedEventArgs e)
    {
        var defaults = new AppConfig();
        defaults.NormalizeAndSync();
        _configService.AutoPopulateBinaryPathsIfEmpty(defaults);
        LocalizationManager.ApplyLanguage(defaults.Language);
        LoadFromConfig(defaults);
        ThemeManager.ApplyTheme(defaults.Theme);
        ApplyWindowTitleBarTheme(defaults.Theme);
        RefreshAllComboBoxDisplays();
        UpdateBinaryValidationStatus();
    }

    private void OnSaveClicked(object sender, RoutedEventArgs e)
    {
        if (!ValidateDraftInputsBeforeSave(out string validationError))
        {
            InfoDialogWindow.ShowInfo(
                this,
                LocalizationManager.Tr("Invalid Preference Value", "Nilai Pengaturan Tidak Valid"),
                LocalizationManager.Tr("Please correct the highlighted option before saving", "Perbaiki opsi berikut sebelum menyimpan"),
                validationError,
                _configService.Current.Theme);
            return;
        }

        var cfg = _configService.Current;

        // Tab 1: General
        cfg.Language = LanguageCombo.SelectedIndex == 1 ? AppLanguage.Indonesian : AppLanguage.English;
        cfg.Theme = ThemeCombo.SelectedIndex == 1 ? AppThemeMode.Light : AppThemeMode.Dark;
        cfg.HotkeyModifiers = _draftHotkeyMods;
        cfg.HotkeyVirtualKey = _draftHotkeyVk;
        cfg.Verbosity = UiControlHelpers.GetSelectedTag(VerbosityCombo, "info");
        cfg.StartInFullscreen = StartInFullscreenCheck.IsChecked == true;
        cfg.HideScrcpyWindowOnRelease = HideWindowOnReleaseCheck.IsChecked == true;
        cfg.StayAwake = StayAwakeCheck.IsChecked == true;

        // Tab 2: Video
        if (Enum.TryParse<ScrcpyOperationMode>(UiControlHelpers.GetSelectedTag(OperationModeCombo, "NoVideo"), out var parsedOpMode))
        {
            cfg.OperationMode = parsedOpMode;
            cfg.NoVideo = parsedOpMode == ScrcpyOperationMode.NoVideo;
        }
        cfg.DisplayId = DisplayIdBox.Text.Trim();
        cfg.MaxSize = UiControlHelpers.ParseNonNegativeInt(MaxSizeCombo.Text);
        cfg.VideoBitRate = VideoBitRateCombo.Text.Trim();
        cfg.MaxFps = MaxFpsCombo.Text.Trim();
        cfg.VideoCodec = UiControlHelpers.GetSelectedTag(VideoCodecCombo, "h264");
        cfg.VideoEncoder = VideoEncoderBox.Text.Trim();
        cfg.VideoCodecOptions = VideoCodecOptionsBox.Text.Trim();
        cfg.Crop = CropBox.Text.Trim();
        cfg.CustomAngle = CustomAngleBox.Text.Trim();
        cfg.CaptureOrientation = UiControlHelpers.GetSelectedTag(CaptureOrientationCombo, string.Empty);
        cfg.CaptureOrientationLock = CaptureOrientationLockCheck.IsChecked == true;
        cfg.DisplayOrientation = UiControlHelpers.GetSelectedTag(DisplayOrientationCombo, string.Empty);
        cfg.RenderFit = UiControlHelpers.GetSelectedTag(RenderFitCombo, "auto");
        cfg.HwDec = UiControlHelpers.GetSelectedTag(HwDecCombo, "auto");
        cfg.RenderDriver = UiControlHelpers.GetSelectedTag(RenderDriverCombo, "auto");
        cfg.VideoBufferMs = UiControlHelpers.ParseNonNegativeInt(VideoBufferBox.Text);
        cfg.MinSizeAlignment = UiControlHelpers.ParseNonNegativeInt(UiControlHelpers.GetSelectedTag(MinSizeAlignCombo, "0"));
        cfg.PrintFps = PrintFpsCheck.IsChecked == true;
        cfg.NoVideoPlayback = NoVideoPlaybackCheck.IsChecked == true;
        cfg.NoMipmaps = NoMipmapsCheck.IsChecked == true;
        cfg.NoDownsizeOnError = NoDownsizeCheck.IsChecked == true;
        cfg.IgnoreVideoEncoderConstraints = IgnoreEncoderConstraintsCheck.IsChecked == true;

        // Tab 3: Virtual Display & Camera
        cfg.VirtualDisplaySpec = VdSpecBox.Text.Trim();
        cfg.FlexDisplay = FlexDisplayCheck.IsChecked == true;
        cfg.StartApp = StartAppBox.Text.Trim();
        cfg.StartAppForceStop = StartAppForceStopCheck.IsChecked == true;
        cfg.StartAppFuzzySearch = StartAppFuzzyCheck.IsChecked == true;
        cfg.VirtualDisplayName = VdNameBox.Text.Trim();
        cfg.DisplayImePolicy = UiControlHelpers.GetSelectedTag(DisplayImePolicyCombo, string.Empty);
        cfg.NoVdSystemDecorations = NoVdDecorationsCheck.IsChecked == true;
        cfg.NoVdDestroyContent = NoVdDestroyContentCheck.IsChecked == true;

        cfg.CameraId = CameraIdBox.Text.Trim();
        cfg.CameraFacing = UiControlHelpers.GetSelectedTag(CameraFacingCombo, "back");
        cfg.CameraSize = CameraSizeBox.Text.Trim();
        cfg.CameraAspectRatio = CameraArBox.Text.Trim();
        cfg.CameraFps = CameraFpsBox.Text.Trim();
        cfg.CameraZoom = CameraZoomBox.Text.Trim();
        cfg.CameraTorch = CameraTorchCheck.IsChecked == true;
        cfg.CameraHighSpeed = CameraHighSpeedCheck.IsChecked == true;

        // Tab 4: Audio & Record
        cfg.NoAudio = NoAudioCheck.IsChecked == true;
        cfg.AudioDup = AudioDupCheck.IsChecked == true;
        cfg.RequireAudio = RequireAudioCheck.IsChecked == true;
        cfg.NoAudioPlayback = NoAudioPlaybackCheck.IsChecked == true;
        cfg.AudioSource = UiControlHelpers.GetSelectedTag(AudioSourceCombo, "auto");
        cfg.AudioCodec = UiControlHelpers.GetSelectedTag(AudioCodecCombo, "opus");
        cfg.AudioBitRate = AudioBitRateBox.Text.Trim();
        cfg.AudioBufferMs = UiControlHelpers.ParseNonNegativeInt(AudioBufferBox.Text);
        cfg.AudioOutputBufferMs = UiControlHelpers.ParseNonNegativeInt(AudioOutBufferBox.Text);
        cfg.AudioEncoder = AudioEncoderBox.Text.Trim();
        cfg.AudioCodecOptions = AudioCodecOptionsBox.Text.Trim();

        cfg.EnableRecording = EnableRecordingCheck.IsChecked == true;
        cfg.RecordFilePath = RecordPathBox.Text.Trim();
        cfg.RecordFormat = UiControlHelpers.GetSelectedTag(RecordFormatCombo, "auto");
        cfg.RecordOrientation = UiControlHelpers.GetSelectedTag(RecordOrientationCombo, "0");
        cfg.TimeLimitSeconds = UiControlHelpers.ParseNonNegativeInt(TimeLimitBox.Text);

        // Tab 5: Input & Device
        cfg.ReadOnlyNoControl = ReadOnlyCheck.IsChecked == true;
        cfg.GamepadEnabled = GamepadCheck.IsChecked == true;

        var kbMode = UiControlHelpers.GetSelectedTag(KeyboardModeCombo, "uhid");
        cfg.UseUhidKeyboard = kbMode == "uhid";
        cfg.DisableKeyboardInput = kbMode == "disabled";

        var mouseMode = UiControlHelpers.GetSelectedTag(MouseModeCombo, "uhid");
        cfg.UseUhidMouse = mouseMode == "uhid";
        cfg.DisableMouseInput = mouseMode == "disabled";

        if (Enum.TryParse<ScrcpyKeyInjectMode>(UiControlHelpers.GetSelectedTag(SdkKeyInjectCombo, "RawKeyEvents"), out var injectMode))
        {
            cfg.KeyboardSdkInjectMode = injectMode;
        }

        cfg.MouseBind = MouseBindPrefBox.Text.Trim();
        cfg.NoKeyRepeat = NoKeyRepeatCheck.IsChecked == true;
        cfg.NoMouseHover = NoMouseHoverCheck.IsChecked == true;
        cfg.NoClipboardAutosync = NoClipboardAutosyncCheck.IsChecked == true;
        cfg.LegacyPaste = LegacyPasteCheck.IsChecked == true;
        cfg.ShowTouches = ShowTouchesCheck.IsChecked == true;

        cfg.TurnScreenOff = TurnScreenOffCheck.IsChecked == true;
        cfg.KeepActive = KeepActiveCheck.IsChecked == true;
        cfg.PowerOffOnClose = PowerOffOnCloseCheck.IsChecked == true;
        cfg.NoPowerOn = NoPowerOnCheck.IsChecked == true;
        cfg.DisableScreensaver = DisableScreensaverCheck.IsChecked == true;
        cfg.NoCleanup = NoCleanupCheck.IsChecked == true;
        cfg.KillAdbOnClose = KillAdbOnCloseCheck.IsChecked == true;
        cfg.ScreenOffTimeoutSeconds = UiControlHelpers.ParseNonNegativeInt(ScreenOffTimeoutBox.Text);
        cfg.PushTarget = PushTargetBox.Text.Trim();

        // Tab 6: Window & Network
        cfg.DisplayMode = TrayOnlyModeRadio.IsChecked == true
            ? DisplayBarMode.SystemTrayOnly
            : DisplayBarMode.TaskbarAndTray;
        cfg.StartMinimizedToTray = StartMinimizedCheck.IsChecked == true;
        cfg.MinimizeToTray = MinimizeToTrayCheck.IsChecked == true;
        cfg.AlwaysOnTop = AlwaysOnTopCheck.IsChecked == true;

        cfg.ConnectionMode = ConnectionModeCombo.SelectedIndex == 1
            ? ConnectionTargetMode.WirelessTcpIp
            : ConnectionTargetMode.AutoOrSerial;
        if (Enum.TryParse<ScrcpyDeviceSelector>(UiControlHelpers.GetSelectedTag(DeviceSelectorCombo, "Auto"), out var selector))
        {
            cfg.DeviceSelector = selector;
        }
        cfg.LastTcpIpEndpoint = LastTcpIpBox.Text.Trim();
        cfg.PortRange = PortRangeBox.Text.Trim();
        cfg.TunnelHost = TunnelHostBox.Text.Trim();
        cfg.TunnelPort = UiControlHelpers.ParseNonNegativeInt(TunnelPortBox.Text);
        cfg.ForceAdbForward = ForceAdbForwardCheck.IsChecked == true;

        // Tab 7: Advanced
        cfg.UseBundledEngine = UseBundledEngineCheck.IsChecked == true;
        cfg.ScrcpyPath = ScrcpyPathBox.Text.Trim();
        cfg.AdbPath = AdbPathBox.Text.Trim();
        cfg.ExtraArguments = ExtraArgsBox.Text.Trim();

        cfg.NormalizeAndSync();
        ThemeManager.ApplyTheme(cfg.Theme);
        LocalizationManager.ApplyLanguage(cfg.Language);
        _configService.Save();

        _saved = true;
        Close();
    }

    private bool ValidateDraftInputsBeforeSave(out string errorMessage)
    {
        string lastTcpIp = LastTcpIpBox.Text.Trim();
        if (!string.IsNullOrEmpty(lastTcpIp) && !EndpointValidator.IsCompleteIpv4Port(lastTcpIp, requirePort: false))
        {
            errorMessage = LocalizationManager.Tr(
                $"Invalid Wireless IP(:Port) '{lastTcpIp}'. Expected IPv4 or IPv4:Port (e.g. 192.168.1.15:5555).",
                $"IP(:Port) Wireless '{lastTcpIp}' tidak valid. Gunakan IPv4 atau IPv4:Port (contoh: 192.168.1.15:5555).");
            return false;
        }

        var probe = new AppConfig
        {
            TunnelHost = TunnelHostBox.Text.Trim(),
            TunnelPort = UiControlHelpers.ParseNonNegativeInt(TunnelPortBox.Text),
            PortRange = PortRangeBox.Text.Trim(),
            MouseBind = MouseBindPrefBox.Text.Trim(),
            ExtraArguments = ExtraArgsBox.Text.Trim(),
            PushTarget = PushTargetBox.Text.Trim(),
            RecordFilePath = RecordPathBox.Text.Trim(),
            StartApp = StartAppBox.Text.Trim(),
            MaxFps = MaxFpsCombo.Text.Trim(),
            CustomAngle = CustomAngleBox.Text.Trim(),
            Crop = CropBox.Text.Trim(),
            CameraId = CameraIdBox.Text.Trim(),
            CameraSize = CameraSizeBox.Text.Trim(),
            CameraAspectRatio = CameraArBox.Text.Trim(),
            CameraFps = CameraFpsBox.Text.Trim(),
            CameraZoom = CameraZoomBox.Text.Trim(),
            VideoCodecOptions = VideoCodecOptionsBox.Text.Trim(),
            AudioCodecOptions = AudioCodecOptionsBox.Text.Trim(),
            VideoEncoder = VideoEncoderBox.Text.Trim(),
            AudioEncoder = AudioEncoderBox.Text.Trim(),
            VirtualDisplaySpec = VdSpecBox.Text.Trim(),
            VirtualDisplayName = VdNameBox.Text.Trim()
        };

        return ScrcpyConfigValidator.ValidateSecurityAndNetworkFields(probe, out errorMessage);
    }

    private void OnCancelClicked(object sender, RoutedEventArgs e)
    {
        ThemeManager.ApplyTheme(_initialTheme);
        LocalizationManager.ApplyLanguage(_initialLanguage);
        Close();
    }
}
