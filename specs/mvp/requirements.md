# DevDock MVP 需求規格

- 狀態：草稿，待確認
- 建立日期：2026-11-27
- 適用範圍：第一版（MVP）

---

## 1. 背景與目標

每天上班要分別找出並開啟 VS Code、Docker Desktop、Claude 等開發工具，另外還有一些自己寫的自動化腳本（下載資料夾整理、版本拉平、批次 pull）散落在不同目錄，每次都要找路徑、記參數。

DevDock 是一個**常駐在 Windows 系統匣的個人工作站 app**，用來：

1. 把常用工具、專案、網址、腳本集中在同一個視窗，點一下就開。
2. 把原本要手動執行的常駐腳本（DownloadOrganizer）變成 app 內建的背景服務。
3. 補上 Spring Boot 開發常用的小功能（指定 JDK、啟動專案、Port 佔用處理）。

設計上以「個人使用為主、未來可以分享給同事」為前提：**程式和個人設定完全分開**，repo 不含任何個人路徑、內網位址或機密。

## 2. 已確認的決策

| 項目 | 決定 |
|---|---|
| 名稱 | DevDock（repo／資料夾 `devdock`，exe 與 namespace `DevDock`） |
| 技術 | .NET 10（LTS）+ WPF |
| 設定方式 | YAML 設定檔，不做 GUI 編輯器 |
| 介面 | 常駐系統匣，雙擊圖示開啟主視窗 |
| 啟動方式 | 分類收納，使用者自己挑要開哪個；不做一鍵全開 |
| DownloadOrganizer | 用 C# 內建改寫，不呼叫原本的 `.ps1` |
| 發佈 | self-contained 單一 exe，不需要另外安裝 .NET runtime，也不需要管理員權限 |
| 專案位置 | 資料夾 `devdock`，GitHub private repo |

## 3. 功能需求

### REQ-1 系統匣常駐與單一實例

- app 啟動後只在系統匣顯示圖示，不出現在工作列。
- 雙擊系統匣圖示：開啟或關閉主視窗。
- 主視窗按右上角關閉時縮回系統匣，不結束 app。
- 右鍵選單包含：
  - 開啟主視窗
  - 下載整理：啟用／停用（顯示目前狀態）
  - 整理現有下載檔案⋯
  - 重新載入設定
  - 開啟設定檔
  - 結束
- 同時只能有一個 app 執行；重複執行時，喚醒已在執行的那一個並開啟主視窗。

**驗收**：重複點兩次 exe 只會出現一個系統匣圖示；關閉主視窗後 app 仍在系統匣。

### REQ-2 YAML 設定檔

- 設定檔位置：`%APPDATA%\DevDock\config.yaml`。
- 第一次啟動找不到設定檔時，用內建範本產生一份，並提示使用者編輯。
- 設定檔儲存後**自動重新載入**，不用重啟 app。
- 設定檔有語法錯誤時：**保留上一份可用的設定**，用通知顯示錯誤訊息和行號，不讓 app 當掉。
- 路徑欄位支援環境變數展開，例如 `%USERPROFILE%`、`%LOCALAPPDATA%`。
- 設定檔**不放機密**；腳本需要的 token 一律由腳本自己讀環境變數，app 不經手。
- repo 只放 `config.example.yaml`，不放個人的 `config.yaml`。

**驗收**：修改設定檔並存檔，主視窗內容在 2 秒內更新；故意寫錯 YAML，app 跳出錯誤通知，畫面維持原樣。

### REQ-3 主視窗

- 依設定檔中的**分類**分組顯示項目，例如開發工具、資料庫、專案、腳本、終端機、網站。
- 同一分類內依 `priority` 排序，數字小的排前面；沒有填寫的排最後。
- 每個項目顯示圖示和名稱：exe 從檔案本身取得圖示，其他類型用內建圖示。
- 上方有搜尋框，可以用名稱篩選所有分類的項目；開啟視窗時游標就在搜尋框，打字後按 Enter 直接開啟第一筆結果。
- 單擊項目就啟動；帶參數的項目會先跳出參數表單（見 REQ-5）。

