# 《島嶼經緯》Formosa Meridian

以臺灣河川、城鎮與交通為主題的原創城市模擬專案。Phase 02 道路建造有條件通過，Phase 03 交通模擬正進行最終驗收。請先讀[開發規範](AGENTS.md)、[專案狀態](docs/PROJECT_STATUS.md)及[美術指南](docs/ART_DIRECTION.md)。

Unity 選單與 macOS 一般版使用 **Formosa Meridian**。遊戲內開啟設定或切換地圖時，標題會隨介面語言顯示「島嶼經緯」或「Formosa Meridian」。程式碼與場景位於 `Assets/FormosaMeridian/`。

更新前請儲存並關閉 Unity，讓程式、場景與對應的 `.meta` 一起更新。產品更名後，Unity 的測試輸出和截圖可能會寫入新的應用程式資料夾，原有檔案保留在原處。歷史驗收報告沿用當時名稱。

## 各階段驗收報告

| 驗收報告 | 驗收日期 | 結果 | 詳細紀錄 |
|---|---|---|---|
| [Phase 00 最終驗收報告 PDF](docs/phases/Phase00-acceptance.pdf) | 2026-12-18 | 有條件通過，技術測試 10/10，視覺審查待補 | [環境與效能基準](docs/phases/00.md) |
| [Phase 01 最終驗收報告 PDF](docs/phases/Phase01-acceptance.pdf) | 2026-12-19 | 有條件通過。Edit Mode 28/28，複驗未再出現兩則訊息，持續追蹤記憶體 | [實機紀錄與複驗結果](docs/phases/01.md#複驗結果) |
| [Phase 02 最終驗收報告 PDF](docs/phases/Phase02-acceptance.pdf) | 2026-12-20 | 有條件通過。Edit Mode 77/77，Mac 版 11 張畫面與分段拆除流程已確認 | [道路驗收結果](docs/phases/02.md#驗收結果) |
| [Phase 03 驗收報告 PDF](docs/phases/Phase03-acceptance.pdf) | 2026-12-27 啟動 | 驗收中。原報告核心 157/157，多岔圓環與感應號誌版 168/168，臺灣道路版 198/198，圓環調整版 200/200，第五條接道調整後 205/205，鋪路測試版離線核心 221/221，選區版離線核心 236/236，三岔圓環版離線核心 245/245，待 Unity 與 Mac 實測 | [圓環、四季與號誌模型](docs/phases/03.md#圓環四季與號誌模型) |

## Phase 03 · 交通模擬（驗收中）

**[從臺灣選一條河開始](docs/TAIPEI.md)**　片頭可略過。點選新竹頭前溪、臺北淡水河或基隆河大彎，鏡頭會由快到慢推近。比較三地的地形、橋梁、聯外入口和初始資金，按「開始建城」進入所選地圖。[全島選區](docs/screenshots/phase03-welcome.jpg) · [區域特色](docs/screenshots/phase03-region.jpg)（離線示意）

**[新竹・頭前溪](docs/TAIPEI.md)**　頭前溪位於新竹市與竹北之間。兩座可通車的橋跨過河床與礫洲，北岸有林蔭大道，南岸有沿溪道路。四個聯外入口可逐一拆除、復原。[開場視角](docs/screenshots/phase03-touqian-overview.jpg)

![頭前溪雙橋離線預覽](docs/screenshots/phase03-touqian.jpg)

**[臺灣道路設計與法規對照](docs/TAIWAN_ROADS.md)**　頭前溪北岸新增汽機車停車彎、機慢車停等區與待轉區。符合條件的巷道接入雙向二車道後，支道車停車再開並讓幹道先行。[入口標線](docs/screenshots/phase03-tw-approach.jpg) · [路側停車](docs/screenshots/phase03-tw-parking.jpg) · [無號誌巷口](docs/screenshots/phase03-tw-tee.jpg)

**[圓環、四季與號誌模型](docs/phases/03.md#圓環四季與號誌模型)**　選「道路 → 圓環」點選地面三岔以上路口，依空間改建。[三岔圓環與中央島造景](docs/TAIWAN_ROADS.md#三岔路口與中央島)依路型、位置和大小調整。環內車先行，改建後移除號誌。選「拆除」點中央島或環道可保留道路、還原號誌。一般路口依車流切換直行與左轉專用時相。[五岔路口](docs/screenshots/phase03-tw-left.jpg) · [雙車道圓環](docs/screenshots/phase03-tw-circle.jpg) · [左轉號誌](docs/screenshots/phase03-tw-driver.jpg)

**[Phase 03.2 交通號誌與多車通行](docs/phases/03.md#交通號誌與多車通行)**　按重設視角，放大頭前溪北岸東側十字路口。選「測試功能 → 車流 → 高」，可觀察對向同時直行、黃燈清空和兩列停等。[日間近景](docs/screenshots/phase032-signals.jpg) · [夜間路口](docs/screenshots/phase032-night.jpg)

**[Phase 03.1 多車道行駛](docs/phases/03.md#多車道行駛)**　四線道與林蔭大道可分兩列行駛、提前選道和縮道合流。[舊版車隊預覽](docs/screenshots/phase031-queues.jpg) · [03.1 美術交接紀錄](docs/PHASE03_1_ART_HANDOFF.md)

**Formosa Meridian → Phase 03 → Build Mac Traffic** 將新竹・頭前溪、臺北・淡水河、臺北・基隆河大彎包在同一個 `Builds/macOS/Formosa Meridian.app`。點左下角地名或「設定 → 切換地圖」，再選地形縮圖。切回時會接續本次遊戲的進度，退出 App 後會重置。[地圖操作、2025 年圖資與淡水河離線預覽](docs/TAIPEI.md)

**[自動跨河橋與地景](docs/phases/03.md#自動跨河橋與地景)**　選任一道路，從陸地拉到對岸即可預覽橋長與總價。橋段按一般道路的 3 倍計價。[臺北離線預覽](docs/screenshots/phase03-bridge-river.jpg) · [頭前溪離線預覽](docs/screenshots/phase03-touqian.jpg)

**[臺灣街景](ArtSource/Streetscape/README.md)**　[車輛及行道樹的遠近景切換](ArtSource/Streetscape/README.md#遠近景切換) · [頭前溪四岔圓環改建前後](docs/screenshots/phase03-tw-skew.jpg)。[初版街景預覽](docs/screenshots/phase03-tw-streets.jpg)中的電線桿已移至[電力系統素材](ArtSource/Power/README.md)。

[Blender 車款預覽](docs/screenshots/phase03-blender.png) · [跨段停等預覽](docs/screenshots/phase03-queue-seam.png) · [可編輯原檔與匯出說明](ArtSource/README.md)。兩張預覽均為 Blender 離線渲染。

1. 在 Unity 停止播放，選 **Formosa Meridian → Phase 03 → Open Traffic**，按 Play。點選「新竹・頭前溪」再按「開始建城」，按 R 或重設視角可回到全景。測試車只從連到地圖邊界的路端駛入。原本的 Roads 場景仍從空白路網開始。
2. 開啟「吸附」，從陸地垂直鋪到邊界虛線。「交通」只顯示入口、在途車輛、均速、排隊和抵達數。按 Q 畫面逆時針轉，E 順時針轉。成功編輯道路後會重新開始測試車流。
3. **Build Mac Traffic** 為一般版，四季隨日曆改變。**Build Mac Playtest** 產生 `Builds/macOS/Formosa Meridian Playtest.app`。測試版及 Editor 才有「測試功能」分頁，可調車流及預覽四季草地與樹色。「停發」讓車輛跑完行程，「自動」恢復日曆季節。
4. **Formosa Meridian → Phase 03 → Build and Review Mac** 會建置並啟動測試版，先拍 27 張固定畫面，包含片頭、全島、三個區域的特色、雙橋全景、東側入口、黃燈、左轉箭頭、雙列停等、路口放行、停車彎、地圖切換、無號誌巷口、五岔路口、圓環和四季。接著執行 8 個變化案例，第一案通過後再拍該組的第五支路和圓環，正常完成共 29 張。詳見[試玩、量測與實機驗收](docs/phases/03.md)。

### 鋪路測試與回報

- **遇到問題時直接按 K**。保留游標位置，測試版會儲存目前遊戲畫面及本次在該地圖的鋪路紀錄。Finder 開啟後可分享 `Share.zip`。請在離開遊戲前匯出。
- **測試功能 → 換一組** 會用新的種子測 8 種鋪路情境。選 **重跑本組** 可重現相同操作。兩者都使用獨立路網，不會更動玩家的道路或預算。
- [操作說明與重播指令](docs/ROAD_PLAYTESTS.md) · [八案路線總覽範例](docs/screenshots/road-playtests.png)

### 分享 Mac 截圖

- 新版自動截圖後，Finder 會開啟當次資料夾。原始 PNG 留在本機。`Share.zip` 包含 JPEG 副本與 `RoadTests/` 內的測試摘要、路線總覽及操作紀錄。
- 已有舊截圖可在專案根目錄執行 `bash tools/PackReview.command`，選取單次測試的 PNG 資料夾。工具使用 macOS 內建 sips 和 zip，將副本長邊縮至 1920 像素、品質設為 80，在新的 Share 子目錄中產生並選取 `Share.zip`。也可在 Finder 選取原圖，右鍵「壓縮」以保留完整畫質。
- 檢查壓縮檔內容後，手動將 ZIP 拖到 [storage.to](https://storage.to/)，完成後分享下載連結。工具不會上傳。請保留原圖以便複查標線或文字細節。

## Phase 02 · 頭前溪道路建造

1. 用 Unity 6.0（6000.0.85f2）開啟專案，停止播放後選 **Formosa Meridian → Phase 02 → Open Roads**，再按 **▶ Play**。場景為 `Assets/FormosaMeridian/Scenes/Roads.unity`。
2. 點底部「道路」，在北岸空地試鋪直路，依序點起點和終點。曲線需在兩點間多點一次控制點。懸停縮圖一秒看詳細資料。預設從終點接續鋪路，按 Esc 結束接續。用「升級」替換單段，「拆除」移除單段。左下兩個彎箭頭依序為復原、重做。關閉工具後點道路查看該段資訊。
3. **Formosa Meridian → Phase 02 → Build and Review Mac** 會建置並啟動 `Builds/macOS/Formosa Meridian Roads.app`，保留十一張固定遊戲畫面，另執行一批變化案例。操作、輸出位置和 EditMode 測試見[道路驗收流程](docs/phases/02.md)。第八至十一張涵蓋四種道路接縫、路段詳情、升級預覽與完工結果，另可查看離線網格對照圖（[續接](docs/screenshots/phase02-seams.png)｜[轉角](docs/screenshots/phase02-turns.png)）。

## Phase 01 · 頭前溪

1. 先儲存變更並關閉 Unity。GitHub Desktop 選 `cities_skyline` 中包含這次更新的分支，按 **Fetch origin → Pull origin**。從同一個資料夾用 Unity 6.0（6000.0.85f2）開啟。首次解析 Input System 若要求啟用並重開 Editor，選 Yes。
2. 在 Mac 螢幕頂端選 **Formosa Meridian → Phase 01 → Open World**，或雙擊 `Assets/FormosaMeridian/Scenes/Touqian.unity`。確認左側是 Touqian，按 **▶ Play**，切到 **Game**。攝影機與地形在播放時才建立。不需再按 Prepare Benchmark。
3. 點一下 Game 取得焦點，游標放在地形上。Mac 觸控板**雙指滑動平移、張開放大、捏合縮小**，Option 拖曳旋轉。滑鼠可左鍵拖曳平移、滾輪縮放。點地面或水面再按 F 定位，空白鍵暫停，P 看效能，T 看字體，R 重設視角。切換場景前先停止播放。
4. **Window → General → Test Runner → EditMode** 可執行 **Run All**。用 **Export Results** 匯出 XML。Phase 01 驗收時共 28 項，Phase 02 本次通過 77/77 項。
5. 獨立版請選 **Formosa Meridian → Phase 01 → Build Mac World**，輸出到 `Builds/macOS/Formosa Meridian World.app`。詳見[完整操作、測試紀錄與追蹤項目](docs/phases/01.md)。

## Linux 雲端

在 /workspace/cities_skyline 執行下列命令。雲端設定使用工作區內的 .NET SDK 8.0.428，無需常駐服務。

```bash
DOTNET_TieredCompilation=0 /workspace/.dotnet/dotnet run -c Release --project tools/Foundation
bash tools/cloud.sh test
bash tools/cloud.sh run runs/verification
bash tools/cloud.sh test --stress
bash tools/cloud.sh run runs/stress --stress
```

其他已安裝 .NET 8 SDK 的電腦可從根目錄執行 `dotnet build tools/Bench -c Release`，再以 `dotnet tools/Bench/bin/Release/net8.0/Bench.dll test` 或 `run runs/local` 執行。比較時請設定 DOTNET_TieredCompilation=0。指定新輸出目錄避免覆蓋既有量測。

[離線報表](results/dashboard.html) 讀取內嵌結果並依相對路徑載入 Assets 字體。用一般瀏覽器從專案內開啟。若檔案網址受管理政策限制，請看 [桌面截圖](docs/screenshots/cloud-1280.png)。`python3 tools/report.py` 會驗證 results 與 results/stress 的 CSV 和 JSON 並重建 HTML。

## Phase 00 · M4 上的 Unity 驗收程序

已完成兩輪長測的 M4 只需執行一次 [Edit Mode 十項驗收](docs/PHASE00_CHECKS.md#edit-mode)，匯出 XML。

首次完成一般 85 筆測試後，可在停止播放時執行以下兩項。詳見[排程、資源釋放及長時間穩定性](docs/PHASE00_CHECKS.md)。

- Formosa Meridian → Run Editor Checks 自動錄製 Worker 排程及反覆釋放測試，產生 `editor-checks.json`。
- Formosa Meridian → Run Mac Soak (15 min) 建置並啟動 `Builds/macOS/Formosa Meridian Soak.app`，產生 `player-soak.json`。

### 首次匯入與一般基準

1. 透過 [Unity Hub](https://unity.com/download) 與 [版本封存](https://unity.com/releases/editor/archive) 安裝 Apple Silicon 版 6000.0.85f2、對應 Mac Build Support（使用 IL2CPP 時包含其模組）並啟用合法授權。從 App Store 安裝 Xcode，啟動完成元件安裝，用 `xcodebuild -version`、`xcrun --find clang`、`uname -m` 確認工具及 arm64。Instruments 和 Metal Debugger 隨 Xcode 提供。
2. 用 Hub 開啟本專案根目錄。等待 Unity Package Manager 完成解析，檢查 Console、相依版本及產生的 Packages/packages-lock.json。若解析失敗保留錯誤，勿自行升版。確認 Burst Compilation 開啟，啟用 Jobs 安全檢查及 Native Leak Detection。
3. 在 Test Runner 執行 EditMode 的 FormosaMeridian.Tests，五種模式的比對加上三項診斷與兩項 Worker 重疊測試，預期十項均通過。用 Burst Inspector 查 Serial、ParallelBurst、Chunks 的編譯輸出，並用 Profiler Timeline 檢查工作執行緒、同步、配置和編譯事件。另做關閉 Burst 的負向檢查，B、D、E 應回報失敗，再開回 Burst。
4. 在 Build Profiles 選擇 macOS、Apple Silicon。先停止播放（暫停仍屬播放模式），執行 Formosa Meridian → Prepare Benchmark。若提示儲存 Untitled，請選擇尚未使用的檔名，例如 `Assets/Starter.unity`。取消存檔會中止準備或建置。此步驟會產生 Assets/Phase00 下的 URP、Panel 和 Benchmark.unity，設定 Metal。檢查 Graphics 與 Quality 的管線和實際架構。準備完成會回到原本的場景。請在 Project 雙擊 `Assets/Phase00/Benchmark.unity`，確認 Hierarchy 顯示 Benchmark 後再按 Play。每次執行均在畫面所示的 Application.persistentDataPath/Benchmarks 子目錄輸出兩個檔案。確認完成 85 筆且 Console 無錯誤。
5. 停止播放後，執行 Formosa Meridian → Build Mac Benchmark。用 `file "Builds/macOS/Formosa Meridian Benchmark.app"/Contents/MacOS/*` 及 `lipo -archs` 檢查主執行檔為 arm64，再在 M4 原生啟動並確認 Metal、記憶體、功耗、長時間熱壓力及介面。分開保存 Editor 與非 Development Player 結果。對每一份完整匯出執行 `python3 tools/compare.py 路徑/baseline.json > comparison.csv`。完成後審查 Unity 產生的設定、鎖檔及 .meta，另建本機 checkpoint。

詳見 [測試定義](docs/BENCHMARKS.md)、[限制](docs/KNOWN_ISSUES.md) 和 [架構](docs/ARCHITECTURE.md)。
