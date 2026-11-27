using System.Text;
using DevDock.Core.Configuration;
using DevDock.Core.Jdk;
using DevDock.Core.Launching;
using DevDock.Core.Security;
using DevDock.Core.Ssh;

namespace DevDock.Core.Tests;

public class SshTests
{
    private static readonly IReadOnlyDictionary<string, string> NoValues = new Dictionary<string, string>();

    private static LaunchContext Context() =>
        new(
            new ResolvedTools(@"C:\wt.exe", @"C:\pwsh.exe", @"C:\Code.exe", @"C:\Docker Desktop.exe", @"C:\msedge.exe"),
            new Dictionary<int, JdkInfo>(),
            new AppSettings());

    private static string DecodeScript(LaunchPlan plan)
    {
        var index = plan.Arguments.ToList().IndexOf("-EncodedCommand");
        return Encoding.Unicode.GetString(Convert.FromBase64String(plan.Arguments[index + 1]));
    }

    private static ItemConfig Ssh(string host, string? user = null) => new() { Name = "主機", Type = ItemTypes.Ssh, Host = host, User = user };

    // ── 指令組合 ───────────────────────────────────────────

    [Fact]
    public void Builds_basic_command()
    {
        Assert.Equal("ssh 'deploy@10.0.0.5'", LaunchPlanner.BuildSshCommand(Ssh("10.0.0.5", "deploy")));
        Assert.Equal("ssh 'web-01'", LaunchPlanner.BuildSshCommand(Ssh("web-01")));
    }

    [Fact]
    public void Builds_command_with_port_key_and_args()
    {
        var item = Ssh("db.local", "ops");
        item.Port = 2222;
        item.IdentityFile = @"C:\Users\me\.ssh\id ed25519";
        item.Args = "-L 5432:localhost:5432";

        Assert.Equal(@"ssh -p 2222 -i 'C:\Users\me\.ssh\id ed25519' -L 5432:localhost:5432 'ops@db.local'", LaunchPlanner.BuildSshCommand(item));
    }

    [Fact]
    public void Opens_in_terminal_tab_from_home()
    {
        var plan = LaunchPlanner.Build(Ssh("web-01", "ops"), NoValues, Context());

        Assert.Equal(@"C:\wt.exe", plan.FileName);
        Assert.DoesNotContain("--tabColor", plan.Arguments);
        Assert.Contains("ssh 'ops@web-01'", DecodeScript(plan));
        Assert.Null(LaunchPlanner.GetPrecheck(Ssh("web-01")).ConfirmMessage);
    }

    [Theory]
    [InlineData("prod")]
    [InlineData("Production")]
    public void Prod_hosts_need_confirmation_and_red_tab(string env)
    {
        var item = Ssh("erp-01");
        item.Env = env;

        var plan = LaunchPlanner.Build(item, NoValues, Context());

        Assert.NotNull(LaunchPlanner.GetPrecheck(item).ConfirmMessage);
        var index = plan.Arguments.ToList().IndexOf("--tabColor");
        Assert.True(index >= 0);
        Assert.Equal(LaunchPlanner.ProdTabColor, plan.Arguments[index + 1]);
        Assert.Contains("正式環境", DecodeScript(plan));
    }

    // ── 驗證（指令注入） ────────────────────────────────────

    [Theory]
    [InlineData("-oProxyCommand=calc.exe")]
    [InlineData("host;calc")]
    [InlineData("host name")]
    [InlineData("host'; calc; '")]
    [InlineData("$(calc)")]
    public void Unsafe_hosts_are_rejected(string host)
    {
        Assert.NotNull(SshPolicy.Check(Ssh(host)));
        Assert.Throws<LaunchException>(() => LaunchPlanner.Build(Ssh(host), NoValues, Context()));
    }

    [Theory]
    [InlineData("-oProxyCommand=calc")]
    [InlineData("a b")]
    [InlineData("root@evil")]
    public void Unsafe_users_are_rejected(string user)
    {
        Assert.NotNull(SshPolicy.Check(Ssh("web-01", user)));
    }

    [Theory]
    [InlineData("10.0.0.5")]
    [InlineData("fe80::1%eth0")]
    [InlineData("web-01.corp.local")]
    [InlineData("gitlab_upgrade")]
    public void Normal_hosts_pass(string host)
    {
        Assert.Null(SshPolicy.Check(Ssh(host, "deploy.user")));
    }

