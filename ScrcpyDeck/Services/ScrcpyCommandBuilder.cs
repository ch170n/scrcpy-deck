using System.Text;
using System.Windows;
using ScrcpyDeck.Models;
using ScrcpyDeck.UI;
using ScrcpyDeck.Validation;

namespace ScrcpyDeck.Services;

/// <summary>
/// Builds validated command-line argument vectors for scrcpy and adb, target display labels,
/// and active combination summaries.
/// </summary>
public static class ScrcpyCommandBuilder
{
    public const string MirrorlessWindowTitle = "ScrcpyDeck Input Bridge";

    public static List<string> BuildScrcpyArguments(
        AppConfig config,
        string? overrideTcpIpEndpoint = null,
        string? resolvedRecordPath = null)
    {
        config.NormalizeAndSync();
        var args = new List<string>(24);
        ScrcpyOperationMode mode = config.EffectiveOperationMode;

        AppendConnectionArguments(args, config, mode, overrideTcpIpEndpoint);

        string shortcutMod = ScrcpyShortcutCatalog.NormalizeShortcutModSpec(config.ScrcpyShortcutMod);
        if (!string.Equals(shortcutMod, "lalt,lsuper", StringComparison.OrdinalIgnoreCase))
        {
            args.Add($"--shortcut-mod={shortcutMod}");
        }

        if (mode == ScrcpyOperationMode.Otg)
        {
            args.Add("--otg");
            AddInvisibleShieldWindowArgs(args);

            args.Add(config.UseUhidKeyboard ? "--keyboard=aoa" : "--keyboard=disabled");
            args.Add(config.UseUhidMouse ? "--mouse=aoa" : "--mouse=disabled");
            args.Add(config.GamepadEnabled ? "--gamepad=aoa" : "--gamepad=disabled");

            if (config.DisableScreensaver)
            {
                args.Add("--disable-screensaver");
            }

            AddVerbosityAndExtraArgs(args, config);
            return args;
        }

        bool videoEnabled = mode != ScrcpyOperationMode.NoVideo;
        bool isCamera = mode == ScrcpyOperationMode.Camera;
        bool isVirtualDisplay = mode == ScrcpyOperationMode.VirtualDisplay;
        bool videoPlayback = videoEnabled && !config.NoVideoPlayback;
        bool audioEnabled = !config.NoAudio;
        bool audioPlayback = audioEnabled && !config.NoAudioPlayback;

        bool hasControl = !config.ReadOnlyNoControl;
        bool hasAnyNoVideoInput = hasControl && (config.UseUhidKeyboard || config.UseUhidMouse || config.GamepadEnabled);

        if (!videoEnabled)
        {
            args.Add("--no-video");
            if (!hasAnyNoVideoInput && !config.EnableRecording)
            {
                args.Add("--no-control");
                args.Add("--no-window");
            }
            else
            {
                if (!hasAnyNoVideoInput)
                {
                    args.Add("--no-control");
                }
                AddInvisibleShieldWindowArgs(args);
            }
        }
        else
        {
            AppendVideoModeArguments(args, config, isCamera, isVirtualDisplay, videoPlayback, audioPlayback, hasControl, hasAnyNoVideoInput);
        }

        AppendInputArguments(args, config, videoEnabled, isCamera, videoPlayback, hasControl, hasAnyNoVideoInput);
        AppendAudioArguments(args, config, audioEnabled);
        AppendRecordingAndLifecycleArguments(args, config, videoPlayback, hasControl, resolvedRecordPath);
        AddVerbosityAndExtraArgs(args, config);

        return args;
    }

    public static List<string> BuildTargetSelectionArguments(AppConfig cfg)
    {
        var args = new List<string>(2);
        if (cfg.ConnectionMode == ConnectionTargetMode.WirelessTcpIp &&
            EndpointValidator.IsSafeAdbSerialOrTarget(cfg.LastTcpIpEndpoint))
        {
            args.Add($"--tcpip={cfg.LastTcpIpEndpoint.Trim()}");
        }
        else if (EndpointValidator.IsSafeAdbSerialOrTarget(cfg.SelectedDeviceSerial))
        {
            args.Add($"--serial={cfg.SelectedDeviceSerial.Trim()}");
        }
        else if (cfg.DeviceSelector == ScrcpyDeviceSelector.UsbOnly)
        {
            args.Add("--select-usb");
        }
        else if (cfg.DeviceSelector == ScrcpyDeviceSelector.TcpIpOnly)
        {
            args.Add("--select-tcpip");
        }

        return args;
    }

