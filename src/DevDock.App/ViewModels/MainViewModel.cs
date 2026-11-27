using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DevDock.App.Services;
using DevDock.Core.Configuration;
using DevDock.Core.Launching;
using DevDock.Core.Ports;

namespace DevDock.App.ViewModels;

public enum PageKind
{
    Launcher,
    Ports,
    Downloads,
}

public sealed partial class MainViewModel : ObservableObject
{
    private readonly IShellActions _actions;
    private NavItemViewModel? _allNav;

    public MainViewModel(IShellActions actions)
    {
        _actions = actions;
        AppVersion = "v" + (typeof(MainViewModel).Assembly.GetName().Version?.ToString(3) ?? "0.0.0");
        UpdateClock();
    }

    public string AppVersion { get; }

    public ObservableCollection<NavItemViewModel> NavItems { get; } = new();

    public ObservableCollection<SectionViewModel> Sections { get; } = new();

    public ObservableCollection<string> CategoryNames { get; } = new();

    public ObservableCollection<int> CommonPorts { get; } = new();

    public ObservableCollection<PortOwner> PortResults { get; } = new();

    public ObservableCollection<OrganizedEntry> RecentOrganized { get; } = new();

    // ── 導覽與頁面 ─────────────────────────────────────────

    [ObservableProperty]
    private NavItemViewModel? _selectedNav;

    [ObservableProperty]
    private PageKind _currentPage = PageKind.Launcher;

    [ObservableProperty]
    private string _pageTitle = "全部項目";

    [ObservableProperty]
    private string _pageSubtitle = "";

    [ObservableProperty]
    private bool _isSidebarCollapsed;

    [ObservableProperty]
    private string _searchText = "";

    [ObservableProperty]
    private bool _hasNoResults;

    public bool IsLauncherPage => CurrentPage == PageKind.Launcher;

    public bool IsPortsPage => CurrentPage == PageKind.Ports;

    public bool IsDownloadsPage => CurrentPage == PageKind.Downloads;

    partial void OnCurrentPageChanged(PageKind value)
    {
        OnPropertyChanged(nameof(IsLauncherPage));
        OnPropertyChanged(nameof(IsPortsPage));
        OnPropertyChanged(nameof(IsDownloadsPage));
    }

    partial void OnSelectedNavChanged(NavItemViewModel? value)
    {
        if (value is null || value.IsHeader)
        {
            return;
        }

        CurrentPage = value.Kind switch
        {
            NavKind.Ports => PageKind.Ports,
            NavKind.Downloads => PageKind.Downloads,
            _ => PageKind.Launcher,
        };

        if (CurrentPage == PageKind.Launcher && SearchText.Length > 0)
        {
            SearchText = ""; // 換分類時清掉搜尋，避免看起來「點了沒反應」
        }

        ApplyFilter();
    }

    partial void OnSearchTextChanged(string value)
    {
        if (value.Length > 0 && CurrentPage != PageKind.Launcher)
        {
            SelectedNav = _allNav;
        }

        ApplyFilter();
    }

    // ── 狀態 ───────────────────────────────────────────────

    [ObservableProperty]
    private string _statusText = "";

    [ObservableProperty]
    private bool _configHasError;

    [ObservableProperty]
    private string _clockText = "";

    [ObservableProperty]
    private bool _organizerRunning;

    [ObservableProperty]
    private bool _dockerRunning;

    [ObservableProperty]
    private string _jdkSummary = "";

    [ObservableProperty]
    private string _organizerWatchPath = "";

    [ObservableProperty]
    private string _organizerTargetPath = "";

    [ObservableProperty]
    private string _organizerLayout = "";

    [ObservableProperty]
    private int _organizedCount;

    public string OrganizerStatusText => OrganizerRunning ? "執行中" : "已停止";

    partial void OnOrganizerRunningChanged(bool value) => OnPropertyChanged(nameof(OrganizerStatusText));

    public void UpdateClock() => ClockText = DateTime.Now.ToString("M/d（ddd） HH:mm");

    // ── 設定載入 ───────────────────────────────────────────

