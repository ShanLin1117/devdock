using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace DevDock.Core.Configuration;

/// <summary>
/// 把新項目寫回設定檔。採「插入文字」而非重新序列化，保留使用者的註解與排版。
/// </summary>
public static partial class ConfigWriter
{
    /// <summary>
    /// 在指定分類的 items 尾端加入項目；分類不存在時在 categories 尾端建立新分類。
    /// 回傳新的 YAML 文字。
    /// </summary>
    public static string AddItem(string yaml, string categoryName, ItemConfig item)
    {
        if (string.IsNullOrWhiteSpace(categoryName))
        {
            throw new ArgumentException("分類名稱不可空白。", nameof(categoryName));
        }

        var newline = yaml.Contains("\r\n") ? "\r\n" : "\n";
        var lines = yaml.Length == 0 ? new List<string>() : yaml.Split(newline).ToList();

        // 去掉結尾的空字串（檔案以換行結尾時 Split 會多一個），最後再補回
        while (lines.Count > 0 && lines[^1].Length == 0)
        {
            lines.RemoveAt(lines.Count - 1);
        }

        var categoriesIndex = lines.FindIndex(l => CategoriesHeader().IsMatch(l));
        if (categoriesIndex < 0)
        {
            lines.Add("categories:");
            lines.AddRange(CategoryBlock(categoryName, item, dashIndent: 2));
            return Finish(lines, newline);
        }

        // categories 下面若是 [] 之類的流式寫法，改成區塊寫法
        var header = lines[categoriesIndex];
        if (Regex.IsMatch(header, @"^categories:\s*\[\s*\]"))
        {
            lines[categoriesIndex] = "categories:";
        }

        var blockEnd = FindBlockEnd(lines, categoriesIndex, parentIndent: 0);
        var categories = FindCategories(lines, categoriesIndex + 1, blockEnd);
        var dashIndent = categories.Count > 0 ? categories[0].DashIndent : 2;

        var target = categories.FirstOrDefault(c => string.Equals(c.Name, categoryName.Trim(), StringComparison.Ordinal));
        if (target is null)
        {
            var insertAt = LastContentLine(lines, categoriesIndex, blockEnd) + 1;
            lines.InsertRange(insertAt, CategoryBlock(categoryName, item, dashIndent));
            return Finish(lines, newline);
        }

        InsertIntoCategory(lines, target, item);
        return Finish(lines, newline);
    }

    private sealed record CategoryLocation(int Index, int DashIndent, string Name, int End);

    private static void InsertIntoCategory(List<string> lines, CategoryLocation category, ItemConfig item)
    {
        var keyIndent = category.DashIndent + 2;
        var itemsIndex = -1;
        for (var i = category.Index + 1; i < category.End; i++)
        {
            if (IndentOf(lines[i]) == keyIndent && ItemsKey().IsMatch(lines[i]))
            {
                itemsIndex = i;
                break;
            }
        }

        if (itemsIndex < 0)
        {
            // 沒有 items 鍵：補在分類最後一行內容之後
            var at = LastContentLine(lines, category.Index, category.End) + 1;
            var block = new List<string> { new string(' ', keyIndent) + "items:" };
            block.AddRange(ItemBlock(item, keyIndent + 2));
            lines.InsertRange(at, block);
            return;
        }

        if (EmptyFlowItems().IsMatch(lines[itemsIndex]))
        {
            // items: [] → items:（保留同一行的註解）
            var comment = TrailingComment(lines[itemsIndex]);
            lines[itemsIndex] = new string(' ', keyIndent) + "items:" + (comment.Length > 0 ? "  " + comment : "");
            lines.InsertRange(itemsIndex + 1, ItemBlock(item, keyIndent + 2));
            return;
        }

        // 既有項目的縮排（大多數人用 keyIndent + 2）
        var itemIndent = keyIndent + 2;
        for (var i = itemsIndex + 1; i < category.End; i++)
        {
            var trimmed = lines[i].TrimStart();
            if (trimmed.StartsWith("- ", StringComparison.Ordinal) || trimmed == "-")
            {
                itemIndent = IndentOf(lines[i]);
                break;
            }
        }

        var insertAt = LastContentLine(lines, itemsIndex, category.End) + 1;
        lines.InsertRange(insertAt, ItemBlock(item, itemIndent));
    }

    private static List<CategoryLocation> FindCategories(List<string> lines, int start, int end)
    {
        var result = new List<CategoryLocation>();
        int? dashIndent = null;

        for (var i = start; i < end; i++)
        {
            var match = CategoryEntry().Match(lines[i]);
            if (!match.Success)
            {
                continue;
            }

            var indent = match.Groups["indent"].Value.Length;
            dashIndent ??= indent;
            if (indent != dashIndent)
            {
                continue; // 項目層級的 - name:
            }

            result.Add(new CategoryLocation(i, indent, ParseScalar(match.Groups["name"].Value), 0));
        }

        // 每個分類的範圍到下一個同層分類為止
        for (var k = 0; k < result.Count; k++)
        {
            var next = k + 1 < result.Count ? result[k + 1].Index : end;
            result[k] = result[k] with { End = next };
        }

        return result;
    }