    public static List<string> BuildAdbTargetPrefix(AppConfig cfg)
    {
        var args = new List<string>(2);
        if (cfg.ConnectionMode == ConnectionTargetMode.WirelessTcpIp &&
            EndpointValidator.IsSafeAdbSerialOrTarget(cfg.LastTcpIpEndpoint))
        {
            args.Add("-s");
            args.Add(cfg.LastTcpIpEndpoint.Trim());
        }
        else if (EndpointValidator.IsSafeAdbSerialOrTarget(cfg.SelectedDeviceSerial))
        {
            args.Add("-s");
            args.Add(cfg.SelectedDeviceSerial.Trim());
        }

        return args;
    }

    public static string ResolveTargetLabel(AppConfig config, string? overrideEndpoint)
    {
        if (config.EffectiveOperationMode == ScrcpyOperationMode.Otg)
        {
            return string.IsNullOrWhiteSpace(config.SelectedDeviceSerial)
                ? "USB OTG (AOAv2)"
                : $"USB OTG ({config.SelectedDeviceSerial.Trim()})";
        }

        if (!string.IsNullOrWhiteSpace(overrideEndpoint))
        {
            return overrideEndpoint.Trim();
        }

        if (config.ConnectionMode == ConnectionTargetMode.WirelessTcpIp &&
            !string.IsNullOrWhiteSpace(config.LastTcpIpEndpoint))
        {
            return config.LastTcpIpEndpoint.Trim();
        }

        if (!string.IsNullOrWhiteSpace(config.SelectedDeviceSerial))
        {
            return config.SelectedDeviceSerial.Trim();
        }

        return config.DeviceSelector switch
        {
            ScrcpyDeviceSelector.UsbOnly => "Auto USB Device",
            ScrcpyDeviceSelector.TcpIpOnly => "Auto TCP/IP Device",
            _ => "Auto Device"
        };
    }

