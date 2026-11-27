# CLAUDE.md

開發這個專案時的指引。專案說明見 [README.md](README.md)。

## 資安（必讀）

DevDock 依設定啟動程式，本質上是一個指令執行器。**新增或修改任何功能前，先讀 [docs/security-guidelines.md](docs/security-guidelines.md)**，commit 前對照其中第 3 節的檢查清單。重點：

- 會交給 Windows Shell 的網址一律經過 `Security/UrlPolicy`；路徑一律經過 `Security/PathSafety`。
- 組指令時字串值用 `Quoting.*` 跳脫；參數名稱、子命令這類結構性的值用格式或白名單驗證。
- 驗證做兩層：`ConfigLoader` 載入時，以及 `LaunchPlanner` 等執行前；不能只做在 UI。
- 拖放、匯入或團隊設定包的內容都是不可信輸入，必須和手寫設定走相同驗證。
- 不儲存、不記錄機密。
- 每個資安相關修改都在 `tests/DevDock.Core.Tests/SecurityTests.cs` 補測試，並更新準則文件的修補紀錄。

## 常用指令

```powershell
dotnet build DevDock.slnx
dotnet test DevDock.slnx
dotnet publish src/DevDock.App -p:PublishProfile=win-x64   # 發佈前先清空 publish\
```

## 慣例

- 與 UI 無關的邏輯放 `DevDock.Core`，要能單元測試；`DevDock.App` 只放 WPF 介面。
- 註解與文件用繁體中文（台灣用語），程式識別字與技術名詞保留英文。
- 改寫使用者設定檔時保留註解，寫入前先驗證並建立 `.bak`。
- 個人設定放 `.scratch/`（已被 git 忽略），不要 commit。
- 發新版時：`Directory.Build.props` 的 `Version` 依語意化版本調整，並在 `CHANGELOG.md` 最上面加上該版本的變更（App 的「關於」會讀這份檔案，測試會檢查目前版本有對應紀錄）。
