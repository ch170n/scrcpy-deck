using System.IO;
using System.Text.Json;
using ScrcpyDeck.Models;
using ScrcpyDeck.Services;
using ScrcpyDeck.Validation;

namespace ScrcpyDeck.Tests;

internal static class ValidationAndConfigTests
{
    public static void Register(TestRunner runner)
    {
        runner.Run("EndpointValidator_DigitsAndIpPortValidation", () =>
        {
            TestRunner.AssertTrue(EndpointValidator.IsAsciiDigitsOnly("0123456789"), "Should accept ASCII digits");
            TestRunner.AssertFalse(EndpointValidator.IsAsciiDigitsOnly("12a4"), "Should reject letters");
            TestRunner.AssertFalse(EndpointValidator.IsAsciiDigitsOnly("١٢٣"), "Should reject non-ASCII digits");
            TestRunner.AssertFalse(EndpointValidator.IsAsciiDigitsOnly(""), "Should reject empty string");

            TestRunner.AssertTrue(EndpointValidator.IsValidPartialIpPort("192.168."), "Should allow trailing dot while typing");
            TestRunner.AssertTrue(EndpointValidator.IsValidPartialIpPort("192.168.1.25:37123"), "Should allow valid IPv4:Port");
            TestRunner.AssertFalse(EndpointValidator.IsValidPartialIpPort("256.1.1.1"), "Should reject octet > 255");
            TestRunner.AssertFalse(EndpointValidator.IsValidPartialIpPort("192.168.1.1:0"), "Should reject port 0");
            TestRunner.AssertFalse(EndpointValidator.IsValidPartialIpPort("192.168.1.1:65536"), "Should reject port > 65535");
            TestRunner.AssertFalse(EndpointValidator.IsValidPartialIpPort("192..1.1"), "Should reject double dot");

            TestRunner.AssertTrue(EndpointValidator.IsCompleteIpv4Port("10.0.0.5:5555", requirePort: true), "Complete IPv4:Port");
            TestRunner.AssertFalse(EndpointValidator.IsCompleteIpv4Port("10.0.0.5", requirePort: true), "Missing required port");
            TestRunner.AssertTrue(EndpointValidator.IsCompleteIpv4Port("10.0.0.5", requirePort: false), "IPv4 without port when optional");
        });

        runner.Run("EndpointValidator_MouseBindAndAdbSerialSafety", () =>
        {
            TestRunner.AssertTrue(EndpointValidator.IsValidMouseBind("bhsn:++++"), "Valid 4+4 mouse bind");
            TestRunner.AssertTrue(EndpointValidator.IsValidMouseBind("----"), "Valid 4-char mouse bind");
            TestRunner.AssertFalse(EndpointValidator.IsValidMouseBind("bhsn:+++"), "Short group invalid");
            TestRunner.AssertFalse(EndpointValidator.IsValidMouseBind("abcd:++++"), "Unsupported character invalid");

            TestRunner.AssertTrue(EndpointValidator.IsSafeAdbSerialOrTarget("R58M123456A"), "USB serial allowed");
            TestRunner.AssertTrue(EndpointValidator.IsSafeAdbSerialOrTarget("192.168.1.45:5555"), "Wireless endpoint allowed");
            TestRunner.AssertTrue(EndpointValidator.IsSafeAdbSerialOrTarget("adb-R58M1234-xyz._adb-tls-connect._tcp"), "mDNS target allowed");
            TestRunner.AssertFalse(EndpointValidator.IsSafeAdbSerialOrTarget("-e"), "Leading dash option smuggling rejected");
            TestRunner.AssertFalse(EndpointValidator.IsSafeAdbSerialOrTarget("--help"), "Double-dash flag rejected");
            TestRunner.AssertFalse(EndpointValidator.IsSafeAdbSerialOrTarget("abc\ndef"), "Control character rejected");
            TestRunner.AssertFalse(EndpointValidator.IsSafeAdbSerialOrTarget("   "), "Whitespace rejected");

            TestRunner.AssertTrue(EndpointValidator.IsValidIpv4("192.168.1.2"), "Valid IPv4");
            TestRunner.AssertFalse(EndpointValidator.IsValidIpv4("192.168.1.2:5555"), "IPv4 rejects port");
            TestRunner.AssertFalse(EndpointValidator.IsValidIpv4("192.168.1"), "Incomplete IPv4 rejected");

            TestRunner.AssertTrue(EndpointValidator.IsValidPortRange("27183"), "Single port valid");
            TestRunner.AssertTrue(EndpointValidator.IsValidPortRange("27183:27199"), "Port range valid");
            TestRunner.AssertFalse(EndpointValidator.IsValidPortRange("0:27199"), "Port 0 rejected");
            TestRunner.AssertFalse(EndpointValidator.IsValidPortRange("27183:70000"), "Port > 65535 rejected");
            TestRunner.AssertFalse(EndpointValidator.IsValidPortRange("27183:27190:27199"), "Triple port rejected");

            TestRunner.AssertTrue(EndpointValidator.IsSafeScrcpyServerParam("i-frame-interval=2,profile=1"), "Valid codec options");
            TestRunner.AssertTrue(EndpointValidator.IsSafeScrcpyServerParam("1920x1080/420"), "Valid virtual display spec");
            TestRunner.AssertFalse(EndpointValidator.IsSafeScrcpyServerParam("vd;rm -rf /"), "Shell semicolon/space rejected");
            TestRunner.AssertFalse(EndpointValidator.IsSafeScrcpyServerParam("enc$(whoami)"), "Shell substitution rejected");
        });

        runner.Run("AppConfig_SourceGenJsonRoundtripAndCaseInsensitiveShortcuts", () =>
        {
            var original = new AppConfig
            {
                ConfigSchemaVersion = AppConfig.CurrentConfigSchemaVersion,
                OperationMode = ScrcpyOperationMode.VirtualDisplay,
                Theme = AppThemeMode.Light,
                Language = AppLanguage.Indonesian,
                LastTcpIpEndpoint = "192.168.1.88:5555",
                SelectedDeviceSerial = "R58M999999Z",
                ScrcpyShortcutMod = "lctrl+lalt,rctrl"
            };
            original.ScrcpyCustomShortcuts["Fullscreen"] = new CustomShortcutBinding
            {
                Enabled = true,
                UseCustom = true,
                Modifiers = 0x0002,
                VirtualKey = 0x70
            };

            string json = JsonSerializer.Serialize(original, AppConfigJsonContext.Default.AppConfig);
            AppConfig? deserialized = JsonSerializer.Deserialize(json, AppConfigJsonContext.Default.AppConfig);

            TestRunner.AssertTrue(deserialized is not null, "Deserialized config must not be null");
            deserialized!.NormalizeAndSync();

            TestRunner.AssertEqual(ScrcpyOperationMode.VirtualDisplay, deserialized.EffectiveOperationMode, "OperationMode roundtrip");
            TestRunner.AssertEqual(AppThemeMode.Light, deserialized.Theme, "Theme roundtrip");
            TestRunner.AssertEqual(AppLanguage.Indonesian, deserialized.Language, "Language roundtrip");
            TestRunner.AssertEqual("192.168.1.88:5555", deserialized.LastTcpIpEndpoint, "Endpoint roundtrip");

            // Ensure dictionary comparer is OrdinalIgnoreCase even after System.Text.Json deserialization
            TestRunner.AssertTrue(
                deserialized.ScrcpyCustomShortcuts.ContainsKey("fullscreen"),
                "Deserialized shortcut dictionary must remain case-insensitive");
            CustomShortcutBinding fetched = deserialized.GetShortcutBinding(ScrcpyShortcutAction.Fullscreen);
            TestRunner.AssertTrue(fetched.UseCustom && fetched.VirtualKey == 0x70, "Custom shortcut binding preserved");
        });

        runner.Run("AppConfig_NormalizeSanitizesLegacyAndUnsafeFields", () =>
        {
            var legacy = new AppConfig
            {
                ConfigSchemaVersion = 1,
                NoVideo = false,
                OperationMode = null,
                ScrcpyShortcutMod = "lalt,lsuper",
                Language = AppLanguage.Indonesian,
                SelectedDeviceSerial = "-s injected",
                LastPairingEndpoint = "invalid-ip",
                LastTcpIpEndpoint = "999.999.999.999",
                TunnelHost = "not-an-ip",
                TunnelPort = 99999,
                PortRange = "bad:port",
                MouseBind = "zzzz",
                ExtraArguments = "--stay-awake\r\n--no-mipmaps"
            };

            bool migrated = legacy.NormalizeAndSync();
            TestRunner.AssertTrue(migrated, "Legacy config should report migrated");
            TestRunner.AssertEqual(AppConfig.CurrentConfigSchemaVersion, legacy.ConfigSchemaVersion, "Schema version upgraded");
            TestRunner.AssertEqual(ScrcpyOperationMode.Display, legacy.EffectiveOperationMode, "Legacy NoVideo=false migrates to Display");
            TestRunner.AssertEqual(ScrcpyShortcutCatalog.DefaultShortcutMod, legacy.ScrcpyShortcutMod, "Old default mod upgraded");
            TestRunner.AssertEqual(AppLanguage.English, legacy.Language, "v3 defaults language to English");
            TestRunner.AssertEqual(string.Empty, legacy.SelectedDeviceSerial, "Unsafe serial cleared");
            TestRunner.AssertEqual(string.Empty, legacy.LastPairingEndpoint, "Invalid pairing IP cleared");
            TestRunner.AssertEqual(string.Empty, legacy.LastTcpIpEndpoint, "Invalid TCP/IP cleared");
            TestRunner.AssertEqual(string.Empty, legacy.TunnelHost, "Invalid tunnel host cleared");
            TestRunner.AssertEqual(0, legacy.TunnelPort, "Out-of-range tunnel port reset");
            TestRunner.AssertEqual(string.Empty, legacy.PortRange, "Invalid port range cleared");
            TestRunner.AssertEqual(string.Empty, legacy.MouseBind, "Invalid mouse bind cleared");
            TestRunner.AssertEqual("--stay-awake--no-mipmaps", legacy.ExtraArguments, "Control chars stripped from ExtraArguments");
        });

        runner.Run("ConfigService_LoadAndSaveRoundtripInTempDirectory", () =>
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "ScrcpyDeckTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                string configPath = Path.Combine(tempDir, "config.json");
                var svc = new ConfigService(configPath);
                AppConfig cfg = svc.Load();
                cfg.UseBundledEngine = false;
                cfg.MaxSize = 1600;
                cfg.VideoCodec = "h265";
                svc.Save(cfg);

                TestRunner.AssertTrue(File.Exists(configPath), "config.json must be written atomically");
                var reloadedSvc = new ConfigService(configPath);
                AppConfig reloaded = reloadedSvc.Load();
                TestRunner.AssertEqual(1600, reloaded.MaxSize, "MaxSize persisted");
                TestRunner.AssertEqual("h265", reloaded.VideoCodec, "VideoCodec persisted");
            }
            finally
            {
                Directory.Delete(tempDir, recursive: true);
            }
        });
    }
}