    public static string DescribeActiveCombination(AppConfig cfg)
    {
        ScrcpyOperationMode mode = cfg.EffectiveOperationMode;
        var tags = new List<string>(7)
        {
            mode switch
            {
                ScrcpyOperationMode.Display => "Display",
                ScrcpyOperationMode.VirtualDisplay => cfg.FlexDisplay ? "Virtual Display (Flex)" : "Virtual Display",
                ScrcpyOperationMode.Camera => LocalizationManager.Tr(
                    $"Camera ({(string.IsNullOrWhiteSpace(cfg.CameraId) ? cfg.CameraFacing : $"ID {cfg.CameraId}")})",
                    $"Kamera ({(string.IsNullOrWhiteSpace(cfg.CameraId) ? cfg.CameraFacing : $"ID {cfg.CameraId}")})"),
                ScrcpyOperationMode.NoVideo => "No Video",
                ScrcpyOperationMode.Otg => "OTG USB (AOAv2)",
                _ => "Display"
            }
        };

        if (mode != ScrcpyOperationMode.Otg)
        {
            tags.Add(cfg.NoAudio
                ? "No Audio"
                : cfg.AudioDup
                    ? "Audio Dup"
                    : LocalizationManager.Tr("Audio to PC", "Audio ke PC"));
        }

        if (cfg.EnableRecording && mode != ScrcpyOperationMode.Otg)
        {
            tags.Add(cfg.NoVideoPlayback && cfg.NoAudioPlayback
                ? LocalizationManager.Tr("Record (No Playback)", "Rekam (Tanpa Playback)")
                : LocalizationManager.Tr("Record", "Rekam"));
        }

        if (cfg.ReadOnlyNoControl && mode != ScrcpyOperationMode.Otg)
        {
            tags.Add("Read-Only");
        }
        else if (mode == ScrcpyOperationMode.Otg)
        {
            var otgInputs = new List<string>(3);
            if (cfg.UseUhidKeyboard) otgInputs.Add("Keyboard");
            if (cfg.UseUhidMouse) otgInputs.Add("Mouse");
            if (cfg.GamepadEnabled) otgInputs.Add("Gamepad");
            if (otgInputs.Count > 0) tags.Add(string.Join('+', otgInputs) + " AOA");
        }
        else if (mode != ScrcpyOperationMode.Camera)
        {
            if (cfg.IsVideoDisplayExpected)
            {
                if (cfg.UseUhidMouse && cfg.UseUhidKeyboard) tags.Add("Mouse + Keyboard UHID");
                else if (cfg.UseUhidMouse) tags.Add("Mouse UHID");
                else if (cfg.UseUhidKeyboard) tags.Add(LocalizationManager.Tr("Touch + Keyboard UHID", "Mode Sentuh + Keyboard UHID"));
                else tags.Add(LocalizationManager.Tr("Touch Mode", "Mode Sentuh"));
            }
            else
            {
                if (cfg.UseUhidKeyboard && cfg.UseUhidMouse) tags.Add("Keyboard + Mouse UHID");
                else if (cfg.UseUhidKeyboard) tags.Add("Keyboard UHID");
                else if (cfg.UseUhidMouse) tags.Add("Mouse UHID");
            }

            if (cfg.GamepadEnabled) tags.Add("Gamepad UHID");
        }

        if (cfg.TurnScreenOff && mode != ScrcpyOperationMode.Otg && !cfg.ReadOnlyNoControl)
        {
            tags.Add(LocalizationManager.Tr("Screen Off", "Layar Ponsel Mati"));
        }
        if (cfg.StayAwake && mode != ScrcpyOperationMode.Otg && !cfg.ReadOnlyNoControl)
        {
            tags.Add("Stay Awake");
        }

        return string.Join(" + ", tags);
    }

    /// <summary>
    /// Tokenizes a Windows command-line fragment following CommandLineToArgvW backslash/quote rules
    /// (matching scrcpy/app/src/main.c) while stripping control characters.
    /// </summary>
    public static IEnumerable<string> SplitCommandLineArgs(string commandLine)
    {
        if (string.IsNullOrWhiteSpace(commandLine))
        {
            yield break;
        }

        var current = new StringBuilder();
        bool inQuotes = false;
        bool hasToken = false;
        int i = 0;

        while (i < commandLine.Length)
        {
            char ch = commandLine[i];
            if (char.IsControl(ch))
            {
                if (!inQuotes && hasToken)
                {
                    yield return current.ToString();
                    current.Clear();
                    hasToken = false;
                }
                i++;
                continue;
            }

            if (char.IsWhiteSpace(ch) && !inQuotes)
            {
                if (hasToken)
                {
                    yield return current.ToString();
                    current.Clear();
                    hasToken = false;
                }
                i++;
                continue;
            }

            if (ch == '\\')
            {
                int backslashes = 0;
                while (i < commandLine.Length && commandLine[i] == '\\')
                {
                    backslashes++;
                    i++;
                }

                if (i < commandLine.Length && commandLine[i] == '"')
                {
                    current.Append('\\', backslashes / 2);
                    hasToken = true;
                    if (backslashes % 2 == 1)
                    {
                        current.Append('"');
                    }
                    else
                    {
                        inQuotes = !inQuotes;
                    }
                    i++;
                }
                else
                {
                    current.Append('\\', backslashes);
                    hasToken = true;
                }
                continue;
            }

            if (ch == '"')
            {
                if (inQuotes && i + 1 < commandLine.Length && commandLine[i + 1] == '"')
                {
                    current.Append('"');
                    hasToken = true;
                    i += 2;
                }
                else
                {
                    inQuotes = !inQuotes;
                    hasToken = true;
                    i++;
                }
                continue;
            }

            current.Append(ch);
            hasToken = true;
            i++;
        }

        if (hasToken)
        {
            yield return current.ToString();
        }
    }

