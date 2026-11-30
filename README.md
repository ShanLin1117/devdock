# DevDock

給在 Windows 企業環境工作的 Java／.NET 工程師與系統工程師使用的**開發工作站**。

DevDock 常駐在系統匣，把每天要開的工具、專案、網址和自動化腳本集中在同一個視窗，點一下就開。另外內建下載資料夾自動整理、指定 JDK 的終端機、Spring Boot 啟動和 Port 佔用查詢。

- 原生 WPF、單一 exe、**不需要管理員權限**
- 不需要帳號、不連雲端、不蒐集使用資料，內網環境可用
- 設定檔是 YAML，可以放進 git、分享給團隊

## 功能

| 功能 | 說明 |
|---|---|
| 系統匣常駐 | 雙擊圖示開啟主視窗；關閉視窗只會縮回系統匣；只允許一個實例 |
| 啟動台 | 依分類顯示所有項目，依 `priority` 排序；上方搜尋框打字篩選，按 Enter 開啟第一筆 |
| 管理項目 | 「新增」按鈕或把檔案／資料夾拖進視窗新增；卡片右上角的星號加入或移出「常用」；右鍵選單「從啟動台移除」。都會寫回設定檔並保留註解，寫入前備份成 `config.yaml.bak` |
| 啟動項目類型 | 一般程式／捷徑／Store app、資料夾、網址（可指定 Edge profile）、VS Code、Visual Studio `.sln`、腳本、終端機、Spring Boot、docker compose、SSH 主機 |
| 帶參數的腳本 | 在設定檔定義參數，點選後跳出表單（文字、勾選、下拉），並即時預覽將執行的指令 |
| 指定 JDK 的終端機 | 自動偵測已安裝的 JDK，開啟已設定好 `JAVA_HOME` 和 `PATH` 的 Windows Terminal 分頁 |
| Spring Boot 啟動 | 自動判斷 `mvnw.cmd`／`gradlew.bat`／`mvn`，選擇 profile 後啟動；啟動前檢查 port 是否被佔用 |
| docker compose | `up -d`、`down`、`logs -f` 等；Docker Desktop 沒開時會詢問是否先啟動 |
| SSH 主機連線 | 自動列出 `~/.ssh/config` 的 Host，也可以手動加主機；點選後開 Windows Terminal 分頁執行 `ssh`。正式機（`env: prod` 或 `ssh.prodHosts`）連線前會確認，分頁顯示紅色 |
| Port 工具 | 查詢 port 被哪個程序佔用，確認後可以結束該程序 |
| 下載整理 | 監控下載資料夾，把新檔案搬到 `yyyy-MM-dd\`（可選擇再依類型分資料夾） |
| 設定檔自動重新載入 | 存檔後自動套用；語法錯誤時保留原本的設定並通知錯誤行號 |
| 開機自動啟動 | 設定 `startWithWindows: true` 即可（寫入目前使用者的 Run 機碼） |

## 系統需求

- Windows 10 / 11（x64）
- [Windows Terminal](https://aka.ms/terminal)（建議，用來開啟腳本與終端機分頁；沒有的話會改開 PowerShell 視窗）
- [PowerShell 7](https://aka.ms/powershell)（建議；沒有的話使用 Windows PowerShell 5.1）
- 從原始碼建置需要 [.NET 10 SDK](https://dotnet.microsoft.com/download)

發佈版的 exe 已內含 .NET runtime，不需要另外安裝。

## 安裝

1. 從原始碼發佈（見下方「開發」），或取得已發佈的 `DevDock.exe`。
2. 把 `DevDock.exe` 放到固定位置，例如 `%LOCALAPPDATA%\Programs\DevDock\`。
3. 執行 `DevDock.exe`。第一次啟動會在 `%APPDATA%\DevDock\config.yaml` 建立範例設定檔，並開啟主視窗。
4. 從系統匣選單「開啟設定檔」編輯，存檔後立即生效。
5. 要開機自動啟動的話，在設定檔設定 `settings.startWithWindows: true`。

## 使用方式

| 操作 | 方式 |
|---|---|
| 開啟／隱藏主視窗 | 雙擊系統匣圖示，或再執行一次 `DevDock.exe` |
| 搜尋 | 開啟視窗後直接打字；`Ctrl+F` 回到搜尋框 |
| 開啟第一筆結果 | `Enter` |
| 清除搜尋／隱藏視窗 | `Esc` |
| 系統匣右鍵選單 | 下載整理開關、整理現有下載檔案、開啟設定檔、重新載入、開啟 log 資料夾、關於 DevDock、結束 |
| 版本與更新紀錄 | 側欄「關於」或點狀態列的版本號；升級後第一次啟動會通知新版重點 |
| 類型說明 | 新增表單右上角「類型說明」，用瀏覽器開啟目前類型的說明 |

命令列參數：

| 參數 | 說明 |
|---|---|
| `--show` | 啟動時直接開啟主視窗 |
| `--config <path>` | 使用指定的設定檔（測試或多組設定時使用） |

## 設定檔

完整範例請見 [config.example.yaml](config.example.yaml)。

```yaml
settings:
  startWithWindows: false
  browser: edge              # url 項目預設的瀏覽器：default 或 edge

