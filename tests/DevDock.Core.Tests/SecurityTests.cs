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

    // ── SEC-06 符號連結 ─────────────────────────────────────

    [Fact]
    public void Reparse_points_are_excluded()
    {
        var rules = new OrganizerRules(new DownloadOrganizerConfig());

        Assert.NotNull(rules.GetExcludeReason("link.pdf", 100, FileAttributes.ReparsePoint | FileAttributes.Archive));
        Assert.Null(rules.GetExcludeReason("real.pdf", 100, FileAttributes.Archive));
    }
}
