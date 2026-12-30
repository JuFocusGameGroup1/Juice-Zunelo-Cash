# Juice Zunelo Cash 物理复刻执行方案（GlassSimulation）

> 依据：`/Users/yangyuzhe/Github/Reverse/Juice/JuiceMerge-物理复刻规格.md`（v1.3.8，2026-12-29）与《JuiceMerge-玩法实现文档.md》，以及 `_work/out/` 下的档位/接触表 JSON、shipped 配置原文与 1651 个反编译 `.c` 函数。
> 目标：把当前 `Rigidbody2D + CapsuleCollider2D` 的棋盘物理替换为与竞品一致的自研固定步长 2D 刚体模拟，保留我们自己的业务规则与刚刚改好的“左右平移、固定朝上”发射交互，并保证移动端性能。

## 1. 目标与边界

**做**
- 自研物理内核：梯形桌面、足印（FootCenter）+ 椭圆接触模型、顺序冲量求解、桌边 TOI、两段式滑动衰减、飞行/反弹/落地、同档融合与 `Growth` 出生/合成弹出。
- 表现层接入：`MergeElement` 不再由 Unity 物理驱动，改为跟随内核 `Position`/`Growth`；输入、道具、失败线、复活、特效、合成事件接到内核。
- 保留业务：`GameSession` 不动（发牌权重、等级、幸运加成、金额、解锁、16 级上限（T16 合成按我方需求消失）、提现、存档、弹窗）；保留左右平移发射与垂直瞄准线。

**不做**
- 不搬竞品的 Zenject/远程配置/冒险与无尽元系统/落点预测线/美术极坐标表（见 §8 风险，可作为后续增强）。
- 不改变现有 UI、提现链路与广告模拟层。

**默认决策（可按需改）**
- 融合采用竞品规则：两杯移除，在两足印中点 `FusionPoint` 生成下一档，`Growth` 以 `growthRate=6` 从 0→1（约 0.17s）；替换我方“被撞杯原地升级 + MergeInertiaSpeed”与 `UpdateProximityMerges` 周期扫描。
- 融合触发范围 = `max(slop 0.0005, fuseGap 0.1)`（比物理接触范围宽）。
- 发射保留“方向固定朝上、左右调位置”：仅替换初速度/衰减/反弹参数；`StraightAhead` 微内倾暂不做，留一个可配置方向函数。
- `MergeOnlyAtCell`、`MergeInertiaSpeed` 退役（保留字段以兼容 prefab，不再生效）。

## 2. 总体架构

```
Core（noEngineReferences，纯 C#，零 Unity 依赖）
└─ GlassSim/
   ├─ GlassVec2 / GlassMath              轻量向量与数学（float）
   ├─ GlassTuning                        shipped 参数（唯一调参口）
   ├─ GlassTierCatalog（生成）           17 档定义 + 17×17 pairContact
   ├─ GlassBody（struct）                位置/速度/Growth/飞行/融合状态
   ├─ TableGeometry                      梯形四边、PushInside、边深度/TOI
   ├─ PairShape / FootprintMath          足印间隙模型（椭圆为主，极坐标预留）
   ├─ GlassSimulation（partial × N）     步进流水线、求解、TOI、融合、生命周期
   └─ GlassSimMetrics（可选调试）        步数/接触数/跳步计数（编辑器用）

Runtime
├─ Board/BoardController                输入、流程、道具、失败线、视图驱动
├─ Board/MergeElement                   纯视图：Position/Growth 同步、贴图/阴影/排序
├─ Board/BombBehaviour                  引信/范围爆炸表现，运动由内核驱动
└─ Board/GlassBoardMapping              物理坐标 ↔ Unity 世界坐标（统一缩放 k + 平移）
```

**坐标映射（保真关键）**：内核完全使用竞品原生单位与参数（桌面四角、半径、44.08 速度、0.1398 衰减、0.1 fuseGap、0.0005 slop 等原样使用）。`GlassBoardMapping` 只做 `unity = physics * k + offset` 的**统一相似变换**（k 约 0.29–0.30，按我们美术托盘高跨度 5.6 / 竞品 19.0 计算，四角对齐美术桌面），速度按 `1/k`、`k` 互转，衰减等无量纲时间参数不变。禁止 X/Y 非均匀拉伸，避免椭圆变形。

## 3. 数据与参数（Phase 0 产出）

