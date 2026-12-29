# Juice Merge 玩法实现文档

> 对象：`Juice Merge`（包名 `com.redrope.tropicmerge`），本文以 **v1.3.8**（versionCode 303，Unity 6000.0.85f2，IL2CPP arm64）的反编译结果为准，并对照 **v1.2.2**（用户提供的 base split，versionCode 88）标出差异。
> 逆向日期：2026-12-28。所有结论按可信度打标签：

| 标签 | 含义 |
|---|---|
| **【代码】** | 来自 v1.3.8 `libil2cpp.so` 的反编译（Ghidra 12.2 headless，1466 个函数） |
| **【配置】** | 来自 APK 内置的远程配置默认值 `cm_*.bin`（KiteSDK 下发，内置 JSON 已解密） |
| **【资源】** | 来自 Unity 资源（`GlassTierDefinition` / `GlassTierCatalog` / `GameTuning` 等 MonoBehaviour 序列化数据） |
| **【推断】** | 根据以上证据推理，未直接读到对应代码或数值 |

> 注意：内置配置只是**默认值**。游戏运行时由 KiteSDK 远程下发同名 JSON 覆盖（见 §14.2），线上数值可能与本文不同；失败判定规则就是这样一个只能靠远程配置确定的例子（见 §10.2）。

---

## 目录