    /// <summary>從 parentIndex 的下一行開始，找到縮排 ≤ parentIndent 的內容行（區塊結束）。</summary>
    private static int FindBlockEnd(List<string> lines, int parentIndex, int parentIndent)
    {
        for (var i = parentIndex + 1; i < lines.Count; i++)
        {
            if (!IsContent(lines[i]))
            {
                continue;
            }

            var indent = IndentOf(lines[i]);

            // YAML 允許清單的 - 與上層鍵同縮排（categories:\n- name: A），這種仍屬於區塊內
            var isSequenceItem = indent == parentIndent && lines[i].TrimStart().StartsWith('-');
            if (indent <= parentIndent && !isSequenceItem)
            {
                return i;
            }
        }

        return lines.Count;
    }

    /// <summary>區塊內最後一行非空白、非註解的行；沒有則回傳 start。</summary>
    private static int LastContentLine(List<string> lines, int start, int end)
    {
        for (var i = end - 1; i > start; i--)
        {
            if (IsContent(lines[i]))
            {
                return i;
            }
        }

        return start;
    }

    private static IEnumerable<string> CategoryBlock(string name, ItemConfig item, int dashIndent)
    {
        var pad = new string(' ', dashIndent);
        yield return $"{pad}- name: {Quote(name.Trim())}";
        yield return $"{pad}  items:";
        foreach (var line in ItemBlock(item, dashIndent + 4))
        {
            yield return line;
        }
    }

    /// <summary>
    /// 把項目轉成 YAML 區塊。只輸出有值的欄位，字串一律用單引號，避免特殊字元出錯。
    /// </summary>
    public static IEnumerable<string> ItemBlock(ItemConfig item, int indent)
    {
        var fields = new List<(string Key, string Value)> { ("name", Quote(item.Name)), ("type", item.Type) };

        void Add(string key, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                fields.Add((key, Quote(value)));
            }
        }

        Add("description", item.Description);
        Add("path", item.Path);
        Add("url", item.Url);
        Add("file", item.File);
        Add("workingDir", item.WorkingDir);
        Add("args", item.Args);
        Add("browser", item.Browser);
        Add("profile", item.Profile);
        Add("shell", item.Shell);
        Add("jdk", item.Jdk);
        Add("command", item.Command);
        Add("host", item.Host);
        Add("user", item.User);
        Add("identityFile", item.IdentityFile);
        Add("env", item.Env);

        if (!item.Terminal)
        {
            fields.Add(("terminal", "false"));
        }

        if (item.Profiles.Count > 0)
        {
            fields.Add(("profiles", "[" + string.Join(", ", item.Profiles.Select(Quote)) + "]"));
        }

        Add("defaultProfile", item.DefaultProfile);

        if (item.Port is int port)
        {
            fields.Add(("port", port.ToString(CultureInfo.InvariantCulture)));
        }

        if (item.Priority is int priority)
        {
            fields.Add(("priority", priority.ToString(CultureInfo.InvariantCulture)));
        }

        if (item.Favorite is bool favorite)
        {
            fields.Add(("favorite", favorite ? "true" : "false"));
        }

        var pad = new string(' ', indent);
        for (var i = 0; i < fields.Count; i++)
        {
            var prefix = i == 0 ? pad + "- " : pad + "  ";
            yield return $"{prefix}{fields[i].Key}: {fields[i].Value}";
        }
    }

    /// <summary>YAML 單引號字串：內容中的 ' 寫成 ''。</summary>
    public static string Quote(string value) => "'" + value.Replace("'", "''") + "'";

    private static string ParseScalar(string raw)
    {
        var value = raw.Trim();

        // 單引號字串：'' 代表一個 '，遇到單獨的 ' 才是結尾（後面可能還有註解）
        if (value.StartsWith('\''))
        {
            var sb = new StringBuilder();
            for (var i = 1; i < value.Length; i++)
            {
                if (value[i] != '\'')
                {
                    sb.Append(value[i]);
                }
                else if (i + 1 < value.Length && value[i + 1] == '\'')
                {
                    sb.Append('\'');
                    i++;
                }
                else
                {
                    break;
                }
            }

            return sb.ToString();
        }

        if (value.StartsWith('"'))
        {
            var close = value.IndexOf('"', 1);
            return close > 0 ? value[1..close] : value.Trim('"');
        }

        var hash = value.IndexOf(" #", StringComparison.Ordinal);
        return hash >= 0 ? value[..hash].TrimEnd() : value;
    }

    private static string TrailingComment(string line)
    {
        var index = line.IndexOf('#');
        return index < 0 ? "" : line[index..];
    }

    private static string Finish(List<string> lines, string newline)
    {
        var sb = new StringBuilder();
        foreach (var line in lines)
        {
            sb.Append(line).Append(newline);
        }

        return sb.ToString();
    }

    private static bool IsContent(string line) =>
        !string.IsNullOrWhiteSpace(line) && !line.TrimStart().StartsWith('#');

    private static int IndentOf(string line) => line.Length - line.TrimStart(' ').Length;

    [GeneratedRegex(@"^categories:\s*(\[\s*\])?\s*(#.*)?$")]
    private static partial Regex CategoriesHeader();

    [GeneratedRegex(@"^(?<indent>\s*)-\s+name:\s*(?<name>.+?)\s*$")]
    private static partial Regex CategoryEntry();

    [GeneratedRegex(@"^\s*items:\s*(\[\s*\])?\s*(#.*)?$")]
    private static partial Regex ItemsKey();

    [GeneratedRegex(@"^\s*items:\s*\[\s*\]\s*(#.*)?$")]
    private static partial Regex EmptyFlowItems();
}
