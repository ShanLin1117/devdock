# 更新紀錄

DevDock 每個版本的變更。格式參考 [Keep a Changelog](https://keepachangelog.com/zh-TW/1.1.0/)，版號採用[語意化版本](https://semver.org/lang/zh-TW/)：

- **主版號**（1.x.x）：設定檔格式有不相容的變更，升級前需要調整設定。
- **次版號**（x.1.x）：新增功能，舊設定檔可以直接沿用。
- **修訂號**（x.x.1）：修正問題。

## [0.3.5] - 2026-11-30

### 安全性

- Edge 的 profile 名稱（`settings.edgeProfile`、網址項目的 `profile`）只接受 profile 資料夾名稱的格式，載入設定與啟動前都會檢查；Edge 參數在網址前加上 `--`，網址不會被當成選項

### 新增

- 以 MIT 授權釋出，新增 `LICENSE`、`SECURITY.md`（弱點回報）與 `CONTRIBUTING.md`（參與貢獻）

## [0.3.4] - 2026-11-28

### 新增

- 使用手冊（含畫面截圖）內嵌在 exe 裡，從系統匣選單「使用手冊」或「關於」視窗的「使用手冊」按鈕開啟
- 使用手冊與項目類型說明互相連結，可以直接跳轉

### 變更

- 發佈的 zip 不再另外附 `docs\` 資料夾，說明文件已內嵌在 exe

## [0.3.3] - 2026-11-28

### 安全性

- 參數可以加上 `sensitive: true` 標記密碼或 token：表單改成遮罩輸入，指令預覽、log 與背景執行的輸出中都顯示成 `***`；這種參數不能設定 `default`
- 發佈的 exe 不再帶有開發機的目錄路徑

### 新增

- `settings.logScriptOutput`：背景執行的腳本輸出是否寫進 log（預設寫入）

### 變更

- 說明文件的範例改用通用名稱

## [0.3.2] - 2026-11-28

### 變更

- 新的 App 圖示「Dock」：系統匣、exe、視窗與側欄統一使用；高 DPI 螢幕的系統匣圖示改用對應尺寸，不再模糊

## [0.3.1] - 2026-11-27

### 安全性

- 終端機、腳本、Spring Boot、compose、ssh 改用暫存 `.ps1` 加 `-File` 啟動，不再使用 `-EncodedCommand`，降低被公司防毒或 EDR 攔截、告警的機會
- 不再固定帶 `-ExecutionPolicy Bypass`，改為沿用系統的執行原則

### 新增

- 設定檔 `settings.executionPolicy`：公司政策擋掉啟動腳本時，可以指定執行原則（RemoteSigned、AllSigned、Bypass、Unrestricted）

### 變更

- 從網路下載的 `.ps1` 可能被系統的 RemoteSigned 原則擋下；遇到時對檔案執行 `Unblock-File`，或設定 `executionPolicy`

## [0.3.0] - 2026-11-27

### 新增

- SSH 主機連線：自動列出 `~/.ssh/config` 的 Host，點選後在 Windows Terminal 分頁連線；也可以手動新增 SSH 主機
- 正式環境防呆：標記為 prod 的主機顯示紅色標籤，連線前確認，終端機分頁顯示紅色
- 新增表單的「?」按鈕，開啟項目類型說明
- 「關於 DevDock」：顯示版本與更新紀錄；升級後第一次啟動會通知新版重點

### 變更

- log 單檔上限 10 MB，最多保留 14 個檔，避免占用過多空間

## [0.2.0] - 2026-11-27

### 新增

- 卡片右上角的星號，可加入或移出「常用」
- 卡片右鍵選單：開啟、切換常用、從啟動台移除
- 設定檔新增 `favorite` 欄位，不會改到原本的 `priority` 排序

## [0.1.0] - 2026-11-27

### 新增

- 系統匣常駐的啟動台：程式、資料夾、網址、VS Code、Visual Studio、腳本、終端機、Spring Boot、docker compose
- 帶參數的腳本表單、指定 JDK 的終端機、Spring Boot profile 選擇與 port 檢查
- Port 工具：查詢並結束佔用 port 的程式
- 下載資料夾自動整理
- 新增項目表單與拖放新增，寫回設定檔時保留註解並備份
