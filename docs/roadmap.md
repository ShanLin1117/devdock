# DevDock 後期目標（Roadmap）

- 建立日期：2026-11-27
- 狀態：方向草案，每個階段開始前再寫成正式規格

---

## 1. 同類型專案觀察（2026-11 調查）

GitHub 上叫 DevDock 的 repo 有 365 個，其中概念相近的主要有這幾個：

| 專案 | 平台／技術 | 重點功能 | 弱點（對我們而言） |
|---|---|---|---|
| `ezzdin-atef/devdock` | Windows | 專案分組、`*.localhost` 網址、Git 分支、Port 佔用、啟動 coding agent、依序啟動整組服務、弱點與機密掃描 | 以前端（Node）生態系為主；功能多但偏重 |
| `benis-me/DevDock` | macOS 優先、Electron | 掃描 `package.json` 腳本、啟動／停止服務、內嵌終端機、`.env` 編輯器 | 只支援 JS 腳本，Windows 不是主要目標 |
| `yosnap/devdock` | Tauri，桌面＋網頁＋手機 | 專案卡片、技術棧偵測、筆記、GitHub 整合、雲端同步 | 要用 Supabase 雲端，企業內網不適用 |
| `DeGraciaMathieu/devdock` | macOS 選單列 | 專案搜尋、Git 狀態、Port 程序、剪貼簿歷史 | 只有 macOS |
| `richardnascimento18/devdock` | Linux TUI | tmux 工作區、專案範本 | 只有 Linux 終端機 |

**共同點**：幾乎都以「專案」為中心，並圍繞 **JavaScript/Node 生態系**設計。大多使用 Electron 或 Tauri，而且常常假設使用者用的是 GitHub。

## 2. 我們的定位

> **給在 Windows 企業環境工作的 Java／.NET 工程師與系統工程師的開發工作站。**

不跟它們比功能數量，而是做好它們都沒照顧到的族群：

| 差異點 | 說明 |
|---|---|
| **JVM／.NET 企業技術棧** | JDK 自動偵測與切換、Maven/Gradle、Spring Boot profile、`.sln`、SSMS。其他專案幾乎都是 `package.json` 思維 |
| **企業電腦友善** | 原生 WPF、單一 exe、不需要管理員權限、不需要帳號、不連雲端、不蒐集使用資料、內網可用 |
| **設定即程式碼** | YAML 設定可以放進 git、可以 review、可以分享給整個團隊 |
| **開發加維運** | 不只有寫程式：腳本平台、主機維護、遠端連線，符合系統工程師「什麼都要處理」的日常 |
| **自架 GitLab** | 支援公司內網的 GitLab（CI pipeline、MR），而不是只有 GitHub |

## 3. 階段規劃

### v1 MVP（進行中）
見 `specs/mvp/requirements.md`。

### v2 效率提升：鍵盤優先與腳本平台

| 功能 | 說明 | 為什麼重要 |
|---|---|---|
| **全域快捷鍵命令面板** | 任何時候按快捷鍵（例如 `Ctrl+Alt+Space`）叫出搜尋框，打字後按 Enter 執行 | 工程師最在意的速度；比打開主視窗再點選快很多 |
| **自動產生腳本表單** | 讀取 `.ps1` 的 `param()` 區塊（PowerShell AST），自動產生參數表單，包含型別、`Mandatory`、`ValidateSet` 下拉選單；不必在 YAML 裡重寫一次參數 | **其他專案都沒有的殺手功能**：把任何現有的腳本，零設定變成一個 GUI 工具 |
| **執行紀錄** | 記錄每次執行腳本的時間、參數、結束碼和輸出，可以一鍵重跑上一次的參數 | 版本拉平這類腳本常常要用同一組參數再跑一次 |
| **環境健檢（Environment Doctor）** | 一個畫面列出：JDK／Maven／Docker／Git 版本、Docker Desktop 是否在跑、常用 port 狀態、VPN 連線狀態（唯讀） | 開機後一眼確認「今天可以開工了嗎」 |
| **最近使用與釘選** | 依使用頻率自動排序，常用的可以釘選到最上面 | 常用度不用自己手動填 |

### v3 團隊化：從個人工具變成團隊工具

| 功能 | 說明 |
|---|---|
| **團隊設定包（Team Pack）** | 一份團隊共用的 YAML（專案、腳本、內網網址），放在 GitLab repo；DevDock 匯入後和個人設定合併，團隊更新時自動同步 |
| **新人報到模式** | 依照團隊設定包，檢查新人電腦缺哪些工具、哪些 repo 還沒 clone，並列出待辦清單 |
| **GitLab 整合** | 顯示自己專案的 pipeline 狀態和待處理的 MR；token 從環境變數或 Windows Credential Manager 讀取 |
| **主機清單** | 管理常用主機：一鍵開 RDP、SSH（Windows Terminal）、FileZilla，並可以檢查主機是否連得上 |
| **依序啟動整組服務** | 例如「專案開發環境」依序啟動 DB → 後端 → 前端，每一步等前一步就緒（health check）才繼續 |

### v4 開源準備

| 項目 | 說明 |
|---|---|
| 擴充機制 | 讓使用者用 PowerShell 或 C# 寫自己的項目類型，不必修改主程式 |
| 多語系 | 繁體中文、英文 |
| 發佈 | GitHub Releases、winget 套件；考慮程式碼簽章，降低被企業防毒擋下的機率 |
| 文件 | 完整的 README、設定檔參考文件、範例設定包、示範 GIF |
| 品質 | GitHub Actions CI、單元測試覆蓋率、自動化發佈流程 |

## 4. 設計原則

1. **收納工具，不取代工具**：每個動作最後都交給真正的工具（VS Code、Windows Terminal、SSMS）處理，DevDock 不做內嵌編輯器或終端機。
2. **不經手機密**：帳號、密碼、token 一律由環境變數、Windows Credential Manager 或工具自己處理。
3. **輕量優先**：閒置時要感覺不到它的存在；新功能不能拖累啟動速度和記憶體。
4. **設定可以 diff**：所有設定都要能用文字檔表達，方便版本控管和分享。
