# DevDock 資安開發準則

DevDock 的核心工作是「依設定啟動程式」，本質上就是一個指令執行器。只要有一個欄位沒擋好，設定檔或拖放進來的檔案就能讓它執行任意程式。這份文件記錄開發時必須遵守的規則，**新增或修改功能前先讀過，commit 前對照最後的檢查清單**。

最後更新：2026-11-27

---

## 1. 信任邊界

先判斷資料從哪裡來，再決定要檢查多嚴。

| 來源 | 信任程度 | 說明 |
|---|---|---|
| 使用者自己寫的 `config.yaml` | 半信任 | v1 設定檔由使用者自己維護，但仍可能從網路上複製貼上，所以危險寫法（`file:`、UNC、路徑遍歷）一律要擋 |
| 拖放進來的檔案（`.url`、`.lnk`、資料夾） | **不可信** | 來源不明，內容可能被設計過；只能產生「草稿」，存檔前必須經過與設定檔相同的驗證 |
| 參數表單的輸入值 | 不可信 | 使用者手動輸入，可能含引號、換行、特殊字元 |
| v3 團隊設定包（Team Pack） | **不可信** | 別人寫的設定，等同執行別人的指令；上線前必須先有信任確認機制（見第 5 節） |
| Windows 環境（PATH、登錄、偵測到的工具路徑） | 信任 | 同一個使用者帳號，若已被入侵則不在 DevDock 的防護範圍 |

## 2. 開發規則

### 2.1 交給 Windows Shell 的字串

`UseShellExecute = true` 會把字串交給 Windows Shell 解讀，網址、`shell:` 路徑或檔案路徑都可能被「執行」。

- `url` 類型一律經過 `Security/UrlPolicy.Check`：
  - `http`、`https` 直接允許。
  - 其他協定要寫在 `settings.allowedUrlSchemes` 才允許（預設只有 `obsidian`）。
  - `file:`、UNC 路徑（`\\host\share`，會自動送出 NTLM 認證）、本機路徑、`ms-msdt:`、`search-ms:` 等已知危險協定**一律拒絕**，寫進白名單也無效。
- 新增其他會用 Shell 開啟的類型時，要先在 `UrlPolicy` 或對應的 Policy 類別定義允許範圍，不可以直接把設定值當 `FileName`。
- 內建說明文件（`HelpDocs`）只會開啟 DevDock 自己產生的 HTML 檔；Markdown 轉換時關閉原始 HTML（`DisableHtml`），捲動目標以 JSON 字串嵌入 script。

### 2.2 組指令

- 字串值一律用 `Quoting.PowerShell`（單引號跳脫）或 `Quoting.WindowsArgument` 包起來，**禁止直接字串相加**。
- 會變成指令結構的值（參數名稱、旗標、子命令）不能靠跳脫，要用**格式或白名單**：
  - 參數名稱：`^[A-Za-z_][A-Za-z0-9_-]*$`（`ConfigLoader`）。
  - compose 動作：只接受 `LaunchPlanner.ComposeActions`。
  - ssh 的 `host`、`user`：`SshPolicy` 格式白名單，不可以 `-` 開頭（否則會被 ssh 當成 `-oProxyCommand=...` 這類選項）；`~/.ssh/config` 匯入的 Host 別名也走同一套檢查。
  - 新增類似的下拉選項時，核心層要再驗證一次，不能只相信 UI 的下拉選單。
- 傳給 `.bat`/`.cmd` 的值：`cmd.exe` 不認 PowerShell 的引號，含 `& | < > ^ % ! "` 或換行就拒絕執行。
- 設定檔裡的 `args`、`command` 屬於「使用者自己寫的指令」，照原樣執行；但要**在參數表單的預覽顯示出來**，讓使用者執行前看得到。
- 啟動 PowerShell 一律產生暫存 `.ps1`（`ScriptStore`，放在 `%LOCALAPPDATA%\DevDock\run`）再用 `-File` 執行：
  - **不使用 `-EncodedCommand`**，也**不固定帶 `-ExecutionPolicy Bypass`**。這兩者是惡意程式的典型特徵，在企業 EDR 上容易被攔截或送出告警。
  - 執行原則只在使用者設定 `settings.executionPolicy` 時才帶，值限定 `AppSettings.ExecutionPolicies` 白名單。
  - 腳本第一行會刪除自己（`ScriptStore.SelfDeleteLine`），沒啟動成功的由 `Launcher` 刪除，殘留的在 App 啟動時清掉。
  - 新的啟動方式也要走 `LaunchPlan.Script`，不要自己組 `-Command` 字串。

