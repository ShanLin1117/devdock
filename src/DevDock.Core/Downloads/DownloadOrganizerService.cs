using System.Threading.Channels;
using DevDock.Core.Configuration;
using Serilog;

namespace DevDock.Core.Downloads;

public sealed record OrganizedFile(string Source, string Destination, bool Renamed)
{
    public string FileName => Path.GetFileName(Destination);
}

/// <summary>
/// 監控下載資料夾，把新下載的檔案搬到 targetPath\yyyy-MM-dd[\類型]\。
/// 事件在背景執行緒觸發，UI 端需自行切回 UI 執行緒。
/// </summary>
public sealed class DownloadOrganizerService : IDisposable
{
    private readonly DownloadOrganizerConfig _config;
    private readonly OrganizerRules _rules;
    private readonly Func<DateTime> _clock;
    private readonly TimeSpan _retryDelay;
    private readonly int _maxAttempts;

    private readonly object _gate = new();
    private readonly HashSet<string> _pending = new(StringComparer.OrdinalIgnoreCase);
    private Channel<string>? _queue;
    private Task? _worker;
    private CancellationTokenSource? _cts;
    private FileSystemWatcher? _watcher;

    public DownloadOrganizerService(
        DownloadOrganizerConfig config,
        Func<DateTime>? clock = null,
        TimeSpan? retryDelay = null,
        int maxAttempts = 10)
    {
        _config = config;
        _rules = new OrganizerRules(config);
        _clock = clock ?? (() => DateTime.Now);
        _retryDelay = retryDelay ?? TimeSpan.FromSeconds(1);
        _maxAttempts = maxAttempts;
    }

    public event EventHandler<OrganizedFile>? FileOrganized;

    public event EventHandler<string>? Failed;

    public bool IsRunning => _watcher is not null;

    public DownloadOrganizerConfig Config => _config;

    /// <summary>
    /// 開始監控。監控資料夾不存在時丟出 <see cref="InvalidOperationException"/>。
    /// </summary>
    public void Start()
    {
        lock (_gate)
        {
            if (_watcher is not null)
            {
                return;
            }

            if (!Directory.Exists(_config.WatchPath))
            {
                throw new InvalidOperationException($"下載資料夾不存在：{_config.WatchPath}");
            }

            Directory.CreateDirectory(_config.TargetPath);

            _cts = new CancellationTokenSource();
            _queue = Channel.CreateUnbounded<string>(new UnboundedChannelOptions { SingleReader = true });
            _worker = Task.Run(() => ProcessQueueAsync(_queue.Reader, _cts.Token));

            _watcher = CreateWatcher();
            Log.Information("下載整理已啟動：{Watch} → {Target}", _config.WatchPath, _config.TargetPath);
        }
    }

    public void Stop()
    {
        Task? worker;
        lock (_gate)
        {
            if (_watcher is null)
            {
                return;
            }

            _watcher.Dispose();
            _watcher = null;
            _queue?.Writer.TryComplete();
            _cts?.Cancel();
            worker = _worker;
            _worker = null;
            _pending.Clear();
        }

        try
        {
            worker?.Wait(TimeSpan.FromSeconds(3));
        }
        catch (AggregateException)
        {
            // 取消造成的例外，不影響停止
        }

        _cts?.Dispose();
        _cts = null;
        Log.Information("下載整理已停止");
    }

    /// <summary>
    /// 列出下載資料夾中「原本就有」且會被整理的檔案。
    /// </summary>
    public IReadOnlyList<FileInfo> GetExistingCandidates()
    {
        if (!Directory.Exists(_config.WatchPath))
        {
            return Array.Empty<FileInfo>();
        }

        return new DirectoryInfo(_config.WatchPath)
            .EnumerateFiles("*", SearchOption.TopDirectoryOnly)
            .Where(f => _rules.GetExcludeReason(f.Name, f.Length, f.Attributes) is null)
            .Where(f => !_rules.IsInsideTarget(f.FullName))
            .ToList();
    }