**驗收**：輸入「dbe」只顯示 DBeaver，按 Enter 即可開啟。

### REQ-4 啟動項目類型

| type | 說明 | 範例 |
|---|---|---|
| `app` | 執行 exe、`.lnk` 捷徑，或 Store 版 app（`shell:AppsFolder\<AppID>`） | VS Code、Claude、Codex、Postman |
| `folder` | 用檔案總管開啟資料夾 | 專案根目錄 |
| `url` | 用瀏覽器開啟網址，可以指定 Edge profile | GitLab、Swagger UI |
| `vscode` | 用 VS Code 開啟資料夾或 `.code-workspace` | 某個 Spring Boot 專案 |
| `vs` | 用 Visual Studio 開啟 `.sln` | .NET 專案 |
| `script` | 執行腳本或指令（見 REQ-5） | `all-pull.bat`、`RunTagMerge.ps1` |
| `terminal` | 開 Windows Terminal，可以指定 JDK 和起始目錄（見 REQ-6） | Terminal (JDK 17) |
| `springboot` | 啟動 Spring Boot 專案（見 REQ-7） | 某個 API 服務 |
| `compose` | docker compose 起停（見 REQ-8） | 本機的 DB、Redis |

- 共用欄位：`name`、`type`、`priority`（選填）、`args`（選填）、`workingDir`（選填）。
- 啟動失敗時（例如路徑不存在），用通知顯示原因，並寫入 log。

**驗收**：每一種 type 至少有一筆範例可以正常開啟。

### REQ-5 帶參數的腳本

- `script` 項目可以定義 `params`，點選後先跳出參數表單，填完再執行。
- 參數型別：
  - `text`：文字框，可以設定 `required`
  - `switch`：勾選框，對應 PowerShell 的 `-Name` switch
  - `select`：下拉選單，選項寫在設定檔
- `shell` 可以是 `pwsh`（預設）、`powershell` 或 `cmd`。
- `terminal: true`（預設）時，在 **Windows Terminal 的新分頁**執行，讓腳本的互動問答（如 `y/N`）和輸出都看得到；`terminal: false` 則在背景執行，完成後用通知回報結束碼。
- 表單上要顯示實際要執行的完整指令，讓使用者確認。

**驗收**：點「版本拉平」，填入 Tag 並勾選 DryRun 後，Windows Terminal 開新分頁執行 `RunTagMerge.ps1 -Tag <值> -DryRun`。

### REQ-6 JDK 偵測與指定 JDK 的終端機