    /// <summary>
    /// Formats a single Windows command-line argument using the Microsoft CRT / scrcpy
    /// sc_command_serialize_windows() backslash-escaping algorithm and quoting shell metacharacters.
    /// </summary>
    public static string FormatWindowsArgument(string argument)
    {
        if (argument is null)
        {
            return "\"\"";
        }

        string safe = EndpointValidator.HasNoControlChars(argument)
            ? argument
            : EndpointValidator.StripControlChars(argument);

        if (safe.Length == 0)
        {
            return "\"\"";
        }

        bool needsQuotes = false;
        const string shellMeta = "\"&|<>^;%$`()'";
        foreach (char ch in safe)
        {
            if (char.IsWhiteSpace(ch) || shellMeta.Contains(ch))
            {
                needsQuotes = true;
                break;
            }
        }

        if (!needsQuotes)
        {
            return safe;
        }

        var sb = new StringBuilder(safe.Length + 4);
        sb.Append('"');
        int backslashes = 0;

        foreach (char ch in safe)
        {
            if (ch == '\\')
            {
                backslashes++;
            }
            else if (ch == '"')
            {
                if (backslashes > 0)
                {
                    sb.Append('\\', backslashes * 2);
                    backslashes = 0;
                }
                sb.Append("\\\"");
            }
            else
            {
                if (backslashes > 0)
                {
                    sb.Append('\\', backslashes);
                    backslashes = 0;
                }
                sb.Append(ch);
            }
        }

        if (backslashes > 0)
        {
            sb.Append('\\', backslashes * 2);
        }

        sb.Append('"');
        return sb.ToString();
    }

    public static string SerializeWindowsCommandLine(string executable, IReadOnlyList<string> arguments)
    {
        var parts = new List<string>(arguments.Count + 1) { FormatWindowsArgument(executable) };
        foreach (string arg in arguments)
        {
            parts.Add(FormatWindowsArgument(arg));
        }

        return string.Join(' ', parts);
    }

    private static void AppendConnectionArguments(
        List<string> args,
        AppConfig config,
        ScrcpyOperationMode mode,
        string? overrideTcpIpEndpoint)
    {
        if (mode == ScrcpyOperationMode.Otg)
        {
            if (EndpointValidator.IsSafeAdbSerialOrTarget(config.SelectedDeviceSerial) &&
                !config.SelectedDeviceSerial.Contains(':'))
            {
                args.Add($"--serial={config.SelectedDeviceSerial.Trim()}");
            }
            return;
        }

        bool explicitTargetSet = false;
        if (EndpointValidator.IsSafeAdbSerialOrTarget(overrideTcpIpEndpoint))
        {
            args.Add($"--tcpip={overrideTcpIpEndpoint!.Trim()}");
            explicitTargetSet = true;
        }
        else if (config.ConnectionMode == ConnectionTargetMode.WirelessTcpIp &&
                 EndpointValidator.IsSafeAdbSerialOrTarget(config.LastTcpIpEndpoint))
        {
            args.Add($"--tcpip={config.LastTcpIpEndpoint.Trim()}");
            explicitTargetSet = true;
        }
        else if (EndpointValidator.IsSafeAdbSerialOrTarget(config.SelectedDeviceSerial))
        {
            args.Add($"--serial={config.SelectedDeviceSerial.Trim()}");
            explicitTargetSet = true;
        }

        if (!explicitTargetSet)
        {
            if (config.DeviceSelector == ScrcpyDeviceSelector.UsbOnly)
            {
                args.Add("--select-usb");
            }
            else if (config.DeviceSelector == ScrcpyDeviceSelector.TcpIpOnly)
            {
                args.Add("--select-tcpip");
            }
        }

        if (config.ForceAdbForward) args.Add("--force-adb-forward");
        if (EndpointValidator.IsValidPortRange(config.PortRange)) args.Add($"--port={config.PortRange.Trim()}");
        if (EndpointValidator.IsValidIpv4(config.TunnelHost)) args.Add($"--tunnel-host={config.TunnelHost.Trim()}");
        if (EndpointValidator.IsValidPort(config.TunnelPort)) args.Add($"--tunnel-port={config.TunnelPort}");
    }

