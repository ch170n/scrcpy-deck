using System.Windows;
using ScrcpyDeck.Services;
using ScrcpyDeck.UI;

namespace ScrcpyDeck;

public partial class App : Application
{
    private ConfigService? _configService;
    private ScrcpyProcessService? _processService;
    private Win32InteropService? _win32Service;
    private ScrcpyShortcutHookService? _shortcutHookService;
    private WirelessSetupService? _wirelessService;
    private SingleInstanceService? _singleInstanceService;
    private TrayManager? _trayManager;
    private MainWindow? _mainWindow;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleInstanceService = new SingleInstanceService();
        if (!_singleInstanceService.TryAcquirePrimaryInstance())
        {
            _singleInstanceService.Dispose();
            _singleInstanceService = null;
            Shutdown(0);
            return;
        }

        _singleInstanceService.ActivateRequested += () => Dispatcher.BeginInvoke(() => _mainWindow?.RestoreFromTray());

        _configService = new ConfigService();
        var config = _configService.Load();

        ThemeManager.ApplyTheme(config.Theme);
        LocalizationManager.ApplyLanguage(config.Language);

        _processService = new ScrcpyProcessService(_configService);
        _win32Service = new Win32InteropService();
        _shortcutHookService = new ScrcpyShortcutHookService();
        _wirelessService = new WirelessSetupService(_processService);
        _trayManager = new TrayManager();

        // Ensure child scrcpy.exe and tray icon are cleaned up on exit, logoff, or unhandled exception
        SessionEnding += (_, _) =>
        {
            _processService?.ForceStopImmediate();
            _trayManager?.Dispose();
        };
        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            _processService?.ForceStopImmediate();
            _trayManager?.Dispose();
            _singleInstanceService?.Dispose();
        };
        DispatcherUnhandledException += (_, args) =>
        {
            _processService?.AppendLog("FATAL", args.Exception.Message);
            _processService?.ForceStopImmediate();
            _trayManager?.Dispose();
        };

        _mainWindow = new MainWindow(
            _configService,
            _processService,
            _win32Service,
            _shortcutHookService,
            _wirelessService,
            _trayManager);

        _mainWindow.InitializeAndPresent();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _shortcutHookService?.Dispose();
        _trayManager?.Dispose();
        _win32Service?.Dispose();
        _processService?.Dispose();
        _singleInstanceService?.Dispose();
        base.OnExit(e);
    }
}