### 2.3 由設定值組出路徑

- 設定值要當成資料夾或檔案名稱時，用 `PathSafety.IsSafeFolderName` 檢查：不可含 `\`、`/`、磁碟代號、`.`、`..` 與非法檔名字元。
- 組完的路徑用 `PathSafety.IsUnder(root, path)` 確認仍在預期的根目錄之內。
- 會搬移、刪除或改寫檔案的功能，一律排除 `Hidden`、`System`、`ReparsePoint`（符號連結、junction）。

### 2.4 兩層驗證

1. **載入時**（`ConfigLoader.Normalize`）：不合法的項目產生警告並略過，不讓整份設定失效。
2. **執行前**（`LaunchPlanner`、`OrganizerRules`）：再檢查一次，避免日後有呼叫端繞過 `ConfigLoader`（例如拖放、Team Pack、測試程式）。

UI 層（例如 `AddItemDialog`）可以提早顯示錯誤，但**不能只做在 UI**。

### 2.5 機密與 log

- DevDock 不儲存、不傳遞密碼、token、API key。腳本需要時讓腳本自己讀環境變數或 Windows Credential Manager。
- log 不得寫入機密。新增 log 前想一下：這個值可能是 token 嗎？
- log 只記 `DisplayCommand` 與啟動參數，不記暫存腳本的完整內容。
- 使用者在表單輸入的機密，參數要標 `sensitive: true`（SEC-05）：
  - 表單用 `PasswordBox`；`DisplayCommand`（預覽與 log）用 `BuildScriptCommand(..., maskSensitive: true)` 產生，值顯示成 `***`。
  - 實際的值只進暫存腳本，不放進 `LaunchPlan.Arguments`，因為啟動參數會寫進 log。
  - 背景輸出寫 log 或顯示通知前一律經過 `LaunchPlan.MaskSensitive`；是否寫 log 由 `settings.logScriptOutput` 決定。
  - `sensitive` 只能用在 `text`，而且不能有 `default`，`ConfigLoader` 會拒絕。
  - 新的參數來源（例如新的項目類型）要把 sensitive 值放進 `LaunchPlan.SensitiveValues`。
- Serilog 的 message template 只放固定字串，變數一律用 `{Name}` 帶入，不要把組好的字串當 template。

### 2.6 寫回設定檔

- 寫入前先用 `ConfigLoader.Parse` 驗證結果，確認新項目確實被接受，失敗就不寫。
- 寫入前建立 `.bak` 備份，用 UTF-8（無 BOM）寫入，保留使用者的註解。

### 2.7 權限與系統整合

- 維持 `asInvoker`，不要求管理員權限；需要管理員的工作交給工具本身或使用者手動處理。
- 單一實例的 Mutex／EventWaitHandle 使用 `Local\` 命名空間，不跨使用者 session。
- 不開網路監聽 port；若未來需要（例如本機 API），只綁 `127.0.0.1` 並要有驗證。
- 只寫 `HKCU`，不寫 `HKLM`。

### 2.8 原生呼叫（P/Invoke）

- 使用 `Marshal` 配置記憶體，並在 `try/finally` 釋放；icon handle 要 `DestroyIcon`。
- 不開啟 `AllowUnsafeBlocks`，除非有明確的效能需求並經過審查。

### 2.9 相依套件

- 新增套件前確認：維護狀態、下載量、是否真的需要（能用 BCL 就用 BCL）。
- 定期執行（需要網路）：

  ```powershell
  dotnet list DevDock.slnx package --vulnerable --include-transitive
  ```

### 2.10 發佈

- 發佈前先清空 `publish/`，避免殘留 `.pdb`（含本機路徑）或舊檔。
- `win-x64.pubxml` 維持 `DebugType=none`。
- `Directory.Build.props` 在 Release 以 `PathMap` 把 repo 路徑換成 `/_/`，否則組件內記錄的 pdb 路徑會洩漏開發機目錄（SEC-09）。
- 發佈後檢查 exe 中沒有本機路徑或內部名稱：

  ```powershell
  $t = [Text.Encoding]::UTF8.GetString([IO.File]::ReadAllBytes('publish\DevDock.exe')); 'D:\', 'Users\' | % { "$_ : $([regex]::Matches($t, [regex]::Escape($_)).Count)" }
  ```

- 內嵌進 exe 的文件（`config.example.yaml`、`docs/item-types.md`、`CHANGELOG.md`）只用通用範例名稱，不寫客戶、專案或內部系統名稱。
- repo 轉公開前：再檢查其他文件與規格中的本機路徑、內部系統名稱。

## 3. 新功能檢查清單

commit 前逐項確認，不適用的跳過：

- [ ] 新的設定欄位：有沒有可能變成指令、路徑或網址？有的話在 `ConfigLoader` 驗證，並在執行前再驗證一次
- [ ] 新的 `Process.Start`／`UseShellExecute`：`FileName` 來源可信嗎？網址有沒有經過 `UrlPolicy`？
- [ ] 組指令：字串值都經過 `Quoting`？結構性的值有格式或白名單？
- [ ] 檔案操作：路徑經過 `PathSafety`？有排除符號連結？
- [ ] 拖放或匯入：產生的項目和手寫設定走相同的驗證？
- [ ] log：會不會寫入機密或使用者輸入的完整內容？使用者輸入的機密有沒有走 `sensitive` 遮罩？
- [ ] 有對應的測試放在 `tests/DevDock.Core.Tests/SecurityTests.cs`（正常值通過、惡意值被擋）

## 4. 修補紀錄

2026-11-27 資安掃描的 9 項發現與處理狀態：

| 編號 | 風險 | 內容 | 狀態 |
|---|---|---|---|
| SEC-01 | 高 | `url` 未限制協定 | ✅ 已修：`UrlPolicy`；`http`/`https` 加白名單（預設 `obsidian`），危險協定一律拒絕 |
| SEC-02 | 中 | 參數名稱、compose 動作、批次檔參數 | ✅ 已修：參數名稱格式、compose 白名單、`.bat` 拒絕 cmd 特殊字元 |
| SEC-03 | 中 | `-ExecutionPolicy Bypass -EncodedCommand` 易觸發 EDR | ✅ 已修：改用暫存 `.ps1` 加 `-File`，執行原則預設沿用系統設定、可由 `settings.executionPolicy` 指定；團隊設定包的信任確認仍待 v3（見第 5 節） |
| SEC-04 | 中 | `typeMap` 路徑遍歷 | ✅ 已修：`PathSafety.IsSafeFolderName` 加 `IsUnder` 最後防線 |
| SEC-05 | 中 | log 留存參數與腳本輸出 | ✅ 已修（0.3.3）：`sensitive` 參數在預覽、log、背景輸出中遮罩；`settings.logScriptOutput` 可關閉輸出記錄 |
| SEC-06 | 低 | 下載整理未排除符號連結 | ✅ 已修 |
| SEC-07 | 低 | 未使用的 `AllowUnsafeBlocks` | ✅ 已移除 |
| SEC-08 | 低 | Edge 參數未以 `--` 分隔、profile 未驗證 | ✅ 已修：`UrlPolicy.IsValidBrowserProfile` 只接受 profile 資料夾名稱的格式（載入設定與啟動前兩層都檢查），Edge 參數在網址前加 `--` |
| SEC-09 | 低 | `publish/` 殘留 pdb、文件含本機路徑 | ✅ pdb 已清；0.3.3 起以 `PathMap` 移除 exe 內的 pdb 路徑、內嵌文件改用通用名稱；文件脫敏已在轉公開前完成：掃描全部 git 歷史，沒有本機路徑、帳號、內部位址或機密 |

## 5. 待處理項目與時機

| 時機 | 項目 | 做法 |
|---|---|---|
| v3 團隊設定包之前 | 信任確認機制 | 匯入或更新設定包時，列出新增或變更的 `command`、`args`、`path`、`tools`，使用者確認後才生效 |
| repo 轉公開後（持續） | 審查外部 PR | `Security/` 與 `Launching/` 的變更逐行審查；只發佈自己打包的 exe 並附 SHA256（`tools/pack.ps1` 會產生） |
