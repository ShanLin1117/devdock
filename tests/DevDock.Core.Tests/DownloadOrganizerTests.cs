using DevDock.Core.Configuration;
using DevDock.Core.Downloads;

namespace DevDock.Core.Tests;

public class OrganizerRulesTests
{
    private static readonly DateTime Day = new(2026, 11, 27, 14, 30, 22);

    private static OrganizerRules Rules(Action<DownloadOrganizerConfig>? configure = null)
    {
        var config = new DownloadOrganizerConfig
        {
            WatchPath = @"D:\Downloads",
            TargetPath = @"D:\Downloads\Organized",
            TypeMap = new() { ["images"] = new() { "png", ".JPG" } },
        };
        configure?.Invoke(config);
        return new OrganizerRules(config);
    }

    [Fact]
    public void Groups_by_date_by_default()
    {
        Assert.Equal(@"D:\Downloads\Organized\2026-11-27", Rules().GetTargetDirectory("report.pdf", Day));
    }

    [Theory]
    [InlineData("report.PDF", @"D:\Downloads\Organized\2026-11-27\pdf")]
    [InlineData("photo.png", @"D:\Downloads\Organized\2026-11-27\images")]
    [InlineData("photo.jpg", @"D:\Downloads\Organized\2026-11-27\images")]
    [InlineData("LICENSE", @"D:\Downloads\Organized\2026-11-27\others")]
    public void Groups_by_type_when_enabled(string fileName, string expected)
    {
        var rules = Rules(c => c.GroupByType = true);

        Assert.Equal(expected, rules.GetTargetDirectory(fileName, Day));
    }

    [Theory]
    [InlineData("a.crdownload", 10, FileAttributes.Normal, true)]
    [InlineData("a.TMP", 10, FileAttributes.Normal, true)]
    [InlineData("a.pdf", 0, FileAttributes.Normal, true)]
    [InlineData("desktop.ini", 10, FileAttributes.Hidden | FileAttributes.System, true)]
    [InlineData("~$report.docx", 10, FileAttributes.Normal, true)]
    [InlineData("a.pdf", 10, FileAttributes.Normal, false)]
    public void Applies_exclude_rules(string fileName, long length, FileAttributes attributes, bool excluded)
    {
        Assert.Equal(excluded, Rules().GetExcludeReason(fileName, length, attributes) is not null);
    }

    [Fact]
    public void Counter_style_adds_number()
    {
        var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { @"T\a.pdf", @"T\a (1).pdf" };

        var path = Rules().GetUniquePath("T", "a.pdf", Day, existing.Contains);

        Assert.Equal(@"T\a (2).pdf", path);
    }

    [Fact]
    public void Timestamp_style_adds_time()
    {
        var existing = new HashSet<string> { @"T\a.pdf" };

        var path = Rules(c => c.NamingStyle = "timestamp").GetUniquePath("T", "a.pdf", Day, existing.Contains);

        Assert.Equal(@"T\a_20261127_143022.pdf", path);
    }

    [Fact]
    public void Both_style_adds_number_and_time()
    {
        var existing = new HashSet<string> { @"T\a.pdf" };

        var path = Rules(c => c.NamingStyle = "both").GetUniquePath("T", "a.pdf", Day, existing.Contains);

        Assert.Equal(@"T\a (1)_20261127_143022.pdf", path);
    }

    [Fact]
    public void Keeps_original_name_when_free()
    {
        Assert.Equal(@"T\a.pdf", Rules().GetUniquePath("T", "a.pdf", Day, _ => false));
    }

    [Fact]
    public void Detects_paths_inside_target()
    {
        var rules = Rules();

        Assert.True(rules.IsInsideTarget(@"D:\Downloads\Organized\2026-11-27\a.pdf"));
        Assert.False(rules.IsInsideTarget(@"D:\Downloads\a.pdf"));
        Assert.False(rules.IsInsideTarget(@"D:\Downloads\OrganizedOld\a.pdf"));
    }
}

