# MCP `execute_code` 可直接复制的录制代码片段

约定：本项目 MCP `execute_code` 默认使用 CodeDom（C# 6），且代码作为**方法体**执行：
- 不写文件顶部的 `using X;`，类型一律用完整限定名或方法内局部引用。
- 不用 `using var`；用 `using (var x = ...)` 块或显式类型变量。
- 不给静态类赋 `var`；foreach 循环用大括号 `{}` 包住整块再写下一条语句。
- 单次 `execute_code` 尽量只启动/停止/查询，绝不在里面 `Thread.Sleep` 等待。

## 1. 域重载后桥接恢复检查（Bash）

进入/退出 Play Mode、改 `.cs`/`.asmdef` 后，MCP stdio 桥接会短暂断连。下面脚本等桥接就绪（最多 ~60s）：

```bash
for i in $(seq 1 25); do
  S=$(cat ~/.unity-mcp/unity-mcp-status-*.json 2>/dev/null | head -c 2000)
  # 若有多个状态文件，优先看项目对应的最新文件
  F=$(ls -t ~/.unity-mcp/unity-mcp-status-*.json 2>/dev/null | head -1)
  S=$(cat "$F" 2>/dev/null)
  echo "$S" | grep -q '"reloading":false' && { echo "Unity bridge ready: $S"; break; }
  sleep 2
done
```

随后再调用一次 `mcp__unity-mcp__read_console`（`action: "get", types: ["error"]`）确认 MCP 客户端已连上当前端口，再发 `execute_code`。

## 2. 进入 Play Mode + 聚焦 Game View + 录制 N 秒（一条龙外层 Bash + MCP 调用流程）

不要在一条 `execute_code` 里做完整流程，分三次工具调用：

1) `manage_editor`：`action = "play"`（已在 Play Mode 则跳过）。然后跑上面第 1 节 Bash 等桥接就绪，再调 `read_console` 连通。