    private static void AppendVideoModeArguments(
        List<string> args,
        AppConfig config,
        bool isCamera,
        bool isVirtualDisplay,
        bool videoPlayback,
        bool audioPlayback,
        bool hasControl,
        bool hasAnyNoVideoInput)
    {
        if (isCamera)
        {
            args.Add("--video-source=camera");
        }
        else if (isVirtualDisplay)
        {
            string? vdSpec = config.VirtualDisplaySpec?.Trim();
            args.Add(string.IsNullOrEmpty(vdSpec) ? "--new-display" : $"--new-display={vdSpec}");
        }

        if (!videoPlayback && !audioPlayback)
        {
            args.Add("--no-playback");
            if ((!hasAnyNoVideoInput || isCamera) && !config.EnableRecording)
            {
                args.Add("--no-window");
            }
            else
            {
                AddInvisibleShieldWindowArgs(args);
            }
        }
        else if (!videoPlayback)
        {
            args.Add("--no-video-playback");
            if ((!hasAnyNoVideoInput || isCamera) && !config.EnableRecording)
            {
                args.Add("--no-window");
            }
            else
            {
                AddInvisibleShieldWindowArgs(args);
            }
        }
        else
        {
            args.Add("--window-title=ScrcpyDeck Embedded Display");
            args.Add("--window-borderless");
            args.Add("--window-x=-24000");
            args.Add("--window-y=-24000");
            args.Add("--no-window-aspect-ratio-lock");
            args.Add("--background-color=141414");

            if (!string.IsNullOrWhiteSpace(config.RenderDriver) &&
                !string.Equals(config.RenderDriver, "auto", StringComparison.OrdinalIgnoreCase))
            {
                args.Add($"--render-driver={config.RenderDriver.Trim().ToLowerInvariant()}");
            }
        }

        if (isCamera)
        {
            AppendCameraArguments(args, config);
        }
        else
        {
            AppendDisplayArguments(args, config, isVirtualDisplay, hasControl);
        }

        if (!string.IsNullOrWhiteSpace(config.VideoBitRate)) args.Add($"--video-bit-rate={config.VideoBitRate.Trim()}");
        if (!string.IsNullOrWhiteSpace(config.MaxFps)) args.Add($"--max-fps={config.MaxFps.Trim()}");
        if (!string.IsNullOrWhiteSpace(config.VideoCodec) &&
            !string.Equals(config.VideoCodec, "h264", StringComparison.OrdinalIgnoreCase))
        {
            args.Add($"--video-codec={config.VideoCodec.Trim().ToLowerInvariant()}");
        }
        if (!string.IsNullOrWhiteSpace(config.VideoEncoder)) args.Add($"--video-encoder={config.VideoEncoder.Trim()}");
        if (!string.IsNullOrWhiteSpace(config.VideoCodecOptions)) args.Add($"--video-codec-options={config.VideoCodecOptions.Trim()}");

        string capOri = config.CaptureOrientation?.Trim() ?? string.Empty;
        if (config.CaptureOrientationLock)
        {
            args.Add($"--capture-orientation=@{capOri}");
        }
        else if (!string.IsNullOrEmpty(capOri) && capOri != "0")
        {
            args.Add($"--capture-orientation={capOri}");
        }

        if (!string.IsNullOrWhiteSpace(config.DisplayOrientation) && config.DisplayOrientation.Trim() != "0")
        {
            args.Add($"--display-orientation={config.DisplayOrientation.Trim()}");
        }
        if (!string.IsNullOrWhiteSpace(config.CustomAngle) && config.CustomAngle.Trim() != "0")
        {
            args.Add($"--angle={config.CustomAngle.Trim()}");
        }
        if (!string.IsNullOrWhiteSpace(config.RenderFit) &&
            !string.Equals(config.RenderFit, "auto", StringComparison.OrdinalIgnoreCase))
        {
            args.Add($"--render-fit={config.RenderFit.Trim().ToLowerInvariant()}");
        }
        if (!string.IsNullOrWhiteSpace(config.HwDec) &&
            !string.Equals(config.HwDec, "auto", StringComparison.OrdinalIgnoreCase))
        {
            args.Add($"--hwdec={config.HwDec.Trim().ToLowerInvariant()}");
        }

        if (config.VideoBufferMs > 0) args.Add($"--video-buffer={config.VideoBufferMs}");
        if (config.MinSizeAlignment is 2 or 4 or 8 or 16) args.Add($"--min-size-alignment={config.MinSizeAlignment}");
        if (config.PrintFps && videoPlayback) args.Add("--print-fps");
        if (config.NoMipmaps) args.Add("--no-mipmaps");
        if (config.NoDownsizeOnError) args.Add("--no-downsize-on-error");
        if (config.IgnoreVideoEncoderConstraints) args.Add("--ignore-video-encoder-constraints");
    }

