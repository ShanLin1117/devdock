using DevDock.Core.Configuration;
using DevDock.Core.Downloads;
using DevDock.Core.Jdk;
using DevDock.Core.Launching;
using DevDock.Core.Security;

namespace DevDock.Core.Tests;

/// <summary>
/// 資安修補的回歸測試，編號對應 docs/security-guidelines.md 與當初的掃描報告。
/// </summary>
public class SecurityTests
{
    private static readonly string[] DefaultSchemes = { "obsidian" };

    private static LaunchContext Context(AppSettings? settings = null) =>
        new(
            new ResolvedTools(@"C:\wt.exe", @"C:\pwsh.exe", @"C:\Code.exe", @"C:\Docker Desktop.exe", @"C:\msedge.exe"),
            new Dictionary<int, JdkInfo>(),
            settings ?? new AppSettings());

    // ── SEC-01 網址協定 ────────────────────────────────────

    [Theory]
    [InlineData("https://github.com")]
    [InlineData("http://localhost:8080/swagger-ui/index.html")]
    [InlineData("obsidian://open?vault=dev-knowledge-base")]
    [InlineData("  HTTPS://Example.com  ")]
    public void Allowed_urls_pass(string url)
    {
        Assert.Null(UrlPolicy.Check(url, DefaultSchemes));
    }

    [Theory]
    [InlineData(@"file:///C:/Windows/System32/calc.exe")]
    [InlineData(@"C:\Windows\System32\calc.exe")]
    [InlineData(@"\\attacker\share\evil.exe")]
    [InlineData(@"//attacker/share/evil.exe")]
    [InlineData("ms-msdt:/id PCWDiagnostic")]
    [InlineData("search-ms:query=x&crumb=location:\\\\attacker\\share")]
    [InlineData("javascript:alert(1)")]
    [InlineData("calc.exe")]
    [InlineData("")]
    public void Dangerous_urls_are_rejected(string url)
    {
        Assert.NotNull(UrlPolicy.Check(url, DefaultSchemes));
    }

    [Fact]
    public void Blocked_scheme_cannot_be_allowed_by_config()
    {
        Assert.NotNull(UrlPolicy.Check("file:///C:/a.txt", new[] { "file" }));
        Assert.NotNull(UrlPolicy.Check("ms-msdt:/id x", new[] { "ms-msdt" }));
    }

    [Fact]
    public void Unknown_scheme_requires_allowlist()
    {
        Assert.NotNull(UrlPolicy.Check("vscode://file/C:/a", DefaultSchemes));
        Assert.Null(UrlPolicy.Check("vscode://file/C:/a", new[] { "vscode" }));
    }

    [Fact]
    public void Config_skips_url_item_with_dangerous_scheme()
    {
        const string yaml = """
            categories:
              - name: 連結
                items:
                  - name: 好的
                    type: url
                    url: https://github.com
                  - name: 壞的
                    type: url
                    url: \\attacker\share\evil.exe
            """;

        var result = ConfigLoader.Parse(yaml);

        Assert.True(result.Success, result.Error);
        Assert.Single(result.Config!.Categories[0].Items);
        Assert.Contains(result.Warnings, w => w.Contains("壞的"));
    }

    [Fact]
    public void Config_allowed_schemes_can_be_overridden()
    {
        const string yaml = """
            settings:
              allowedUrlSchemes: []
            categories:
              - name: 連結
                items:
                  - name: Obsidian
                    type: url
                    url: obsidian://open?vault=x
            """;

        var result = ConfigLoader.Parse(yaml);

        Assert.Empty(result.Config!.Categories[0].Items);
    }

    // ── SEC-08：Edge profile 驗證與參數分隔 ─────────────────

    [Theory]
    [InlineData("Default")]
    [InlineData("Profile 1")]
    [InlineData("Profile_2")]
    [InlineData(null)]
    [InlineData("")]
    public void Valid_browser_profiles_pass(string? profile)
    {
        Assert.True(UrlPolicy.IsValidBrowserProfile(profile));
    }

    [Theory]
    [InlineData("--no-sandbox")]
    [InlineData("-x")]
    [InlineData("x\"y")]
    [InlineData("a/b")]
    [InlineData(@"..\x")]
    [InlineData("a;b")]
    [InlineData("a\"--no-sandbox")]
    public void Dangerous_browser_profiles_are_rejected(string profile)
    {
        Assert.False(UrlPolicy.IsValidBrowserProfile(profile));
    }

