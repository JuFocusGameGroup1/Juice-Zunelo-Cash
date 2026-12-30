# Juice Zunelo Cash — UI 与数据解耦重构方案

> 编制日期：2026-12-30  
> 状态：阶段 A / B / C 已全部执行并验证通过（2026-12-30）  
> 前置分析工具：CodeGraph（`@colbymchenry/codegraph` 1.6.7，索引目录 `.codegraph/`）

---

## 1. 背景与现状量化

### 1.1 已有基础（保留，不推翻）
- `JuiceZuneloCash.Core` 程序集设置 `noEngineReferences: true`，纯 C# 规则层，不依赖 `UnityEngine`，可脱离场景直接做单元测试。
- 各弹窗已有 `PopupView.Bind(...)` 模式，按钮绑定与弹窗栈管理（`PopupManager`）分离。

### 1.2 核心耦合问题（基于实测数据）

| 位置 | 规模/耦合指标 | 具体问题 |
|---|---|---|
| `GameSession`（593 行） | 直接公开 9 个可变子系统对象（`Wallet`、`Withdraw`、`Inventory`、`Levels`、`Dispenser` 等） | 外部绕过统一命令直接改子系统状态；是否触发刷新依赖调用方手工发事件，无统一保证 |
| `GameUI`（822 行） | 手工维护 21 个 `+=/-=` 事件订阅（`Subscribe`/`Detach` 手写两遍极易漏配）；22 处弹窗打开/队列调用；直接访问 `_session` 18 个成员、`_board` 17 个成员 | 视图容器 + 业务流程编排器 + 弹窗调度器三职合一；直接写道具购买、广告发道具、设置开关判断、复活/重开副作用 |
| `GameScreen`（680 行） | `RefreshXxx(GameSession session)` 直接接收 Model 对象，内部读 `session.Withdraw` / `session.Inventory` / `GetLevelDisplay()` | 视图自己算业务显示数据；刷新时机依赖外部调用方记得调用对应 `RefreshXxx`（典型后果：作弊器 `+1 Merge` 走 `session.OnMerge` 未触发 `_board.Merged` 与未升级 `LevelChanged`，导致 `RefreshLevel` 完全不执行） |
| `BoardController`（2,228 行） | 被 UI 直接调用 17 种成员；反向直接读写 `_session.Dispenser` / `TryUseItem` / `OnMerge` 等 | 视图控制层、物理棋盘、业务会话三方双向耦合，UI 强依赖具体 MonoBehaviour 类 |

### 1.3 并行改动与工程约束
- 工作区当前存在大量未提交的并行开发内容（`Core/GlassSim/`、VFX 等），且有少量文件在近期被并行修改（`GameScreen.cs`、`LevelDisplayMapper.cs`、`WithdrawScreen.cs`、`BoardController.cs`）。
- 因此执行采用 **“新增独立程序集/文件为主，存量热点文件最小改动”** 的策略：
  - 不改 Prefab 节点层级、不改序列化字段名、不重新生成 Prefab。
  - 对 `GameScreen` 使用 `partial` 扩展新文件承载新接口，主文件只加 `partial` 关键字一行，不覆盖并行改动。
  - 对 `BoardController` 通过外部包装适配器实现接口，不改其内部物理逻辑。
  - 所有原有公开 `RefreshXxx` 方法保留兼容，确保既有单元测试不破坏。

---

## 2. 目标架构与依赖规则

### 2.1 分层结构（Model → ViewState → View，命令反向通过接口）

```text
JuiceZuneloCash.Core (已有, noEngineReferences: true)
  Model：规则对象 + GameSession 命令门面
        │ 发布领域事件（Merged / Wallet.Changed / Inventory.Changed / Withdraw.* 等）
        ▼
JuiceZuneloCash.Presentation (本次新增, noEngineReferences: true, 仅引用 Core)
  ├─ ViewState 快照：HudViewState / WithdrawViewState（纯 C# 只读展示数据与文案）
  ├─ SnapshotMapper：Model → ViewState 唯一映射处
  └─ Presenter / 协调器：
      ├─ HudStatePresenter：集中订阅 Model 事件、统一合并派发 IHudView.ApplyHud(state)
      ├─ ItemUseController：道具点击决策（Bomb/Hammer/Upgrade 状态分支、0 库存看广告）
      └─ SettingsCommands：设置项切换规则
        │ 仅依赖 Presentation 内定义的纯 C# 窄接口
        ▼
JuiceZuneloCash.Runtime (View & 适配器, 引用 Core + Presentation)
  ├─ View：GameScreen (IHudView)、WithdrawScreen —— 只把快照写进 UI 控件
  └─ 适配器/编排入口：GameUI（薄生命周期与绑定）、BoardControlAdapter（把 BoardController 适配为 IBoardControl）
```

