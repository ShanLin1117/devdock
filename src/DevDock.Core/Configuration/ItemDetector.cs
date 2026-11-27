namespace DevDock.Core.Configuration;

/// <summary>
/// 依拖放進來的檔案或資料夾，推測項目類型並產生草稿。
/// </summary>
public static class ItemDetector
{
    public static ItemConfig Detect(string path)
    {
        var fullPath = Path.GetFullPath(path.Trim().Trim('"'));

        if (Directory.Exists(fullPath))
        {
            return DetectDirectory(fullPath);
        }

        var name = Path.GetFileNameWithoutExtension(fullPath);
        var ext = Path.GetExtension(fullPath).ToLowerInvariant();
        var fileName = Path.GetFileName(fullPath).ToLowerInvariant();

        if (ext == ".url" && TryReadInternetShortcut(fullPath) is { } url)
        {
            return new ItemConfig { Name = name, Type = ItemTypes.Url, Url = url };
        }

        if (fileName is "docker-compose.yml" or "docker-compose.yaml" or "compose.yml" or "compose.yaml")
        {
            var dirName = Path.GetFileName(Path.GetDirectoryName(fullPath)) ?? name;
            return new ItemConfig { Name = $"{dirName}（compose）", Type = ItemTypes.Compose, File = fullPath };
        }

        return ext switch
        {
            ".sln" or ".slnx" => new ItemConfig { Name = name, Type = ItemTypes.VisualStudio, Path = fullPath },
            ".code-workspace" => new ItemConfig { Name = name, Type = ItemTypes.VsCode, Path = fullPath },
            ".ps1" or ".bat" or ".cmd" => new ItemConfig { Name = name, Type = ItemTypes.Script, Path = fullPath },
            // 捷徑名稱常帶「 - 捷徑」字尾，去掉比較好看
            ".lnk" => new ItemConfig { Name = name.Replace(" - 捷徑", "").Replace(" - Shortcut", ""), Type = ItemTypes.App, Path = fullPath },
            _ => new ItemConfig { Name = name, Type = ItemTypes.App, Path = fullPath },
        };
    }

    private static ItemConfig DetectDirectory(string dir)
    {
        var name = Path.GetFileName(dir.TrimEnd('\\'));
        if (string.IsNullOrEmpty(name))
        {
            name = dir; // 磁碟根目錄
        }

        bool Has(string file) => File.Exists(Path.Combine(dir, file));

        // Spring Boot 專案（有 Maven/Gradle wrapper 或建置檔）
        if (Has("mvnw.cmd") || Has("pom.xml") || Has("gradlew.bat") || Has("build.gradle") || Has("build.gradle.kts"))
        {
            return new ItemConfig { Name = name, Type = ItemTypes.SpringBoot, Path = dir };
        }

        // 看起來是程式專案的資料夾，用 VS Code 開
        if (Directory.Exists(Path.Combine(dir, ".git")) || Has("package.json") || Directory.Exists(Path.Combine(dir, ".vscode")))
        {
            return new ItemConfig { Name = name, Type = ItemTypes.VsCode, Path = dir };
        }

        return new ItemConfig { Name = name, Type = ItemTypes.Folder, Path = dir };
    }

    /// <summary>讀取 .url 網際網路捷徑的 URL= 行。</summary>
    private static string? TryReadInternetShortcut(string path)
    {
        try
        {
            return File.ReadLines(path)
                .Select(l => l.Trim())
                .FirstOrDefault(l => l.StartsWith("URL=", StringComparison.OrdinalIgnoreCase))?[4..];
        }
        catch (IOException)
        {
            return null;
        }
    }
}
