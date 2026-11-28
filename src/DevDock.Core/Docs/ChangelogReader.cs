namespace DevDock.Core.Docs;

/// <summary>更新紀錄中的一個版本。Lines 為該版本的內容（小標題與項目），已去掉 Markdown 符號。</summary>
public sealed record ChangelogEntry(string Version, string? Date, IReadOnlyList<string> Lines);

/// <summary>
/// 讀取 Keep a Changelog 格式的 CHANGELOG.md：「## [0.3.0] - 2026-11-27」、「### 新增」、「- 內容」。
/// </summary>
public static class ChangelogReader
{
    public static IReadOnlyList<ChangelogEntry> Parse(string markdown)
    {
        var result = new List<ChangelogEntry>();
        string? version = null;
        string? date = null;
        var lines = new List<string>();

        void Flush()
        {
            // [Unreleased] 是還沒發佈的變更，不算一個版本
            if (version is not null && !version.Equals("Unreleased", StringComparison.OrdinalIgnoreCase))
            {
                result.Add(new ChangelogEntry(version, date, lines.ToList()));
            }

            lines.Clear();
        }

        foreach (var raw in markdown.Split('\n'))
        {
            var line = raw.TrimEnd('\r').Trim();
            if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                Flush();
                var heading = line[3..].Trim();
                var parts = heading.Split(" - ", 2, StringSplitOptions.TrimEntries);
                version = parts[0].Trim('[', ']').TrimStart('v', 'V');
                date = parts.Length > 1 ? parts[1] : null;
            }
            else if (version is not null && line.StartsWith("### ", StringComparison.Ordinal))
            {
                lines.Add(line[4..].Trim() + "：");
            }
            else if (version is not null && line.StartsWith("- ", StringComparison.Ordinal))
            {
                lines.Add("・" + line[2..].Replace("`", "").Replace("**", "").Trim());
            }
        }

        Flush();
        return result;
    }

    /// <summary>找出指定版本；找不到時回傳 null。</summary>
    public static ChangelogEntry? Find(IReadOnlyList<ChangelogEntry> entries, string version) =>
        entries.FirstOrDefault(e => string.Equals(e.Version, version, StringComparison.OrdinalIgnoreCase));
}

/// <summary>
/// 記錄上次執行的版本，用來判斷是否剛升級，升級後第一次啟動時通知新版重點。
/// </summary>
public static class VersionTracker
{
    /// <summary>
    /// 比對並更新紀錄檔。回傳升級前的版本；第一次安裝或版本沒變時回傳 null。
    /// </summary>
    public static string? CheckUpgrade(string stateFile, string currentVersion)
    {
        string? previous = null;
        try
        {
            if (File.Exists(stateFile))
            {
                previous = File.ReadAllText(stateFile).Trim();
            }

            if (previous != currentVersion)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(stateFile)!);
                File.WriteAllText(stateFile, currentVersion);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null; // 版本通知只是加分功能，讀寫失敗就略過
        }

        return string.IsNullOrEmpty(previous) || previous == currentVersion ? null : previous;
    }
}