### 2.2 程序集引用规则（严禁循环依赖）
- `JuiceZuneloCash.Presentation.asmdef`：
  - `references`: `["JuiceZuneloCash.Core"]`
  - `noEngineReferences`: `true`（ViewState 不含 `Sprite`/`Color`/`GameObject`，图标用 tier/index 标识，文案用 `string`）
- `JuiceZuneloCash.Runtime.asmdef` 的 `references` 增加 `"JuiceZuneloCash.Presentation"`。
- `JuiceZuneloCash.Tests.EditMode.asmdef` 的 `references` 增加 `"JuiceZuneloCash.Presentation"`，便于直接测试纯逻辑 Presenter。

---

## 3. 详细设计

### 3.1 阶段 A：HUD 快照单向流与刷新收口（Model → ViewState → View）

**新增文件（Presentation）**
1. `HudViewState.cs`
   - `HudChainItem(int Tier, bool IsUnlocked, string RewardText, bool HasReward)`
   - `HudItemSlot(int Count, bool HasCount, string CountText)`
   - `HudViewState` 字段：
     - 现金与提现按钮：`CashText`、`WithdrawButtonText`、`ShowWithdrawDot`
     - 等级与进度：`LevelBarFill`（默认映射 `LevelDisplayInfo.BigLevelProgress`，保持当前产品显示口径不变）、`SubLevelExpFill`（单级合成经验 `SubLevelFill`，备查）、`LevelText`、`BadgeLevelText`、`BadgeTargetText`、`ActualPlayerLevel`、`MergesToNextLevel`
     - 进度气泡（纯文本状态）：`BubbleVisible`、`BubbleLine1`、`BubbleLine2`、`BubbleSignature`
     - 链与预览：`HudChainItem[] Chain`（16 项）、`int NextTier`
     - 道具：`HudItemSlot[] Items`（按 `ItemTypes.All` 顺序，3 项）
2. `HudSnapshotMapper.cs`
   - `public static HudViewState Map(GameSession session)`：把显示格式化逻辑（`WithdrawCopy.FormatCash`、提现就绪判定、气泡文案 `WithdrawCopy.GetBubbleState`、链奖励文案）全部收拢到这一个方法。
3. `IHudView.cs`
   - `void ApplyHud(in HudViewState state)`：视图实现的唯一数据入口。
4. `HudStatePresenter.cs`（`IDisposable`）
   - 构造：`HudStatePresenter(GameSession session, IHudView view)`；支持 `SetView(IHudView)` 或重复 Initialize 时重建。
   - 订阅表（全部在 `Dispose()` 中成对 `-=` 注销）：

   | Model 事件 | 签名 | 触发刷新范围 |
   |---|---|---|
   | `session.Merged` | `Action<MergeReport>` | 全量快照（**修复作弊器 `+1 Merge` 不刷新**） |
   | `session.Levels.LevelChanged` | `Action<int>` | 全量快照 |
   | `session.Wallet.Changed` | `Action` | 现金/提现按钮快照 |
   | `session.Inventory.Changed` | `Action<ItemType>` | 道具槽快照 |
   | `session.Dispenser.Changed` | `Action` | Next 预览与快照 |
   | `session.Withdraw.ProgressChanged` / `StageChanged` / `MethodChanged` / `ReviewSubmitted` / `ReviewFailed` / `ReviewCompleted` | 对应事件签名 | 提现按钮、进度与气泡快照 |

   - 去抖/重入安全：`RefreshNow()` 同步派发；若派发过程中再次触发 Model 变更，置 `_refreshAgain` 标记，在循环内补刷（上限 4 次防死循环）。
   - `Tick(float deltaSeconds)`：承接原 `GameUI.Update` 每秒一次的定时刷新，减少 `GameUI` 手动计时器代码。

