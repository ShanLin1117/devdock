using System.Windows.Media;
using DevDock.Core.Configuration;

namespace DevDock.App.Services;

/// <summary>
/// 各項目類型的顯示名稱、圖示字元（Segoe Fluent Icons）與配色。
/// </summary>
internal static class ItemPresentation
{
    public const string GlyphAll = "";
    public const string GlyphFavorite = "";
    public const string GlyphPorts = "";
    public const string GlyphDownloads = "";
    public const string GlyphSettings = "";
    public const string GlyphLog = "";
    public const string GlyphCategory = "";

    private sealed record Style(string Label, string Glyph, Brush Background, Brush Foreground);

    private static readonly Dictionary<string, Style> Styles = new(StringComparer.OrdinalIgnoreCase)
    {
        [ItemTypes.App] = Make("程式", "", "#E8F0FE", "#1D4ED8"),
        [ItemTypes.Folder] = Make("資料夾", "", "#FEF3C7", "#B45309"),
        [ItemTypes.Url] = Make("網址", "", "#DDF4EE", "#0F766E"),
        [ItemTypes.VsCode] = Make("VS Code", "", "#E0E7FF", "#4338CA"),
        [ItemTypes.VisualStudio] = Make("Visual Studio", "", "#EDE9FE", "#6D28D9"),
        [ItemTypes.Script] = Make("腳本", "", "#EDE9FE", "#6D28D9"),
        [ItemTypes.Terminal] = Make("終端機", "", "#E5E7EB", "#374151"),
        [ItemTypes.SpringBoot] = Make("Spring Boot", "", "#DCFCE7", "#15803D"),
        [ItemTypes.Ssh] = Make("SSH", "", "#FCE7F3", "#BE185D"),
        [ItemTypes.Compose] = Make("docker compose", "", "#E0F2FE", "#0369A1"),
    };

    private static readonly Style Fallback = Make("項目", "", "#EEF1F5", "#374151");

    /// <summary>新增項目表單的類型選單（顯示名稱、type）。</summary>
    public static readonly IReadOnlyList<KeyValuePair<string, string>> TypeChoices = new[]
    {
        new KeyValuePair<string, string>("程式／捷徑", ItemTypes.App),
        new KeyValuePair<string, string>("資料夾", ItemTypes.Folder),
        new KeyValuePair<string, string>("網址", ItemTypes.Url),
        new KeyValuePair<string, string>("VS Code 專案", ItemTypes.VsCode),
        new KeyValuePair<string, string>("Visual Studio 方案", ItemTypes.VisualStudio),
        new KeyValuePair<string, string>("腳本（.ps1／.bat）", ItemTypes.Script),
        new KeyValuePair<string, string>("終端機", ItemTypes.Terminal),
        new KeyValuePair<string, string>("Spring Boot 專案", ItemTypes.SpringBoot),
        new KeyValuePair<string, string>("docker compose", ItemTypes.Compose),
        new KeyValuePair<string, string>("SSH 主機", ItemTypes.Ssh),
    };

    public static string Label(string type) => Get(type).Label;

    public static string Glyph(string type) => Get(type).Glyph;

    public static Brush Background(string type) => Get(type).Background;

    public static Brush Foreground(string type) => Get(type).Foreground;

    /// <summary>分類圖示：取分類中最多的項目類型。</summary>
    public static string CategoryGlyph(IEnumerable<ItemConfig> items)
    {
        var type = items.GroupBy(i => i.Type).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault();
        return type is null ? GlyphCategory : Glyph(type);
    }

    private static Style Get(string type) => Styles.TryGetValue(type, out var style) ? style : Fallback;

    private static Style Make(string label, string glyph, string background, string foreground)
    {
        var bg = new SolidColorBrush((Color)ColorConverter.ConvertFromString(background));
        var fg = new SolidColorBrush((Color)ColorConverter.ConvertFromString(foreground));
        bg.Freeze();
        fg.Freeze();
        return new Style(label, glyph, bg, fg);
    }
}