    /// <summary>
    /// 整理現有檔案，依每個檔案的修改日期放進對應的日期資料夾。回傳成功搬移的數量。
    /// </summary>
    public Task<int> OrganizeExistingAsync(CancellationToken cancellationToken = default) => Task.Run(() =>
    {
        var moved = 0;
        foreach (var file in GetExistingCandidates())
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                if (TryMove(file.FullName, file.LastWriteTime) is not null)
                {
                    moved++;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                Report($"無法整理 {file.Name}：{ex.Message}");
            }
        }

        Log.Information("整理現有檔案完成，共 {Count} 個", moved);
        return moved;
    }, cancellationToken);

    private FileSystemWatcher CreateWatcher()
    {
        var watcher = new FileSystemWatcher(_config.WatchPath)
        {
            IncludeSubdirectories = false,
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.Size | NotifyFilters.LastWrite,
            InternalBufferSize = 64 * 1024,
        };
        watcher.Created += (_, e) => Enqueue(e.FullPath);
        watcher.Renamed += (_, e) => Enqueue(e.FullPath); // 瀏覽器下載完成時會把 .crdownload 改名
        watcher.Changed += (_, e) => Enqueue(e.FullPath);
        watcher.Error += OnWatcherError;
        watcher.EnableRaisingEvents = true;
        return watcher;
    }

    private void OnWatcherError(object sender, ErrorEventArgs e)
    {
        Report($"資料夾監控發生錯誤，正在重新啟動：{e.GetException().Message}");
        lock (_gate)
        {
            if (_watcher is null)
            {
                return;
            }

            _watcher.Dispose();
            try
            {
                _watcher = CreateWatcher();
            }
            catch (Exception ex) when (ex is ArgumentException or IOException)
            {
                _watcher = null;
                Report($"資料夾監控無法重新啟動：{ex.Message}");
            }
        }
    }

    private void Enqueue(string path)
    {
        // 只用副檔名先過濾，避免下載中的暫存檔塞滿佇列
        if (_rules.GetExcludeReason(Path.GetFileName(path), 1, FileAttributes.Normal) is not null)
        {
            return;
        }

        lock (_gate)
        {
            if (_queue is null || !_pending.Add(path))
            {
                return;
            }

            _queue.Writer.TryWrite(path);
        }
    }

    private async Task ProcessQueueAsync(ChannelReader<string> reader, CancellationToken token)
    {
        try
        {
            await foreach (var path in reader.ReadAllAsync(token))
            {
                try
                {
                    await ProcessNewFileAsync(path, token);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    Report($"處理 {Path.GetFileName(path)} 失敗：{ex.Message}");
                }
                finally
                {
                    lock (_gate)
                    {
                        _pending.Remove(path);
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
            // 停止服務
        }
    }

    private async Task ProcessNewFileAsync(string path, CancellationToken token)
    {
        if (!await WaitUntilReadyAsync(path, token))
        {
            if (File.Exists(path))
            {
                // 仍在寫入的大檔：之後的 Changed 事件會再排入佇列，不必通知使用者
                Log.Information("檔案仍被佔用，稍後再試：{File}", Path.GetFileName(path));
            }

            return;
        }

        TryMove(path, _clock());
    }

    /// <summary>
    /// 等檔案下載完成（可以獨佔開啟）。檔案消失時回傳 false。
    /// </summary>
    private async Task<bool> WaitUntilReadyAsync(string path, CancellationToken token)
    {
        for (var attempt = 1; attempt <= _maxAttempts; attempt++)
        {
            if (!File.Exists(path))
            {
                return false;
            }

            try
            {
                using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
                {
                    return true;
                }
            }
            catch (IOException)
            {
                await Task.Delay(_retryDelay, token);
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
        }

        return false;
    }

    /// <summary>
    /// 套用排除規則並搬移；回傳搬移結果，略過時回傳 null。
    /// </summary>
    internal OrganizedFile? TryMove(string path, DateTime date)
    {
        var info = new FileInfo(path);
        if (!info.Exists || _rules.IsInsideTarget(path))
        {
            return null;
        }

        var reason = _rules.GetExcludeReason(info.Name, info.Length, info.Attributes);
        if (reason is not null)
        {
            Log.Debug("略過 {File}：{Reason}", info.Name, reason);
            return null;
        }

        var targetDir = _rules.GetTargetDirectory(info.Name, date);
        Directory.CreateDirectory(targetDir);

        // 另一個程序剛好建立同名檔案時重新計算一次
        for (var attempt = 1; ; attempt++)
        {
            var destination = _rules.GetUniquePath(targetDir, info.Name, _clock(), File.Exists);
            try
            {
                File.Move(path, destination, overwrite: false);
                var result = new OrganizedFile(path, destination, !string.Equals(Path.GetFileName(destination), info.Name, StringComparison.OrdinalIgnoreCase));
                Log.Information("已整理 {Source} → {Destination}", path, destination);
                FileOrganized?.Invoke(this, result);
                return result;
            }
            catch (IOException) when (attempt < 3 && File.Exists(destination))
            {
                // 重試
            }
        }
    }

    private void Report(string message)
    {
        Log.Warning("{Message}", message);
        Failed?.Invoke(this, message);
    }

    public void Dispose() => Stop();
}
