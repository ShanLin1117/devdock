using System.Text;
using DevDock.Core.Configuration;
using DevDock.Core.Jdk;
using DevDock.Core.Security;

namespace DevDock.Core.Launching;

/// <summary>
/// 產生啟動計畫時需要的環境資訊。
/// </summary>
/// <param name="ScriptDirectory">暫存啟動腳本的資料夾；null 時使用 <see cref="ScriptStore.DefaultDirectory"/>。</param>
public sealed record LaunchContext(
    ResolvedTools Tools,
    IReadOnlyDictionary<int, JdkInfo> Jdks,
    AppSettings Settings,
    string? ScriptDirectory = null);

/// <summary>
/// 把設定檔中的項目轉成實際要執行的 <see cref="LaunchPlan"/>。
/// 純粹組指令、不啟動程序，方便預覽與單元測試。
/// </summary>
public static class LaunchPlanner
{
    public const string ProfileParam = "profile";
    public const string ComposeActionParam = "action";

    /// <summary>正式機分頁的顏色（Windows Terminal --tabColor）。</summary>
    public const string ProdTabColor = "#C42B1C";

    public static readonly IReadOnlyList<string> ComposeActions = new[] { "up -d", "down", "logs -f", "ps", "restart" };

    /// <summary>傳給 .bat/.cmd 時會被 cmd.exe 解讀的字元。</summary>
    private static readonly char[] CmdUnsafeChars = { '&', '|', '<', '>', '^', '%', '!', '"', '\r', '\n' };

    /// <summary>
    /// 啟動前要讓使用者填寫的參數。沒有參數時直接啟動。
    /// </summary>
    public static IReadOnlyList<ParamConfig> GetParameters(ItemConfig item) => item.Type switch
    {
        ItemTypes.Script => item.Params,
        ItemTypes.SpringBoot when item.Profiles.Count > 0 => new[]
        {
            new ParamConfig
            {
                Name = ProfileParam,
                Label = "Profile",
                Type = ParamTypes.Select,
                Options = item.Profiles,
                Default = item.DefaultProfile ?? item.Profiles[0],
            },
        },
        ItemTypes.Compose => new[]
        {
            new ParamConfig
            {
                Name = ComposeActionParam,
                Label = "動作",
                Type = ParamTypes.Select,
                Options = ComposeActions.ToList(),
                Default = "up -d",
            },
        },
        _ => Array.Empty<ParamConfig>(),
    };

    public static LaunchPrecheck GetPrecheck(ItemConfig item) => item.Type switch
    {
        ItemTypes.SpringBoot => new LaunchPrecheck(item.Port, false),
        // docker compose 的所有動作都需要 Docker Engine
        ItemTypes.Compose => new LaunchPrecheck(null, true),
        ItemTypes.Ssh when item.IsProd => LaunchPrecheck.None with
        {
            ConfirmMessage = $"「{item.Name}」標記為正式環境（{item.Env}）。\n\n確定要連線嗎？",
        },
        _ => LaunchPrecheck.None,
    };

    public static LaunchPlan Build(ItemConfig item, IReadOnlyDictionary<string, string> values, LaunchContext context) =>
        item.Type switch
        {
            ItemTypes.App => BuildApp(item),
            ItemTypes.Folder => BuildFolder(item),
            ItemTypes.Url => BuildUrl(item, context),
            ItemTypes.VsCode => BuildVsCode(item, context),
            ItemTypes.VisualStudio => BuildVisualStudio(item),
            ItemTypes.Script => BuildScript(item, values, context),
            ItemTypes.Terminal => BuildTerminal(item, context),
            ItemTypes.SpringBoot => BuildSpringBoot(item, values, context),
            ItemTypes.Compose => BuildCompose(item, values, context),
            ItemTypes.Ssh => BuildSsh(item, context),
            _ => throw new LaunchException($"不支援的 type「{item.Type}」"),
        };

    // ── 一般程式、資料夾、網址 ─────────────────────────────