public class DownloadOrganizerServiceTests
{
    private static DownloadOrganizerConfig Config(TempDirectory temp, bool groupByType = false) => new()
    {
        WatchPath = temp.CreateDirectory("Downloads"),
        TargetPath = temp.Combine("Downloads", "Organized"),
        GroupByType = groupByType,
    };

    [Fact]
    public async Task Organize_existing_uses_last_write_date()
    {
        using var temp = new TempDirectory();
        var config = Config(temp);
        var old = temp.CreateFile(Path.Combine("Downloads", "old.pdf"));
        File.SetLastWriteTime(old, new DateTime(2026, 1, 15, 9, 0, 0));
        temp.CreateFile(Path.Combine("Downloads", "skip.crdownload"));
        temp.CreateFile(Path.Combine("Downloads", "empty.txt"), "");

        using var service = new DownloadOrganizerService(config);
        Assert.Single(service.GetExistingCandidates());

        var moved = await service.OrganizeExistingAsync();

        Assert.Equal(1, moved);
        Assert.True(File.Exists(Path.Combine(config.TargetPath, "2026-01-15", "old.pdf")));
        Assert.True(File.Exists(temp.Combine("Downloads", "skip.crdownload")));
        Assert.True(File.Exists(temp.Combine("Downloads", "empty.txt")));
    }

    [Fact]
    public async Task New_file_is_moved_into_today_folder()
    {
        using var temp = new TempDirectory();
        var config = Config(temp, groupByType: true);
        var today = new DateTime(2026, 11, 27);
        using var service = new DownloadOrganizerService(config, clock: () => today, retryDelay: TimeSpan.FromMilliseconds(50));

        var organized = new TaskCompletionSource<OrganizedFile>(TaskCreationOptions.RunContinuationsAsynchronously);
        service.FileOrganized += (_, file) => organized.TrySetResult(file);
        service.Start();

        temp.CreateFile(Path.Combine("Downloads", "report.pdf"), "content");

        var result = await organized.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(Path.Combine(config.TargetPath, "2026-11-27", "pdf", "report.pdf"), result.Destination);
        Assert.False(result.Renamed);
        Assert.True(File.Exists(result.Destination));
    }

    [Fact]
    public async Task Renamed_download_is_moved_and_duplicates_get_counter()
    {
        using var temp = new TempDirectory();
        var config = Config(temp);
        var today = new DateTime(2026, 11, 27);
        temp.CreateFile(Path.Combine("Downloads", "Organized", "2026-11-27", "setup.zip"), "old");
        using var service = new DownloadOrganizerService(config, clock: () => today, retryDelay: TimeSpan.FromMilliseconds(50));

        var organized = new TaskCompletionSource<OrganizedFile>(TaskCreationOptions.RunContinuationsAsynchronously);
        service.FileOrganized += (_, file) => organized.TrySetResult(file);
        service.Start();

        // 模擬瀏覽器：先寫 .crdownload，下載完成後改名
        var partial = temp.CreateFile(Path.Combine("Downloads", "setup.zip.crdownload"), "new");
        await Task.Delay(300);
        Assert.False(organized.Task.IsCompleted);
        File.Move(partial, temp.Combine("Downloads", "setup.zip"));

        var result = await organized.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(Path.Combine(config.TargetPath, "2026-11-27", "setup (1).zip"), result.Destination);
        Assert.True(result.Renamed);
    }

    [Fact]
    public void Start_fails_when_watch_path_missing()
    {
        using var temp = new TempDirectory();
        var config = new DownloadOrganizerConfig { WatchPath = temp.Combine("missing"), TargetPath = temp.Combine("out") };
        using var service = new DownloadOrganizerService(config);

        Assert.Throws<InvalidOperationException>(service.Start);
        Assert.False(service.IsRunning);
    }
}