1. [总览](#1-总览)
2. [坐标系与桌面几何](#2-坐标系与桌面几何)
3. [档位定义与碰撞体](#3-档位定义与碰撞体)
4. [物理引擎 GlassSimulation](#4-物理引擎-glasssimulation)
5. [融合（Merge）](#5-融合merge)
6. [发射、瞄准与输入](#6-发射瞄准与输入)
7. [队列与权重](#7-队列与权重)
8. [计分与连击](#8-计分与连击)
9. [冒险模式](#9-冒险模式)
10. [无尽模式与失败判定](#10-无尽模式与失败判定)
11. [复活、续命与结算](#11-复活续命与结算)
12. [道具](#12-道具)
13. [元系统（体力、联赛、进度、票券…）](#13-元系统体力联赛进度票券)
14. [保护与配置下发](#14-保护与配置下发)
15. [v1.2.2 → v1.3.8 差异](#15-v122--v138-差异)
16. [对早期推断的更正](#16-对早期推断的更正)
17. [附录：常量、字段偏移、产物索引](#17-附录常量字段偏移产物索引)

---

## 1. 总览

**一句话玩法**：从桌面近端（屏幕下方）把一杯"饮料"沿桌面推出去，它在桌面上滑行、碰撞、堆叠；两个**同档位**的杯子碰到一起融合成高一档的杯子。冒险模式在限定步数内合成目标档位；无尽模式不断合成、堆高，直到有杯子越过失败线。

**技术栈【代码】**

| 项 | 结论 |
|---|---|
| 引擎 | Unity 6000.0.85f2，IL2CPP，metadata v31 |
| 游戏逻辑程序集 | `GlassMerge.Runtime.dll`（命名空间 `GlassMerge.*`）；Java 层无玩法代码 |
| 依赖注入 / 事件 | Zenject（`SignalBus`，规则层通过信号解耦） |
| 远程配置 | KiteSDK（`cm_*.bin` TextAsset，JSON） |
| 物理 | **完全自研 2D 物理** `GlassMerge.Core.GlassSimulation`：工程里**没有任何 Unity Collider/Rigidbody**；只用到 `UnityEngine.Vector2`；随机数用 `System.Random` |
| 步进 | 固定 60 Hz（`GameTuning.performance.simHz = 60`【资源】），`SimulationDriver.Tick` 每帧按 `Time.fixedDeltaTime` 推进，慢帧拆成多个子步【推断，见 §4.2】 |

**核心类一览【代码】**

| 类 | 职责 |
|---|---|
| `Core.GlassSimulation` | 物理：刚体列表、接触、TOI 扫掠、求解器、融合检测 |
| `Core.GlassBody` | 一个杯子（struct，0x88 字节） |
| `Core.TableGeometry` | 桌面四边、`PushInside`、边深度查询 |
| `Data.GameTuning` | 12 个参数区（launch/slide/contact/fusion/table/failure/rendering/performance/economy/solver/tiers/effects） |
| `Data.GlassTierDefinition` / `GlassTierCatalog` | 档位定义（半径、重量、升级链）、17×17 接触表 |
| `Gameplay.LaunchDirector` | 发射、瞄准、队列（loaded / up next） |
| `Gameplay.ShotPathForecaster` | 落点预测线 |
| `Gameplay.MatchFlow` | 对局状态机 |
| `Gameplay.ChallengeDirector` | 冒险关卡（目标、步数、预生成） |
| `Gameplay.FailLineSentry` | 失败线哨兵 |
| `Gameplay.EndOfRunDirector` | 失败后的复活 / 续命 / 结算 |
| `Gameplay.BoosterDirector` | 四种道具 |
| `Gameplay.ScoreLedger` / `ComboDirector` | 积分、连击 |
| `Gameplay.DynamicQueueDirector` | 无尽模式的"动态队列"（前瞻式选档） |

**对局状态机 `MatchFlow`【代码】** `State`：`1 = Running`，`2 = Failed`，`3 = Finished（已结算）`，`4 = Completed（通关）`。`OnMatchFailed`：Running→Failed，冻结物理（`CompleteGrowth` + 置 `+0xd4` 冻结标志）；`ResumeAfterRevive`：Failed→Running 并解冻；`GiveUp`：Running→Failed；`CompleteRun`：Running→4；`FinishRun`：Failed→3。

---

## 2. 坐标系与桌面几何

单位为 Unity 世界单位（约等于"杯身直径 ≈ 1.4–1.8"）。y 轴向上为正，**+y 是桌面远端（屏幕上方）**，饮料从近端（−y）向远端滑行。

**桌面四角 `GameTuning.table`【资源】**（1.2.2 与 1.3.8 完全相同，`v1.3.8` 从 124 字节的 MonoBehaviour 原始数据直接解出）

| 角 | x | y |
|---|---|---|
| farLeft（远左） | −6.24 | 8.50 |
| farRight（远右） | 6.36 | 8.42 |
| nearRight（近右） | 9.22 | −10.57 |
| nearLeft（近左） | −9.08 | −10.52 |

桌面是一个近宽远窄的梯形（透视桌面），四条边即"轨道（rail）"。

**关键 y 坐标【配置】**

| 项 | 值 | 来源 |
|---|---|---|
| 发射原点 `launch.originY` | −9.25 | `cm_gameplay_config` |
| 失败线 `failure.lineY` | −6.5 | `cm_gameplay_config` |
| 警戒线 | `lineY + alertZone` = −6.5 + 3 = **−3.5** | `FailLineSentry.Step`【代码】 |
| 瞄准指示器高度 | `originY + guideLift` = −9.25 + 5.5 = −3.75 | `LaunchDirector.MoveAim`【代码】 |
| 远端边缘 | ≈ 8.4–8.5 | 四角坐标 |

**其它 table 参数【配置】**：`wallBounce 0`，`wallGrip 0.17`，`cornerCalm 1`，`cornerReach 0.8`，`dozeSpeed 0`，`farEdgeDepthScale 0.35`。`railInwardBias`（撞墙后向内偏转量）未下发，取模型默认值。

**其它 GameTuning 序列化值【资源】**：`rendering { orderBase 100, orderPerUnit 10, shadowOrderShift −1000, shadowOrderFloor 5, sortInterval 0.1 }`，`performance { simHz 60, autoTune true, viewPoolSize 12 }`，`effects { fusionTweenTime 0.2 }`。`GameTuning` 只序列化 `table / rendering / performance / effects` 四个区，其余区的数值全部来自 `cm_gameplay_config`（`[SerializeField]`/`[NonSerialized]` 在 metadata 中不可见，靠构造函数与反编译确认）。

---

## 3. 档位定义与碰撞体

### 3.1 档位表【资源】

v1.3.8 的默认档位集是 `GlassTierCatalogFallback`（16 档 + 炸弹）。由 `GlassTierDefinition` MonoBehaviour（无内嵌 TypeTree，按 metadata 字段顺序手工解析）得到：

| 档位 | heft（质量） | bodyRadius | rimRadius | footShift.y | footDepth | edgeReach | farEdgeReach |
|---|---|---|---|---|---|---|---|
| 1 | 0.53 | 0.72 | 0.56 | −0.68 | 0.29 | 0.23 | 0 |
| 2 | 0.73 | 0.81 | 0.65 | −0.73 | 0.36 | 0.26 | 0 |
| 3 | 0.78 | 0.88 | 0.73 | −1.00 | 0.35 | 0.33 | 0 |
| 4 | 1.00 | 0.95 | 0.76 | −1.20 | 0.42 | 0.39 | 0 |
| 5 | 1.08 | 1.06 | 0.98 | −1.36 | 0.40 | 0 | 0 |
| 6 | 1.30 | 1.14 | 1.06 | −1.94 | 0.45 | 0 | 0 |
| 7 | 1.68 | 1.28 | 1.06 | −2.12 | 0.52 | 0 | 0 |
| 8 | 2.29 | 1.70 | 1.52 | −2.20 | 0.52 | 0 | 0 |
| 9 | 3.38 | 1.83 | 1.39 | −2.20 | 0.73 | 0.70 | 0 |
| 10 | 6.64 | 2.07 | 1.76 | −2.15 | 0.85 | 0.72 | 0 |
| 11 | 7.20 | 1.92 | 2.13 | −2.26 | 0.97 | 0.75 | 0 |
| 12 | 7.20 | 1.68 | 1.87 | −2.07 | 1.10 | 0.75 | 0 |
| 13 | 7.20 | 1.87 | 2.07 | −2.32 | 0.89 | 0.75 | 0 |
| 14 | 7.20 | 1.67 | 1.86 | −2.62 | 0.60 | 0 | 0 |
| 15 | 7.20 | 1.85 | 2.05 | −2.48 | 0.72 | 0 | 0 |
| 16 | 7.20 | 1.86 | 2.07 | −1.93 | 1.32 | 0.75 | 0 |
| 炸弹（tier 17） | 1.60 | 0.95 | 0.90 | −0.94 | 0.42 | 0.26 | 0 |

- `heft` 列与 `cm_gameplay_config.tiers.heft` 完全一致【配置】；`TierHeft(tier) = max(HeftOf(tier), 0.01)`【代码】。
- 升级链：`definition.upgrade` 指向下一档（T1→T2→…→T16，T16 与炸弹的 `upgrade` 为空）【资源】。
- 每档还有 `bodyRadiusRatio`（≈0.79–0.91）、`rimRadiusRatio`、`packDepthScale`、`measuredFootprint`（美术量出来的足印，`baked=true`）【资源】。

### 3.2 两两接触表 `pairContact`【资源】

`GlassTierCatalog.pairContact` 是 **17×17 的 Vector2 表**，`cell[i][j] = (reach_i, reach_j)`，即"i 档杯与 j 档杯接触时，各自沿法线的半长"。对角线 ≈ `bodyRadius / bodyRadiusRatio`，非对角线有大量手工覆盖（例如 T8 一整行都是 1.88，T16 一整行都是 2.35，表示这两档对任何杯子都"撑得很开"）。下表为 x 分量（行 = i 档，列 = j 档，最后一行/列为炸弹）：

```
      T1    T2    T3    T4    T5    T6    T7    T8    T9   T10   T11   T12   T13   T14   T15   T16  Bomb
T1   0.80  0.80  0.79  0.71  0.71  0.80  0.80  0.80  0.71  0.80  0.76  0.78  0.78  0.76  0.76  0.79  0.72
T2   0.89  0.89  0.88  0.89  0.88  0.89  0.89  0.89  0.82  0.89  0.88  0.88  0.87  0.86  0.86  0.87  0.84
T3   0.93  0.93  0.96  0.96  0.95  0.96  0.96  0.96  0.95  0.96  0.95  0.95  0.95  0.95  0.95  0.96  0.96
T4   1.15  1.04  1.10  1.07  1.10  1.09  1.10  1.10  1.08  1.10  1.10  1.10  1.10  1.08  1.09  0.99  0.95
T5   1.24  1.10  1.14  1.13  1.15  1.09  1.11  1.13  1.09  1.15  1.14  1.15  1.15  1.09  1.10  1.09  1.04
T6   1.11  1.11  1.13  1.12  1.21  1.21  1.21  1.17  1.20  1.18  1.13  1.21  1.19  1.14  1.20  1.07  1.06
T7   1.21  1.21  1.25  1.24  1.37  1.38  1.35  1.34  1.35  1.35  1.25  1.38  1.34  1.31  1.38  1.29  1.13
T8   1.88  1.88  1.88  1.88  1.88  1.88  1.88  1.88  1.73  1.88  1.88  1.88  1.87  1.87  1.86  1.86  1.83
T9   1.63  1.66  1.83  1.71  2.03  2.12  2.15  2.14  2.02  2.17  2.05  2.11  2.17  2.17  2.09  2.17  1.36
T10  2.28  2.28  2.28  2.28  2.28  2.28  2.28  2.28  2.28  2.28  2.28  2.28  2.28  2.24  2.28  2.28  2.28
T11  2.36  2.35  2.44  2.44  2.44  2.44  2.44  2.44  2.35  2.44  2.44  2.44  2.44  2.11  2.44  2.44  2.24
T12  2.07  2.07  2.12  2.09  2.12  2.12  2.12  2.12  2.10  2.12  2.12  2.12  2.12  2.04  2.10  2.07  2.07
T13  2.26  2.26  2.35  2.32  2.37  2.33  2.35  2.37  2.37  2.37  2.35  2.37  2.37  2.26  2.37  2.26  2.19
T14  1.27  1.27  1.41  1.33  1.74  2.05  1.99  2.05  1.64  2.11  2.05  2.07  2.11  2.11  1.86  2.11  1.11
T15  2.12  2.11  2.25  2.19  2.31  2.30  2.31  2.28  2.31  2.31  2.23  2.30  2.31  1.97  2.31  2.11  2.06
T16  2.35  2.35  2.35  2.35  2.35  2.35  2.35  2.35  2.35  2.35  2.35  2.35  2.35  2.35  2.35  2.35  2.35
Bomb 1.04  1.04  1.05  1.05  1.01  1.04  1.01  1.01  0.51  1.04  1.00  1.03  0.94  0.98  0.90  1.05  1.05
```

同一张表还有 `measuredPairContact`、`drawnPairContact`、`drawnPolarContact`（美术用途）与之并列【资源】。

**碰撞体结论【代码】【资源】**：没有圆/矩形碰撞体，每对杯子的"接触距离"直接查 `pairContact`，杯子的"足印"用 `FootCenter = Position + FootShift`（`footShift.y` 为负，即碰撞中心在杯身图形下方——杯子是"立在桌面上"的，美术图形高于物理中心）。

### 3.3 运行时尺寸与出生动画【代码】【配置】

`GameTuning` 的取尺寸函数（v1.3.8）：
- `BodyRadiusOf(def)` = `tiers.collisionRadius[tier]`（>0 时）否则 `measured.bodyRadius × SizeOf(def)`；
- `RimRadiusOf(def)` = `tiers.wallRadius[tier]`（>0 时）否则 `rimRadius × SizeOf`；
- `FootDepthOf(def)` = `tiers.footLift[tier]`（>0 时）否则 `footDepth × fusion.rimRadiusBoost × table.farEdgeDepthScale`（远端边缘的深度按 0.35 缩短）；
- `SizeOf(def)` = `tiers.size[tier]` × `definition._ladderScale` × `TierEntry(...)`，默认 1。

`fusion.bodyRadiusBoost 1.1`、`footDepthBoost 2.25`、`pairGap 0`、`bombFootprintScale 0.8`：生成刚体（`MakeProbe`）时基准半径/足深/炸弹足印的倍率【推断：`MakeProbe` 反编译质量不佳，按字段语义与 `BlastRadius = bombBlastRadius + pairGap` 的用法判断】。

`Growth`（0x50）是出生"弹出"动画进度，`slide.growthRate 6` 即约 0.17 s 长到 1；`HoldGrowth / ReleaseHeldGrowth` 让预生成的杯子等发射时再播放；冻结棋盘时 `CompleteGrowth` 直接置 1。

---

## 4. 物理引擎 GlassSimulation

### 4.1 刚体 `GlassBody`（struct，0x88 字节）【代码】

| 偏移 | 字段 | 说明 |
|---|---|---|
| 0x00 | Handle | 唯一 id |
| 0x04 | Tier | 档位 |
| 0x08 | Position | Vector2 |
| 0x10 | Velocity | Vector2 |
| 0x18 | RecoilSlideTime | 被撞后"打滑"剩余时间 |
| 0x1c | ReboundFloored | 本步是否落在"反弹地板"上 |
| 0x20 | ReboundFloorY | 反弹地板 y |
| 0x24 | Heft | 质量（求解用，可被链式阻尼临时放大） |
| 0x28 | Size | 当前尺寸倍率 |
| 0x2c–0x4c | Base* | 各类基准半径/深度/伸出量 |
| 0x50 | Growth | 出生动画进度 |
| 0x54 | GrowthHeld | 出生动画是否暂停 |
| 0x58 | FootShift | 足印偏移 |
| 0x60 | FuseCooldown | 融合冷却 |
| 0x64 | Retired | 已标记删除 |
| 0x65 | IsBomb | 是炸弹 |
| 0x66 | NoFuse | 禁止融合（如障碍物上的杯子） |
| 0x67 | InFlight | 已发射、尚未落地 |
| 0x68 | FromLauncher | 来自发射器 |
| 0x6c | RicochetsLeft | 剩余反弹次数 |
| 0x70 | Ending | 飞行结束标志 |
| 0x74 | ChainHop | 链式接触跳数 |
| 0x78 | Set | 套系（不同套系不融合） |
| 0x80 | Definition | 档位定义 |

**无旋转**：刚体只有位置和线速度，所有求解都作用于质心（`ApplyContactImpulse`：`a.v −= J/heft(a)`，`b.v += J/heft(b)`，静态体 `contact.b < 0` 时只动 a）【代码】。

### 4.2 步进与"休眠"【代码】

`Step(dt)`：
1. 若上一步被标记为"静止候选"（`restCandidate`），且 `skipRestingSteps` 开启、`restedSteps < 30`、`dt` 与上一步相同、状态仍"如离开时一样"（`StillAsLeft`）→ `restedSteps++`、`restingStepsSkipped++`，**直接返回不做物理**。
2. 否则若不需要跳步 → `StepOnce(dt)`；若可跳步 → `RememberState()`，`StepOnce(dt)`，再判断 `stateVersion` 是否变化且 `StillAsLeft` 来决定是否成为静止候选。

即：**整桌静止后最多跳过 30 个物理步**（省电/省 CPU），任何状态版本变化（生成、融合、发射）都会唤醒。

`SimulationDriver.Tick`：若 `CoveredSceneHold.WorldHeld`（场景被遮挡/暂停）则不推进；否则 `steps = max(1, (int)(t + 0.5))`（`t` 为一个 Unity 时间属性，未解析到符号名），循环 `steps` 次调用 `AdvanceFrame(fixedDeltaTime / steps)`，并记录耗时（`LastMs/AverageMs/PeakMs`）【代码】。【推断】`t` 是帧间隔，作用是在慢帧把这一帧的物理拆成多个子步，保证模拟时长恒等于 `fixedDeltaTime`。

### 4.3 一步的流水线 `StepOnce(dt)`【代码】

```
RefreshFarReaches                       // 刷新远端伸出量（随 Growth 变化）
(sim+0x80 持有对集合操作)               // 每步开头处理"允许作者重叠"的杯子对【推断：Clear/RemoveWhere】
TickCooldowns                           // FuseCooldown -= dt
RicochetOffTouchingRails                // 飞行中撞轨道 → 反弹
if (!solver.legacy) {
    CollectRestingContacts              // 收集接触（含"可融合"标记）
    PropagateChain                      // 链式阻尼：按接触链长度放大质量
    SolveContactVelocities              // 速度求解（顺序冲量，10 次迭代 + 链式阻尼后处理）
    TurnRailStrikesInward               // 撞墙后的速度向内偏转
    EaseTowardFloors                    // 向"地板"缓动
    SweepIntegrate                      // TOI 扫掠积分（最多 30 遍）
    ApplySlideDecay                     // 滑行衰减
    ApplyPull                           // 可融合对的相互吸引（pullStrength=0 → 关闭）
    SolveContactPositions               // 位置求解（10 次迭代）
    FuseTouchingPairs                   // 融合
    ClampAllToTable(0.0005)             // 全部夹回桌面
    ForgetSettledChains                 // 清掉已静止的链
} else {  // legacy 分支（配置 legacy=false，不走）
    EaseTowardFloors → SweepIntegrate → ApplySlideDecay → ApplyMagnetism
    → ClampAllToTable(0) → SeparateOverlapsLegacy → ClampAllToTable(0)
}
SettleEndedFlights                      // 结束的飞行 → 落地
EndLauncherRuns
RetireNonFinite / FlushRetired          // 清理 NaN 与已删除刚体
RelaxHeldPairs                          // 放开"作者摆放时允许重叠"的杯子对
```

### 4.4 接触收集 `CollectRestingContacts(dt)`【代码】

- 宽相：`ProvablyApart`，边界余量 `max(slop, fuseGap)`，`slop = 0.0005`。
- 每对候选：`canFuse = a.CanUpgradeWith(b)`；**接触阈值 `threshold = canFuse ? max(slop, fuseGap) : slop`**；当 `FootprintClearance ≤ threshold` 时生成接触。
- 接触记录 `canFuse` 标志和"融合点"（两只杯足印中心的中点）。
- 只有**不可融合**的对才会触发撞击处理（`RoundedImpactNormal`、`NoteRailStrike`、`LightOnHeavyBounce` / `LandingBounce`、`CapLandingApproach`），且要求 `clearance ≤ 0`。
- 墙接触：`DepthBehindEdge − EdgeRim ≤ slop` 时生成，使用 `1/heft` 和 `table.wallGrip`。
- 另有 `CollectRestingBlockContacts`（1.3.8 新增的"障碍块"）。

→ 这就是"**Merge 范围比物理范围大**"的来源：可融合的两只杯在相距 `fuseGap`（v1.3.8 为 0.1，约为 T1 半径的 14%）时就判定接触并融合，而不可融合的对要真正贴上（≤0.0005）才算接触。

### 4.5 链式阻尼 `PropagateChain`【代码】（1.3.8 新增，`contact.chainDamping = true`）

- 对接触图做多遍传播，得到每个刚体的 `ChainHop`（它所在最长接触链的跳数）。
- `chainHopHeft = 1.4`、`chainFreeHops = 1`、`MaxChainExponent = 8`：`hop > freeHops` 的刚体**质量 × 1.4^min(hop − 1, 8)**，写入质量缓存（`+0x1d0`，标志 `+0x1d8`）。链最长的刚体最多重 1.4^8 ≈ 14.8 倍。
- 效果：堆得越高的杯子对下面的冲击越"钝"，整堆不容易被一次撞击弹飞。
- `ForgetSettledChains` 在链静止后清掉这些缓存。

### 4.6 速度求解 `SolveContactVelocities`【代码】

顺序冲量（sequential impulse）：
- 清空后用**上一步的累计冲量热启动**（warm start）。
- `velocityIterations = 10`【配置】：每轮对每个接触求法向冲量（带偏置，偏置被夹在 ±limit 内）和切向（摩擦）冲量（夹到 ≥ 0），有变化就 `ApplyContactImpulse`。
- 之后按接触类型做后处理：`DampenHeavyCarry`（重压轻）、`DampenLightRecoil` / `DampenLightTransfer` / `ApplyGraduatedLightRecoil`（轻撞重的反冲与传递，参数 `contact.graduatedMassResponse / lightHeavy*`，默认值在构造函数里）。

### 4.7 位置求解 `SolveContactPositions`【代码】

- `positionIterations = 10`：每轮对每个接触（两端都未被"持有"）调 `PairCapsule` 求间隙；若 `|d|² ≥ 1e-10` 且 `clearance < −0.0005`：`corr = min((−0.0005 − clearance) × positionBias(0.2), 0.2)`，按 `invB/(invA+invB)` 分配。
- 每个刚体再做 `PushOffEdges` / `PushOffBlocks`。
- 当最大穿透 ≥ −0.0015 时提前结束。

### 4.8 TOI 扫掠积分 `SweepIntegrate(dt)`【代码】

```
while dt > 1e-6 (最多 MaxSweepPasses=30 遍):
    CollectHits(dt)
    若无命中 → Advance(dt) 并返回
    t = hits[0].time; 若 t > 1e-6 先 Advance(t)
    ResolveHitsAt(t); dt -= t
```

`toiFloor = 0.0001`【配置】：命中时间下限，避免同一接触反复触发。高速飞行的杯子不会"穿过"别的杯子——这就是 44 单位/秒的发射速度下依然稳定的原因。

### 4.9 滑行衰减 `ApplySlideDecay(dt)`【代码】

对每个刚体：
- 基础衰减 `SlideDecayBaseOf(body)`（`slide.decayBase = 0.1398`【配置】，炸弹用 `BombFeel.SlideDecay`）；若 `RecoilSlideTime > 0`，按 `recoilSlideTime / contact.recoilSlideDuration` 的比例把衰减混向 `contact.recoilSlideDecayBase`，并把 `RecoilSlideTime -= dt`（被打滑的杯子更"滑"）。
- 飞行中（`InFlight`）：`v = FlightDecay^dt × Cap(v, FlightSpeedCap)`（`FlightDecay` 取 `ShooterSettings.flight.decayBase = 0.9`【配置】，几乎不衰减）。
- 滑行中：`v = decay^dt × Cap(v, slide.speedCap 50)`；若 `|v| < slide.restSpeed (0.0098)` → **速度清零**。
- 靠墙（`TableGeometry.MinClearance ≤ 0.02`）且速度低于 `table.dozeSpeed`（配置 0 → 实际不触发）时停住；碰到障碍块（`TouchingBlock`）另有处理；靠近角落（`NearAnyCorner`）时速度乘 `cornerCalm^dt`（配置 1 → 不衰减）。

衰减半衰期 = ln2 / ln(1/0.1398) ≈ **0.35 s**，所以杯子落地后很快停下，手感"重"。1.2.2 的 `grip` 为 0.03，1.3.8 提到 0.15，摩擦明显变大【配置】。

### 4.10 地板与缓动 `EaseTowardFloors`【代码】

桌面上可以有多个"地板层"（`floors` / `floorRules`，如复活时的 `RaiseFloor`、摇晃道具的 `AddFloorTier`）。对 `v.y < 0` 的杯子，按足印 x 查地板 y（`floorDict`）：
- `share = 1 − decay^dt`（`decay` 取 `DecayBaseOf`，与 `contact.recoilSlideDecayBase / recoilSlideDuration` 混合；`share` 下限 1e-6），`maxDrop = −v.y · dt / share`；
- `gap = BottomEdgeY − floorY`；若 `gap < maxDrop`：已在地板下（`gap ≤ 0`）→ 速度清零；否则 `v *= gap × (0.3 + 0.7·rand) / maxDrop`，即用随机缓动份额（`FloorEaseShareMin = 0.3`）把杯子"软着陆"到地板上。

### 4.11 轨道反弹 `RicochetOffTouchingRails`【代码】

对 `InFlight && RicochetsLeft > 0` 的刚体，逐条轨道边检查：速度指向边内（`法向·v < 0`）且 `DepthBehindEdge − EdgeRim ≤ toiFloor·|v| + 0.001` 且接触点在边的线段内（`OnEdgeSegment`）：
- `keep = RicochetKeepFor(v, edge)`（按入射角保留速度的比例，参数【推断】取自 `cm_shooter_config.ricochet`：`keepHeadOn 0.6` / `keepGlancing 0.9`，`minSpeed 6`，`farEdgeBounce 0.25`）
- `v = RicochetVelocity(...)`（反射），`RicochetsLeft −−`，发出轨道撞击事件（速度、法线、点、keep）。
- 随后 `TurnRailStrikesInward` 用 `table.railInwardBias`（夹到 0–1）把速度向桌内偏转，避免贴着墙滑。

发射时 `RicochetsLeft = ShooterSettings.MaxRicochets = 4`【配置】（仅当 `launch.flightKeep > 0` 时改为 1000 并标记为"滑行飞行"；`flightKeep` 未下发、默认 0）【代码】。

### 4.12 桌面夹紧 `ClampAllToTable(margin)`【代码】

对每个刚体调 `TableGeometry.PushInside(footCenter, rimRadius, edgeReach, farReach)`，位移超过 `max(margin², 常数)` 才更新位置并 `stateVersion++`；再做一次地板抬升。

### 4.13 常量表【代码】

| 常量 | 值 | 用途 |
|---|---|---|
| `MomentEpsilon` | 0.001 | |
| `MaxSweepPasses` | 30 | TOI 最大遍数 |
| `StationarySpeedSq` | 1e-8 | 判静止 |
| `PositionSlop` | 0.0005 | 位置求解容差 |
| `MaxPositionCorrection` | 0.2 | 单步最大位置修正 |
| `RestitutionThreshold` | 0.9756 | 反弹判定阈值 |
| `ReboundFloorMargin` | 0.05 | 反弹地板余量 |
| `FloorEaseShareMin` | 0.3 | 地板缓动比例 |
| `FullStepRateFps` | 30 | 全速步进帧率 |
| `MaxChainExponent` | 8 | 链式阻尼最大指数 |
| `ShotPathForecaster.MaxSegments/MaxRun/MaxWallRun` | 32 / 200 / 3 | 落点预测 |
| `BombAimForecaster.MaxMarchSteps/MaxBouncesPerStep` | 600 / 8 | 炸弹落点预测 |
| `LaunchDirector.DefaultSwitchScore` | 4000 | 队列权重切换分 |

---

## 5. 融合（Merge）

### 5.1 条件 `CanFuseWith` / `CanUpgradeWith`【代码】

两个刚体同时满足：
1. 都未 `Retired`、都不是 `IsBomb`、都不是 `NoFuse`；
2. **`Tier` 相同**；
3. **`Set` 相同**（套系，不同主题的杯子不互相融合）；
4. 两边 `FuseCooldown ≤ 0`（`fusion.cooldown = 0`【配置】）；
5. `FuseTouchingPairs` 额外要求 `CanUpgradeWith`（有下一档定义）且位置有限（`IsFinite`）。

### 5.2 判定时机

接触收集时标记 `canFuse`（§4.4），位置求解之后 `FuseTouchingPairs` 遍历这些接触并执行融合。

### 5.3 执行 `ExecuteFusion(a, b)`【代码】

1. 若这一对仍在"作者允许重叠"的持有集合里（`HoldAuthoredOverlaps`）→ 跳过。
2. 两只都 `Retired`，`aliveCount −= 2`，融合计数 `+1`。
3. `SpawnGlass`：位置 = 两只杯**位置的中点**（接触记录里的融合点是足印中点），速度 = **两只速度的平均 + fusion.mergeKick**（mergeKick 未下发、默认 0），档位 = `definition.upgrade`，`RicochetsLeft = 0`，不是炸弹；`SpawnGlass` 的第 6 个参数传入 `fusion.cooldown`（配置 0）【代码】，按语义应为新生杯子的 `FuseCooldown`（刚融合出的杯子在冷却内不能再融合）【推断】。
4. 发出融合事件（含 a/b 档位、结果档位、坐标），订阅者：`ScoreLedger.OnFusion`、`ComboDirector.OnFusion`、`ChallengeDirector.OnFusion`、`EndlessTierTracker.OnFusion`、`PlayerLevelService.OnFusion` 等。

---

## 6. 发射、瞄准与输入

### 6.1 发射器状态 `LaunchDirector`【代码】

- `Loaded`（当前杯）与 `UpNext`（下一杯）各有一个 `GlassTierDefinition` 与池索引；`HidesNext`（动态队列开启时隐藏下一杯）。
- `Armed`、`Aiming`、`BombArmed`、`PendingDecision`（动态队列的前瞻决策未完成时禁止投掷）。
- 开局 `ApplyLevelThrows(level)`：若关卡带 `throws` 列表（脚本化投掷），构造成 `OpeningThrowScript`；否则按 `queue.openingTiers [1,1,2,3]`【配置】由 `BuildOpeningScript` 生成开局脚本【推断：未逐行核对】。
- `TakeQueueEntry(i)`：有脚本则取脚本档位，否则 `RollIndex()` 抽取；然后 `Loaded = TakeQueueEntry(0)`，`UpNext = TakeQueueEntry(1)`。

### 6.2 按下与瞄准【代码】

- `OnPressBegan(x, y)`：`BoardFlip.Point` 做坐标翻转（镜像）→ `CanAim` 且在 `InsidePressArea` 内才进入瞄准；否则若 `CanAim == false` 记一次"投掷被阻挡"分析事件（`ThrowBlockWatch`）。进入瞄准后 `PointerTracker.HoldScreen`、`DynamicQueueDirector.SetAiming(true)`、可选 `SwipeGesture.Begin`。
- `MoveAim(x)`：`aimX = ClampAim(x, def)`，写 `+0x13c`；`LaunchPreviewView.SetPosition`；瞄准指示器放在 `y = originY + guideLift` 处。
- `AimBounds`：由桌面两条侧边在发射高度上的 x 插值得 `[minX, maxX]`，再减去杯子的 `rimRadius × bodyRadiusBoost` 与 `footShift`；若支持"体育球"发射位则再做一次归一化。`ClampAim` 把 x 夹在区间内（区间非法时取中点）。
- `NormalizedAim(x)` 把 aimX 映射到 [−1, 1]，用于 `EnergyMultiplier`/广告布局采样。

### 6.3 发射 `ThrowNow(aimX, y)`【代码】

门禁顺序（任一失败即取消瞄准并返回）：
1. `Armed`；2. `InputGate.AimingBlocked`；3. 教学/新手屏蔽位；4. `MatchFlow.State == Running`；5. 无 `PendingDecision`；6. `!OutOfMoves`（冒险模式步数用尽）；7. `PassesCoaching`；8. `!TicketService.BlocksThrow`（否则发"票券不足"信号）；9. 体力：`EnergyService.BlocksThrows(tier, mult)` → `EnergyMultiplier.NoteRefusedThrow`、`MarkRanDry`、发"体力不足"信号并返回。

通过后：
- 位置 `x = SpawnPosition(def)`，`y = originY`；方向 = `StraightAhead(aimX, y)`（指向远端消失点，基本竖直向上，略向中心倾）；速度 = 方向 × `SlideLaunchSpeed(def)`。
- `SlideLaunchSpeed`：炸弹且 `BombFeel.ThrowSpeed > 0` 用之（配置 `bombThrowSpeed 0` → 不用）；否则 `tiers.launchSpeed[tier−1]`（配置只有 `[41.72]`，即 **T1 = 41.72**）；再否则 `launch.speed` = **44.08**【配置】。即 T2 及以上都是 44.08，T1 稍慢。
- `SpawnGlass(x, y, vx, vy, heftScale 1, growth 0, tuning, def, isBomb, ricochets 4, …, fromLauncher = true)`。
- 非炸弹：`EnergyService.TrySpendThrows`、`EnergyMultiplier.NoteThrow`、`ButtonLayouts.NoteRelease`、`AudioDirector.Play(3)`；炸弹：发 `BombLaunched` 信号（`BoosterDirector.OnBombLaunched` 扣道具）。
- 发射后 `rearmDelay 0.2 s` 再装填下一杯【配置】。

（`Fire(dir)` 是同门禁的直接发射版本，供调试/脚本使用。）

### 6.4 滑动投掷（Swipe，默认关闭）【配置】【代码】

`cm_slide_mechanic_config.enabled = false`。开启时速度 = `SwipeTuning.Power(...)` × `SlideLaunchSpeed`，方向为滑动向量（`minPower 0.35`、`fullPowerSpeed 100`、`flickSpeed 40`、`flickDistance 0.5`）。

### 6.5 落点预测线 `ShotPathForecaster.Forecast`【代码】

对当前杯构造一个 `MakeProbe`，把速度夹到 `SpeedCapOf`，在"持有的棋盘"（`HoldBoard`，【推断】为 `sim.Fork()` 的副本）上循环调用 `GlassSimulation.SweepProbe` / `SweepStill`，每段记录 `{x, y}`，最多 32 段 / 200 单位行程 / 3 次撞墙，处理 `WouldRicochet`，最后取 `FootOf` 作为落点。`launch.landingPreviewEnabled = false`（落点幽灵关闭），瞄准线由这条预测驱动。

---

## 7. 队列与权重

### 7.1 权重 `CurrentWeights()`【代码】【配置】

- 混合套系（`MixedSets`）开启时用其规则（`tiers.drawnMixedPairs / ownArtFootprints` 相关）。
- 否则：`switchScore = Int("queue.weightSwitchScore", 4000)`；`ScoreLedger.Total < 4000` → `weightsLow [30,25,25,20]`，否则 `weightsHigh [20,25,25,30]`。
- 无尽模式：若 `EnergyMultiplier.StageWeights(highestRolledTier)` 非空则覆盖；冒险模式：若为限时关卡则用 `TimedLevelPlan` 的权重覆盖。
- 数组长度 = `highestRolledTier = 4`（即只有 T1–T4 会被抽出）。
- 关卡 JSON 里的 `pool.weights`（每关一组 1–5 档的权重，共 158 种组合）在反编译到的 `LaunchDirector` / `ChallengeDirector` 中**没有读取点**【代码】，只有 `throws` 被用到；【推断】它属于编辑期/可解性校验或旧机制遗留。

### 7.2 抽取 `TierRoller.Roll(weights, blockTriples)`【代码】

- `blockTriples = queue.blockTriples = true`【配置】：若上一次与上上次抽到同一档（`_last == _prevLast`）且正权重档位 ≥ 2，则**重抽直到不同**（防止三连同档）。
- `PickIndex`：按 `max(w,0)` 加权，`Random.NextDouble()`；全是 0 时退回最后一个正权重档。

### 7.3 体力倍率池 `ThrownPool(mult)` / `BoostedPool`【代码】

倍率 ≥ 2 时每个池档位经 `EnergyMultiplierRules.BoostedTier(tier, mult, TopTier)` = `max(tier, min(tier + Steps(mult), TopTier))`，`Steps` = 倍率在阶梯 `[2,4,8,16]` 中的序号（×2 → +1 档，×4 → +2 档…）。即**倍率期间抽到的杯子整体升档**，同时体力消耗 ×倍率（`Cost = Normalize(mult) × cost`）。

### 7.4 动态队列 `DynamicQueueDirector`（仅无尽）【代码】【配置】

`cm_dynamic_queue_config.arm = "record"`：无尽模式下启用（冒险模式为 `not_endless` 关闭；射击/气泡瞄准模式关闭）。启用后：
- `HidesNext` → **隐藏"下一杯"预览**（原因字符串 `"pool"`）。
- 每次装填时 `Begin`：取最多 8 个候选档位，`sim.Fork()` 复制棋盘，用后台任务按 `forecast.stepHz 30` 预演每个候选，结合 `zones`（按"当前分/纪录分"的比例区间 `until/target/share`，如 <0.1 → 目标 40、份额 0.8；0.7–0.8 → 目标 85、份额 0.2…）与 `NearPressure`、`Pricing` 选出一个档位【推断：选档目标函数细节未逐行核对】。
- `ticket` 子项（`perRunWithoutBest 0.05, max 0.9`）与 `firstRunRecord 100000` 用于"纪录"口径。

效果：无尽模式并不是纯随机队列，而是会**根据离纪录的远近调节给什么杯子**。

---

## 8. 计分与连击

### 8.1 积分 `ScoreLedger`【代码】【配置】

- `MergeScoreTable.PointsFor(tier)`：`tier < 2 → 0`，否则查 `score.tierScores = [0,0,2,4,8,…,32768]`，即 **`2^(tier−1)`**。
- `OnFusion`：`MergeTablePointsEnabled && !SuppressFusionPoints` 时把结果档位的分值加入 `Total`（`AddPoints`，`points ≥ 1`）。
- 冒险通关：`coinsPerWin 10`，看广告 ×2（`winCoinsAdMultiplier 2`）【配置】。
- 无尽结算：`coins.runEndEnabled = false`（不按分数折算金币），`perScoreDivisor 100` 留作开关用【配置】。
- 金币表 `coins.mergeTable [0×9, 5, 10, 15, 20, 25, 30, 35, 40]`【配置】：下标 9（T10）起才有值，【推断】按融合结果档位给金币（消费点未逐一核对）。

### 8.2 连击 `ComboDirector`【代码】【配置】

`cm_combo_config`（1.3.8）：`enabled true`、`enabledInAdventure false`（只无尽）、`comboCountsMerges true`、`comboMultiplierFrom 3`、`missesAllowed 0`、`resolveDelaySeconds 0.3`、`missResolveDelaySeconds 1.5`、`mergePointsUnit 1`、`clarityEnabled true`、`wordMergeThresholds [2,3,4,5]`、`wordTierThresholds [9,10,11,12]`。

流程：
- `OnLaunch`：建一个 `Move{IsThrow, ThrownTier, ResolveAt = now + 0.3, Handles}`。
- `OnFusion`：找到拥有者 `Move`（`FindOwner(a,b) ?? Newest ?? OpenPassive`），`Fusions++`、`MaxResultTier`、`TierFactorSum += Factor(tier)`（`tier<2 ? 1 : (tier−1)·tier`），`TablePoints += max(0, points)`；`comboCountsMerges` 时 `combo++`、`misses = 0`、`MergeCountedPoints = round(Multiplier(combo) × max(0, points))`（银行家舍入）。
- `ResolveOldest`：到期的投掷若 `Fusions < 1` → `misses++`；`misses > missesAllowed(0)` → **`combo = 0`**（一次没融合就断连击）。
- 奖励分：清晰模式 `mergePointsUnit × MergeCountedPoints`；非清晰模式 `mergePointsUnit × combo × TierFactorSum`。
- 文案档：`WordRank` 用 `wordMergeThresholds` / `wordTierThresholds`（连击 2/3/4/5 与结果档 9/10/11/12 各对应一档词）。

### 8.3 倍率 `ComboSettings.Multiplier(combo)`【代码】

```
c    = max(1, combo)
from = max(1, model.comboMultiplierFrom)        // 3
if c < from: return 1.0
ladder = model.comboMultiplierLadder            // 配置未下发 → null
return ladder != null && ladder.Length > 0
     ? max(ladder[min(c−1, ladder.Length−1)], c)
     : c
```

即默认 **倍率 = 连击数**（连击 3 → ×3，10 → ×10）；`ApplyClarityPreset` 把 `comboMultiplierFrom` 固定为"按融合计数时 3、否则 2"。

---

## 9. 冒险模式

### 9.1 关卡数据【配置】

`cm_levels_*.bin` = `{"L": base64(gzip(json))}`，共 **499 关**（`levelVersion "20260902"`）。每关：

```json
{ "index": 1, "moves": 70,
  "goals": [{"tier": 6, "count": 1}],
  "pool": {"exact": false, "weights": [{"tier": 1, "w": 0.6667}, {"tier": 2, "w": 0.3333}]},
  "glasses": [{"tier": 2, "x": 0.24, "y": -2.11}, ...] }
```

统计（`out/avd/levels_1.3.8/all_levels.json`）：
- `moves`：10–100，均值 32（30 步的关卡最多，205 关）。
- `goals`：1 个目标 278 关、2 个 207 关、3 个 14 关；`count` 恒为 1；目标档位只出现 **T5–T9**（T6 最多，394 次）。
- `glasses`（预生成杯子）：每关 2–14 个，均值 7.2；档位 T1–T11。
- 1.3.8 相比 1.2.2 有 36 关的 `goals` 不同，`moves` 不变。

### 9.2 关卡号与循环 `AdventureRules`【代码】【配置】

- `LevelIndexForSlot(slot)`：`slot ≤ 499 → max(slot,1)`；否则 `start = min(loopStartsAt 25, count)`，`period = count − start + 1 = 475`，返回 `25 + (slot − 500) % 475`。即打完 499 关后**从第 25 关开始循环**。
- `MovesFor(level)`：`moves < 1 → Int("adventure.defaultMoves", 30)`；否则 `TunableKeys.MovesOverrideFor(index) ?? level.moves`，再 `max(1, ·)`。
- `returnToMenuFromLevel 4`：从第 4 关起通关后回地图（之前直接进下一关）【配置】。

### 9.3 开局 `ChallengeDirector.Initialize`【代码】

1. 取 `AdventureLevelCarry.Take()` 的槽位（≥1），`LevelIndexForSlot` 查关卡；查不到 → 打日志并 `LaunchEndless()`。
2. `IsTimed = TimedLevelsSettings.TimedRunNow`（限时关卡，默认关闭）：是 → 步数 9999 并用 `TimedLevelPlan`；否 → `MovesFor(level)`。`MovesLeft = MovesTotal`。
3. 目标进度列表清零；订阅 `OnLaunch / OnFusion / OnUpgrade / OnMatchFailed / OnPlayOnUsed`。
4. 有存档（`AdventureAttemptSaver.Load`，仅"订单模式"`AdventureOrderThisRun`）则 `Resume`，否则 **`Prespawn`**：把 `glasses` 里**非目标档位**的杯子（`!IsGoalTier`）经 `ChallengeBoardMapper.ToTable` 映射到桌面坐标后 `SpawnGlass`，随后 `HoldAuthoredOverlaps()` 允许作者摆放的重叠。
5. 发 `ChallengeStarted{slot, version, movesLeft, goals, difficulty}`。

### 9.4 进行中【代码】

- `OnLaunch`：步数 −1，发 `MovesChanged`；若 `MovesLeft == 0` 且 `AllGoalsComplete` → `Victory()`，否则置"步数用尽"标志（+0x105）。步数已为 0 时不再扣。
- `OnFusion(payload)`：对每个 `goal.tier == resultTier` 且 `progress < count` 的目标 `progress++`，发 `GoalProgress`；全部完成 → `Victory()`。`OnUpgrade`（道具升级）走 `CountTierProduced` 同样计数。
- `Tick`：步数用尽、未完成、棋盘静止（`BoardAtRest`）→ 发 `OutOfMoves` 信号（弹窗）并停音乐；胜利后等棋盘静止再 `CompleteGrowth` 并冻结。
- `Victory`：`MatchFlow.CompleteRun` → 发奖（`coinsPerWin` 或订单金币，`RewardWallet` 按模式折成金币/体力/宝石）→ `ChallengeProgress.Advance()`（仅当前槽位）→ `PlayerLevelService.CompleteLevel` → 发 `ChallengeWon`。
- `Defeat` / `AbandonAttempt`：冻结棋盘、发失败/放弃信号。

### 9.5 步数用尽 / 空间不足的续命【配置】

| 场景 | 看广告 | 金币 |
|---|---|---|
| 步数用尽 | `videoMoves 10` | `coinsMoves 15`，`coinCost 900` |
| 空间不足 | `videoClearCount 3`（`videoClearZone 0`） | `coinsClearCount 3`，`coinCost 900`，`clearMaxTier 5` |
| 续命（PlayOn） | — | `playOnCoinCosts [900, 1900, 2900]`（按次数递增） |

---

## 10. 无尽模式与失败判定

### 10.1 失败线哨兵 `FailLineSentry`【代码】

每帧 `LateTick → Step(now)`（被 `Hold` 暂停时直接返回）：

1. 同步规则 `FailRule`：
   - `WholeItem = QA 覆盖 ?? failure.wholeItemPastLine`
   - `Count = QA 覆盖 ≥ 0 ? 它 : failure.failCount`，夹到 `[0, 99]`
   - `CarriesPastGlasses = wholeItemPastLine && Count > 0`
   - `EdgeY = wholeItem ? TopEdgeY : BottomEdgeY`
2. 地板抬高 → `_shieldUntil = now + spawnGrace (0.7)`（保护期）。
3. 警戒线 `alertLine = lineY + alertZone`。`TrackThrows` 记录每次投掷的入线时间，`ThrowLanded(n, now) = EnteredAt + 0.2 ≤ now`。
4. 对每个杯子（跳过 Retired / IsBomb）：
   - "带过线"模式（`!none && dropMode`，非飞行中、非发射器）：`EdgeY ≤ lineY` → 标记；若已过保护期 → `over = mark.Since + Count − _throws`，`over < 1` 时 `landed |= ThrowLanded(...)`。
   - 保护期内或飞行中：`bottom ≤ alertLine && speed² < alertSettleSpeed² (2²)` → 警报。
   - 其它：`bottom ≤ alertLine` → 警报；`wholeItem && EdgeY ≤ lineY` → `drops++`，`landed |= (none && dropMode)`。
5. `BreachCount = drops`，`ThrowsLeft = minOver`；最后
   `if (now < _shieldUntil || !landed) { CloseSaveWindow(); UpdateAlert(alerting, now) } else OnBreach(now)`。
6. `UpdateAlert`：危险持续 ≥ `alertOnDelay 0.4 s` → `_alertOn = true`，发 `DangerStateChanged`。
7. `OnBreach`：有存档窗口（`HasSaveWindow`）→ 打开 1.5 s 的"救援窗口"（`_saveWindowEndsAt = now + 1.5`）等待救援；否则 `_failed = true`，发 `MatchFailedSignal`。

### 10.2 ⚠ 内置默认值下不会失败【代码】【配置】【推断】

`cm_gameplay_config.failure` 默认 `wholeItemPastLine: false`、`failCount: 0`。代入 §10.1：`dropMode = false`、`none = true`，于是 `landed` 永远为 false，**`OnBreach` 永远不会触发**。因此线上真正生效的失败规则一定来自 **KiteSDK 远程配置**（把 `wholeItemPastLine` 设为 true / `failCount` 设为 ≥1）或 **QA 覆盖**（`FailRule.QaWholeItem / QaFailCount`）。这是本文唯一未能从包内确定的"活规则"。

【推断】最可能的线上规则：`wholeItemPastLine = true`（整只杯子越过失败线）且要求"该杯子所属的那次投掷已落地 0.2 s 以上"（`ThrowLanded`），配合 `spawnGrace 0.7 s` 的新生保护。

### 10.3 无尽模式的其它规则

- 队列权重切换分 4000（§7.1）；动态队列（§7.4）；体力（§13.1）。
- `EndlessTierTracker` 记录本局 `RunMaxTier / RunMerges / RunThrows / RunSeconds / BestTier`，`RunStats.TryRecordScore` 记录最高分（`gm.best`、`gm.bestRun`、`gm.endlessTopTier`）。
- 失败后：`EndOfRunDirector.OnMatchFailed`（见 §11）。

---

## 11. 复活、续命与结算

### 11.1 失败时的分流 `EndOfRunDirector.OnMatchFailed`【代码】

- 对局已结束（状态 3/4）或已有待处理的失败节拍 → 忽略。`InputGate.HoldAiming` 锁输入。
- 无尽模式且 `FailLineSentry` 没有救援窗口（`HasSaveWindow == false`）：先等 1.5 s 的失败节拍（发 `FailBeat` 类信号）再进入下面的分流；有救援窗口或处于冒险模式 → 直接进入分流。
- 分流：停音乐；`revive.enabled`（true）且 `revive.maxPerRun 3 > 本局已复活次数` → 可复活（冒险模式弹窗不倒计时，无尽倒计时 `revive.countdownSeconds 5`）；无尽且非"积分目标"时 `PlayOnGateOpens` → `MarkOffered`；发 `FailOffer{countdown, playOnCoinCost, reviveEnabled, rewardedVariant, clearCount(coin/video), belowTier(coin/video), label, mode, adsShown/needed/watched}`。
- 不可复活 → 直接 `FinalizeRun`：`MatchFlow.FinishRun`（Failed→Finished），冒险 → `ChallengeDirector.Defeat`；无尽 → 结算（§11.4）。

### 11.2 复活 `PerformRevive`【代码】

仅 `State == Failed`：`revivesUsed++`，`PlayOnTally` 记账，`SelectVictims`（见下）逐个 `RemoveGlass` 并发事件；然后 `FailLineSentry.Rearm()`、`MatchFlow.ResumeAfterRevive`、`InputGate.ReleaseAiming`；若"积分目标"模式开启则额外 `AddVelocityToAll(8·dir)`、`FailLineSentry.ShieldFor(0.75)`、抑制融合积分 0.75 s。

`SelectVictims`：规则来自 `PlayOnClearSettings.Current(rewarded)`（`cm_play_on_clear_config`：`maxGlasses 5, maxTier 3, belowTier 4`，默认 `enabled false`）：`count == 0` → `PlayOnClearPlanner.FrontToBack(lineY, bodies)`（**清掉所有底边 ≤ 失败线（+ 可选带）的杯子**）；否则按 `count / belowTier` 用 `PlayOnClearPlanner.Select` 挑选。

### 11.3 放弃 `GiveUpRun` / `DeclineRevive`【代码】

无尽且 Running 且未结算 → `MatchFlow.GiveUp` + `FinalizeRun`；拒绝复活 → 同 §11.1 的"不可复活"路径。

### 11.4 结算【代码】【配置】

无尽：`score = ScoreLedger.Total`；`coins.runEndEnabled` 为 false → 不折算金币；`RunStats.TryRecordScore(score, runNumber)`、`IsBestFromRun`、`PlayOnGateStore.RecordFirstRunScore`、`RunConditions.NoteRunEnded`；发 `RunEnded{score, coins, best, isBest}`。
复活费用：`coinCosts [900, 1900, 2900]`（第 1/2/3 次），`rewardedAdsNeeded 1`；`rewarded.doubleCoinsEnabled true`（结算翻倍广告）。

---

## 12. 道具

`BoosterType`：`0 Hammer 锤子`、`1 Shake 摇晃`、`2 Bomb 炸弹`、`3 Upgrade 升级`【代码】。

### 12.1 配置【配置】 `cm_booster_config`

| 项 | 值 |
|---|---|
| enabled / hammer / shake / bomb / upgrade | 全部 true |
| 价格 | 锤子 300、摇晃 300、炸弹 600、升级 600（金币买一次得 `coinBuyCount 2` 个） |
| 广告 | `rewardedEnabled true`，`rewardedCount 1`，`rewardedAdsNeeded [1,1,1,1]` |
| 解锁（冒险 / 无尽） | 锤子 3/3，摇晃 13/10，炸弹 20/15，升级 27/20（玩家等级） |
| 摇晃 | `shakeJoltStrength 2.5`，`shakeDurationSeconds 0.6`，`shakeHeftExponent 0.75` |
| 炸弹 | `bombFuseSeconds 1.5`，`bombBlastRadius 1.6`，`bombBlastForce 9`，`bombBlastSeconds 0`，`bombBoomLeadSeconds 0.5`，`bombThrowSpeed 0` |
| 升级 | `upgradeMaxTier 0`（不限制） |
| 其它 | `startingGrant 0`，`unlockFreeGrant 1`，`tutorialsEnabled true` |

### 12.2 使用 `BoosterDirector.TryUse(type)`【代码】

门禁：`MatchFlow.State == Running`、`IsEnabled(type)`、`IsUnlocked(type)`；再次点同一道具 → 取消选择；`inventory.Count(type) <= 0` → 返回。然后：
- **炸弹**：`launcher.ArmBomb()` 切换（再点一次 `DisarmBomb`）；**真正发射时**才扣道具（`OnBombLaunched`：`TryConsume(2)`，加入活动炸弹表，`fuse = bombFuseSeconds 1.5`）。
- **摇晃**：`TryConsume(1)` → `Shake()`。
- **锤子 / 升级**：`BeginPicking(type)` 进入"点选杯子"模式。

`IsEligible(type, body)`：杯子未 Retired、非炸弹、非 `NoFuse`、不在障碍占位集合中；升级还要求有下一档且（`UpgradeMaxTier < 1 || tier ≤ UpgradeMaxTier`）。

### 12.3 各道具效果【代码】

- **锤子** `UsePick → CompleteHammerStrike(handle)`：直接 `Retire` 该杯（`aliveCount−−`，`FlushRetired`），发移除事件。对障碍物（`BeginHammerOnObstacle` / `CompleteHammerOnObstacle`）则把 handle 交给障碍物服务（`BoosterDirector+0xd0`）处理【推断：扣除障碍耐久】。
- **升级** `TryUpgradeGlass(handle)`：发 `GlassAboutToUpgrade` → `sim.RemoveGlass` → 在原位生成下一档杯子（零速度，`RicochetsLeft 0`）→ 发 `Upgraded`，扣 1 个升级道具，震动 2。
- **摇晃** `Shake()`：
  1. `ApplyJitter(jolt 2.5, heftExponent 0.75, rng)`：每只杯子获得随机方向（均匀 2π）的速度，大小 `jolt / min(1, heft^0.75)` —— **越轻的杯子飞得越快**（T1 heft 0.53 → 0.53^0.75 ≈ 0.62 → 速度 ≈ 4.0），heft ≥ 1 的杯子就是 2.5。
  2. `reach = ShakeReachFloorY(...)`；`RaiseFloor(max(reach, alertLineY + 0.05))`、`AddFloorTier(max(reach, lineY + 0.05))`、`AddFloorTier(max(reach, LossLineY + 0.05))`、`HoldOverTheLineInPlace`：**把整堆杯子抬到警戒线以上**（暂时抬高地板），把压在失败线上的杯子"捞"回来。
  3. 之后 `AdvanceShakeFloor` 随时间把临时地板降回去。
- **炸弹**：`Tick(dt) → AdvanceFuses(dt)`：每只活动炸弹 `fuse −= dt`，`≤ 0` → `Detonate(x, y)`：
  - `radius = bombBlastRadius + fusion.pairGap`（≥0.1），`force = bombBlastForce 9`；
  - 统计 `WithinBlast`（足印中心距离 ≤ `bodyRadius + radius`）的受害者（非 Retired / 炸弹 / NoFuse）；通知障碍服务；移除炸弹本身；发 `Blasted`。
  - `CompleteBombBlast`：逐个 `RemoveGlass` 受害者，再对剩余杯子 `ApplyRadialImpulse(x, y, 2·radius, force)`：`dist ≤ 2r` 的杯子获得 `(1 − dist/(2r)) · force / heft` 的径向速度（越近越重，越重越慢）；`AudioDirector.Play(1)`。

---

## 13. 元系统（体力、联赛、进度、票券…）

> 1.3.8 内置配置里**开启**的：体力、联赛、连击、每日奖励、进度（升级/生命）、道具、广告。其余多为关闭的实验/活动功能。

### 13.1 体力 `cm_energy_config`（1.3.8 新开）【配置】

| 项 | 值 |
|---|---|
| enabled / 解锁 | true，`unlockAtRun 1` |
| 初始 / 上限 | 1000 / 1000 |
| 每次投掷消耗 | `energyPerThrow [0, 1, 1, …]`（索引 = 档位；T1 起每投 1 点） |
| 回复 | `regenSeconds 30`（每 30 秒 1 点） |
| 金币回满 | 1000 点，价格递增 `coinRefillCosts [100, 200, 400, 800, 1600]` |
| 广告回复 | 每次看广告 +250，`dailyCap 99999` |
| 倍率阶段 `boost` | ×2（第 3 天、3 局后）、×4（第 7 天）、×8（第 14 天）、×16（第 21 天）；`noRecordLastRun true`，`existingUsers true` |
| 不足时 | `outOfEnergyOfferEnabled true`，顺序 `starter_pack → christmas_offer`；`energyOffer` 内购 $2.99 给 2000 |

代码侧：`EnergyService.BlocksThrows(tier, mult)` 在 `ThrowNow` 门禁中；`EnergyMultiplierRules.BoostedTier / Cost` 见 §7.3。

### 13.2 联赛 `cm_league_config`（1.3.8 新开）【配置】

`enabled true`，无尽/冒险 20 级解锁，`seasonDays 3`，`membersPerLeague 100`，`scoreToTrophies 1`，`trophiesAdMultiplier 2`，5 个段位（bronze 起，晋级 30 名、安全 70 名，`baseScore 300000`），4 类机器人分数倍率 0.1–1.2。

### 13.3 进度与生命 `cm_progression_config`【配置】

- 玩家升级：`mergeLevelUpMerges [35]`（每 35 次融合升 1 级，循环），`levelUpCoins 10`（广告 ×2）；`scoreLevelUpEnabled false`。
- 冒险解锁：`adventureUnlockLevel 3`。
- 生命：`enabled true`，`max 5`，`restoreSeconds 1800`，`refillCount 5`，`refillCoinCost 900`，`refillAdAllowed true`。

### 13.4 其它（1.3.8 内置状态）【配置】

| 配置 | 状态 | 要点 |
|---|---|---|
| `cm_ticket_config` 票券 | **关** | 20 张上限、每局 1 张、20 分钟回 1 张、内购 $0.99/$1.99/$2.99 |
| `cm_timed_levels_config` 限时关卡 | **关** | 3 个任务槽、`difficultyCycle` easy/medium/medium/easy/hard、`loopFrom 31`、队列预设 fast `[10,20,35,35]` / normal `[20,25,30,25]` / classic `[30,25,25,20]` |
| `cm_score_target_config` 积分目标 | **关** | 关卡分 `[100,200,200,300,250,500]`，`loopStart 4` |
| `cm_endless_boxes_config` 无尽箱子 | **关** | 木箱宽 3.8、11 种布局循环、`crateBounce 0` |
| `cm_board_task_config` 桌面订单 | **关** | 订单 7 个、`orderCoins [2,3,4,5,6]` |
| `cm_underwater_minigame_config` 水下小游戏 | **关** | 活动事件 `underwater_1`，7 天 |
| `cm_watch_win_config` 看广告赢 | **关** | 3 步奖励 100/200/… |
| `cm_play_on_clear_config` 续命清桌 | **关** | `maxGlasses 5, maxTier 3, belowTier 4` |
| `cm_play_on_gate_config` | **关** | 规则表为空 |
| `cm_fail_confirm_config` 失败确认 | **关** | 各模式 `holdToSeeBoard true` |
| `cm_slide_mechanic_config` 滑动投掷 | **关** | 见 §6.4 |
| `cm_shooter_config` 射击模式 | **关** | 两模式都不开 |
| `cm_tutorial_config` 教学 | **关** | `hintMaxLevel 1` |
| `cm_daily_rewards_config` 每日奖励 | 开 | 3 级解锁，7 天循环，广告 ×2 |
| `cm_ads_config` / `cm_economy_config.interstitial` | 开 | 插屏冷却 120 s，10 级解锁 |
| `cm_main_config` | — | `force_version 1.0.0`、`max_version 1.0.0` |

---

## 14. 保护与配置下发

### 14.1 两层保护（v1.3.8）【代码】

1. **原生层 "JMM1"**：`assets/bin/Data/Managed/Metadata/shared.dat` = `"JMM1" + 12 字节 nonce + ChaCha8 密文`，密钥由 `libil2cpp.so` 内两张表按固定公式异或生成（表 VA `0x1fa2b3b` / `0x1fa2b7b`）。解开后才是标准 `global-metadata.dat`（v31）。
2. **托管层 `GlassMerge.Security.GuardBox` "JMX1"**：所有 `cm_*.bin` = `"JMX1" + nonce(12) + ChaCha20 密文 + HMAC-SHA256(16)`；`encKey = HMACSHA256(master, "jm/enc/kitelocal")`，`macKey = …("jm/mac/kitelocal")`，`master` 由原生函数 `0x38cd814` 用同样的表公式生成。79/79 个配置文件已解密并校验。

（1.2.2 没有这两层，metadata 与配置都是明文。）

### 14.2 运行时覆盖

- `KiteSDK` 在启动后拉取远程 JSON 覆盖同名 `cm_*`；`cm_kite_pull_config.enabled true, samplePercent 100`。
- QA 覆盖入口：`FailRule.QaWholeItem / QaFailCount`、`TunableKeys.MovesOverrideFor`、`EnergyMultiplierRules` 等。
- 本地存档键（PlayerPrefs）：`gm.best`, `gm.bestRun`, `gm.runs`, `gm.topTier`, `gm.endlessTopTier`, `gm.coinsEarned`, `gm.tier`, `gm.unlockedCocktails`, `gm.challengeSlot`, `gm.endlessRun`, `gm.openingThrows`, `gm.booster.*`。

---

## 15. v1.2.2 → v1.3.8 差异

### 15.1 物理/手感【配置】

| 键 | 1.2.2 | 1.3.8 | 影响 |
|---|---|---|---|
| `contact.grip` | 0.03 | **0.15** | 摩擦 ×5，杯子更"涩" |
| `fusion.fuseGap` | 0 | **0.1** | 可融合对在相距 0.1 时即融合（Merge 范围 > 物理范围） |
| `contact.chainDamping` 及三个参数 | 无 | **新增，开启** | 链式阻尼（§4.5） |
| `launch.guideHeight` | 10.68 | 删除（改为 `guideLift 5.5` + `guideWidthScale`） | 瞄准线 |
| `launch.landingPreviewEnabled` | — | false | 落点幽灵关闭 |
| `failure.wholeItemPastLine / failCount` | 无 | 新增（false / 0） | 失败规则参数化 |
| `tiers.ownArtFootprints / drawnMixedPairs` | 无 | true | 使用美术量出的足印、混合套系 |
| `GlassSimulation` 核心常量 | 相同 | 相同 | — |

### 15.2 新系统【代码】【配置】

1.3.8 新增：障碍块 `Blocks`、`GlassSimulation.Fork()`（用于落点预测与动态队列的棋盘复制）、静止跳步（休眠）、`PlayOnScenarioRules`、限时关卡 `TimedLevels`、动态队列 `DynamicQueueDirector`、无尽箱子 `EndlessBox`、滑动投掷、水下小游戏、桌面订单、看广告赢、失败确认；并**首次开启**体力（`cm_energy_config`）、联赛（`cm_league_config`）、连击（`cm_combo_config`）。

### 15.3 经济与数值【配置】

| 键 | 1.2.2 | 1.3.8 |
|---|---|---|
| `coins.starterBalance` | 200 | **1000** |
| `adventure.returnToMenuFromLevel` | 5 | 4 |
| `combo.enabled` | false | **true** |
| `combo.missesAllowed` | 1 | **0** |
| `combo.comboMultiplierFrom` | 2 | **3** |
| `combo.comboCountsMerges` | false | true |
| `combo.comboTextMinCombo` | 2 | 3 |
| `revive.failPopupVariant` | 3 | 4 |
| `revive.rewardedAds` | 无 | 新增（总开关 false，各模式 true） |
| 道具解锁（冒险锤子） | 1 | 3 |
| 关卡 | — | 36 关 `goals` 变化 |

### 15.4 保护与引擎

- Unity 6000.0.62f1 → 6000.0.85f2；metadata 仍为 v31；1.3.8 加了 JMM1 + JMX1 两层保护（§14.1）；minSdk 32。

---

## 16. 对早期推断的更正

在只有 1.2.2 元数据（没有原生代码）阶段做过一些推断，读 v1.3.8 代码后更正如下：

| 早期推断 | 实际（v1.3.8 代码） |
|---|---|
| `ApplyMagnetism` 是主流水线的一步 | 只在 `solver.legacy = true` 分支里；主分支用 `ApplyPull`（`pullStrength = 0` → 等效关闭） |
| `LevelIndexForSlot` 的循环从第 1 关开始 | 从 `loopStartsAt = 25` 开始：`25 + (slot − 500) % 475` |
| `queue.blockTriples` = "禁止三档以上" | 是"防止连续三次抽到同一档"（上两次相同则重抽） |
| Merge 范围 = 物理范围 | 可融合对的接触阈值是 `max(0.0005, fuseGap)`，1.3.8 比 1.2.2 大 0.1 |
| 失败 = 杯子底边越线 | 规则参数化（`wholeItemPastLine` / `failCount` / QA），且内置默认值下根本不会失败（§10.2） |
| 连击倍率来自 `comboMultiplierLadder` | 配置无该字段，倍率 = 连击数本身（≥3 时） |
| 发射反弹次数由 `guideLift` 决定 | 由 `launch.flightKeep`（默认 0）决定：为 0 时用 `ShooterSettings.ricochet.max = 4` |
| `GameTuning` 各区字段偏移按 4 字节递增 | `Vector2` 占 8 字节、`bool` 占 1 字节；本文附录的偏移已按 metadata 字段顺序修正 |

---

## 17. 附录：常量、字段偏移、产物索引

### 17.1 `GameTuning` 各区字段偏移【代码】

`GameTuning` 对象内各区（引用）的位置：`launch +0x18 | slide +0x20 | contact +0x28 | fusion +0x30 | table +0x38 | failure +0x40 | rendering +0x48 | performance +0x50 | economy +0x58 | solver +0x60 | tiers +0x68 | effects +0x70`（由 `GameTuning` 构造函数里 `wbarrier_set_field` 的目标确认）。各区内部（对象头 0x10 之后；`Vector2` 占 8 字节、`bool` 占 1 字节）：

```
LaunchSection   originY 10 | speed 14 | rearmDelay 18 | previewDelay 1c | highestRolledTier 20 | guideLift 24 | guideHeight 28 | guideWidthScale 2c | flightKeep 30
SlideSection    decayBase 10 | restSpeed 14 | speedCap 18 | growthRate 1c
ContactSection  bounciness 10 | graduatedMassResponse 14 | lightHeavyBounce 18 | lightHeavyMassRatio 1c | lightHeavyRecoilRetention 20 | lightHeavyTransferRetention 24 | lightHeavyTransferFullRatio 28 | recoilSlideDecayBase 2c | recoilSlideDuration 30 | heavyLightMomentumRetention 34 | heavyLightMassRatio 38 | grip 3c | toiFloor 40 | softenStartSpeed 44 | softenEndSpeed 48 | clashSoundSpeed 4c | chainDamping 50(bool) | chainHopHeft 54 | chainFreeHops 58 | chainSettleSpeed 5c | reboundFloor 60 | juiceDamping 64 | massMinRatio 68 | massMinSpeed 6c | massRatioRange 70 | massKeepStart 74 | massKeepEnd 78 | speedMin 7c | speedRange 80 | speedKeepStart 84 | speedKeepEnd 88 | fastBounceSpeed 8c | fastBounceKeep 90 | roundImpactNormal 94(bool)
FusionSection   fuseGap 10 | pullRange 14 | pullStrength 18 | cooldown 1c | bodyRadiusBoost 20 | rimRadiusBoost 24 | footDepthBoost 28 | pairGap 2c | packAllowanceBehind 30 | bombFootprintScale 34 | mergeKick 38
TableSection    farLeft 10 | farRight 18 | nearRight 20 | nearLeft 28 | wallBounce 30 | wallGrip 34 | cornerCalm 38 | cornerReach 3c | dozeSpeed 40 | farEdgeDepthScale 44 | railInwardBias 48 | juiceWalls 4c(bool) | mirrored 4d(bool) | layoutScale 50 | layoutOffset 54
FailureSection  lineY 10 | lineDrop 14 | alertZone 18 | alertSettleSpeed 1c | alertOnDelay 20 | spawnGrace 24 | enabled 28(bool) | failDelayInputBlockEnabled 29(bool) | wholeItemPastLine 2a(bool) | failCount 2c
SolverSection   legacy 10(bool) | velocityIterations 14 | positionIterations 18 | positionBias 1c
TiersSection    heft 10 | launchSpeed 14 | slideDecayBase 18 | size 1c | packDepthScale 20 | ownArtFootprints 24 | drawnMixedPairs 28 | collisionRadius 2c | wallRadius 30 | footLift 34 | runSize 38
EconomySection  starterCoins 10 (默认 200)
```

构造函数里的内置默认值【代码】：`rearmDelay 0.15`、`highestRolledTier 4`、`guideWidthScale 1.0`、`bounciness 0.03`、`clashSoundSpeed 2`、`chainHopHeft 1.0`、`chainSettleSpeed 0.5`、`speedKeepStart 0.7`、`speedKeepEnd 0.65`、`footDepthBoost 1.5`、`bombFootprintScale 1.0`、`positionBias 0.2`、`velocity/positionIterations 10`、`starterCoins 200`、`simHz 60`、`viewPoolSize 12`、`fusionTweenTime 0.2`。配置里没写的键（`flightKeep`、`mergeKick`、`packAllowanceBehind`、`railInwardBias`、`previewDelay`、`lightHeavy*` 等）取这些默认值。

### 17.2 `GlassSimulation` 字段偏移【代码】

`tuning 0x30 | bodies 0x38 | handle→index 0x40 | floors 0x48 | floorDict 0x50 | floorRules 0x58 | hits 0x60 | contacts 0x68 | restPairs 0x70 | chainBuffer 0x78 | heldPairs 0x80 | aliveCount 0x90 | spawnedDelegate 0x98 | 事件委托 0xa0 / 0xb8 / 0xc0（融合、接触事件）| tableGeometry 0xc8 | frozen 0xd4 | counters 0xd8 | pastLine 0xec | restingStepsSkipped 0x100 | restCandidate 0x104 | restedSteps 0x108 | lastStepDt 0x10c | stateVersion 0x110 | blocks 0x168/0x170 | 宽相缓存 0x1a0–0x1e8 | heftCache 0x1d0/0x1d8 | railStrikes 0x1e0`

### 17.3 `.rodata` 浮点常量（VA → 值）【代码】

`0x170a508 0.0005 | 0x170a1b0 −0.0005 | 0x170a6b4 0.2 | 0x170a6fc −0.0015 | 0x170ae78 1e−10 | 0x170a780 0.01 | 0x170a7a0 0.999 | 0x170ac04 1e−6 | 0x170ab84 0.02 | 0x170a0fc 1e−8 | 0x170ad4c 1e−5 | 0x170a6b8 0.95 | 0x170a6b0 0.5001 | 0x170a1b4 0.47 | 0x170a784 0.05 (ReboundFloorMargin) | 0x1713b48 π | 0x170ac88 1e−4 | 0x170aa9c 0.1 | 0x170acdc 0.7 | 0x170ab14 0.3 | 0x170adb4 0.001 | 0x170ab18 −0.1`

### 17.4 产物索引（`/Users/yangyuzhe/Github/Reverse/Juice/_work/`）

| 路径 | 内容 |
|---|---|
| `out/avd/splits_1.3.8/libil2cpp.so` | v1.3.8 原生库 |
| `out/avd/meta_1.3.8/global-metadata.dat` | 解密后的 metadata；`rvas_GlassMerge.json` 方法→地址；`labels_all.tsv` 全部标签 |
| `out/avd/ghidra_out/*.c` | 1466 个反编译函数（文件名 = `地址_类_方法.c`） |
| `out/avd/unity_1.3.8/textassets_open/cm_*.bin` | 79 个解密后的配置 JSON |
| `out/avd/levels_1.3.8/all_levels.json` | 499 关解码数据 |
| `out/avd/unity_1.3.8/config/tier_table.json` | 17 条档位定义解析结果 |
| `out/avd/unity_1.3.8/config/pair_contact.json` | 17×17 接触表 |
| `out/avd/config_diff_1.2.2_vs_1.3.8.md` | 两版配置差异 |
| `out/dump_GlassMerge.Runtime.dll.txt`、`out/levels/all_levels.json`、`out/config/GameTuning.json`、`out/tier_definitions.json` | v1.2.2 的 dump / 关卡 / 调参 / 档位 |
| `scripts/` | `disasm.py`、`bl_xref.py`、`usage_slots.py`、`jmx_open.py`、`decode_levels.py`、`show_c.py`、`rodata_f.py`、`fieldref_data.py`、`parse_tiers.py`、`dump_mb.py`、`ctor_floats.py`、`ghidra/run_decompile.sh` 等 |

---

*本文档由逆向分析生成；数值以 v1.3.8 包内默认值为准，线上以 KiteSDK 实际下发为准。*