    private static LaunchPlan BuildApp(ItemConfig item)
    {
        var path = item.Path!;

        // Store 版 app 透過 explorer 開啟 shell:AppsFolder\<AppID>
        if (path.StartsWith("shell:", StringComparison.OrdinalIgnoreCase))
        {
            return new LaunchPlan
            {
                FileName = "explorer.exe",
                Arguments = new[] { path },
                UseShellExecute = true,
                DisplayCommand = $"explorer.exe {path}",
            };
        }

        EnsureFileExists(path);
        return new LaunchPlan
        {
            FileName = path,
            RawArguments = item.Args,
            WorkingDirectory = item.WorkingDir ?? Path.GetDirectoryName(path),
            UseShellExecute = true,
            DisplayCommand = Join(Quoting.WindowsArgument(path), item.Args),
        };
    }

    private static LaunchPlan BuildFolder(ItemConfig item)
    {
        var path = item.Path!;
        if (!Directory.Exists(path))
        {
            throw new LaunchException($"資料夾不存在：{path}");
        }

        return new LaunchPlan
        {
            FileName = "explorer.exe",
            Arguments = new[] { path },
            UseShellExecute = true,
            DisplayCommand = $"explorer.exe {Quoting.WindowsArgument(path)}",
        };
    }

    private static LaunchPlan BuildUrl(ItemConfig item, LaunchContext context)
    {
        var url = item.Url!.Trim();

        // 設定載入時已檢查過；啟動前再檢查一次，避免繞過 ConfigLoader 的呼叫端（SEC-01）
        if (UrlPolicy.Check(url, context.Settings.AllowedUrlSchemes) is { } problem)
        {
            throw new LaunchException($"無法開啟網址：{problem}");
        }

        var browser = item.Browser ?? context.Settings.Browser;

        if (string.Equals(browser, "edge", StringComparison.OrdinalIgnoreCase) && context.Tools.Edge is not null)
        {
            var args = new List<string>();
            var profile = item.Profile ?? context.Settings.EdgeProfile;

            // 載入設定時已檢查過；啟動前再檢查一次（SEC-08）
            if (!UrlPolicy.IsValidBrowserProfile(profile))
            {
                throw new LaunchException($"Edge profile「{profile}」格式不正確（只能使用英數字、空白與 . _ -，且不能以 - 開頭）");
            }

            if (!string.IsNullOrWhiteSpace(profile))
            {
                args.Add($"--profile-directory={profile}");
            }

            // 「--」之後的內容一律視為網址，不會被當成選項（SEC-08）
            args.Add("--");
            args.Add(url);
            return new LaunchPlan
            {
                FileName = context.Tools.Edge,
                Arguments = args,
                UseShellExecute = true,
                DisplayCommand = Join("msedge", Quoting.WindowsArguments(args)),
            };
        }

        // 系統預設瀏覽器
        return new LaunchPlan
        {
            FileName = url,
            UseShellExecute = true,
            DisplayCommand = url,
        };
    }

    // ── 編輯器 ─────────────────────────────────────────────

    private static LaunchPlan BuildVsCode(ItemConfig item, LaunchContext context)
    {
        var path = item.Path!;
        if (!Directory.Exists(path) && !File.Exists(path))
        {
            throw new LaunchException($"路徑不存在：{path}");
        }

        // 找不到 Code.exe 時退回 PATH 上的 code 指令
        var code = context.Tools.VsCode ?? "code";
        return new LaunchPlan
        {
            FileName = code,
            Arguments = new[] { path },
            RawArguments = item.Args,
            UseShellExecute = true,
            DisplayCommand = Join($"code {Quoting.WindowsArgument(path)}", item.Args),
        };
    }

    private static LaunchPlan BuildVisualStudio(ItemConfig item)
    {
        var path = item.Path!;
        EnsureFileExists(path);

        // 交給檔案關聯開啟，會用 .sln 對應的 Visual Studio 版本
        return new LaunchPlan
        {
            FileName = path,
            UseShellExecute = true,
            DisplayCommand = path,
        };
    }

    // ── 腳本與終端機 ───────────────────────────────────────

    private static LaunchPlan BuildScript(ItemConfig item, IReadOnlyDictionary<string, string> values, LaunchContext context)
    {
        var path = item.Path!;
        EnsureFileExists(path);

        var shell = ResolveShell(item);
        var command = BuildScriptCommand(path, shell, item.Params, values, item.Args, context.Settings.ExecutionPolicy);
        // 預覽與 log 用的版本：sensitive 參數換成 ***（SEC-05）
        var display = BuildScriptCommand(path, shell, item.Params, values, item.Args, context.Settings.ExecutionPolicy, maskSensitive: true);
        var workingDir = item.WorkingDir ?? Path.GetDirectoryName(path)!;

        var script = new StringBuilder();
        script.AppendLine(command);

        var plan = item.Terminal
            ? InTerminal(item.Name, workingDir, script.ToString(), display, context)
            : Hidden(workingDir, script.ToString(), display, context);
        return plan with { SensitiveValues = SensitiveValuesOf(item.Params, values) };
    }