    [Fact]
    public void Browser_profile_has_length_limit()
    {
        Assert.True(UrlPolicy.IsValidBrowserProfile(new string('a', 64)));
        Assert.False(UrlPolicy.IsValidBrowserProfile(new string('a', 65)));
    }

    [Fact]
    public void Config_skips_url_item_with_dangerous_profile()
    {
        const string yaml = """
            categories:
              - name: 連結
                items:
                  - { name: 好的, type: url, url: 'https://github.com', profile: 'Profile 1' }
                  - { name: 壞的, type: url, url: 'https://github.com', profile: '--no-sandbox' }
            """;

        var result = ConfigLoader.Parse(yaml);

        Assert.True(result.Success, result.Error);
        Assert.Equal("好的", result.Config!.Categories[0].Items.Single().Name);
        Assert.Contains(result.Warnings, w => w.Contains("壞的"));
    }

    [Fact]
    public void Config_ignores_dangerous_edge_profile_setting()
    {
        var result = ConfigLoader.Parse("settings:\n  edgeProfile: '--no-sandbox'\n");

        Assert.True(result.Success, result.Error);
        Assert.Null(result.Config!.Settings.EdgeProfile);
        Assert.Contains(result.Warnings, w => w.Contains("edgeProfile"));
    }

    [Fact]
    public void Launch_rechecks_edge_profile_even_without_config_loader()
    {
        var item = new ItemConfig { Name = "x", Type = ItemTypes.Url, Url = "https://github.com", Profile = "--no-sandbox" };

        Assert.Throws<LaunchException>(() =>
            LaunchPlanner.Build(item, new Dictionary<string, string>(), Context(new AppSettings { Browser = "edge" })));

        var fromSettings = new ItemConfig { Name = "x", Type = ItemTypes.Url, Url = "https://github.com" };
        Assert.Throws<LaunchException>(() =>
            LaunchPlanner.Build(fromSettings, new Dictionary<string, string>(), Context(new AppSettings { Browser = "edge", EdgeProfile = "-x" })));
    }

    [Fact]
    public void Edge_url_is_separated_from_options()
    {
        var item = new ItemConfig { Name = "x", Type = ItemTypes.Url, Url = "https://github.com" };

        var plan = LaunchPlanner.Build(item, new Dictionary<string, string>(), Context(new AppSettings { Browser = "edge" }));

        Assert.Equal("-- https://github.com", plan.BuildArgumentString());
    }

    [Fact]
    public void Launch_rechecks_url_even_without_config_loader()
    {
        var item = new ItemConfig { Name = "x", Type = ItemTypes.Url, Url = "file:///C:/Windows/System32/calc.exe" };

        Assert.Throws<LaunchException>(() => LaunchPlanner.Build(item, new Dictionary<string, string>(), Context()));
    }

    // ── SEC-02 參數名稱、compose 動作、批次檔參數 ───────────

    [Theory]
    [InlineData("Tag", true)]
    [InlineData("Skip-Check", true)]
    [InlineData("_x1", true)]
    [InlineData("Tag; Remove-Item C:\\", false)]
    [InlineData("Na me", false)]
    [InlineData("1st", false)]
    [InlineData("-Force", false)]
    public void Param_name_must_be_identifier(string name, bool valid)
    {
        var yaml = $$"""
            categories:
              - name: 腳本
                items:
                  - name: 測試
                    type: script
                    path: C:\a.ps1
                    params:
                      - name: '{{name}}'
                        type: text
            """;

        var result = ConfigLoader.Parse(yaml);

        Assert.Equal(valid, result.Config!.Categories[0].Items.Count == 1);
    }

    [Fact]
    public void Compose_rejects_action_outside_whitelist()
    {
        using var temp = new TempDirectory();
        temp.CreateFile("compose.yml");
        var item = new ItemConfig { Name = "db", Type = ItemTypes.Compose, Path = temp.Path };
        var values = new Dictionary<string, string> { [LaunchPlanner.ComposeActionParam] = "down; Remove-Item -Recurse C:\\" };

        Assert.Throws<LaunchException>(() => LaunchPlanner.Build(item, values, Context()));
    }

