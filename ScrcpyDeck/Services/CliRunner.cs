using System.Diagnostics;
using System.IO;
using System.Text;

namespace ScrcpyDeck.Services;

public sealed record CliCommandResult(int ExitCode, string StdOut, string StdErr)
{
    public bool IsSuccess => ExitCode == 0;

    public string CombinedOutput =>
        string.IsNullOrWhiteSpace(StdErr)
            ? StdOut.Trim()
            : string.IsNullOrWhiteSpace(StdOut)
                ? StdErr.Trim()
                : $"{StdOut.Trim()}{Environment.NewLine}{StdErr.Trim()}";
}

/// <summary>
/// Shared asynchronous process executor for short-lived CLI commands (adb, scrcpy --list-*).
/// </summary>
public static class CliRunner
{
    public static async Task<CliCommandResult> ExecuteAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        IDictionary<string, string>? environment = null,
        int timeoutMs = 15000,
        CancellationToken cancellationToken = default,
        string timeoutMessage = "Command timed out.",
        string launchFailedMessage = "Failed to launch process.")
    {
        var psi = new ProcessStartInfo
        {
            FileName = fileName,
            WorkingDirectory = Path.GetDirectoryName(fileName) ?? AppContext.BaseDirectory,
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };

        foreach (string arg in arguments)
        {
            psi.ArgumentList.Add(arg);
        }

        if (environment is not null)
        {
            foreach (var kv in environment)
            {
                psi.Environment[kv.Key] = kv.Value;
            }
        }

        using var process = new Process { StartInfo = psi };
        var stdOut = new StringBuilder();
        var stdErr = new StringBuilder();
        var outClosed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var errClosed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        process.OutputDataReceived += (_, e) =>
        {
            if (e.Data is null) outClosed.TrySetResult();
            else stdOut.AppendLine(e.Data);
        };
        process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is null) errClosed.TrySetResult();
            else stdErr.AppendLine(e.Data);
        };

        try
        {
            if (!process.Start())
            {
                return new CliCommandResult(-1, string.Empty, launchFailedMessage);
            }

            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(timeoutMs);

            try
            {
                await process.WaitForExitAsync(timeoutCts.Token);
                await Task.WhenAll(outClosed.Task, errClosed.Task);
            }
            catch (OperationCanceledException)
            {
                try
                {
                    if (!process.HasExited)
                    {
                        process.Kill(entireProcessTree: true);
                    }
                }
                catch
                {
                    // Ignore process termination races
                }

                return new CliCommandResult(-2, stdOut.ToString(), timeoutMessage);
            }

            return new CliCommandResult(process.ExitCode, stdOut.ToString(), stdErr.ToString());
        }
        catch (Exception ex)
        {
            return new CliCommandResult(-1, string.Empty, ex.Message);
        }
    }
}
