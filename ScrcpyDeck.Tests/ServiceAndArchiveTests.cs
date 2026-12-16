using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using ScrcpyDeck.Interop;
using ScrcpyDeck.Models;
using ScrcpyDeck.Services;

namespace ScrcpyDeck.Tests;

internal static class ServiceAndArchiveTests
{
    public static void Register(TestRunner runner)
    {
        runner.Run("WirelessSetupService_ParsesDevicesMdnsAndIpRoute", () =>
        {
            const string adbDevicesOut = """
                * daemon started successfully
                List of devices attached
                R58M123456A            device product:o1s model:SM_G991B transport_id:1
                192.168.1.45:5555      device product:panther model:Pixel_7 transport_id:2
                ABC999                 unauthorized transport_id:3
                MY DEVICE WITH SPACE   device product:blue model:My_Phone transport_id:4
                BAD999                 no permissions; transport_id:5
                adb server version (41) doesn't match this client (39); killing...
                -malicious             device transport_id:6
                """;
            List<AdbDeviceInfo> devices = WirelessSetupService.ParseConnectedDevices(adbDevicesOut);
            TestRunner.AssertEqual(5, devices.Count, "Should parse all 5 safe device lines and skip server/malicious lines");
            TestRunner.AssertTrue(devices[0].IsOnline && !devices[0].IsWireless, "USB device flags");
            TestRunner.AssertEqual("SM G991B", devices[0].Model, "Underscores replaced in model");
            TestRunner.AssertTrue(devices[1].IsOnline && devices[1].IsWireless, "Wireless device flags");
            TestRunner.AssertFalse(devices[2].IsOnline, "Unauthorized device marked offline");
            TestRunner.AssertEqual("MY DEVICE WITH SPACE", devices[3].Serial, "Reverse parser preserves spaces in serial");
            TestRunner.AssertEqual("My Phone", devices[3].Model, "Model parsed for spaced serial");
            TestRunner.AssertEqual("no permissions", devices[4].State, "Two-token no permissions state parsed");

            const string mdnsOut = """
                List of discovered mdns services
                adb-R58M1234-aBc   _adb-tls-pairing._tcp   192.168.1.45:37123
                adb-R58M1234-xyz   _adb-tls-connect._tcp   192.168.1.45:41567
                """;
            List<MdnsServiceInfo> mdns = WirelessSetupService.ParseMdnsServices(mdnsOut);
            TestRunner.AssertEqual(2, mdns.Count, "Should parse 2 mDNS services");
            TestRunner.AssertEqual(MdnsServiceKind.Pairing, mdns[0].Kind, "Pairing kind detected");
            TestRunner.AssertEqual(MdnsServiceKind.Connect, mdns[1].Kind, "Connect kind detected");

            const string ipRouteOut = """
                10.0.0.0/24 dev rmnet_data0 proto kernel scope link src 10.0.0.12
                192.168.1.0/24 dev wlan0 proto kernel scope link src 192.168.1.88
                """;
            string? wifiIp = WirelessSetupService.ParseWifiIpFromIpRoute(ipRouteOut);
            TestRunner.AssertEqual("192.168.1.88", wifiIp, "Prefers wlan interface IP over cellular");
        });

        runner.Run("ShortcutCatalogAndHotkeyFormatting", () =>
        {
            TestRunner.AssertEqual(34, ScrcpyShortcutCatalog.All.Count, "Must contain all 34 scrcpy shortcuts");
            TestRunner.AssertEqual("lalt,rctrl", ScrcpyShortcutCatalog.NormalizeShortcutModSpec("invalid, LALT , rctrl"), "Normalizes mod spec");
            TestRunner.AssertEqual("lalt,rctrl+lalt", ScrcpyShortcutCatalog.NormalizeShortcutModSpec("lalt+LALT, rctrl+lalt+RCTRL"), "Deduplicates modifiers within groups");
            TestRunner.AssertEqual("Left Alt / Right Ctrl", ScrcpyShortcutCatalog.FormatShortcutModReadable("lalt,rctrl"), "Formats readable mod");

            string formatted = Win32WindowHelper.FormatHotkeyText(
                NativeConstants.MOD_CONTROL | NativeConstants.MOD_ALT,
                0x41);
            TestRunner.AssertEqual("Ctrl + Alt + A", formatted, "Default Global Hotkey text");
        });

        runner.Run("LogBufferService_EvictsAtCapacityAndFilters", () =>
        {
            var buf = new LogBufferService(maxLines: 500);
            for (int i = 1; i <= 620; i++)
            {
                buf.Append($"Line {i:D3} {(i % 2 == 0 ? "EVEN" : "ODD")}");
            }

            TestRunner.AssertEqual(500, buf.Count, "Ring buffer capped at 500 lines");
            IReadOnlyList<string> snapshot = buf.GetSnapshot();
            TestRunner.AssertContains(snapshot[0], "Line 121", "Oldest retained line must be 121");
            TestRunner.AssertContains(snapshot[^1], "Line 620", "Newest retained line must be 620");

            IReadOnlyList<string> filtered = buf.GetSnapshot("Line 620");
            TestRunner.AssertEqual(1, filtered.Count, "Filter returns exact match");

            buf.Clear();
            TestRunner.AssertEqual(0, buf.Count, "Clear empties buffer");
        });

        runner.Run("BundledEngineService_ExtractsPakPreservesLgplAndBlocksPathTraversal", () =>
        {
            using Stream? pakStream = typeof(BundledEngineService).Assembly
                .GetManifestResourceStream("ScrcpyDeck.Assets.scrcpy-runtime.pak");
            TestRunner.AssertTrue(pakStream is not null, "Embedded scrcpy-runtime.pak must exist");

            string tempDir = Path.Combine(Path.GetTempPath(), "ScrcpyDeckPakTest_" + Guid.NewGuid().ToString("N"));
            try
            {
                BundledEngineService.UnpackSolidArchive(pakStream!, tempDir, BundledEngineService.CoreBinarySha256);
                TestRunner.AssertTrue(
                    BundledEngineService.VerifyCoreBinariesIntegrity(tempDir),
                    "Freshly extracted core binaries must pass SHA-256 verification");

                string[] expectedFiles =
                [
                    "scrcpy.exe", "scrcpy-server", "adb.exe", "AdbWinApi.dll", "AdbWinUsbApi.dll",
                    "SDL3.dll", "avcodec-63.dll", "avformat-63.dll", "avutil-61.dll",
                    "swresample-7.dll", "libusb-1.0.dll", "scrcpy.png", "disconnected.png", "LICENSE.txt"
                ];

                foreach (string name in expectedFiles)
                {
                    string file = Path.Combine(tempDir, name);
                    TestRunner.AssertTrue(File.Exists(file) && new FileInfo(file).Length > 0, $"Extracted runtime file missing or empty: {name}");
                }

                // Verify user-replaced LGPL DLL preservation even when custom build has a DIFFERENT byte size
                string targetDll = Path.Combine(tempDir, "libusb-1.0.dll");
                byte[] customLgplBytes = [0xAA, 0xBB, 0xCC, 0xDD, 0x55];
                File.WriteAllBytes(targetDll, customLgplBytes);

                // Tamper with a core executable (scrcpy.exe) and verify SHA-256 detects tampering & re-extract heals it
                string scrcpyExe = Path.Combine(tempDir, "scrcpy.exe");
                File.WriteAllBytes(scrcpyExe, [0x00, 0x01, 0x02, 0x03]);
                TestRunner.AssertFalse(
                    BundledEngineService.VerifyCoreBinariesIntegrity(tempDir),
                    "Tampered core binary must fail SHA-256 verification");

                using Stream? pakStream2 = typeof(BundledEngineService).Assembly
                    .GetManifestResourceStream("ScrcpyDeck.Assets.scrcpy-runtime.pak");
                BundledEngineService.UnpackSolidArchive(pakStream2!, tempDir, BundledEngineService.CoreBinarySha256);

                byte[] afterBytes = File.ReadAllBytes(targetDll);
                TestRunner.AssertEqual(customLgplBytes.Length, afterBytes.Length, "User-replaced LGPL DLL length must be preserved");
                TestRunner.AssertEqual((byte)0xAA, afterBytes[0], "User-replaced LGPL DLL header preserved");
                TestRunner.AssertEqual((byte)0x55, afterBytes[^1], "User-replaced LGPL DLL tail preserved");
                TestRunner.AssertTrue(
                    BundledEngineService.VerifyCoreBinariesIntegrity(tempDir),
                    "Re-unpack must restore tampered core scrcpy.exe to authentic SHA-256");

                // Verify DefaultDllImportSearchPaths(System32) assembly hardening attribute
                var dllSearchAttr = typeof(BundledEngineService).Assembly.GetCustomAttribute<DefaultDllImportSearchPathsAttribute>();
                TestRunner.AssertTrue(
                    dllSearchAttr is not null && dllSearchAttr.Paths == DllImportSearchPath.System32,
                    "ScrcpyDeck assembly must restrict P/Invoke DLL search to System32");

                // Verify path traversal defense rejects malicious entries
                byte[] crafted = BuildCraftedPak("../escape.dll", [1, 2, 3]);
                TestRunner.AssertThrows<InvalidDataException>(() =>
                {
                    using var ms = new MemoryStream(crafted);
                    BundledEngineService.UnpackSolidArchive(ms, tempDir);
                }, "Must reject path traversal entry");

                byte[] badMagic = BuildRawBytes("NOTAPAK!");
                TestRunner.AssertThrows<InvalidDataException>(() =>
                {
                    using var ms = new MemoryStream(badMagic);
                    BundledEngineService.UnpackSolidArchive(ms, tempDir);
                }, "Must reject invalid archive magic");

                string licensesDoc = BundledEngineService.GetFullLicensesDocumentText();
                TestRunner.AssertFalse(licensesDoc.Contains("was not found.", StringComparison.Ordinal), "All embedded license documents must load");
            }
            finally
            {
                if (Directory.Exists(tempDir))
                {
                    Directory.Delete(tempDir, recursive: true);
                }
            }
        });
    }

    private static byte[] BuildCraftedPak(string entryName, byte[] payload)
    {
        using var outMs = new MemoryStream();
        using (var brotli = new BrotliStream(outMs, CompressionLevel.Fastest, leaveOpen: true))
        using (var bw = new BinaryWriter(brotli, Encoding.UTF8, leaveOpen: true))
        {
            bw.Write(Encoding.ASCII.GetBytes("SDECKPAK"));
            bw.Write(1);
            bw.Write(1);
            bw.Write(entryName);
            bw.Write((long)payload.Length);
            bw.Write(payload);
        }
        return outMs.ToArray();
    }

    private static byte[] BuildRawBytes(string text)
    {
        using var outMs = new MemoryStream();
        using (var brotli = new BrotliStream(outMs, CompressionLevel.Fastest, leaveOpen: true))
        {
            byte[] data = Encoding.ASCII.GetBytes(text);
            brotli.Write(data, 0, data.Length);
        }
        return outMs.ToArray();
    }
}
