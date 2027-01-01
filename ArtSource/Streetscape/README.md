# 島嶼經緯 · 新竹街景試作

九款原創近景模型使用 [Sculta 0.6.0](https://github.com/wrong-nebula/sculta) 產生。GLB 可用 Blender 開啟，單位為公尺，原點位於地面中心。Sculta 原稿以 Z 為上方、車頭朝 +Y。匯出的 glTF 使用 Y 為上方。建模程式和 GLB 放在 ArtSource，尚未加入 Unity 的車流、種植和道路系統。

|檔名|設計|三角形|
|---|---|---:|
|scooter|低踏板速克達、雙後照鏡、後扶手|2,708|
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

每款產生一個 .sculta 和一個 .glb。輸出資料夾可以更換。使用固定種子重現樹形，更改 trees.mjs 內的種子即可產生同類變體。車身與植栽均為靜態模型，花果分別展示不同時節的樣貌。圓環模型只含中央島，電線桿未綁定相鄰跨距。實際接入前需另外處理網格合批、遠景簡模、車輛燈色與季節資料，並依路口可用半徑調整造景。
