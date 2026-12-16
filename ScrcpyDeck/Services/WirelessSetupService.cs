using System.Net;
using System.Text.RegularExpressions;
using ScrcpyDeck.Models;
using ScrcpyDeck.UI;
using ScrcpyDeck.Validation;

namespace ScrcpyDeck.Services;

public sealed partial class WirelessSetupService
{
    private readonly ScrcpyProcessService _processService;

    public WirelessSetupService(ScrcpyProcessService processService)
    {
        _processService = processService;
    }

    public async Task<List<AdbDeviceInfo>> GetConnectedDevicesAsync(bool logCommand = false)
    {
        CliCommandResult result = await _processService.RunAdbAsync(["devices", "-l"], timeoutMs: 8000, logCommand: logCommand);
        return result.ExitCode < 0 ? [] : ParseConnectedDevices(result.StdOut);
    }

    private static readonly HashSet<string> KnownAdbDeviceStates = new(StringComparer.Ordinal)
    {
        "device",
        "unauthorized",
        "offline",
        "bootloader",
        "host",
        "recovery",
        "rescue",
        "sideload",
        "authorizing",
        "connecting",
        "detached"
    };

    /// <summary>
    /// Parses "adb devices -l" output backwards from the end of each line (mirroring
    /// scrcpy/app/src/adb/adb_parser.c) so device serials containing spaces are preserved cleanly.
    /// </summary>
    public static List<AdbDeviceInfo> ParseConnectedDevices(string adbStdOut)
    {
        var devices = new List<AdbDeviceInfo>();
        if (string.IsNullOrWhiteSpace(adbStdOut))
        {
            return devices;
        }

        foreach (string rawLine in adbStdOut.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            string line = rawLine.TrimEnd();
            if (string.IsNullOrWhiteSpace(line) ||
                line.StartsWith("List of devices", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith('*') ||
                line.StartsWith("adb server", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string? state = null;
            string model = string.Empty;
            string product = string.Empty;
            string transportId = string.Empty;

            int len = line.Length;
            int serialEnd = 0;

            while (len > 0)
            {
                int tokenEnd = len;
                while (tokenEnd > 0 && (line[tokenEnd - 1] == ' ' || line[tokenEnd - 1] == '\t'))
                {
                    tokenEnd--;
                }

                int tokenStart = tokenEnd;
                while (tokenStart > 0 && line[tokenStart - 1] != ' ' && line[tokenStart - 1] != '\t')
                {
                    tokenStart--;
                }

                if (tokenStart == tokenEnd)
                {
                    break;
                }

                string token = line[tokenStart..tokenEnd];

                if (token.StartsWith("model:", StringComparison.Ordinal))
                {
                    model = token["model:".Length..].Replace('_', ' ');
                }
                else if (token.StartsWith("product:", StringComparison.Ordinal))
                {
                    product = token["product:".Length..];
                }
                else if (token.StartsWith("transport_id:", StringComparison.Ordinal))
                {
                    transportId = token["transport_id:".Length..];
                }
                else if (KnownAdbDeviceStates.Contains(token))
                {
                    state = token;
                    serialEnd = tokenStart;
                    break;
                }
                else if ((token == "permissions" || token == "permissions;") &&
                         tokenStart >= 4 &&
                         line.AsSpan(tokenStart - 3, 3).SequenceEqual("no ") &&
                         (line[tokenStart - 4] == ' ' || line[tokenStart - 4] == '\t'))
                {
                    state = "no permissions";
                    serialEnd = tokenStart - 3;
                    break;
                }

                len = tokenStart;
            }

            if (state is null)
            {
                continue;
            }

            string serial = line[..serialEnd].Trim();
            if (!EndpointValidator.IsSafeAdbSerialOrTarget(serial))
            {
                continue;
            }

            devices.Add(new AdbDeviceInfo
            {
                Serial = serial,
                State = state,
                Model = model,
                Product = product,
                TransportId = transportId
            });
        }

        return devices;
    }

    public async Task<(bool Success, string Message)> PairDeviceAsync(string ipPort, string pairingCode)
    {
        string cleanEndpoint = ipPort.Trim();
        string cleanCode = pairingCode.Trim();

        if (!EndpointValidator.IsCompleteIpv4Port(cleanEndpoint, requirePort: true))
        {
            return (false, LocalizationManager.Tr(
                "Please enter a valid pairing IP:Port (e.g. 192.168.1.15:37123).",
                "Masukkan IP:Port pairing yang valid (contoh: 192.168.1.15:37123)."));
        }

        if (string.IsNullOrWhiteSpace(cleanCode))
        {
            return (false, LocalizationManager.Tr(
                "Please enter the 6-digit pairing code shown on your Android device.",
                "Masukkan kode pairing 6 digit dari menu Wireless Debugging Android."));
        }

        CliCommandResult result = await _processService.RunAdbAsync(["pair", cleanEndpoint, cleanCode], timeoutMs: 18000);
        string output = result.CombinedOutput;

        bool success = result.IsSuccess &&
                       output.Contains("Successfully paired", StringComparison.OrdinalIgnoreCase);

        return success
            ? (true, LocalizationManager.Tr($"Pairing succeeded! ({output})", $"Pairing berhasil! ({output})"))
            : (false, string.IsNullOrWhiteSpace(output) ? LocalizationManager.Tr("Pairing failed.", "Pairing gagal.") : output);
    }

    public async Task<(bool Success, string Message)> ConnectWirelessEndpointAsync(string ipPort)
    {
        string cleanEndpoint = ipPort.Trim();
        if (string.IsNullOrWhiteSpace(cleanEndpoint))
        {
            return (false, LocalizationManager.Tr(
                "Please enter the Android device IP or IP:Port.",
                "Masukkan alamat IP atau IP:Port perangkat Android."));
        }

        if (!cleanEndpoint.Contains(':'))
        {
            cleanEndpoint += ":5555";
        }

        if (!EndpointValidator.IsCompleteIpv4Port(cleanEndpoint, requirePort: true))
        {
            return (false, LocalizationManager.Tr(
                "Please enter a valid connect IP or IP:Port (e.g. 192.168.1.15:5555).",
                "Masukkan IP atau IP:Port connect yang valid (contoh: 192.168.1.15:5555)."));
        }

        CliCommandResult result = await _processService.RunAdbAsync(["connect", cleanEndpoint], timeoutMs: 12000);
        string output = result.CombinedOutput;

        bool success = result.IsSuccess &&
                       (output.Contains("connected to", StringComparison.OrdinalIgnoreCase) ||
                        output.Contains("already connected", StringComparison.OrdinalIgnoreCase)) &&
                       !output.Contains("cannot connect", StringComparison.OrdinalIgnoreCase) &&
                       !output.Contains("failed to connect", StringComparison.OrdinalIgnoreCase);

        return success
            ? (true, LocalizationManager.Tr($"Connected to {cleanEndpoint} ({output})", $"Tersambung ke {cleanEndpoint} ({output})"))
            : (false, string.IsNullOrWhiteSpace(output) ? LocalizationManager.Tr($"Failed to connect to {cleanEndpoint}.", $"Gagal menyambung ke {cleanEndpoint}.") : output);
    }

    public async Task<(bool Success, string Message)> DisconnectAllWirelessAsync()
    {
        CliCommandResult result = await _processService.RunAdbAsync(["disconnect"], timeoutMs: 8000);
        return (result.IsSuccess, string.IsNullOrWhiteSpace(result.CombinedOutput)
            ? LocalizationManager.Tr("All ADB TCP/IP connections disconnected.", "Semua koneksi ADB TCP/IP diputus.")
            : result.CombinedOutput);
    }

    public async Task<(List<MdnsServiceInfo> Services, string StatusMessage)> ScanMdnsServicesAsync(bool logCommand = false)
    {
        CliCommandResult result = await _processService.RunAdbAsync(["mdns", "services"], timeoutMs: 8000, logCommand: logCommand);

        if (result.ExitCode < 0)
        {
            return ([], result.StdErr);
        }

        List<MdnsServiceInfo> services = ParseMdnsServices(result.StdOut);
        string msg = services.Count > 0
            ? LocalizationManager.Tr(
                $"Found {services.Count} Wireless Debugging service(s) on your local network.",
                $"Ditemukan {services.Count} layanan Wireless Debugging di jaringan lokal.")
            : LocalizationManager.Tr(
                "No mDNS services found yet. Keep the Wireless Debugging screen open on your phone.",
                "Belum ada layanan mDNS terdeteksi. Pastikan layar Wireless Debugging di ponsel sedang terbuka.");

        return (services, msg);
    }

    public static List<MdnsServiceInfo> ParseMdnsServices(string mdnsStdOut)
    {
        var services = new List<MdnsServiceInfo>();
        if (string.IsNullOrWhiteSpace(mdnsStdOut))
        {
            return services;
        }

        foreach (string rawLine in mdnsStdOut.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            string line = rawLine.Trim();
            if (string.IsNullOrWhiteSpace(line) ||
                line.StartsWith("List of discovered", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith('*'))
            {
                continue;
            }

            string[] parts = line.Split(['\t', ' '], StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 3)
            {
                continue;
            }

            string instance = parts[0];
            string serviceType = parts[1];
            string endpoint = parts[^1];

            MdnsServiceKind kind = serviceType.Contains("pairing", StringComparison.OrdinalIgnoreCase)
                ? MdnsServiceKind.Pairing
                : serviceType.Contains("connect", StringComparison.OrdinalIgnoreCase) ||
                  serviceType.Contains("_adb._tcp", StringComparison.OrdinalIgnoreCase)
                    ? MdnsServiceKind.Connect
                    : MdnsServiceKind.Other;

            services.Add(new MdnsServiceInfo
            {
                InstanceName = instance,
                ServiceType = serviceType,
                Endpoint = endpoint,
                Kind = kind
            });
        }

        return services;
    }

    public async Task<(bool Success, string? DetectedEndpoint, string Message)> BootstrapUsbToWirelessAsync(
        int port = 5555,
        bool autoStartScrcpy = true)
    {
        if (port is < 1 or > 65535)
        {
            return (false, null, LocalizationManager.Tr(
                "TCP/IP port must be between 1 and 65535.",
                "Port TCP/IP harus berada di antara 1 dan 65535."));
        }

        List<AdbDeviceInfo> devices = await GetConnectedDevicesAsync(logCommand: true);
        List<AdbDeviceInfo> usbDevices = devices.Where(d => d.IsOnline && !d.IsWireless).ToList();

        if (usbDevices.Count == 0)
        {
            AdbDeviceInfo? unauthorized = devices.FirstOrDefault(d => !d.IsWireless && !d.IsOnline);
            if (unauthorized is not null)
            {
                return (false, null, LocalizationManager.Tr(
                    $"USB device '{unauthorized.Serial}' was found but is '{unauthorized.State}'. Allow the USB Debugging prompt on your phone.",
                    $"Perangkat USB '{unauthorized.Serial}' terdeteksi tetapi berstatus '{unauthorized.State}'. Izinkan popup USB Debugging di layar ponsel."));
            }

            return (false, null, LocalizationManager.Tr(
                "No USB-connected Android device found. Plug in your USB cable and enable USB Debugging.",
                "Tidak ada perangkat Android via kabel USB yang terdeteksi. Sambungkan kabel USB dan aktifkan USB Debugging."));
        }

        AdbDeviceInfo usb = usbDevices[0];
        if (!EndpointValidator.IsSafeAdbSerialOrTarget(usb.Serial))
        {
            return (false, null, LocalizationManager.Tr(
                "Detected USB device serial contains unsupported characters.",
                "Serial perangkat USB yang terdeteksi tidak valid."));
        }

        _processService.AppendLog("INFO", LocalizationManager.Tr(
            $"USB device detected: {usb.DisplayName}. Reading Wi-Fi IP address...",
            $"Perangkat USB ditemukan: {usb.DisplayName}. Membaca alamat IP Wi-Fi..."));

        string? wifiIp = await DetectDeviceWifiIpAsync(usb.Serial);
        if (string.IsNullOrWhiteSpace(wifiIp))
        {
            return (false, null, LocalizationManager.Tr(
                "Could not read your phone's Wi-Fi IP address. Make sure it is connected to the same Wi-Fi network as this PC.",
                "Gagal membaca alamat IP Wi-Fi ponsel. Pastikan ponsel sudah tersambung ke jaringan Wi-Fi yang sama dengan PC."));
        }

        _processService.AppendLog("INFO", LocalizationManager.Tr(
            $"Detected phone Wi-Fi IP: {wifiIp}. Enabling TCP/IP mode on port {port}...",
            $"Alamat IP Wi-Fi ponsel terdeteksi: {wifiIp}. Mengaktifkan mode TCP/IP port {port}..."));

        CliCommandResult tcpipRes = await _processService.RunAdbAsync(["-s", usb.Serial, "tcpip", port.ToString()], timeoutMs: 10000);
        if (!tcpipRes.IsSuccess && !tcpipRes.CombinedOutput.Contains("restarting in TCP mode", StringComparison.OrdinalIgnoreCase))
        {
            return (false, null, LocalizationManager.Tr(
                $"Failed to run adb tcpip {port}: {tcpipRes.CombinedOutput}",
                $"Gagal menjalankan adb tcpip {port}: {tcpipRes.CombinedOutput}"));
        }

        await Task.Delay(1600);

        string endpoint = $"{wifiIp}:{port}";
        (bool connected, string connectMsg) = await ConnectWirelessEndpointAsync(endpoint);
        if (!connected)
        {
            return (false, endpoint, LocalizationManager.Tr(
                $"TCP/IP mode is active on {endpoint}, but automatic connection failed: {connectMsg}",
                $"Mode TCP/IP aktif di {endpoint}, namun koneksi otomatis gagal: {connectMsg}"));
        }

        if (autoStartScrcpy)
        {
            (bool started, string scrcpyMsg) = await _processService.StartScrcpyAsync(overrideTcpIpEndpoint: endpoint);
            if (!started)
            {
                return (true, endpoint, LocalizationManager.Tr(
                    $"ADB Wireless connected to {endpoint} (you can unplug the USB cable), but scrcpy failed to start: {scrcpyMsg}",
                    $"ADB Wireless tersambung ke {endpoint} (kabel USB aman dicabut), namun scrcpy gagal mulai: {scrcpyMsg}"));
            }
        }

        return (true, endpoint, LocalizationManager.Tr(
            $"Connected wirelessly to {endpoint}! You can safely unplug the USB cable now.",
            $"Berhasil tersambung secara nirkabel ke {endpoint}! Kabel USB sekarang aman untuk dicabut."));
    }

    private async Task<string?> DetectDeviceWifiIpAsync(string serial)
    {
        CliCommandResult routeRes = await _processService.RunAdbAsync(["-s", serial, "shell", "ip", "route"], timeoutMs: 8000);
        if (routeRes.ExitCode == 0 && !string.IsNullOrWhiteSpace(routeRes.StdOut))
        {
            string? ip = ParseWifiIpFromIpRoute(routeRes.StdOut);
            if (!string.IsNullOrEmpty(ip))
            {
                return ip;
            }
        }

        CliCommandResult addrRes = await _processService.RunAdbAsync(["-s", serial, "shell", "ip", "-f", "inet", "addr", "show", "wlan0"], timeoutMs: 8000);
        if (addrRes.ExitCode == 0 && !string.IsNullOrWhiteSpace(addrRes.StdOut))
        {
            Match match = InetAddrRegex().Match(addrRes.StdOut);
            if (match.Success && IsValidPrivateIpv4(match.Groups[1].Value))
            {
                return match.Groups[1].Value;
            }
        }

        return null;
    }

    public static string? ParseWifiIpFromIpRoute(string routeOutput)
    {
        string? fallbackSrc = null;

        foreach (string rawLine in routeOutput.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            string line = rawLine.Trim();
            Match match = IpRouteSrcRegex().Match(line);
            if (!match.Success)
            {
                continue;
            }

            string candidate = match.Groups[1].Value;
            if (!IsValidPrivateIpv4(candidate))
            {
                continue;
            }

            if (line.Contains("wlan", StringComparison.OrdinalIgnoreCase) ||
                line.Contains("ap", StringComparison.OrdinalIgnoreCase))
            {
                return candidate;
            }

            fallbackSrc ??= candidate;
        }

        return fallbackSrc;
    }

    private static bool IsValidPrivateIpv4(string ipText)
    {
        if (!IPAddress.TryParse(ipText, out IPAddress? ip) ||
            ip.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork)
        {
            return false;
        }

        byte[] bytes = ip.GetAddressBytes();
        return bytes[0] != 127 && bytes[0] != 0;
    }

    [GeneratedRegex(@"\bsrc\s+(\d{1,3}(?:\.\d{1,3}){3})\b", RegexOptions.IgnoreCase)]
    private static partial Regex IpRouteSrcRegex();

    [GeneratedRegex(@"\binet\s+(\d{1,3}(?:\.\d{1,3}){3})/", RegexOptions.IgnoreCase)]
    private static partial Regex InetAddrRegex();
}
