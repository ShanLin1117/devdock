namespace DevDock.Core.Configuration;

/// <summary>
/// 支援的啟動項目類型（對應 YAML 的 type 欄位）。
/// </summary>
public static class ItemTypes
{
    public const string App = "app";
    public const string Folder = "folder";
    public const string Url = "url";
    public const string VsCode = "vscode";
    public const string VisualStudio = "vs";
    public const string Script = "script";
    public const string Terminal = "terminal";
    public const string SpringBoot = "springboot";
    public const string Compose = "compose";
    public const string Ssh = "ssh";

    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        App, Folder, Url, VsCode, VisualStudio, Script, Terminal, SpringBoot, Compose, Ssh,
    };

    /// <summary>需要 path 欄位的類型。</summary>
    public static readonly IReadOnlySet<string> RequirePath = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        App, Folder, VsCode, VisualStudio, Script, SpringBoot,
    };
}

public static class ParamTypes
{
    public const string Text = "text";
    public const string Switch = "switch";
    public const string Select = "select";

    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        Text, Switch, Select,
    };
}
