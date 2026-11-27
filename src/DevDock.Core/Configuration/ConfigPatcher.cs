using System.Text.RegularExpressions;

namespace DevDock.Core.Configuration;

/// <summary>
/// 以「改文字」而非「重新序列化」的方式更新設定檔，保留使用者的註解與排版。
/// </summary>
public static partial class ConfigPatcher
{
    /// <summary>
    /// 設定 services.downloadOrganizer.enabled 的值。
    /// 找不到 enabled 時插入在 downloadOrganizer: 下一行；連 downloadOrganizer 都找不到則回傳 null。
    /// </summary>
    public static string? SetDownloadOrganizerEnabled(string yaml, bool enabled)
    {
        var newline = yaml.Contains("\r\n") ? "\r\n" : "\n";
        var lines = yaml.Split(newline).ToList();
        var value = enabled ? "true" : "false";

        var headerIndex = lines.FindIndex(l => DownloadOrganizerHeader().IsMatch(l));
        if (headerIndex < 0)
        {
            return null;
        }

        var headerIndent = IndentOf(lines[headerIndex]);
        int? childIndent = null;

        for (var i = headerIndex + 1; i < lines.Count; i++)
        {
            var line = lines[i];
            if (string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith('#'))
            {
                continue;
            }

            var indent = IndentOf(line);
            if (indent <= headerIndent)
            {
                break; // 已離開 downloadOrganizer 區塊
            }

            childIndent ??= indent;
            if (indent != childIndent)
            {
                continue; // 更深層的子節點（例如 typeMap 內容）
            }

            var match = EnabledLine().Match(line);
            if (match.Success)
            {
                lines[i] = $"{match.Groups["prefix"].Value}{value}{match.Groups["comment"].Value}";
                return string.Join(newline, lines);
            }
        }

        var insertIndent = new string(' ', childIndent ?? headerIndent + 2);
        lines.Insert(headerIndex + 1, $"{insertIndent}enabled: {value}");
        return string.Join(newline, lines);
    }

    private static int IndentOf(string line) => line.Length - line.TrimStart(' ').Length;

    [GeneratedRegex(@"^\s*downloadOrganizer:\s*(#.*)?$")]
    private static partial Regex DownloadOrganizerHeader();

    [GeneratedRegex(@"^(?<prefix>\s*enabled:\s*)(?<value>[^#\s]*)(?<comment>\s*#.*)?$")]
    private static partial Regex EnabledLine();
}
