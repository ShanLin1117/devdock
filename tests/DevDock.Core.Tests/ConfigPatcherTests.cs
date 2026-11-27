using DevDock.Core.Configuration;

namespace DevDock.Core.Tests;

public class ConfigPatcherTests
{
    [Fact]
    public void Replaces_existing_value_and_keeps_comment()
    {
        const string yaml = "services:\n  downloadOrganizer:\n    enabled: false   # 註解\n    watchPath: D:\\Downloads\n";

        var patched = ConfigPatcher.SetDownloadOrganizerEnabled(yaml, true);

        Assert.Equal("services:\n  downloadOrganizer:\n    enabled: true   # 註解\n    watchPath: D:\\Downloads\n", patched);
    }

    [Fact]
    public void Inserts_enabled_when_missing()
    {
        const string yaml = "services:\n  downloadOrganizer:\n    watchPath: D:\\Downloads\n";

        var patched = ConfigPatcher.SetDownloadOrganizerEnabled(yaml, true);

        Assert.Equal("services:\n  downloadOrganizer:\n    enabled: true\n    watchPath: D:\\Downloads\n", patched);
    }

    [Fact]
    public void Ignores_enabled_outside_the_block()
    {
        const string yaml = """
            services:
              downloadOrganizer:
                watchPath: D:\Downloads
            other:
              enabled: true
            """;

        var patched = ConfigPatcher.SetDownloadOrganizerEnabled(yaml, false)!;

        Assert.Contains("  downloadOrganizer:\n    enabled: false\n", patched.Replace("\r\n", "\n"));
        Assert.Contains("other:\n  enabled: true", patched.Replace("\r\n", "\n"));
    }

    [Fact]
    public void Ignores_deeper_nested_enabled_keys()
    {
        const string yaml = "services:\n  downloadOrganizer:\n    typeMap:\n      enabled: [x]\n    enabled: false\n";

        var patched = ConfigPatcher.SetDownloadOrganizerEnabled(yaml, true);

        Assert.Equal("services:\n  downloadOrganizer:\n    typeMap:\n      enabled: [x]\n    enabled: true\n", patched);
    }

    [Fact]
    public void Preserves_crlf_line_endings()
    {
        const string yaml = "services:\r\n  downloadOrganizer:\r\n    enabled: true\r\n";

        var patched = ConfigPatcher.SetDownloadOrganizerEnabled(yaml, false);

        Assert.Equal("services:\r\n  downloadOrganizer:\r\n    enabled: false\r\n", patched);
    }

    [Fact]
    public void Returns_null_when_block_not_found()
    {
        Assert.Null(ConfigPatcher.SetDownloadOrganizerEnabled("settings:\n  browser: edge\n", true));
    }

    [Fact]
    public void Patched_example_config_still_parses()
    {
        var yaml = AppPaths.ReadExampleConfig();

        var patched = ConfigPatcher.SetDownloadOrganizerEnabled(yaml, true)!;
        var result = ConfigLoader.Parse(patched);

        Assert.True(result.Success, result.Error);
        Assert.True(result.Config!.Services.DownloadOrganizer.Enabled);
    }
}
