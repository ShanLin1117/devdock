using System.Text;

namespace DevDock.Core.Launching;

/// <summary>啟動前要寫到磁碟的 PowerShell 腳本。</summary>
public sealed record ScriptFile(string Path, string Content);

/// <summary>
/// 終端機、腳本等項目的啟動腳本暫存區（SEC-03）。
/// 以 <c>pwsh -File</c> 執行實體 .ps1，取代 <c>-EncodedCommand</c>：
/// 後者是惡意程式常見手法，在企業 EDR 上容易被攔截或觸發資安告警。
/// </summary>
public static class ScriptStore
{
    private const string Prefix = "devdock-";

    /// <summary>
    /// 腳本開頭的第一行：PowerShell 會先解析整份檔案才執行，所以可以馬上刪掉自己，不在磁碟上留下指令內容。
    /// </summary>
    public const string SelfDeleteLine = "Remove-Item -LiteralPath $PSCommandPath -Force -ErrorAction SilentlyContinue";

    /// <summary>%LOCALAPPDATA%\DevDock\run：只有目前使用者可以寫入。</summary>
    public static string DefaultDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DevDock", "run");

    /// <summary>產生不會重複、無法事先猜到的檔名。</summary>
    public static string NewPath(string directory) =>
        Path.Combine(directory, $"{Prefix}{Guid.NewGuid():N}.ps1");

    /// <summary>
    /// 寫入腳本。使用 UTF-8 含 BOM，Windows PowerShell 5.1 才能正確讀取中文。
    /// </summary>
    public static void Write(ScriptFile script)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(script.Path)!);
        File.WriteAllText(script.Path, script.Content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    /// <summary>
    /// 清掉沒被刪除的舊腳本（例如 pwsh 沒啟動成功）。只處理 DevDock 自己命名的檔案。回傳刪除的數量。
    /// </summary>
    public static int Cleanup(string directory, TimeSpan olderThan)
    {
        if (!Directory.Exists(directory))
        {
            return 0;
        }

        var cutoff = DateTime.UtcNow - olderThan;
        var deleted = 0;
        foreach (var file in new DirectoryInfo(directory).EnumerateFiles(Prefix + "*.ps1", SearchOption.TopDirectoryOnly))
        {
            if ((file.Attributes & FileAttributes.ReparsePoint) != 0 || file.LastWriteTimeUtc >= cutoff)
            {
                continue;
            }

            try
            {
                file.Delete();
                deleted++;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // 可能正被 pwsh 讀取，下次再清
            }
        }

        return deleted;
    }
}
