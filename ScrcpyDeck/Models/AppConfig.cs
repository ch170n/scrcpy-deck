using System.Text.Json.Serialization;
using ScrcpyDeck.Validation;

namespace ScrcpyDeck.Models;

[JsonConverter(typeof(JsonStringEnumConverter<DisplayBarMode>))]
public enum DisplayBarMode
{
    TaskbarAndTray = 0,
    SystemTrayOnly = 1
}

[JsonConverter(typeof(JsonStringEnumConverter<ConnectionTargetMode>))]
public enum ConnectionTargetMode
{
    AutoOrSerial = 0,
    WirelessTcpIp = 1
}

[JsonConverter(typeof(JsonStringEnumConverter<AppThemeMode>))]
public enum AppThemeMode
{
    Dark = 0,
    Light = 1
}

public enum AppLanguage
{
    English = 0,
    Indonesian = 1
}

[JsonConverter(typeof(JsonStringEnumConverter<ScrcpyOperationMode>))]
public enum ScrcpyOperationMode
{
    Display = 0,
    VirtualDisplay = 1,
    Camera = 2,
    NoVideo = 3,
    Otg = 4
}

[JsonConverter(typeof(JsonStringEnumConverter<ScrcpyInputMode>))]
public enum ScrcpyInputMode
{
    Uhid = 0,
    Sdk = 1,
    Disabled = 2
}

[JsonConverter(typeof(JsonStringEnumConverter<ScrcpyKeyInjectMode>))]
public enum ScrcpyKeyInjectMode
{
    Auto = 0,
    PreferText = 1,
    RawKeyEvents = 2
}

[JsonConverter(typeof(JsonStringEnumConverter<ScrcpyDeviceSelector>))]
public enum ScrcpyDeviceSelector
{
    Auto = 0,
    UsbOnly = 1,
    TcpIpOnly = 2
}

public sealed class AppConfig
{
    // Engine selection (true = use built-in bundled scrcpy v5.1 + adb runtime)
    public bool UseBundledEngine { get; set; } = true;

    // Custom override paths to binaries (used when UseBundledEngine = false)
    public string ScrcpyPath { get; set; } = string.Empty;
    public string AdbPath { get; set; } = string.Empty;

    // Connection settings
    public ConnectionTargetMode ConnectionMode { get; set; } = ConnectionTargetMode.AutoOrSerial;
    public ScrcpyDeviceSelector DeviceSelector { get; set; } = ScrcpyDeviceSelector.Auto;
    public string SelectedDeviceSerial { get; set; } = string.Empty;
    public string LastTcpIpEndpoint { get; set; } = string.Empty;
    public string LastPairingEndpoint { get; set; } = string.Empty;
    public bool ForceAdbForward { get; set; } = false;
    public string PortRange { get; set; } = string.Empty;
    public string TunnelHost { get; set; } = string.Empty;
    public int TunnelPort { get; set; } = 0;

    // Primary Operation Mode (nullable for clean backward-compatible migration from legacy NoVideo configs)
    public ScrcpyOperationMode? OperationMode { get; set; } = null;

    // Legacy & quick-sync flags (defaults optimized for mirrorless keyboard/mouse sharing)
    public bool NoVideo { get; set; } = true;
    public bool UseUhidKeyboard { get; set; } = true;
    public bool UseUhidMouse { get; set; } = true;
    public bool NoAudio { get; set; } = true;
    public bool TurnScreenOff { get; set; } = false;
    public bool StayAwake { get; set; } = false;
    public bool KeepActive { get; set; } = false;
    public bool PowerOffOnClose { get; set; } = false;
    public bool AlwaysOnTop { get; set; } = false;
    public string ExtraArguments { get; set; } = string.Empty;

    // Control & Extended Input Modes
    public bool ReadOnlyNoControl { get; set; } = false;
    public bool DisableKeyboardInput { get; set; } = false;
    public bool DisableMouseInput { get; set; } = false;
    public bool GamepadEnabled { get; set; } = false;
    public ScrcpyKeyInjectMode KeyboardSdkInjectMode { get; set; } = ScrcpyKeyInjectMode.RawKeyEvents;
    public bool NoKeyRepeat { get; set; } = false;
    public bool NoMouseHover { get; set; } = false;
    public string MouseBind { get; set; } = string.Empty;
    public bool NoClipboardAutosync { get; set; } = false;
    public bool LegacyPaste { get; set; } = false;
    public bool ShowTouches { get; set; } = false;