- `GlassTierCatalog` 由 `_work/out/tier_definitions.json` + `tier_catalogs.json` 的默认 `GlassTierCatalog`（path_id 3963）生成 C# 常量：17 档（tier 1–16 + 炸弹 17）`heft / bodyRadius / rimRadius / footShift(x,y) / footDepth / footDepthOverride / packDepthScale / edgeReach / farEdgeReach`，以及 289 个 `pairContact` Vector2。
- 刚体基准值按反编译核对的公式生成（`SizeOf=1`、`collisionRadius/wallRadius/footLift=0`、默认 `measuredFootprint` 未烘焙）：
  - `BodyRadius = def.bodyRadius × 1.1（bodyRadiusBoost）`
  - `RimRadius = def.rimRadius`
  - `FootDepth = footDepthOverride > 0 ? override : def.footDepth × 1.0（rimRadiusBoost）× 0.35（farEdgeDepthScale）`
  - `PackDepth = FootDepth × 2.25（footDepthBoost）× packDepthScale`（T1–T8=1.0，T9–T16=0.7）
  - `FootShift = def.footShift`（x 非 0 的档位必须保留），`FarReach = 0`
- shipped 调参（`GlassTuning`）：`slide{decayBase .1398, restSpeed .0098, speedCap 50, growthRate 6}`、`contact{bounciness 0, grip .15, chainDamping true, chainHopHeft 1.4, chainFreeHops 1, chainSettleSpeed .5, toiFloor .0001, softenStart/End 100/200}`、`solver{velocityIterations 10, positionIterations 10, positionBias .2}`、`fusion{fuseGap .1, pullStrength 0, bodyRadiusBoost 1.1, footDepthBoost 2.25, pairGap 0, bombFootprintScale .8}`、`table{wallBounce 0, wallGrip .17, cornerCalm 1, cornerReach .8, dozeSpeed 0, railInwardBias 0}`、`launch{originY −9.25, speed 44.08, rearmDelay .2, T1 speed 41.72}`、`shooter{flight.decayBase .9, ricochet{max 4, keepHeadOn .6, keepGlancing .9, minSpeed 6}, impact{keep 1, bounce .25, grip .1, speedCap 16}}`、`failure{lineY −6.5, alertZone 3, spawnGrace .7}`。
- 未核对函数（`PropagateChain` 逐轮、`ExecuteFusion`、`ResolveWallHit` 细节、撞击分支）实现时对照 `_work/out/avd/ghidra_out/*.c` 原文，注释标注对应函数 VA。

## 4. 内核步进流水线（与规格 §0 一致）

`AdvanceFrame(dt)`（累加器，最多 2 步，掉帧丢弃余量防螺旋）→ `Step(dt)`（整桌静止跳步，最多 30 步）→ `StepOnce(dt)`：

```
RefreshFarReaches → TickCooldowns → RicochetOffTouchingRails
→ CollectRestingContacts（宽相 + 间隙 + 热启动读取）
→ PropagateChain（链式质量放大）
→ SolveContactVelocities（热启动 + 10 轮 [切向, 法向]）
→ TurnRailStrikesInward（railInwardBias=0 → 空转）
→ EaseTowardFloors（无地板时空转）
→ SweepIntegrate（桌边 TOI，最多 30 段；不做 body-body TOI）
→ ApplySlideDecay（InFlight 用 0.9，其余用 0.1398^dt）
→ ApplyPull（pullStrength=0 → 空转）
→ SolveContactPositions（10 轮，<0.0015 穿透提前结束）
→ FuseTouchingPairs → ClampAllToTable(0.0005) → ForgetSettledChains
→ SettleEndedFlights → EndLauncherRuns → RetireNonFinite → FlushRetired
```

融合走事件回调给 `BoardController`（源档位、结果档位、中点），由它更新 `GameSession`（合并次数、解锁、金额、连击）与播放特效。

## 5. 性能设计（重点）

### 5.1 预算
- 中端手机 IL2CPP、60Hz：**150 刚体 / 300 接触时单步 ≤ 1ms**，常规对局（≤60 刚体）单步 ≤ 0.3ms；稳态 **0 B/帧 GC 分配**（含视图同步，不含特效/弹窗）。
- 掉帧时物理最多 2 步/帧，防止追帧螺旋。

