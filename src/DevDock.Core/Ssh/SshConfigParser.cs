namespace DevDock.Core.Ssh;

/// <summary>ssh config 中的一個 Host 別名，以及顯示用的連線資訊。</summary>
public sealed record SshHostEntry(string Alias, string? HostName, string? User, int? Port);

/// <summary>
/// 讀取 OpenSSH 的 config 檔，取出可以直接 ssh &lt;別名&gt; 的 Host。
/// 只為了列出主機與顯示資訊；實際連線交給 ssh 自己讀 config，所以不處理 Include、Match 等進階語法。
/// </summary>
public static class SshConfigParser
{
    public static IReadOnlyList<SshHostEntry> Parse(string text)
    {
        var result = new List<SshHostEntry>();
        var current = new List<int>(); // 目前 Host 區塊在 result 中的索引

        foreach (var rawLine in text.Split('\n'))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            var (keyword, value) = SplitDirective(line);
            if (keyword.Length == 0)
            {
                continue;
            }

            switch (keyword.ToLowerInvariant())
            {
                case "host":
                    current.Clear();

                    // 「Host web-01 10.0.0.11」是同一台主機的多個名字，只取第一個可直接連線的名稱當卡片；
                    // 萬用字元與排除樣式（* ? !）不是可以直接連的主機
                    var alias = value.Split(' ', '\t')
                        .FirstOrDefault(p => p.Length > 0 && p.IndexOfAny(new[] { '*', '?', '!' }) < 0);
                    if (alias is not null && !result.Any(e => string.Equals(e.Alias, alias, StringComparison.OrdinalIgnoreCase)))
                    {
                        current.Add(result.Count);
                        result.Add(new SshHostEntry(alias, null, null, null));
                    }

                    break;

                case "match":
                    current.Clear();
                    break;

                // ssh 的規則是「第一次出現的值為準」
                case "hostname":
                    Update(result, current, e => e.HostName is null ? e with { HostName = Unquote(value) } : e);
                    break;

                case "user":
                    Update(result, current, e => e.User is null ? e with { User = Unquote(value) } : e);
                    break;

                case "port" when int.TryParse(value, out var port):
                    Update(result, current, e => e.Port is null ? e with { Port = port } : e);
                    break;
            }
        }

        return result;
    }

    private static (string Keyword, string Value) SplitDirective(string line)
    {
        var index = line.IndexOfAny(new[] { ' ', '\t', '=' });
        if (index < 0)
        {
            return (line, "");
        }

        var value = line[(index + 1)..].TrimStart(' ', '\t', '=').Trim();
        var hash = value.IndexOf(" #", StringComparison.Ordinal);
        return (line[..index], hash >= 0 ? value[..hash].TrimEnd() : value);
    }

    private static string Unquote(string value) => value.Trim('"');

    private static void Update(List<SshHostEntry> entries, List<int> indexes, Func<SshHostEntry, SshHostEntry> change)
    {
        foreach (var i in indexes)
        {
            entries[i] = change(entries[i]);
        }
    }
}
