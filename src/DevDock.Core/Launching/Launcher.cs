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
        Log.Information("啟動：{FileName} {Arguments}（{Display}）", plan.FileName, MaskEncoded(psi.Arguments), plan.DisplayCommand);

        try
        {
            using var _ = Process.Start(psi);
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            // 使用者在 UAC 視窗按了「否」
            throw new LaunchException("已取消（未允許以系統管理員身分執行）。");
        }
        catch (Win32Exception ex)
        {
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

            Log.Information("  | {Line}", line);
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

        try
        {
            process.Start();
        }
        catch (Win32Exception ex)
        {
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

    /// <summary>log 不需要記錄整段 Base64 指令，縮短以免 log 過長。</summary>
    private static string MaskEncoded(string arguments)
    {
        const string marker = "-EncodedCommand ";
        var index = arguments.IndexOf(marker, StringComparison.Ordinal);
        return index < 0 ? arguments : arguments[..(index + marker.Length)] + "<encoded>";
    }
}