    private static void AppendCameraArguments(List<string> args, AppConfig config)
    {
        if (!string.IsNullOrWhiteSpace(config.CameraId))
        {
            args.Add($"--camera-id={config.CameraId.Trim()}");
        }
        else if (!string.IsNullOrWhiteSpace(config.CameraFacing) &&
                 !string.Equals(config.CameraFacing, "any", StringComparison.OrdinalIgnoreCase))
        {
            args.Add($"--camera-facing={config.CameraFacing.Trim().ToLowerInvariant()}");
        }

        if (!string.IsNullOrWhiteSpace(config.CameraSize))
        {
            args.Add($"--camera-size={config.CameraSize.Trim()}");
        }
        else
        {
            if (config.MaxSize > 0) args.Add($"--max-size={config.MaxSize}");
            if (!string.IsNullOrWhiteSpace(config.CameraAspectRatio)) args.Add($"--camera-ar={config.CameraAspectRatio.Trim()}");
        }

        if (!string.IsNullOrWhiteSpace(config.CameraFps)) args.Add($"--camera-fps={config.CameraFps.Trim()}");
        if (config.CameraHighSpeed && !string.IsNullOrWhiteSpace(config.CameraFps)) args.Add("--camera-high-speed");
        if (config.CameraTorch) args.Add("--camera-torch");
        if (!string.IsNullOrWhiteSpace(config.CameraZoom)) args.Add($"--camera-zoom={config.CameraZoom.Trim()}");
    }

    private static void AppendDisplayArguments(List<string> args, AppConfig config, bool isVirtualDisplay, bool hasControl)
    {
        if (!isVirtualDisplay && !string.IsNullOrWhiteSpace(config.DisplayId) && config.DisplayId.Trim() != "0")
        {
            args.Add($"--display-id={config.DisplayId.Trim()}");
        }

        if (config.MaxSize > 0) args.Add($"--max-size={config.MaxSize}");

        if (isVirtualDisplay)
        {
            if (config.FlexDisplay && hasControl) args.Add("--flex-display");
            if (!string.IsNullOrWhiteSpace(config.VirtualDisplayName)) args.Add($"--vd-name={config.VirtualDisplayName.Trim()}");
            if (config.NoVdSystemDecorations) args.Add("--no-vd-system-decorations");
            if (config.NoVdDestroyContent) args.Add("--no-vd-destroy-content");
        }

        if ((isVirtualDisplay || (!string.IsNullOrWhiteSpace(config.DisplayId) && config.DisplayId.Trim() != "0")) &&
            !string.IsNullOrWhiteSpace(config.DisplayImePolicy))
        {
            args.Add($"--display-ime-policy={config.DisplayImePolicy.Trim().ToLowerInvariant()}");
        }

        if (hasControl && !string.IsNullOrWhiteSpace(config.StartApp))
        {
            string prefix = (config.StartAppForceStop ? "+" : string.Empty) +
                            (config.StartAppFuzzySearch ? "?" : string.Empty);
            string appName = config.StartApp.Trim();
            args.Add(appName.StartsWith('+') || appName.StartsWith('?')
                ? $"--start-app={appName}"
                : $"--start-app={prefix}{appName}");
        }

        if (!string.IsNullOrWhiteSpace(config.Crop) && !(isVirtualDisplay && config.FlexDisplay))
        {
            args.Add($"--crop={config.Crop.Trim()}");
        }
    }

