using System.Text.RegularExpressions;
using YamlDotNet.Core;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace DevDock.Core.Configuration;

/// <summary>改寫設定檔失敗（找不到項目、格式無法安全改寫）時拋出，訊息可直接顯示給使用者。</summary>
public sealed class ConfigEditException(string message) : Exception(message);

/// <summary>
/// 修改或移除既有項目。和 <see cref="ConfigWriter.AddItem"/> 一樣只改動相關的幾行，保留其他內容與註解。
/// </summary>
public static partial class ConfigWriter
{
    // 只用來讀出單一項目的 name，忽略不認得的欄位
    private static readonly IDeserializer ItemReader = new DeserializerBuilder()
        .WithNamingConvention(CamelCaseNamingConvention.Instance)
        .IgnoreUnmatchedProperties()
        .Build();

    /// <summary>設定項目的 favorite 欄位（是否顯示在「常用」）。</summary>
    public static string SetFavorite(string yaml, string categoryName, string itemName, bool favorite)
    {
        var (lines, newline) = SplitLines(yaml);
        var item = LocateItem(lines, categoryName, itemName);
        var value = favorite ? "true" : "false";
        var dashLine = lines[item.Start];

        if (dashLine.TrimStart().StartsWith("- {", StringComparison.Ordinal) || dashLine.TrimStart().StartsWith("-{", StringComparison.Ordinal))
        {
            lines[item.Start] = SetFlowField(dashLine, value);
            return Finish(lines, newline);
        }

        var childIndent = ChildIndent(lines, item);
        for (var i = item.Start; i <= item.LastLine; i++)
        {
            var isDashLine = i == item.Start;
            if (!isDashLine && IndentOf(lines[i]) != childIndent)
            {
                continue;
            }

            var match = (isDashLine ? DashFavoriteLine() : FavoriteLine()).Match(lines[i]);
            if (match.Success)
            {
                lines[i] = match.Groups["prefix"].Value + value + match.Groups["comment"].Value;
                return Finish(lines, newline);
            }
        }

        lines.Insert(item.LastLine + 1, new string(' ', childIndent) + "favorite: " + value);
        return Finish(lines, newline);
    }

    /// <summary>從分類移除項目；分類因此沒有項目時改成 items: []（保留分類本身）。</summary>
    public static string RemoveItem(string yaml, string categoryName, string itemName)
    {
        var (lines, newline) = SplitLines(yaml);
        var item = LocateItem(lines, categoryName, itemName);

        lines.RemoveRange(item.Start, item.LastLine - item.Start + 1);

        if (item.SiblingCount == 1)
        {
            var itemsLine = lines[item.ItemsIndex];
            var comment = TrailingComment(itemsLine);
            lines[item.ItemsIndex] = new string(' ', IndentOf(itemsLine)) + "items: []" + (comment.Length > 0 ? "  " + comment : "");
        }

        return Finish(lines, newline);
    }

    private sealed record ItemLocation(int ItemsIndex, int Start, int LastLine, int SiblingCount);

    private static (List<string> Lines, string Newline) SplitLines(string yaml)
    {
        var newline = yaml.Contains("\r\n") ? "\r\n" : "\n";
        var lines = yaml.Split(newline).ToList();
        while (lines.Count > 0 && lines[^1].Length == 0)
        {
            lines.RemoveAt(lines.Count - 1);
        }

        return (lines, newline);
    }

    private static ItemLocation LocateItem(List<string> lines, string categoryName, string itemName)
    {
        var categoriesIndex = lines.FindIndex(l => CategoriesHeader().IsMatch(l));
        if (categoriesIndex < 0)
        {
            throw new ConfigEditException("設定檔中找不到 categories。");
        }

        var blockEnd = FindBlockEnd(lines, categoriesIndex, parentIndent: 0);
        var category = FindCategories(lines, categoriesIndex + 1, blockEnd)
            .FirstOrDefault(c => string.Equals(c.Name, categoryName, StringComparison.Ordinal))
            ?? throw new ConfigEditException($"設定檔中找不到分類「{categoryName}」。");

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
            throw new ConfigEditException($"分類「{categoryName}」的 items 格式無法自動修改，請直接編輯設定檔。");
        }

