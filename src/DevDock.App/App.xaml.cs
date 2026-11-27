using System.Threading;
using System.Windows;
using System.Windows.Threading;
using DevDock.Core.Configuration;
using DevDock.Core.Logging;
using Serilog;

namespace DevDock.App;

public partial class App : Application
{
    private const string MutexName = @"Local\DevDock.SingleInstance";
    private const string ActivateEventName = @"Local\DevDock.Activate";

    private Mutex? _mutex;
    private EventWaitHandle? _activateEvent;
    private RegisteredWaitHandle? _activateWait;
    private AppHost? _host;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // 單一實例：已經有 DevDock 在執行時，喚醒它並結束自己
        _mutex = new Mutex(initiallyOwned: true, MutexName, out var createdNew);
        if (!createdNew)
        {
            try
            {
                using var existing = EventWaitHandle.OpenExisting(ActivateEventName);
                existing.Set();
            }
            catch (WaitHandleCannotBeOpenedException)
            {
                // 另一個實例正在啟動或結束中，直接離開
            }

            _mutex.Dispose();
            _mutex = null;
            Shutdown();
            return;
        }

        var options = CommandLineOptions.Parse(e.Args);
        var paths = new AppPaths(options.ConfigPath);
        LogSetup.Initialize(paths.LogDirectory);
        Log.Information("DevDock 啟動，設定檔：{Config}", paths.ConfigPath);
        RegisterGlobalExceptionHandlers();

        _host = new AppHost(paths);
        _host.Start(showWindow: options.Show);

        _activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ActivateEventName);
        _activateWait = ThreadPool.RegisterWaitForSingleObject(
            _activateEvent,
            (_, _) => Dispatcher.BeginInvoke(() => _host?.ShowMainWindow()),
            null,
            Timeout.Infinite,
            executeOnlyOnce: false);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _activateWait?.Unregister(null);
        _activateEvent?.Dispose();
        _host?.Dispose();
        Log.Information("DevDock 結束");
        Log.CloseAndFlush();

        if (_mutex is not null)
        {
            _mutex.ReleaseMutex();
            _mutex.Dispose();
        }

        base.OnExit(e);
    }

    private void RegisterGlobalExceptionHandlers()
    {
        DispatcherUnhandledException += (_, args) =>
        {
            Log.Error(args.Exception, "UI 執行緒發生未處理的例外");
            MessageBox.Show($"發生未預期的錯誤：{args.Exception.Message}\n\n詳細內容已寫入 log。", "DevDock", MessageBoxButton.OK, MessageBoxImage.Error);
            args.Handled = true;
        };

        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            Log.Fatal(args.ExceptionObject as Exception, "發生未處理的例外，程式即將結束");

        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            Log.Error(args.Exception, "背景工作發生未處理的例外");
            args.SetObserved();
        };
    }
}

/// <summary>
/// 命令列參數：--config &lt;path&gt; 指定設定檔、--show 啟動時直接開啟主視窗。
/// </summary>
internal sealed record CommandLineOptions(string? ConfigPath, bool Show)
{
    public static CommandLineOptions Parse(string[] args)
    {
        string? config = null;
        var show = false;
        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i].ToLowerInvariant())
            {
                case "--config" when i + 1 < args.Length:
                    config = args[++i];
                    break;
                case "--show":
                    show = true;
                    break;
            }
        }

        return new CommandLineOptions(config, show);
    }
}
