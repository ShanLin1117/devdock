using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using DevDock.App.Services;
using DevDock.App.ViewModels;
using DevDock.App.Views;
using DevDock.Core.Configuration;
using DevDock.Core.Docker;
using DevDock.Core.Docs;
using DevDock.Core.Downloads;
using DevDock.Core.Jdk;
using DevDock.Core.Launching;
using DevDock.Core.Ports;
using DevDock.Core.Ssh;
using DevDock.Core.Startup;
using H.NotifyIcon;
using H.NotifyIcon.Core;
using Serilog;

namespace DevDock.App;

/// <summary>
/// 組合根：持有設定、系統匣、主視窗與下載整理服務，並處理項目啟動流程。
/// </summary>
internal sealed class AppHost : IShellActions, IDisposable
{
    private readonly AppPaths _paths;
    private readonly Dispatcher _dispatcher;
    private readonly MainViewModel _viewModel;
    private readonly DispatcherTimer _statusTimer;

    private DevDockConfig _config = new();
    private LaunchContext _context;
    private ConfigWatcher? _configWatcher;
    private TaskbarIcon? _tray;
    private MenuItem? _organizerMenuItem;
    private MainWindow? _window;

    private DownloadOrganizerService? _organizer;
    private string? _organizerConfigKey;
    private bool _firstLoad = true;

    public AppHost(AppPaths paths)
    {
        _paths = paths;
        _dispatcher = Dispatcher.CurrentDispatcher;
        _viewModel = new MainViewModel(this);
        _context = new LaunchContext(ToolLocator.Resolve(new ToolPathsConfig()), new Dictionary<int, JdkInfo>(), new AppSettings());

        // 主視窗開著時更新時鐘與 Docker 狀態
        _statusTimer = new DispatcherTimer(DispatcherPriority.Background, _dispatcher) { Interval = TimeSpan.FromSeconds(15) };
        _statusTimer.Tick += (_, _) => RefreshStatus();
    }

    public void Start(bool showWindow)
    {
        var sw = Stopwatch.StartNew();
        CreateTray();
        Log.Information("系統匣圖示建立完成（{Ms} ms）", sw.ElapsedMilliseconds);

        bool created;
        try
        {
            created = _paths.EnsureConfigExists();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Error(ex, "無法建立設定檔");
            Notify("無法建立設定檔", ex.Message, NotificationIcon.Error);
            created = false;
        }

        ReloadConfig();
        Log.Information("設定套用完成（{Ms} ms）", sw.ElapsedMilliseconds);

        _configWatcher = new ConfigWatcher(_paths.ConfigPath);
        _configWatcher.Changed += (_, _) => _dispatcher.BeginInvoke(ReloadConfig);

        NotifyIfUpgraded();

        // 啟動腳本平常會自己刪除；pwsh 沒啟動成功等情況留下的舊檔在這裡清掉
        ScriptStore.Cleanup(ScriptStore.DefaultDirectory, TimeSpan.FromHours(1));

        if (created)
        {
            Notify("歡迎使用 DevDock", "已建立範例設定檔。可以把程式或資料夾拖進視窗來新增項目。", NotificationIcon.Info);
        }

        if (showWindow || created)
        {
            ShowMainWindow();
            Log.Information("主視窗顯示完成（{Ms} ms）", sw.ElapsedMilliseconds);
        }
    }

    // ── 設定檔 ─────────────────────────────────────────────

