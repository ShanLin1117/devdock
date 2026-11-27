using System.IO;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using DevDock.App.Services;
using DevDock.Core.Configuration;
using DevDock.Core.Launching;

namespace DevDock.App.ViewModels;

public sealed partial class LaunchItemViewModel : ObservableObject
{
    public LaunchItemViewModel(ItemConfig item, string category, ResolvedTools tools, string defaultBrowser)
    {
        Item = item;
        Category = category;
        IconPath = ResolveIconPath(item, tools, item.Browser ?? defaultBrowser);
        Glyph = ItemPresentation.Glyph(item.Type);
        GlyphBackground = ItemPresentation.Background(item.Type);
        GlyphForeground = ItemPresentation.Foreground(item.Type);
        Subtitle = BuildSubtitle(item);
        Tag = BuildTag(item);
        ToolTip = BuildToolTip(item);
    }

    public ItemConfig Item { get; }

    public string Name => Item.Name;

    public string Category { get; }

    /// <summary>用來取得 Shell 圖示的路徑；null 時顯示類型圖示字元。</summary>
    public string? IconPath { get; }

    public string Glyph { get; }

    public Brush GlyphBackground { get; }

    public Brush GlyphForeground { get; }

    /// <summary>卡片名稱下方的小字。</summary>
    public string Subtitle { get; }

    /// <summary>卡片右上角的標籤（例如 JDK 17、3 個參數），沒有則為 null。</summary>
    public string? Tag { get; }

    public bool HasTag => Tag is not null;

    /// <summary>正式環境用紅色標籤，其他用黃色。</summary>
    public Brush TagBackground => Item.IsProd ? ProdTagBackground : NormalTagBackground;

    public Brush TagForeground => Item.IsProd ? ProdTagForeground : NormalTagForeground;

    /// <summary>從 ~/.ssh/config 匯入的項目不在設定檔中，不能加星號或移除。</summary>
    public bool IsEditable => !Item.IsImported;

    private static readonly Brush NormalTagBackground = Frozen("#FEF3C7");
    private static readonly Brush NormalTagForeground = Frozen("#92400E");
    private static readonly Brush ProdTagBackground = Frozen("#FEE2E2");
    private static readonly Brush ProdTagForeground = Frozen("#B91C1C");

