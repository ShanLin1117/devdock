using System.Reflection;

namespace DevDock.Core.Configuration;

/// <summary>
/// DevDock 使用的檔案位置。
/// </summary>
public sealed class AppPaths
{
    public AppPaths(string? configPathOverride = null)
    {
        ConfigPath = configPathOverride is not null
            ? Path.GetFullPath(configPathOverride)
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DevDock", "config.yaml");

        LogDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DevDock", "logs");
    }

    public string ConfigPath { get; }

    public string LogDirectory { get; }

    /// <summary>
    /// 設定檔不存在時用內建範本建立。回傳 true 表示這次是新建立的。
    /// </summary>
    public bool EnsureConfigExists()
    {
        if (File.Exists(ConfigPath))
        {
            return false;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath)!);
        File.WriteAllText(ConfigPath, ReadExampleConfig(), new System.Text.UTF8Encoding(false));
        return true;
    }

    public static string ReadExampleConfig()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("DevDock.config.example.yaml")
            ?? throw new InvalidOperationException("找不到內建的設定檔範本。");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
