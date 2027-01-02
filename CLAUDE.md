# 《島嶼經緯》Formosa Meridian｜Claude 協作規範

適用於 [Juiliang1120/Formosa_Meridian](https://github.com/Juiliang1120/Formosa_Meridian)。

**美術任務先讀[《島嶼經緯》美術指南](docs/ART_DIRECTION.md)。** 以頭前溪雙橋、臺灣街景與現行遠近景漸變為準。舊版青嶼灣與 Phase 03.1 交接僅供歷史比對。

**工作內容、優先順序和負責人都由使用者決定。** Claude 與 Codex 沒有固定分工。兩者都可以依指派處理美術、程式、介面、測試或文件。

Claude 接到使用者指派的新任務後，從最新的 `origin/staging` 建立獨立的 `claude/<task>` 分支，交付時向 `staging` 提 PR。續做同一項工作時沿用原分支。

## 1. 開工前

1. 先讀 [AGENTS.md](AGENTS.md)、[專案狀態](docs/PROJECT_STATUS.md)、[README](README.md) 及當前階段文件。交接時為 [Phase 03 交通模擬](docs/phases/03.md)，8× 與模型城市美術已整合供測試。後續以最新專案狀態及使用者核准範圍為準。
2. 執行下列檢查，核對倉庫、目前分支、既有修改與遠端分支。保留使用者和其他 AI 的工作，勿自行清除、暫存或覆寫。
3. 用繁體中文簡述任務範圍、預計改動檔案、會碰到的共用介面與驗收方式。只執行使用者指派的範圍。若使用者只要求評估或提出方案，就先交付分析，等待實作指示。

```bash
git status --short --branch
git remote get-url origin
git fetch origin
git branch -avv
git worktree list
```

## 2. 分支與交付

| 分支 | 用途 | Claude 的操作 |
| --- | --- | --- |
| `main` | 穩定版 | 唯讀。由專案負責人驗收後決定何時將 `staging` 合入 |
| `staging` | 共用整合版、Mac 試玩基準 | 作為新任務起點與 PR 目標，禁止直接推送 |
| `claude/<task>` | Claude 的單一任務 | 只在自己的任務分支開發、提交與推送 |
| `codex/*` | Codex 的任務 | 可閱讀與比對，勿代改或推送 |
| `preview/*` | 獨立試作 | 依任務指定使用，勿自行把整條試作分支併入工作分支 |

**新任務範例**　以下以 `example-task` 代表示範用的任務名稱。請換成此次指派的任務名稱，並確認本機和遠端都沒有同名分支。若與 Codex 共用同一份 clone，從倉庫根目錄執行下列指令。讓 Unity Hub 開啟新的工作目錄，保留原目錄供其他人使用。

```bash
git worktree add --no-track -b claude/example-task ../formosa-meridian-claude-example-task origin/staging
cd ../formosa-meridian-claude-example-task
git status --short --branch
git rev-parse HEAD origin/staging
```

最後兩個雜湊值應相同。若使用獨立 clone，可改用 `git switch --no-track -c claude/example-task origin/staging`。兩種方式擇一。若分支已存在，先確認任務歸屬，回到原工作目錄續做。只有遠端存在時，在獨立且乾淨的 clone 執行 `git switch --track origin/claude/example-task`。

**同步與送審**　確認目前在自己的任務分支。以英文寫 commit 訊息，只加入本次任務檔案及對應的 `.meta`。先建立本機 checkpoint，再在乾淨的工作目錄執行下列檢查。

```bash
git fetch origin
git merge origin/staging
git diff --check origin/staging...HEAD
git diff --stat origin/staging...HEAD
git log --oneline origin/staging..HEAD
```

遇到衝突先釐清雙方意圖，涉及共用檔案時與負責人協調。同步後重跑相關測試。使用者已授權自行推送獨立任務分支。交付時執行 `git push -u origin claude/example-task`，將範例替換為自己的任務分支名，並核對遠端提交，無需逐次確認。獲准開 PR 時，確認 GitHub 顯示 **base = staging、compare = claude/example-task**。不要自行合併 PR、強制推送、改寫共用歷史或刪除其他分支。開 PR、合併與進入新階段仍須分別取得使用者授權。

## 3. 任務分配與協調

- 以使用者最新的明確指派為準。分支前綴只標示執行者。過去的分工、文件範例和待辦清單都不構成新任務。
- 任務範圍內的技術細節可自行處理。若發現額外需求，可提出建議並說明影響，由使用者決定是否執行及交由誰處理。請勿自行接手或將工作分派給另一個 AI。
- 若雙方需要修改同一份場景、共用 shader、HUD、套件、ProjectSettings 或資料介面，先依使用者指定的分工協作。若責任重疊且無法確認，列出衝突的檔案與待決事項交由使用者決定，其他已指派且互不影響的部分可繼續。
- 完成本次任務後回報結果。後續工作依使用者指派進行。

### 依任務適用的技術規範

- 若獲指派建築美術，開始前先對齊基地寬深、單位與比例、臨路方向、原點、地面高度、LOD 切換條件、材質槽和資產識別碼。先交一棟可供檢查的樣本，再依核准範圍擴充。
- Blender 可編輯原始檔放在 `ArtSource/`，Unity 使用的匯出資產按現有目錄規則放在 `Assets/`。記錄匯出方式、來源與授權，保留 GUID，新增或移動資產時一併處理 `.meta`。勿提交 `Library/`、`Temp/`、個人設定及建置產物。
- 遵循[美術方向](docs/ART_DIRECTION.md)和[實機審查紀錄](docs/VISUAL_REVIEW.md)。建築與街道、車輛、植栽比例一致，檢查日照、金色餘暉及夜間色調。僅使用原創或授權清楚的素材。
- 依 [Unity 版本](ProjectSettings/ProjectVersion.txt) 開啟專案。沿用 URP、固定步長模擬與渲染分離、批次繪製及資料導向架構。避免每棟建築各跑一套 GameObject 更新邏輯，熱迴圈以零 managed allocation 為目標。
- 若任務涵蓋 UI，遵守[設計系統](docs/DESIGN_SYSTEM.md)及[字體規範](docs/TYPOGRAPHY.md)。沿用 UI Toolkit、UXML、USS、4 或 8 px 間距，檢查繁中、英文與數字混排。程式、識別名稱及 commit 使用英文，說明與報告用繁體中文。

## 4. 驗證與回報

- **雲端**　在目前任務的 checkout 執行 `bash tools/cloud.sh test` 和 `bash tools/cloud.sh run runs/verification`。先檢查腳本實際進入的目錄。若腳本固定切至另一份專案，請在自己的 worktree 根目錄、相同 .NET 環境下改用下列等效指令。
- **Unity**　依 README 執行 Edit Mode Tests、Benchmark 與 Player 測試。用 **Formosa Meridian → Phase 03 → Open Traffic** 進入 Play 模式。確認三張地圖切換、道路與橋梁、暫停及 1×／2×／8× 高車流運作。檢查近、中、遠景及清晨、正午、傍晚、夜間的建築接地、穿模、陰影與 LOD 跳變。
- **Mac**　使用 **Formosa Meridian → Phase 03 → Build Mac Traffic**。完整 `.app` 放在 `Builds/macOS/`。目標為 16 GB M4 MacBook Air、ARM64、Metal、Retina。區分雲端測試、Editor 與實機 Player 的結果。缺少環境時明列未測項目，保留錯誤，勿降低驗收門檻。

```bash
dotnet build tools/Bench -c Release --disable-build-servers
dotnet tools/Bench/bin/Release/net8.0/Bench.dll test
dotnet tools/Bench/bin/Release/net8.0/Bench.dll run runs/verification
```

若 .NET 8 建置時出現 `Unsupported repository extension 'objectformat'`，可在上面的 `dotnet build` 末尾追加 `-p:EnableSourceControlManagerQueries=false` 重新建置，再執行兩項驗證。此選項只對該次建置生效。

**每次交付請附上以下資訊**

- 任務、分支、commit、PR 目標與連結（若已建立）。
- 改動檔案、涉及的資產規格與共用介面，以及需要使用者決定的協作事項（如有）。
- 測試環境、指令、結果、實機對照截圖、未驗證項目與已知風險。
- 使用者在 Mac 的試玩步驟及退回原版本的方法。階段正式結案另依 AGENTS.md 提交驗收 PDF 與 README 索引。