    private static Brush Frozen(string color)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        return brush;
    }

    public string ToolTip { get; }

    public bool IsFavorite => Item.IsFavorite;

    [ObservableProperty]
    private ImageSource? _icon;

    [ObservableProperty]
    private bool _isVisible = true;

    public bool HasIcon => Icon is not null;

    partial void OnIconChanged(ImageSource? value) => OnPropertyChanged(nameof(HasIcon));

    public bool Matches(string keyword) =>
        Name.Contains(keyword, StringComparison.OrdinalIgnoreCase)
        || Category.Contains(keyword, StringComparison.OrdinalIgnoreCase)
        || Subtitle.Contains(keyword, StringComparison.OrdinalIgnoreCase)
        || (Item.Description?.Contains(keyword, StringComparison.OrdinalIgnoreCase) ?? false);

    private static string? ResolveIconPath(ItemConfig item, ResolvedTools tools, string browser) => item.Type switch
    {
        ItemTypes.App or ItemTypes.Folder or ItemTypes.VisualStudio => item.Path,
        ItemTypes.VsCode => tools.VsCode,
        ItemTypes.Url when string.Equals(browser, "edge", StringComparison.OrdinalIgnoreCase)
                           && item.Url?.StartsWith("http", StringComparison.OrdinalIgnoreCase) == true => tools.Edge,
        ItemTypes.Compose => tools.DockerDesktop,
        _ => null,
    };

    private static string BuildSubtitle(ItemConfig item)
    {
        if (!string.IsNullOrWhiteSpace(item.Description))
        {
            return item.Description;
        }

        var label = ItemPresentation.Label(item.Type);
        var detail = item.Type switch
        {
            ItemTypes.Url => ShortUrl(item.Url),
            ItemTypes.Terminal => LastSegment(item.WorkingDir),
            ItemTypes.Compose => LastSegment(item.File ?? item.Path),
            ItemTypes.Ssh => SshTarget(item),
            ItemTypes.App when item.Path?.StartsWith("shell:", StringComparison.OrdinalIgnoreCase) == true => "Store app",
            _ => LastSegment(item.Path),
        };

        return string.IsNullOrEmpty(detail) ? label : $"{label} · {detail}";
    }

    private static string SshTarget(ItemConfig item)
    {
        var target = item.User is null ? item.Host ?? "" : $"{item.User}@{item.Host}";
        return item.Port is int port and not 22 ? $"{target}:{port}" : target;
    }

    private static string? BuildTag(ItemConfig item)
    {
        if (!string.IsNullOrWhiteSpace(item.Env))
        {
            return item.Env.ToUpperInvariant();
        }

        if (!string.IsNullOrWhiteSpace(item.Jdk))
        {
            return $"JDK {item.Jdk}";
        }

        if (item.Params.Count > 0)
        {
            return $"{item.Params.Count} 個參數";
        }

        if (item.Port is int port && item.Type != ItemTypes.Ssh)
        {
            return $":{port}";
        }

        return null;
    }

    private static string BuildToolTip(ItemConfig item)
    {
        var target = item.Type switch
        {
            ItemTypes.Url => item.Url,
            ItemTypes.Ssh => "ssh " + SshTarget(item) + (item.IsImported ? "（來自 ~/.ssh/config）" : ""),
            _ => item.Path ?? item.File ?? item.WorkingDir ?? item.Command,
        };
        var lines = new List<string> { $"{item.Name}（{ItemPresentation.Label(item.Type)}）" };
        if (!string.IsNullOrWhiteSpace(item.Description))
        {
            lines.Add(item.Description);
        }

        if (!string.IsNullOrWhiteSpace(target))
        {
            lines.Add(target);
        }

        if (!string.IsNullOrWhiteSpace(item.Command) && item.Command != target)
        {
            lines.Add(item.Command);
        }

        return string.Join(Environment.NewLine, lines);
    }

    private static string LastSegment(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return "";
        }

        var trimmed = path.TrimEnd('\\', '/');
        var name = Path.GetFileName(trimmed);
        return string.IsNullOrEmpty(name) ? trimmed : name;
    }

    private static string ShortUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return "";
        }

        return Uri.TryCreate(url, UriKind.Absolute, out var uri) && !string.IsNullOrEmpty(uri.Host)
            ? uri.Host + (uri.IsDefaultPort ? "" : ":" + uri.Port)
            : url;
    }
}

/// <summary>
/// 啟動台上的一個區塊（「常用」或一個分類）。
/// </summary>
public sealed partial class SectionViewModel : ObservableObject
{
    public SectionViewModel(string title, string glyph, IReadOnlyList<LaunchItemViewModel> items, bool isFavorites = false)
    {
        Title = title;
        Glyph = glyph;
        Items = items;
        IsFavorites = isFavorites;
        _visibleCount = items.Count;
    }

    public string Title { get; }

    public string Glyph { get; }

    public IReadOnlyList<LaunchItemViewModel> Items { get; }

    public bool IsFavorites { get; }

    [ObservableProperty]
    private bool _isVisible = true;

    [ObservableProperty]
    private bool _isExpanded = true;

    [ObservableProperty]
    private int _visibleCount;
}

public enum NavKind
{
    Header,
    All,
    Favorites,
    Category,
    Ports,
    Downloads,
}

/// <summary>
/// 側欄的一列：分區標題或可點選的頁面。
/// </summary>
public sealed partial class NavItemViewModel : ObservableObject
{
    public NavItemViewModel(NavKind kind, string title, string glyph = "", string? category = null)
    {
        Kind = kind;
        Title = title;
        Glyph = glyph;
        Category = category;
    }

    public NavKind Kind { get; }

    public string Title { get; }

    public string Glyph { get; }

    public string? Category { get; }

    public bool IsHeader => Kind == NavKind.Header;

    [ObservableProperty]
    private int? _count;

    public bool HasCount => Count is not null;

    partial void OnCountChanged(int? value) => OnPropertyChanged(nameof(HasCount));

    /// <summary>讓螢幕閱讀器與 UI Automation 讀到名稱，而不是類別名稱。</summary>
    public override string ToString() => Title;
}

public sealed record OrganizedEntry(string FileName, string Folder, string FullPath, DateTime Time)
{
    public string TimeText => Time.ToString("HH:mm:ss");
}