**`GameScreen` 改动（最小侵入）**
- 主文件仅改类声明：`public sealed partial class GameScreen : UiView, IHudView`。
- 新增 `Runtime/UI/GameScreen.Hud.cs`（partial）：
  - 实现 `ApplyHud(in HudViewState state)`：只读写自身序列化 UI 字段（Text/Image/GameObject），**不再访问 `GameSession`**；图标通过 `Tier`/`IsUnlocked`/`NextTier` 从 `_art` 取 Sprite。
  - 提供 `ApplyBubbleTextOnly` 或内部复用现有进度气泡滑入滑出方法，保持原有滑入滑出动画不回归。
- 原 `RefreshCash` / `RefreshLevel` / `RefreshWithdraw` / `RefreshChain` / `RefreshItems` / `RefreshNext` 方法签名保留，供未迁移代码和既有测试调用。

**`GameUI` 接入**
- 持有 `HudStatePresenter _hudPresenter`；在 `Initialize` 时创建并启动，在 `Detach()` 中 `Dispose()`。
- `GameUI.Update` 中的 HUD 定时刷新改为调用 `_hudPresenter.Tick(Time.unscaledDeltaTime)`。
- 原 `OnSessionChanged` 中 HUD 手动逐项 `RefreshCash/RefreshLevel/RefreshChain` 改由 Presenter 自动触发，避免双重路径。

---

### 3.2 阶段 B：业务命令解耦（道具使用、设置开关、棋盘接口）

**新增 Presentation 纯 C# 窄接口与控制器**
1. `IBoardControl.cs`（不含任何 Unity 类型）
   - 属性：`ItemType? TargetingItem`、`bool IsBombArmed`
   - 方法：`void SetPaused(bool paused)`、`void CancelTargeting()`、`bool ArmBomb()`、`void DisarmBomb()`、`bool BeginTargeting(ItemType item)`、`void ClearBoard()`、`int PerformRevive()`
2. `Runtime/Board/BoardControlAdapter.cs`
   - 包装 `BoardController` 实现 `IBoardControl`，构造注入 `BoardController` 实例；零侵入 `BoardController.cs`。
3. `ItemUseController.cs`（纯 C#）
   - 签名：`ItemClickOutcome HandleClick(GameSession session, IBoardControl board, IAdService ads, ItemType type)`
   - 集中原 `GameUI.OnItemClicked` 与 `OnAddItemClicked` 的全部业务规则：
     - Bomb：已 armed → `DisarmBomb()`；库存 0 → 直接调 `ads.ShowRewarded`（完成后 `session.GrantItem`，不发 toast）；有库存 → `board.ArmBomb()`。
     - Hammer/Upgrade：库存 0 → 直接播激励发道具；正在对应该道具 targeting → `CancelTargeting()`；否则 `board.BeginTargeting(type)`。
   - 返回 `ItemClickOutcome` 枚举供 View 做非模型反馈（如 toast 已屏蔽，主要供测试断言精确分支结果）。
4. `SettingsCommands.cs`（纯 C#）
   - `public static SessionSettings Toggle(SessionSettings current, int index)`：把原 `GameUI.ShowSettingsPopup` 中的 0/1/2 音乐/音效/震动翻转逻辑抽为纯函数。

**`GameUI` 改动（保持公开入口兼容）**
- `OnItemClicked` / `OnAddItemClicked` 保留原公开签名与 `IsModalOpen` 判断（确保未 `Initialize` 只注入 `_session`/`_board` 的既有测试仍可用），内部委托给 `ItemUseController.HandleClick`，库存监听刷新由 `HudStatePresenter` 自动完成。
- `ShowSettingsPopup` 中的 `toggleSetting` 回调改为 `ToggleSetting` 纯函数 + `_session.UpdateSettings`，删除手写 if/else 分支。
- 复活的广告完成回调（`PerformRevive` + `NotifyRevived`）与重开副作用（`ClearBoard` + `NotifyRestart`）收敛到对应命令方法，View 只负责弹窗文案与开关。

---

### 3.3 阶段 C：验证与闭环