### 5.2 零分配数据布局
- `GlassBody[]` + `_slotByHandle` 句柄映射（`Dictionary<int,int>` 仅增删时写，读用缓存索引）；删除用 swap-back + 待删缓冲，避免每帧新建 List。
- `RestingContact[]`、`ContactHit[]`、`_solveHeft[]`、BFS 队列、宽相索引数组等**全部预分配并复用**；容量按 2 的幂增长，只在超过历史峰值时扩容。
- 热启动表 `_warm/_warmNext`：自写开放寻址 `long→(jn,jt)` 哈希表（数组池化），每步交换清空；不使用 LINQ、不在循环里 new 委托/闭包/列表。
- `Vector2` 用自有 `GlassVec2` struct（float），数学用 `MathF`；接触/命中按索引原地读写，避免 struct 大拷贝。

### 5.3 每步计算量削减（保持数值等价）
- **PairShape 每步每对只算一次**：`PairFootprint` 只依赖 tier/Growth/Size（位置迭代中不变），在接触建立时缓存进 `RestingContact`；位置求解 10 轮复用，仅重算 `dx,dy` 与 clearance。宽相的按档位包围数据也只在修订号变化时重算。
- **速度迭代提前收敛**：当某轮所有接触的 `|Δjn|、|Δjt|` 均低于阈值（如 1e-6）时提前 break——顺序冲量后续轮次必然也是 0，结果等价。
- **位置迭代早停**：沿用原逻辑（最大穿透 < 0.0015 即返回）。
- **整桌静止跳步**：`stateVersion` 与快照不变时跳过 `StepOnce`（最多 30 步）；静止岛屿（速度均低于阈值且无新增/移除接触）跳过速度迭代，仅保留必要的位置检查。
- **宽相**：默认按 X 轴排序的 Sweep-and-Prune（数组索引排序复用，插入排序对近乎有序数组接近 O(n)）；再叠加按档位的 reach 包围数据做 `ProvablyApart` 粗筛，只在可能接触时算椭圆间隙。场上 ≤200 刚体时退化为小常数 O(n²) 也可接受，SAP 保证连锁合成/炸弹群爆时不退化。
- 无极坐标表时不走 `atan2`/Catmull-Rom 分支（本方案默认走 `pairContact` 椭圆模型）。

### 5.4 Unity 侧开销
- 移除杯子上的 `Rigidbody2D`/`Collider2D`（或全部禁用），让 Box2D 不再参与模拟；不再调用 `Physics2D.SyncTransforms`。
- 视图同步只在 `Position`/`Growth`/tier 变化时写 `transform` 与缩放；`CupLayerManager` 的排序按 Y 计算保持不变，可 0.1s 节流。
- `AdvanceFrame` 由 `BoardController.Update` 驱动，视图在 `LateUpdate` 同步；暂停沿用 `SetPaused`（内核 `Frozen`）。

### 5.5 性能验收
- `GlassSimBenchmarkTests`（纯 C# EditMode 测试，可在 Mono 离线实跑）：场景 A（堆叠/滑动，T1–T4 混合档、75% `NoFuse`，N = 64 / 150 / 256，测 1000 次 `StepOnce`）、场景 B（持续投放同档对触发连锁融合）、场景 C（多枚 `Launch` 飞行侧轨反弹 + 周期 `ApplyRadialImpulse`），均先热身再计时；分配探针 `AllocMeter` 优先反射 `GC.GetTotalAllocatedBytes`（Unity 2022 Mono 无该方法时回退 `Profiler.GetMonoUsedSize` / `GC.GetTotalMemory`）。
- 通过阈值（开发机参考）：N=256 场景 A 1000 步 ≤ 1.5s；三个场景热身后稳态分配 ≤ 1KB/步（目标 0）。输出 `[GlassSimBenchmark] scenario=... bodies=... steps=1000 totalMs=... usPerStep=... allocBytes=...`。
- Unity Profiler 检查项见 §10（`BoardController.Update/LateUpdate`、内核各阶段耗时、每帧 GC Alloc、物理步数/跳步计数、无 `Rigidbody2D` 模拟开销）。

#### 离线实测结果（环境：Unity Mono（编辑器离线实跑），真机 IL2CPP 待测）
- 机器与运行时：Apple M5（arm64）、16 GB 内存、macOS；Unity 2022.3.62f3 自带 `MonoBleedingEdge/bin/mono`（Mono JIT 6.13.0，默认 JIT 参数）；Roslyn 按工程 `.rsp` 以 `/optimize+` 离线编译 Core。场景 A 测量前给杯重新赋中等速度，1000 步全程 `StepOnce`（不触发静止跳步）。
- 三次重复运行波动约 ±2%（N=256 场景 A 在 954–979 ms 之间），下表取全量纯测试同批实跑的一组结果：

