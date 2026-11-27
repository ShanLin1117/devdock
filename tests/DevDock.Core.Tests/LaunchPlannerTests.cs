using System.Text;
using DevDock.Core.Configuration;
using DevDock.Core.Jdk;
using DevDock.Core.Launching;

namespace DevDock.Core.Tests;

public class LaunchPlannerTests
{
    private static readonly IReadOnlyDictionary<string, string> NoValues = new Dictionary<string, string>();

    private static LaunchContext Context(string? wt = @"C:\wt.exe", IReadOnlyDictionary<int, JdkInfo>? jdks = null, AppSettings? settings = null) =>
        new(
            new ResolvedTools(wt, @"C:\pwsh.exe", @"C:\Code.exe", @"C:\Docker Desktop.exe", @"C:\msedge.exe"),
            jdks ?? new Dictionary<int, JdkInfo>(),
            settings ?? new AppSettings());

    private static string DecodeScript(LaunchPlan plan)
    {
        var index = plan.Arguments.ToList().IndexOf("-EncodedCommand");
        Assert.True(index >= 0, "沒有 -EncodedCommand 參數");
        return Encoding.Unicode.GetString(Convert.FromBase64String(plan.Arguments[index + 1]));
    }

    // ── 腳本參數 ───────────────────────────────────────────

    [Fact]
    public void Script_params_map_to_powershell_arguments()
    {
        var parameters = new List<ParamConfig>
        {
            new() { Name = "Tag", Type = "text", Required = true },
            new() { Name = "Env", Type = "select", Options = new() { "dev", "prod" } },
            new() { Name = "DryRun", Type = "switch" },
            new() { Name = "Yes", Type = "switch" },
            new() { Name = "Note", Type = "text" },
        };
        var values = new Dictionary<string, string>
        {
            ["Tag"] = "Proj_1001_v1",
            ["Env"] = "dev",
            ["DryRun"] = "true",
            ["Yes"] = "false",
            ["Note"] = "",
        };

        var command = LaunchPlanner.BuildScriptCommand(@"D:\scripts\Run Tag.ps1", "pwsh", parameters, values, null);

        Assert.Equal(@"& 'D:\scripts\Run Tag.ps1' -Tag 'Proj_1001_v1' -Env 'dev' -DryRun", command);
    }

    [Fact]
    public void Single_quotes_in_values_are_escaped()
    {
        var parameters = new List<ParamConfig> { new() { Name = "Msg", Type = "text" } };
        var values = new Dictionary<string, string> { ["Msg"] = "it's ok" };

        var command = LaunchPlanner.BuildScriptCommand(@"C:\a.ps1", "pwsh", parameters, values, null);

        Assert.Equal(@"& 'C:\a.ps1' -Msg 'it''s ok'", command);
    }

    [Fact]
    public void Default_value_is_used_when_value_missing()
    {
        var parameters = new List<ParamConfig> { new() { Name = "DryRun", Type = "switch", Default = "true" } };

        var command = LaunchPlanner.BuildScriptCommand(@"C:\a.ps1", "pwsh", parameters, NoValues, null);

        Assert.EndsWith("-DryRun", command);
    }

    [Fact]
    public void Cmd_scripts_receive_positional_values()
    {
        var parameters = new List<ParamConfig>
        {
            new() { Name = "Version", Type = "text" },
            new() { Name = "Force", Type = "switch" },
        };
        var values = new Dictionary<string, string> { ["Version"] = "17", ["Force"] = "true" };

        var command = LaunchPlanner.BuildScriptCommand(@"C:\switch-jdk.bat", "cmd", parameters, values, null);

        Assert.Equal(@"& 'C:\switch-jdk.bat' '17' -Force", command);
    }

    [Fact]
    public void Windows_powershell_uses_file_parameter()
    {
        var command = LaunchPlanner.BuildScriptCommand(@"C:\a.ps1", "powershell", Array.Empty<ParamConfig>(), NoValues, "-Verbose");

        Assert.Equal(@"& powershell.exe -NoProfile -ExecutionPolicy Bypass -File 'C:\a.ps1' -Verbose", command);
    }

