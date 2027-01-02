# 島嶼經緯 · 新竹街景

九款原創近景模型使用 [Sculta 0.6.0](https://github.com/wrong-nebula/sculta) 產生。GLB 可用 Blender 開啟，單位為公尺，原點位於地面中心。Sculta 原稿以 Z 為上方、車頭朝 +Y。匯出的 glTF 使用 Y 為上方。遊戲使用從 GLB 匯出的網格，無須安裝 Sculta。[九款模型離線預覽](../../docs/screenshots/phase03-tw-streets.jpg)

|檔名|設計|三角形|
|---|---|---:|
|scooter|低踏板速克達、雙後照鏡、後扶手與戴安全帽的騎士|3,812|
|blue-truck|平頭藍色小貨車、壓紋貨斗、分段欄板|3,692|
|banyan|榕樹，低展樹冠和氣根|1,700|
|camphor|樟樹，圓冠與深淺綠葉|1,332|
|flame|鳳凰木，傘狀樹冠和橙紅花簇|2,916|
|blackboard|黑板樹，四層輪生樹冠|2,036|
|goldenrain|臺灣欒樹，橙粉色蒴果|2,684|
|pole|黃黑警示帶、變壓器、礙子、路燈|2,988|
|wind-garden|風之環，直徑 14 公尺的中央島與六列花帶|7,998|

## 重新建模

在這個目錄執行下列指令。需要 Node.js 及 npm。首次使用 npx 會下載指定版本的 sculta-3d。已經有本機副本時可將 SCULTA 環境變數指向該套件的 bin/sculta.mjs。

~~~sh
node vehicles.mjs output
node trees.mjs output
node landmarks.mjs output
~~~

每款產生一個 .sculta 和一個 .glb。輸出資料夾可以更換。使用固定種子重現樹形，更改 trees.mjs 內的種子即可產生同類變體。
## 匯入 Unity

將要使用的 GLB 放到本目錄的 `glb/`，在專案根目錄執行 `python3 tools/export_streets.py`。需要 Python 3.9 以上、NumPy 和 SciPy。此工具只讀取上述 Sculta 腳本輸出的平面節點結構。匯出時套用節點變換、轉為車頭朝 +Z、反轉三角形繞序，並將線性顏色轉回 sRGB。

`Assets/Resources/Atlas/` 下兩個檔案的開頭是 STR1 和 32 位元網格數，單一網格沿用 [Fleet 的頂點和索引格式](../README.md)。名稱、順序與材質代碼須和讀取端一致。

- `TaiwanFleet.bytes` 依序為機車與藍色小貨車。兩者在車流中使用現有選道與跟車規則，保留原有的車距。近景網格依煞車狀態分批繪製，中遠景使用 `VehicleModels` 的簡模。
- `StreetProps.bytes` 依上表後七款的順序，另附五款行道樹的遠景簡模。樹種、大小和朝向依位置決定。鳳凰木在夏季開花，臺灣欒樹在秋季顯果。電線桿沿地面道路單側設置，避開停車灣與橋面，未模擬配電或跨距電線。
- 中央島的「風之環」保留水平基座。可用草地半徑達 2.8 公尺時按比例縮放，直徑上限 14 公尺。大島外圍保留原有樹叢和灌木，極小的島沿用植栽。
