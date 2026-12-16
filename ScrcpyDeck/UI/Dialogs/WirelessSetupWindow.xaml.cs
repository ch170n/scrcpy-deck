using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using ScrcpyDeck.Interop;
using ScrcpyDeck.Models;
using ScrcpyDeck.Services;
using ScrcpyDeck.UI.Controls;
using ScrcpyDeck.Validation;

namespace ScrcpyDeck.UI.Dialogs;

public partial class WirelessSetupWindow : Window
{
    private readonly ConfigService _configService;
    private readonly ScrcpyProcessService _processService;
    private readonly WirelessSetupService _wirelessService;

    private readonly DispatcherTimer _mdnsTimer;
    private bool _isScanning;

    public bool ConnectionChanged { get; private set; }
    public event Action? ConnectionStateUpdated;

    public WirelessSetupWindow(
        ConfigService configService,
        ScrcpyProcessService processService,
        WirelessSetupService wirelessService)
    {
        InitializeComponent();

        _configService = configService;
        _processService = processService;
        _wirelessService = wirelessService;

        InputFilterHelper.AttachIpPortFilter(PairingIpPortBox);
        InputFilterHelper.AttachIpPortFilter(ConnectIpPortBox);
        InputFilterHelper.AttachDigitsOnlyFilter(PairingCodeBox, maxLength: 6);

        PairingIpPortBox.Text = EndpointValidator.IsCompleteIpv4Port(_configService.Current.LastPairingEndpoint, requirePort: true)
            ? _configService.Current.LastPairingEndpoint
            : string.Empty;
        ConnectIpPortBox.Text = EndpointValidator.IsCompleteIpv4Port(_configService.Current.LastTcpIpEndpoint, requirePort: false)
            ? _configService.Current.LastTcpIpEndpoint
            : string.Empty;

        SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            Win32WindowHelper.ApplyImmersiveDarkTitleBar(hwnd, _configService.Current.Theme == AppThemeMode.Dark);
        };

        _mdnsTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
        _mdnsTimer.Tick += async (_, _) =>
        {
            if (!_isScanning)
            {
                await ScanMdnsInternalAsync(logCommand: false);
            }
        };