    // Video & Display Options
    public string DisplayId { get; set; } = string.Empty;
    public int MaxSize { get; set; } = 0;
    public string VideoBitRate { get; set; } = string.Empty;
    public string MaxFps { get; set; } = string.Empty;
    public string VideoCodec { get; set; } = "h264";
    public string VideoEncoder { get; set; } = string.Empty;
    public string VideoCodecOptions { get; set; } = string.Empty;
    public string Crop { get; set; } = string.Empty;
    public string CaptureOrientation { get; set; } = string.Empty;
    public bool CaptureOrientationLock { get; set; } = false;
    public string DisplayOrientation { get; set; } = string.Empty;
    public string CustomAngle { get; set; } = string.Empty;
    public string RenderFit { get; set; } = "auto";
    public string HwDec { get; set; } = "auto";
    public string RenderDriver { get; set; } = "auto";
    public int VideoBufferMs { get; set; } = 0;
    public int MinSizeAlignment { get; set; } = 0;
    public bool PrintFps { get; set; } = false;
    public bool NoMipmaps { get; set; } = false;
    public bool NoDownsizeOnError { get; set; } = false;
    public bool IgnoreVideoEncoderConstraints { get; set; } = false;
    public bool NoVideoPlayback { get; set; } = false;
    public bool StartInFullscreen { get; set; } = false;

    // Virtual Display Options (--new-display, --flex-display, --start-app)
    public string VirtualDisplaySpec { get; set; } = string.Empty;
    public bool FlexDisplay { get; set; } = false;
    public string StartApp { get; set; } = string.Empty;
    public bool StartAppForceStop { get; set; } = false;
    public bool StartAppFuzzySearch { get; set; } = false;
    public string VirtualDisplayName { get; set; } = string.Empty;
    public bool NoVdSystemDecorations { get; set; } = false;
    public bool NoVdDestroyContent { get; set; } = false;
    public string DisplayImePolicy { get; set; } = string.Empty;

    // Camera Mode Options (--video-source=camera)
    public string CameraId { get; set; } = string.Empty;
    public string CameraFacing { get; set; } = "back";
    public string CameraSize { get; set; } = string.Empty;
    public string CameraAspectRatio { get; set; } = string.Empty;
    public string CameraFps { get; set; } = string.Empty;
    public bool CameraHighSpeed { get; set; } = false;
    public bool CameraTorch { get; set; } = false;
    public string CameraZoom { get; set; } = string.Empty;

    // Audio Options
    public string AudioSource { get; set; } = "auto";
    public bool AudioDup { get; set; } = false;
    public string AudioCodec { get; set; } = "opus";
    public string AudioBitRate { get; set; } = string.Empty;
    public int AudioBufferMs { get; set; } = 0;
    public int AudioOutputBufferMs { get; set; } = 0;
    public string AudioEncoder { get; set; } = string.Empty;
    public string AudioCodecOptions { get; set; } = string.Empty;
    public bool RequireAudio { get; set; } = false;
    public bool NoAudioPlayback { get; set; } = false;

    // Recording Options
    public bool EnableRecording { get; set; } = false;
    public string RecordFilePath { get; set; } = string.Empty;
    public string RecordFormat { get; set; } = "auto";
    public string RecordOrientation { get; set; } = "0";
    public int TimeLimitSeconds { get; set; } = 0;

    // Device & Session Lifecycle Options
    public bool NoPowerOn { get; set; } = false;
    public int ScreenOffTimeoutSeconds { get; set; } = 0;
    public bool DisableScreensaver { get; set; } = false;
    public bool NoCleanup { get; set; } = false;
    public bool KillAdbOnClose { get; set; } = false;
    public string PushTarget { get; set; } = string.Empty;
    public string Verbosity { get; set; } = "info";

    // Global Hotkey (Default: Ctrl + Alt + A)
    public uint HotkeyModifiers { get; set; } = 0x0003;
    public uint HotkeyVirtualKey { get; set; } = 0x41;
    public bool HideScrcpyWindowOnRelease { get; set; } = true;

    public const string AppVersion = "1.0.0";
    public const int CurrentConfigSchemaVersion = 3;
    public int ConfigSchemaVersion { get; set; } = 0;

    public AppLanguage Language { get; set; } = AppLanguage.English;

