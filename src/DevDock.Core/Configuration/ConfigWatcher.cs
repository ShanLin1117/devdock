namespace DevDock.Core.Configuration;

/// <summary>
/// 監看設定檔變更。編輯器存檔常會觸發多次事件（或用暫存檔 rename），
/// 這裡以 debounce 合併成一次 <see cref="Changed"/>。
/// </summary>
public sealed class ConfigWatcher : IDisposable
{
    private readonly FileSystemWatcher _watcher;
    private readonly Timer _debounce;
    private readonly TimeSpan _delay;
    private bool _disposed;

    public ConfigWatcher(string configPath, TimeSpan? delay = null)
    {
        _delay = delay ?? TimeSpan.FromMilliseconds(500);
        _debounce = new Timer(_ => Changed?.Invoke(this, EventArgs.Empty), null, Timeout.Infinite, Timeout.Infinite);

        var directory = Path.GetDirectoryName(Path.GetFullPath(configPath))!;
        var fileName = Path.GetFileName(configPath);

        _watcher = new FileSystemWatcher(directory, fileName)
        {
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size | NotifyFilters.CreationTime,
        };
        _watcher.Changed += OnFileEvent;
        _watcher.Created += OnFileEvent;
        _watcher.Renamed += OnFileEvent;
        _watcher.EnableRaisingEvents = true;
    }

    public event EventHandler? Changed;

    private void OnFileEvent(object sender, FileSystemEventArgs e)
    {
        if (!_disposed)
        {
            _debounce.Change(_delay, Timeout.InfiniteTimeSpan);
        }
    }

    public void Dispose()
    {
        _disposed = true;
        _watcher.Dispose();
        _debounce.Dispose();
    }
}
