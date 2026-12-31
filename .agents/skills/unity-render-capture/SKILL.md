---
name: unity-render-capture
description: Install and use Render Diagnostics Recorder (UnityPackage) to record/export per-frame Unity rendering data (frame/CPU/GPU times, draw calls, batches, SetPass, triangles, GC alloc, cameras, visible renderers, shader/material groups, renderer snapshots) to JSON/CSV/Markdown. Use for 录制Unity渲染帧, 导出每帧渲染信息, 渲染数据采集, or importing the RenderDiagnostics unitypackage.
type: prompt
whenToUse: When the user wants to record, export, or sample Unity per-frame rendering details/performance metrics, install the RenderDiagnostics .unitypackage into a Unity project, or get a valid render capture file on disk.
---

# Unity 每帧渲染数据采集（Render Diagnostics Recorder）

本 Skill 用于安装 `.unitypackage` 并录制、导出逐帧渲染数据。若目标是分析已导出的数据并找性能瓶颈，接着使用 `unity-render-capture-analyze` Skill。

## 0. 关键路径与标识

- 本工程已内置源码：`Assets/JuiceZuneloCash/Editor/RenderDiagnostics/`
- 本工程根目录的打包文件：`JuiceZuneloCash.RenderDiagnostics.unitypackage`
- 本 Skill 内置便携副本（可用于给其他项目安装）：`${KIMI_SKILL_DIR}/assets/JuiceZuneloCash.RenderDiagnostics.unitypackage`
- C# 命名空间：`JuiceZuneloCash.EditorTools.RenderDiagnostics`
- 核心静态入口：`RenderDiagnosticsRecorder`（Editor-only 静态类），配置类：`RenderCaptureConfig`
- 默认导出目录：`<Unity工程根>/Artifacts/RenderDiagnostics/<captureId>/`
  - `<captureId>` 形如 `20261231-123000-myTag`（未设 `extraTag` 时只有 `yyyyMMdd-HHmmss`）
  - 文件：`render-capture-<captureId>.json`、`.csv`、`-summary.md`

前置条件：Unity 2022.3+，URP（已在 Unity 2022.3.62f3 + URP 14.0.12 验证）。若需通过自动化采集，优先使用 Unity MCP（`mcp__unity-mcp__execute_code` 等工具）。

## 1. 检查或安装 UnityPackage

1. 用 `Glob` 或 `Bash` 检查目标工程 `Assets/` 下是否已存在 `RenderDiagnosticsRecorder.cs` 或 `RenderDiagnostics` 目录。
2. 未安装时，在目标工程的 Unity 编辑器里导入 `.unitypackage`：
   - **通过 MCP（推荐）**：调用 `mcp__unity-mcp__execute_code`，执行：
     ```csharp
     AssetDatabase.ImportPackage("/absolute/path/to/JuiceZuneloCash.RenderDiagnostics.unitypackage", false);
     return "imported";
     ```
     注意导入是异步触发的，返回后等 2~5 秒再验证 `RenderDiagnosticsRecorder.cs` 存在且无编译报错。
   - **手动 UI**：Unity 菜单 `Assets > Import Package > Custom Package...` 选中 `.unitypackage`，点击 Import。
3. 确认没有编译错误（`mcp__unity-mcp__read_console` 查 `types:["error"]`，忽略工程原有的无关警告）。如果游戏脚本依赖复杂，可在另一干净工程仅导入该包运行采集。

## 2. 自动化录制标准流程（MCP）

### 2.1 进入目标状态并保证帧在渲染
性能数据应在 **Play Mode** 采集。录制前必须保证 Unity 真的在渲染帧（`Time.renderedFrameCount` 持续增长）：
- Game View 必须可见。若 Game View 标签被切走、被遮挡或压成细条，渲染帧数会停滞或间歇增长。
- 用下面代码把 Game View 提到前台并开启后台运行（`Application.runInBackground` 在退出 Play Mode 后会自动恢复工程原值）：
  ```csharp
  Application.runInBackground = true;
  var gvType = typeof(UnityEditor.EditorWindow).Assembly.GetType("UnityEditor.GameView");
  if (gvType != null) {
      var win = UnityEditor.EditorWindow.GetWindow(gvType);
      win.Show();
      win.Focus();
      win.Repaint();
  }
  UnityEditor.EditorApplication.QueuePlayerLoopUpdate();
  return "isPlaying=" + EditorApplication.isPlaying + " rendered=" + Time.renderedFrameCount + " screen=" + Screen.width + "x" + Screen.height;
  ```

如果当前不在 Play Mode，先 `mcp__unity-mcp__manage_editor` (`action: "play"`) 或 `EditorApplication.EnterPlaymode()`。**进入/退出 Play Mode 或改脚本编译会触发域重载并让 MCP 短暂断连**：先轮询 `~/.unity-mcp/unity-mcp-status-*.json` 直到出现 `"reloading":false`，再调一次 `read_console` 确认桥接连通，然后执行下一步。具体写法见 `${KIMI_SKILL_DIR}/references/mcp-recipes.md`。

### 2.2 启动录制
用 `execute_code` 调用 `Start`。`RenderDiagnosticsRecorder` 是**静态类**，不要写 `var r = ...RenderDiagnosticsRecorder;`：