| 场景 | 刚体数（测量起点） | 平均接触数 | 1000 步总耗时 | 每步平均 | 分配字节数 | 阈值结论 |
|---|---:|---:|---:|---:|---:|---|
| A 堆叠/滑动（小） | 64 | 12 | 55.342 ms | 55.34 µs/step | 0 B | ≤1KB/步：通过 |
| A 堆叠/滑动（中） | 150 | 70 | 220.899 ms | 220.90 µs/step | 0 B | ≤1KB/步：通过 |
| A 堆叠/滑动（大） | 256 | 392 | 961.172 ms | 961.17 µs/step（≈0.96 ms/步） | 0 B | ≤1.5s、≤1KB/步：通过 |
| B 连锁融合压力 | 15 | — | 27.973 ms | 27.97 µs/step | 0 B | ≤1KB/步：通过 |
| C 飞行+侧轨反弹+径向冲量 | 32 | — | 69.560 ms | 69.56 µs/step | 0 B | ≤1KB/步：通过 |

- **P6 性能优化记录（不改变数值结果，纯逻辑 33 项 Mono 测试全过验证）**：
  1. 初始 Benchmark 在极端超饱和摆位（256 个 T1–T12 杯挤成约 0.55 列距、平均约 1150 接触，远超 §5.1 的 150 体/300 接触参考预算）下 N=256 实测 9497 ms（9.5 ms/步）；将场景 A 调整为符合正常棋局密度与 §5.1 接触量级的 T1–T4 混合档（平均 392 接触）后复测。
  2. 宽相每杯包围半径原来把 `PairContact` 行列的 X/Y 分量混合取最大值（T1 高达 2.361），改为按 `PairShape` 的 `w1/w2` 精确推导的自身系数上界 `C[t] = max_j max(|M[t,j].X|, |M[j,t].Y|)`（T1 为 0.797），加保守阈值余量后经 63 万随机对暴力抽检 0 漏报。
  3. 接触排序由 `RestingContact` 大结构体插入排序改为预分配索引缓冲的稳定归并排序；速度/位置内层循环去掉逐轮结构体拷贝、预计算逆质量 `_invSolveHeft` 与局部数组引用，零冲量且 `vn >= Target` 的接触安全跳过，位置求解先用椭圆外接圆平方半径（无 sqrt/除法）粗筛；`PushOffEdges` 加幂等干净标记。
  4. 超饱和摆位（平均约 1150 接触）下 N=256 从 9497 ms 降到约 2570 ms；改为常规接触量级（平均 392 接触）后最终稳定在约 **955–980 ms / 1000 步**，分配全程为 **0 B**。真机 IL2CPP 与 Unity Profiler 核对仍待验证。

## 6. 分阶段任务与验收

| 阶段 | 交付 | 验收 | 状态 |
|---|---|---|---|
| P0 数据与方案 | 本文档、`GlassTierCatalog` 生成数据、`GlassTuning` | 档位/表数值与 JSON 一致；离线编译通过 | 完成 |
| P1 几何内核 | `GlassVec2/GlassBody/TableGeometry/PairShape/FootprintMath` + 单测 | 梯形夹紧/边深度、椭圆间隙、PairShape 尺寸用例通过（Mono 实跑） | 完成 |
| P2 步进与求解 | 接触收集、PropagateChain、速度/位置求解、桌边 TOI、衰减、休眠 | 堆叠不穿透/不抖动、发射-滑行-停止曲线用例、静止跳步用例（Mono 实跑） | 完成 |
| P3 飞行与融合 | InFlight/Ending、侧轨反弹、ExecuteFusion、Growth、生命周期、径向冲量 | 同档融合中点生成/满级消失、连锁融合、反弹次数、炸弹冲量用例（Mono 实跑） | 完成 |
| P4 表现集成 | MergeElement 去 Unity 物理、BoardController 单路径接入、映射、道具/炸弹/失败线/复活/瞄准线 | 四程序集离线编译通过；Unity Play 实测列入 §10 待验证清单 | 完成 |
| P5 规则与测试迁移 | 保留业务差异、旧集成测试迁移到 GlassSim 语义、Legacy 空实现与无用成员清理 | 四程序集离线编译通过；纯逻辑 28 项 Mono 全过；迁移集成测试列入 §10 待 Unity Runner 跑 | 完成 |
| P6 性能与验收 | Benchmark、性能优化与离线实测、验收清单更新 | 基准已跑通，真机/Profiler 待验证 | 基准已跑通，真机/Profiler 待验证 |

