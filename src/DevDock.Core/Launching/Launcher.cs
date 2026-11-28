using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using Serilog;

namespace DevDock.Core.Launching;

public sealed record HiddenRunResult(int ExitCode, string OutputTail);

/// <summary>
/// 執行 <see cref="LaunchPlan"/>。
/// </summary>
public static class Launcher
{
    /// <summary>
    /// 啟動並立即返回（一般程式、終端機分頁）。
    /// </summary>
    public static void Start(LaunchPlan plan)
    {
        var psi = CreateStartInfo(plan);
        Log.Information("啟動：{FileName} {Arguments}（{Display}）", plan.FileName, psi.Arguments, plan.DisplayCommand);
        WriteScript(plan);

        try
        {
            using var _ = Process.Start(psi);
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            // 使用者在 UAC 視窗按了「否」
            DeleteScript(plan);
            throw new LaunchException("已取消（未允許以系統管理員身分執行）。");
        }
        catch (Win32Exception ex)
        {
            DeleteScript(plan);
            throw new LaunchException($"無法啟動 {plan.FileName}：{ex.Message}");
        }
    }

    /// <summary>
    /// 在背景執行並等待結束，回傳結束碼與最後幾行輸出。
    /// </summary>
    public static async Task<HiddenRunResult> RunHiddenAsync(LaunchPlan plan, CancellationToken cancellationToken = default)
    {
        var psi = CreateStartInfo(plan);
        psi.UseShellExecute = false;
        psi.CreateNoWindow = true;
        psi.RedirectStandardOutput = true;
        psi.RedirectStandardError = true;
        psi.StandardOutputEncoding = Encoding.UTF8;
        psi.StandardErrorEncoding = Encoding.UTF8;

        Log.Information("背景執行：{Display}", plan.DisplayCommand);

        var tail = new Queue<string>();
        void Collect(string? line)
        {
            if (line is null)
            {
                return;
            }

            line = plan.MaskSensitive(line);
            if (plan.LogOutput)
            {
                Log.Information("  | {Line}", line);
            }

            lock (tail)
            {
                tail.Enqueue(line);
                while (tail.Count > 5)
                {
                    tail.Dequeue();
                }
            }
        }

        using var process = new Process { StartInfo = psi };
        process.OutputDataReceived += (_, e) => Collect(e.Data);
        process.ErrorDataReceived += (_, e) => Collect(e.Data);
        WriteScript(plan);

        try
        {
            process.Start();
        }
        catch (Win32Exception ex)
        {
            DeleteScript(plan);
            throw new LaunchException($"無法啟動 {plan.FileName}：{ex.Message}");
        }

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        await process.WaitForExitAsync(cancellationToken);

        Log.Information("背景執行結束，結束碼 {ExitCode}：{Display}", process.ExitCode, plan.DisplayCommand);
        lock (tail)
        {
            return new HiddenRunResult(process.ExitCode, string.Join(Environment.NewLine, tail));
        }
    }

    private static ProcessStartInfo CreateStartInfo(LaunchPlan plan)
    {
        var psi = new ProcessStartInfo
        {
            FileName = plan.FileName,
            Arguments = plan.BuildArgumentString(),
            UseShellExecute = plan.UseShellExecute,
        };

        if (!string.IsNullOrWhiteSpace(plan.WorkingDirectory) && Directory.Exists(plan.WorkingDirectory))
        {
            psi.WorkingDirectory = plan.WorkingDirectory;
        }

        return psi;
    }

    /// <summary>pwsh -File 要執行的腳本在啟動前寫入；腳本開頭會自己刪掉檔案。</summary>
    private static void WriteScript(LaunchPlan plan)
    {
        if (plan.Script is null)
        {
            return;
        }

        try
        {
            ScriptStore.Write(plan.Script);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new LaunchException($"無法建立啟動腳本：{ex.Message}");
        }
    }

    /// <summary>程序沒有啟動成功時，腳本不會自己刪除，這裡代為清掉。</summary>
    private static void DeleteScript(LaunchPlan plan)
    {
        if (plan.Script is null)
        {
            return;
        }

        try
        {
            File.Delete(plan.Script.Path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warning(ex, "無法刪除啟動腳本 {Path}", plan.Script.Path);
        }
    }
}
