namespace DevDock.Core.Security;

/// <summary>
/// 由設定值組出檔案路徑時的共用檢查（SEC-04）。
/// </summary>
public static class PathSafety
{
    private static readonly char[] InvalidNameChars = Path.GetInvalidFileNameChars();

    /// <summary>
    /// 是否為單一層、合法的資料夾名稱：不含路徑分隔符、磁碟代號、<c>.</c>／<c>..</c> 與非法檔名字元。
    /// </summary>
    public static bool IsSafeFolderName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name) || name is "." or "..")
        {
            return false;
        }

        // Windows 會自動去掉結尾的空白與句點，"..  " 之類的寫法實際上仍是上層目錄
        if (name != name.Trim() || name.EndsWith('.'))
        {
            return false;
        }

        return name.IndexOfAny(InvalidNameChars) < 0;
    }

    /// <summary>
    /// <paramref name="path"/> 正規化後是否位於 <paramref name="root"/> 之內（不含 root 本身）。
    /// </summary>
    public static bool IsUnder(string root, string path)
    {
        var normalizedRoot = Path.GetFullPath(root).TrimEnd('\\') + "\\";
        return Path.GetFullPath(path).StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase);
    }
}