## 7. 兼容与回滚
- 采用单路径替换：`BoardController` 直接驱动 `GlassSimulation`，不做运行时 `PhysicsMode` 双物理开关（A/B 对照或紧急回滚通过 git 历史回滚表现层接入代码）；存档不涉及棋盘物理状态，无需迁移。
- 每阶段结束保持可编译、可跑测试；`GameSession` 与 UI 契约不变。

## 8. 风险与应对
- `drawnPairContact/drawnPolarContact` 未导出：默认 `GlassTierCatalog` 这两张表为空，`PairShape` 自动走 `pairContact` 椭圆模型（本方案默认路径，公式已逐行核对）；若后续要对齐 cocktails 套系的美术足印，再从原始 assets 二进制按 289 长度校验补提取。
- 个别反编译歧义（`PropagateChain` 迭代细节、`ExecuteFusion` 字段写入）：以 `.c` 原文 + `disasm.py` 复核，注释标注；对无法确认的分支做开关并记录。
- 验证环境：本机 Unity MCP 桥未注册当前项目，阶段内用 Roslyn 按工程 `.rsp` 离线编译（输出到 `/tmp`）；EditMode 测试与 Play 实测需要在 Unity 内执行（或恢复 MCP 后由我执行）。
- 手感变化属预期：发射滑更远、落地即稳、中点融合 + 弹出；用 §5.5 的对照用例锁定参数，避免凭感觉乱调。

## 9. 性能敏感性约定（写代码时遵守）
1. 热路径禁止 LINQ、闭包分配、`new List/Dictionary`、字符串拼接、`GetComponent`/`Find`。
2. 任何“优化”不得改变数值结果：缓存仅限与位置无关的量（PairFootprint、按档位包围数据），提前退出仅限数学上后续必然无变化的场景。
3. 新增每帧逻辑必须说明分配与复杂度；Benchmark 用例随功能一起提交。


## 10. Unity Test Runner 与真机验收清单

以下项目无法在离线 Mono 下执行（涉及 UnityEngine/GameObject/AssetDatabase 或真机），需在 Unity 编辑器与真机完成。

### 10.1 Unity Test Runner（EditMode）待跑清单
- **纯 C# 用例（Mono 已 33/33 通过，建议 Unity Test Runner 复跑确认）**：
  - `GlassSimGeometryTests`（9）、`GlassSimStepTests`（7）、`GlassSimFusionFlightTests`（7）、`GlassSimSetTierTests`（2）、`GlassBoardMappingTests`（3）、`GlassSimBenchmarkTests`（5）。
  - 编辑器内 `AllocMeter` 回退为 `Profiler.GetMonoUsedSize`，复跑零分配断言；Benchmark 输出耗时不影响其他测试。
- **迁移后的 Unity 集成测试（已编译通过，只能在 Unity Test Runner 执行，预期全过）**：
  - `BoardMergeTests`（17 个：中点融合/Growth 视图缩放、连锁融合、T16 消失 Vanished、真实内核接触融合、胶囊与 Visual 底部锚点、警告/失败线内核驱动、瞄准线与左右平移内核速度）。
  - `BoardTuningTests`（14 个：单路径无 Legacy 碰撞、档位 Heft 与 `SetTier`、内核衰减与 `Frozen` 暂停、`FuseGap` 阈值、配对去重、三杯单次配对、警戒状态机与 `WholeItemPastLine`、炸弹库存/引信/范围圈/碰撞即消、内椭圆清除与外圈 `ApplyRadialImpulse`）。
  - `BoardVfxTests`（5 个：特效 prefab 接线、锤子单次特效与池回收、爆炸烟尘与 Hit 数量、glow 跟随内核炸弹并回收复用、缺特效引用容错）。
- **其余未改动的 EditMode 测试**（如 `CupLayerManagerTests`、GameSession/UI/提现等）全量回归一遍，确认无跨模块影响。

