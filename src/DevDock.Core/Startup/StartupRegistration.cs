using Microsoft.Win32;

namespace DevDock.Core.Startup;

/// <summary>
/// 以目前使用者的 Run 機碼設定開機自動啟動，不需要系統管理員權限。
/// </summary>
public static class StartupRegistration
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "DevDock";

    public static bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(ValueName) is string;
    }

    /// <summary>
    /// 依設定新增或移除登錄值。回傳 true 表示有實際變更。
    /// </summary>
    public static bool Apply(bool enabled, string executablePath)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey, writable: true);
        var expected = $"\"{executablePath}\"";
        var current = key.GetValue(ValueName) as string;

        if (enabled)
        {
            if (string.Equals(current, expected, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            key.SetValue(ValueName, expected);
            return true;
        }

        if (current is null)
        {
            return false;
        }

        key.DeleteValue(ValueName, throwOnMissingValue: false);
        return true;
    }
}