    /// <summary>
    /// 套用新的設定（設定檔重新載入後呼叫），盡量保留目前的導覽位置。
    /// </summary>
    public void Load(DevDockConfig config, LaunchContext context)
    {
        var previousKind = SelectedNav?.Kind ?? NavKind.All;
        var previousCategory = SelectedNav?.Category;

        var sections = new List<SectionViewModel>();
        var allItems = new List<LaunchItemViewModel>();
        foreach (var category in config.Categories.Where(c => c.Items.Count > 0))
        {
            var items = category.Items
                .Select(i => new LaunchItemViewModel(i, category.Name, context.Tools, config.Settings.Browser))
                .ToList();
            allItems.AddRange(items);
            sections.Add(new SectionViewModel(category.Name, ItemPresentation.CategoryGlyph(category.Items), items));
        }

        var favorites = allItems.Where(i => i.IsFavorite).ToList();

        Sections.Clear();
        if (favorites.Count > 0)
        {
            Sections.Add(new SectionViewModel("常用", ItemPresentation.GlyphFavorite, favorites, isFavorites: true));
        }

        foreach (var section in sections)
        {
            Sections.Add(section);
        }

        CategoryNames.Clear();
        foreach (var category in config.Categories)
        {
            CategoryNames.Add(category.Name);
        }

        BuildNavigation(sections, favorites.Count, allItems.Count);

        CommonPorts.Clear();
        foreach (var port in config.CommonPorts.Distinct())
        {
            CommonPorts.Add(port);
        }

        JdkSummary = context.Jdks.Count == 0
            ? "未偵測到 JDK"
            : "JDK " + string.Join(" · ", context.Jdks.Keys.Order());

        var organizer = config.Services.DownloadOrganizer;
        OrganizerWatchPath = organizer.WatchPath;
        OrganizerTargetPath = organizer.TargetPath;
        OrganizerLayout = organizer.GroupByType ? @"yyyy-MM-dd\類型\" : @"yyyy-MM-dd\";

        // 還原導覽位置
        _suppressFilter = true;
        SelectedNav = NavItems.FirstOrDefault(n => n.Kind == previousKind && n.Category == previousCategory)
            ?? NavItems.FirstOrDefault(n => n.Kind == previousKind && previousKind != NavKind.Category)
            ?? _allNav;
        _suppressFilter = false;

        ApplyFilter();
        LoadIconsWhenIdle();
    }

    private bool _suppressFilter;

    private void BuildNavigation(IReadOnlyList<SectionViewModel> sections, int favoriteCount, int total)
    {
        NavItems.Clear();
        NavItems.Add(new NavItemViewModel(NavKind.Header, "啟動台"));
        _allNav = new NavItemViewModel(NavKind.All, "全部", ItemPresentation.GlyphAll) { Count = total };
        NavItems.Add(_allNav);
        if (favoriteCount > 0)
        {
            NavItems.Add(new NavItemViewModel(NavKind.Favorites, "常用", ItemPresentation.GlyphFavorite) { Count = favoriteCount });
        }

        foreach (var section in sections)
        {
            NavItems.Add(new NavItemViewModel(NavKind.Category, section.Title, section.Glyph, section.Title) { Count = section.Items.Count });
        }

        NavItems.Add(new NavItemViewModel(NavKind.Header, "工具"));
        NavItems.Add(new NavItemViewModel(NavKind.Ports, "Port 工具", ItemPresentation.GlyphPorts));
        NavItems.Add(new NavItemViewModel(NavKind.Downloads, "下載整理", ItemPresentation.GlyphDownloads));
    }

    private void ApplyFilter()
    {
        if (_suppressFilter)
        {
            return;
        }

        var keyword = SearchText.Trim();
        var nav = SelectedNav;
        var shown = new HashSet<LaunchItemViewModel>();

        foreach (var section in Sections)
        {
            bool sectionInScope;
            if (keyword.Length > 0)
            {
                // 搜尋時看全部分類，不重複顯示「常用」
                sectionInScope = !section.IsFavorites;
            }
            else
            {
                sectionInScope = nav?.Kind switch
                {
                    NavKind.Favorites => section.IsFavorites,
                    NavKind.Category => !section.IsFavorites && section.Title == nav.Category,
                    _ => true,
                };
            }

            var visible = 0;
            if (sectionInScope)
            {
                foreach (var item in section.Items)
                {
                    item.IsVisible = keyword.Length == 0 || item.Matches(keyword);
                    if (item.IsVisible)
                    {
                        visible++;
                    }
                }
            }

            section.VisibleCount = visible;
            section.IsVisible = sectionInScope && visible > 0;
            if (section.IsVisible)
            {
                // 同一個項目可能同時出現在「常用」和分類中，只算一次
                shown.UnionWith(section.Items.Where(i => i.IsVisible));
            }
        }

        var total = shown.Count;

        HasNoResults = CurrentPage == PageKind.Launcher && total == 0;
        UpdatePageTitle(keyword, total);
    }

