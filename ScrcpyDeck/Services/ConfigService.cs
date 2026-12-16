using System.IO;
using System.Text.Json;
using ScrcpyDeck.Models;

namespace ScrcpyDeck.Services;

public sealed class ConfigService
{
    public string ConfigFilePath { get; }
    public AppConfig Current { get; private set; } = new();

    public event Action<AppConfig>? ConfigSaved;

    public ConfigService(string? configFilePath = null)
    {
        ConfigFilePath = string.IsNullOrWhiteSpace(configFilePath)
            ? ResolveWritableConfigPath()
            : Path.GetFullPath(configFilePath);
    }

    private static string ResolveWritableConfigPath()
    {
        string portablePath = Path.Combine(AppContext.BaseDirectory, "config.json");
        try
        {
            if (File.Exists(portablePath))
            {
                return portablePath;
            }

            string probeFile = Path.Combine(AppContext.BaseDirectory, $".write_test_{Guid.NewGuid():N}");
            using (var _ = new FileStream(probeFile, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose))
            {
                // Writeability verified; handle close removes probe file automatically
            }
            return portablePath;
        }
        catch
        {
            string appDataDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ScrcpyDeck");
            Directory.CreateDirectory(appDataDir);
            return Path.Combine(appDataDir, "config.json");
        }
    }

    public AppConfig Load()
    {
        try
        {
            if (File.Exists(ConfigFilePath))
            {
                string json = File.ReadAllText(ConfigFilePath);
                AppConfig? loaded = JsonSerializer.Deserialize(json, AppConfigJsonContext.Default.AppConfig);
                if (loaded is not null)
                {
                    bool migrated = loaded.NormalizeAndSync();
                    Current = loaded;
                    AutoPopulateBinaryPathsIfEmpty(Current);
                    if (migrated)
                    {
                        Save();
                    }
                    return Current;
                }
            }
        }
        catch
        {
            // Fallback to safe defaults if config.json is malformed
        }

        Current = new AppConfig();
        Current.NormalizeAndSync();
        AutoPopulateBinaryPathsIfEmpty(Current);
        Save();
        return Current;
    }