    [Theory]
    [InlineData("a & calc")]
    [InlineData("a | more")]
    [InlineData("%PATH%")]
    [InlineData("line1\nline2")]
    [InlineData("say \"hi\"")]
    public void Batch_file_rejects_cmd_metacharacters(string value)
    {
        var parameters = new List<ParamConfig> { new() { Name = "Msg", Type = "text" } };
        var values = new Dictionary<string, string> { ["Msg"] = value };

        Assert.Throws<LaunchException>(() => LaunchPlanner.BuildScriptCommand(@"C:\a.bat", "cmd", parameters, values, null));
    }

    [Fact]
    public void Batch_file_accepts_ordinary_values()
    {
        var parameters = new List<ParamConfig> { new() { Name = "Tag", Type = "text" } };
        var values = new Dictionary<string, string> { ["Tag"] = "Proj_1001_v1.2-rc" };

        var command = LaunchPlanner.BuildScriptCommand(@"C:\a.bat", "cmd", parameters, values, null);

        Assert.Equal(@"& 'C:\a.bat' 'Proj_1001_v1.2-rc'", command);
    }

    // ── SEC-04 typeMap 路徑遍歷 ─────────────────────────────

    [Theory]
    [InlineData("images", true)]
    [InlineData("文件", true)]
    [InlineData("..", false)]
    [InlineData(".", false)]
    [InlineData(@"..\..\Windows", false)]
    [InlineData("a/b", false)]
    [InlineData(@"C:\Temp", false)]
    [InlineData("name.", false)]
    [InlineData(" name", false)]
    [InlineData("", false)]
    public void Folder_name_validation(string name, bool expected)
    {
        Assert.Equal(expected, PathSafety.IsSafeFolderName(name));
    }

    [Fact]
    public void Config_drops_unsafe_type_map_keys()
    {
        const string yaml = """
            services:
              downloadOrganizer:
                typeMap:
                  images: [png]
                  '..\..\Startup': [exe]
            """;

        var result = ConfigLoader.Parse(yaml);

        var typeMap = result.Config!.Services.DownloadOrganizer.TypeMap;
        Assert.Equal(new[] { "images" }, typeMap.Keys);
        Assert.Contains(result.Warnings, w => w.Contains("typeMap"));
    }

    [Fact]
    public void Rules_ignore_unsafe_type_map_keys_when_built_directly()
    {
        var rules = new OrganizerRules(new DownloadOrganizerConfig
        {
            WatchPath = @"D:\Downloads",
            TargetPath = @"D:\Downloads\Organized",
            GroupByType = true,
            TypeMap = new() { [@"..\..\..\Users\Public"] = new() { "exe" } },
        });

        var dir = rules.GetTargetDirectory("setup.exe", new DateTime(2026, 11, 27));

        Assert.Equal(@"D:\Downloads\Organized\2026-11-27\exe", dir);
    }

    // ── SEC-03 啟動方式與執行原則 ───────────────────────────

    private static ItemConfig TerminalItem(string dir) =>
        new() { Name = "t", Type = ItemTypes.Terminal, WorkingDir = dir, Command = "java -version" };

    [Fact]
    public void Terminal_runs_script_file_instead_of_encoded_command()
    {
        using var temp = new TempDirectory();
        var context = Context() with { ScriptDirectory = temp.Combine("run") };

        var plan = LaunchPlanner.Build(TerminalItem(temp.Path), new Dictionary<string, string>(), context);

        Assert.DoesNotContain("-EncodedCommand", plan.Arguments);
        Assert.DoesNotContain("-ExecutionPolicy", plan.Arguments);
        Assert.DoesNotContain("Bypass", plan.Arguments);
        Assert.NotNull(plan.Script);
        Assert.Equal("-File", plan.Arguments[^2]);
        Assert.Equal(plan.Script.Path, plan.Arguments[^1]);
        Assert.StartsWith(temp.Combine("run") + "\\devdock-", plan.Script.Path);
        Assert.EndsWith(".ps1", plan.Script.Path);
    }

