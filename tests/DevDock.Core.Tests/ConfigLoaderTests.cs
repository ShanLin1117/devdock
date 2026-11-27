using DevDock.Core.Configuration;

namespace DevDock.Core.Tests;

public class ConfigLoaderTests
{
    [Fact]
    public void Example_config_loads_without_errors_or_warnings()
    {
        var yaml = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "config.example.yaml"));

        var result = ConfigLoader.Parse(yaml);

        Assert.True(result.Success, result.Error);
        Assert.Empty(result.Warnings);
        Assert.NotEmpty(result.Config!.Categories);
    }

    [Fact]
    public void Embedded_template_matches_example_file()
    {
        var file = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "config.example.yaml"));

        Assert.Equal(file, AppPaths.ReadExampleConfig());
    }

    [Fact]
    public void Syntax_error_reports_line_number()
    {
        const string yaml = """
            settings:
              startWithWindows: false
            categories:
              - name: 工具
                items:
                  - name: "未結束的字串
                    type: app
            """;

        var result = ConfigLoader.Parse(yaml);

        Assert.False(result.Success);
        Assert.NotNull(result.ErrorLine);
        Assert.Contains("行", result.Error);
    }

    [Fact]
    public void Unknown_property_is_reported_as_error()
    {
        const string yaml = """
            categories:
              - name: 工具
                items:
                  - name: VS Code
                    type: app
                    pathh: C:\code.exe
            """;

        var result = ConfigLoader.Parse(yaml);

        Assert.False(result.Success);
        Assert.Equal(6, result.ErrorLine);
    }

    [Fact]
    public void Empty_file_gives_empty_config()
    {
        var result = ConfigLoader.Parse("");

        Assert.True(result.Success);
        Assert.Empty(result.Config!.Categories);
    }

    [Fact]
    public void Invalid_items_are_skipped_with_warnings()
    {
        const string yaml = """
            categories:
              - name: 工具
                items:
                  - name: 正常
                    type: app
                    path: C:\a.exe
                  - name: 不支援
                    type: rocket
                  - name: 少路徑
                    type: folder
                  - type: app
                    path: C:\b.exe
                  - name: 選單沒選項
                    type: script
                    path: C:\x.ps1
                    params:
                      - { name: Env, type: select }
            """;

        var result = ConfigLoader.Parse(yaml);

        Assert.True(result.Success);
        var items = result.Config!.Categories[0].Items;
        Assert.Single(items);
        Assert.Equal("正常", items[0].Name);
        Assert.Equal(4, result.Warnings.Count);
    }

    [Fact]
    public void Items_are_sorted_by_priority_with_missing_last()
    {
        const string yaml = """
            categories:
              - name: 工具
                items:
                  - { name: C, type: app, path: C:\c.exe }
                  - { name: B, type: app, path: C:\b.exe, priority: 2 }
                  - { name: A, type: app, path: C:\a.exe, priority: 1 }
                  - { name: D, type: app, path: C:\d.exe }
            """;

        var items = ConfigLoader.Parse(yaml).Config!.Categories[0].Items;

        Assert.Equal(new[] { "A", "B", "C", "D" }, items.Select(i => i.Name));
    }

    [Fact]
    public void Environment_variables_are_expanded()
    {
        Environment.SetEnvironmentVariable("DEVDOCK_TEST_ROOT", @"D:\work");
        const string yaml = """
            services:
              downloadOrganizer:
                watchPath: '%DEVDOCK_TEST_ROOT%\Downloads'
            categories:
              - name: 專案
                items:
                  - name: 專案
                    type: folder
                    path: '%DEVDOCK_TEST_ROOT%\project'
            """;

        var config = ConfigLoader.Parse(yaml).Config!;

        Assert.Equal(@"D:\work\project", config.Categories[0].Items[0].Path);
        Assert.Equal(@"D:\work\Downloads", config.Services.DownloadOrganizer.WatchPath);
    }

    [Fact]
    public void Type_is_case_insensitive_and_normalized()
    {
        const string yaml = """
            categories:
              - name: 網站
                items:
                  - { name: GitHub, type: URL, url: https://github.com }
            """;

        var item = ConfigLoader.Parse(yaml).Config!.Categories[0].Items[0];

        Assert.Equal(ItemTypes.Url, item.Type);
    }

    [Fact]
    public void Unsupported_naming_style_falls_back_to_counter()
    {
        const string yaml = """
            services:
              downloadOrganizer:
                namingStyle: random
            """;

        var result = ConfigLoader.Parse(yaml);

        Assert.Equal("counter", result.Config!.Services.DownloadOrganizer.NamingStyle);
        Assert.Single(result.Warnings);
    }
}