    /// <summary>
    /// 組出在 PowerShell 裡執行腳本的那一行指令。
    /// </summary>
    internal static string BuildScriptCommand(
        string path,
        string shell,
        IReadOnlyList<ParamConfig> parameters,
        IReadOnlyDictionary<string, string> values,
        string? rawArgs,
        string? executionPolicy = null,
        bool maskSensitive = false)
    {
        var parts = new List<string>();

        switch (shell)
        {
            case "powershell":
                // 指定用 Windows PowerShell 5.1 執行
                parts.Add("& powershell.exe -NoProfile");
                parts.AddRange(ExecutionPolicyArgs(executionPolicy));
                parts.Add("-File");
                parts.Add(Quoting.PowerShell(path));
                parts.AddRange(PowerShellParams(parameters, values, maskSensitive));
                break;

            case "cmd":
                // .bat/.cmd 只認位置參數：text/select 依序傳值，switch 勾選時傳 -Name
                // cmd.exe 解析批次檔引數時不認 PowerShell 的引號，含特殊字元的值直接拒絕（SEC-02）
                parts.Add("&");
                parts.Add(Quoting.PowerShell(path));
                foreach (var param in parameters)
                {
                    var value = ValueOf(param, values);
                    if (IsSwitch(param))
                    {
                        if (IsTrue(value))
                        {
                            parts.Add("-" + param.Name);
                        }
                    }
                    else if (!string.IsNullOrEmpty(value))
                    {
                        if (value.IndexOfAny(CmdUnsafeChars) >= 0)
                        {
                            throw new LaunchException($"「{param.Label ?? param.Name}」含有批次檔不安全的字元（& | < > ^ % ! \" 或換行），請移除後再執行。");
                        }

                        parts.Add(maskSensitive && param.Sensitive ? LaunchPlan.Mask : Quoting.PowerShell(value));
                    }
                }

                break;

            default:
                parts.Add("&");
                parts.Add(Quoting.PowerShell(path));
                parts.AddRange(PowerShellParams(parameters, values, maskSensitive));
                break;
        }

        if (!string.IsNullOrWhiteSpace(rawArgs))
        {
            parts.Add(rawArgs);
        }

        return string.Join(' ', parts);
    }

    private static IEnumerable<string> PowerShellParams(IReadOnlyList<ParamConfig> parameters, IReadOnlyDictionary<string, string> values, bool maskSensitive)
    {
        foreach (var param in parameters)
        {
            var value = ValueOf(param, values);
            if (IsSwitch(param))
            {
                if (IsTrue(value))
                {
                    yield return "-" + param.Name;
                }
            }
            else if (!string.IsNullOrEmpty(value))
            {
                yield return "-" + param.Name;
                yield return maskSensitive && param.Sensitive ? LaunchPlan.Mask : Quoting.PowerShell(value);
            }
        }
    }

    /// <summary>這次填入的 sensitive 參數值（空值不算）。</summary>
    private static IReadOnlyList<string> SensitiveValuesOf(IReadOnlyList<ParamConfig> parameters, IReadOnlyDictionary<string, string> values) =>
        parameters
            .Where(p => p.Sensitive && !IsSwitch(p))
            .Select(p => ValueOf(p, values))
            .Where(v => v.Length > 0)
            .ToList();

    /// <summary>
    /// 檢查必填參數；回傳第一個錯誤訊息，沒有問題則回傳 null。
    /// </summary>
    public static string? ValidateValues(IReadOnlyList<ParamConfig> parameters, IReadOnlyDictionary<string, string> values)
    {
        foreach (var param in parameters)
        {
            if (param.Required && !IsSwitch(param) && string.IsNullOrWhiteSpace(ValueOf(param, values)))
            {
                return $"「{param.Label ?? param.Name}」為必填";
            }
        }

        return null;
    }