```csharp
var cfg = JuiceZuneloCash.EditorTools.RenderDiagnostics.RenderCaptureConfig.CreateDefault();
cfg.durationSeconds = 10f;        // 0 = 手动停止
cfg.maxRecordedFrames = 0;        // >0 时按录制帧数上限自动停止
cfg.extraTag = "gameplay-combat"; // 文件夹后缀标签，建议写清录制场景
cfg.fullRendererSnapshotInterval = 60; // 每60个录制帧做一次全量物体快照（0=关闭）
cfg.snapshotRenderersOnLastFrame = true;
JuiceZuneloCash.EditorTools.RenderDiagnostics.RenderDiagnosticsRecorder.Start(cfg);
return "started isPlaying=" + Application.isPlaying + " frame=" + Time.frameCount;
```

也可以直接执行菜单（快速 10 秒）：`mcp__unity-mcp__execute_menu_item` 执行 `Tools/Render Diagnostics/Start Render Recording (10s)`。

### 2.3 等待并验证导出文件
- **绝对不要在 `execute_code` 里 `Thread.Sleep` 来等录制结束**：那会阻塞 Unity 主线程，导致零帧渲染。
- 正确做法：启动后立即返回，用 Bash `sleep <秒数>`（比如 `durationSeconds + 3`）等待，然后在磁盘检查导出目录：
  ```bash
  ls -dt Artifacts/RenderDiagnostics/*/ | head -3
  ```
- 也可通过 `execute_code` 查看 `RenderDiagnosticsRecorder.IsRecording`、`LastStatusMessage`、`LastExportedDirectory`。
- 若录制中途想提前结束并导出，执行：
  ```csharp
  var r = JuiceZuneloCash.EditorTools.RenderDiagnostics.RenderDiagnosticsRecorder.StopAndExport("manual early stop");
  return "frames=" + r.summary.frameCount + " dir=" + JuiceZuneloCash.EditorTools.RenderDiagnostics.RenderDiagnosticsRecorder.LastExportedDirectory;
  ```
- **有效性检查**：读取导出的 `-summary.md` 或用 Python 检查 JSON，确认 `summary.frameCount` 足够多（非个位数）、`avgDrawCalls` 非全 0、相机 `cameras` 非空。若只录到 0~1 帧或 DrawCall 全 0，通常是 Game View 没在渲染，回到 2.1 处理后重录。

### 2.4 收尾与交付
- 如果 Play Mode 是你为录制开启的，完成后用 `manage_editor` (`action: "stop"`) 退出，把编辑器恢复到操作前状态。
- 把导出目录路径和三个文件路径明确告诉用户（相对工作区路径可点击预览）。
- 用户需要性能解读或瓶颈分析时，调用 `unity-render-capture-analyze` Skill 对刚导出的文件跑分析。

## 3. 手动 UI 使用说明（供指引用户）
- 窗口菜单：`Tools > Render Diagnostics > Recorder Window`（本工程也可用 `Juice Zunelo Cash > Render Diagnostics Recorder`）。
- 快捷菜单：`Tools > Render Diagnostics > Start Render Recording (10s)` / `Stop Render Recording`。
- 在窗口里可改时长、最大帧数、采样间隔（每 N 个渲染帧录 1 帧）、Top Shader/材质组数量、全量 Renderer 快照间隔、输出目录、是否导出 JSON/CSV/Markdown、完成后是否弹出访达目录。
- 面板在录制过程中会显示实时帧数、最新 FPS、DrawCall 等状态，停止后可直接点 `Open Export Folder` 或 `Re-export Last Capture`。

## 4. 常见问题与坑

| 现象 / 错误 | 原因与处理 |
|---|---|
| `Expression denotes a type...` | 在 `var r = SomeStaticClass;` 里给静态类赋值了 `var`。直接写完整静态调用 |
| `Unexpected symbol 'using'` / `using var` 报错 | 本项目 MCP `execute_code` 默认 CodeDom 编译器，方法体里不能放顶层 `using` 指令、不支持 `using var`。用全限定类型名、`using (...) {}` 块，局部变量用显式类型声明（如 `FrameRenderRecord last = ...`） |
| 录制只有 0~2 帧、DrawCall=0 | Game View 不可见/被遮挡/最小化，或编辑器在后台被系统限流。聚焦 Game View + Play Mode 下临时设 `Application.runInBackground = true` 后重录 |
| 首帧 `frameTimeMs` 很大（几百 ms） | 首帧间隔取自开始录制前最后一个渲染帧，属正常现象。工具的 `summary` 和本套件分析脚本都会自动把第 0 帧排除在耗时统计之外 |
| DrawCall 数值比预期小/固定不变 | Editor 下 drawCalls/batches/triangles 来自 `UnityEditor.UnityStats`（与 Game View Stats 面板同源，反映上一帧完整游戏画面统计）。编辑器里它可能包含编辑器开销；真机精确性能请以构建 Player 为准 |
| 编辑模式下开始录制，进入 Play Mode 后好像重新开始 | 工具用 `SessionState` 跨域重载恢复录制；重载后会开启新的一段计时，并在文件名保留相同 tag。若希望纯 Play Mode 数据，先在 Play Mode 里开始录制 |
| 场景扫描开销 | 工具默认每 30 个录制帧重扫一次场景 Renderer/Light/Canvas，或层级变化时重扫。可调大 `rendererCacheRefreshFrames` 降低采集本身开销 |
| `exportJson/exportCsv` 全关了导致 `LastExportedDirectory` 为空目录 | 三个导出开关至少开一个（默认三个全开） |

字段、单位、配置默认值和完整静态 API 见 `${KIMI_SKILL_DIR}/references/config-and-schema.md`；跨域重载录制、提前停止、A/B 对比录制等可复制的代码片段见 `${KIMI_SKILL_DIR}/references/mcp-recipes.md`。
