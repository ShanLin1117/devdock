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
}
