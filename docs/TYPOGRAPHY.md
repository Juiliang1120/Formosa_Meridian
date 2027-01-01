# 字體與字樣

|用途|像素 / 字重|字體|
|---|---|---|
|展示、標題一、標題二、標題三|36/700、28/700、22/600、17/600|英文 Chivo、繁中 IBM Plex Sans TC|
|內文、工具列、說明|15/400、14/500、13/400|依語言選擇|
|指標、道路、區名|26/700、15/500、20/600|依字樣選擇|
|診斷|13/400|Overpass Mono|

一般數字採 Chivo，0 至 9 的字寬相同。混排的繁中標籤整段採 IBM Plex Sans TC。展示頁的道路、區名與金額只用於校對字樣。數據面板只顯示實際觀測值。

[字體資料夾](../Assets/Resources/Fonts) 內無後綴的檔案為 500。Chivo 採用 [Google Fonts](https://github.com/google/fonts/tree/main/ofl/chivo) 的 2.002 版，以 fontTools 匯出靜態字重。[IBM Plex Sans TC](https://github.com/IBM/plex/tree/master/packages/plex-sans-tc/fonts/complete/ttf/hinted) 採用原版完整 TTF，四種字重均保留完整字庫。各字型附 SIL OFL。

選區畫面和道路工具列的繁中標題與內文依 A 方案使用 Medium。獨立的數值欄位使用 Chivo，即時效能與診斷保留 Overpass Mono。中英混排時避免在繁中字型中使用缺少的數學符號。清晰度、基線和圖集記憶體仍須以 Retina 實測。
