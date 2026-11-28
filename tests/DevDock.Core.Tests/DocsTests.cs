using System.Reflection;
using DevDock.Core.Configuration;
using DevDock.Core.Docs;

namespace DevDock.Core.Tests;

public class DocsTests
{
    [Fact]
    public void Embedded_docs_render_to_html()
    {
        var html = HelpDocs.RenderHtml(HelpDocs.ReadMarkdown(HelpDocs.ItemTypes), "說明");

        Assert.Contains("<table>", html);
        Assert.Contains("id=\"ssh-主機ssh\"", html); // 快速對照表的連結目標
        Assert.DoesNotContain("<script>", html);
    }

    [Fact]
    public void Every_item_type_has_a_section()
    {
        var markdown = HelpDocs.ReadMarkdown(HelpDocs.ItemTypes);

        foreach (var type in ItemTypes.All)
        {
            Assert.Contains($"（`{type}`）", markdown);
        }
    }

    [Fact]
    public void Scroll_target_is_json_encoded()
    {
        var html = HelpDocs.RenderHtml("## 測試（`ssh`）", "t", "ssh\"</script><script>alert(1)//");

        Assert.Contains("<script>", html);
        Assert.DoesNotContain("</script><script>alert", html);
    }

    [Fact]
    public void Raw_html_in_markdown_is_not_rendered()
    {
        var html = HelpDocs.RenderHtml("<img src=x onerror=alert(1)>", "t");

        Assert.DoesNotContain("<img", html);
    }

    [Fact]
    public void Changelog_has_entry_for_current_version()
    {
        var version = typeof(HelpDocs).Assembly.GetName().Version!.ToString(3);
        var entries = ChangelogReader.Parse(HelpDocs.ReadMarkdown(HelpDocs.Changelog));

        var current = ChangelogReader.Find(entries, version);
        Assert.NotNull(current);
        Assert.Equal(version, entries[0].Version); // 最新版本放最上面
        Assert.NotEmpty(current.Lines);
    }

    [Fact]
    public void Changelog_parser_reads_sections_and_items()
    {
        const string md = "# 更新紀錄\n\n說明\n\n## [1.2.0] - 2026-12-01\n\n### 新增\n\n- **A** 功能 `x`\n\n## [1.1.0]\n- B\n";

        var entries = ChangelogReader.Parse(md);

        Assert.Equal(new[] { "1.2.0", "1.1.0" }, entries.Select(e => e.Version));
        Assert.Equal("2026-12-01", entries[0].Date);
        Assert.Equal(new[] { "新增：", "・A 功能 x" }, entries[0].Lines);
        Assert.Null(entries[1].Date);
    }

    [Fact]
    public void Changelog_parser_skips_unreleased()
    {
        var entries = ChangelogReader.Parse("## [Unreleased]\n- 新圖示\n\n## [1.0.0] - 2026-12-01\n- A\n");

        Assert.Equal("1.0.0", entries.Single().Version);
        Assert.Equal(new[] { "・A" }, entries[0].Lines);
    }

    [Fact]
    public void Version_tracker_reports_upgrades_only()
    {
        using var temp = new TempDirectory();
        var file = temp.Combine("last-version.txt");

        Assert.Null(VersionTracker.CheckUpgrade(file, "0.3.0")); // 第一次安裝
        Assert.Null(VersionTracker.CheckUpgrade(file, "0.3.0")); // 版本沒變
        Assert.Equal("0.3.0", VersionTracker.CheckUpgrade(file, "0.4.0"));
        Assert.Null(VersionTracker.CheckUpgrade(file, "0.4.0"));
    }

    [Fact]
    public void Log_folder_is_bounded()
    {
        Assert.True(Logging.LogSetup.FileSizeLimitBytes * Logging.LogSetup.RetainedFileCount <= 200L * 1024 * 1024);
    }
}