    private void UpdatePageTitle(string keyword, int total)
    {
        switch (CurrentPage)
        {
            case PageKind.Ports:
                PageTitle = "Port 工具";
                PageSubtitle = "查詢 TCP port 被哪個程序佔用";
                return;
            case PageKind.Downloads:
                PageTitle = "下載整理";
                PageSubtitle = "自動把下載的檔案依日期歸檔";
                return;
        }

        if (keyword.Length > 0)
        {
            PageTitle = "搜尋結果";
            PageSubtitle = total == 0 ? $"找不到「{keyword}」" : $"「{keyword}」共 {total} 個項目";
            return;
        }

        var categoryCount = Sections.Count(s => !s.IsFavorites);
        (PageTitle, PageSubtitle) = SelectedNav?.Kind switch
        {
            NavKind.Favorites => ("常用", $"{total} 個項目 · 設定 priority: 1 的項目會出現在這裡"),
            NavKind.Category => (SelectedNav.Title, $"{total} 個項目"),
            _ => ("全部項目", $"{total} 個項目 · {categoryCount} 個分類"),
        };
    }

    /// <summary>
    /// 圖示要向 Shell 查詢，放到 UI 閒置時一個個載入，避免開視窗時卡頓。
    /// </summary>
    private void LoadIconsWhenIdle()
    {
        var pending = Sections.SelectMany(s => s.Items).Distinct().Where(i => i.Icon is null && i.IconPath is not null).ToList();
        foreach (var item in pending)
        {
            Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () => item.Icon = IconLoader.Load(item.IconPath));
        }
    }

    public LaunchItemViewModel? FirstVisibleItem =>
        Sections.Where(s => s.IsVisible).SelectMany(s => s.Items).FirstOrDefault(i => i.IsVisible);

    /// <summary>目前所在的分類（新增項目時當預設值）。</summary>
    public string? CurrentCategory => SelectedNav?.Kind == NavKind.Category ? SelectedNav.Category : null;

    // ── 指令 ───────────────────────────────────────────────

    [RelayCommand]
    private Task Launch(LaunchItemViewModel? item) => item is null ? Task.CompletedTask : _actions.LaunchAsync(item.Item);

    [RelayCommand]
    private Task LaunchFirst() => Launch(FirstVisibleItem);

    [RelayCommand]
    private void ToggleSidebar() => IsSidebarCollapsed = !IsSidebarCollapsed;

    [RelayCommand]
    private void ToggleSection(SectionViewModel? section)
    {
        if (section is not null)
        {
            section.IsExpanded = !section.IsExpanded;
        }
    }

    [RelayCommand]
    private void AddItem() => _actions.AddItem(null, CurrentCategory);

    [RelayCommand]
    private void ToggleFavorite(LaunchItemViewModel? item)
    {
        if (item is not null)
        {
            _actions.SetFavorite(item.Category, item.Item, !item.IsFavorite);
        }
    }

    [RelayCommand]
    private void RemoveItem(LaunchItemViewModel? item)
    {
        if (item is not null)
        {
            _actions.RemoveItem(item.Category, item.Item);
        }
    }

    [RelayCommand]
    private void OpenConfig() => _actions.OpenConfigFile();

    [RelayCommand]
    private void Reload() => _actions.ReloadConfig();

    [RelayCommand]
    private void OpenLogs() => _actions.OpenLogFolder();

    [RelayCommand]
    private void ShowAbout() => _actions.ShowAbout();

    [RelayCommand]
    private void ToggleOrganizer() => _actions.ToggleOrganizer();

    [RelayCommand]
    private Task OrganizeExisting() => _actions.OrganizeExistingAsync();

    [RelayCommand]
    private void OpenTargetFolder() => _actions.OpenFolder(OrganizerTargetPath);

    [RelayCommand]
    private void OpenWatchFolder() => _actions.OpenFolder(OrganizerWatchPath);

    [RelayCommand]
    private void OpenOrganizedFolder(OrganizedEntry? entry)
    {
        if (entry is not null)
        {
            _actions.OpenFolder(System.IO.Path.GetDirectoryName(entry.FullPath)!);
        }
    }

    public void AddOrganized(OrganizedEntry entry)
    {
        RecentOrganized.Insert(0, entry);
        while (RecentOrganized.Count > 50)
        {
            RecentOrganized.RemoveAt(RecentOrganized.Count - 1);
        }

        OrganizedCount++;
    }

    // ── Port 工具 ──────────────────────────────────────────

    [ObservableProperty]
    private string _portQuery = "";

    [ObservableProperty]
    private string _portMessage = "輸入 port 後按 Enter，或點選上方的常用 port。";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(KillSelectedCommand))]
    private PortOwner? _selectedPortOwner;

    [RelayCommand]
    private void QueryPort()
    {
        if (!int.TryParse(PortQuery.Trim(), out var port) || port is < 1 or > 65535)
        {
            PortMessage = "請輸入 1～65535 之間的數字。";
            return;
        }

        ShowPortResults(PortInspector.FindListeners(port), port);
    }

    [RelayCommand]
    private void QueryCommonPort(int port)
    {
        PortQuery = port.ToString();
        QueryPort();
    }

    [RelayCommand]
    private void ListAllPorts() => ShowPortResults(PortInspector.GetAllListeners(), null);

    /// <summary>從其他地方（例如 Spring Boot 啟動前檢查）跳到 Port 工具並查詢。</summary>
    public void ShowPort(int port)
    {
        SelectedNav = NavItems.FirstOrDefault(n => n.Kind == NavKind.Ports);
        QueryCommonPort(port);
    }

    private void ShowPortResults(IReadOnlyList<PortOwner> owners, int? port)
    {
        PortResults.Clear();
        foreach (var owner in owners)
        {
            PortResults.Add(owner);
        }

        PortMessage = port is null
            ? $"目前共有 {owners.Count} 個 LISTEN 中的 TCP port。"
            : owners.Count == 0
                ? $"Port {port} 目前沒有被佔用。"
                : $"Port {port} 被 {owners.Select(o => o.ProcessName).Distinct().Count()} 個程序佔用，選取後可以結束程序。";
    }

    private bool CanKillSelected() => SelectedPortOwner is not null;

    [RelayCommand(CanExecute = nameof(CanKillSelected))]
    private void KillSelected()
    {
        if (SelectedPortOwner is not { } owner)
        {
            return;
        }

        var answer = MessageBox.Show(
            $"確定要結束這個程序嗎？\n\n程序：{owner.ProcessName}\nPID：{owner.Pid}\nPort：{owner.Port}\n{owner.ExecutablePath}",
            "結束程序",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning,
            MessageBoxResult.No);
        if (answer != MessageBoxResult.Yes)
        {
            return;
        }

        try
        {
            PortInspector.Kill(owner.Pid);
            Serilog.Log.Information("已結束程序 {Name}（PID {Pid}，port {Port}）", owner.ProcessName, owner.Pid, owner.Port);
            PortMessage = $"已結束 {owner.ProcessName}（PID {owner.Pid}）。";
        }
        catch (InvalidOperationException ex)
        {
            Serilog.Log.Warning("結束程序失敗：{Message}", ex.Message);
            MessageBox.Show(ex.Message, "無法結束程序", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        // 重新查詢，確認 port 已釋放
        if (int.TryParse(PortQuery, out var port))
        {
            var remaining = PortInspector.FindListeners(port);
            PortResults.Clear();
            foreach (var o in remaining)
            {
                PortResults.Add(o);
            }

            if (remaining.Count == 0)
            {
                PortMessage += $" Port {port} 已釋放。";
            }
        }
        else
        {
            PortResults.Remove(owner);
        }
    }
}