    [Theory]
    [InlineData(@"C:\all-pull.bat", null, "cmd")]
    [InlineData(@"C:\all-pull.CMD", null, "cmd")]
    [InlineData(@"C:\run.ps1", null, "pwsh")]
    [InlineData(@"C:\run.ps1", "PowerShell", "powershell")]
    public void Shell_is_resolved_from_extension(string path, string? shell, string expected)
    {
        Assert.Equal(expected, LaunchPlanner.ResolveShell(new ItemConfig { Path = path, Shell = shell }));
    }

    [Fact]
    public void Required_params_are_validated()
    {
        var parameters = new List<ParamConfig> { new() { Name = "Tag", Label = "版本 Tag", Type = "text", Required = true } };

        Assert.Equal("「版本 Tag」為必填", LaunchPlanner.ValidateValues(parameters, new Dictionary<string, string> { ["Tag"] = " " }));
        Assert.Null(LaunchPlanner.ValidateValues(parameters, new Dictionary<string, string> { ["Tag"] = "v1" }));
    }

    // ── 終端機與 JDK ───────────────────────────────────────

    [Fact]
    public void Script_runs_in_windows_terminal_tab()
    {
        using var temp = new TempDirectory();
        var script = temp.CreateFile("run.ps1");
        var item = new ItemConfig { Name = "拉平;版本", Type = ItemTypes.Script, Path = script };

        var plan = LaunchPlanner.Build(item, NoValues, Context());

        Assert.Equal(@"C:\wt.exe", plan.FileName);
        Assert.Equal(new[] { "-w", "0", "new-tab", "--title", "拉平\\;版本", "-d", temp.Path, @"C:\pwsh.exe" }, plan.Arguments.Take(8));
        Assert.Contains($"& '{script}'", DecodeScript(plan));
        Assert.Equal($"& '{script}'", plan.DisplayCommand);
        Assert.False(plan.RunHidden);
    }

    [Fact]
    public void Script_falls_back_to_powershell_window_without_terminal()
    {
        using var temp = new TempDirectory();
        var script = temp.CreateFile("run.ps1");
        var item = new ItemConfig { Name = "x", Type = ItemTypes.Script, Path = script };

        var plan = LaunchPlanner.Build(item, NoValues, Context(wt: null));

        Assert.Equal(@"C:\pwsh.exe", plan.FileName);
        Assert.True(plan.UseShellExecute);
        Assert.Contains("-NoExit", plan.Arguments);
    }

    [Fact]
    public void Hidden_script_runs_without_terminal()
    {
        using var temp = new TempDirectory();
        var script = temp.CreateFile("run.ps1");
        var item = new ItemConfig { Name = "x", Type = ItemTypes.Script, Path = script, Terminal = false };

        var plan = LaunchPlanner.Build(item, NoValues, Context());

        Assert.True(plan.RunHidden);
        Assert.Equal(@"C:\pwsh.exe", plan.FileName);
        Assert.Contains("-NonInteractive", plan.Arguments);
        Assert.Contains("exit $LASTEXITCODE", DecodeScript(plan));
    }

    [Fact]
    public void Terminal_with_jdk_sets_java_home_and_path()
    {
        using var temp = new TempDirectory();
        var jdks = new Dictionary<int, JdkInfo> { [17] = new(17, "17.0.21", @"C:\jdk-17") };
        var item = new ItemConfig { Name = "Terminal (JDK 17)", Type = ItemTypes.Terminal, Jdk = "17", WorkingDir = temp.Path };

        var script = DecodeScript(LaunchPlanner.Build(item, NoValues, Context(jdks: jdks)));

        Assert.Contains(@"$env:JAVA_HOME = 'C:\jdk-17'", script);
        Assert.Contains(@"$env:PATH = 'C:\jdk-17\bin;' + $env:PATH", script);
        Assert.Contains($"Set-Location -LiteralPath '{temp.Path}'", script);
    }

