---
name: unity-render-capture-analyze
description: Analyze exported per-frame render capture files (render-capture JSON/CSV/summary.md) from Render Diagnostics Recorder to find frame-time spikes, GC allocation spikes, CPU/GPU bottlenecks, DrawCall/SetPass anomalies and renderer/material hot spots, and give actionable Unity optimization advice. Use for 分析渲染数据, 渲染卡顿分析, DrawCall/SetPass/三角形优化, 定位掉帧和GC峰值.
type: prompt
whenToUse: When the user provides a render-capture export file/folder or asks to analyze Unity rendering performance, frame drops/stutter, draw calls, triangles, GPU/CPU frame time, or GC allocation spikes from a Render Diagnostics Recorder capture.
---

# Unity 渲染采集数据分析与瓶颈定位

本 Skill 用于解读 `Render Diagnostics Recorder` 导出的文件（目录、`render-capture-*.json`、`render-capture-*.csv` 或 `-summary.md`）。

## 1. 确定输入文件

1. 用户给了路径就直接用（支持文件夹，脚本会自动找里面最新的 `render-capture-*.json`）。
2. 用户没给路径时，在本工程默认目录找最新一次导出（若没有 JSON 就找 CSV）：
   ```bash
   ls -dt Artifacts/RenderDiagnostics/*/ 2>/dev/null | head -3
   ```
   一个目录下可能有多段录制，优先看 `-summary.md` 里的停止原因与标签，问清或直接选最近一段并说明选了哪次（`captureId`）。
3. 优先传 JSON（包含相机、分组和 `rendererSnapshot` 全量物体快照）；只有 CSV 时脚本也能算出耗时/GC/DrawCall 分析，但第 7、8 节的热点分组与快照部分会缺数据。

## 2. 运行分析脚本（纯标准库，无需 pip 安装依赖）

脚本位置：`${KIMI_SKILL_DIR}/scripts/analyze_capture.py`

```bash
python3 "${KIMI_SKILL_DIR}/scripts/analyze_capture.py" "<采集目录或JSON/CSV路径>" --top 10 --target-fps 60
```

参数说明：
- `--top N`：Top 最慢帧数量以及热点分组条数（默认 10）。
- `--target-fps`：目标帧率预算，默认 `60`（即 16.67ms 预算；卡顿时长阈值取预算的 1.5 倍 = 25ms）。若项目锁 30fps，传 `--target-fps 30`。
- `--save`：在采集目录额外写出 `render-capture-analysis.md`。默认只打印到 stdout（推荐先看 stdout，用户明确要落盘报告或对话太长需要引用时再 `--save`，不要留下无意义的临时文件）。

## 3. 如何解读报告（9 个小节）

1. **采集概况**：先看 `PlayMode`、场景名、`VSync`、`TargetFPS`、`Screen`、`Quality` 和 URP 参数。确认有没有垂直同步/帧率上限（比如 VSync=1 或 TargetFPS=30 会让帧时间贴着 16.67/33.3ms，看起来像"方波"）。
2. **帧耗时与帧预算**：看平均值不够，重点看 **P95/P99、最大帧耗时** 与 `≤16.67ms / ≤33.33ms` 达标率。平均 60 FPS 但 P99 很差 = 偶发卡顿（通常查 GC、资源加载、瞬时实例化），而不是整体渲染太重。首帧（frameIndex=0）已被工具和脚本排除在耗时统计外。
3. **CPU / GPU 耗时构成**：
   - `GPU 帧耗时` 接近或大于平均帧耗时 -> GPU 受限（填充率、分辨率、Overdraw、阴影、后处理）。
   - `CPU 主线程` 高 -> CPU 侧瓶颈（脚本逻辑、物理、动画、UGUI 重建）。注意本工具不记录函数级 CPU 耗时，建议按同一时段开 Unity Profiler CPU 模块进一步定位到具体方法。
   - `CPU 渲染线程` 高 + DrawCall/SetPass 高 -> 渲染提交瓶颈（批处理被拆、材质变体/关键字切换多、RenderTexture 切换频繁）。
   - `cpuPresentWaitMs` 是等待呈现的时间（VSync/帧率限速时的正常等待），不要把它当成主线程算力不够。
