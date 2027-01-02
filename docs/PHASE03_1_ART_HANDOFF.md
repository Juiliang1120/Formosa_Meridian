# 《島嶼經緯》Formosa Meridian｜Phase 03.1 給 Claude 的美術交接

> 此為 Phase 03.1 歷史紀錄。現行任務請讀[美術指南](ART_DIRECTION.md)，地圖、分支、截圖編號及模型切換方式均已更新。

使用者指定 Claude 接續多車道版本做美術最佳化。這次希望玩家拉近時看得出哪一輛車在變道，拉遠時也能一眼分辨兩列車流，並保留清晨及傍晚的金色餘暉。優先沿用專案的模型城市風格，後續範圍由使用者決定。

## 先確認版本

1. 先讀根目錄的 [CLAUDE.md](../CLAUDE.md)、[AGENTS.md](../AGENTS.md)、[專案狀態](PROJECT_STATUS.md)、[美術方向](ART_DIRECTION.md) 和 [03.1 測試紀錄](phases/03.md#多車道行駛)。
2. 本次實作分支為 `codex/phase-03-1-multilane`。等整合到 `staging` 後，執行 `git fetch origin`，用 `git show origin/staging:Assets/FormosaMeridian/Core/TrafficLanes.cs` 確認有多車道程式，再依 CLAUDE.md 從最新 `origin/staging` 開獨立的 `claude/traffic-art` 分支。使用者提供的 ZIP 可先離線檢視。若 staging 尚未整合，請保留目前分支，避免基於舊版單列車流改圖。
3. 本次美術 PR 目標為 `staging`。完成檢查後可自動推送自己的獨立任務分支，建立 PR 及合併仍須另行授權，工作內容和負責人仍由使用者決定。

## 建議先比較同一個路口

[青嶼灣北側雙列停等](screenshots/phase031-queues.jpg) · [路口全景](screenshots/phase031-junction.jpg)。兩圖採第 9,900 步的實際車輛位置、固定正午光線、中距離車模及離線 OpenGL。實機近景會顯示 Blender 車模。

- 用 Unity 6000.0.85f2 的 **Formosa Meridian → Phase 03 → Open Traffic**。青嶼灣維持一般車流，從遊戲 08:00 起約 39 秒（1×），觀察東側林蔭大道 X 約 630、Z 約 −124 的西行車如何從內側移到外側。也可按重設視角，觀察 X = 440、Z = −130 路口。
- 用 **Build and Review Mac** 固定車流和鏡頭。比較 `02-junction`、`02b-fleet`、`02c-dual-queues`。檢查道路虛線與車頂的明暗差、行道樹是否遮住車頭、煞車燈與接地陰影是否清楚。近景和中景切換時留意車色、比例、車輪高度及車頭方向。
- 同視角比對 06:35、12:00、17:25、21:00。在淡水河橋檢查車身俯仰，在基隆河大彎遠景檢查標線閃爍。建議先交一組同場景前後對照，再擴大調整。原始素材、授權及匯出方法依現有規範記錄。

## 保持交通邏輯與畫面一致

| 道路 | 每方向車道數 | 車心離道路中心的距離，沿行車方向向右量 |
| --- | ---: | --- |
| Alley | 1 | 1.4 m |
| Street | 1 | 2.8 m |
| Avenue | 2 | 內側 2.2 m，外側 6.2604 m |
| Boulevard | 2 | 內側 4.5 m，外側 8.9072 m |

- 車輛的平面位置、朝向、速度與橋面資料由 `TrafficSimulation.TryPose` 提供。變道歷程約 32 m，車頭已隨軌跡轉向。不要在渲染層再做一次橫移或旋轉。停等車心間距為 6 m，現有車身外框檢查為長 4.26 m、寬 2.18 m。
- 從 `Assets/FormosaMeridian/Runtime/TrafficMesh.cs`、`BlenderFleet.cs`、`Assets/FormosaMeridian/Core/VehicleModels.cs` 及 `Assets/Resources/Atlas/Road.shader` 檢查視覺呈現。近景採實例繪製，中遠景採批次網格。近景切入／切出距離為 90／105 m，中景為 145／170 m。保留現有批次及共用材質。
- 內側可左轉、外側可右轉，兩側都可能直行。避免畫固定的轉彎專用箭頭。現有姿態介面沒有預告轉向的欄位，若需要預告式方向燈，先提出所需介面交由使用者決定。保留 `RoadSpec` 的標線基準、尋路、跟車、車道預約、路口放行和固定步長。
- 交付時附上改動檔案、同角度前後畫面、測試結果和未驗證項目。於專案根目錄執行 `dotnet run -c Release --project tools/Foundation -- --multilane`，三張圖都應排空且車身外框無重疊。Mac 另做 Edit Mode、1×／8× 高流量、縮放、切圖、拆路和復原，分開記錄 Editor 與 Player 的幀時間、GC 和 GPU 成本。
