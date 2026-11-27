using Serilog;

namespace DevDock.Core.Logging;

public static class LogSetup
{
    /// <summary>
    /// 每天一個 log 檔，保留 14 天。
    /// </summary>
    public static void Initialize(string logDirectory)
    {
        Directory.CreateDirectory(logDirectory);
        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.File(
                Path.Combine(logDirectory, "devdock-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 14,
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] {Message:lj}{NewLine}{Exception}")
            .CreateLogger();
    }
}
