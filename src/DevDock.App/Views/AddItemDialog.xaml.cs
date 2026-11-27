using System.IO;
using System.Windows;
using DevDock.App.Services;
using DevDock.Core.Configuration;
using DevDock.Core.Security;
using Microsoft.Win32;

namespace DevDock.App.Views;

/// <summary>
/// 新增項目表單。依類型顯示需要的欄位，儲存時交給 <see cref="_save"/> 寫回設定檔。
/// </summary>
public partial class AddItemDialog : Window
{
    private const string NoJdk = "（不指定）";

    private readonly Func<string, ItemConfig, string?> _save;
    private readonly Action<string?> _openHelp;
    private readonly IReadOnlyList<string> _allowedUrlSchemes;
    private bool _loading = true;

    /// <param name="save">寫入設定檔；成功回傳 null，失敗回傳錯誤訊息。</param>
    public AddItemDialog(
        ItemConfig? draft,
        string? defaultCategory,
        IEnumerable<string> categories,
        IEnumerable<int> jdkVersions,
        IReadOnlyList<string> allowedUrlSchemes,
        Func<string, ItemConfig, string?> save,
        Action<string?> openHelp)
    {
        _save = save;
        _openHelp = openHelp;
        _allowedUrlSchemes = allowedUrlSchemes;
        InitializeComponent();

        TypeBox.ItemsSource = ItemPresentation.TypeChoices;
        CategoryBox.ItemsSource = categories.ToList();
        JdkBox.ItemsSource = new[] { NoJdk }.Concat(jdkVersions.Order().Select(v => v.ToString())).ToList();
        JdkBox.SelectedIndex = 0;
        EnvBox.ItemsSource = new[] { "", "dev", "test", "uat", "prod" };

        var item = draft ?? new ItemConfig { Type = ItemTypes.App };
        if (draft is not null)
        {
            HeaderHint.Text = "已依拖放的檔案自動判斷類型，確認後加入。";
        }

        TypeBox.SelectedValue = item.Type;
        NameBox.Text = item.Name;
        PathBox.Text = item.Type == ItemTypes.Compose ? item.File ?? item.Path ?? "" : item.Path ?? "";
        UrlBox.Text = item.Url ?? "";
        CategoryBox.Text = defaultCategory ?? SuggestCategory(item.Type, CategoryBox.ItemsSource as IList<string>);

        _loading = false;
        UpdateFields();
        Loaded += (_, _) =>
        {
            NameBox.Focus();
            NameBox.SelectAll();
        };
    }

    private string SelectedType => TypeBox.SelectedValue as string ?? ItemTypes.App;

    /// <summary>沒有指定分類時，挑名稱看起來最接近的現有分類。</summary>
    private static string SuggestCategory(string type, IList<string>? categories)
    {
        if (categories is null || categories.Count == 0)
        {
            return type == ItemTypes.Ssh ? SshSettings.DefaultCategory : "未分類";
        }

        string[] hints = type switch
        {
            ItemTypes.Url => new[] { "網站", "網址", "連結" },
            ItemTypes.Script => new[] { "腳本" },
            ItemTypes.Terminal => new[] { "終端機" },
            ItemTypes.SpringBoot => new[] { "Spring" },
            ItemTypes.Compose => new[] { "Docker" },
            ItemTypes.Ssh => new[] { "主機", "SSH" },
            ItemTypes.VsCode or ItemTypes.VisualStudio or ItemTypes.Folder => new[] { "專案" },
            _ => new[] { "工具" },
        };

        return categories.FirstOrDefault(c => hints.Any(h => c.Contains(h, StringComparison.OrdinalIgnoreCase)))
            ?? (type == ItemTypes.Ssh ? SshSettings.DefaultCategory : categories[0]);
    }

    private void OnTypeChanged(object sender, RoutedEventArgs e) => UpdateFields();

    private void OnHelp(object sender, RoutedEventArgs e) => _openHelp(SelectedType);

