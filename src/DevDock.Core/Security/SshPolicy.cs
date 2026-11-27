using System.Text.RegularExpressions;
using DevDock.Core.Configuration;

namespace DevDock.Core.Security;

/// <summary>
/// ssh 項目的欄位檢查。host、user 會組成 ssh 的目的地參數，
/// 只要以 - 開頭就會被 ssh 當成選項（例如 -oProxyCommand=...），所以用格式白名單擋掉。
/// </summary>
public static partial class SshPolicy
{
    /// <summary>主機名稱、IP（含 IPv6）或 ssh config 的 Host 別名。</summary>
    [GeneratedRegex(@"^[A-Za-z0-9_][A-Za-z0-9._:%-]{0,252}$")]
    private static partial Regex HostPattern();

    [GeneratedRegex(@"^[A-Za-z0-9_][A-Za-z0-9._-]{0,63}$")]
    private static partial Regex UserPattern();

    /// <summary>環境標籤只是顯示用，限制成短的英數字。</summary>
    [GeneratedRegex(@"^[A-Za-z0-9_-]{1,16}$")]
    private static partial Regex EnvPattern();

    public static bool IsValidHost(string? host) => host is not null && HostPattern().IsMatch(host);

    public static bool IsValidUser(string? user) => user is not null && UserPattern().IsMatch(user);

    /// <summary>回傳第一個問題；沒有問題時回傳 null。</summary>
    public static string? Check(ItemConfig item)
    {
        if (string.IsNullOrWhiteSpace(item.Host))
        {
            return "缺少 host";
        }

        if (!IsValidHost(item.Host))
        {
            return $"host「{item.Host}」格式不正確（只能使用英數字與 . _ - : %，且不能以 - 開頭）";
        }

        if (item.User is not null && !IsValidUser(item.User))
        {
            return $"user「{item.User}」格式不正確（只能使用英數字與 . _ -，且不能以 - 開頭）";
        }

        if (item.Port is int port && port is < 1 or > 65535)
        {
            return $"port {port} 不在 1–65535 之間";
        }

        if (item.Env is not null && !EnvPattern().IsMatch(item.Env))
        {
            return $"env「{item.Env}」只能使用 1–16 個英數字、底線或連字號";
        }

        return null;
    }
}