4. **GC 分配与卡顿关联**：看 `GC 尖刺帧` 和"既是 GC 尖刺又是慢帧"的重叠数量。如果高度重合，优先按 `gcAllocBytes` 排序找出高分配帧的时刻，去查对应玩法逻辑（字符串拼接、LINQ、装箱、临时容器、频繁 new/Instantiate）。
5. **渲染统计**：关注 `DrawCalls`、`SetPass Calls`、`RenderTexture 切换次数`、静态/动态/Instanced 合批占比（`staticBatches`/`dynamicBatches`/`instancedBatches`）。SetPass 占 DrawCall 比例高通常说明合批/SRP Batcher 没生效或材质关键字差异多。
6. **Top N 最慢帧明细**：把尖刺发生的 `时间(s)` / `frameIndex` 和那一帧的 `GC分配`、`DrawCalls`、`SetPass`、`可见Renderer` 横向对比——如果某帧 DrawCall 或可见 Renderer 突增，说明瞬时加载/激活了大量物体；如果 DrawCall 没变但耗时突增，多半是 CPU/GC/外部 IO 尖刺。
7. **跨帧热点分组**：`topShaderGroups` 和 `topMaterialGroups` 告诉你可见物体集中在哪些 Shader/材质（例如同一个材质几十上百个 Renderer 分散在各处 → 可以做图集/材质合并/SRP Batcher 优化；多个相似但实例 ID 不同的材质名 → 材质实例化破坏合批）。
8. **相机与 Renderer 快照**：
   - 看相机实际 `渲染尺寸`（如 1080×2160）和 `后处理`、`抗锯齿` 是否与目标一致。
   - 快照里的 Renderer 类型分布（SpriteRenderer / ParticleSystemRenderer / SkinnedMeshRenderer 等）和材质使用频次，可快速找出谁占了大量对象槽位。
9. **瓶颈判断与优化建议**：脚本会给规则化提示，作为参考起点，不要照抄，要结合上面 1~8 节的真实数字校验并给出有依据的结论。

## 4. 需要深入定制分析时（直接写 Python 读 JSON）

`rendererSnapshot` 中每个物体有 `hierarchyPath`、`isVisible`、`rendererType`、`approxTriangles`、`materials`、`position`、`boundsSize` 等。用 Python 标准库 `json` 写一次性小脚本即可回答具体问题，例如：

- **两次快照之间新出现/消失的可见物体**（找出切屏/特效爆发瞬间多了哪些渲染物体）：
  ```python
  import json
  d = json.load(open(path))
  snaps = [(f['frameIndex'], f['rendererSnapshot']) for f in d['frames'] if f.get('isFullSnapshot') and f.get('rendererSnapshot')]
  (i1, s1), (i2, s2) = snaps[k], snaps[k+1]
  m1 = {r['hierarchyPath']: r for r in s1 if r['isVisible']}
  m2 = {r['hierarchyPath']: r for r in s2 if r['isVisible']}
  added = sorted(set(m2) - set(m1))
  removed = sorted(set(m1) - set(m2))
  ```
- **找占用最高估算三角形的材质/物体**：汇总 `rendererSnapshot` 各项的 `approxTriangles` 或按 `materials` 聚合。
- **慢帧与 RenderTexture 切换/DrawCall 突变的关系**：检查 `Top 最慢帧` 对应索引前后的 `frames` 记录（`f['frameIndex']` 周围 ±5 帧），看突变前后趋势而不是只看孤立一帧。

## 5. 解读时的边界条件（避免误导用户）

- **编辑器数据与真机的差异**：在 Editor Play Mode 下 `UnityStats` 的 DrawCall/三角形反映 Game View 统计（可能含编辑器窗口影响）；`FrameTiming` 受编辑器帧循环影响。涉及结论时顺带说明数据环境（报告里有 `isPlaying` 和 `profilerNotes`）。
- **2D 三角形是估算值**：SpriteRenderer 每个按 2 三角形计入 `approxVisibleTriangles`/`approxTriangles`（未计精细网格 Sprite 多边形的额外三角形），UI Canvas 的 UGUI 三角形反映在 `triangles`（UnityStats）而不在 `sceneSummary.approxVisibleTriangles`。
- **可见性口径**：`sceneSummary` 与分组用的是 `isVisible`（引擎上一帧的可见性判断），`rendererSnapshot` 收所有启用中的物体并单列 `isVisible` 字段。快照列表是每 N 帧才采一次的，别把两帧之间的物体变化当成只发生在采样瞬间。
- **空录制/极低负载**：如果 `frameCount` 只有几帧或 DrawCall 平均 <25、三角形 <1500，先指出这段大概率是空场景/菜单静止画面或 Game View 没正常渲染，建议用 `unity-render-capture` Skill 在实际玩法激烈阶段重新录制（打好 `extraTag`），不要据此断定项目没有性能问题。

## 6. 给用户的最终汇报格式建议

按"结论先行 + 证据 + 建议"简洁汇报：
1. 一句话总结瓶颈类型（如：整体 GPU 充裕，主要是偶发 GC 分配导致的尖刺；或渲染线程提交瓶颈）。
2. 关键数字列表（平均/P95/P99 帧耗时、达标率、GC 均值与峰值、DrawCall/SetPass 均值与峰值）。
3. 具体时间点/帧号证据（引用 Top 慢帧中的 2~3 行，说明那一帧伴随什么异常）。
4. 3~5 条按优先级排序的可执行优化项（针对当前项目 Renderer 类型和 URP 配置给建议，不写空话）。
5. 附上分析输入文件路径；若跑了 `--save` 也给出 `render-capture-analysis.md` 路径。
