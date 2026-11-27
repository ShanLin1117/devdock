using System.Text.RegularExpressions;

namespace DevDock.Core.Jdk;

public sealed record JdkInfo(int Major, string Version, string HomePath)
{
    public string BinPath => Path.Combine(HomePath, "bin");
}

/// <summary>
/// 掃描常見 JDK 安裝位置，依主版本號建立對照表；同一主版本取最新版。
/// </summary>
public static partial class JdkDetector
{
    public static IReadOnlyList<string> DefaultSearchRoots()
    {
        var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        return new[]
        {
            Path.Combine(programFiles, "Eclipse Adoptium"),
            Path.Combine(programFiles, "Microsoft"),
            Path.Combine(programFiles, "Java"),
            Path.Combine(programFiles, "Zulu"),
            Path.Combine(programFiles, "Amazon Corretto"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".jdks"),
        };
    }

    /// <summary>
    /// 掃描並合併設定檔覆寫。覆寫的路徑優先於偵測結果。
    /// </summary>
    public static IReadOnlyDictionary<int, JdkInfo> Detect(
        IEnumerable<string> searchRoots,
        IReadOnlyDictionary<string, string>? overrides = null)
    {
        var found = new Dictionary<int, JdkInfo>();

        foreach (var root in searchRoots)
        {
            if (!Directory.Exists(root))
            {
                continue;
            }

            IEnumerable<string> candidates;
            try
            {
                candidates = Directory.EnumerateDirectories(root);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var dir in candidates)
            {
                var info = TryRead(dir);
                if (info is null)
                {
                    continue;
                }

                if (!found.TryGetValue(info.Major, out var existing)
                    || CompareVersions(info.Version, existing.Version) > 0)
                {
                    found[info.Major] = info;
                }
            }
        }

        if (overrides is not null)
        {
            foreach (var (key, home) in overrides)
            {
                if (!int.TryParse(key, out var major) || string.IsNullOrWhiteSpace(home))
                {
                    continue;
                }

                var info = TryRead(home);
                found[major] = info is not null && info.Major == major
                    ? info
                    : new JdkInfo(major, key, home);
            }
        }

        return found;
    }

    /// <summary>
    /// 判斷資料夾是不是 JDK（有 bin\java.exe），並從 release 檔或資料夾名稱取得版本。
    /// </summary>
    internal static JdkInfo? TryRead(string home)
    {
        if (!File.Exists(Path.Combine(home, "bin", "java.exe")))
        {
            return null;
        }

        var version = ReadReleaseVersion(home) ?? VersionFromFolderName(Path.GetFileName(home));
        if (version is null)
        {
            return null;
        }

        var major = ParseMajor(version);
        return major is null ? null : new JdkInfo(major.Value, version, home);
    }

    private static string? ReadReleaseVersion(string home)
    {
        var release = Path.Combine(home, "release");
        if (!File.Exists(release))
        {
            return null;
        }

        foreach (var line in File.ReadLines(release))
        {
            var match = ReleaseVersionLine().Match(line);
            if (match.Success)
            {
                return match.Groups[1].Value;
            }
        }

        return null;
    }

    private static string? VersionFromFolderName(string name)
    {
        var match = FolderVersion().Match(name);
        return match.Success ? match.Groups[1].Value : null;
    }

    /// <summary>
    /// "1.8.0_472" → 8；"17.0.21" → 17。
    /// </summary>
    internal static int? ParseMajor(string version)
    {
        var parts = version.Split('.', '_', '+', '-');
        if (!int.TryParse(parts[0], out var first))
        {
            return null;
        }

        if (first == 1 && parts.Length > 1 && int.TryParse(parts[1], out var second))
        {
            return second;
        }

        return first;
    }

    internal static int CompareVersions(string a, string b)
    {
        var left = NumericParts(a);
        var right = NumericParts(b);
        for (var i = 0; i < Math.Max(left.Length, right.Length); i++)
        {
            var l = i < left.Length ? left[i] : 0;
            var r = i < right.Length ? right[i] : 0;
            if (l != r)
            {
                return l.CompareTo(r);
            }
        }

        return 0;
    }

    private static int[] NumericParts(string version) =>
        NumberPattern().Matches(version).Select(m => int.TryParse(m.Value, out var n) ? n : 0).ToArray();

    [GeneratedRegex("^JAVA_VERSION=\"?([^\"]+)\"?")]
    private static partial Regex ReleaseVersionLine();

    [GeneratedRegex(@"jdk-?(\d+(?:[._]\d+)*)", RegexOptions.IgnoreCase)]
    private static partial Regex FolderVersion();

    [GeneratedRegex(@"\d+")]
    private static partial Regex NumberPattern();
}
