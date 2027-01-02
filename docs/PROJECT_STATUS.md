# 專案狀態

|項目|現況|
|---|---|
|正式名稱|《島嶼經緯》Formosa Meridian。Unity 選單與產品名稱為 Formosa Meridian，程式識別名稱為 `FormosaMeridian`。|
|Current Phase|03 交通模擬，最終驗收進行中。待 Unity 與 Mac 複驗及使用者核准|
|開場選區|[臺灣地形圖、片頭與三個區域](TAIPEI.md)。各區資料由初始地形和路網計算。選區版離線核心在 .NET 8 與 Unity 隨附 Mono 各 236/236，待 Unity 及 Mac 複驗。|
|臺灣道路|[斜交四岔圓環](TAIWAN_ROADS.md#斜交四岔圓環)與[車輛及行道樹遠近景漸變](../ArtSource/Streetscape/README.md#遠近景切換)已接入遊戲。電線桿移至[電力系統素材](../ArtSource/Power/README.md)，停止沿道路生成。.NET 8 和 Unity 隨附 Mono 各通過 254/254 項離線核心測試。待 Unity 及 Mac 實機複驗。|
|鋪路測試|[八案變化測試與手動重播](ROAD_PLAYTESTS.md)。測試版按 K 儲存遊戲畫面與該地圖操作。「換一組」使用新種子，「重跑本組」重現上次案例。多岔路口增測第三條支路改建圓環，種子 20261230 離線通過 10,000 案。待 Mac 驗證 27 張固定圖及 2 張變化圖。|
|本輪試玩|Q 逆時針、E 順時針，修正近直線誤判。圓環移至道路。Build Mac Playtest 提供「測試功能」，一般版的交通只顯示統計，季節隨日曆自動變化。[Mac 截圖分享](../README.md#分享-mac-截圖)|
|地圖主題|以臺灣為背景。[新竹・頭前溪](TAIPEI.md)取代青嶼灣，頭前溪開場有兩座跨溪橋與四個聯外入口。臺北兩圖也可直接開局。城鎮建築與交流道尚未實作。|
|Approved Phases|00、01、02 均有條件通過。Phase 03 已核准開發|
|Phase 03|[交通模擬](phases/03.md)，可編輯示範路網、限速尋路、跟車、路口放行與雙語交通選單。初版 Unity Edit Mode 91/91。修正市內憑空發車後只從聯外道路入城，已修正同型直路的跨段排隊空隙。四款車型分三級細節，近景使用 Blender 網格。[斜接路口與折返彎](phases/03.md#斜接路口與折返彎)與[坡地人行道和游標吸附](phases/03.md#坡地人行道與游標吸附)已修正，新增[臺北基隆河地形與繁中數字對齊](TAIPEI.md)。四種路型新增[自動跨河橋與地景](phases/03.md#自動跨河橋與地景)，並加入[道路日照與行道樹](phases/03.md#道路日照與行道樹)。使用者已確認光影效果。單一 Mac 版整合[新竹頭前溪、臺北淡水河及基隆河大彎](phases/03.md#地圖切換)，遊戲內切換可保留各自進度至退出。新增[清晨與傍晚的金色餘暉](phases/03.md#清晨與傍晚的金色餘暉)。[最高速由 4× 提至 8×](phases/03.md#最高速驗證)。[Phase 03.1 多車道](phases/03.md#多車道行駛)已支援選道、變道、合流與分流。[03.1 實機試玩](VISUAL_REVIEW.md#phase-031-實機試玩)確認兩列停等及停發排空。[Phase 03.2 交通號誌與多車通行](phases/03.md#交通號誌與多車通行)已加入分向號誌、路徑衝突檢查與出口空間預留。[03.2 實機截圖](VISUAL_REVIEW.md#phase-032-實機截圖複驗)確認停發排空與返回地圖。[圓環、四季與號誌模型](phases/03.md#圓環四季與號誌模型)已支援多岔雙車道圓環與拆除、感應號誌、左轉專用時相、路面標線與四季草色。前版核心 168/168，三圖九組重播 3,026 趟，另十二組多岔重播 2,466 趟均抵達。[驗收報告](phases/Phase03-acceptance.pdf)。待 Unity Edit Mode、Mac 動態操作、畫面及效能複驗。[03.1 美術交接](PHASE03_1_ART_HANDOFF.md)。|
|Phase 02|[道路建造與實機驗收](phases/02.md)，連續鋪設、單段替換及拆除、復原與重做、資訊面板、路基與路口、局部網格更新。雲端核心測試 64/64，含 48 項道路測試。已審查 [Mac 版 11 張截圖](VISUAL_REVIEW.md#mac-獨立版複驗)，確認分段拆除、復原與重做。Unity Edit Mode 77/77。[最終驗收報告](phases/Phase02-acceptance.pdf)|
|Phase 01|[青嶼灣與字體展示](phases/01.md)、固定時鐘、分頻、相機、Mac 觸控板手勢、地形取樣、雙語 HUD、效能監控。M4 Edit Mode 18/18，含 16 項核心、2 項資源。Phase 00 回歸 10/10。[最終驗收報告](phases/Phase01-acceptance.pdf)|
|Phase 00|環境盤點、Unity 初始檔案、C# 核心、CLI、雲端數值測試、M4 Editor 與 Player 各 85 筆、Edit Mode 10/10（兩種模式各四批 Worker 重疊峰值均為 9）、三種 Burst Inspector 編譯輸出|
|M4 Diagnostics|M4 Editor 釋放檢查完成 100/100，兩輪 Player 900 秒完成，複測後半段 RSS 僅增加 0.11 MiB|
|Follow-up|使用者確認主題警告與 Leak Detected 均已消失。原 13 筆配置來源未明，追蹤持續運作記憶體、滑鼠分項及介面縮放，見[複驗結果](phases/01.md#複驗結果)。Phase 00 尚有獨立視覺項目|
|Known Issues|參閱 [已知限制](KNOWN_ISSUES.md)|
|Latest Benchmark|[一般](../results/baseline.json) 與 [壓力](../results/stress/baseline.json) 均為 Linux A-CLR。M4 基準及待驗證項目見[階段報告](phases/00.md)|
|Latest Git Checkpoint|以 `git log -1 -- Assets/FormosaMeridian` 查詢目前版本|
|Next Allowed Actions|核對 Phase 03 的 Edit Mode 結果、跨河橋選取、日夜光影與行道樹渲染、多車道停等、變道與動態車模切換，量測幀時間和記憶體。持續追蹤 Phase 02 視覺和操作項目|
