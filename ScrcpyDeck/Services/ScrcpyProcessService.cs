using System.Diagnostics;
using System.IO;
using System.Text;
using ScrcpyDeck.Interop;
using ScrcpyDeck.Models;
using ScrcpyDeck.UI;

namespace ScrcpyDeck.Services;

public sealed class ScrcpyProcessService : IDisposable
{
    private readonly ConfigService _configService;
    private readonly ProcessJobTracker _jobTracker = new();
    private readonly object _processLock = new();

    private Process? _scrcpyProcess;
    private bool _disposed;
    private string? _activeTargetDescription;

    public const string MirrorlessWindowTitle = ScrcpyCommandBuilder.MirrorlessWindowTitle;

    public event Action<string>? LogReceived;
    public event Action<bool>? ConnectionStateChanged;

    public bool IsRunning
    {
        get
        {
            lock (_processLock)
            {
                return _scrcpyProcess is { HasExited: false };
            }
        }
    }

    public int? ActiveProcessId
    {
        get
        {
            lock (_processLock)
            {
                try
                {
                    return _scrcpyProcess is { HasExited: false } p ? p.Id : null;
                }
                catch
                {
                    return null;
                }
            }
        }
    }

    public string ActiveTargetDescription =>
        _activeTargetDescription ?? LocalizationManager.Tr("Disconnected", "Tidak terhubung");

    public string? ActiveRecordingPath { get; private set; }

    public ScrcpyProcessService(ConfigService configService)
    {
        _configService = configService;
    }

    public void AppendLog(string source, string message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        LogReceived?.Invoke($"[{DateTime.Now:HH:mm:ss}] [{source}] {message}");
    }

    public static bool ValidateConfiguration(AppConfig config, out string errorMessage) =>
        ScrcpyConfigValidator.ValidateConfiguration(config, out errorMessage);

    public static string ResolveEffectiveRecordFormat(AppConfig config, bool videoEnabled) =>
        ScrcpyConfigValidator.ResolveEffectiveRecordFormat(config, videoEnabled);

    public static string ResolveRecordingOutputPath(AppConfig config) =>
        ScrcpyConfigValidator.ResolveRecordingOutputPath(config);

    public List<string> BuildScrcpyArguments(
        AppConfig config,
        string? overrideTcpIpEndpoint = null,
        string? resolvedRecordPath = null) =>
        ScrcpyCommandBuilder.BuildScrcpyArguments(config, overrideTcpIpEndpoint, resolvedRecordPath);

    public async Task<(bool Success, string Message)> StartScrcpyAsync(string? overrideTcpIpEndpoint = null)
    {
        if (IsRunning)
        {
            await StopScrcpyAsync();
        }

        string? scrcpyPath = _configService.ResolveScrcpyPath();
        if (string.IsNullOrWhiteSpace(scrcpyPath) || !File.Exists(scrcpyPath))
        {
            string msg = LocalizationManager.Tr(
                "scrcpy.exe was not found. Configure its location in Preferences.",
                "File scrcpy.exe tidak ditemukan. Atur lokasinya di menu Pengaturan.");
            AppendLog("ERROR", msg);
            return (false, msg);
        }

        AppConfig config = _configService.Current;
        if (!ScrcpyConfigValidator.ValidateConfiguration(config, out string validationError))
        {
            AppendLog("WARN", validationError);
            return (false, validationError);
        }

        string? adbPath = _configService.ResolveAdbPath();
        string? serverPath = _configService.ResolveScrcpyServerPath(scrcpyPath);

        ActiveRecordingPath = config.EnableRecording ? ScrcpyConfigValidator.ResolveRecordingOutputPath(config) : null;
        List<string> args = ScrcpyCommandBuilder.BuildScrcpyArguments(config, overrideTcpIpEndpoint, ActiveRecordingPath);

        var psi = new ProcessStartInfo
        {
            FileName = scrcpyPath,
            WorkingDirectory = Path.GetDirectoryName(scrcpyPath) ?? AppContext.BaseDirectory,
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };

        foreach (string arg in args)
        {
            psi.ArgumentList.Add(arg);
        }

        if (!string.IsNullOrWhiteSpace(adbPath) && File.Exists(adbPath))
        {
            psi.Environment["ADB"] = adbPath;
        }

        if (!string.IsNullOrWhiteSpace(serverPath) && File.Exists(serverPath))
        {
            psi.Environment["SCRCPY_SERVER_PATH"] = serverPath;
        }

        var process = new Process
        {
            StartInfo = psi,
            EnableRaisingEvents = true
        };

        process.OutputDataReceived += (_, e) =>
        {
            if (!string.IsNullOrWhiteSpace(e.Data))
            {
                AppendLog("scrcpy", e.Data);
            }
        };

        process.ErrorDataReceived += (_, e) =>
        {
            if (!string.IsNullOrWhiteSpace(e.Data))
            {
                AppendLog("scrcpy", e.Data);
            }
        };

        process.Exited += (_, _) => OnScrcpyProcessExited(process);

        try
        {
            string formattedCmd = ScrcpyCommandBuilder.SerializeWindowsCommandLine(scrcpyPath, args);
            AppendLog("CMD", LocalizationManager.Tr(
                $"Running: {formattedCmd}",
                $"Menjalankan: {formattedCmd}"));

            if (!process.Start())
            {
                process.Dispose();
                return (false, LocalizationManager.Tr("Failed to launch scrcpy.exe.", "Gagal memulai proses scrcpy.exe."));
            }

            _jobTracker.AddProcess(process);
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            lock (_processLock)
            {
                _scrcpyProcess = process;
            }

            _activeTargetDescription = ScrcpyCommandBuilder.ResolveTargetLabel(config, overrideTcpIpEndpoint);
            ConnectionStateChanged?.Invoke(true);

            await Task.Delay(750);
            if (process.HasExited)
            {
                return (false, LocalizationManager.Tr(
                    "scrcpy exited right after starting. Check the Console Log panel for device details.",
                    "scrcpy langsung berhenti setelah dijalankan. Periksa panel Log Konsol untuk detail koneksi perangkat."));
            }

            return (true, LocalizationManager.Tr(
                $"Connected ({ActiveTargetDescription})",
                $"Terhubung ({ActiveTargetDescription})"));
        }
        catch (Exception ex)
        {
            AppendLog("ERROR", LocalizationManager.Tr(
                $"Failed to run scrcpy: {ex.Message}",
                $"Gagal mengeksekusi scrcpy: {ex.Message}"));
            process.Dispose();
            return (false, ex.Message);
        }
    }