    [Fact]
    public void Hidden_script_also_uses_script_file()
    {
        using var temp = new TempDirectory();
        var script = temp.CreateFile("run.ps1");
        var item = new ItemConfig { Name = "x", Type = ItemTypes.Script, Path = script, Terminal = false };

        var plan = LaunchPlanner.Build(item, new Dictionary<string, string>(), Context());

        Assert.DoesNotContain("-EncodedCommand", plan.Arguments);
        Assert.Equal(new[] { "-NoProfile", "-NonInteractive", "-File", plan.Script!.Path }, plan.Arguments);
    }

    [Fact]
    public void Script_deletes_itself_first()
    {
        using var temp = new TempDirectory();

        var plan = LaunchPlanner.Build(TerminalItem(temp.Path), new Dictionary<string, string>(), Context());

        Assert.StartsWith(ScriptStore.SelfDeleteLine + "\n", plan.Script!.Content);
    }

    [Fact]
    public void Each_launch_gets_a_new_script_path()
    {
        using var temp = new TempDirectory();
        var item = TerminalItem(temp.Path);

        var first = LaunchPlanner.Build(item, new Dictionary<string, string>(), Context());
        var second = LaunchPlanner.Build(item, new Dictionary<string, string>(), Context());

        Assert.NotEqual(first.Script!.Path, second.Script!.Path);
    }

    [Fact]
    public void Configured_execution_policy_is_passed_before_file()
    {
        using var temp = new TempDirectory();
        var context = Context(new AppSettings { ExecutionPolicy = "RemoteSigned" });

        var plan = LaunchPlanner.Build(TerminalItem(temp.Path), new Dictionary<string, string>(), context);

        var args = plan.Arguments.ToList();
        var index = args.IndexOf("-ExecutionPolicy");
        Assert.True(index >= 0);
        Assert.Equal("RemoteSigned", args[index + 1]);
        Assert.True(index < args.IndexOf("-File"));
    }

    [Fact]
    public void Windows_powershell_script_follows_execution_policy_setting()
    {
        var command = LaunchPlanner.BuildScriptCommand(@"C:\a.ps1", "powershell", Array.Empty<ParamConfig>(), new Dictionary<string, string>(), null, "Bypass");

        Assert.Equal(@"& powershell.exe -NoProfile -ExecutionPolicy Bypass -File 'C:\a.ps1'", command);
    }

    [Theory]
    [InlineData("bypass", true)]
    [InlineData("AllSigned", true)]
    [InlineData("Bypass; calc", false)]
    [InlineData("Restricted", false)]
    public void Execution_policy_setting_is_whitelisted(string policy, bool kept)
    {
        var yaml = $$"""
            settings:
              executionPolicy: '{{policy}}'
            """;

        var result = ConfigLoader.Parse(yaml);

        Assert.Equal(kept ? policy : null, result.Config!.Settings.ExecutionPolicy);
        Assert.Equal(!kept, result.Warnings.Any(w => w.Contains("executionPolicy")));
    }

    [Fact]
    public void Launch_rechecks_execution_policy()
    {
        using var temp = new TempDirectory();
        var context = Context(new AppSettings { ExecutionPolicy = "Bypass -Command calc" });

        Assert.Throws<LaunchException>(() => LaunchPlanner.Build(TerminalItem(temp.Path), new Dictionary<string, string>(), context));
    }