    private static void AppendInputArguments(
        List<string> args,
        AppConfig config,
        bool videoEnabled,
        bool isCamera,
        bool videoPlayback,
        bool hasControl,
        bool hasAnyNoVideoInput)
    {
        if (!hasControl)
        {
            if ((videoEnabled || hasAnyNoVideoInput) && !args.Contains("--no-control"))
            {
                args.Add("--no-control");
            }
            return;
        }

        if (isCamera)
        {
            return;
        }

        if (!videoEnabled || !videoPlayback)
        {
            args.Add(config.UseUhidKeyboard ? "--keyboard=uhid" : "--keyboard=disabled");
            args.Add(config.UseUhidMouse ? "--mouse=uhid" : "--mouse=disabled");
        }
        else
        {
            string mouseArg = config.UseUhidMouse
                ? "uhid"
                : config.DisableMouseInput ? "disabled" : "sdk";
            args.Add($"--mouse={mouseArg}");

            string keyboardArg = config.UseUhidKeyboard
                ? "uhid"
                : config.DisableKeyboardInput ? "disabled" : "sdk";
            args.Add($"--keyboard={keyboardArg}");

            if (keyboardArg == "sdk")
            {
                if (config.KeyboardSdkInjectMode == ScrcpyKeyInjectMode.PreferText) args.Add("--prefer-text");
                else if (config.KeyboardSdkInjectMode == ScrcpyKeyInjectMode.RawKeyEvents) args.Add("--raw-key-events");
                if (config.NoKeyRepeat) args.Add("--no-key-repeat");
            }

            if (mouseArg == "sdk" && config.NoMouseHover) args.Add("--no-mouse-hover");
        }

        if (config.GamepadEnabled) args.Add("--gamepad=uhid");
        if (EndpointValidator.IsValidMouseBind(config.MouseBind)) args.Add($"--mouse-bind={config.MouseBind.Trim()}");
        if (config.NoClipboardAutosync) args.Add("--no-clipboard-autosync");
        if (config.LegacyPaste) args.Add("--legacy-paste");
        if (config.ShowTouches) args.Add("--show-touches");
        if (!string.IsNullOrWhiteSpace(config.PushTarget)) args.Add($"--push-target={config.PushTarget.Trim()}");
    }

    private static void AppendAudioArguments(List<string> args, AppConfig config, bool audioEnabled)
    {
        if (!audioEnabled)
        {
            args.Add("--no-audio");
            return;
        }

        if (config.NoAudioPlayback && !args.Contains("--no-playback"))
        {
            args.Add("--no-audio-playback");
        }

        string audioSource = (config.AudioSource ?? "auto").Trim().ToLowerInvariant();
        if (config.AudioDup)
        {
            args.Add("--audio-source=playback");
            args.Add("--audio-dup");
        }
        else if (!string.IsNullOrEmpty(audioSource) && audioSource != "auto")
        {
            args.Add($"--audio-source={audioSource}");
        }

        if (!string.IsNullOrWhiteSpace(config.AudioCodec) &&
            !string.Equals(config.AudioCodec, "opus", StringComparison.OrdinalIgnoreCase))
        {
            args.Add($"--audio-codec={config.AudioCodec.Trim().ToLowerInvariant()}");
        }

        bool isFlacOrRaw = string.Equals(config.AudioCodec, "flac", StringComparison.OrdinalIgnoreCase) ||
                           string.Equals(config.AudioCodec, "raw", StringComparison.OrdinalIgnoreCase);
        bool isRaw = string.Equals(config.AudioCodec, "raw", StringComparison.OrdinalIgnoreCase);

        if (!string.IsNullOrWhiteSpace(config.AudioBitRate) && !isFlacOrRaw)
        {
            args.Add($"--audio-bit-rate={config.AudioBitRate.Trim()}");
        }

        if (config.AudioBufferMs > 0) args.Add($"--audio-buffer={config.AudioBufferMs}");
        if (config.AudioOutputBufferMs > 0) args.Add($"--audio-output-buffer={config.AudioOutputBufferMs}");
        if (!string.IsNullOrWhiteSpace(config.AudioEncoder) && !isRaw) args.Add($"--audio-encoder={config.AudioEncoder.Trim()}");
        if (!string.IsNullOrWhiteSpace(config.AudioCodecOptions) && !isRaw) args.Add($"--audio-codec-options={config.AudioCodecOptions.Trim()}");
        if (config.RequireAudio) args.Add("--require-audio");
    }

