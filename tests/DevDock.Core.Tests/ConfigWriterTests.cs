using DevDock.Core.Configuration;

namespace DevDock.Core.Tests;

public class ConfigWriterTests
{
    private static ItemConfig App(string name, string path = @"C:\tool.exe") => new() { Name = name, Type = ItemTypes.App, Path = path };

    private static DevDockConfig ParseOk(string yaml)
    {
        var result = ConfigLoader.Parse(yaml);
        Assert.True(result.Success, result.Error + "\n" + yaml);
        Assert.Empty(result.Warnings);
        return result.Config!;
    }

    [Fact]
    public void Appends_to_existing_category_and_keeps_comments()
    {
        const string yaml = """
            # 我的設定
            categories:
              - name: 開發工具
                items:
                  - name: VS Code   # 編輯器
                    type: app
                    path: C:\code.exe

              - name: 網站
                items:
                  - { name: GitHub, type: url, url: https://github.com }
            """;

        var updated = ConfigWriter.AddItem(yaml, "開發工具", App("Postman"));
        var config = ParseOk(updated);

        Assert.Contains("# 我的設定", updated);
        Assert.Contains("# 編輯器", updated);
        Assert.Equal(new[] { "VS Code", "Postman" }, config.Categories[0].Items.Select(i => i.Name));
        Assert.Single(config.Categories[1].Items);
    }

    [Fact]
    public void Creates_new_category_at_end()
    {
        const string yaml = """
            categories:
              - name: 開發工具
                items:
                  - { name: VS Code, type: app, path: C:\code.exe }
            """;

        var config = ParseOk(ConfigWriter.AddItem(yaml, "後端系統", App("adm-main")));

        Assert.Equal(new[] { "開發工具", "後端系統" }, config.Categories.Select(c => c.Name));
        Assert.Equal("adm-main", config.Categories[1].Items.Single().Name);
    }

    [Fact]
    public void New_category_goes_before_following_top_level_key()
    {
        const string yaml = """
            categories:
              - name: A
                items: []
            commonPorts: [8080]
            """;

        var config = ParseOk(ConfigWriter.AddItem(yaml, "B", App("x")));

        Assert.Equal(new[] { "A", "B" }, config.Categories.Select(c => c.Name));
        Assert.Equal(new[] { 8080 }, config.CommonPorts);
    }

    [Fact]
    public void Replaces_empty_flow_items()
    {
        const string yaml = """
            categories:
              - name: Spring Boot
                items: []   # 之後補上
                  # - name: 範例
                  #   type: springboot
              - name: 網站
                items: []
            """;

        var updated = ConfigWriter.AddItem(yaml, "Spring Boot", new ItemConfig
        {
            Name = "my-api",
            Type = ItemTypes.SpringBoot,
            Path = @"D:\api",
            Jdk = "17",
            Profiles = new() { "local", "dev" },
            Port = 8080,
        });
        var config = ParseOk(updated);

        var item = config.Categories[0].Items.Single();
        Assert.Equal(new[] { "local", "dev" }, item.Profiles);
        Assert.Equal(8080, item.Port);
        Assert.Contains("# 之後補上", updated);
    }

    [Fact]
    public void Creates_categories_section_when_missing()
    {
        var config = ParseOk(ConfigWriter.AddItem("settings:\n  browser: edge\n", "工具", App("x")));

        Assert.Equal("edge", config.Settings.Browser);
        Assert.Equal("工具", config.Categories.Single().Name);
    }

    [Fact]
    public void Works_on_empty_categories_flow()
    {
        var config = ParseOk(ConfigWriter.AddItem("categories: []\n", "工具", App("x")));

        Assert.Single(config.Categories);
    }

    [Fact]
    public void Quotes_special_characters()
    {
        var item = new ItemConfig
        {
            Name = "It's: #1",
            Type = ItemTypes.Terminal,
            Command = "& \"$env:APPDATA\\npm\\claude.cmd\"",
            WorkingDir = @"D:\notes",
            Terminal = true,
        };

        var config = ParseOk(ConfigWriter.AddItem("categories: []\n", "終端機", item));

        var parsed = config.Categories[0].Items[0];
        Assert.Equal("It's: #1", parsed.Name);
        Assert.Equal(item.Command, parsed.Command);
        Assert.Equal(item.WorkingDir, parsed.WorkingDir);
    }

    [Fact]
    public void Matches_quoted_category_names()
    {
        const string yaml = "categories:\n  - name: '資料庫與 API'  # 註解\n    items:\n      - { name: SSMS, type: app, path: C:\\ssms.exe }\n";

        var config = ParseOk(ConfigWriter.AddItem(yaml, "資料庫與 API", App("DBeaver")));

        Assert.Single(config.Categories);
        Assert.Equal(2, config.Categories[0].Items.Count);
    }