- 啟動時自動掃描常見的 JDK 安裝位置：
  - `C:\Program Files\Eclipse Adoptium\`
  - `C:\Program Files\Microsoft\`
  - `C:\Program Files\Java\`
  - `C:\Program Files\Zulu\`
- 依主版本號建立對照表（8、17、21、25…）。同一個主版本有多個安裝時，取最新的。
- 設定檔可以用 `jdks:` 覆寫或補充路徑。
- `terminal` 項目指定 `jdk: 17` 時，開啟的 Windows Terminal 分頁已經設好 `JAVA_HOME`，並把對應的 `bin` 放在 `PATH` 最前面。
- 只影響該分頁，不修改系統或使用者層級的環境變數。

> 原本的 `switch-jdk.bat` 寫死的是 17.0.17、21.0.9、25.0.1，但電腦上實際裝的已經是 17.0.21、21.0.13、25.0.5，這正是改成自動偵測的原因。

**驗收**：點「Terminal (JDK 17)」，在新分頁執行 `java -version` 顯示 17。

### REQ-7 Spring Boot 專案啟動

- `springboot` 項目設定：專案路徑、JDK 版本、可選的 profile 清單、預設 profile。
- 依專案內容自動判斷建置工具：
  - 有 `mvnw.cmd` → `mvnw.cmd spring-boot:run -Dspring-boot.run.profiles=<profile>`
  - 有 `gradlew.bat` → `gradlew.bat bootRun --args='--spring.profiles.active=<profile>'`
  - 都沒有時，退回使用系統的 `mvn`
- 點選時先選 profile，然後在 Windows Terminal 新分頁、套用指定的 JDK 後執行。
- 可以額外設定 `port`；啟動前若該 port 已被佔用，就提示使用者，並提供「查看佔用程序」的入口（連到 REQ-9）。

**驗收**：選 `local` profile 後，新分頁用指定 JDK 執行對應的啟動指令。

### REQ-8 docker compose 起停

- `compose` 項目設定 compose 檔所在目錄（或檔案路徑）。
- 點選後提供三個動作：`up -d`、`down`、`logs -f`，都在 Windows Terminal 新分頁執行。
- 執行前先檢查 Docker Desktop 有沒有在跑；沒有的話詢問是否要先啟動它。

**驗收**：Docker Desktop 沒開時點 `up -d`，會先詢問要不要啟動 Docker Desktop。

### REQ-9 Port 佔用查詢

- 主視窗提供一個 Port 工具：輸入 port，顯示佔用的 PID、程序名稱、執行檔路徑。
- 設定檔可以列出常用 port（例如 8080、8081、5432、1433、6379），做成快速按鈕。
- 可以結束佔用的程序：**一定要先確認**，並顯示程序名稱和 PID。
- 結束系統程序或權限不足時，顯示錯誤訊息，不要靜默失敗。

**驗收**：用某個程式佔住 8080 後查詢，顯示正確的程序；確認後該程序結束，8080 被釋放。

### REQ-10 下載資料夾自動整理（內建服務）

以原本的 `DownloadOrganizer.ps1` 為基礎改寫，行為如下：

**監控與搬移**
- 用 `FileSystemWatcher` 監控 `watchPath` 最上層的檔案，不處理子資料夾。
- 有新檔案時，等檔案不再被佔用（下載完成）才搬移；最多重試 10 次、每次間隔 1 秒，仍無法存取就略過並寫入 log。
- 目標路徑：
  - `groupByType: false`（預設）→ `targetPath\yyyy-MM-dd\檔名`
  - `groupByType: true` → `targetPath\yyyy-MM-dd\<類型>\檔名`
- 類型判斷：先查 `typeMap`（例如 `images: [png, jpg]`），沒有對應到的就用副檔名（小寫）當資料夾名稱。
- 跨日時自動使用新的日期資料夾。

**排除規則**
- 排除副檔名：預設為 `tmp`、`crdownload`、`part`、`download`，可以在設定檔修改。
- 排除大小為 0 的檔案。
- 永遠不處理 `targetPath` 本身。

**重複檔名**
- `namingStyle`：`counter`（預設，`檔名 (1).pdf`）、`timestamp`（`檔名_20261127_143022.pdf`）、`both`。

**整理現有檔案**
- `organizeOnStartup: false`（預設）：啟動時不處理資料夾中原本就有的檔案。
- 系統匣選單的「整理現有下載檔案⋯」：先顯示確認視窗（例如「將整理 37 個檔案，確定嗎？」），確認後才搬移。
- 現有檔案依**檔案修改日期**放進對應的日期資料夾，不使用今天的日期。

**狀態與通知**
- 系統匣選單可以啟用或停用，並顯示目前狀態；狀態寫回設定檔的 `enabled`。
- 每搬移一個檔案，就用 Windows 通知顯示「已整理 xxx.pdf → 2026-11-27」；設定 `notify: false` 可以關閉。
- 所有搬移紀錄寫入 log。

**驗收**
- 下載一個 PDF，下載完成後自動出現在當日資料夾。
- 開啟 `groupByType` 後再下載一次，PDF 改放到 `pdf\` 子資料夾。
- 下載中的 `.crdownload` 不會被搬移。
- 重複下載同名檔案，第二個會被命名為 `(1)`。

### REQ-11 開機自動啟動

- 設定檔 `startWithWindows: true/false`（預設 `false`）。
- 用目前使用者的登錄機碼 `HKCU\...\Run` 實作，不需要管理員權限。

**驗收**：設為 `true` 後重新登入 Windows，app 自動出現在系統匣，下載整理服務也自動啟用。

### REQ-12 日誌

- log 檔位置：`%LOCALAPPDATA%\DevDock\logs\`，每天一個檔案，保留 14 天。
- 記錄：啟動失敗、設定檔載入錯誤、下載整理的搬移與錯誤、結束程序的操作。
- 系統匣選單或主視窗提供「開啟 log 資料夾」。
- 不吞掉例外：每個錯誤都要寫入 log，使用者觸發的操作失敗時也要通知。

## 4. 非功能需求

| 項目 | 要求 |
|---|---|
| 權限 | 一般使用者權限即可執行，不需要管理員 |
| 發佈 | `dotnet publish` self-contained、單一 exe（win-x64） |
| 資源 | 閒置時記憶體不超過 100 MB，CPU 接近 0% |
| 啟動速度 | 從執行到系統匣圖示出現不超過 2 秒 |
| 可分享性 | repo 不含個人路徑、內網位址、帳號或 token；範例設定只用通用路徑 |
| 測試 | 設定檔解析、下載整理的路徑與重複檔名規則、JDK 偵測，都要有 xUnit 單元測試 |
| 文件 | README.md 依標準格式撰寫，包含安裝、設定檔說明與完整範例 |
| 編碼 | 原始碼一律 UTF-8；換行依 `.gitattributes` 設定 |

## 5. 不在本版範圍

| 項目 | 原因／之後的方向 |
|---|---|
| 一鍵啟動全部工具 | 擔心電腦資源不足；之後若要做，改成依序啟動並設定間隔 |
| VPN 整合（FortiClient、GlobalProtect） | 兩者在系統匣都可以直接連線，而且需要輸入帳號密碼，app 不應經手。想要的話可以在設定檔加一筆 `app` 捷徑。之後可以考慮只**讀取**連線狀態並顯示指示燈 |
| GUI 設定編輯器 | 第一版直接編輯 YAML |
| Maven `settings.xml` 切換、查看 log、JWT／Base64 等開發小工具 | 第二版 |
| PARA 腳本排程 | 不在本 repo 範圍 |
| 自動更新、程式碼簽章 | 等決定要分享時再處理 |

## 6. 第一版要放進設定檔的項目

實作時會依下表，掃描本機的安裝位置，產生個人的 `config.yaml`（不 commit）。括號內為常用度。

| 分類 | 項目 |
|---|---|
| 開發工具 | VS Code (1)、Docker Desktop (1)、Windows Terminal (1)、Claude Code (1)、Visual Studio (2)、Antigravity (2)、Codex (3)、Eclipse (4) |
| 資料庫 | SSMS (1)、DBeaver (2) |
| API | Postman (4) |
| 遠端與檔案傳輸 | mRemoteNG (3)、FileZilla (4) |
| 筆記 | Obsidian (3)：開啟知識庫 |
| 瀏覽器 | Edge |
| 腳本 | 版本拉平（`RunTagMerge.ps1`，Tag 加 DryRun）、全部 repo pull（`all-pull.bat`） |
| 終端機 | Terminal (JDK 8／17／21／25) |
| 服務 | 下載資料夾自動整理 |

Spring Boot 專案、docker compose 專案和常用網址等你提供清單後再補上；第一版先附範例。

## 7. 預定使用的套件（實作前再確認）

| 用途 | 套件 |
|---|---|
| YAML 解析 | YamlDotNet |
| 系統匣圖示 | H.NotifyIcon.Wpf |
| MVVM | CommunityToolkit.Mvvm |
| 日誌 | Serilog（File sink） |
| 測試 | xUnit |