    public void ReloadConfig()
    {
        var result = ConfigLoader.LoadFile(_paths.ConfigPath);
        if (!result.Success)
        {
            // 保留上一份可用的設定
            Log.Warning("設定檔載入失敗：{Error}", result.Error);
            Notify("設定檔有錯誤，維持原本的設定", result.Error!, NotificationIcon.Error);
            _viewModel.StatusText = result.Error!;
            _viewModel.ConfigHasError = true;
            _firstLoad = false;
            return;
        }

        // ~/.ssh/config 的 Host 每次載入時重新讀取，不寫回設定檔
        var warnings = result.Warnings.ToList();
        SshHostImporter.ApplyFromFile(result.Config!, warnings);
        result = result with { Warnings = warnings };

        Apply(result.Config!);

        foreach (var warning in result.Warnings)
        {
            Log.Warning("設定檔警告：{Warning}", warning);
        }

        var itemCount = _config.Categories.Sum(c => c.Items.Count);
        _viewModel.ConfigHasError = result.Warnings.Count > 0;
        _viewModel.StatusText = result.Warnings.Count == 0
            ? $"設定檔已載入 · {itemCount} 個項目 · {_paths.ConfigPath}"
            : $"設定檔已載入，{result.Warnings.Count} 個項目被略過（詳見 log）";

        if (result.Warnings.Count > 0)
        {
            Notify("設定檔有部分項目被略過", string.Join("\n", result.Warnings.Take(3)), NotificationIcon.Warning);
        }

        Log.Information("設定檔已載入：{Count} 個項目", itemCount);
        _firstLoad = false;
    }

    private void Apply(DevDockConfig config)
    {
        var sw = Stopwatch.StartNew();
        _config = config;
        var jdks = JdkDetector.Detect(JdkDetector.DefaultSearchRoots(), config.Jdks);
        var tools = ToolLocator.Resolve(config.Tools);
        var detectMs = sw.ElapsedMilliseconds;
        _context = new LaunchContext(tools, jdks, config.Settings);
        _viewModel.Load(config, _context);
        var uiMs = sw.ElapsedMilliseconds;

        ApplyStartupSetting(config.Settings.StartWithWindows);
        ApplyOrganizer(config.Services.DownloadOrganizer);
        RefreshStatus();
        Log.Information("套用設定：偵測 {Detect} ms、畫面 {Ui} ms、服務 {Total} ms", detectMs, uiMs - detectMs, sw.ElapsedMilliseconds - uiMs);
    }

