using System.Text.RegularExpressions;
using DevDock.Core.Security;
using YamlDotNet.Core;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace DevDock.Core.Configuration;

/// <summary>
/// 讀取結果：成功時帶有設定與非致命警告；失敗時帶有錯誤訊息與行號。
/// </summary>
public sealed record ConfigLoadResult(
    DevDockConfig? Config,
    IReadOnlyList<string> Warnings,
    string? Error,
    int? ErrorLine)
{
    public bool Success => Config is not null;

    public static ConfigLoadResult Fail(string error, int? line = null) =>
        new(null, Array.Empty<string>(), error, line);
}

/// <summary>
/// 解析 YAML、驗證內容並展開環境變數。
/// </summary>
public static partial class ConfigLoader
{
    /// <summary>參數名稱會直接成為 -Name 拼進指令，只允許識別字字元（SEC-02）。</summary>
    [GeneratedRegex("^[A-Za-z_][A-Za-z0-9_-]*$")]
    private static partial Regex ParamNamePattern();

    private static readonly IDeserializer Deserializer = new DeserializerBuilder()
        .WithNamingConvention(CamelCaseNamingConvention.Instance)
        .Build();

    public static ConfigLoadResult LoadFile(string path)
    {
        string text;
        try
        {
            text = ReadAllTextWithRetry(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ConfigLoadResult.Fail($"無法讀取設定檔：{ex.Message}");
        }

        return Parse(text);
    }

    public static ConfigLoadResult Parse(string yaml)
    {
        DevDockConfig? config;
        try
        {
            config = Deserializer.Deserialize<DevDockConfig>(yaml);
        }
        catch (YamlException ex)
        {
            // YamlDotNet 的 Mark.Line 從 1 開始
            var line = (int)ex.Start.Line;
            var message = ex.InnerException?.Message ?? ex.Message;
            return ConfigLoadResult.Fail($"設定檔第 {line} 行有錯誤：{message}", line);
        }

        // 空白檔案會得到 null，視為空設定
        config ??= new DevDockConfig();

        var warnings = new List<string>();
        Normalize(config, warnings);
        return new ConfigLoadResult(config, warnings, null, null);
    }

    /// <summary>
    /// 驗證項目、移除無效項目、展開環境變數。不合法的項目只產生警告，不讓整份設定失效。
    /// </summary>
    private static void Normalize(DevDockConfig config, List<string> warnings)
    {
        config.Settings ??= new AppSettings();
        config.Settings.AllowedUrlSchemes ??= new List<string>();
        if (!string.IsNullOrWhiteSpace(config.Settings.ExecutionPolicy)
            && !AppSettings.ExecutionPolicies.Contains(config.Settings.ExecutionPolicy))
        {
            // 值會拼進 PowerShell 指令，只接受固定清單（SEC-03）
            warnings.Add($"settings.executionPolicy 不支援「{config.Settings.ExecutionPolicy}」，改用系統預設。");
            config.Settings.ExecutionPolicy = null;
        }
        if (!UrlPolicy.IsValidBrowserProfile(config.Settings.EdgeProfile))
        {
            // 值會成為 Edge 的命令列參數，只接受 profile 資料夾名稱的格式（SEC-08）
            warnings.Add($"settings.edgeProfile「{config.Settings.EdgeProfile}」格式不正確，已忽略。");
            config.Settings.EdgeProfile = null;
        }
        config.Tools ??= new ToolPathsConfig();
        config.Jdks ??= new Dictionary<string, string>();
        config.CommonPorts ??= new List<int>();
        config.Services ??= new ServicesConfig();
        config.Services.DownloadOrganizer ??= new DownloadOrganizerConfig();
        config.Categories ??= new List<CategoryConfig>();
        config.Ssh ??= new SshSettings();
        config.Ssh.ProdHosts ??= new List<string>();
        config.Ssh.Exclude ??= new List<string>();
        config.Ssh.ConfigPath = Expand(config.Ssh.ConfigPath) ?? "";

        config.Tools.Vscode = Expand(config.Tools.Vscode);
        config.Tools.DockerDesktop = Expand(config.Tools.DockerDesktop);
        config.Tools.WindowsTerminal = Expand(config.Tools.WindowsTerminal);
        config.Tools.Pwsh = Expand(config.Tools.Pwsh);

        foreach (var key in config.Jdks.Keys.ToList())
        {
            config.Jdks[key] = Expand(config.Jdks[key]) ?? "";
        }

        var organizer = config.Services.DownloadOrganizer;
        organizer.WatchPath = Expand(organizer.WatchPath) ?? "";
        organizer.TargetPath = Expand(organizer.TargetPath) ?? "";
        organizer.TypeMap ??= new Dictionary<string, List<string>>();
        organizer.Exclude ??= new List<string>();
        foreach (var type in organizer.TypeMap.Keys.ToList())
        {
            // 類型名稱會成為資料夾名稱，不可含路徑（SEC-04）
            if (!PathSafety.IsSafeFolderName(type))
            {
                warnings.Add($"downloadOrganizer.typeMap 的類型名稱「{type}」不是合法的資料夾名稱，已略過。");
                organizer.TypeMap.Remove(type);
            }
        }

        if (organizer.NamingStyle is not ("counter" or "timestamp" or "both"))
        {
            warnings.Add($"downloadOrganizer.namingStyle 不支援「{organizer.NamingStyle}」，改用 counter。");
            organizer.NamingStyle = "counter";
        }

        foreach (var category in config.Categories)
        {
            category.Items ??= new List<ItemConfig>();
            var valid = new List<ItemConfig>();

            foreach (var item in category.Items)
            {
                var problem = Validate(item, config.Settings);
                if (problem is not null)
                {
                    warnings.Add($"[{category.Name}] {(string.IsNullOrWhiteSpace(item.Name) ? "(未命名)" : item.Name)}：{problem}，已略過。");
                    continue;
                }

                item.Type = item.Type.ToLowerInvariant();
                item.Path = Expand(item.Path);
                item.WorkingDir = Expand(item.WorkingDir);
                item.File = Expand(item.File);
                item.Args = Expand(item.Args);
                item.IdentityFile = Expand(item.IdentityFile);
                item.Params ??= new List<ParamConfig>();
                item.Profiles ??= new List<string>();
                valid.Add(item);
            }

            // 依 priority 排序，沒填的排最後；同 priority 維持原本順序
            category.Items = valid
                .Select((item, index) => (item, index))
                .OrderBy(x => x.item.Priority ?? int.MaxValue)
                .ThenBy(x => x.index)
                .Select(x => x.item)
                .ToList();
        }
    }

    private static string? Validate(ItemConfig item, AppSettings settings)
    {
        if (string.IsNullOrWhiteSpace(item.Name))
        {
            return "缺少 name";
        }

        if (string.IsNullOrWhiteSpace(item.Type))
        {
            return "缺少 type";
        }

        if (!ItemTypes.All.Contains(item.Type))
        {
            return $"不支援的 type「{item.Type}」";
        }

        if (ItemTypes.RequirePath.Contains(item.Type) && string.IsNullOrWhiteSpace(item.Path))
        {
            return "缺少 path";
        }

        if (item.Type.Equals(ItemTypes.Url, StringComparison.OrdinalIgnoreCase)
            && UrlPolicy.Check(item.Url, settings.AllowedUrlSchemes) is { } urlProblem)
        {
            return urlProblem;
        }

        if (item.Type.Equals(ItemTypes.Url, StringComparison.OrdinalIgnoreCase) && !UrlPolicy.IsValidBrowserProfile(item.Profile))
        {
            return $"profile「{item.Profile}」格式不正確（只能使用英數字、空白與 . _ -，且不能以 - 開頭）";
        }

        if (item.Type.Equals(ItemTypes.Ssh, StringComparison.OrdinalIgnoreCase) && SshPolicy.Check(item) is { } sshProblem)
        {
            return sshProblem;
        }

        if (item.Type.Equals(ItemTypes.Compose, StringComparison.OrdinalIgnoreCase)
            && string.IsNullOrWhiteSpace(item.Path) && string.IsNullOrWhiteSpace(item.File))
        {
            return "缺少 path 或 file";
        }

        foreach (var param in item.Params ?? new List<ParamConfig>())
        {
            if (string.IsNullOrWhiteSpace(param.Name))
            {
                return "參數缺少 name";
            }

            if (!ParamNamePattern().IsMatch(param.Name))
            {
                return $"參數名稱「{param.Name}」只能使用英數字、底線與連字號，且不能以數字或連字號開頭";
            }

            if (!ParamTypes.All.Contains(param.Type))
            {
                return $"參數 {param.Name} 的 type「{param.Type}」不支援";
            }

            if (param.Type.Equals(ParamTypes.Select, StringComparison.OrdinalIgnoreCase)
                && (param.Options is null || param.Options.Count == 0))
            {
                return $"參數 {param.Name} 是 select 但沒有 options";
            }

            // SEC-05：機密只在執行當下由使用者輸入，不寫在設定檔
            if (param.Sensitive)
            {
                if (!param.Type.Equals(ParamTypes.Text, StringComparison.OrdinalIgnoreCase))
                {
                    return $"參數 {param.Name} 設了 sensitive，但 sensitive 只能用在 text 參數";
                }

                if (!string.IsNullOrEmpty(param.Default))
                {
                    return $"參數 {param.Name} 設了 sensitive，不能再設定 default（機密不要寫在設定檔）";
                }
            }
        }

        return null;
    }

    private static string? Expand(string? value) =>
        string.IsNullOrEmpty(value) ? value : Environment.ExpandEnvironmentVariables(value);

    /// <summary>
    /// 編輯器存檔的瞬間檔案可能還被鎖住，稍微重試幾次。
    /// </summary>
    private static string ReadAllTextWithRetry(string path)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var reader = new StreamReader(stream);
                return reader.ReadToEnd();
            }
            catch (IOException) when (attempt < 5)
            {
                Thread.Sleep(100);
            }
        }
    }
}
