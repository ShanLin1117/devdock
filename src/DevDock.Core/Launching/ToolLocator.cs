using DevDock.Core.Configuration;
using Microsoft.Win32;

namespace DevDock.Core.Launching;

/// <summary>
/// 解析外部工具實際位置後的結果；找不到時為 null。
/// </summary>
public sealed record ResolvedTools(
    string? WindowsTerminal,
    string Pwsh,
    string? VsCode,
    string? DockerDesktop,
    string? Edge);

/// <summary>
/// 依「設定檔覆寫 → PATH → 常見安裝位置」的順序尋找外部工具。
/// </summary>
public static class ToolLocator
{
    public static ResolvedTools Resolve(ToolPathsConfig overrides)
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);

        var wt = FirstExisting(
            overrides.WindowsTerminal,
            FindOnPath("wt.exe"),
            Path.Combine(localAppData, "Microsoft", "WindowsApps", "wt.exe"));

        var pwsh = FirstExisting(
            overrides.Pwsh,
            FindOnPath("pwsh.exe"),
            Path.Combine(programFiles, "PowerShell", "7", "pwsh.exe"))
            ?? "powershell.exe"; // Windows 內建的 PowerShell 5.1 一定存在

        var vscode = FirstExisting(
            overrides.Vscode,
            Path.Combine(localAppData, "Programs", "Microsoft VS Code", "Code.exe"),
            Path.Combine(programFiles, "Microsoft VS Code", "Code.exe"));

        var docker = FirstExisting(
            overrides.DockerDesktop,
            Path.Combine(programFiles, "Docker", "Docker", "Docker Desktop.exe"));

        var edge = FirstExisting(
            AppPathFromRegistry("msedge.exe"),
            Path.Combine(programFilesX86, "Microsoft", "Edge", "Application", "msedge.exe"),
            Path.Combine(programFiles, "Microsoft", "Edge", "Application", "msedge.exe"));

        return new ResolvedTools(wt, pwsh, vscode, docker, edge);
    }

    internal static string? FirstExisting(params string?[] candidates) =>
        candidates.FirstOrDefault(c => !string.IsNullOrWhiteSpace(c) && File.Exists(c));

    public static string? FindOnPath(string fileName)
    {
        var path = Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (var dir in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                var candidate = Path.Combine(dir.Trim('"'), fileName);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
            catch (ArgumentException)
            {
                // PATH 中有不合法的字元時略過該段
            }
        }

        return null;
    }

    private static string? AppPathFromRegistry(string exeName)
    {
        const string key = @"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\";
        foreach (var hive in new[] { Registry.CurrentUser, Registry.LocalMachine })
        {
            using var sub = hive.OpenSubKey(key + exeName);
            if (sub?.GetValue(null) is string value && !string.IsNullOrWhiteSpace(value))
            {
                return value.Trim('"');
            }
        }

        return null;
    }
}