    private static LaunchPlan BuildTerminal(ItemConfig item, LaunchContext context)
    {
        var workingDir = item.WorkingDir ?? item.Path ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        var script = new StringBuilder();
        AppendJdk(script, item.Jdk, context);
        if (!string.IsNullOrWhiteSpace(item.Command))
        {
            script.AppendLine(item.Command);
        }

        var display = item.Command ?? (item.Jdk is null ? "pwsh" : $"pwsh (JDK {item.Jdk})");
        return InTerminal(item.Name, workingDir, script.ToString(), display, context);
    }

    // ── Spring Boot ────────────────────────────────────────

    private static LaunchPlan BuildSpringBoot(ItemConfig item, IReadOnlyDictionary<string, string> values, LaunchContext context)
    {
        var project = item.Path!;
        if (!Directory.Exists(project))
        {
            throw new LaunchException($"專案資料夾不存在：{project}");
        }

        values.TryGetValue(ProfileParam, out var profile);
        if (string.IsNullOrWhiteSpace(profile))
        {
            profile = item.DefaultProfile;
        }

        var command = BuildSpringBootCommand(project, profile, item.Args);

        var script = new StringBuilder();
        AppendJdk(script, item.Jdk, context);
        script.AppendLine(command);

        return InTerminal(item.Name, project, script.ToString(), command, context);
    }

    /// <summary>
    /// 依專案內有 mvnw.cmd、gradlew.bat 或都沒有，決定啟動指令。
    /// </summary>
    internal static string BuildSpringBootCommand(string projectDir, string? profile, string? rawArgs)
    {
        var hasProfile = !string.IsNullOrWhiteSpace(profile);
        string command;

        if (File.Exists(Path.Combine(projectDir, "mvnw.cmd")))
        {
            command = "& .\\mvnw.cmd spring-boot:run";
            if (hasProfile)
            {
                command += " " + Quoting.PowerShell($"-Dspring-boot.run.profiles={profile}");
            }
        }
        else if (File.Exists(Path.Combine(projectDir, "gradlew.bat")))
        {
            command = "& .\\gradlew.bat bootRun";
            if (hasProfile)
            {
                command += " " + Quoting.PowerShell($"--args=--spring.profiles.active={profile}");
            }
        }
        else
        {
            command = "mvn spring-boot:run";
            if (hasProfile)
            {
                command += " " + Quoting.PowerShell($"-Dspring-boot.run.profiles={profile}");
            }
        }

        return Join(command, rawArgs);
    }

    // ── docker compose ─────────────────────────────────────

    private static LaunchPlan BuildCompose(ItemConfig item, IReadOnlyDictionary<string, string> values, LaunchContext context)
    {
        var (directory, file) = ResolveCompose(item);
        values.TryGetValue(ComposeActionParam, out var action);
        if (string.IsNullOrWhiteSpace(action))
        {
            action = "up -d";
        }

        // 動作會直接拼進指令，只接受固定清單（SEC-02）
        if (!ComposeActions.Contains(action))
        {
            throw new LaunchException($"不支援的 compose 動作「{action}」");
        }

        var command = "docker compose";
        if (file is not null)
        {
            command += " -f " + Quoting.PowerShell(file);
        }

        command += " " + action;
        command = Join(command, item.Args);

        var script = new StringBuilder();
        // Docker Desktop 剛啟動時 engine 還沒就緒，先等它
        script.AppendLine("$tries = 0");
        script.AppendLine("while ($true) {");
        script.AppendLine("    docker info *> $null");
        script.AppendLine("    if ($LASTEXITCODE -eq 0) { break }");
        script.AppendLine("    if ($tries -eq 0) { Write-Host '等待 Docker Engine 啟動…' -ForegroundColor Yellow }");
        script.AppendLine("    $tries++");
        script.AppendLine("    if ($tries -gt 60) { Write-Host 'Docker Engine 等待逾時，請確認 Docker Desktop 狀態。' -ForegroundColor Red; break }");
        script.AppendLine("    Start-Sleep -Seconds 3");
        script.AppendLine("}");
        script.AppendLine(command);

        return InTerminal(item.Name, directory, script.ToString(), command, context);
    }