        Closed += (_, _) => _mdnsTimer.Stop();
    }

    private void SetStatus(string text, bool isError = false)
    {
        DialogStatusText.Text = text;
        DialogStatusText.ToolTip = text;
        DialogStatusText.Foreground = (Brush)FindResource(isError ? "DangerBrush" : "SuccessBrush");
    }

    private async Task ScanMdnsInternalAsync(bool logCommand)
    {
        if (_isScanning)
        {
            return;
        }

        _isScanning = true;
        ScanMdnsButton.IsEnabled = false;
        try
        {
            var (services, msg) = await _wirelessService.ScanMdnsServicesAsync(logCommand);
            MdnsItemsControl.ItemsSource = services;
            MdnsEmptyHintText.Visibility = services.Count > 0 ? Visibility.Collapsed : Visibility.Visible;
            MdnsEmptyHintText.Text = msg;

            if (services.Count > 0)
            {
                var pairHit = services.FirstOrDefault(s => s.Kind == MdnsServiceKind.Pairing);
                if (pairHit is not null && string.IsNullOrWhiteSpace(PairingIpPortBox.Text))
                {
                    PairingIpPortBox.Text = pairHit.Endpoint;
                }

                var connHit = services.FirstOrDefault(s => s.Kind == MdnsServiceKind.Connect);
                if (connHit is not null && string.IsNullOrWhiteSpace(ConnectIpPortBox.Text))
                {
                    ConnectIpPortBox.Text = connHit.Endpoint;
                }
            }
        }
        finally
        {
            _isScanning = false;
            ScanMdnsButton.IsEnabled = true;
        }
    }

    private async void OnScanMdnsClicked(object sender, RoutedEventArgs e)
    {
        await ScanMdnsInternalAsync(logCommand: true);
    }

    private async void OnAutoScanToggled(object sender, RoutedEventArgs e)
    {
        if (AutoScanCheck.IsChecked == true)
        {
            _mdnsTimer.Start();
            await ScanMdnsInternalAsync(logCommand: false);
        }
        else
        {
            _mdnsTimer.Stop();
        }
    }

    private async void OnMdnsActionClicked(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: MdnsServiceInfo info })
        {
            return;
        }

        if (info.Kind == MdnsServiceKind.Pairing)
        {
            PairingIpPortBox.Text = info.Endpoint;
            PairingCodeBox.Focus();
            SetStatus(LocalizationManager.Tr(
                $"Pairing endpoint filled: {info.Endpoint}. Enter the 6-digit pairing code.",
                $"Endpoint pairing diisi: {info.Endpoint}. Masukkan kode pairing 6 digit."));
        }
        else
        {
            ConnectIpPortBox.Text = info.Endpoint;
            await ConnectEndpointInternalAsync(info.Endpoint, startScrcpy: false);
        }
    }

    private async void OnPairClicked(object sender, RoutedEventArgs e)
    {
        PairButton.IsEnabled = false;
        try
        {
            var endpoint = PairingIpPortBox.Text.Trim();
            var code = PairingCodeBox.Text.Trim();

            var (ok, msg) = await _wirelessService.PairDeviceAsync(endpoint, code);
            SetStatus(msg, isError: !ok);

            if (ok)
            {
                if (EndpointValidator.IsCompleteIpv4Port(endpoint, requirePort: true))
                {
                    _configService.Current.LastPairingEndpoint = endpoint;
                    _configService.Save();
                }

                PairingCodeBox.Clear();
                await ScanMdnsInternalAsync(logCommand: false);
            }
        }
        finally
        {
            PairButton.IsEnabled = true;
        }
    }

    private async void OnConnectAdbClicked(object sender, RoutedEventArgs e)
    {
        await ConnectEndpointInternalAsync(ConnectIpPortBox.Text.Trim(), startScrcpy: false);
    }

    private async void OnConnectAndStartClicked(object sender, RoutedEventArgs e)
    {
        await ConnectEndpointInternalAsync(ConnectIpPortBox.Text.Trim(), startScrcpy: true);
    }

    private async Task ConnectEndpointInternalAsync(string rawEndpoint, bool startScrcpy)
    {
        ConnectAdbButton.IsEnabled = false;
        ConnectAndStartButton.IsEnabled = false;
        try
        {
            var endpoint = rawEndpoint.Trim();
            if (!string.IsNullOrEmpty(endpoint) && !endpoint.Contains(':'))
            {
                endpoint += ":5555";
                ConnectIpPortBox.Text = endpoint;
            }

            if (string.IsNullOrEmpty(endpoint))
            {
                SetStatus(LocalizationManager.Tr(
                    "Please enter a target IP:Port first.",
                    "Masukkan alamat IP:Port tujuan terlebih dahulu."), isError: true);
                return;
            }

            if (!EndpointValidator.IsCompleteIpv4Port(endpoint, requirePort: true))
            {
                SetStatus(LocalizationManager.Tr(
                    "Please enter a valid connect IP or IP:Port (e.g. 192.168.1.15:5555).",
                    "Masukkan IP atau IP:Port connect yang valid (contoh: 192.168.1.15:5555)."), isError: true);
                return;
            }

            if (startScrcpy)
            {
                SaveActiveEndpoint(endpoint);
                var (started, msg) = await _processService.StartScrcpyAsync(overrideTcpIpEndpoint: endpoint);
                SetStatus(msg, isError: !started);
                if (started)
                {
                    ConnectionChanged = true;
                    ConnectionStateUpdated?.Invoke();
                }
            }
            else
            {
                var (connected, msg) = await _wirelessService.ConnectWirelessEndpointAsync(endpoint);
                SetStatus(msg, isError: !connected);
                if (connected)
                {
                    SaveActiveEndpoint(endpoint);
                    ConnectionChanged = true;
                    ConnectionStateUpdated?.Invoke();
                }
            }
        }
        finally
        {
            ConnectAdbButton.IsEnabled = true;
            ConnectAndStartButton.IsEnabled = true;
        }
    }

    private async void OnUsbBootstrapClicked(object sender, RoutedEventArgs e)
    {
        UsbBootstrapButton.IsEnabled = false;
        try
        {
            SetStatus(LocalizationManager.Tr(
                "Detecting USB device & enabling TCP/IP port 5555...",
                "Mendeteksi perangkat USB & mengaktifkan mode TCP/IP 5555..."));
            var autoStart = AutoStartAfterUsbCheck.IsChecked == true;
            var (ok, endpoint, msg) = await _wirelessService.BootstrapUsbToWirelessAsync(port: 5555, autoStartScrcpy: autoStart);
            if (!string.IsNullOrEmpty(endpoint))
            {
                ConnectIpPortBox.Text = endpoint;
                SaveActiveEndpoint(endpoint);
            }

            SetStatus(msg, isError: !ok);
            if (ok)
            {
                ConnectionChanged = true;
                ConnectionStateUpdated?.Invoke();
            }
        }
        finally
        {
            UsbBootstrapButton.IsEnabled = true;
        }
    }

    private async void OnDisconnectAllClicked(object sender, RoutedEventArgs e)
    {
        var (ok, msg) = await _wirelessService.DisconnectAllWirelessAsync();
        SetStatus(msg, isError: !ok);
        ConnectionChanged = true;
        ConnectionStateUpdated?.Invoke();
    }

    private void SaveActiveEndpoint(string endpoint)
    {
        _configService.Current.LastTcpIpEndpoint = endpoint;
        _configService.Current.ConnectionMode = ConnectionTargetMode.WirelessTcpIp;
        _configService.Save();
    }

    private void OnCloseClicked(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
