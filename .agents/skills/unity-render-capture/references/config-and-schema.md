# RenderCaptureConfig、API 与导出格式参考

## 1. `RenderCaptureConfig` 字段

创建默认配置：`RenderCaptureConfig.CreateDefault()`（会填好默认 `outputDirectory` 为 `<工程>/Artifacts/RenderDiagnostics`）。所有配置在 `Start` 时会自动 `Clone()` 并 `Sanitize()`（非法负值会被夹到有效范围）。

| 字段 | 类型 | 默认值 | 说明 |
|---|---|---|---|
| `outputDirectory` | string | `<工程>/Artifacts/RenderDiagnostics` | 导出根目录，每次录制在其中新建 `<captureId>` 子目录 |
| `durationSeconds` | float | 10 | 自动停止的墙钟秒数，`0` = 不按时长自动停（需手动 Stop） |
| `maxRecordedFrames` | int | 0 | 录制帧数上限，`0` = 不限。与 `durationSeconds` 任一先到即停止并自动导出 |
| `captureEveryNFrames` | int | 1 | 每 N 个独立渲染帧采样 1 帧（1 = 每帧都录） |
| `extraTag` | string | `""` | 标签，净化后拼到文件夹名后缀（如 `-combat`）并写入报告 `extraTag` |
| `captureCameraDetails` | bool | true | 每帧记录参与渲染的相机参数列表 `cameras` |
| `captureSceneSummary` | bool | true | 每帧记录场景 Renderer/光源/Canvas 汇总 `sceneSummary` |
| `captureGroupBreakdown` | bool | true | 每帧记录按 Shader / 材质聚合的 Top 组 |
| `topGroupCount` | int | 15 | `captureGroupBreakdown` 开启时每类保留的组数 |
| `rendererCacheRefreshFrames` | int | 30 | 全场景 `FindObjectsOfType` 缓存重扫间隔（单位：录制帧数，层级变化/切场景也会立即重扫） |
| `fullRendererSnapshotInterval` | int | 0 | 每 N 个录制帧生成一次 `rendererSnapshot` 全量物体明细；`0` = 不按周期生成 |
| `snapshotRenderersOnLastFrame` | bool | true | 录制结束时给最后一帧补一份 `rendererSnapshot`（若该帧还没有） |
| `includeSceneViewCameras` | bool | false | 是否把 SceneView 相机也算作有效渲染相机。默认 false：纯 SceneView 的 SRP 回调会被跳过，防止抢在 Game View 前消耗去重帧号 |
| `exportJson` | bool | true | 导出完整 JSON |
| `exportCsv` | bool | true | 导出逐帧 CSV（UTF-8 带 BOM，Excel 可直接打开） |
| `exportSummaryMarkdown` | bool | true | 导出 `-summary.md` 汇总 |
| `revealOutputFolder` | bool | false | 完成后自动在系统文件管理器（macOS Finder）中打开目录 |

## 2. `RenderDiagnosticsRecorder` 静态 API

命名空间：`JuiceZuneloCash.EditorTools.RenderDiagnostics`

- `static bool IsRecording`：是否正在录制
- `static bool Start(RenderCaptureConfig config = null)`：开始录制；若正在录制会先以 `replaced by new recording` 理由停掉旧录制并导出
- `static RenderCaptureReport StopAndExport(string reason = "manual stop")`：停止、补末帧快照、计算 `summary` 并导出文件；若未在录制则返回 `LastReport`
- `static string ReExportLastReport()`：把 `LastReport` 按原 config 再写一份新目录，返回新目录路径
- `static RenderCaptureReport LastReport`：最近一次停止后的报告（即使导出 IO 失败也保留在内存中）
- `static string LastExportedDirectory`：最近一次成功导出的完整目录绝对路径
- `static string LastStatusMessage`：可读状态文字
- `static event Action Updated`：每次采样或状态变化触发（窗口用来 Repaint）

菜单方法：`OpenWindow()`、`QuickStartMenu()`（10s）、`StopMenu()`。