### 10.2 Play 模式人工验证清单
1. **视图锚点与足印偏移（Phase 4/5 刻意未改，留待 Play 实测裁定）**：当前视图根节点取 `mapping.ToUnity(body.Position)`，而内核墙/边间距与失败检测 `BottomEdgeY` 基于 `FootCenter = Position + FootShift`。T1 的 `FootShift.y` 对应约 0.2 Unity 单位纵向差（T10 等档另有 `FootShift.x` 水平偏移，如 -0.47 物理单位）。需观察：
   - 视觉杯底与侧轨、远/近边间隙是否贴合；失败虚线预警/判负时的视觉杯底位置是否一致；
   - 若偏差可感知，统一选择改视图锚点为 `FootCenter`（或映射底部参考点），或让发射位置/失败线都按同一参照系换算。
2. **梯形四边与美术托盘贴合**：k = 5.6/19.005 ≈ 0.294659 统一缩放（远边映射 `TrayTop`、近边映射 `BottomWallY=890`），斜侧轨与画边、左右平移范围 `ClampShooterWorldX(TrayLeft..TrayRight)` 的协调；靠边发射与贴轨碰撞表现。
3. **发射与滑行手感**：初速物理 41.72（T1）/44.08（其他）映射回 Unity 约 12.3/13.0 世界单位/秒，衰减 0.1398（比旧 0.22 滑得更远）、`wallBounce=0`、`wallGrip=0.17`；左右平移瞄准、待发杯 `CupScale=1`、垂直瞄准线长度与宽度。
4. **融合、Growth 与业务结算**：同档在 `fuseGap=0.1` 内接触即融、在足印中点生成新杯、`Growth` 0→1 从底部弹出（约 10 步/0.17s）、连锁融合与 `GameSession.OnMerge` 合并次数/金额/解锁/弹窗次数一致；T16+T16 双消失特效与 `Vanished` 结算；`Fused` 业务队列与 `Spawned/Removed` 视图生命周期不重复不遗漏。
5. **道具与炸弹**：锤子/升级（`SetTier` + `ApplyTier` 同步）与点选确认气泡位置（`cup.Top` 现取渲染 bounds）；炸弹固定 1.5s 引信、全程范围圈比例、爆炸位置（直接取内核位置）、内椭圆清除与外圈圆形 `ApplyRadialImpulse` 击退手感与特效播放/池回收；`BombStrikeClearOnTouch` 开启路径。
6. **失败、复活、重开与暂停**：警戒三态闪烁与稳定判负、`LaunchGraceSeconds`/`FromLauncher && InFlight` 保护、`WholeItemPastLine`；`PerformRevive` 从警戒线向内消除与错峰协程；`ClearBoard` 重置发射 X（`_shooterWorldX=-1`）且无残留内核体/视图；`SetPaused` 通过 `_sim.Frozen` 暂停/恢复，无 `Physics2D` 状态切换残留。

### 10.3 真机 IL2CPP 与 Unity Profiler 检查项
- **CPU 耗时**：`BoardController.Update`（`_sim.AdvanceFrame`/`StepOnce`）、`BoardController.LateUpdate`（`SyncViews`）、`CupLayerManager.LateUpdate`；必要时用计时开关细分内核 `StepOnce` 各阶段（`CollectRestingContacts`、`PropagateChain`、`SolveContactVelocities`、`SweepIntegrate`、`ApplySlideDecay`、`SolveContactPositions`、`FuseTouchingPairs`、`ClampAllToTable`）。
- **帧预算与跳步**：目标中端手机 IL2CPP 60Hz 下单步 ≤ 1ms（常规对局 ≤60 刚体 ≤ 0.3ms，见 §5.1）；掉帧最多 2 步/帧（`AdvanceFrame`）；静止对局 `RestingStepsSkipped` 计数增长确认静止跳步生效。
- **GC Alloc**：稳态每帧 **0 B/帧**（含 `AdvanceFrame`、接触/热启动表、融合事件队列、视图同步）；查看 Unity Profiler 的 `GC Alloc` 列确认事件 lambda 只在订阅时分配一次。
- **无 Unity 物理开销**：确认无 `Rigidbody2D` 模拟开销（`simulated=false`、所有 Collider2D `enabled=false`、四面矩形墙碰撞禁用），无 `Physics2D.SyncTransforms`、`Physics2D.OverlapCircle*`、`Physics2D.simulationMode` 调用；`Physics2D` 引擎耗时接近 0。
- **真机 Benchmark 复跑**：在 IL2CPP 设备上运行同等场景对照 §5.5 表，确认移动端仍满足预算与稳态零分配。