    [Fact]
    public void Script_store_writes_utf8_with_bom()
    {
        using var temp = new TempDirectory();
        var path = ScriptStore.NewPath(temp.Combine("run"));

        ScriptStore.Write(new ScriptFile(path, "Write-Host '中文'"));

        var bytes = File.ReadAllBytes(path);
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes.Take(3));
        Assert.Equal("Write-Host '中文'", File.ReadAllText(path));
    }

    [Fact]
    public void Script_store_cleanup_only_removes_old_devdock_scripts()
    {
        using var temp = new TempDirectory();
        var old = temp.CreateFile("devdock-old.ps1");
        var fresh = temp.CreateFile("devdock-new.ps1");
        var other = temp.CreateFile("user-script.ps1");
        File.SetLastWriteTimeUtc(old, DateTime.UtcNow.AddHours(-2));
        File.SetLastWriteTimeUtc(other, DateTime.UtcNow.AddHours(-2));

        var deleted = ScriptStore.Cleanup(temp.Path, TimeSpan.FromHours(1));

        Assert.Equal(1, deleted);
        Assert.False(File.Exists(old));
        Assert.True(File.Exists(fresh));
        Assert.True(File.Exists(other));
    }

    // ── SEC-05 機密參數與 log ───────────────────────────────

    private static ItemConfig ScriptWithToken(string path, bool terminal = true) => new()
    {
        Name = "deploy",
        Type = ItemTypes.Script,
        Path = path,
        Terminal = terminal,
        Params = new()
        {
            new ParamConfig { Name = "Tag", Type = "text" },
            new ParamConfig { Name = "Token", Type = "text", Sensitive = true },
        },
    };

    [Fact]
    public void Sensitive_value_is_masked_in_display_but_passed_to_script()
    {
        using var temp = new TempDirectory();
        var item = ScriptWithToken(temp.CreateFile("deploy.ps1"));
        var values = new Dictionary<string, string> { ["Tag"] = "v1", ["Token"] = "s3cr3t-xyz" };

        var plan = LaunchPlanner.Build(item, values, Context());

        Assert.DoesNotContain("s3cr3t-xyz", plan.DisplayCommand);
        Assert.Contains("-Token ***", plan.DisplayCommand);
        Assert.Contains("-Tag 'v1'", plan.DisplayCommand);
        Assert.Contains("-Token 's3cr3t-xyz'", plan.Script!.Content);
        Assert.Equal(new[] { "s3cr3t-xyz" }, plan.SensitiveValues);
        Assert.DoesNotContain(plan.Arguments, a => a.Contains("s3cr3t-xyz"));
    }

    [Fact]
    public void Sensitive_value_is_masked_for_batch_files()
    {
        var parameters = new List<ParamConfig> { new() { Name = "Pwd", Type = "text", Sensitive = true } };
        var values = new Dictionary<string, string> { ["Pwd"] = "p@ss" };

        var display = LaunchPlanner.BuildScriptCommand(@"C:\a.bat", "cmd", parameters, values, null, maskSensitive: true);

        Assert.Equal(@"& 'C:\a.bat' ***", display);
    }

    [Fact]
    public void Script_output_masks_sensitive_values()
    {
        var plan = new LaunchPlan { FileName = "pwsh", DisplayCommand = "x", SensitiveValues = new[] { "abc", "abcdef" } };

        Assert.Equal("token=*** / ***", plan.MaskSensitive("token=abcdef / abc"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Hidden_script_output_logging_follows_setting(bool logOutput)
    {
        using var temp = new TempDirectory();
        var item = ScriptWithToken(temp.CreateFile("deploy.ps1"), terminal: false);

        var plan = LaunchPlanner.Build(item, new Dictionary<string, string>(), Context(new AppSettings { LogScriptOutput = logOutput }));

        Assert.Equal(logOutput, plan.LogOutput);
    }

    [Theory]
    [InlineData("{ name: Token, type: text, sensitive: true, default: abc }")]
    [InlineData("{ name: Token, type: switch, sensitive: true }")]
    public void Sensitive_param_rejects_default_and_non_text(string param)
    {
        var yaml = $$"""
            categories:
              - name: 腳本
                items:
                  - name: 測試
                    type: script
                    path: C:\a.ps1
                    params:
                      - {{param}}
            """;

        var result = ConfigLoader.Parse(yaml);

        Assert.Empty(result.Config!.Categories[0].Items);
        Assert.Contains(result.Warnings, w => w.Contains("sensitive"));
    }

    [Fact]
    public void Sensitive_text_param_without_default_is_accepted()
    {
        const string yaml = """
            categories:
              - name: 腳本
                items:
                  - name: 測試
                    type: script
                    path: C:\a.ps1
                    params:
                      - { name: Token, type: text, sensitive: true }
            """;

        var result = ConfigLoader.Parse(yaml);

        Assert.True(result.Config!.Categories[0].Items.Single().Params.Single().Sensitive);
    }

    // ── SEC-06 符號連結 ─────────────────────────────────────

    [Fact]
    public void Reparse_points_are_excluded()
    {
        var rules = new OrganizerRules(new DownloadOrganizerConfig());

        Assert.NotNull(rules.GetExcludeReason("link.pdf", 100, FileAttributes.ReparsePoint | FileAttributes.Archive));
        Assert.Null(rules.GetExcludeReason("real.pdf", 100, FileAttributes.Archive));
    }
}
