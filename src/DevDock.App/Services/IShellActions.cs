using DevDock.Core.Configuration;

namespace DevDock.App.Services;

/// <summary>
/// 主視窗需要由 <see cref="AppHost"/> 執行的動作。
/// </summary>
public interface IShellActions
{
    Task LaunchAsync(ItemConfig item);

    void OpenConfigFile();

    void ReloadConfig();

    void OpenLogFolder();

    void OpenFolder(string path);

    void ToggleOrganizer();

    Task OrganizeExistingAsync();

    /// <summary>開啟「新增項目」表單；draft 為拖放產生的草稿，category 為預設分類。</summary>
    void AddItem(ItemConfig? draft, string? category);

    /// <summary>把項目加入或移出「常用」（寫回設定檔的 favorite 欄位）。</summary>
    void SetFavorite(string category, ItemConfig item, bool favorite);

    /// <summary>確認後從設定檔移除項目。</summary>
    void RemoveItem(string category, ItemConfig item);

    /// <summary>用瀏覽器開啟項目類型說明；type 有值時捲到該類型。</summary>
    void OpenHelp(string? type);

    void ShowAbout();
}