    private static void AppendRecordingAndLifecycleArguments(
        List<string> args,
        AppConfig config,
        bool videoPlayback,
        bool hasControl,
        string? resolvedRecordPath)
    {
        if (config.EnableRecording)
        {
            string recPath = !string.IsNullOrWhiteSpace(resolvedRecordPath)
                ? resolvedRecordPath
                : ScrcpyConfigValidator.ResolveRecordingOutputPath(config);
            args.Add($"--record={recPath}");

            string explicitRecFmt = (config.RecordFormat ?? "auto").Trim().ToLowerInvariant();
            if (!string.IsNullOrEmpty(explicitRecFmt) && explicitRecFmt != "auto")
            {
                args.Add($"--record-format={explicitRecFmt}");
            }

            if (!string.IsNullOrWhiteSpace(config.RecordOrientation) && config.RecordOrientation.Trim() != "0")
            {
                args.Add($"--record-orientation={config.RecordOrientation.Trim()}");
            }
        }

        if (config.TimeLimitSeconds > 0) args.Add($"--time-limit={config.TimeLimitSeconds}");

        if (hasControl)
        {
            if (config.TurnScreenOff) args.Add("--turn-screen-off");
            if (config.StayAwake) args.Add("--stay-awake");
            if (config.KeepActive) args.Add("--keep-active");
            if (config.PowerOffOnClose) args.Add("--power-off-on-close");
        }

        if (config.NoPowerOn) args.Add("--no-power-on");
        if (config.ScreenOffTimeoutSeconds > 0) args.Add($"--screen-off-timeout={config.ScreenOffTimeoutSeconds}");
        if (config.DisableScreensaver) args.Add("--disable-screensaver");
        if (config.NoCleanup) args.Add("--no-cleanup");
        if (config.KillAdbOnClose) args.Add("--kill-adb-on-close");
        if (config.AlwaysOnTop && videoPlayback) args.Add("--always-on-top");
    }

    private static void AddInvisibleShieldWindowArgs(List<string> args)
    {
        int logicalScreenW = 1920;
        int logicalScreenH = 1080;
        try
        {
            logicalScreenW = Math.Max(640, (int)Math.Round(SystemParameters.PrimaryScreenWidth));
            logicalScreenH = Math.Max(480, (int)Math.Round(SystemParameters.PrimaryScreenHeight));
        }
        catch
        {
            // Fallback to standard Full HD logical size in headless test environments
        }

        args.Add("--render-driver=software");
        args.Add($"--window-title={MirrorlessWindowTitle}");
        args.Add("--window-borderless");
        args.Add("--window-x=-24000");
        args.Add("--window-y=-24000");
        args.Add($"--window-width={logicalScreenW}");
        args.Add($"--window-height={logicalScreenH}");
    }

    private static void AddVerbosityAndExtraArgs(List<string> args, AppConfig config)
    {
        if (!string.IsNullOrWhiteSpace(config.Verbosity) &&
            !string.Equals(config.Verbosity, "info", StringComparison.OrdinalIgnoreCase))
        {
            args.Add($"--verbosity={config.Verbosity.Trim().ToLowerInvariant()}");
        }

        if (!string.IsNullOrWhiteSpace(config.ExtraArguments))
        {
            args.AddRange(SplitCommandLineArgs(config.ExtraArguments));
        }
    }
}
