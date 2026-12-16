using System.IO;
using ScrcpyDeck.Models;
using ScrcpyDeck.UI;
using ScrcpyDeck.Validation;

namespace ScrcpyDeck.Services;

/// <summary>
/// Validates AppConfig mode combinations, network/CLI security constraints, and resolves
/// recording container formats and output paths.
/// </summary>
public static class ScrcpyConfigValidator
{
    private static readonly Dictionary<string, (string RequiredCodec, string ErrorEn, string ErrorId)> ExactAudioCodecContainers =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["opus"] = ("opus", "OPUS recording format requires Audio Codec = opus.", "Format rekaman OPUS membutuhkan Audio Codec = opus."),
            ["aac"] = ("aac", "AAC recording format requires Audio Codec = aac.", "Format rekaman AAC membutuhkan Audio Codec = aac."),
            ["flac"] = ("flac", "FLAC recording format requires Audio Codec = flac.", "Format rekaman FLAC membutuhkan Audio Codec = flac."),
            ["wav"] = ("raw", "WAV recording format requires Audio Codec = raw.", "Format rekaman WAV membutuhkan Audio Codec = raw.")
        };

    public static bool ValidateConfiguration(AppConfig config, out string errorMessage)
    {
        if (!ValidateSecurityAndNetworkFields(config, out errorMessage))
        {
            return false;
        }

        config.NormalizeAndSync();
        ScrcpyOperationMode mode = config.EffectiveOperationMode;

        if (mode == ScrcpyOperationMode.Otg)
        {
            if (config.ReadOnlyNoControl)
            {
                errorMessage = LocalizationManager.Tr(
                    "USB OTG mode cannot be combined with Read-Only (--no-control). Uncheck Read-Only first.",
                    "Mode OTG USB tidak bisa digabung dengan Read-Only (--no-control). Nonaktifkan Read-Only terlebih dahulu.");
                return false;
            }

            if (!config.UseUhidKeyboard && !config.UseUhidMouse && !config.GamepadEnabled)
            {
                errorMessage = LocalizationManager.Tr(
                    "USB OTG mode requires at least one input enabled (Keyboard, Mouse, or Gamepad).",
                    "Mode OTG USB membutuhkan minimal satu input aktif (Keyboard, Mouse, atau Gamepad).");
                return false;
            }

            if (config.EnableRecording)
            {
                errorMessage = LocalizationManager.Tr(
                    "USB OTG mode does not support screen/audio recording (--record).",
                    "Mode OTG USB tidak mendukung perekaman layar atau audio (--record).");
                return false;
            }

            errorMessage = string.Empty;
            return true;
        }

        bool videoEnabled = mode != ScrcpyOperationMode.NoVideo;
        bool audioEnabled = !config.NoAudio;
        bool hasInput = !config.ReadOnlyNoControl &&
                        mode != ScrcpyOperationMode.Camera &&
                        (config.UseUhidKeyboard || config.UseUhidMouse || config.GamepadEnabled ||
                         (videoEnabled && !config.NoVideoPlayback && (!config.DisableKeyboardInput || !config.DisableMouseInput)));

        if (!videoEnabled && !audioEnabled && !hasInput)
        {
            errorMessage = LocalizationManager.Tr(
                "When both No Video and No Audio are enabled, turn on PC Keyboard, PC Mouse, or Gamepad so scrcpy has something to run.",
                "Saat No Video dan No Audio keduanya aktif, nyalakan minimal Keyboard PC, Mouse PC, atau Gamepad agar ada fitur yang berjalan.");
            return false;
        }

        if (config.EnableRecording && !ValidateRecording(config, videoEnabled, audioEnabled, out errorMessage))
        {
            return false;
        }

        if (mode == ScrcpyOperationMode.VirtualDisplay && config.FlexDisplay && config.ReadOnlyNoControl)
        {
            errorMessage = LocalizationManager.Tr(
                "Flex Display (-x) cannot be combined with Read-Only (--no-control).",
                "Flex Display (-x) tidak dapat digabung dengan Read-Only (--no-control).");
            return false;
        }

        if (mode == ScrcpyOperationMode.Camera && config.CameraHighSpeed && string.IsNullOrWhiteSpace(config.CameraFps))
        {
            errorMessage = LocalizationManager.Tr(
                "Camera High-Speed mode (--camera-high-speed) requires a Camera FPS value (e.g. 120 or 240).",
                "Mode Camera High-Speed (--camera-high-speed) membutuhkan nilai Camera FPS (mis. 120 atau 240).");
            return false;
        }

        errorMessage = string.Empty;
        return true;
    }

    public static bool ValidateSecurityAndNetworkFields(AppConfig config, out string errorMessage)
    {
        if (!string.IsNullOrWhiteSpace(config.TunnelHost) && !EndpointValidator.IsValidIpv4(config.TunnelHost))
        {
            errorMessage = LocalizationManager.Tr(
                $"Invalid Tunnel Host '{config.TunnelHost.Trim()}'. Enter a valid IPv4 address (e.g. 192.168.1.2).",
                $"Tunnel Host '{config.TunnelHost.Trim()}' tidak valid. Masukkan alamat IPv4 yang valid (contoh: 192.168.1.2).");
            return false;
        }

        if (config.TunnelPort < 0 || config.TunnelPort > 65535)
        {
            errorMessage = LocalizationManager.Tr(
                "Tunnel Port must be between 0 (disabled) and 65535.",
                "Tunnel Port harus berada di antara 0 (nonaktif) dan 65535.");
            return false;
        }

        if (!string.IsNullOrWhiteSpace(config.PortRange) && !EndpointValidator.IsValidPortRange(config.PortRange))
        {
            errorMessage = LocalizationManager.Tr(
                $"Invalid Port Range '{config.PortRange.Trim()}'. Use a single port (e.g. 27183) or range (e.g. 27183:27199) within 1-65535.",
                $"Port Range '{config.PortRange.Trim()}' tidak valid. Gunakan satu port (mis. 27183) atau rentang (mis. 27183:27199) antara 1-65535.");
            return false;
        }

        if (!string.IsNullOrWhiteSpace(config.MouseBind) && !EndpointValidator.IsValidMouseBind(config.MouseBind))
        {
            errorMessage = LocalizationManager.Tr(
                $"Invalid Mouse Bind '{config.MouseBind.Trim()}'. Expected 4 or 4:4 chars from '+', '-', 'b', 'h', 's', 'n' (e.g. bhsn:++++).",
                $"Mouse Bind '{config.MouseBind.Trim()}' tidak valid. Harus 4 atau 4:4 karakter dari '+', '-', 'b', 'h', 's', 'n' (mis. bhsn:++++).");
            return false;
        }

        if (!EndpointValidator.HasNoControlChars(config.ExtraArguments) ||
            !EndpointValidator.HasNoControlChars(config.PushTarget) ||
            !EndpointValidator.HasNoControlChars(config.RecordFilePath) ||
            !EndpointValidator.HasNoControlChars(config.StartApp))
        {
            errorMessage = LocalizationManager.Tr(
                "Configuration contains unsupported control characters (CR/LF/NUL).",
                "Konfigurasi mengandung karakter kontrol yang tidak didukung (CR/LF/NUL).");
            return false;
        }

        // Mirror scrcpy/app/src/server.c validate_string() checks for parameters sent through adb shell
        (string Name, string? Value)[] serverParams =
        [
            ("Max FPS", config.MaxFps),
            ("Custom Angle", config.CustomAngle),
            ("Crop", config.Crop),
            ("Camera ID", config.CameraId),
            ("Camera Size", config.CameraSize),
            ("Camera Aspect Ratio", config.CameraAspectRatio),
            ("Camera Zoom", config.CameraZoom),
            ("Video Codec Options", config.VideoCodecOptions),
            ("Audio Codec Options", config.AudioCodecOptions),
            ("Video Encoder", config.VideoEncoder),
            ("Audio Encoder", config.AudioEncoder),
            ("Virtual Display Spec", config.VirtualDisplaySpec),
            ("Virtual Display Name", config.VirtualDisplayName)
        ];

        foreach (var (name, value) in serverParams)
        {
            string? trimmed = value?.Trim();
            if (!string.IsNullOrEmpty(trimmed) && !EndpointValidator.IsSafeScrcpyServerParam(trimmed))
            {
                errorMessage = LocalizationManager.Tr(
                    $"Parameter '{name}' contains shell characters disallowed by scrcpy ({trimmed}).",
                    $"Parameter '{name}' mengandung karakter shell yang dilarang oleh scrcpy ({trimmed}).");
                return false;
            }
        }

        errorMessage = string.Empty;
        return true;
    }

    private static bool ValidateRecording(AppConfig config, bool videoEnabled, bool audioEnabled, out string errorMessage)
    {
        if (!videoEnabled && !audioEnabled)
        {
            errorMessage = LocalizationManager.Tr(
                "Recording (--record) requires Video or Audio to be enabled.",
                "Perekaman (--record) membutuhkan minimal Video atau Audio aktif.");
            return false;
        }

        string fmt = ResolveEffectiveRecordFormat(config, videoEnabled);
        if (videoEnabled && fmt is "m4a" or "mka" or "opus" or "aac" or "flac" or "wav")
        {
            errorMessage = LocalizationManager.Tr(
                $"Recording format '{fmt}' supports audio only. Use 'mp4' or 'mkv' when video is enabled, or choose No Video mode.",
                $"Format rekaman '{fmt}' hanya untuk audio. Gunakan 'mp4' atau 'mkv' saat video aktif, atau pilih mode No Video.");
            return false;
        }

        if (fmt == "mp4" && string.Equals(config.VideoCodec, "vp8", StringComparison.OrdinalIgnoreCase))
        {
            errorMessage = LocalizationManager.Tr(
                "MP4 recording format does not support VP8 video. Switch to H.264 / H.265 / AV1 or use MKV.",
                "Format rekaman MP4 tidak mendukung codec video VP8. Ganti ke H.264 / H.265 / AV1 atau gunakan format MKV.");
            return false;
        }

        if (fmt is "mp4" or "m4a" && audioEnabled && string.Equals(config.AudioCodec, "raw", StringComparison.OrdinalIgnoreCase))
        {
            errorMessage = LocalizationManager.Tr(
                "MP4/M4A recording format does not support RAW audio. Switch to Opus/AAC/FLAC or use MKV/WAV.",
                "Format rekaman MP4/M4A tidak mendukung codec audio RAW. Ganti ke Opus/AAC/FLAC atau gunakan MKV/WAV.");
            return false;
        }

        if (ExactAudioCodecContainers.TryGetValue(fmt, out var rule) &&
            !string.Equals(config.AudioCodec, rule.RequiredCodec, StringComparison.OrdinalIgnoreCase))
        {
            errorMessage = LocalizationManager.Tr(rule.ErrorEn, rule.ErrorId);
            return false;
        }

        errorMessage = string.Empty;
        return true;
    }

    public static string ResolveEffectiveRecordFormat(AppConfig config, bool videoEnabled)
    {
        string explicitFmt = (config.RecordFormat ?? "auto").Trim().ToLowerInvariant();
        if (!string.IsNullOrEmpty(explicitFmt) && explicitFmt != "auto")
        {
            return explicitFmt;
        }

        string? path = config.RecordFilePath?.Trim();
        if (!string.IsNullOrEmpty(path))
        {
            string ext = Path.GetExtension(path).TrimStart('.').ToLowerInvariant();
            if (ext is "mp4" or "mkv" or "m4a" or "mka" or "opus" or "aac" or "flac" or "wav")
            {
                return ext;
            }
        }

        if (videoEnabled)
        {
            return string.Equals(config.VideoCodec, "vp8", StringComparison.OrdinalIgnoreCase) ? "mkv" : "mp4";
        }

        return (config.AudioCodec ?? "opus").Trim().ToLowerInvariant() switch
        {
            "aac" => "m4a",
            "flac" => "flac",
            "raw" => "wav",
            _ => "opus"
        };
    }

    public static string ResolveRecordingOutputPath(AppConfig config)
    {
        bool videoEnabled = config.EffectiveOperationMode != ScrcpyOperationMode.NoVideo;
        string fmt = ResolveEffectiveRecordFormat(config, videoEnabled);
        string? raw = config.RecordFilePath?.Trim();

        if (!string.IsNullOrWhiteSpace(raw))
        {
            string expanded = Environment.ExpandEnvironmentVariables(raw);
            if (Directory.Exists(expanded))
            {
                return Path.Combine(expanded, $"ScrcpyDeck_{DateTime.Now:yyyyMMdd_HHmmss}.{fmt}");
            }

            if (string.IsNullOrEmpty(Path.GetExtension(expanded)))
            {
                expanded = $"{expanded}.{fmt}";
            }

            string? parent = Path.GetDirectoryName(expanded);
            if (!string.IsNullOrEmpty(parent))
            {
                Directory.CreateDirectory(parent);
            }
            return expanded;
        }

        string videosDir = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
        if (string.IsNullOrWhiteSpace(videosDir))
        {
            videosDir = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        }

        string outDir = Path.Combine(videosDir, "ScrcpyDeck");
        Directory.CreateDirectory(outDir);
        return Path.Combine(outDir, $"ScrcpyDeck_{DateTime.Now:yyyyMMdd_HHmmss}.{fmt}");
    }
}