    internal static (string Directory, string? File) ResolveCompose(ItemConfig item)
    {
        if (!string.IsNullOrWhiteSpace(item.File))
        {
            if (!File.Exists(item.File))
            {
                throw new LaunchException($"compose 檔不存在：{item.File}");
            }

            var dir = item.Path is not null && Directory.Exists(item.Path)
                ? item.Path
                : Path.GetDirectoryName(item.File)!;
            return (dir, item.File);
        }

        var path = item.Path!;
        if (File.Exists(path))
        {
            return (Path.GetDirectoryName(path)!, path);
        }

        if (!Directory.Exists(path))
        {
            throw new LaunchException($"compose 路徑不存在：{path}");
        }

        // 資料夾內有標準檔名時，交給 docker compose 自己找
        return (path, null);
    }

    // ── SSH ────────────────────────────────────────────────

    private static LaunchPlan BuildSsh(ItemConfig item, LaunchContext context)
    {
        // 設定載入時已檢查；ssh 會把 - 開頭的目的地當成選項，執行前再擋一次
        if (SshPolicy.Check(item) is { } problem)
        {
            throw new LaunchException($"無法連線：{problem}");
        }

        var command = BuildSshCommand(item);
        var script = new StringBuilder();
        if (item.IsProd)
        {
            script.AppendLine($"Write-Host {Quoting.PowerShell($"⚠ 正式環境（{item.Env}）：{item.Name}")} -ForegroundColor Red");
        }

        script.AppendLine(command);

        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return InTerminal(item.Name, home, script.ToString(), command, context, item.IsProd ? ProdTabColor : null);
    }

