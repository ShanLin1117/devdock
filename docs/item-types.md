# 項目類型說明

> 第一次使用請先看[使用手冊](user-guide.md)。本文件是各類型欄位的參考。

新增項目時要選「類型」和「分類」，兩者用途不同：

| 欄位 | 決定什麼 | 例子 |
|---|---|---|
| **類型**（`type`） | 點下去之後**怎麼開啟**：用什麼程式、要不要跳出表單、要不要開終端機。選錯會打不開 | 程式、網址、腳本、SSH 主機 |
| **分類** | 卡片**放在啟動台哪一區**，純粹是你自己取的資料夾名稱，和怎麼開無關 | 開發工具、AI 工具、主機連線 |

同一個分類可以放不同類型的項目。例如「主機連線」分類裡可以同時有 SSH 主機和主機的管理網頁（網址）；Claude Code 的類型是「終端機」，但放在「AI 工具」分類。

> 所有類型都可以另外設定：`description`（卡片上的說明）、`priority`（數字越小排越前面）、`favorite`（加到「常用」）。

## 快速對照

| 表單上的名稱 | type | 點下去會… | 必填 |
|---|---|---|---|
| [程式／捷徑](#程式捷徑app) | `app` | 啟動程式 | `path` |
| [資料夾](#資料夾folder) | `folder` | 用檔案總管開資料夾 | `path` |
| [網址](#網址url) | `url` | 用瀏覽器開網頁 | `url` |
| [VS Code 專案](#vs-code-專案vscode) | `vscode` | 用 VS Code 開資料夾或工作區 | `path` |
| [Visual Studio 方案](#visual-studio-方案vs) | `vs` | 用 Visual Studio 開 `.sln` | `path` |
| [腳本](#腳本script) | `script` | 執行 `.ps1`／`.bat`／`.cmd`，可先跳出參數表單 | `path` |
| [終端機](#終端機terminal) | `terminal` | 開 Windows Terminal 分頁，可指定 JDK、預先執行指令 | 無 |
| [Spring Boot 專案](#spring-boot-專案springboot) | `springboot` | 選 profile 後在終端機啟動專案 | `path` |
| [docker compose](#docker-composecompose) | `compose` | 選動作（up／down／logs…）後在終端機執行 | `path` 或 `file` |
| [SSH 主機](#ssh-主機ssh) | `ssh` | 開終端機分頁連線到主機 | `host` |

---

## 程式／捷徑（`app`）

啟動一般程式。適合 IDE、資料庫工具、FileZilla 這類桌面應用程式。

| 欄位 | 說明 |
|---|---|
| `path` | 執行檔（`.exe`）、捷徑（`.lnk`），或 Store 版 app 的 `shell:AppsFolder\<AppID>` |
| `args` | 選填，啟動參數 |
| `workingDir` | 選填，工作目錄；預設為執行檔所在資料夾 |

```yaml
- name: DBeaver
  type: app
  path: '%LOCALAPPDATA%\DBeaver\dbeaver.exe'
```

**Store 版 app**（例如 Windows Terminal、Claude 桌面版）沒有固定的 exe 路徑，要用 AppID。在 PowerShell 查詢：

```powershell
Get-StartApps | Where-Object Name -match 'Terminal'
```

把查到的 AppID 填成 `shell:AppsFolder\Microsoft.WindowsTerminal_8wekyb3d8bbwe!App`。

## 資料夾（`folder`）

用檔案總管開啟資料夾。適合常用的專案根目錄、共用資料夾、下載整理後的資料夾。

| 欄位 | 說明 |
|---|---|
| `path` | 資料夾路徑 |

```yaml
- name: 專案根目錄
  type: folder
  path: 'D:\projects'
```

## 網址（`url`）

用瀏覽器開網頁。適合 GitLab、Jenkins、Swagger UI、內部系統。

| 欄位 | 說明 |
|---|---|
| `url` | 網址；允許 `http`、`https`，以及 `settings.allowedUrlSchemes` 列出的協定（預設 `obsidian`） |
| `browser` | 選填，`default`（系統預設瀏覽器）或 `edge`；沒填時用 `settings.browser` |
| `profile` | 選填，Edge 的 profile 資料夾名稱，例如 `Default`、`Profile 1` |

```yaml
- name: Swagger UI（8080）
  type: url
  url: http://localhost:8080/swagger-ui/index.html
  browser: edge
```

> 基於安全考量，`file:`、網路路徑（`\\主機\共用`）與已知危險的協定一律不開啟，詳見[資安開發準則](security-guidelines.md)。

## VS Code 專案（`vscode`）

用 VS Code 開啟資料夾或工作區檔。和「程式」類型開 VS Code 的差別是：這個會**直接開到指定的專案**。

| 欄位 | 說明 |
|---|---|
| `path` | 專案資料夾，或 `.code-workspace` 工作區檔 |
| `args` | 選填，例如 `--new-window` |

```yaml
- name: 我的 API
  type: vscode
  path: 'D:\projects\my-api'
```

## Visual Studio 方案（`vs`）

開啟 `.sln`／`.slnx` 方案檔。會交給 Windows 的檔案關聯處理，所以會用方案對應的 Visual Studio 版本開啟。

| 欄位 | 說明 |
|---|---|
| `path` | 方案檔路徑 |

```yaml
- name: 訂單系統
  type: vs
  path: 'D:\projects\MySolution\MySolution.sln'
```

> 只想開 Visual Studio 本身（不開方案）的話，請用「程式」類型指向 `devenv.exe`。

## 腳本（`script`）

執行 PowerShell 或批次檔腳本。可以在設定檔定義參數，點選後先跳出表單填寫，並即時預覽將執行的指令。

| 欄位 | 說明 |
|---|---|
| `path` | 腳本路徑（`.ps1`、`.bat`、`.cmd`） |
| `shell` | 選填：`pwsh`（PowerShell 7，`.ps1` 預設）、`powershell`（Windows PowerShell 5.1）、`cmd`（`.bat`／`.cmd` 預設） |
| `terminal` | 選填，預設 `true`：在 Windows Terminal 分頁執行，看得到輸出；`false`：在背景執行，結束後跳通知顯示結果 |
| `params` | 選填，參數表單（見下表） |
| `args` | 選填，固定附加在最後的參數 |
| `workingDir` | 選填，預設為腳本所在資料夾 |

參數表單：

| 參數 type | 表單元件 | 傳給腳本的方式 |
|---|---|---|
| `text` | 文字框 | `-名稱 '值'`（空白時不傳） |
| `switch` | 勾選框 | 勾選時傳 `-名稱` |
| `select` | 下拉選單，選項寫在 `options` | `-名稱 '值'` |

`text` 參數加上 `sensitive: true` 表示這是密碼或 token：表單改成遮罩輸入，指令預覽、log 和背景執行的輸出中都會顯示成 `***`。`sensitive` 參數不能設定 `default`，機密不要寫在設定檔裡。

```yaml
- name: 部署
  type: script
  path: 'D:\scripts\Deploy.ps1'
  params:
    - { name: Tag, label: 版本 Tag, type: text, required: true }
    - { name: Env, type: select, options: [dev, uat, prod], default: dev }
    - { name: DryRun, label: 只試跑, type: switch, default: "true" }
    - { name: Token, label: 部署 Token, type: text, sensitive: true }
```

> 新增表單只能建立基本的腳本項目；需要參數表單時，請加入後再到設定檔補上 `params`。

## 終端機（`terminal`）

開一個 Windows Terminal 的 PowerShell 分頁。可以預先切好 JDK 版本，或開啟後自動執行指令。

| 欄位 | 說明 |
|---|---|
| `jdk` | 選填，JDK 主版本（例如 `"17"`）；會自動設定好 `JAVA_HOME` 和 `PATH`，只影響這個分頁 |
| `workingDir` | 選填，起始目錄；預設為使用者資料夾 |
| `command` | 選填，開啟後執行的 PowerShell 指令 |

```yaml
- name: Terminal (JDK 17)
  type: terminal
  jdk: "17"
  workingDir: 'D:\projects'

- name: Claude Code
  type: terminal
  workingDir: 'D:\projects'
  command: '& "$env:APPDATA\npm\claude.cmd"'
```

> 已安裝的 JDK 會自動偵測，主視窗左下角會列出偵測到的版本。偵測不到的話，在設定檔的 `jdks` 補上路徑。

## Spring Boot 專案（`springboot`）

在終端機分頁啟動 Spring Boot 專案，啟動前可以選 profile。

| 欄位 | 說明 |
|---|---|
| `path` | 專案資料夾 |
| `jdk` | 選填，指定 JDK 版本 |
| `profiles` | 選填，可選的 profile，例如 `[local, dev]`；有填時點選後會跳出下拉選單 |
| `defaultProfile` | 選填，預設的 profile；沒填時用 `profiles` 的第一個 |
| `port` | 選填，啟動前檢查這個 port 是否被佔用；被佔用時可以開 Port 工具查看是哪個程式 |
| `args` | 選填，附加在啟動指令後面 |

啟動方式會自動判斷：專案內有 `mvnw.cmd` 就用 Maven Wrapper，有 `gradlew.bat` 就用 Gradle Wrapper，都沒有則用 `mvn spring-boot:run`。

```yaml
- name: my-api（local）
  type: springboot
  path: 'D:\projects\my-api'
  jdk: "17"
  profiles: [local, dev]
  port: 8080
```

## docker compose（`compose`）

在終端機分頁執行 `docker compose`。點選後先選動作：`up -d`、`down`、`logs -f`、`ps`、`restart`。

| 欄位 | 說明 |
|---|---|
| `path` | compose 檔所在的資料夾，或直接指定 compose 檔 |
| `file` | 選填，compose 檔路徑（檔名不是標準的 `compose.yaml`／`docker-compose.yml` 時使用） |
| `args` | 選填，附加在指令後面 |

Docker Desktop 沒開時會詢問是否先啟動，終端機會等 Docker Engine 就緒後再執行。

```yaml
- name: 本機 DB 與 Redis
  type: compose
  path: 'D:\projects\my-api\docker'
```

## SSH 主機（`ssh`）

開 Windows Terminal 分頁，執行 `ssh` 連線到主機。

**大多數情況不用手動新增**：DevDock 會自動列出 `~/.ssh/config` 裡的 Host，放在「主機連線」分類，點選後執行 `ssh <別名>`，使用者、port、金鑰都沿用 ssh config 的設定。ssh config 沒有的主機，才需要手動新增。

| 欄位 | 說明 |
|---|---|
| `host` | IP、主機名稱，或 ssh config 的 Host 別名 |
| `user` | 選填，登入帳號；沒填時由 ssh 決定 |
| `port` | 選填，預設 22 |
| `identityFile` | 選填，私鑰檔路徑（`ssh -i`） |
| `env` | 選填，環境標籤，例如 `dev`、`uat`、`prod`；會顯示在卡片右上角 |
| `args` | 選填，其他 ssh 選項，例如轉發 port：`-L 5432:localhost:5432` |

```yaml
- name: 測試機 web-01
  type: ssh
  host: 10.0.0.11
  user: deploy
  env: uat
```

**正式環境防呆**：`env` 設為 `prod`（或在設定檔 `ssh.prodHosts` 列出），卡片會顯示紅色 PROD 標籤，連線前會跳出確認，終端機分頁也會顯示成紅色。

> DevDock 不儲存密碼。需要輸入密碼的主機會在終端機裡由 ssh 詢問；建議改用金鑰登入。

---

## 拖放新增時的自動判斷

把檔案或資料夾拖進主視窗，會依下表判斷類型，再開啟新增表單讓你確認：

| 拖進來的東西 | 判斷為 |
|---|---|
| `.exe`、`.lnk` 捷徑 | 程式／捷徑 |
| `.url` 網址捷徑 | 網址 |
| `.sln`、`.slnx` | Visual Studio 方案 |
| `.code-workspace` | VS Code 專案 |
| `.ps1`、`.bat`、`.cmd` | 腳本 |
| `compose.yaml`、`docker-compose.yml` 等 | docker compose |
| 有 `pom.xml`、`mvnw`、`build.gradle` 的資料夾 | Spring Boot 專案 |
| 有 `.git`、`package.json`、`.vscode` 的資料夾 | VS Code 專案 |
| 其他資料夾 | 資料夾 |

判斷錯了可以在表單上直接改類型。

## 常見問題

**程式、VS Code 專案、Visual Studio 方案怎麼選？**
只想開工具本身用「程式」；想直接開到某個專案，VS Code 用「VS Code 專案」，.NET 方案用「Visual Studio 方案」。

**終端機和腳本怎麼選？**
要執行一個固定的腳本檔（尤其需要填參數）用「腳本」；只是想開一個準備好環境（JDK、目錄）的命令列，或執行一行指令，用「終端機」。

**SSH 主機和終端機（command 寫 ssh）有什麼不同？**
「SSH 主機」會檢查主機格式、支援正式環境防呆，也能自動匯入 ssh config，連主機請用這個。

**卡片上的星號和 `priority` 是什麼關係？**
星號（`favorite`）決定是否出現在「常用」；`priority` 只決定同一分類內的排序。沒設定 `favorite` 的項目，`priority: 1` 會視為常用。