跨域重载行为：开始录制时写入 `SessionState`（key 前缀 `JuiceZuneloCash.RenderDiagnostics.`）。进入 Play Mode 或编译重载后，若 `SessionState` 标记仍在，会等重载完成后以相同配置重新开启一段新的采集（`isResume=true`）。`Stop` 或达到停止条件时会清除该标记，不会误恢复。

## 3. 导出文件命名与顶层 JSON 字段

目录：`<outputDirectory>/<captureId>/`，其中 `captureId = yyyyMMdd-HHmmss[-extraTag]`。
文件名前缀 `baseName = "render-capture-" + captureId`：
- `baseName + ".json"`（UTF-8 无 BOM，`JsonUtility.ToJson(report, true)`）
- `baseName + ".csv"`（UTF-8 带 BOM）
- `baseName + "-summary.md"`（UTF-8 无 BOM）

顶层 JSON 字段：
- 元信息：`schemaVersion`(=1)、`captureId`、`startedAtLocalIso`、`endedAtLocalIso`、`wallDurationSeconds`（墙钟真实秒数）、`stopReason`、`extraTag`
- 环境快照：`unityVersion`、`buildTarget`、`isPlaying`、`activeSceneAtStart`、`graphicsDeviceName`、`graphicsDeviceType`、`graphicsMemorySizeMB`、`processorName`、`systemMemorySizeMB`、`colorSpace`、`qualityLevel`、`qualityLevelName`、`vSyncCount`、`targetFrameRate`、`screenWidth`、`screenHeight`、`renderPipelineAsset`、`srpBatcherEnabled`、`frameTimingStatsSupported`、`profilerEnabledDuringCapture`、`profilerNotes`
- 嵌套对象：`urpSettings`（URP Asset 快照，`active` 表示是否有 URP）、`config`（本次配置）、`summary`（汇总统计）、`frames`（逐帧记录数组）

## 4. `summary` 统计口径

- `frameCount` 为录制总帧数（包含第 0 帧）。
- `frameTimeMs` 相关的 `avgFrameTimeMs / minFrameTimeMs / p50 / p95 / p99 / maxFrameTimeMs / avgFps / minFps` 与 `cpuMainThreadMs / cpuRenderThreadMs / gpuFrameTimeMs` **排除第 0 帧**（第 0 帧的墙钟间隔来自录制开始前）。
- `avgFps = 1000 / avgFrameTimeMs`，`minFps = 1000 / maxFrameTimeMs`。
- 其余计数类均值（`avgDrawCalls`、`avgBatches`、`avgSetPassCalls`、`avgTriangles`、`avgVertices`、`avgShadowCasters`、`avgGcAllocBytes`、`avgVisibleRenderers`、`avgActiveCameras`）按全部录制帧平均。`minDrawCalls`/`maxDrawCalls`/`maxGcAllocBytes`/`maxVisibleRenderers` 同样覆盖所有帧。

## 5. 每帧 `frames[i]` 字段与单位

耗时/帧率：
- `frameIndex`（0 起录制序号）、`unityFrameCount`（`Time.frameCount`）、`renderedFrameCount`（`Time.renderedFrameCount`）
- `time`、`unscaledTime`（秒）、`realtimeSinceStartup`（秒）
- `frameTimeMs`（相邻两次录制记录的墙钟间隔 ms；第 0 帧为 `unscaledDeltaTimeMs`）、`fps`（`1000/frameTimeMs`）
- `deltaTimeMs`、`unscaledDeltaTimeMs`
- `cpuFrameTimeMs`、`cpuMainThreadMs`、`cpuRenderThreadMs`、`cpuPresentWaitMs`、`gpuFrameTimeMs`：来自 `FrameTimingManager`（单位 ms；若 `FrameTimingManager` 无数据则回退到 `ProfilerRecorder` 的 Internal 线程耗时计数器 ns/1e6，`cpuFrameTimeMs` 回退为 0）
- `gcAllocBytes`：`ProfilerRecorder` 的 `Scripts/GC Allocated In Frame` 的 `CurrentValue`（字节）