    [Fact]
    public void Loader_skips_invalid_ssh_items()
    {
        const string yaml = """
            categories:
              - name: 主機連線
                items:
                  - { name: ok, type: ssh, host: 10.0.0.5, user: ops, port: 22, env: prod }
                  - { name: bad, type: ssh, host: '-oProxyCommand=calc' }
                  - { name: noport, type: ssh, host: a, port: 70000 }
                  - { name: nohost, type: ssh }
            """;

        var result = ConfigLoader.Parse(yaml);

        Assert.Equal("ok", result.Config!.Categories[0].Items.Single().Name);
        Assert.True(result.Config.Categories[0].Items[0].IsProd);
        Assert.Equal(3, result.Warnings.Count);
    }

    [Fact]
    public void Writer_round_trips_ssh_fields()
    {
        var item = Ssh("10.0.0.5", "ops");
        item.Port = 2222;
        item.Env = "prod";
        item.IdentityFile = @"C:\keys\ops";

        var yaml = ConfigWriter.AddItem("categories: []\n", "主機連線", item);
        var parsed = ConfigLoader.Parse(yaml).Config!.Categories[0].Items.Single();

        Assert.Equal(("10.0.0.5", "ops", 2222, "prod", @"C:\keys\ops"), (parsed.Host, parsed.User, parsed.Port, parsed.Env, parsed.IdentityFile));
    }

    // ── ssh config 匯入 ────────────────────────────────────

    private const string SshConfig = """
        # 全域設定
        Host *
            ServerAliveInterval 60

        Host web-01 web-01-alias
            HostName 10.0.0.11
            User deploy
            Port 2222

        Host erp-prod 10.0.0.20
          HostName=10.0.0.20
          User ops   # 維運帳號
          IdentityFile ~/.ssh/erp

        Host gitlab.local
            HostName gitlab.local
            User git

        Host -oProxyCommand=calc
            HostName evil

        Match host 10.*
            User shouldnotapply
        """;

    [Fact]
    public void Parser_reads_hosts_and_skips_wildcards()
    {
        var entries = SshConfigParser.Parse(SshConfig.Replace("\n", "\r\n"));

        Assert.Equal(new[] { "web-01", "erp-prod", "gitlab.local", "-oProxyCommand=calc" }, entries.Select(e => e.Alias));
        var web = entries[0];
        Assert.Equal(("10.0.0.11", "deploy", 2222), (web.HostName, web.User, web.Port));
        Assert.Equal(("10.0.0.20", "ops"), (entries[1].HostName, entries[1].User));
    }

    [Fact]
    public void Importer_adds_category_marks_prod_and_skips_excluded()
    {
        var config = new DevDockConfig
        {
            Ssh = new SshSettings { ProdHosts = new() { "*-prod" }, Exclude = new() { "gitlab*" } },
            Categories = new()
            {
                new CategoryConfig
                {
                    Name = "主機連線",
                    Items = new() { new ItemConfig { Name = "手動的 erp", Type = ItemTypes.Ssh, Host = "ERP-PROD" } },
                },
            },
        };
        var warnings = new List<string>();

        SshHostImporter.Apply(config, SshConfigParser.Parse(SshConfig), warnings);

        var items = config.Categories.Single().Items;
        Assert.Equal(new[] { "手動的 erp", "web-01" }, items.Select(i => i.Name));
        Assert.Equal("deploy@10.0.0.11:2222", items[1].Description);
        Assert.True(items[1].IsImported);
        Assert.False(items[0].IsImported);
        Assert.Single(warnings); // -oProxyCommand=calc 被擋
    }

    [Fact]
    public void Importer_marks_prod_hosts()
    {
        var config = new DevDockConfig { Ssh = new SshSettings { ProdHosts = new() { "*-PROD" } } };

        SshHostImporter.Apply(config, SshConfigParser.Parse(SshConfig), new List<string>());

        var items = config.Categories.Single().Items;
        Assert.True(items.Single(i => i.Name == "erp-prod").IsProd);
        Assert.False(items.Single(i => i.Name == "web-01").IsProd);
    }

    [Fact]
    public void Importer_creates_category_when_missing()
    {
        var config = new DevDockConfig();

        SshHostImporter.Apply(config, SshConfigParser.Parse("Host a\n  HostName 1.2.3.4\n"), new List<string>());

        Assert.Equal(SshSettings.DefaultCategory, config.Categories.Single().Name);
    }

    [Fact]
    public void Imported_items_are_valid_ssh_items()
    {
        var config = new DevDockConfig();
        SshHostImporter.Apply(config, SshConfigParser.Parse(SshConfig), new List<string>());

        Assert.All(config.Categories.Single().Items, i => Assert.Null(SshPolicy.Check(i)));
    }
}