    [Fact]
    public void Missing_jdk_throws_with_available_versions()
    {
        var jdks = new Dictionary<int, JdkInfo> { [8] = new(8, "1.8.0", @"C:\jdk8"), [21] = new(21, "21.0.1", @"C:\jdk21") };
        var item = new ItemConfig { Name = "t", Type = ItemTypes.Terminal, Jdk = "17", WorkingDir = Path.GetTempPath() };

        var ex = Assert.Throws<LaunchException>(() => LaunchPlanner.Build(item, NoValues, Context(jdks: jdks)));

        Assert.Contains("JDK 17", ex.Message);
        Assert.Contains("8, 21", ex.Message);
    }

    [Fact]
    public void Missing_working_directory_throws()
    {
        var item = new ItemConfig { Name = "t", Type = ItemTypes.Terminal, WorkingDir = @"Z:\does\not\exist" };

        Assert.Throws<LaunchException>(() => LaunchPlanner.Build(item, NoValues, Context()));
    }

    // ── Spring Boot ────────────────────────────────────────

    [Fact]
    public void Spring_boot_uses_maven_wrapper_with_profile()
    {
        using var temp = new TempDirectory();
        temp.CreateFile("mvnw.cmd");

        var command = LaunchPlanner.BuildSpringBootCommand(temp.Path, "local", null);

        Assert.Equal(@"& .\mvnw.cmd spring-boot:run '-Dspring-boot.run.profiles=local'", command);
    }

    [Fact]
    public void Spring_boot_uses_gradle_wrapper()
    {
        using var temp = new TempDirectory();
        temp.CreateFile("gradlew.bat");

        var command = LaunchPlanner.BuildSpringBootCommand(temp.Path, "dev", null);

        Assert.Equal(@"& .\gradlew.bat bootRun '--args=--spring.profiles.active=dev'", command);
    }

    [Fact]
    public void Spring_boot_falls_back_to_mvn_without_profile()
    {
        using var temp = new TempDirectory();

        Assert.Equal("mvn spring-boot:run", LaunchPlanner.BuildSpringBootCommand(temp.Path, null, null));
    }

    [Fact]
    public void Spring_boot_offers_profile_select_and_port_precheck()
    {
        var item = new ItemConfig
        {
            Name = "api",
            Type = ItemTypes.SpringBoot,
            Path = @"C:\api",
            Profiles = new() { "local", "dev" },
            DefaultProfile = "dev",
            Port = 8080,
        };

        var param = Assert.Single(LaunchPlanner.GetParameters(item));
        Assert.Equal(LaunchPlanner.ProfileParam, param.Name);
        Assert.Equal("dev", param.Default);
        Assert.Equal(8080, LaunchPlanner.GetPrecheck(item).Port);
    }

    [Fact]
    public void Spring_boot_plan_applies_jdk_and_profile()
    {
        using var temp = new TempDirectory();
        temp.CreateFile("mvnw.cmd");
        var jdks = new Dictionary<int, JdkInfo> { [17] = new(17, "17.0.21", @"C:\jdk-17") };
        var item = new ItemConfig { Name = "api", Type = ItemTypes.SpringBoot, Path = temp.Path, Jdk = "17" };

        var plan = LaunchPlanner.Build(item, new Dictionary<string, string> { [LaunchPlanner.ProfileParam] = "local" }, Context(jdks: jdks));
        var script = DecodeScript(plan);

        Assert.Contains("JAVA_HOME", script);
        Assert.Contains("-Dspring-boot.run.profiles=local", script);
        Assert.Equal(@"& .\mvnw.cmd spring-boot:run '-Dspring-boot.run.profiles=local'", plan.DisplayCommand);
    }

    // ── docker compose ─────────────────────────────────────

    [Fact]
    public void Compose_with_folder_uses_default_file_name()
    {
        using var temp = new TempDirectory();
        var item = new ItemConfig { Name = "db", Type = ItemTypes.Compose, Path = temp.Path };

        var plan = LaunchPlanner.Build(item, new Dictionary<string, string> { [LaunchPlanner.ComposeActionParam] = "down" }, Context());

        Assert.Equal("docker compose down", plan.DisplayCommand);
        Assert.Contains("docker info", DecodeScript(plan));
        Assert.True(LaunchPlanner.GetPrecheck(item).RequiresDocker);
    }