    private static void ApplyStartupSetting(bool enabled)
    {
        var exe = Environment.ProcessPath;
        if (exe is null)
        {
            return;
        }

        try
        {
            if (StartupRegistration.Apply(enabled, exe))
            {
                Log.Information("開機自動啟動已{State}", enabled ? "開啟" : "關閉");
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            Log.Warning(ex, "無法設定開機自動啟動");
        }
    }

    public void OpenConfigFile()
    {
        try
        {
            Process.Start(new ProcessStartInfo(_paths.ConfigPath) { UseShellExecute = true });
        }
        catch (Win32Exception)
        {
            // .yaml 沒有關聯程式時改用 VS Code 或記事本
            var editor = _context.Tools.VsCode ?? "notepad.exe";
            Process.Start(new ProcessStartInfo(editor, Quoting.WindowsArgument(_paths.ConfigPath)) { UseShellExecute = true });
        }
    }

    // ── 說明與版本 ─────────────────────────────────────────

    private static string CurrentVersion =>
        typeof(AppHost).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";

    private static string HelpDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DevDock", "help");

    public void OpenHelp(string? type) => OpenDoc(HelpDocs.ItemTypes, type);

    public void OpenUserGuide() => OpenDoc(HelpDocs.UserGuide);

    private void OpenDoc(string name, string? scrollToType = null)
    {
        try
        {
            // 內建文件轉成 HTML 寫到本機資料夾，再交給預設瀏覽器開啟
            var path = HelpDocs.WriteHtml(HelpDirectory, name, scrollToType);
            Launcher.Start(new LaunchPlan { FileName = path, UseShellExecute = true, DisplayCommand = path });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Win32Exception or LaunchException)
        {
            Log.Warning(ex, "無法開啟說明文件 {Name}", name);
            Notify("無法開啟說明文件", ex.Message, NotificationIcon.Warning);
        }
    }

    private static ChangelogEntry? CurrentChangelog()
    {
        try
        {
            return ChangelogReader.Find(ChangelogReader.Parse(HelpDocs.ReadMarkdown(HelpDocs.Changelog)), CurrentVersion);
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    public void ShowAbout()
    {
        var dialog = new AboutDialog(CurrentVersion, CurrentChangelog(), () => OpenDoc(HelpDocs.Changelog), () => OpenHelp(null), OpenUserGuide)
        {
            Owner = _window is { IsVisible: true } ? _window : null,
        };
        dialog.ShowDialog();
    }

    /// <summary>升級後第一次啟動時，通知這一版的重點。</summary>
    private void NotifyIfUpgraded()
    {
        var stateFile = Path.Combine(Path.GetDirectoryName(_paths.LogDirectory)!, "last-version.txt");
        var previous = VersionTracker.CheckUpgrade(stateFile, CurrentVersion);
        if (previous is null)
        {
            return;
        }

        Log.Information("已從 v{Previous} 升級到 v{Current}", previous, CurrentVersion);
        var highlights = CurrentChangelog()?.Lines.Where(l => l.StartsWith('・')).Take(3) ?? Enumerable.Empty<string>();
        Notify($"DevDock 已更新到 v{CurrentVersion}", string.Join("\n", highlights) + "\n（系統匣選單「關於 DevDock」可看完整內容）", NotificationIcon.Info);
    }

    public void OpenLogFolder()
    {
        Directory.CreateDirectory(_paths.LogDirectory);
        OpenFolder(_paths.LogDirectory);
    }

    public void OpenFolder(string path)
    {
        if (!Directory.Exists(path))
        {
            Notify("資料夾不存在", path, NotificationIcon.Warning);
            return;
        }

        Process.Start(new ProcessStartInfo("explorer.exe", Quoting.WindowsArgument(path)) { UseShellExecute = true });
    }

    private void RefreshStatus()
    {
        _viewModel.UpdateClock();
        _viewModel.DockerRunning = DockerStatus.IsEngineRunning();
    }

    // ── 新增項目 ───────────────────────────────────────────

    public void AddItem(ItemConfig? draft, string? category)
    {
        var dialog = new AddItemDialog(
            draft,
            category,
            _config.Categories.Select(c => c.Name),
            _context.Jdks.Keys,
            _config.Settings.AllowedUrlSchemes,
            SaveNewItem,
            OpenHelp)
        {
            Owner = _window is { IsVisible: true } ? _window : null,
        };

        if (dialog.ShowDialog() == true)
        {
            Notify("已加入啟動台", draft?.Name ?? "新項目已寫入設定檔。", NotificationIcon.Info);
        }
    }

    /// <summary>
    /// 把項目寫回設定檔。寫入前先確認結果仍可解析，避免弄壞使用者的設定檔。
    /// </summary>
    private string? SaveNewItem(string category, ItemConfig item) =>
        EditConfig(
            yaml => ConfigWriter.AddItem(yaml, category, item),
            config => config.Categories.Any(c => c.Name == category && c.Items.Any(i => i.Name == item.Name)),
            $"已新增項目 {item.Name}（{item.Type}）到分類 {category}");

    public void SetFavorite(string category, ItemConfig item, bool favorite)
    {
        var error = EditConfig(
            yaml => ConfigWriter.SetFavorite(yaml, category, item.Name, favorite),
            config => config.Categories.Any(c => c.Name == category && c.Items.Any(i => i.Name == item.Name && i.IsFavorite == favorite)),
            $"已將 {item.Name} {(favorite ? "加入" : "移出")}常用");

        if (error is not null)
        {
            Notify("無法更新常用", error, NotificationIcon.Warning);
        }
    }

    public void RemoveItem(string category, ItemConfig item)
    {
        var answer = MessageBox.Show(
            $"要從啟動台移除「{item.Name}」嗎？\n\n只會從設定檔移除這個項目，不會刪除任何檔案；改錯時可以用設定檔旁的 config.yaml.bak 還原。",
            "移除項目",
            MessageBoxButton.OKCancel,
            MessageBoxImage.Question,
            MessageBoxResult.Cancel);
        if (answer != MessageBoxResult.OK)
        {
            return;
        }

        var error = EditConfig(
            yaml => ConfigWriter.RemoveItem(yaml, category, item.Name),
            config => !config.Categories.Any(c => c.Name == category && c.Items.Any(i => i.Name == item.Name)),
            $"已從分類 {category} 移除項目 {item.Name}");

        if (error is not null)
        {
            Notify("無法移除項目", error, NotificationIcon.Warning);
        }
    }

    /// <summary>
    /// 共用的設定檔改寫流程：改文字 → 重新解析驗證 → 備份 .bak → 寫入 → 重新載入。
    /// 回傳 null 表示成功，否則為要顯示給使用者的錯誤訊息。
    /// </summary>
    private string? EditConfig(Func<string, string> edit, Func<DevDockConfig, bool> verify, string logMessage)
    {
        try
        {
            var original = File.ReadAllText(_paths.ConfigPath);
            var updated = edit(original);

            var check = ConfigLoader.Parse(updated);
            if (!check.Success || !verify(check.Config!))
            {
                Log.Warning("改寫後的設定檔驗證失敗，已取消寫入：{Error}", check.Error);
                return "無法自動修改設定檔（格式較特殊），請改用「開啟設定檔」手動修改。";
            }

            // 先備份一份，萬一寫壞還能還原
            File.Copy(_paths.ConfigPath, _paths.ConfigPath + ".bak", overwrite: true);
            File.WriteAllText(_paths.ConfigPath, updated, new System.Text.UTF8Encoding(false));
            // logMessage 含項目名稱，不能當成 message template
            Log.Information("{Message}", logMessage);

            ReloadConfig();
            return null;
        }
        catch (ConfigEditException ex)
        {
            return ex.Message;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warning(ex, "寫入設定檔失敗");
            return $"無法寫入設定檔：{ex.Message}";
        }
    }

    private void OnFilesDropped(IReadOnlyList<string> paths)
    {
        var first = paths[0];
        if (paths.Count > 1)
        {
            Notify("一次只能新增一個項目", $"先新增「{Path.GetFileName(first)}」，其餘請再拖一次。", NotificationIcon.Info);
        }

        ItemConfig draft;
        try
        {
            draft = ItemDetector.Detect(first);
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or NotSupportedException)
        {
            Notify("無法判斷這個項目", ex.Message, NotificationIcon.Warning);
            return;
        }

        AddItem(draft, _viewModel.CurrentCategory);
    }

    // ── 下載整理 ───────────────────────────────────────────

    private void ApplyOrganizer(DownloadOrganizerConfig config)
    {
        // 設定內容沒變時不重啟服務，避免改別的項目也打斷監控
        var key = JsonSerializer.Serialize(config);
        if (key == _organizerConfigKey && (_organizer is not null) == config.Enabled)
        {
            UpdateOrganizerStatus();
            return;
        }

        _organizerConfigKey = key;
        StopOrganizer();

        if (config.Enabled)
        {
            var service = new DownloadOrganizerService(config);
            service.FileOrganized += (_, file) => _dispatcher.BeginInvoke(() => OnFileOrganized(service, file));
            service.Failed += (_, message) => _dispatcher.BeginInvoke(() => Notify("下載整理", message, NotificationIcon.Warning));

            try
            {
                service.Start();
                _organizer = service;
            }
            catch (InvalidOperationException ex)
            {
                service.Dispose();
                Notify("下載整理無法啟動", ex.Message, NotificationIcon.Error);
                Log.Warning("下載整理無法啟動：{Message}", ex.Message);
            }

            if (_organizer is not null && _firstLoad && config.OrganizeOnStartup)
            {
                _ = OrganizeExistingAsync(_organizer, confirm: false);
            }
        }

        UpdateOrganizerStatus();
    }

    private void StopOrganizer()
    {
        _organizer?.Dispose();
        _organizer = null;
    }

    private void UpdateOrganizerStatus()
    {
        var running = _organizer is not null;
        _viewModel.OrganizerRunning = running;
        if (_organizerMenuItem is not null)
        {
            _organizerMenuItem.Header = running ? "下載整理：執行中（點選停用）" : "下載整理：已停止（點選啟用）";
        }
    }

    private void OnFileOrganized(DownloadOrganizerService service, OrganizedFile file)
    {
        // 顯示相對於整理資料夾的路徑，例如 2026-11-27\pdf
        var folder = Path.GetRelativePath(service.Config.TargetPath, Path.GetDirectoryName(file.Destination)!);
        _viewModel.AddOrganized(new OrganizedEntry(file.FileName, folder, file.Destination, DateTime.Now));

        if (service.Config.Notify)
        {
            var message = file.Renamed ? $"{file.FileName} → {folder}（同名檔案已重新命名）" : $"{file.FileName} → {folder}";
            Notify("已整理下載檔案", message, NotificationIcon.Info);
        }
    }

    /// <summary>
    /// 切換啟用狀態：直接改設定檔的 enabled，再重新載入套用。
    /// </summary>
    public void ToggleOrganizer()
    {
        var enable = _organizer is null;
        try
        {
            var text = File.ReadAllText(_paths.ConfigPath);
            var patched = ConfigPatcher.SetDownloadOrganizerEnabled(text, enable);
            if (patched is null)
            {
                Notify("無法切換下載整理", "設定檔中找不到 services.downloadOrganizer 區塊，請手動加上。", NotificationIcon.Warning);
                UpdateOrganizerStatus();
                return;
            }

            File.WriteAllText(_paths.ConfigPath, patched, new System.Text.UTF8Encoding(false));
            ReloadConfig();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Notify("無法寫入設定檔", ex.Message, NotificationIcon.Error);
            UpdateOrganizerStatus();
        }
    }

    public async Task OrganizeExistingAsync()
    {
        // 服務停用時也可以手動整理，使用目前設定建立一次性的實例
        using var temporary = _organizer is null ? new DownloadOrganizerService(_config.Services.DownloadOrganizer) : null;
        var service = _organizer ?? temporary!;
        if (temporary is not null)
        {
            temporary.FileOrganized += (_, file) => _dispatcher.BeginInvoke(() => OnFileOrganized(temporary, file));
        }

        await OrganizeExistingAsync(service, confirm: true);
    }

    private async Task OrganizeExistingAsync(DownloadOrganizerService service, bool confirm)
    {
        var candidates = service.GetExistingCandidates();
        if (candidates.Count == 0)
        {
            if (confirm)
            {
                Notify("整理現有下載檔案", "沒有需要整理的檔案。", NotificationIcon.Info);
            }

            return;
        }

        if (confirm)
        {
            var preview = string.Join("\n", candidates.Take(8).Select(f => "• " + f.Name));
            if (candidates.Count > 8)
            {
                preview += $"\n…等共 {candidates.Count} 個";
            }

            var answer = MessageBox.Show(
                $"將整理 {candidates.Count} 個檔案，依檔案修改日期放進對應的日期資料夾：\n\n{preview}\n\n目標：{service.Config.TargetPath}\n\n確定嗎？",
                "整理現有下載檔案",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question,
                MessageBoxResult.No);
            if (answer != MessageBoxResult.Yes)
            {
                return;
            }
        }

        // 批次整理不逐一通知，最後統一回報
        var notify = service.Config.Notify;
        service.Config.Notify = false;
        try
        {
            var moved = await service.OrganizeExistingAsync();
            Notify("整理現有下載檔案", $"已整理 {moved} 個檔案。", NotificationIcon.Info);
        }
        finally
        {
            service.Config.Notify = notify;
        }
    }

    // ── 啟動項目 ───────────────────────────────────────────

    public async Task LaunchAsync(ItemConfig item)
    {
        try
        {
            var parameters = LaunchPlanner.GetParameters(item);
            IReadOnlyDictionary<string, string> values = new Dictionary<string, string>();

            if (parameters.Count > 0)
            {
                var dialog = new ParamDialog(item.Name, parameters, v => LaunchPlanner.Build(item, v, _context).DisplayCommand)
                {
                    Owner = _window is { IsVisible: true } ? _window : null,
                };
                if (dialog.ShowDialog() != true)
                {
                    return;
                }

                values = dialog.Values;
            }

            if (!RunPrechecks(item))
            {
                return;
            }

            var plan = LaunchPlanner.Build(item, values, _context);
            if (plan.RunHidden)
            {
                Notify(item.Name, "已開始在背景執行…", NotificationIcon.Info);
                var result = await Launcher.RunHiddenAsync(plan);
                var detail = string.IsNullOrWhiteSpace(result.OutputTail) ? "" : "\n" + result.OutputTail;
                Notify(
                    result.ExitCode == 0 ? $"{item.Name} 執行完成" : $"{item.Name} 執行失敗（結束碼 {result.ExitCode}）",
                    $"詳細輸出已寫入 log。{detail}",
                    result.ExitCode == 0 ? NotificationIcon.Info : NotificationIcon.Error);
            }
            else
            {
                Launcher.Start(plan);
            }
        }
        catch (LaunchException ex)
        {
            Log.Warning("無法啟動 {Item}：{Message}", item.Name, ex.Message);
            Notify($"無法啟動 {item.Name}", ex.Message, NotificationIcon.Error);
        }
    }

    /// <summary>
    /// Spring Boot 檢查 port、compose 檢查 Docker。回傳 false 表示取消啟動。
    /// </summary>
    private bool RunPrechecks(ItemConfig item)
    {
        var check = LaunchPlanner.GetPrecheck(item);

        if (check.ConfirmMessage is not null)
        {
            var confirm = MessageBox.Show(check.ConfirmMessage, item.Name, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
            if (confirm != MessageBoxResult.Yes)
            {
                return false;
            }
        }

        if (check.Port is int port)
        {
            var owners = PortInspector.FindListeners(port);
            if (owners.Count > 0)
            {
                var who = string.Join("、", owners.Select(o => $"{o.ProcessName}（PID {o.Pid}）").Distinct());
                var answer = MessageBox.Show(
                    $"Port {port} 已被 {who} 佔用。\n\n是：開啟 Port 工具查看\n否：仍然啟動\n取消：不啟動",
                    item.Name,
                    MessageBoxButton.YesNoCancel,
                    MessageBoxImage.Warning,
                    MessageBoxResult.Yes);

                if (answer == MessageBoxResult.Yes)
                {
                    ShowMainWindow();
                    _viewModel.ShowPort(port);
                    return false;
                }

                if (answer != MessageBoxResult.No)
                {
                    return false;
                }
            }
        }

        if (check.RequiresDocker && !DockerStatus.IsEngineRunning() && !DockerStatus.IsDesktopRunning())
        {
            var docker = _context.Tools.DockerDesktop;
            if (docker is null)
            {
                Notify("找不到 Docker Desktop", "請確認已安裝，或在設定檔 tools.dockerDesktop 指定路徑。", NotificationIcon.Warning);
                return false;
            }

            var answer = MessageBox.Show(
                "Docker Desktop 尚未啟動，要先啟動它嗎？\n（終端機會等 Docker Engine 就緒後再執行）",
                item.Name,
                MessageBoxButton.YesNo,
                MessageBoxImage.Question,
                MessageBoxResult.Yes);
            if (answer != MessageBoxResult.Yes)
            {
                return false;
            }

            Launcher.Start(new LaunchPlan { FileName = docker, UseShellExecute = true, DisplayCommand = "Docker Desktop" });
        }

        return true;
    }

    // ── 視窗與系統匣 ───────────────────────────────────────

    public void ShowMainWindow()
    {
        if (_window is null)
        {
            _window = new MainWindow(_viewModel, OnFilesDropped);
            _window.IsVisibleChanged += (_, _) =>
            {
                if (_window.IsVisible)
                {
                    RefreshStatus();
                    _statusTimer.Start();
                }
                else
                {
                    _statusTimer.Stop();
                }
            };
        }

        if (!_window.IsVisible)
        {
            _window.Show();
        }

        if (_window.WindowState == WindowState.Minimized)
        {
            _window.WindowState = WindowState.Normal;
        }

        _window.Activate();
        _window.FocusSearch();
    }

    private void ToggleMainWindow()
    {
        if (_window is { IsVisible: true } && _window.IsActive)
        {
            _window.Hide();
        }
        else
        {
            ShowMainWindow();
        }
    }

    private void CreateTray()
    {
        _organizerMenuItem = new MenuItem();
        _organizerMenuItem.Click += (_, _) => ToggleOrganizer();

        var menu = new ContextMenu();
        menu.Items.Add(MenuItem("開啟 DevDock", ShowMainWindow, bold: true));
        menu.Items.Add(MenuItem("新增項目…", () => AddItem(null, null)));
        menu.Items.Add(new Separator());
        menu.Items.Add(_organizerMenuItem);
        menu.Items.Add(MenuItem("整理現有下載檔案…", () => _ = OrganizeExistingAsync()));
        menu.Items.Add(new Separator());
        menu.Items.Add(MenuItem("開啟設定檔", OpenConfigFile));
        menu.Items.Add(MenuItem("重新載入設定", ReloadConfig));
        menu.Items.Add(MenuItem("開啟 log 資料夾", OpenLogFolder));
        menu.Items.Add(MenuItem("使用手冊", OpenUserGuide));
        menu.Items.Add(MenuItem("關於 DevDock", ShowAbout));
        menu.Items.Add(new Separator());
        menu.Items.Add(MenuItem("結束", Exit));

        _tray = new TaskbarIcon
        {
            ToolTipText = "DevDock",
            ContextMenu = menu,
            NoLeftClickDelay = true,
            Icon = LoadTrayIcon(),
        };
        _tray.TrayMouseDoubleClick += (_, _) => ToggleMainWindow();
        _tray.ForceCreate(false);

        UpdateOrganizerStatus();
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);

    private const int SmCxSmIcon = 49;

    /// <summary>
    /// 從內嵌的 devdock.ico 取出符合系統匣尺寸的圖示（依 DPI 為 16、20、24、32 px…），
    /// 讓高 DPI 螢幕也是清楚的點陣圖，而不是放大的 16 px。
    /// </summary>
    private static System.Drawing.Icon LoadTrayIcon()
    {
        var size = Math.Max(16, GetSystemMetrics(SmCxSmIcon));
        var resource = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/devdock.ico"))
            ?? throw new InvalidOperationException("找不到內建的 devdock.ico。");
        using var stream = resource.Stream;
        return new System.Drawing.Icon(stream, size, size);
    }

    private static MenuItem MenuItem(string header, Action action, bool bold = false)
    {
        var item = new MenuItem { Header = header };
        if (bold)
        {
            item.FontWeight = FontWeights.Bold;
        }

        item.Click += (_, _) => action();
        return item;
    }

    private void Notify(string title, string message, NotificationIcon icon)
    {
        try
        {
            _tray?.ShowNotification(title, message, icon);
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
        {
            Log.Warning(ex, "無法顯示通知：{Title}", title);
        }
    }

    private void Exit()
    {
        if (_window is not null)
        {
            _window.AllowClose = true;
            _window.Close();
        }

        Application.Current.Shutdown();
    }

    public void Dispose()
    {
        _statusTimer.Stop();
        _configWatcher?.Dispose();
        StopOrganizer();
        _tray?.Dispose();
    }
}
