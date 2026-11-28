namespace DevDock.Core.Launching;

/// <summary>
/// 實際要啟動的程序。由 <see cref="LaunchPlanner"/> 產生、<see cref="Launcher"/> 執行。
/// </summary>
public sealed record LaunchPlan
{
    public required string FileName { get; init; }

    /// <summary>會依 Windows 規則逐一加上引號的參數。</summary>
    public IReadOnlyList<string> Arguments { get; init; } = Array.Empty<string>();

    /// <summary>使用者在設定檔寫的原始參數字串，原封不動附加在最後。</summary>
    public string? RawArguments { get; init; }

    public string? WorkingDirectory { get; init; }

    /// <summary>
    /// true：交給 Windows Shell 開啟（.lnk、網址、.sln、需要提權的 exe 等）。
    /// </summary>
    public bool UseShellExecute { get; init; }

    /// <summary>
    /// true：在背景執行並等待結束（不開視窗），完成後回報結束碼。
    /// </summary>
    public bool RunHidden { get; init; }

    /// <summary>啟動前要先寫到磁碟的腳本（pwsh -File 執行的檔案）；null 表示不需要。</summary>
    public ScriptFile? Script { get; init; }

    /// <summary>給使用者看的指令內容（例如參數表單上的預覽）；sensitive 參數已遮罩成 ***。</summary>
    public required string DisplayCommand { get; init; }

    /// <summary>這次啟動中 sensitive 參數的值；背景輸出寫進 log 或顯示前會先遮罩（SEC-05）。</summary>
    public IReadOnlyList<string> SensitiveValues { get; init; } = Array.Empty<string>();

    /// <summary>背景執行時是否把輸出逐行寫進 log（settings.logScriptOutput）。</summary>
    public bool LogOutput { get; init; } = true;

    public const string Mask = "***";

    /// <summary>把文字中出現的 sensitive 值換成 ***。</summary>
    public string MaskSensitive(string text)
    {
        // 長的先換，避免一個值是另一個值的一部分時只換掉一半
        foreach (var value in SensitiveValues.OrderByDescending(v => v.Length))
        {
            text = text.Replace(value, Mask, StringComparison.Ordinal);
        }

        return text;
    }

    public string BuildArgumentString()
    {
        var quoted = Quoting.WindowsArguments(Arguments);
        if (string.IsNullOrWhiteSpace(RawArguments))
        {
            return quoted;
        }

        return quoted.Length == 0 ? RawArguments : quoted + " " + RawArguments;
    }
}

/// <summary>
/// 啟動前需要先檢查的事項：springboot 的 port、compose 需要 Docker。
/// </summary>
public sealed record LaunchPrecheck(int? Port, bool RequiresDocker)
{
    public static readonly LaunchPrecheck None = new(null, false);

    /// <summary>啟動前要使用者確認的訊息（例如連線正式機）；null 表示不需要。</summary>
    public string? ConfirmMessage { get; init; }
}

/// <summary>
/// 設定或環境問題導致無法啟動；訊息會直接顯示給使用者。
/// </summary>
public sealed class LaunchException(string message) : Exception(message);
