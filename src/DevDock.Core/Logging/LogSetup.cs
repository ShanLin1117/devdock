using Serilog;

namespace DevDock.Core.Logging;

public static class LogSetup
{
    /// <summary>單一 log 檔上限；超過時接著寫到 devdock-yyyyMMdd_001.log。</summary>
    public const long FileSizeLimitBytes = 10 * 1024 * 1024;

    /// <summary>最多保留的 log 檔數，較舊的自動刪除。</summary>
    public const int RetainedFileCount = 14;

    /// <summary>
    /// 每天一個 log 檔，單檔上限 10 MB，最多保留 14 個檔（正常約兩週），
    /// 所以 log 資料夾最多約 140 MB，不會無限增長。
    /// </summary>
    public static void Initialize(string logDirectory)
    {
        Directory.CreateDirectory(logDirectory);
        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.File(
                Path.Combine(logDirectory, "devdock-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: RetainedFileCount,
                fileSizeLimitBytes: FileSizeLimitBytes,
                rollOnFileSizeLimit: true,
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] {Message:lj}{NewLine}{Exception}")
            .CreateLogger();
    }
}