    /// <summary>組出 ssh 指令：ssh [-p port] [-i key] [args] [user@]host。</summary>
    internal static string BuildSshCommand(ItemConfig item)
    {
        var parts = new List<string> { "ssh" };
        if (item.Port is int port)
        {
            parts.Add("-p");
            parts.Add(port.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        if (!string.IsNullOrWhiteSpace(item.IdentityFile))
        {
            parts.Add("-i");
            parts.Add(Quoting.PowerShell(item.IdentityFile));
        }

        // 使用者自己寫的 ssh 選項（例如 -L 8080:localhost:8080），放在目的地前面
        if (!string.IsNullOrWhiteSpace(item.Args))
        {
            parts.Add(item.Args);
        }

        var destination = item.User is null ? item.Host! : $"{item.User}@{item.Host}";
        parts.Add(Quoting.PowerShell(destination));
        return string.Join(' ', parts);
    }

    // ── 共用 ───────────────────────────────────────────────

    private static void AppendJdk(StringBuilder script, string? jdk, LaunchContext context)
    {
        if (string.IsNullOrWhiteSpace(jdk))
        {
            return;
        }

        if (!int.TryParse(jdk, out var major) || !context.Jdks.TryGetValue(major, out var info))
        {
            var available = context.Jdks.Count == 0 ? "無" : string.Join(", ", context.Jdks.Keys.Order());
            throw new LaunchException($"找不到 JDK {jdk}（目前偵測到：{available}）。請確認已安裝，或在設定檔 jdks 指定路徑。");
        }

        script.AppendLine($"$env:JAVA_HOME = {Quoting.PowerShell(info.HomePath)}");
        script.AppendLine($"$env:PATH = {Quoting.PowerShell(info.BinPath + ";")} + $env:PATH");
        script.AppendLine($"Write-Host {Quoting.PowerShell($"JDK {info.Major} ({info.Version}) → {info.HomePath}")} -ForegroundColor Cyan");
    }

    private static LaunchPlan InTerminal(string title, string workingDir, string script, string display, LaunchContext context, string? tabColor = null)
    {
        if (!Directory.Exists(workingDir))
        {
            throw new LaunchException($"工作目錄不存在：{workingDir}");
        }

        var scriptFile = CreateScript(
            context,
            $"$Host.UI.RawUI.WindowTitle = {Quoting.PowerShell(title)}\n"
            + $"Set-Location -LiteralPath {Quoting.PowerShell(workingDir)}\n"
            + script);

        // -File 必須放最後，後面的參數會被當成腳本參數
        var shellArgs = new List<string> { "-NoExit", "-NoLogo" };
        shellArgs.AddRange(ExecutionPolicyArgs(context.Settings.ExecutionPolicy));
        shellArgs.Add("-File");

        if (context.Tools.WindowsTerminal is not null)
        {
            var args = new List<string>
            {
                "-w", "0", "new-tab",
                "--title", Quoting.ForWindowsTerminal(title),
                "-d", Quoting.ForWindowsTerminal(workingDir),
            };
            if (tabColor is not null)
            {
                args.Add("--tabColor");
                args.Add(tabColor);
            }

            args.Add(context.Tools.Pwsh);
            args.AddRange(shellArgs);
            args.Add(Quoting.ForWindowsTerminal(scriptFile.Path));

            return new LaunchPlan
            {
                FileName = context.Tools.WindowsTerminal,
                Arguments = args,
                WorkingDirectory = workingDir,
                DisplayCommand = display,
                Script = scriptFile,
            };
        }

        // 沒有 Windows Terminal 時，直接開一個 PowerShell 視窗
        shellArgs.Add(scriptFile.Path);
        return new LaunchPlan
        {
            FileName = context.Tools.Pwsh,
            Arguments = shellArgs,
            WorkingDirectory = workingDir,
            UseShellExecute = true,
            DisplayCommand = display,
            Script = scriptFile,
        };
    }

    private static LaunchPlan Hidden(string workingDir, string script, string display, LaunchContext context)
    {
        if (!Directory.Exists(workingDir))
        {
            throw new LaunchException($"工作目錄不存在：{workingDir}");
        }

        // 輸出會被 DevDock 讀取並寫入 log，統一用 UTF-8
        var scriptFile = CreateScript(
            context,
            "[Console]::OutputEncoding = [System.Text.Encoding]::UTF8\n"
            + "$OutputEncoding = [System.Text.Encoding]::UTF8\n"
            + script
            + "exit $LASTEXITCODE\n");

        var args = new List<string> { "-NoProfile", "-NonInteractive" };
        args.AddRange(ExecutionPolicyArgs(context.Settings.ExecutionPolicy));
        args.Add("-File");
        args.Add(scriptFile.Path);

        return new LaunchPlan
        {
            FileName = context.Tools.Pwsh,
            Arguments = args,
            WorkingDirectory = workingDir,
            RunHidden = true,
            DisplayCommand = display,
            LogOutput = context.Settings.LogScriptOutput,
            Script = scriptFile,
        };
    }

    /// <summary>產生暫存腳本（只決定路徑與內容，實際寫入由 <see cref="Launcher"/> 在啟動前處理）。</summary>
    private static ScriptFile CreateScript(LaunchContext context, string body) =>
        new(
            ScriptStore.NewPath(context.ScriptDirectory ?? ScriptStore.DefaultDirectory),
            ScriptStore.SelfDeleteLine + "\n" + body);

    /// <summary>
    /// 沒有設定 executionPolicy 時不帶參數，沿用系統的執行原則（SEC-03）。
    /// 值已在 ConfigLoader 以白名單驗證；這裡再擋一次，避免拼進指令。
    /// </summary>
    internal static IEnumerable<string> ExecutionPolicyArgs(string? policy)
    {
        if (string.IsNullOrWhiteSpace(policy))
        {
            return Array.Empty<string>();
        }

        if (!AppSettings.ExecutionPolicies.Contains(policy))
        {
            throw new LaunchException($"不支援的 executionPolicy「{policy}」");
        }

        return new[] { "-ExecutionPolicy", policy };
    }

    internal static string ResolveShell(ItemConfig item)
    {
        if (!string.IsNullOrWhiteSpace(item.Shell))
        {
            return item.Shell.ToLowerInvariant();
        }

        var ext = Path.GetExtension(item.Path ?? "").ToLowerInvariant();
        return ext is ".bat" or ".cmd" ? "cmd" : "pwsh";
    }

    private static string ValueOf(ParamConfig param, IReadOnlyDictionary<string, string> values) =>
        values.TryGetValue(param.Name, out var value) ? value : param.Default ?? "";

    private static bool IsSwitch(ParamConfig param) =>
        param.Type.Equals(ParamTypes.Switch, StringComparison.OrdinalIgnoreCase);

    private static bool IsTrue(string? value) =>
        bool.TryParse(value, out var b) && b;

    private static void EnsureFileExists(string path)
    {
        if (!File.Exists(path))
        {
            throw new LaunchException($"檔案不存在：{path}");
        }
    }

    private static string Join(string command, string? rawArgs) =>
        string.IsNullOrWhiteSpace(rawArgs) ? command : command + " " + rawArgs;
}