    public void Save(AppConfig? updated = null)
    {
        if (updated is not null)
        {
            Current = updated;
        }

        Current.NormalizeAndSync();

        string? directory = Path.GetDirectoryName(ConfigFilePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        string tempPath = ConfigFilePath + ".tmp";
        string json = JsonSerializer.Serialize(Current, AppConfigJsonContext.Default.AppConfig);
        File.WriteAllText(tempPath, json);
        File.Move(tempPath, ConfigFilePath, overwrite: true);

        ConfigSaved?.Invoke(Current);
    }

    public void AutoPopulateBinaryPathsIfEmpty(AppConfig config)
    {
        if (config.UseBundledEngine)
        {
            BundledEngineService.EnsureExtracted(out _);
            return;
        }

        if (string.IsNullOrWhiteSpace(config.ScrcpyPath) || !File.Exists(ExpandPath(config.ScrcpyPath)))
        {
            string? detectedScrcpy = DetectScrcpyBinary();
            if (!string.IsNullOrEmpty(detectedScrcpy))
            {
                config.ScrcpyPath = detectedScrcpy;
            }
        }

        if (string.IsNullOrWhiteSpace(config.AdbPath) || !File.Exists(ExpandPath(config.AdbPath)))
        {
            string? detectedAdb = DetectAdbBinary(config.ScrcpyPath);
            if (!string.IsNullOrEmpty(detectedAdb))
            {
                config.AdbPath = detectedAdb;
            }
        }
    }

    public string? ResolveScrcpyPath()
    {
        if (Current.UseBundledEngine && BundledEngineService.EnsureExtracted(out _))
        {
            return BundledEngineService.ScrcpyExePath;
        }

        string configured = ExpandPath(Current.ScrcpyPath);
        if (!string.IsNullOrWhiteSpace(configured) && File.Exists(configured))
        {
            return Path.GetFullPath(configured);
        }

        if (BundledEngineService.EnsureExtracted(out _))
        {
            return BundledEngineService.ScrcpyExePath;
        }

        return DetectScrcpyBinary();
    }

    public string? ResolveAdbPath()
    {
        if (Current.UseBundledEngine && BundledEngineService.EnsureExtracted(out _))
        {
            return BundledEngineService.AdbExePath;
        }

        string configured = ExpandPath(Current.AdbPath);
        if (!string.IsNullOrWhiteSpace(configured) && File.Exists(configured))
        {
            return Path.GetFullPath(configured);
        }

        if (BundledEngineService.EnsureExtracted(out _))
        {
            return BundledEngineService.AdbExePath;
        }

        return DetectAdbBinary(ResolveScrcpyPath());
    }

    public string? ResolveScrcpyServerPath(string? resolvedScrcpyPath)
    {
        if (Current.UseBundledEngine && BundledEngineService.EnsureExtracted(out _))
        {
            return BundledEngineService.ServerPath;
        }

        if (!string.IsNullOrWhiteSpace(resolvedScrcpyPath))
        {
            string? scrcpyDir = Path.GetDirectoryName(resolvedScrcpyPath);
            if (!string.IsNullOrEmpty(scrcpyDir))
            {
                string adjacent = Path.Combine(scrcpyDir, "scrcpy-server");
                if (File.Exists(adjacent))
                {
                    return Path.GetFullPath(adjacent);
                }
            }
        }

        foreach (string dir in EnumerateTrustedAppDirs())
        {
            string candidate = Path.Combine(dir, "scrcpy-server");
            if (File.Exists(candidate))
            {
                return Path.GetFullPath(candidate);
            }
        }

        return null;
    }

    public static string? DetectScrcpyBinary()
    {
        foreach (string dir in EnumerateTrustedAppDirs())
        {
            string candidate = Path.Combine(dir, "scrcpy.exe");
            if (File.Exists(candidate))
            {
                return Path.GetFullPath(candidate);
            }
        }

        return FindInEnvironmentPath("scrcpy.exe");
    }

    public static string? DetectAdbBinary(string? scrcpyHintPath = null)
    {
        if (!string.IsNullOrWhiteSpace(scrcpyHintPath))
        {
            string? scrcpyDir = Path.GetDirectoryName(ExpandPath(scrcpyHintPath));
            if (!string.IsNullOrEmpty(scrcpyDir))
            {
                string siblingAdb = Path.Combine(scrcpyDir, "adb.exe");
                if (File.Exists(siblingAdb))
                {
                    return Path.GetFullPath(siblingAdb);
                }
            }
        }

        foreach (string dir in EnumerateTrustedAppDirs())
        {
            string candidate = Path.Combine(dir, "adb.exe");
            if (File.Exists(candidate))
            {
                return Path.GetFullPath(candidate);
            }
        }

        string? pathHit = FindInEnvironmentPath("adb.exe");
        if (!string.IsNullOrEmpty(pathHit))
        {
            return pathHit;
        }

        string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string sdkAdb = Path.Combine(localAppData, "Android", "Sdk", "platform-tools", "adb.exe");
        return File.Exists(sdkAdb) ? sdkAdb : null;
    }

    private static IEnumerable<string> EnumerateTrustedAppDirs()
    {
        string baseDir = AppContext.BaseDirectory;
        if (string.IsNullOrWhiteSpace(baseDir))
        {
            yield break;
        }

        yield return baseDir;
        yield return Path.Combine(baseDir, "scrcpy-win64");
        yield return Path.Combine(baseDir, "platform-tools");
    }

    private static string? FindInEnvironmentPath(string exeName)
    {
        string? pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrWhiteSpace(pathEnv))
        {
            return null;
        }

        foreach (string segment in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                string clean = segment.Trim().Trim('"');
                if (string.IsNullOrWhiteSpace(clean) || !Path.IsPathRooted(clean))
                {
                    continue;
                }

                string full = Path.Combine(clean, exeName);
                if (File.Exists(full))
                {
                    return Path.GetFullPath(full);
                }
            }
            catch
            {
                // Ignore malformed PATH segments
            }
        }

        return null;
    }

    private static string ExpandPath(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return string.Empty;
        }

        string expanded = Environment.ExpandEnvironmentVariables(raw.Trim().Trim('"'));
        if (!Path.IsPathRooted(expanded))
        {
            expanded = Path.Combine(AppContext.BaseDirectory, expanded);
        }

        return expanded;
    }
}
