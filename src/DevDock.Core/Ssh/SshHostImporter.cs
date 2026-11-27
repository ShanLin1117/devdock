using System.Text.RegularExpressions;
using DevDock.Core.Configuration;
using DevDock.Core.Security;

namespace DevDock.Core.Ssh;

/// <summary>
/// 把 ~/.ssh/config 的 Host 轉成 ssh 項目，放進 <see cref="SshSettings.Category"/> 分類。
/// 這些項目不寫回 DevDock 設定檔，每次載入時重新讀取。
/// </summary>
public static class SshHostImporter
{
    public const string Source = "ssh-config";

    /// <summary>讀取 ssh config 並加入設定；檔案不存在或關閉匯入時不做事。</summary>
    public static void ApplyFromFile(DevDockConfig config, List<string> warnings)
    {
        var settings = config.Ssh;
        if (!settings.ImportConfig || string.IsNullOrWhiteSpace(settings.ConfigPath) || !File.Exists(settings.ConfigPath))
        {
            return;
        }

        string text;
        try
        {
            text = File.ReadAllText(settings.ConfigPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            warnings.Add($"無法讀取 ssh config：{ex.Message}");
            return;
        }

        Apply(config, SshConfigParser.Parse(text), warnings);
    }

    public static void Apply(DevDockConfig config, IReadOnlyList<SshHostEntry> entries, List<string> warnings)
    {
        var settings = config.Ssh;
        var categoryName = string.IsNullOrWhiteSpace(settings.Category) ? SshSettings.DefaultCategory : settings.Category.Trim();
        var category = config.Categories.FirstOrDefault(c => c.Name == categoryName);

        // 設定檔已經手動寫了同一個 host 的項目時，以手動的為準
        var manualHosts = config.Categories
            .SelectMany(c => c.Items)
            .Where(i => i.Type == ItemTypes.Ssh && i.Host is not null)
            .Select(i => i.Host!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var imported = new List<ItemConfig>();
        foreach (var entry in entries)
        {
            if (manualHosts.Contains(entry.Alias) || Matches(entry.Alias, settings.Exclude))
            {
                continue;
            }

            // 別名會成為 ssh 的目的地參數，格式不對就略過（避免 -oProxyCommand 這類被當成選項）
            if (!SshPolicy.IsValidHost(entry.Alias))
            {
                warnings.Add($"ssh config 的 Host「{entry.Alias}」格式不支援，已略過。");
                continue;
            }

            imported.Add(new ItemConfig
            {
                Name = entry.Alias,
                Type = ItemTypes.Ssh,
                Host = entry.Alias,
                Description = Describe(entry),
                Env = Matches(entry.Alias, settings.ProdHosts) ? SshSettings.ProdEnv : null,
                Source = Source,
            });
        }

        if (imported.Count == 0)
        {
            return;
        }

        if (category is null)
        {
            category = new CategoryConfig { Name = categoryName };
            config.Categories.Add(category);
        }

        category.Items.AddRange(imported);
    }

    /// <summary>卡片上的小字，例如 deploy@10.0.0.5:2222。</summary>
    private static string? Describe(SshHostEntry entry)
    {
        if (entry.HostName is null && entry.User is null)
        {
            return null;
        }

        var host = entry.HostName ?? entry.Alias;
        var text = entry.User is null ? host : $"{entry.User}@{host}";
        return entry.Port is int port and not 22 ? $"{text}:{port}" : text;
    }

    /// <summary>支援 * 與 ? 的萬用字元比對，不分大小寫。</summary>
    public static bool Matches(string alias, IEnumerable<string>? patterns) =>
        patterns?.Any(p => !string.IsNullOrWhiteSpace(p)
            && Regex.IsMatch(alias, "^" + Regex.Escape(p.Trim()).Replace(@"\*", ".*").Replace(@"\?", ".") + "$", RegexOptions.IgnoreCase))
        ?? false;
}