    private void OnScrcpyProcessExited(Process process)
    {
        int exitCode = 0;
        try
        {
            exitCode = process.ExitCode;
        }
        catch
        {
            // Ignored
        }

        lock (_processLock)
        {
            if (ReferenceEquals(_scrcpyProcess, process))
            {
                _scrcpyProcess = null;
            }
        }

        _activeTargetDescription = null;
        if (!string.IsNullOrEmpty(ActiveRecordingPath))
        {
            AppendLog("RECORD", LocalizationManager.Tr(
                $"Recording saved to: {ActiveRecordingPath}",
                $"File rekaman disimpan di: {ActiveRecordingPath}"));
        }
        ActiveRecordingPath = null;
        AppendLog("INFO", LocalizationManager.Tr(
            $"scrcpy process stopped (ExitCode: {exitCode}).",
            $"Proses scrcpy berhenti (ExitCode: {exitCode})."));
        ConnectionStateChanged?.Invoke(false);
        process.Dispose();
    }

    public async Task StopScrcpyAsync(IntPtr knownScrcpyHwnd = default)
    {
        Process? proc;
        lock (_processLock)
        {
            proc = _scrcpyProcess;
            _scrcpyProcess = null;
        }

        if (proc is null)
        {
            return;
        }

        try
        {
            bool hasExited;
            try
            {
                hasExited = proc.HasExited;
            }
            catch
            {
                hasExited = true;
            }

            if (!hasExited)
            {
                AppendLog("INFO", LocalizationManager.Tr("Stopping scrcpy session...", "Menghentikan sesi scrcpy..."));
                try
                {
                    bool sentClose = knownScrcpyHwnd != IntPtr.Zero
                        ? NativeMethods.PostMessageW(knownScrcpyHwnd, NativeConstants.WM_CLOSE, IntPtr.Zero, IntPtr.Zero)
                        : false;

                    if (!sentClose)
                    {
                        sentClose = proc.CloseMainWindow();
                    }

                    if (sentClose)
                    {
                        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(2600));
                        await proc.WaitForExitAsync(cts.Token);
                    }
                }
                catch
                {
                    // Fallback to hard kill below if still alive
                }

                bool stillRunning;
                try
                {
                    stillRunning = !proc.HasExited;
                }
                catch
                {
                    stillRunning = false;
                }

                if (stillRunning)
                {
                    proc.Kill(entireProcessTree: true);
                    using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(1000));
                    await proc.WaitForExitAsync(cts.Token);
                }
            }
        }
        catch (InvalidOperationException)
        {
            // Process already exited and disposed cleanly via Exited handler
        }
        catch (Exception ex)
        {
            AppendLog("WARN", LocalizationManager.Tr(
                $"Warning while stopping scrcpy: {ex.Message}",
                $"Peringatan saat menghentikan scrcpy: {ex.Message}"));
        }
        finally
        {
            _activeTargetDescription = null;
            ConnectionStateChanged?.Invoke(false);
        }
    }

    public void ForceStopImmediate()
    {
        Process? proc;
        lock (_processLock)
        {
            proc = _scrcpyProcess;
            _scrcpyProcess = null;
        }

        if (proc is null)
        {
            return;
        }

        try
        {
            if (!proc.HasExited)
            {
                proc.Kill(entireProcessTree: true);
            }
        }
        catch
        {
            // Ignore during shutdown
        }
    }

    public async Task<CliCommandResult> RunScrcpyQueryAsync(
        IReadOnlyList<string> queryArgs,
        int timeoutMs = 18000,
        CancellationToken cancellationToken = default)
    {
        string? scrcpyPath = _configService.ResolveScrcpyPath();
        if (string.IsNullOrWhiteSpace(scrcpyPath) || !File.Exists(scrcpyPath))
        {
            return new CliCommandResult(-1, string.Empty, LocalizationManager.Tr(
                "scrcpy.exe binary not found.",
                "Binary scrcpy.exe tidak ditemukan."));
        }

        List<string> args = ScrcpyCommandBuilder.BuildTargetSelectionArguments(_configService.Current);
        args.AddRange(queryArgs);

        var env = new Dictionary<string, string>(2, StringComparer.Ordinal);
        string? adbPath = _configService.ResolveAdbPath();
        if (!string.IsNullOrWhiteSpace(adbPath) && File.Exists(adbPath))
        {
            env["ADB"] = adbPath;
        }

        string? serverPath = _configService.ResolveScrcpyServerPath(scrcpyPath);
        if (!string.IsNullOrWhiteSpace(serverPath) && File.Exists(serverPath))
        {
            env["SCRCPY_SERVER_PATH"] = serverPath;
        }

        return await CliRunner.ExecuteAsync(
            scrcpyPath,
            args,
            env,
            timeoutMs,
            cancellationToken,
            timeoutMessage: LocalizationManager.Tr("Device query timed out.", "Query perangkat habis waktu (timeout)."),
            launchFailedMessage: LocalizationManager.Tr("Failed to start scrcpy query.", "Gagal memulai query scrcpy."));
    }

    public async Task<CliCommandResult> RunAdbAsync(
        IReadOnlyList<string> arguments,
        int timeoutMs = 15000,
        bool logCommand = true,
        CancellationToken cancellationToken = default)
    {
        string? adbPath = _configService.ResolveAdbPath();
        if (string.IsNullOrWhiteSpace(adbPath) || !File.Exists(adbPath))
        {
            string err = LocalizationManager.Tr(
                "adb.exe was not found. Configure its location in Preferences.",
                "File adb.exe tidak ditemukan. Atur lokasinya di menu Pengaturan.");
            if (logCommand)
            {
                AppendLog("ERROR", err);
            }
            return new CliCommandResult(-1, string.Empty, err);
        }

        if (logCommand)
        {
            AppendLog("adb", FormatAdbCommandForLog(arguments));
        }

        CliCommandResult result = await CliRunner.ExecuteAsync(
            adbPath,
            arguments,
            environment: null,
            timeoutMs,
            cancellationToken,
            timeoutMessage: LocalizationManager.Tr("ADB command timed out.", "Waktu eksekusi perintah ADB habis (timeout)."),
            launchFailedMessage: LocalizationManager.Tr("Failed to launch adb.exe.", "Gagal memulai proses adb.exe."));

        if (result.ExitCode == -1 && logCommand && !string.IsNullOrWhiteSpace(result.StdErr))
        {
            AppendLog("ERROR", LocalizationManager.Tr(
                $"ADB execution failed: {result.StdErr}",
                $"Eksekusi adb gagal: {result.StdErr}"));
        }
        else if (result.ExitCode >= 0 && logCommand)
        {
            string combined = string.IsNullOrWhiteSpace(result.StdErr)
                ? result.StdOut
                : $"{result.StdOut}\n{result.StdErr}";
            foreach (string line in combined.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
            {
                AppendLog("adb", line);
            }
        }

        return result;
    }

    internal static string FormatAdbCommandForLog(IReadOnlyList<string> arguments)
    {
        if (arguments.Count == 0)
        {
            return "> adb";
        }

        var display = new List<string>(arguments.Count);
        int pairCodeIndex = -1;
        for (int i = 0; i < arguments.Count; i++)
        {
            if (string.Equals(arguments[i], "pair", StringComparison.OrdinalIgnoreCase))
            {
                // adb [global opts] pair <host[:port]> [pairing-code]
                pairCodeIndex = i + 2;
                break;
            }
        }

        for (int i = 0; i < arguments.Count; i++)
        {
            display.Add(i == pairCodeIndex
                ? "******"
                : ScrcpyCommandBuilder.FormatWindowsArgument(arguments[i]));
        }

        return $"> adb {string.Join(' ', display)}";
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        ForceStopImmediate();
        _jobTracker.Dispose();
    }
}