    [Fact]
    public void Uses_existing_item_indentation()
    {
        const string yaml = "categories:\n- name: A\n  items:\n  - name: one\n    type: app\n    path: C:\\a.exe\n";

        var updated = ConfigWriter.AddItem(yaml, "A", App("two"));

        Assert.Contains("\n  - name: 'two'\n", updated);
        Assert.Equal(2, ParseOk(updated).Categories[0].Items.Count);
    }

    [Fact]
    public void Preserves_crlf()
    {
        var updated = ConfigWriter.AddItem("categories:\r\n  - name: A\r\n    items: []\r\n", "A", App("x"));

        Assert.DoesNotContain("\n", updated.Replace("\r\n", ""));
        Assert.Single(ParseOk(updated).Categories[0].Items);
    }

    [Fact]
    public void Adds_to_example_config_categories()
    {
        var yaml = AppPaths.ReadExampleConfig();

        foreach (var category in new[] { "開發工具", "Spring Boot", "腳本", "網站", "全新分類" })
        {
            yaml = ConfigWriter.AddItem(yaml, category, App($"新項目-{category}"));
        }

        var config = ParseOk(yaml);
        foreach (var category in new[] { "開發工具", "Spring Boot", "腳本", "網站", "全新分類" })
        {
            Assert.Contains(config.Categories.Single(c => c.Name == category).Items, i => i.Name == $"新項目-{category}");
        }
    }

    [Fact]
    public void Item_block_only_writes_set_fields()
    {
        var lines = ConfigWriter.ItemBlock(new ItemConfig { Name = "x", Type = "folder", Path = @"C:\x", Priority = 1 }, 4).ToList();

        Assert.Equal(new[] { "    - name: 'x'", "      type: folder", @"      path: 'C:\x'", "      priority: 1" }, lines);
    }
}

public class ItemDetectorTests
{
    [Theory]
    [InlineData("App.sln", ItemTypes.VisualStudio)]
    [InlineData("work.code-workspace", ItemTypes.VsCode)]
    [InlineData("run.ps1", ItemTypes.Script)]
    [InlineData("all-pull.bat", ItemTypes.Script)]
    [InlineData("tool.exe", ItemTypes.App)]
    [InlineData("docker-compose.yml", ItemTypes.Compose)]
    public void Detects_file_types(string fileName, string expected)
    {
        using var temp = new TempDirectory();
        var path = temp.CreateFile(fileName);

        Assert.Equal(expected, ItemDetector.Detect(path).Type);
    }

    [Fact]
    public void Shortcut_name_drops_suffix()
    {
        using var temp = new TempDirectory();
        var path = temp.CreateFile("Postman - 捷徑.lnk");

        var item = ItemDetector.Detect(path);

        Assert.Equal("Postman", item.Name);
        Assert.Equal(path, item.Path);
    }

    [Fact]
    public void Internet_shortcut_becomes_url()
    {
        using var temp = new TempDirectory();
        var path = temp.CreateFile("GitLab.url", "[InternetShortcut]\r\nURL=http://gitlab.local/\r\n");

        var item = ItemDetector.Detect(path);

        Assert.Equal(ItemTypes.Url, item.Type);
        Assert.Equal("http://gitlab.local/", item.Url);
    }

    [Fact]
    public void Compose_file_sets_file_field()
    {
        using var temp = new TempDirectory();
        var path = temp.CreateFile(Path.Combine("my-api", "compose.yaml"));

        var item = ItemDetector.Detect(path);

        Assert.Equal(path, item.File);
        Assert.Equal("my-api（compose）", item.Name);
    }

    [Theory]
    [InlineData("pom.xml", ItemTypes.SpringBoot)]
    [InlineData("gradlew.bat", ItemTypes.SpringBoot)]
    [InlineData("package.json", ItemTypes.VsCode)]
    [InlineData("readme.txt", ItemTypes.Folder)]
    public void Detects_directory_types(string marker, string expected)
    {
        using var temp = new TempDirectory();
        temp.CreateFile(Path.Combine("project", marker));

        var item = ItemDetector.Detect(temp.Combine("project"));

        Assert.Equal(expected, item.Type);
        Assert.Equal("project", item.Name);
    }

    [Fact]
    public void Git_repository_opens_in_vscode()
    {
        using var temp = new TempDirectory();
        temp.CreateDirectory(Path.Combine("repo", ".git"));

        Assert.Equal(ItemTypes.VsCode, ItemDetector.Detect(temp.Combine("repo")).Type);
    }
}