1. **新增纯逻辑单元测试 `Assets/Tests/EditMode/PresentationTests.cs`**：
   - `HudSnapshotMapper`：快照字段（现金格式、提现就绪文案、链 9~16 档奖励文案、道具显隐、进度字段）映射准确。
   - `HudStatePresenter`：
     - 调 `session.OnMerge(5)` **未升级时也立即触发 `ApplyHud` 且等级/经验字段同步更新**（直接回归本次“作弊器 +1 Merge 不涨经验显示”的根因）。
     - `Inventory` 变化自动刷新道具槽数量；`Dispose()` 后再改数据不再触发刷新（无泄漏/野回调）。
   - `ItemUseController`：Bomb 分支（arm / disarm / 0 库存广告发道具不 arm）、Hammer 分支（首次开始 targeting / 再点取消 / 0 库存直接广告发道具）行为符合规则且不依赖弹窗。
   - `SettingsCommands.Toggle` 翻转 0/1/2 对应开关且互不影响。
2. **编译与测试门禁**：
   - Unity 刷新编译 0 错误；运行 `PresentationTests`、`FeedbackRegressionTests` 及全部 UI/GameSession 相关测试全绿。
3. **CodeGraph 同步与架构验证**：
   - 执行 `codegraph sync` 更新 `.codegraph` 索引。
   - 检查 `Presentation` 程序集没有反向引用 `Runtime`（通过 asmdef 与文件引用 grep 双重确认，无循环依赖）。
   - 确认 `.codegraph/` 不进入 git 跟踪。

---

## 4. 回滚与兼容说明
- 执行前将涉及的存量文件内容备份到 `/tmp/jzc_refactor_backup/`（不执行 `git commit` 等修改仓库历史的操作），出问题可按文件恢复。
- Prefab 二进制/序列化内容不变（除之前已完成的 `SettingsPopup` 文案等独立修复外，本次重构不改任何 Prefab）。
- `GameScreen` 与 `GameUI` 的既有公开方法均保留兼容签名，降低并行分支合入成本。

---

## 5. 实际执行结果记录（2026-12-30）

- **新增程序集与文件**：
  - `Assets/JuiceZuneloCash/Presentation/JuiceZuneloCash.Presentation.asmdef`（`noEngineReferences: true`，仅引用 `Core`）。
  - `HudViewState.cs`、`HudSnapshotMapper.cs`、`IHudView.cs`、`HudStatePresenter.cs`（阶段 A）。
  - `IBoardControl.cs`、`ItemUseController.cs`、`SettingsCommands.cs`（阶段 B）。
  - `Runtime/UI/GameScreen.Hud.cs`（`partial` 实现 `IHudView.ApplyHud`）、`Runtime/Board/BoardControlAdapter.cs`。
  - `Assets/Tests/EditMode/PresentationTests.cs`（6 个纯逻辑测试）。
- **存量文件最小改动**：
  - `GameScreen.cs` 主文件仅加 `partial` 关键字；原 `RefreshXxx(GameSession)` 保留兼容。
  - `GameUI.cs` 保留公开入口签名，道具点击委托 `ItemUseController`、设置开关委托 `SettingsCommands.Toggle`、HUD 刷新路由到 `HudStatePresenter`（由它统一订阅 `session.Merged` 等 11 个领域事件并在 `Dispose` 中成对注销）；原 `RefreshXxx` 与计时刷新由 Presenter `Tick` 收口。
  - `JuiceZuneloCash.Runtime.asmdef` 与 `JuiceZuneloCash.Tests.EditMode.asmdef` 增加 `JuiceZuneloCash.Presentation` 引用；`BoardController.cs` 零改动（由外部 `BoardControlAdapter` 适配）。
- **验证结果**：
  - Unity 编译 0 error，`JuiceZuneloCash.Presentation.dll` 独立生成。
  - `PresentationTests`（6 个）+ 反馈回归（4 个）+ 炸弹回归（3 个）共 13 个相关测试 13/13 通过。
  - 程序集纯净性检查：`Presentation/*.cs` 内 0 处 `using UnityEngine` / `JuiceZuneloCash.Runtime` 引用，无循环依赖。
  - Play 模式真机验证：故意污染 HUD 文本与进度条后，直接调用 `session.OnMerge(5)`（不走棋盘、未升级 20 级），HUD 在当次调用中自动恢复正确余额文本与最新进度（剩余合成次数 37 → 36），玩家存档已恢复备份。
  - CodeGraph 已执行 `sync` 同步至最新索引。
