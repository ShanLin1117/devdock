# 參與貢獻

感謝你願意一起改進 DevDock。本文說明怎麼建置、修改與提交變更。

## 開始之前

- 回報**資安弱點**請看 [SECURITY.md](SECURITY.md)，不要開公開 issue。
- 一般錯誤與功能建議請開 issue，說明情境與預期行為；較大的改動建議先開 issue 討論再動手。
- 專案說明見 [README.md](README.md)，操作方式見[使用手冊](docs/user-guide.md)。

## 開發環境

- Windows 10 / 11（x64）
- [.NET 10 SDK](https://dotnet.microsoft.com/download)

```powershell
dotnet build DevDock.slnx
dotnet test DevDock.slnx
dotnet run --project src/DevDock.App -- --show
```

測試或試用時，建議用 `--config` 指定一份自己的設定檔，不要動到日常使用的設定：

```powershell
dotnet run --project src/DevDock.App -- --show --config .scratch\config.yaml
```

`.scratch/` 與 `tmp/` 已被 git 忽略，個人設定、測試檔請放在這裡。

## 提交變更

1. Fork 本 repo，從 `main` 開一個分支。
2. 修改後執行 `dotnet test DevDock.slnx`，確認全部通過。
3. 發 Pull Request，說明改了什麼、為什麼改、怎麼驗證。

### 慣例

- 與 UI 無關的邏輯放 `DevDock.Core`，並寫單元測試；`DevDock.App` 只放 WPF 介面。
- 每次修改範圍小而精準，一個 PR 只做一件事。新增功能時不要破壞既有行為。
- 註解與文件用繁體中文（台灣用語），程式識別字與技術名詞保留英文。
- 改寫使用者設定檔時要保留註解，寫入前先驗證並建立 `.bak`。
- 使用者可見的變更請在 [CHANGELOG.md](CHANGELOG.md) 加一筆。

### Commit 訊息

遵循 [Conventional Commits](https://www.conventionalcommits.org/zh-hant/)：`type` 與 `scope`（`feat`、`fix`、`docs` 等）用英文，描述用繁體中文。例如：

```
feat: 新增使用者登入 API
fix(log): 設定檔改寫的 log 不再把訊息當成 message template
```

每個 commit 只做一件事。

## 資安要求（必讀）

DevDock 依設定啟動程式，所以**資安相關的規則比一般專案更嚴格**。修改前請先讀 [docs/security-guidelines.md](docs/security-guidelines.md)，提交前對照其中的檢查清單。重點：

- 會交給 Windows Shell 的網址一律經過 `Security/UrlPolicy`；路徑一律經過 `Security/PathSafety`。
- 組指令時，字串值用 `Quoting.*` 跳脫；參數名稱、子命令這類結構性的值用格式或白名單驗證。
- 驗證要做**兩層**：`ConfigLoader` 載入時，以及 `LaunchPlanner` 等執行前，不能只做在 UI。
- 拖放、匯入的內容都是不可信輸入，必須和手寫設定走相同驗證。
- 不儲存、不記錄機密。
- 資安相關的修改，請在 `tests/DevDock.Core.Tests/SecurityTests.cs` 補測試。

`Security/` 與 `Launching/` 目錄的變更會被特別仔細審查，請在 PR 說明中講清楚驗證方式。

## 授權

提交 Pull Request 即表示你同意以本專案的 [MIT 授權](LICENSE)釋出你的貢獻。
