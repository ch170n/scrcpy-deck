using ScrcpyDeck.Models;
using ScrcpyDeck.Services;

namespace ScrcpyDeck.Tests;

internal static class ScrcpyCommandAndValidationTests
{
    public static void Register(TestRunner runner)
    {
        runner.Run("ScrcpyConfigValidator_OtgConstraints", () =>
        {
            var cfg = new AppConfig
            {
                OperationMode = ScrcpyOperationMode.Otg,
                ReadOnlyNoControl = true
            };
            TestRunner.AssertFalse(ScrcpyConfigValidator.ValidateConfiguration(cfg, out _), "OTG + ReadOnly invalid");

            cfg.ReadOnlyNoControl = false;
            cfg.UseUhidKeyboard = false;
            cfg.UseUhidMouse = false;
            cfg.GamepadEnabled = false;
            TestRunner.AssertFalse(ScrcpyConfigValidator.ValidateConfiguration(cfg, out _), "OTG without inputs invalid");

            cfg.UseUhidKeyboard = true;
            cfg.EnableRecording = true;
            TestRunner.AssertFalse(ScrcpyConfigValidator.ValidateConfiguration(cfg, out _), "OTG + Recording invalid");

            cfg.EnableRecording = false;
            TestRunner.AssertTrue(ScrcpyConfigValidator.ValidateConfiguration(cfg, out _), "OTG with keyboard valid");
        });

        runner.Run("ScrcpyConfigValidator_RecordingMatrix", () =>
        {
            var cfg = new AppConfig
            {
                OperationMode = ScrcpyOperationMode.NoVideo,
                NoAudio = true,
                UseUhidKeyboard = false,
                UseUhidMouse = false,
                GamepadEnabled = false
            };
            TestRunner.AssertFalse(ScrcpyConfigValidator.ValidateConfiguration(cfg, out _), "NoVideo + NoAudio + NoInput invalid");

            cfg.UseUhidKeyboard = true;
            cfg.EnableRecording = true;
            TestRunner.AssertFalse(ScrcpyConfigValidator.ValidateConfiguration(cfg, out _), "Recording needs video or audio");

            cfg.OperationMode = ScrcpyOperationMode.Display;
            cfg.RecordFormat = "opus";
            cfg.AudioCodec = "opus";
            TestRunner.AssertFalse(ScrcpyConfigValidator.ValidateConfiguration(cfg, out _), "Audio-only format opus invalid with video");

            cfg.RecordFormat = "mp4";
            cfg.VideoCodec = "vp8";
            TestRunner.AssertFalse(ScrcpyConfigValidator.ValidateConfiguration(cfg, out _), "MP4 invalid with VP8");

            cfg.VideoCodec = "h264";
            cfg.NoAudio = false;
            cfg.AudioCodec = "raw";
            TestRunner.AssertFalse(ScrcpyConfigValidator.ValidateConfiguration(cfg, out _), "MP4 invalid with RAW audio");

            cfg.AudioCodec = "aac";
            TestRunner.AssertTrue(ScrcpyConfigValidator.ValidateConfiguration(cfg, out _), "MP4 + H264 + AAC valid");

            cfg.OperationMode = ScrcpyOperationMode.NoVideo;
            cfg.RecordFormat = "wav";
            cfg.AudioCodec = "aac";
            TestRunner.AssertFalse(ScrcpyConfigValidator.ValidateConfiguration(cfg, out _), "WAV requires RAW audio");

            cfg.AudioCodec = "raw";
            TestRunner.AssertTrue(ScrcpyConfigValidator.ValidateConfiguration(cfg, out _), "NoVideo + WAV + RAW valid");
        });

        runner.Run("ScrcpyConfigValidator_VirtualDisplayAndCamera", () =>
        {
            var vdCfg = new AppConfig
            {
                OperationMode = ScrcpyOperationMode.VirtualDisplay,
                FlexDisplay = true,
                ReadOnlyNoControl = true
            };
            TestRunner.AssertFalse(ScrcpyConfigValidator.ValidateConfiguration(vdCfg, out _), "FlexDisplay + ReadOnly invalid");

            var camCfg = new AppConfig
            {
                OperationMode = ScrcpyOperationMode.Camera,
                CameraHighSpeed = true,
                CameraFps = ""
            };
            TestRunner.AssertFalse(ScrcpyConfigValidator.ValidateConfiguration(camCfg, out _), "CameraHighSpeed without FPS invalid");

            camCfg.CameraFps = "120";
            TestRunner.AssertTrue(ScrcpyConfigValidator.ValidateConfiguration(camCfg, out _), "CameraHighSpeed with FPS valid");
        });

        runner.Run("ScrcpyCommandBuilder_DisplayVirtualDisplayCameraAndOtg", () =>
        {
            var vdCfg = new AppConfig
            {
                OperationMode = ScrcpyOperationMode.VirtualDisplay,
                VirtualDisplaySpec = "1920x1080/320",
                FlexDisplay = true,
                StartApp = "org.mozilla.firefox",
                StartAppForceStop = true,
                StartAppFuzzySearch = true,
                NoAudio = false,
                AudioDup = true,
                UseUhidMouse = false,
                UseUhidKeyboard = false,
                ExtraArguments = "--video-codec-options=\"profile=1, level=2\" --stay-awake"
            };

            List<string> args = ScrcpyCommandBuilder.BuildScrcpyArguments(vdCfg);
            TestRunner.AssertTrue(args.Contains("--new-display=1920x1080/320"), "Virtual display spec emitted");
            TestRunner.AssertTrue(args.Contains("--flex-display"), "Flex display emitted");
            TestRunner.AssertTrue(args.Contains("--start-app=+?org.mozilla.firefox"), "StartApp prefix combined");
            TestRunner.AssertTrue(args.Contains("--audio-source=playback") && args.Contains("--audio-dup"), "Audio dup requires playback source");
            TestRunner.AssertTrue(args.Contains("--mouse=sdk") && args.Contains("--keyboard=sdk"), "Display touch mode uses SDK");
            TestRunner.AssertTrue(args.Contains("--video-codec-options=profile=1, level=2"), "Quoted extra arg parsed cleanly");

            var otgCfg = new AppConfig
            {
                OperationMode = ScrcpyOperationMode.Otg,
                SelectedDeviceSerial = "R58M1234",
                UseUhidKeyboard = true,
                UseUhidMouse = false,
                GamepadEnabled = true
            };
            List<string> otgArgs = ScrcpyCommandBuilder.BuildScrcpyArguments(otgCfg);
            TestRunner.AssertTrue(otgArgs.Contains("--otg"), "OTG flag emitted");
            TestRunner.AssertTrue(otgArgs.Contains("--serial=R58M1234"), "USB serial preserved in OTG");
            TestRunner.AssertTrue(otgArgs.Contains("--keyboard=aoa") && otgArgs.Contains("--mouse=disabled") && otgArgs.Contains("--gamepad=aoa"), "AOA input flags emitted");

            var audioOnlyCfg = new AppConfig
            {
                OperationMode = ScrcpyOperationMode.NoVideo,
                NoAudio = false,
                UseUhidKeyboard = false,
                UseUhidMouse = false,
                GamepadEnabled = false
            };
            List<string> headlessArgs = ScrcpyCommandBuilder.BuildScrcpyArguments(audioOnlyCfg);
            TestRunner.AssertTrue(headlessArgs.Contains("--no-video") && headlessArgs.Contains("--no-window") && headlessArgs.Contains("--no-control"), "Audio-only uses --no-window");
        });

        runner.Run("ScrcpySecurity_ValidationQuotingAndCommandLineToArgvW", () =>
        {
            var badTunnel = new AppConfig { TunnelHost = "evil.local;whoami" };
            TestRunner.AssertFalse(ScrcpyConfigValidator.ValidateConfiguration(badTunnel, out _), "Non-IPv4 tunnel host rejected");

            var badPort = new AppConfig { PortRange = "27183:99999" };
            TestRunner.AssertFalse(ScrcpyConfigValidator.ValidateConfiguration(badPort, out _), "Invalid port range rejected");

            var badMouseBind = new AppConfig { MouseBind = "xxxx" };
            TestRunner.AssertFalse(ScrcpyConfigValidator.ValidateConfiguration(badMouseBind, out _), "Invalid mouse bind rejected");

            var badServerParam = new AppConfig { VirtualDisplayName = "Work;id" };
            TestRunner.AssertFalse(ScrcpyConfigValidator.ValidateConfiguration(badServerParam, out _), "Shell chars in server param rejected");

            var validStartApp = new AppConfig
            {
                OperationMode = ScrcpyOperationMode.VirtualDisplay,
                StartApp = "?youtube",
                TunnelHost = "192.168.1.2",
                TunnelPort = 27183,
                PortRange = "27183:27199",
                MouseBind = "bhsn:++++"
            };
            TestRunner.AssertTrue(ScrcpyConfigValidator.ValidateConfiguration(validStartApp, out _), "Valid network/start-app options pass");

            // CommandLineToArgvW backslash/quote tokenization
            List<string> parsed = ScrcpyCommandBuilder.SplitCommandLineArgs("--window-title=\"My \\\"Quoted\\\" Phone\" --record=\"C:\\Temp\\Dir\\\\\"").ToList();
            TestRunner.AssertEqual(2, parsed.Count, "Parsed 2 escaped tokens");
            TestRunner.AssertEqual("--window-title=My \"Quoted\" Phone", parsed[0], "Escaped inner quotes unescaped");
            TestRunner.AssertEqual("--record=C:\\Temp\\Dir\\", parsed[1], "Doubled trailing backslash unescaped");

            // sc_command_serialize_windows()-equivalent quoting for clipboard/log safety
            TestRunner.AssertEqual("\"--record=C:\\My Recordings\\\\\"", ScrcpyCommandBuilder.FormatWindowsArgument("--record=C:\\My Recordings\\"), "Trailing backslash doubled when quoted");
            TestRunner.AssertEqual("\"--window-title=A & B \\\"C\\\"\"", ScrcpyCommandBuilder.FormatWindowsArgument("--window-title=A & B \"C\""), "Shell metacharacters and quotes escaped");
            TestRunner.AssertEqual("--stay-awake", ScrcpyCommandBuilder.FormatWindowsArgument("--stay-awake"), "Simple flag left unquoted");

            // Pairing code masking in ADB logs
            string masked = ScrcpyProcessService.FormatAdbCommandForLog(["pair", "192.168.1.15:37123", "482910"]);
            TestRunner.AssertEqual("> adb pair 192.168.1.15:37123 ******", masked, "Pairing code masked in log");
            TestRunner.AssertFalse(masked.Contains("482910", StringComparison.Ordinal), "Cleartext pairing code absent");
        });
    }
}
