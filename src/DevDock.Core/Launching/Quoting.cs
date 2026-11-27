using System.Text;

namespace DevDock.Core.Launching;

/// <summary>
/// 各種 shell 的字串跳脫規則。
/// </summary>
public static class Quoting
{
    /// <summary>PowerShell 單引號字串：內容中的 ' 要寫成 ''。</summary>
    public static string PowerShell(string value) => "'" + value.Replace("'", "''") + "'";

    /// <summary>
    /// 依 Windows CommandLineToArgvW 規則組合單一參數（用於 UseShellExecute 時的 Arguments 字串）。
    /// </summary>
    public static string WindowsArgument(string arg)
    {
        if (arg.Length > 0 && arg.IndexOfAny(new[] { ' ', '\t', '"' }) < 0)
        {
            return arg;
        }

        var sb = new StringBuilder("\"");
        var backslashes = 0;
        foreach (var c in arg)
        {
            if (c == '\\')
            {
                backslashes++;
                continue;
            }

            if (c == '"')
            {
                sb.Append('\\', backslashes * 2 + 1);
            }
            else
            {
                sb.Append('\\', backslashes);
            }

            backslashes = 0;
            sb.Append(c);
        }

        sb.Append('\\', backslashes * 2);
        sb.Append('"');
        return sb.ToString();
    }

    public static string WindowsArguments(IEnumerable<string> args) => string.Join(' ', args.Select(WindowsArgument));

    /// <summary>PowerShell -EncodedCommand 需要 UTF-16LE 的 Base64。</summary>
    public static string EncodePowerShellCommand(string script) =>
        Convert.ToBase64String(Encoding.Unicode.GetBytes(script));

    /// <summary>
    /// Windows Terminal 把 ; 當成子命令分隔符號，標題、目錄等字串要跳脫成 \;。
    /// </summary>
    public static string ForWindowsTerminal(string value) => value.Replace(";", "\\;");
}