渲染统计（均来自 `UnityEditor.UnityStats`，单位次数/个数/字节）：
- `drawCalls`、`batches`、`setPassCalls`、`triangles`、`vertices`、`shadowCasters`
- `renderTexturesCount`、`renderTexturesBytes`、`usedTexturesCount`、`usedTexturesBytes`
- `staticBatches`、`dynamicBatches`、`instancedBatches`、`staticBatchedDrawCalls`、`dynamicBatchedDrawCalls`、`instancedBatchedDrawCalls`
- `renderTextureChanges`、`visibleSkinnedMeshesCounter`

内存与场景：
- `totalUsedMemoryBytes`（`Profiler.GetTotalAllocatedMemoryLong()`）、`monoUsedMemoryBytes`
- `isFullSnapshot`（该帧是否带全量 `rendererSnapshot`）、`activeScene`、`loadedSceneCount`、`renderedCameraCount`
- `cameras`（`CameraRenderInfo` 数组）：`name`、`tag`、`cameraType`、`depth`、`cullingMask`、`clearFlags`、`rect`、`pixelWidth`、`pixelHeight`、`orthographic`、`orthographicSize`、`fieldOfView`、`nearClipPlane`、`farClipPlane`、`allowHDR`、`allowMSAA`、`urpRenderType`、`urpRenderPostProcessing`、`urpAntialiasing`、`urpRenderShadows`、`urpRequiresDepthTexture`、`urpRequiresColorTexture`、`urpRendererType`、`urpCameraStackCount`、`position`（"x,y,z" 字符串）、`forward`
- `sceneSummary`：`cachedRendererCount`、`activeRendererCount`、`visibleRendererCount`、`visibleSkinnedMeshRenderers`、`visibleMeshRenderers`、`visibleSpriteRenderers`、`visibleParticleRenderers`、`visibleOtherRenderers`、`visibleShadowCastingRenderers`、`approxVisibleTriangles`（Mesh 三角形缓存求和 + 每个 SpriteRenderer 按 2 估算）、`activeLightCount`、`directionalLightCount`、`pointLightCount`、`spotLightCount`、`shadowCastingLightCount`、`activeCanvasCount`、`canvasRendererCount`
- `topShaderGroups` / `topMaterialGroups`：每项 `name`（材质组格式为 `材质名 [Shader名]`）、`rendererCount`（该组可见 Renderer 数）、`approxTriangles`
- `rendererSnapshot`（仅快照帧非 null）：每项 `instanceId`、`name`、`hierarchyPath`（`根/父/子`）、`rendererType`、`layer`、`layerName`、`activeInHierarchy`、`enabled`、`isVisible`、`position`、`boundsCenter`、`boundsSize`、`shadowCastingMode`、`receiveShadows`、`lightProbeUsage`、`meshName`、`approxTriangles`、`materials`（字符串数组：`材质名 | Shader名`）

注意：快照只收 `activeInHierarchy && enabled` 的 Renderer（不论 `isVisible` 与否，但记录了 `isVisible` 字段）；每帧 `sceneSummary` 与分组统计要求 `activeInHierarchy && enabled && isVisible`。

## 6. CSV 列（共 42 列）

按顺序：
`frameIndex, unityFrameCount, renderedFrameCount, time, unscaledTime, frameTimeMs, fps, deltaTimeMs, unscaledDeltaTimeMs, cpuFrameTimeMs, cpuMainThreadMs, cpuRenderThreadMs, cpuPresentWaitMs, gpuFrameTimeMs, gcAllocBytes, drawCalls, batches, setPassCalls, triangles, vertices, shadowCasters, renderTexturesCount, renderTexturesBytes, usedTexturesCount, usedTexturesBytes, staticBatches, dynamicBatches, instancedBatches, staticBatchedDrawCalls, dynamicBatchedDrawCalls, instancedBatchedDrawCalls, renderTextureChanges, visibleSkinnedMeshesCounter, totalUsedMemoryBytes, monoUsedMemoryBytes, renderedCameraCount, visibleRendererCount, activeRendererCount, approxVisibleTriangles, activeLightCount, activeCanvasCount, isFullSnapshot`

CSV 浮点数使用 InvariantCulture 格式化到最多 3 位小数，布尔 `isFullSnapshot` 输出为 `1`/`0`。CSV 不包含相机明细、分组或快照明细，那些只在 JSON 里。