    private void OnFieldChanged(object sender, RoutedEventArgs e) => UpdatePreview();

    /// <summary>依類型切換要顯示的欄位與路徑標籤。</summary>
    private void UpdateFields()
    {
        if (_loading)
        {
            return;
        }

        var type = SelectedType;
        Show(PathRow, type is not (ItemTypes.Url or ItemTypes.Ssh));
        Show(SshRow, type == ItemTypes.Ssh);
        Show(UrlRow, type == ItemTypes.Url);
        Show(JdkRow, type is ItemTypes.Terminal or ItemTypes.SpringBoot);
        Show(CommandRow, type == ItemTypes.Terminal);
        Show(SpringRow, type == ItemTypes.SpringBoot);
        Show(ArgsRow, type is ItemTypes.App or ItemTypes.VsCode or ItemTypes.Script or ItemTypes.Ssh);
        Show(ScriptHint, type == ItemTypes.Script);

        (PathLabel.Text, var file, var folder) = type switch
        {
            ItemTypes.App => ("執行檔或捷徑（Store app 可填 shell:AppsFolder\\AppID）", true, false),
            ItemTypes.Folder => ("資料夾", false, true),
            ItemTypes.VsCode => ("專案資料夾或 .code-workspace", true, true),
            ItemTypes.VisualStudio => ("方案檔（.sln）", true, false),
            ItemTypes.Script => ("腳本（.ps1、.bat、.cmd）", true, false),
            ItemTypes.Terminal => ("起始目錄（選填）", false, true),
            ItemTypes.SpringBoot => ("專案資料夾（自動判斷 mvnw／gradlew／mvn）", false, true),
            ItemTypes.Compose => ("compose 檔，或放 compose 檔的資料夾", true, true),
            _ => ("路徑", true, true),
        };
        Show(BrowseFileButton, file);
        Show(BrowseFolderButton, folder);

        UpdatePreview();
    }

    private static void Show(UIElement element, bool visible) =>
        element.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;

    private void UpdatePreview()
    {
        if (_loading)
        {
            return;
        }

        var item = BuildItem();
        PreviewBox.Text = string.Join(Environment.NewLine, ConfigWriter.ItemBlock(item, 0));
        ErrorText.Text = "";
    }

    private ItemConfig BuildItem()
    {
        var type = SelectedType;
        var path = Clean(PathBox.Text);
        var item = new ItemConfig
        {
            Name = NameBox.Text.Trim(),
            Type = type,
            Description = Clean(DescriptionBox.Text),
            Favorite = FavoriteBox.IsChecked == true ? true : null,
        };

        switch (type)
        {
            case ItemTypes.Url:
                item.Url = Clean(UrlBox.Text);
                break;
            case ItemTypes.Terminal:
                item.WorkingDir = path;
                item.Command = Clean(CommandBox.Text);
                break;
            case ItemTypes.Ssh:
                item.Host = Clean(HostBox.Text);
                item.User = Clean(UserBox.Text);
                item.Port = int.TryParse(SshPortBox.Text.Trim(), out var sshPort) && sshPort != 22 ? sshPort : null;
                item.IdentityFile = Clean(KeyBox.Text);
                item.Env = Clean(EnvBox.Text);
                break;
            case ItemTypes.Compose when path is not null && File.Exists(path):
                item.File = path;
                break;
            default:
                item.Path = path;
                break;
        }

        if (type is ItemTypes.Terminal or ItemTypes.SpringBoot && JdkBox.SelectedItem is string jdk && jdk != NoJdk)
        {
            item.Jdk = jdk;
        }

        if (type == ItemTypes.SpringBoot)
        {
            item.Profiles = ProfilesBox.Text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
            item.Port = int.TryParse(PortBox.Text.Trim(), out var port) && port is > 0 and < 65536 ? port : null;
        }

        if (type is ItemTypes.App or ItemTypes.VsCode or ItemTypes.Script or ItemTypes.Ssh)
        {
            item.Args = Clean(ArgsBox.Text);
        }

        return item;
    }

