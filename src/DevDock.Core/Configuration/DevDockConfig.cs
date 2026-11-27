namespace DevDock.Core.Configuration;

/// <summary>
/// config.yaml 的根節點。屬性名稱以 camelCase 對應 YAML key。
/// </summary>
public sealed class DevDockConfig
{
    public AppSettings Settings { get; set; } = new();

    /// <summary>外部工具路徑覆寫；沒填就自動偵測。</summary>
    public ToolPathsConfig Tools { get; set; } = new();

    /// <summary>JDK 主版本號對應安裝路徑，補充或覆寫自動偵測的結果。</summary>
    public Dictionary<string, string> Jdks { get; set; } = new();

    /// <summary>Port 工具的快速按鈕。</summary>
    public List<int> CommonPorts { get; set; } = new();

    public ServicesConfig Services { get; set; } = new();

    public List<CategoryConfig> Categories { get; set; } = new();
}

public sealed class AppSettings
{
    /// <summary>登入 Windows 時自動啟動 DevDock（HKCU Run）。</summary>
    public bool StartWithWindows { get; set; }

    /// <summary>url 項目預設使用的瀏覽器：default（系統預設）或 edge。</summary>
    public string Browser { get; set; } = "default";

    /// <summary>使用 Edge 時預設的 profile 資料夾名稱，例如 "Default"、"Profile 1"。</summary>
    public string? EdgeProfile { get; set; }

    /// <summary>
    /// url 項目除了 http/https 之外額外允許的協定，例如 obsidian。
    /// file:、UNC 路徑與已知危險協定一律不允許，寫在這裡也無效。
    /// </summary>
    public List<string> AllowedUrlSchemes { get; set; } = new() { "obsidian" };
}

public sealed class ToolPathsConfig
{
    public string? Vscode { get; set; }
    public string? DockerDesktop { get; set; }
    public string? WindowsTerminal { get; set; }
    public string? Pwsh { get; set; }
}

public sealed class ServicesConfig
{
    public DownloadOrganizerConfig DownloadOrganizer { get; set; } = new();
}

public sealed class DownloadOrganizerConfig
{
    public bool Enabled { get; set; }
    public string WatchPath { get; set; } = @"%USERPROFILE%\Downloads";
    public string TargetPath { get; set; } = @"%USERPROFILE%\Downloads\Organized";

    /// <summary>true 時放到 yyyy-MM-dd\&lt;類型&gt;\ 底下。</summary>
    public bool GroupByType { get; set; }

    /// <summary>類型名稱對應副檔名清單，例如 images: [png, jpg]。</summary>
    public Dictionary<string, List<string>> TypeMap { get; set; } = new();

    public List<string> Exclude { get; set; } = new() { "tmp", "crdownload", "part", "download" };

    /// <summary>counter、timestamp 或 both。</summary>
    public string NamingStyle { get; set; } = "counter";

    public bool OrganizeOnStartup { get; set; }

    public bool Notify { get; set; } = true;
}

public sealed class CategoryConfig
{
    public string Name { get; set; } = "";
    public List<ItemConfig> Items { get; set; } = new();
}

public sealed class ItemConfig
{
    public string Name { get; set; } = "";
    public string Type { get; set; } = "";
    public int? Priority { get; set; }

    /// <summary>是否顯示在「常用」；沒填時 priority 為 1 的項目視為常用。</summary>
    public bool? Favorite { get; set; }

    public string? Description { get; set; }

    /// <summary>實際是否為常用（套用 favorite 沒填時的預設規則）。</summary>
    public bool IsFavorite => Favorite ?? Priority == 1;

    /// <summary>執行檔、資料夾、腳本或專案路徑，依 type 而定。</summary>
    public string? Path { get; set; }

    /// <summary>url 項目的網址。</summary>
    public string? Url { get; set; }

    /// <summary>附加在指令後面的固定參數字串。</summary>
    public string? Args { get; set; }

    public string? WorkingDir { get; set; }

    // url
    public string? Browser { get; set; }
    public string? Profile { get; set; }

    // script
    public string? Shell { get; set; }
    public bool Terminal { get; set; } = true;
    public List<ParamConfig> Params { get; set; } = new();

    // terminal / springboot
    public string? Jdk { get; set; }
    public string? Command { get; set; }

    // springboot
    public List<string> Profiles { get; set; } = new();
    public string? DefaultProfile { get; set; }
    public int? Port { get; set; }

    // compose
    public string? File { get; set; }
}

public sealed class ParamConfig
{
    public string Name { get; set; } = "";
    public string? Label { get; set; }

    /// <summary>text、switch 或 select。</summary>
    public string Type { get; set; } = "text";

    public bool Required { get; set; }
    public string? Default { get; set; }
    public List<string> Options { get; set; } = new();
}