    [Fact]
    public void Compose_with_file_passes_f_option()
    {
        using var temp = new TempDirectory();
        var file = temp.CreateFile(Path.Combine("docker", "compose.local.yml"));
        var item = new ItemConfig { Name = "db", Type = ItemTypes.Compose, File = file };

        var plan = LaunchPlanner.Build(item, NoValues, Context());

        Assert.Equal($"docker compose -f '{file}' up -d", plan.DisplayCommand);
        Assert.Equal(Path.GetDirectoryName(file), plan.WorkingDirectory);
    }

    // ── 一般項目 ───────────────────────────────────────────

    [Fact]
    public void Store_app_opens_through_explorer()
    {
        var item = new ItemConfig { Name = "Claude", Type = ItemTypes.App, Path = @"shell:AppsFolder\Claude_pzs8sxrjxfjjc!Claude" };

        var plan = LaunchPlanner.Build(item, NoValues, Context());

        Assert.Equal("explorer.exe", plan.FileName);
        Assert.Equal(@"shell:AppsFolder\Claude_pzs8sxrjxfjjc!Claude", plan.BuildArgumentString());
    }

    [Fact]
    public void App_keeps_raw_arguments()
    {
        using var temp = new TempDirectory();
        var exe = temp.CreateFile("tool.exe");
        var item = new ItemConfig { Name = "t", Type = ItemTypes.App, Path = exe, Args = "--profile \"work dev\"" };

        var plan = LaunchPlanner.Build(item, NoValues, Context());

        Assert.Equal("--profile \"work dev\"", plan.BuildArgumentString());
        Assert.True(plan.UseShellExecute);
    }

    [Fact]
    public void Missing_app_throws()
    {
        var item = new ItemConfig { Name = "t", Type = ItemTypes.App, Path = @"Z:\nope.exe" };

        Assert.Throws<LaunchException>(() => LaunchPlanner.Build(item, NoValues, Context()));
    }

    [Fact]
    public void Url_uses_edge_profile_when_configured()
    {
        var item = new ItemConfig { Name = "GitLab", Type = ItemTypes.Url, Url = "http://gitlab.local", Profile = "Profile 1" };
        var settings = new AppSettings { Browser = "edge" };

        var plan = LaunchPlanner.Build(item, NoValues, Context(settings: settings));

        Assert.Equal(@"C:\msedge.exe", plan.FileName);
        Assert.Equal("\"--profile-directory=Profile 1\" http://gitlab.local", plan.BuildArgumentString());
    }

    [Fact]
    public void Url_uses_default_browser_by_default()
    {
        var item = new ItemConfig { Name = "GitHub", Type = ItemTypes.Url, Url = "https://github.com" };

        var plan = LaunchPlanner.Build(item, NoValues, Context());

        Assert.Equal("https://github.com", plan.FileName);
        Assert.True(plan.UseShellExecute);
    }

    [Fact]
    public void Vscode_opens_folder_with_code_exe()
    {
        using var temp = new TempDirectory();
        var item = new ItemConfig { Name = "p", Type = ItemTypes.VsCode, Path = temp.Path };

        var plan = LaunchPlanner.Build(item, NoValues, Context());

        Assert.Equal(@"C:\Code.exe", plan.FileName);
        Assert.Equal(new[] { temp.Path }, plan.Arguments);
    }

    // ── 跳脫 ───────────────────────────────────────────────

    [Theory]
    [InlineData("simple", "simple")]
    [InlineData("has space", "\"has space\"")]
    [InlineData("", "\"\"")]
    [InlineData("say \"hi\"", "\"say \\\"hi\\\"\"")]
    [InlineData(@"C:\dir with space\", "\"C:\\dir with space\\\\\"")]
    public void Windows_arguments_are_quoted(string input, string expected)
    {
        Assert.Equal(expected, Quoting.WindowsArgument(input));
    }
}
