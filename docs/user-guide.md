# DevDock 使用手冊

DevDock 是常駐在系統匣的**開發工作站**：把每天要開的工具、專案、網址和腳本集中在同一個視窗，點一下就開。本手冊帶你從安裝到日常使用，適合第一次使用的同事。

> 本手冊對應版本 **v0.3.3**。截圖使用示範資料，你看到的項目會依自己的設定檔而不同。

## 目錄

1. [安裝與第一次啟動](#1-安裝與第一次啟動)
2. [認識主畫面](#2-認識主畫面)
3. [開啟項目與搜尋](#3-開啟項目與搜尋)
4. [新增與管理項目](#4-新增與管理項目)
5. [特殊項目的操作](#5-特殊項目的操作)
6. [Port 工具](#6-port-工具)
7. [下載整理](#7-下載整理)
8. [系統匣](#8-系統匣)
9. [設定檔](#9-設定檔)
10. [版本資訊與升級](#10-版本資訊與升級)
11. [常見問題](#11-常見問題)
12. [附錄：快捷鍵與檔案位置](#12-附錄快捷鍵與檔案位置)

---

## 1. 安裝與第一次啟動

### 系統需求

- Windows 10 / 11（x64）
- 建議安裝 [Windows Terminal](https://aka.ms/terminal)：腳本與終端機項目會在它的分頁中開啟；沒有的話會改開 PowerShell 視窗
- 建議安裝 [PowerShell 7](https://aka.ms/powershell)；沒有的話使用 Windows PowerShell 5.1

DevDock 已內含執行環境，**不需要另外安裝 .NET，也不需要管理員權限**。

### 安裝步驟

1. 取得 `DevDock-<版本>-win-x64.zip`，解壓縮。
2. 把 `DevDock.exe` 放到固定位置，例如 `%LOCALAPPDATA%\Programs\DevDock\`。
3. 雙擊 `DevDock.exe`。第一次啟動會自動建立範例設定檔，並開啟主視窗。

> **看到「Windows 已保護您的電腦」？** 這是因為程式尚未簽章。點「**其他資訊**」，再點「**仍要執行**」即可。若公司有管控，請洽 IT 協助加入白名單。

### 第一次啟動會發生什麼事

- 在 `%APPDATA%\DevDock\config.yaml` 建立範例設定檔
- 在系統匣（工作列右下角）出現 DevDock 圖示
- 關閉視窗**只會縮回系統匣**，程式仍在背景執行；要完全結束請用[系統匣選單](#8-系統匣)的「結束」

DevDock 只允許同時執行一個，再次執行 `DevDock.exe` 只會把既有的視窗帶出來。

---

## 2. 認識主畫面

![主畫面](images/main-window.png)

| 區域 | 說明 |
|---|---|
| **左側欄：啟動台** | 「全部」「常用」，以及依設定檔分類出現的各個分類，數字是該分類的項目數 |
| **左側欄：工具** | 「Port 工具」「下載整理」 |
| **左側欄：底部** | 「設定檔」開啟設定檔、「Log」開啟 log 資料夾、「關於」顯示版本與更新內容 |
| **左下角狀態** | 下載整理是否執行中、Docker Engine 是否啟動，以及偵測到的 JDK 版本 |
| **上方工具列** | 搜尋框、「新增項目」、重新載入設定、開啟設定檔 |
| **項目卡片** | 點一下就開啟；右上角的星號表示「常用」 |
| **底部狀態列** | 設定檔載入狀態與目前版本；點版本號可看更新紀錄 |

「常用」分類會放在最上面，建議把每天都會用的項目加上星號。

---

## 3. 開啟項目與搜尋

### 開啟項目

直接點選卡片即可。不同類型的項目會有不同行為，例如：

- **程式、資料夾、網址**：直接開啟
- **腳本、終端機、Spring Boot、docker compose、SSH**：在 Windows Terminal 分頁執行（需要參數時會先跳出表單，見[第 5 節](#5-特殊項目的操作)）

### 搜尋

開啟視窗後直接打字，或按 `Ctrl+F` 回到搜尋框。結果會依分類顯示。

![搜尋結果](images/search.png)

| 操作 | 按鍵 |
|---|---|
| 搜尋 | 直接輸入，或 `Ctrl+F` |
| 開啟第一筆結果 | `Enter` |
| 清除搜尋／隱藏視窗 | `Esc` |

### 右鍵選單

在卡片上按右鍵：

![卡片右鍵選單](images/card-context-menu.png)

| 選項 | 說明 |
|---|---|
| 開啟 | 同點選卡片 |
| 加入常用／從常用移除 | 與卡片右上角的星號相同 |
| 從啟動台移除… | 只會從設定檔移除這個項目，**不會刪除任何檔案** |

---

## 4. 新增與管理項目

### 方法一：「新增項目」按鈕

![新增項目](images/add-item-dialog.png)

1. 按上方的「**新增項目**」。
2. 選擇**類型**與**分類**（分類可以直接輸入新名稱）。
3. 填入名稱與路徑等欄位。右上角的「類型說明」會用瀏覽器開啟該類型的詳細說明。
4. 展開「將寫入設定檔的內容」可預覽會加進設定檔的內容。
5. 按「加入啟動台」。

### 方法二：拖放

把程式、捷徑、資料夾、`.sln`、腳本、compose 檔或網址捷徑**直接拖進視窗**，DevDock 會自動判斷類型並帶出新增表單。

### 方法三：直接編輯設定檔

適合一次新增很多項目，或要使用進階欄位。見[第 9 節](#9-設定檔)。

### 修改前會備份

DevDock 改寫設定檔時，會保留你寫的註解，並在寫入前先驗證內容，再把舊版備份成 `config.yaml.bak`。改錯時，用這份備份還原即可。

### 支援的項目類型

| 類型 | 用途 |
|---|---|
| 程式／捷徑 | 一般程式、`.lnk` 捷徑、Microsoft Store app |
| 資料夾 | 用檔案總管開啟 |
| 網址 | 用預設瀏覽器或指定的 Edge profile 開啟 |
| VS Code | 用 VS Code 開啟資料夾或 `.code-workspace` |
| Visual Studio | 開啟 `.sln` |
| 腳本 | 執行 PowerShell／cmd 腳本，可帶參數表單 |
| 終端機 | 開啟 Windows Terminal，可指定 JDK 與工作目錄 |
| Spring Boot | 依專案自動判斷 `mvnw.cmd`／`gradlew.bat`／`mvn`，選擇 profile 後啟動 |
| docker compose | `up -d`、`down`、`logs -f` 等 |
| SSH 主機 | 在 Windows Terminal 分頁執行 `ssh` |

每種類型的欄位、範例與選用建議，請見[項目類型說明](item-types.md)。

---

## 5. 特殊項目的操作

### 5.1 帶參數的腳本

腳本若在設定檔定義了參數，點選後會跳出表單：

![腳本參數表單](images/param-dialog.png)

- 「**將執行的指令**」會即時預覽，執行前可以確認內容
- 有 `*` 的欄位為必填
- 參數欄位可以是文字框、勾選框或下拉選單
- 密碼、token 這類機密欄位會**遮罩輸入**，預覽與 log 都只顯示 `***`

確認無誤後按「執行」。

### 5.2 Spring Boot

選擇 Spring Boot 專案後，會先讓你選 **Profile**，並預覽將執行的指令：

![Spring Boot 啟動](images/springboot-dialog.png)

啟動前會檢查設定的 port（例如 `8080`）是否已被佔用；若已被佔用，可以到 [Port 工具](#6-port-工具) 查詢是誰佔用。

### 5.3 SSH 主機連線

![SSH 主機分類](images/category-ssh.png)

- 卡片右側的 **UAT／PROD** 標籤代表主機環境
- DevDock 會自動列出你 `~/.ssh/config` 中的 Host，也可以手動新增主機
- 點選後會開 Windows Terminal 分頁執行 `ssh`
- 連線到**正式機（PROD）**前會先確認，避免誤連：

![正式機連線確認](images/ssh-prod-confirm.png)

> DevDock **不儲存密碼**，建議使用金鑰登入。

### 5.4 指定 JDK 的終端機

DevDock 會自動偵測已安裝的 JDK（顯示在左下角）。「終端機」類型的項目可以指定 JDK 版本，開啟時會自動設定好 `JAVA_HOME` 和 `PATH`，不需要手動切換環境變數。

### 5.5 docker compose

可以執行 `up -d`、`down`、`logs -f` 等操作。如果 Docker Desktop 沒有開，DevDock 會詢問是否先啟動。

---

## 6. Port 工具

查詢某個 TCP port 被哪個程序佔用，常用在 Spring Boot 啟動失敗、port 衝突時。

![Port 工具](images/port-tool.png)

1. 在左側欄選「**Port 工具**」。
2. 輸入 port 後按 `Enter`，或點下方的**常用 port** 按鈕（可在設定檔的 `commonPorts` 自訂）。
3. 結果會顯示 port、位址、PID、程序名稱與執行檔路徑。
4. 「**列出全部 LISTEN**」可以看目前所有正在監聽的 port。
5. 選取一列後，按「**結束選取的程序**」可以結束該程序（會先確認）。

> 結束程序前請確認它不是重要的系統服務或別人正在使用的程式。

---

## 7. 下載整理

自動監控下載資料夾，把新下載的檔案搬到依日期分類的資料夾。

![下載整理](images/download-organizer.png)

| 項目 | 說明 |
|---|---|
| 自動整理開關 | 右上角切換；啟用時左下角會顯示「下載整理 執行中」 |
| 監控資料夾 | 預設為你的「下載」資料夾 |
| 整理到 | 檔案會放到 `<整理到>\yyyy-MM-dd\`；可在設定檔選擇再依檔案類型分資料夾 |
| 整理現有檔案… | 資料夾裡**原本就有**的檔案不會自動整理，可手動整理一次（依檔案修改日期歸檔） |
| 最近整理 | 列出本次啟動後整理的檔案，並可開啟所在資料夾 |

下載到一半的暫存檔（例如 `.crdownload`、`.part`）會自動略過，待下載完成後才整理。

預設是**關閉**的，要使用請先在設定檔設定 `services.downloadOrganizer.enabled: true`，或用系統匣選單切換。

---

## 8. 系統匣

DevDock 常駐在 Windows 工作列右下角的系統匣。

| 操作 | 方式 |
|---|---|
| 開啟／隱藏主視窗 | 雙擊系統匣圖示 |
| 右鍵選單 | 下載整理開關、整理現有下載檔案、開啟設定檔、重新載入、開啟 log 資料夾、關於 DevDock、結束 |

關閉主視窗不會結束程式。要完全結束，請在系統匣圖示按右鍵選「**結束**」。

要在登入 Windows 時自動啟動，請在設定檔設定 `settings.startWithWindows: true`。

---

## 9. 設定檔

所有項目與設定都存在一個 YAML 檔：

```
%APPDATA%\DevDock\config.yaml
```

開啟方式：側欄「設定檔」、上方工具列的齒輪，或系統匣選單「開啟設定檔」。

### 重要特性

- **存檔後自動套用**，不需要重新啟動。
- **語法錯誤時保留原本的設定**，並通知錯誤行號，不會因為打錯一個字就讓啟動台壞掉。
- 可以放進 git、分享給同事。分享前請確認其中沒有只存在於你電腦的路徑。
- 路徑可使用環境變數，例如 `%USERPROFILE%`、`%LOCALAPPDATA%`。

### 最小範例

```yaml
categories:
  - name: 開發工具
    items:
      - { name: VS Code, type: app, path: '%LOCALAPPDATA%\Programs\Microsoft VS Code\Code.exe', priority: 1 }
  - name: 網站
    items:
      - { name: GitHub, type: url, url: 'https://github.com' }
```

所有項目都可以加上：

| 欄位 | 說明 |
|---|---|
| `priority` | 數字越小越前面 |
| `favorite` | `true` 顯示在「常用」 |
| `description` | 顯示在卡片上的說明 |

完整欄位請見專案內的 [config.example.yaml](../config.example.yaml)，以及[項目類型說明](item-types.md)。

### 備份與搬移

設定檔就是一個檔案：**換電腦或備份時，複製 `config.yaml` 即可**。DevDock 改寫設定檔前自動建立的 `config.yaml.bak` 也在同一個資料夾。

### 安全提醒

- 設定檔**不要放密碼、token 等機密**。腳本需要時，請讓腳本自己讀環境變數或 Windows Credential Manager。
- 腳本參數若是機密，請加上 `sensitive: true`。
- 網址項目預設只允許 `http`、`https`（以及 `obsidian`）；`file:`、網路芳鄰路徑等會被拒絕。

---

## 10. 版本資訊與升級

![關於 DevDock](images/about.png)

側欄「關於」會顯示目前版本與這一版的更新內容；也可以點底部狀態列的版本號。「完整更新紀錄」會開啟所有版本的變更。升級後第一次啟動，會通知新版重點。

### 升級

1. 結束 DevDock（系統匣右鍵 → 結束）。
2. 用新的 `DevDock.exe` 覆蓋舊檔。
3. 重新啟動。

你的設定檔與 log 放在 AppData，不會被覆蓋。若新版是**主版號**變更（如 1.0.0），表示設定檔格式有不相容的變更，請先看更新紀錄再調整設定。

### 解除安裝

1. 結束 DevDock。
2. 刪除 `DevDock.exe`。
3. 如需清除資料，再刪除 `%APPDATA%\DevDock\` 與 `%LOCALAPPDATA%\DevDock\`。
4. 若曾啟用開機自動啟動，先把設定檔的 `startWithWindows` 改成 `false` 再結束，可一併移除自動啟動項目。

---

## 11. 常見問題

**Q：雙擊後沒有看到視窗？**
DevDock 可能已經在系統匣執行。雙擊系統匣圖示，或再執行一次 `DevDock.exe`。

**Q：執行時 Windows 跳出「已保護您的電腦」？**
這是未簽章程式的一般提示。點「其他資訊」→「仍要執行」。

**Q：點了腳本或終端機，沒有開 Windows Terminal？**
沒有安裝 Windows Terminal 時會改開 PowerShell 視窗。建議安裝 [Windows Terminal](https://aka.ms/terminal)。

**Q：公司政策擋掉 DevDock 的啟動腳本？**
可以在設定檔 `settings` 加上 `executionPolicy: RemoteSigned`。仍無法解決請洽 IT。

**Q：改了設定檔卻沒有生效？**
語法錯誤時 DevDock 會保留原本的設定，並通知錯誤所在的行號；依通知修正後存檔就會重新載入。也可以按上方的「重新載入」。

**Q：設定檔改壞了怎麼辦？**
同資料夾的 `config.yaml.bak` 是 DevDock 上一次改寫前的備份。

**Q：「從啟動台移除」會刪除我的檔案嗎？**
不會，只是從設定檔移除該項目。

**Q：Spring Boot 啟動失敗？**
先用 [Port 工具](#6-port-工具) 查設定的 port 是不是已被其他程式佔用；其他錯誤請查看 log。

**Q：log 在哪裡？**
側欄「Log」或系統匣選單「開啟 log 資料夾」。位置為 `%LOCALAPPDATA%\DevDock\logs\`，單檔上限 10 MB，最多保留 14 個檔案。

**Q：DevDock 會上傳我的資料嗎？**
不會。DevDock 不需要帳號、不連雲端、不蒐集使用資料，內網環境也能使用。

---

## 12. 附錄：快捷鍵與檔案位置

### 快捷鍵

| 按鍵 | 功能 |
|---|---|
| `Ctrl+F` | 回到搜尋框 |
| `Enter` | 開啟第一筆搜尋結果 |
| `Esc` | 清除搜尋，再按一次隱藏視窗 |

### 命令列參數

| 參數 | 說明 |
|---|---|
| `--show` | 啟動時直接開啟主視窗 |
| `--config <path>` | 使用指定的設定檔（測試或多組設定時使用） |

### 檔案位置

| 用途 | 位置 |
|---|---|
| 設定檔 | `%APPDATA%\DevDock\config.yaml` |
| 設定檔備份 | `%APPDATA%\DevDock\config.yaml.bak` |
| log | `%LOCALAPPDATA%\DevDock\logs\devdock-yyyyMMdd.log` |
| 暫存啟動腳本 | `%LOCALAPPDATA%\DevDock\run\`（啟動後自動刪除） |
| 說明文件快取 | `%LOCALAPPDATA%\DevDock\help\`（可隨時刪除） |
