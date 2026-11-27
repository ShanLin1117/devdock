using System.Diagnostics;

namespace DevDock.Core.Docker;

/// <summary>
/// 判斷 Docker Desktop／Engine 是否在執行。
/// </summary>
public static class DockerStatus
{
    /// <summary>
    /// Docker Engine 在 Windows 上會建立 docker_engine 或 dockerDesktopLinuxEngine 具名管道。
    /// 只檢查管道是否存在，速度快、不必呼叫 docker CLI。
    /// </summary>
    public static bool IsEngineRunning()
    {
        try
        {
            return Directory.GetFiles(@"\\.\pipe\")
                .Select(Path.GetFileName)
                .Any(name => name is "docker_engine" or "dockerDesktopLinuxEngine");
        }
        catch (IOException)
        {
            return false;
        }
    }

    public static bool IsDesktopRunning() => Process.GetProcessesByName("Docker Desktop").Length > 0;
}
