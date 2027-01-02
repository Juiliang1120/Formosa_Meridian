# 電力系統 · 預留資產

[pole.glb](pole.glb) 為台灣電線桿的 Sculta 原稿輸出，包含黃黑警示帶、變壓器、礙子與路燈，共 2,988 個三角形。模型原點位於桿底，單位為公尺。此目錄在 Unity 的 Assets 之外，鋪路不會產生電線桿。

若需重建，在本目錄執行 `node pole.mjs output`。腳本共用[街景建模工具](../Streetscape/model.mjs)與 Sculta 0.6.0。桿位、電線跨距及供電行為留待電力系統設計。