jdks: {}                     # 自動偵測；需要時可以覆寫，例如 "17": 'C:\jdk-17'
commonPorts: [8080, 5432, 1433]

services:
  downloadOrganizer:
    enabled: true
    watchPath: '%USERPROFILE%\Downloads'
    targetPath: '%USERPROFILE%\Downloads\Organized'
    groupByType: false

categories:
  - name: 開發工具
    items:
      - { name: VS Code, type: app, path: '%LOCALAPPDATA%\Programs\Microsoft VS Code\Code.exe', priority: 1 }
  - name: 腳本
    items:
      - name: 部署
        type: script
        path: 'D:\scripts\Deploy.ps1'
        params:
          - { name: Tag, type: text, required: true }
          - { name: DryRun, type: switch, default: "true" }
```

### 項目類型

每種類型的用途、欄位、範例與怎麼選，請見[項目類型說明](docs/item-types.md)。

| type | 必要欄位 | 選填欄位 |
|---|---|---|
| `app` | `path`（exe、`.lnk` 或 `shell:AppsFolder\<AppID>`） | `args`、`workingDir` |
| `folder` | `path` | |
| `url` | `url` | `browser`（`default`／`edge`）、`profile` |
| `vscode` | `path`（資料夾或 `.code-workspace`） | `args` |
| `vs` | `path`（`.sln`） | |
| `script` | `path` | `shell`（`pwsh`／`powershell`／`cmd`）、`terminal`、`params`、`args`、`workingDir` |
| `terminal` | | `jdk`、`workingDir`、`command` |
| `springboot` | `path`（專案資料夾） | `jdk`、`profiles`、`defaultProfile`、`port`、`args` |
| `compose` | `path`（資料夾或 compose 檔）或 `file` | `args` |
| `ssh` | `host`（IP、主機名稱或 ssh config 別名） | `user`、`port`、`identityFile`、`env`、`args`（其他 ssh 選項） |

所有項目都可以加上 `priority`（數字越小越前面）、`favorite`（`true` 顯示在「常用」；沒填時 `priority: 1` 的項目視為常用）和 `description`（顯示在提示文字）。

### SSH 主機

`ssh` 區段控制自動匯入 `~/.ssh/config`：

| 欄位 | 預設 | 說明 |
|---|---|---|
| `importConfig` | `true` | 是否列出 ssh config 的 Host（萬用字元的 Host 不列；`Host a 10.0.0.1` 這種多個名稱只列第一個） |
| `configPath` | `%USERPROFILE%\.ssh\config` | ssh config 位置 |
| `category` | `主機連線` | 匯入的主機放在哪個分類 |
| `prodHosts` | `[]` | 正式機的 Host 樣式（支援 `*` `?`） |
| `exclude` | `[]` | 不要列出的 Host 樣式 |

匯入的主機每次載入設定時重新讀取，不會寫進 DevDock 設定檔，所以不能加星號或從啟動台移除；要調整請改 ssh config，或在設定檔手動寫一個相同 `host` 的 `ssh` 項目（手動的優先）。DevDock 不儲存密碼，建議使用金鑰登入。

### 腳本參數

| 參數 type | 表單元件 | 傳給 PowerShell 腳本的方式 |
|---|---|---|
| `text` | 文字框 | `-Name 'value'`（空白時不傳） |
| `switch` | 勾選框 | 勾選時傳 `-Name` |
| `select` | 下拉選單（`options`） | `-Name 'value'` |

`.bat`／`.cmd` 腳本只接受位置參數：`text`、`select` 依序傳值，`switch` 勾選時傳 `-Name`。

### Store app 的 AppID

在 PowerShell 執行下列指令，可以查到 Store 版 app 的 AppID：

```powershell
Get-StartApps | Where-Object Name -match 'Claude|Terminal'
```

### 安全性

設定檔**不要放密碼、token 等機密**。腳本需要的話，請讓腳本自己讀環境變數或 Windows Credential Manager，DevDock 不經手。

`url` 項目只允許 `http`、`https`，以及 `settings.allowedUrlSchemes` 列出的協定（預設 `obsidian`）；`file:`、UNC 網路路徑與已知危險協定一律不開啟。開發規則見[資安開發準則](docs/security-guidelines.md)。

終端機、腳本、Spring Boot、compose、ssh 項目會先在 `%LOCALAPPDATA%\DevDock\run` 產生暫存 `.ps1`，再以 `pwsh -File` 執行，腳本啟動後會自己刪除；不使用 `-EncodedCommand`，也不強制 `-ExecutionPolicy Bypass`。如果公司政策擋掉這些腳本，可以在設定檔加上 `settings.executionPolicy`（例如 `RemoteSigned`）。

參數表單中的密碼或 token 請在參數加上 `sensitive: true`：表單會遮罩輸入，指令預覽、log 與背景執行的輸出中都顯示成 `***`。背景腳本的輸出預設會寫進 log，不想記錄時可設定 `settings.logScriptOutput: false`。

## 檔案位置

| 用途 | 位置 |
|---|---|
| 設定檔 | `%APPDATA%\DevDock\config.yaml` |
| log | `%LOCALAPPDATA%\DevDock\logs\devdock-yyyyMMdd.log`（單檔上限 10 MB，最多保留 14 個檔，舊檔自動刪除） |
| 暫存啟動腳本 | `%LOCALAPPDATA%\DevDock\run\devdock-*.ps1`（啟動後自動刪除） |
| 說明文件 | `%LOCALAPPDATA%\DevDock\help\`（開啟說明時產生的 HTML，可隨時刪除） |
| 開機自動啟動 | `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` 的 `DevDock` 值 |

## 開發

```powershell
# 建置
dotnet build DevDock.slnx