    private static string? Clean(string text)
    {
        var value = text.Trim().Trim('"');
        return value.Length == 0 ? null : value;
    }

    /// <summary>回傳第一個錯誤；沒有問題時回傳 null。</summary>
    private string? Validate(ItemConfig item, string category)
    {
        if (string.IsNullOrWhiteSpace(item.Name))
        {
            return "請填寫名稱。";
        }

        if (string.IsNullOrWhiteSpace(category))
        {
            return "請選擇或輸入分類。";
        }

        if (item.Type == ItemTypes.Url)
        {
            if (string.IsNullOrWhiteSpace(item.Url))
            {
                return "請填寫網址。";
            }

            // 拖放進來的 .url 捷徑內容不一定可信，存檔前就先擋（SEC-01）
            return UrlPolicy.Check(item.Url, _allowedUrlSchemes) is { } problem ? problem + "。" : null;
        }

        if (item.Type == ItemTypes.Ssh)
        {
            if (!int.TryParse(SshPortBox.Text.Trim(), out var port) || port is < 1 or > 65535)
            {
                return "Port 必須是 1–65535 的數字。";
            }

            // 和設定檔載入時同一套檢查（host／user 不可被當成 ssh 選項）
            if (SshPolicy.Check(item) is { } sshProblem)
            {
                return sshProblem + "。";
            }

            var key = item.IdentityFile is null ? null : Environment.ExpandEnvironmentVariables(item.IdentityFile);
            return key is null || File.Exists(key) ? null : $"找不到私鑰檔：{key}";
        }

        var path = item.Type == ItemTypes.Terminal ? item.WorkingDir : item.File ?? item.Path;
        if (path is null)
        {
            return item.Type == ItemTypes.Terminal ? null : "請填寫路徑。";
        }

        if (path.StartsWith("shell:", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var expanded = Environment.ExpandEnvironmentVariables(path);
        return File.Exists(expanded) || Directory.Exists(expanded) ? null : $"找不到路徑：{expanded}";
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        var item = BuildItem();
        var category = CategoryBox.Text.Trim();

        var error = Validate(item, category) ?? _save(category, item);
        if (error is not null)
        {
            ErrorText.Text = error;
            return;
        }

        DialogResult = true;
    }

    private void OnBrowseFile(object sender, RoutedEventArgs e)
    {
        var filter = SelectedType switch
        {
            ItemTypes.App => "程式與捷徑|*.exe;*.lnk;*.bat;*.cmd|所有檔案|*.*",
            ItemTypes.VisualStudio => "Visual Studio 方案|*.sln;*.slnx",
            ItemTypes.Script => "腳本|*.ps1;*.bat;*.cmd",
            ItemTypes.VsCode => "VS Code 工作區|*.code-workspace",
            ItemTypes.Compose => "compose 檔|*.yml;*.yaml",
            _ => "所有檔案|*.*",
        };

        var dialog = new OpenFileDialog { Filter = filter, CheckFileExists = true };
        if (dialog.ShowDialog(this) == true)
        {
            ApplyPickedPath(dialog.FileName);
        }
    }

    private void OnBrowseKey(object sender, RoutedEventArgs e)
    {
        var sshDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".ssh");
        var dialog = new OpenFileDialog
        {
            Filter = "所有檔案|*.*",
            CheckFileExists = true,
            InitialDirectory = Directory.Exists(sshDir) ? sshDir : null,
        };
        if (dialog.ShowDialog(this) == true)
        {
            KeyBox.Text = dialog.FileName;
        }
    }

    private void OnBrowseFolder(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog();
        if (dialog.ShowDialog(this) == true)
        {
            ApplyPickedPath(dialog.FolderName);
        }
    }

    private void ApplyPickedPath(string path)
    {
        PathBox.Text = path;
        if (string.IsNullOrWhiteSpace(NameBox.Text))
        {
            NameBox.Text = ItemDetector.Detect(path).Name;
        }
    }
}