        // 找出 items 底下每個項目的起始行
        var starts = new List<int>();
        int? itemIndent = null;
        var itemsEnd = category.End;
        for (var i = itemsIndex + 1; i < category.End; i++)
        {
            if (!IsContent(lines[i]))
            {
                continue;
            }

            var indent = IndentOf(lines[i]);
            var isDash = lines[i].TrimStart().StartsWith('-');
            itemIndent ??= isDash ? indent : null;
            if (itemIndent is null || indent < itemIndent || (indent == itemIndent && !isDash))
            {
                itemsEnd = i; // 離開 items 區塊（例如分類的其他欄位）
                break;
            }

            if (indent == itemIndent)
            {
                starts.Add(i);
            }
        }

        var matches = new List<ItemLocation>();
        for (var k = 0; k < starts.Count; k++)
        {
            var next = k + 1 < starts.Count ? starts[k + 1] : itemsEnd;
            var last = LastContentLine(lines, starts[k], next);
            if (ReadItemName(lines, starts[k], last, itemIndent!.Value) == itemName)
            {
                matches.Add(new ItemLocation(itemsIndex, starts[k], last, starts.Count));
            }
        }

        return matches.Count switch
        {
            1 => matches[0],
            0 => throw new ConfigEditException($"在分類「{categoryName}」中找不到「{itemName}」，可能已經在設定檔中被修改。"),
            _ => throw new ConfigEditException($"分類「{categoryName}」中有多個「{itemName}」，請直接編輯設定檔。"),
        };
    }

    /// <summary>把項目的幾行文字單獨解析，取得 name。</summary>
    private static string? ReadItemName(List<string> lines, int start, int last, int indent)
    {
        var text = string.Join("\n", lines.Skip(start).Take(last - start + 1)
            .Select(l => IndentOf(l) >= indent ? l[indent..] : l.TrimStart()));
        try
        {
            return ItemReader.Deserialize<List<ItemConfig>>(text)?.FirstOrDefault()?.Name;
        }
        catch (YamlException)
        {
            return null;
        }
    }

    /// <summary>區塊項目的欄位縮排：「- name: x」時是 - 後面的位置，「-」單獨一行時看下一行。</summary>
    private static int ChildIndent(List<string> lines, ItemLocation item)
    {
        var dashLine = lines[item.Start];
        var dashIndent = IndentOf(dashLine);
        var afterDash = dashLine[(dashIndent + 1)..];
        if (afterDash.Trim().Length > 0)
        {
            return dashIndent + 1 + (afterDash.Length - afterDash.TrimStart(' ').Length);
        }

        for (var i = item.Start + 1; i <= item.LastLine; i++)
        {
            if (IsContent(lines[i]))
            {
                return IndentOf(lines[i]);
            }
        }

        return dashIndent + 2;
    }

    /// <summary>流式項目「- { name: x, ... }」：改既有的 favorite，沒有就加在 } 前面。</summary>
    private static string SetFlowField(string line, string value)
    {
        var close = FlowClose(line);
        if (close < 0)
        {
            throw new ConfigEditException("這個項目跨多行的 { } 寫法無法自動修改，請直接編輯設定檔。");
        }

        var body = line[..close];
        var match = FlowFavorite().Match(body);
        if (match.Success)
        {
            return body[..match.Groups["value"].Index] + value + body[(match.Groups["value"].Index + match.Groups["value"].Length)..] + line[close..];
        }

        return body.TrimEnd() + ", favorite: " + value + " " + line[close..];
    }

    /// <summary>找出不在引號內的最後一個 }。</summary>
    private static int FlowClose(string line)
    {
        var result = -1;
        char? quote = null;
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (quote is not null)
            {
                if (c == quote)
                {
                    quote = null;
                }

                continue;
            }

            if (c is '\'' or '"')
            {
                quote = c;
            }
            else if (c == '#' && i > 0 && line[i - 1] == ' ')
            {
                break; // 之後是註解
            }
            else if (c == '}')
            {
                result = i;
            }
        }

        return result;
    }

    [GeneratedRegex(@"^(?<prefix>\s*favorite:\s*)(?<value>[^#\s]*)(?<comment>\s*#.*)?$")]
    private static partial Regex FavoriteLine();

    [GeneratedRegex(@"^(?<prefix>\s*-\s+favorite:\s*)(?<value>[^#\s]*)(?<comment>\s*#.*)?$")]
    private static partial Regex DashFavoriteLine();

    [GeneratedRegex(@"[{,]\s*favorite\s*:\s*(?<value>[A-Za-z]+)")]
    private static partial Regex FlowFavorite();
}