# 執行單元測試
dotnet test DevDock.slnx

# 直接執行（開啟主視窗）
dotnet run --project src/DevDock.App -- --show

# 發佈成單一 exe，輸出到 publish\DevDock.exe
dotnet publish src/DevDock.App -p:PublishProfile=win-x64
```

### 專案結構

```
devdock/
├── src/
│   ├── DevDock.Core/          # 與 UI 無關的邏輯（可單元測試）
│   │   ├── Configuration/     # YAML 設定檔模型、載入、監看、局部改寫
│   │   ├── Launching/         # 指令組合（LaunchPlanner）、工具定位、執行
│   │   ├── Jdk/               # JDK 偵測
│   │   ├── Downloads/         # 下載整理規則與服務
│   │   ├── Ports/             # Port 佔用查詢
│   │   ├── Docker/            # Docker 狀態
│   │   ├── Security/          # 網址協定與路徑安全檢查
│   │   ├── Startup/           # 開機自動啟動
│   │   └── Logging/           # Serilog 設定
│   └── DevDock.App/           # WPF 介面、系統匣、主視窗、參數表單
├── tests/DevDock.Core.Tests/  # xUnit 單元測試
├── specs/mvp/                 # 需求規格
├── docs/roadmap.md            # 後期目標
├── tools/generate-icon.ps1    # 產生 App 圖示（src/DevDock.App/Assets/devdock.ico）
└── config.example.yaml        # 設定檔範例（同時內嵌為第一次啟動的範本）
```

### 主要套件

| 用途 | 套件 |
|---|---|
| YAML 解析 | YamlDotNet |
| 系統匣圖示 | H.NotifyIcon.Wpf |
| MVVM | CommunityToolkit.Mvvm |
| 日誌 | Serilog（File sink） |
| 測試 | xUnit |

## 文件

- [使用手冊](docs/user-guide.md)（含畫面截圖，給第一次使用的人；已內嵌在 exe，也可從系統匣選單「使用手冊」開啟）
- [項目類型說明](docs/item-types.md)
- [MVP 需求規格](specs/mvp/requirements.md)
- [更新紀錄](CHANGELOG.md)
- [後期目標（Roadmap）](docs/roadmap.md)
- [資安開發準則](docs/security-guidelines.md)
- [參與貢獻](CONTRIBUTING.md)
- [資安政策與弱點回報](SECURITY.md)

## 參與貢獻

歡迎回報問題、提出建議與發 Pull Request。請先閱讀[參與貢獻](CONTRIBUTING.md)；DevDock 會依設定啟動程式，資安相關規則比一般專案嚴格。發現資安弱點請依[資安政策](SECURITY.md)私下回報，不要開公開 issue。

## 授權

以 [MIT 授權](LICENSE)釋出。
