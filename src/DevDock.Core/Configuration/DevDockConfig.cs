using YamlDotNet.Serialization;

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

    /// <summary>SSH 主機連線：自動讀取 ~/.ssh/config 的 Host。</summary>
    public SshSettings Ssh { get; set; } = new();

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

    /// <summary>
    /// 執行 PowerShell 時帶的 -ExecutionPolicy；沒填時沿用系統設定（建議）。
    /// 公司以群組原則設定 MachinePolicy／UserPolicy 時，這裡的值不會生效。
    /// </summary>
    public string? ExecutionPolicy { get; set; }

    /// <summary>
    /// 背景執行的腳本（terminal: false）是否把輸出逐行寫進 log；預設寫入方便除錯。
    /// 不論設定為何，sensitive 參數的值都會先遮罩成 ***。
    /// </summary>
    public bool LogScriptOutput { get; set; } = true;

    /// <summary>executionPolicy 可用的值。</summary>
    public static readonly IReadOnlySet<string> ExecutionPolicies =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "RemoteSigned", "AllSigned", "Bypass", "Unrestricted" };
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

public sealed class SshSettings
{
    public const string DefaultCategory = "主機連線";
    public const string ProdEnv = "prod";

    /// <summary>是否把 ssh config 的 Host 自動列在啟動台。</summary>
    public bool ImportConfig { get; set; } = true;

    public string ConfigPath { get; set; } = @"%USERPROFILE%\.ssh\config";

    /// <summary>匯入的主機放在哪個分類；和手動加的 ssh 項目可以是同一個分類。</summary>
    public string Category { get; set; } = DefaultCategory;

    /// <summary>標記為正式機的 Host（支援 * ?），連線前會要求確認並以紅色分頁開啟。</summary>
    public List<string> ProdHosts { get; set; } = new();

    /// <summary>不要列出的 Host（支援 * ?），例如 GitLab、GitHub 這類只給 git 用的設定。</summary>
    public List<string> Exclude { get; set; } = new();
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
    [YamlIgnore]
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

    // ssh（port 與 args 共用上面的欄位）
    /// <summary>主機名稱、IP 或 ssh config 的 Host 別名。</summary>
    public string? Host { get; set; }

    public string? User { get; set; }

    /// <summary>私鑰檔路徑（ssh -i）；沒填時由 ssh 依 config 或預設金鑰決定。</summary>
    public string? IdentityFile { get; set; }

    /// <summary>環境標籤，例如 dev、uat、prod；prod／production 會在連線前要求確認。</summary>
    public string? Env { get; set; }

    /// <summary>項目來源；ssh-config 表示由 ~/.ssh/config 自動匯入，不在 DevDock 設定檔中。</summary>
    [YamlIgnore]
    public string? Source { get; set; }

    [YamlIgnore]
    public bool IsImported => Source is not null;

    [YamlIgnore]
    public bool IsProd => Env is not null
        && (Env.Equals("prod", StringComparison.OrdinalIgnoreCase) || Env.Equals("production", StringComparison.OrdinalIgnoreCase));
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

    /// <summary>
    /// 機密值（密碼、token）：表單以遮罩輸入，預覽、log 與背景輸出中一律顯示成 ***。
    /// 只能用在 text 參數，也不能設定 default（機密不寫進設定檔）。
    /// </summary>
    public bool Sensitive { get; set; }
}