2) `execute_code`（聚焦 Game View 并启动录制，改 `durationSeconds` 和 `extraTag` 即可复用）：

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
var cfg = JuiceZuneloCash.EditorTools.RenderDiagnostics.RenderCaptureConfig.CreateDefault();
cfg.durationSeconds = 8f;
cfg.maxRecordedFrames = 0;
cfg.extraTag = "combat-peak";
cfg.fullRendererSnapshotInterval = 60;
cfg.snapshotRenderersOnLastFrame = true;
cfg.revealOutputFolder = false;
JuiceZuneloCash.EditorTools.RenderDiagnostics.RenderDiagnosticsRecorder.Start(cfg);
return "started frame=" + Time.frameCount + " rendered=" + Time.renderedFrameCount + " screen=" + Screen.width + "x" + Screen.height;
```

3) Bash 等待并检查文件（`sleep` 比 `durationSeconds` 多 3~5 秒余量）：

```bash
sleep 12
ls -dt Artifacts/RenderDiagnostics/*/ | head -2
find Artifacts/RenderDiagnostics -maxdepth 2 -name "render-capture-*" -newermt "-20 seconds" 2>/dev/null
```

最后按需调用 `manage_editor` (`action: "stop"`) 退出 Play Mode。

## 3. 手动控制：启动 -> 查进度 -> 提前停止导出 -> 重导一次

启动（时长设 0 表示纯手动停止）：

```csharp
var cfg = JuiceZuneloCash.EditorTools.RenderDiagnostics.RenderCaptureConfig.CreateDefault();
cfg.durationSeconds = 0f;
cfg.maxRecordedFrames = 0;
cfg.extraTag = "manual-run";
JuiceZuneloCash.EditorTools.RenderDiagnostics.RenderDiagnosticsRecorder.Start(cfg);
return "recording=" + JuiceZuneloCash.EditorTools.RenderDiagnostics.RenderDiagnosticsRecorder.IsRecording;
```

查进度：

```csharp
bool recording = JuiceZuneloCash.EditorTools.RenderDiagnostics.RenderDiagnosticsRecorder.IsRecording;
int count = 0;
if (recording && JuiceZuneloCash.EditorTools.RenderDiagnostics.RenderDiagnosticsRecorder.CurrentSession != null)
    count = JuiceZuneloCash.EditorTools.RenderDiagnostics.RenderDiagnosticsRecorder.CurrentSession.Report.frames.Count;
return "isRecording=" + recording + " framesSoFar=" + count + " status=" + JuiceZuneloCash.EditorTools.RenderDiagnostics.RenderDiagnosticsRecorder.LastStatusMessage;
```

提前停止并导出：

```csharp
JuiceZuneloCash.EditorTools.RenderDiagnostics.RenderCaptureReport r = JuiceZuneloCash.EditorTools.RenderDiagnostics.RenderDiagnosticsRecorder.StopAndExport("agent manual stop");
return "frames=" + r.summary.frameCount + " dir=" + JuiceZuneloCash.EditorTools.RenderDiagnostics.RenderDiagnosticsRecorder.LastExportedDirectory;
```

重导上一次内存中的报告：

```csharp
string dir = JuiceZuneloCash.EditorTools.RenderDiagnostics.RenderDiagnosticsRecorder.ReExportLastReport();
return "reExportedDir=" + dir;
```

## 4. 从 Edit Mode 启动，跨进 Play Mode 自动录制（SessionState 恢复）

适合希望一按 Play 就开始录的场景。`durationSeconds` 计时在每次重载恢复后重新开始：

```csharp
var cfg = JuiceZuneloCash.EditorTools.RenderDiagnostics.RenderCaptureConfig.CreateDefault();
cfg.durationSeconds = 10f;
cfg.extraTag = "from-editmode";
JuiceZuneloCash.EditorTools.RenderDiagnostics.RenderDiagnosticsRecorder.Start(cfg);
EditorApplication.EnterPlaymode();
return "scheduled recording and entering play mode";
```

提醒：进入 Play Mode 的过程会触发域重载，如果用户改代码触发了额外重载，会再次产生一个新分段目录。要严格只录 Play Mode 稳定期数据，建议用第 2 节先进入 Play Mode 再 `Start` 的方式。

## 5. A/B 两段对比录制（例如改画质参数前后）

因为 `LastExportedDirectory` 在每次 `StopAndExport` 后更新，连续两段必须串行执行（段与段之间用 Bash `sleep` 隔开）：

段 A 启动 -> Bash sleep 等导出 -> 读 `LastExportedDirectory` 记下来（或 glob 最新目录）：

```csharp
var cfg = JuiceZuneloCash.EditorTools.RenderDiagnostics.RenderCaptureConfig.CreateDefault();
cfg.durationSeconds = 8f;
cfg.extraTag = "quality-ultra";
JuiceZuneloCash.EditorTools.RenderDiagnostics.RenderDiagnosticsRecorder.Start(cfg);
return "segment A started";
```

段 A 结束后启动段 B（例如切 Quality 或 URP 参数）：

```csharp
QualitySettings.SetQualityLevel(2, true); // 示例：切换画质档位，按需求改
UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline; // 如需改 URP 资产字段在此设置
var cfg = JuiceZuneloCash.EditorTools.RenderDiagnostics.RenderCaptureConfig.CreateDefault();
cfg.durationSeconds = 8f;
cfg.extraTag = "quality-medium";
JuiceZuneloCash.EditorTools.RenderDiagnostics.RenderDiagnosticsRecorder.Start(cfg);
return "segment B started";
```

每段结束后把报告里的 `urpSettings` 与 `config` 一起对比，因为 `summary` 只反映渲染结果，改了什么参数要记在 JSON 的 `urpSettings` / `qualityLevelName` 里核实。

## 6. 程序化导入 UnityPackage 到其他项目

在目标项目打开并运行了 MCP 的前提下：

```csharp
string pkgPath = "/Volumes/JZ-PSSD1TB/Ugit/Juice-Zunelo-Cash/JuiceZuneloCash.RenderDiagnostics.unitypackage";
AssetDatabase.ImportPackage(pkgPath, false);
return "ImportPackage invoked for " + pkgPath;
```

`ImportPackage` 返回即表示包已进入异步导入队列；等几秒后用 `File.Exists` 确认 `Assets/JuiceZuneloCash/Editor/RenderDiagnostics/RenderDiagnosticsRecorder.cs` 存在，再用 `read_console` 确认没有新增编译 error（若目标项目缺 URP，会因找不到 `UniversalAdditionalCameraData` 报编译错——该工具目前依赖 URP 14 / Unity 2022.3+）。
