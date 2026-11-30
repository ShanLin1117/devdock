namespace DevDock.Core.Security;

/// <summary>
/// url 項目可開啟的網址規則（SEC-01）。
/// 網址最後交給 Windows Shell（UseShellExecute）開啟，等同「執行」，所以要先擋掉會執行本機檔案或洩漏憑證的寫法。
/// </summary>
public static class UrlPolicy
{
    /// <summary>不需設定就允許的協定。</summary>
    public static readonly IReadOnlyList<string> AlwaysAllowed = new[] { "http", "https" };

    /// <summary>
    /// 即使寫進 allowedUrlSchemes 也一律拒絕的協定：
    /// 會開啟本機／網路檔案、執行指令碼，或是曾被用來遠端執行程式的 Windows URI handler。
    /// </summary>
    public static readonly IReadOnlySet<string> AlwaysBlocked = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "file", "javascript", "vbscript", "data", "shell",
        "ms-msdt", "search-ms", "search", "ms-officecmd", "ms-appinstaller",
        "ms-cxh", "ms-cxh-full", "ms-excel", "ms-word", "ms-powerpoint",
        "ms-settings", "ms-help", "hcp", "its", "mk", "res", "telnet",
    };

    /// <summary>
    /// Edge 的 profile 資料夾名稱（例如 Default、Profile 1）：只接受英數字、空白、. _ -，且不能以 - 開頭，
    /// 避免值被瀏覽器當成命令列選項（SEC-08）。
    /// </summary>
    private static readonly System.Text.RegularExpressions.Regex BrowserProfilePattern =
        new(@"^[A-Za-z0-9][A-Za-z0-9 ._-]{0,63}$", System.Text.RegularExpressions.RegexOptions.Compiled);

    /// <summary>未指定（null 或空白）視為合法；有值時必須符合 profile 資料夾名稱格式。</summary>
    public static bool IsValidBrowserProfile(string? profile) =>
        string.IsNullOrWhiteSpace(profile) || BrowserProfilePattern.IsMatch(profile);

    /// <summary>
    /// 檢查網址是否可開啟；可以則回傳 null，否則回傳原因。
    /// </summary>
    /// <param name="allowedSchemes">使用者在 settings.allowedUrlSchemes 額外允許的協定（例如 obsidian）。</param>
    public static string? Check(string? url, IEnumerable<string>? allowedSchemes)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return "缺少 url";
        }

        var trimmed = url.Trim();

        // UNC 路徑（\\host\share）會讓 Windows 自動以 NTLM 認證連線，可能洩漏帳號雜湊
        if (trimmed.StartsWith(@"\\", StringComparison.Ordinal) || trimmed.StartsWith("//", StringComparison.Ordinal))
        {
            return "不允許 UNC 網路路徑";
        }

        // 沒有協定、或是 C:\... 這類本機路徑：Uri 會解析成 file 協定或失敗
        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) || uri.IsFile || uri.IsUnc)
        {
            return "網址必須是完整網址（例如 https://...），不可為本機路徑";
        }

        var scheme = uri.Scheme;
        if (AlwaysBlocked.Contains(scheme))
        {
            return $"不允許的網址協定「{scheme}:」";
        }

        if (AlwaysAllowed.Contains(scheme, StringComparer.OrdinalIgnoreCase))
        {
            return null;
        }

        if (allowedSchemes is not null && allowedSchemes.Contains(scheme, StringComparer.OrdinalIgnoreCase))
        {
            return null;
        }

        return $"網址協定「{scheme}:」未允許，如需使用請加到 settings.allowedUrlSchemes";
    }
}
