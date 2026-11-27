using DevDock.Core.Configuration;
using DevDock.Core.Security;

namespace DevDock.Core.Downloads;

/// <summary>
/// 下載整理的規則（目標路徑、重複檔名、排除條件），不碰檔案系統以外的狀態，方便測試。
/// </summary>
public sealed class OrganizerRules
{
    public const string NoExtensionFolder = "others";

    private readonly DownloadOrganizerConfig _config;
    private readonly HashSet<string> _excluded;
    private readonly Dictionary<string, string> _extensionToType;

    public OrganizerRules(DownloadOrganizerConfig config)
    {
        _config = config;
        _excluded = new HashSet<string>(
            config.Exclude.Select(NormalizeExtension),
            StringComparer.OrdinalIgnoreCase);

        _extensionToType = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (type, extensions) in config.TypeMap)
        {
            // ConfigLoader 已先過濾；這裡再擋一次，避免直接建構時帶入「..」之類的名稱（SEC-04）
            if (!PathSafety.IsSafeFolderName(type))
            {
                continue;
            }

            foreach (var ext in extensions ?? new List<string>())
            {
                // 同一副檔名出現在多個類型時，以先寫的為準
                _extensionToType.TryAdd(NormalizeExtension(ext), type);
            }
        }
    }

    /// <summary>
    /// 判斷檔案是否該略過；回傳略過原因，不略過則回傳 null。
    /// </summary>
    public string? GetExcludeReason(string fileName, long length, FileAttributes attributes)
    {
        var ext = NormalizeExtension(Path.GetExtension(fileName));
        if (ext.Length > 0 && _excluded.Contains(ext))
        {
            return $"排除的副檔名 .{ext}";
        }

        if (length == 0)
        {
            return "檔案大小為 0";
        }

        // desktop.ini 這類隱藏／系統檔不要動
        if ((attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0)
        {
            return "隱藏或系統檔案";
        }

        // 符號連結／重解析點：搬移的是連結本身還是目標不好預期，一律不動（SEC-06）
        if ((attributes & FileAttributes.ReparsePoint) != 0)
        {
            return "符號連結或重解析點";
        }

        // Office 開啟檔案時產生的暫存鎖定檔
        if (fileName.StartsWith("~$", StringComparison.Ordinal))
        {
            return "Office 暫存檔";
        }

        return null;
    }

    /// <summary>
    /// 計算目標資料夾：targetPath\yyyy-MM-dd[\類型]。
    /// </summary>
    public string GetTargetDirectory(string fileName, DateTime date)
    {
        var dir = Path.Combine(_config.TargetPath, date.ToString("yyyy-MM-dd"));
        var result = _config.GroupByType ? Path.Combine(dir, GetTypeFolder(fileName)) : dir;

        // 最後防線：算出來的目錄一定要在 targetPath 底下
        if (!PathSafety.IsUnder(_config.TargetPath, result))
        {
            throw new InvalidOperationException($"整理目標超出 targetPath：{result}");
        }

        return result;
    }

    public string GetTypeFolder(string fileName)
    {
        var ext = NormalizeExtension(Path.GetExtension(fileName));
        if (ext.Length == 0)
        {
            return NoExtensionFolder;
        }

        return _extensionToType.TryGetValue(ext, out var type) ? type : ext;
    }

    /// <summary>
    /// 目標已有同名檔案時，依 namingStyle 產生不重複的完整路徑。
    /// </summary>
    public string GetUniquePath(string targetDirectory, string fileName, DateTime now, Func<string, bool> exists)
    {
        var original = Path.Combine(targetDirectory, fileName);
        if (!exists(original))
        {
            return original;
        }

        var name = Path.GetFileNameWithoutExtension(fileName);
        var ext = Path.GetExtension(fileName);
        var stamp = now.ToString("yyyyMMdd_HHmmss");

        switch (_config.NamingStyle)
        {
            case "timestamp":
            {
                var candidate = Path.Combine(targetDirectory, $"{name}_{stamp}{ext}");
                for (var i = 1; exists(candidate); i++)
                {
                    candidate = Path.Combine(targetDirectory, $"{name}_{stamp}_{i}{ext}");
                }

                return candidate;
            }

            case "both":
            {
                string candidate;
                var i = 1;
                do
                {
                    candidate = Path.Combine(targetDirectory, $"{name} ({i})_{stamp}{ext}");
                    i++;
                }
                while (exists(candidate));

                return candidate;
            }

            default:
            {
                string candidate;
                var i = 1;
                do
                {
                    candidate = Path.Combine(targetDirectory, $"{name} ({i}){ext}");
                    i++;
                }
                while (exists(candidate));

                return candidate;
            }
        }
    }

    /// <summary>判斷路徑是否在整理目標資料夾內（避免整理到自己）。</summary>
    public bool IsInsideTarget(string path)
    {
        var target = Path.GetFullPath(_config.TargetPath).TrimEnd('\\') + "\\";
        return Path.GetFullPath(path).StartsWith(target, StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeExtension(string? ext) =>
        (ext ?? "").Trim().TrimStart('.').ToLowerInvariant();
}