    // Built-in scrcpy Shortcut Customization (--shortcut-mod + individual remaps/disables)
    public string ScrcpyShortcutMod { get; set; } = ScrcpyShortcutCatalog.DefaultShortcutMod;
    public Dictionary<string, CustomShortcutBinding> ScrcpyCustomShortcuts { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    // Display & Tray Behavior
    public DisplayBarMode DisplayMode { get; set; } = DisplayBarMode.TaskbarAndTray;
    public bool StartMinimizedToTray { get; set; } = false;
    public bool MinimizeToTray { get; set; } = true;

    // UI Appearance
    public AppThemeMode Theme { get; set; } = AppThemeMode.Dark;
    public bool ShowConsoleLog { get; set; } = true;
    public double VideoPanelHeight { get; set; } = 420;
    public double LogPanelHeight { get; set; } = 220;

    [JsonIgnore]
    public ScrcpyOperationMode EffectiveOperationMode =>
        OperationMode ?? (NoVideo ? ScrcpyOperationMode.NoVideo : ScrcpyOperationMode.Display);

    [JsonIgnore]
    public bool IsVideoDisplayExpected =>
        EffectiveOperationMode is ScrcpyOperationMode.Display
            or ScrcpyOperationMode.VirtualDisplay
            or ScrcpyOperationMode.Camera
        && !NoVideoPlayback;

    [JsonIgnore]
    public bool IsInvisibleInputShieldMode =>
        (EffectiveOperationMode == ScrcpyOperationMode.NoVideo &&
         !ReadOnlyNoControl &&
         (UseUhidKeyboard || UseUhidMouse || GamepadEnabled))
        || (EffectiveOperationMode == ScrcpyOperationMode.Otg &&
            (UseUhidKeyboard || UseUhidMouse || GamepadEnabled))
        || (EffectiveOperationMode is ScrcpyOperationMode.Display or ScrcpyOperationMode.VirtualDisplay &&
            NoVideoPlayback &&
            !ReadOnlyNoControl &&
            (UseUhidKeyboard || UseUhidMouse || GamepadEnabled));

    public bool NormalizeAndSync()
    {
        bool migrated = false;
        OperationMode ??= NoVideo ? ScrcpyOperationMode.NoVideo : ScrcpyOperationMode.Display;
        NoVideo = OperationMode == ScrcpyOperationMode.NoVideo;

        if (ConfigSchemaVersion < CurrentConfigSchemaVersion)
        {
            if (ConfigSchemaVersion < 2 &&
                string.Equals(ScrcpyShortcutMod?.Trim(), "lalt,lsuper", StringComparison.OrdinalIgnoreCase))
            {
                ScrcpyShortcutMod = ScrcpyShortcutCatalog.DefaultShortcutMod;
            }
            if (ConfigSchemaVersion < 3)
            {
                Language = AppLanguage.English;
            }
            ConfigSchemaVersion = CurrentConfigSchemaVersion;
            migrated = true;
        }

        if (!Enum.IsDefined(typeof(AppLanguage), Language))
        {
            Language = AppLanguage.English;
        }

        if (!string.IsNullOrEmpty(SelectedDeviceSerial))
        {
            string trimmedSerial = SelectedDeviceSerial.Trim();
            string cleanSerial = EndpointValidator.IsSafeAdbSerialOrTarget(trimmedSerial)
                ? trimmedSerial
                : string.Empty;
            if (!string.Equals(SelectedDeviceSerial, cleanSerial, StringComparison.Ordinal))
            {
                SelectedDeviceSerial = cleanSerial;
                migrated = true;
            }
        }

        string trimmedPairing = LastPairingEndpoint?.Trim() ?? string.Empty;
        string cleanPairing = EndpointValidator.IsCompleteIpv4Port(trimmedPairing, requirePort: true)
            ? trimmedPairing
            : string.Empty;
        if (!string.Equals(LastPairingEndpoint, cleanPairing, StringComparison.Ordinal))
        {
            LastPairingEndpoint = cleanPairing;
            migrated = true;
        }

        string trimmedTcpIp = LastTcpIpEndpoint?.Trim() ?? string.Empty;
        string cleanTcpIp = EndpointValidator.IsCompleteIpv4Port(trimmedTcpIp, requirePort: false)
            ? trimmedTcpIp
            : string.Empty;
        if (!string.Equals(LastTcpIpEndpoint, cleanTcpIp, StringComparison.Ordinal))
        {
            LastTcpIpEndpoint = cleanTcpIp;
            migrated = true;
        }

        if (TunnelPort is < 0 or > 65535)
        {
            TunnelPort = 0;
            migrated = true;
        }

        string trimmedTunnelHost = TunnelHost?.Trim() ?? string.Empty;
        string cleanTunnelHost = string.IsNullOrEmpty(trimmedTunnelHost) || EndpointValidator.IsValidIpv4(trimmedTunnelHost)
            ? trimmedTunnelHost
            : string.Empty;
        if (!string.Equals(TunnelHost, cleanTunnelHost, StringComparison.Ordinal))
        {
            TunnelHost = cleanTunnelHost;
            migrated = true;
        }

        string trimmedPortRange = PortRange?.Trim() ?? string.Empty;
        string cleanPortRange = string.IsNullOrEmpty(trimmedPortRange) || EndpointValidator.IsValidPortRange(trimmedPortRange)
            ? trimmedPortRange
            : string.Empty;
        if (!string.Equals(PortRange, cleanPortRange, StringComparison.Ordinal))
        {
            PortRange = cleanPortRange;
            migrated = true;
        }

        string trimmedMouseBind = MouseBind?.Trim() ?? string.Empty;
        string cleanMouseBind = string.IsNullOrEmpty(trimmedMouseBind) || EndpointValidator.IsValidMouseBind(trimmedMouseBind)
            ? trimmedMouseBind
            : string.Empty;
        if (!string.Equals(MouseBind, cleanMouseBind, StringComparison.Ordinal))
        {
            MouseBind = cleanMouseBind;
            migrated = true;
        }

        migrated |= SanitizeControlChars(ExtraArguments, v => ExtraArguments = v);
        migrated |= SanitizeControlChars(PushTarget, v => PushTarget = v);
        migrated |= SanitizeControlChars(RecordFilePath, v => RecordFilePath = v);
        migrated |= SanitizeControlChars(StartApp, v => StartApp = v);
        migrated |= SanitizeControlChars(VirtualDisplaySpec, v => VirtualDisplaySpec = v);
        migrated |= SanitizeControlChars(VirtualDisplayName, v => VirtualDisplayName = v);
        migrated |= SanitizeControlChars(VideoEncoder, v => VideoEncoder = v);
        migrated |= SanitizeControlChars(VideoCodecOptions, v => VideoCodecOptions = v);
        migrated |= SanitizeControlChars(AudioEncoder, v => AudioEncoder = v);
        migrated |= SanitizeControlChars(AudioCodecOptions, v => AudioCodecOptions = v);
        migrated |= SanitizeControlChars(Crop, v => Crop = v);
        migrated |= SanitizeControlChars(CustomAngle, v => CustomAngle = v);
        migrated |= SanitizeControlChars(MaxFps, v => MaxFps = v);
        migrated |= SanitizeControlChars(VideoBitRate, v => VideoBitRate = v);
        migrated |= SanitizeControlChars(AudioBitRate, v => AudioBitRate = v);
        migrated |= SanitizeControlChars(DisplayId, v => DisplayId = v);
        migrated |= SanitizeControlChars(CameraId, v => CameraId = v);
        migrated |= SanitizeControlChars(CameraSize, v => CameraSize = v);
        migrated |= SanitizeControlChars(CameraAspectRatio, v => CameraAspectRatio = v);
        migrated |= SanitizeControlChars(CameraFps, v => CameraFps = v);
        migrated |= SanitizeControlChars(CameraZoom, v => CameraZoom = v);

        ScrcpyShortcutMod = ScrcpyShortcutCatalog.NormalizeShortcutModSpec(ScrcpyShortcutMod);

        if (ScrcpyCustomShortcuts is null)
        {
            ScrcpyCustomShortcuts = new Dictionary<string, CustomShortcutBinding>(StringComparer.OrdinalIgnoreCase);
        }
        else if (!ReferenceEquals(ScrcpyCustomShortcuts.Comparer, StringComparer.OrdinalIgnoreCase))
        {
            ScrcpyCustomShortcuts = new Dictionary<string, CustomShortcutBinding>(
                ScrcpyCustomShortcuts,
                StringComparer.OrdinalIgnoreCase);
        }

        return migrated;
    }

    public CustomShortcutBinding GetShortcutBinding(ScrcpyShortcutAction action)
    {
        string key = action.ToString();
        if (ScrcpyCustomShortcuts is not null &&
            ScrcpyCustomShortcuts.TryGetValue(key, out CustomShortcutBinding? existing) &&
            existing is not null)
        {
            return existing;
        }

        return new CustomShortcutBinding();
    }

    private static bool SanitizeControlChars(string? current, Action<string> assign)
    {
        if (string.IsNullOrEmpty(current) || EndpointValidator.HasNoControlChars(current))
        {
            return false;
        }

        assign(EndpointValidator.StripControlChars(current));
        return true;
    }
}
