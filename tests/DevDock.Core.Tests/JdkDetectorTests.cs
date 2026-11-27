using DevDock.Core.Jdk;

namespace DevDock.Core.Tests;

public class JdkDetectorTests
{
    private static string CreateJdk(TempDirectory temp, string root, string folder, string? releaseVersion)
    {
        var home = temp.CreateDirectory(Path.Combine(root, folder));
        temp.CreateFile(Path.Combine(root, folder, "bin", "java.exe"));
        if (releaseVersion is not null)
        {
            File.WriteAllText(Path.Combine(home, "release"), $"IMPLEMENTOR=\"Test\"\nJAVA_VERSION=\"{releaseVersion}\"\n");
        }

        return home;
    }

    [Fact]
    public void Detects_versions_and_picks_latest_per_major()
    {
        using var temp = new TempDirectory();
        CreateJdk(temp, "Microsoft", "jdk-17.0.9.8-hotspot", "17.0.9");
        var latest17 = CreateJdk(temp, "Microsoft", "jdk-17.0.21.102-hotspot", "17.0.21");
        var jdk21 = CreateJdk(temp, "Microsoft", "jdk-21.0.13.102-hotspot", "21.0.13");
        var jdk8 = CreateJdk(temp, "Adoptium", "jdk-8.0.472.8-hotspot", "1.8.0_472");
        temp.CreateDirectory(Path.Combine("Microsoft", "EdgeWebView")); // 不是 JDK

        var result = JdkDetector.Detect(new[] { temp.Combine("Microsoft"), temp.Combine("Adoptium"), temp.Combine("missing") });

        Assert.Equal(new[] { 8, 17, 21 }, result.Keys.Order());
        Assert.Equal(latest17, result[17].HomePath);
        Assert.Equal(jdk21, result[21].HomePath);
        Assert.Equal(jdk8, result[8].HomePath);
        Assert.Equal(Path.Combine(latest17, "bin"), result[17].BinPath);
    }

    [Fact]
    public void Falls_back_to_folder_name_without_release_file()
    {
        using var temp = new TempDirectory();
        var home = CreateJdk(temp, "Java", "jdk-25.0.5", releaseVersion: null);

        var result = JdkDetector.Detect(new[] { temp.Combine("Java") });

        Assert.Equal(home, result[25].HomePath);
    }

    [Fact]
    public void Overrides_take_precedence()
    {
        using var temp = new TempDirectory();
        CreateJdk(temp, "Microsoft", "jdk-17.0.21", "17.0.21");
        var custom = CreateJdk(temp, "custom", "my-jdk17", "17.0.1");

        var result = JdkDetector.Detect(
            new[] { temp.Combine("Microsoft") },
            new Dictionary<string, string> { ["17"] = custom });

        Assert.Equal(custom, result[17].HomePath);
    }

    [Theory]
    [InlineData("1.8.0_472", 8)]
    [InlineData("17.0.21", 17)]
    [InlineData("21", 21)]
    [InlineData("25.0.5+11", 25)]
    public void Parses_major_version(string version, int expected)
    {
        Assert.Equal(expected, JdkDetector.ParseMajor(version));
    }

    [Theory]
    [InlineData("17.0.21", "17.0.9", 1)]
    [InlineData("17.0.9", "17.0.21", -1)]
    [InlineData("17.0.21", "17.0.21", 0)]
    public void Compares_versions_numerically(string a, string b, int expected)
    {
        Assert.Equal(expected, Math.Sign(JdkDetector.CompareVersions(a, b)));
    }
}
