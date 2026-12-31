using System;
using System.Collections.Generic;
using System.Globalization;
using Unity.Profiling;
using UnityEditor;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace JuiceZuneloCash.EditorTools.RenderDiagnostics
{
    /// <summary>
    /// Collects per-rendered-frame statistics and scene breakdown. Driven by
    /// RenderDiagnosticsRecorder, normally hooked to RenderPipelineManager.endFrameRendering.
    /// </summary>
    public sealed class RenderCaptureSession : IDisposable
    {
        private struct CounterSlot
        {
            public string key;
            public ProfilerRecorder recorder;
        }

        private const int CounterCpuMain = 0;
        private const int CounterCpuRender = 1;
        private const int CounterGpu = 2;
        private const int CounterGcAllocInFrame = 3;
        private readonly CounterSlot[] _counters = new CounterSlot[4];
        private readonly FrameTiming[] _timings = new FrameTiming[4];
        private readonly Dictionary<int, long> _rendererTriangleCache = new Dictionary<int, long>();
        private readonly Dictionary<string, GroupAccumulator> _shaderGroups = new Dictionary<string, GroupAccumulator>();
        private readonly Dictionary<string, GroupAccumulator> _materialGroups = new Dictionary<string, GroupAccumulator>();

        private sealed class GroupAccumulator
        {
            public int rendererCount;
            public long triangles;
        }

        private Renderer[] _cachedRenderers = Array.Empty<Renderer>();
        private Light[] _cachedLights = Array.Empty<Light>();
        private Canvas[] _cachedCanvases = Array.Empty<Canvas>();
        private CanvasRenderer[] _cachedCanvasRenderers = Array.Empty<CanvasRenderer>();
        private int _lastCacheRefreshRenderedFrame = int.MinValue;
        private int _lastRecordedRenderedFrameCount = -1;
        private int _lastSeenRenderedFrameCount = -1;
        private int _observedUniqueFrames;
        private double _startEditorTime;
        private bool _hierarchyDirty = true;
        private int _sceneHandle;
        private bool _oldFrameTimingStatsEnabled;
        private bool _disposed;

        public RenderCaptureReport Report { get; }
        public bool IsDisposed => _disposed;

        public RenderCaptureSession(RenderCaptureConfig config, string captureId)
        {
            Report = new RenderCaptureReport
            {
                captureId = captureId,
                startedAtLocalIso = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss.fffzzz"),
                config = config.Clone(),
                extraTag = config.extraTag
            };

            Scene active = SceneManager.GetActiveScene();
            _sceneHandle = active.handle;
            Report.unityVersion = Application.unityVersion;
            Report.buildTarget = EditorUserBuildSettings.activeBuildTarget.ToString();
            Report.isPlaying = Application.isPlaying;
            Report.activeSceneAtStart = active.name;
            Report.graphicsDeviceName = SystemInfo.graphicsDeviceName;
            Report.graphicsDeviceType = SystemInfo.graphicsDeviceType.ToString();
            Report.graphicsMemorySizeMB = SystemInfo.graphicsMemorySize;
            Report.processorName = SystemInfo.processorType;
            Report.systemMemorySizeMB = SystemInfo.systemMemorySize;
            Report.colorSpace = QualitySettings.activeColorSpace.ToString();
            Report.qualityLevel = QualitySettings.GetQualityLevel();
            Report.qualityLevelName = QualitySettings.names.Length > Report.qualityLevel
                ? QualitySettings.names[Report.qualityLevel] : Report.qualityLevel.ToString();
            Report.vSyncCount = QualitySettings.vSyncCount;
            Report.targetFrameRate = Application.targetFrameRate;
            Report.screenWidth = Screen.width;
            Report.screenHeight = Screen.height;
            Report.renderPipelineAsset = GraphicsSettings.currentRenderPipeline != null
                ? GraphicsSettings.currentRenderPipeline.GetType().FullName + " (" + GraphicsSettings.currentRenderPipeline.name + ")"
                : "Built-in";
            Report.srpBatcherEnabled = GraphicsSettings.useScriptableRenderPipelineBatching;
            Report.frameTimingStatsSupported = FrameTimingManager.IsFeatureEnabled();
            Report.profilerEnabledDuringCapture = Profiler.enabled;
            Report.profilerNotes = "Draw calls, batches, triangles and render texture stats come from UnityEditor.UnityStats (same source as the Game View Stats panel; reflects last completed game frame in Editor). FrameTiming values are ms; Internal fallback thread counters are ns converted to ms. GC alloc uses Scripts/GC Allocated In Frame CurrentValue. approxVisibleTriangles estimates 2 triangles per SpriteRenderer quad.";

            Report.urpSettings = CaptureUrpSettings();

            _oldFrameTimingStatsEnabled = UnityEditor.PlayerSettings.enableFrameTimingStats;
            if (!_oldFrameTimingStatsEnabled)
            {
                UnityEditor.PlayerSettings.enableFrameTimingStats = true;
                FrameTimingManager.CaptureFrameTimings();
            }

            _startEditorTime = EditorApplication.timeSinceStartup;
            InitCounters();
            EditorApplication.hierarchyChanged += OnHierarchyChanged;
        }

        private static UrpSettingsSnapshot CaptureUrpSettings()
        {
            UrpSettingsSnapshot s = new UrpSettingsSnapshot();
            UniversalRenderPipelineAsset urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset
                                               ?? UniversalRenderPipeline.asset;
            if (urp == null)
                return s;

            s.active = true;
            s.assetName = urp.name;
            s.renderScale = urp.renderScale;
            s.msaaSampleCount = urp.msaaSampleCount;
            s.supportsHDR = urp.supportsHDR;
            s.supportsCameraDepthTexture = urp.supportsCameraDepthTexture;
            s.supportsCameraOpaqueTexture = urp.supportsCameraOpaqueTexture;
            s.shadowDistance = urp.shadowDistance;
            s.shadowCascadeCount = urp.shadowCascadeCount;
            s.supportsMainLightShadows = urp.supportsMainLightShadows;
            s.supportsAdditionalLightShadows = urp.supportsAdditionalLightShadows;
            s.supportsSoftShadows = urp.supportsSoftShadows;
            s.additionalLightsRenderingMode = urp.additionalLightsRenderingMode.ToString();
            return s;
        }

        private void InitCounters()
        {
            SetCounter(CounterCpuMain, ProfilerCategory.Internal, "CPU Main Thread Frame Time");
            SetCounter(CounterCpuRender, ProfilerCategory.Internal, "CPU Render Thread Frame Time");
            SetCounter(CounterGpu, ProfilerCategory.Internal, "GPU Frame Time");
            SetCounter(CounterGcAllocInFrame, ProfilerCategory.Scripts, "GC Allocated In Frame");
        }

        private void SetCounter(int index, ProfilerCategory category, string name)
        {
            ProfilerRecorder r = new ProfilerRecorder(category, name, 8);
            _counters[index] = new CounterSlot { key = name, recorder = r };
        }

        private void OnHierarchyChanged()
        {
            _hierarchyDirty = true;
        }

        /// <summary>
        /// Returns true when a frame was recorded.
        /// </summary>
        public bool TryCaptureFrame(Camera[] renderedCameras)
        {
            if (_disposed)
                return false;

            int renderedFrameCount = Time.renderedFrameCount;
            if (renderedFrameCount == _lastRecordedRenderedFrameCount || renderedFrameCount == _lastSeenRenderedFrameCount)
                return false;

            Camera[] effectiveCameras = FilterCameras(renderedCameras);
            if (effectiveCameras.Length == 0)
                return false;

            _lastSeenRenderedFrameCount = renderedFrameCount;
            _observedUniqueFrames++;
            if ((_observedUniqueFrames - 1) % Report.config.captureEveryNFrames != 0)
            {
                _lastRecordedRenderedFrameCount = renderedFrameCount;
                return false;
            }

            _lastRecordedRenderedFrameCount = renderedFrameCount;

            RefreshCachesIfNeeded();

            FrameRenderRecord rec = new FrameRenderRecord
            {
                frameIndex = Report.frames.Count,
                unityFrameCount = Time.frameCount,
                renderedFrameCount = renderedFrameCount,
                time = Time.time,
                unscaledTime = Time.unscaledTime,
                realtimeSinceStartup = Time.realtimeSinceStartup,
                deltaTimeMs = Time.deltaTime * 1000f,
                unscaledDeltaTimeMs = Time.unscaledDeltaTime * 1000f
            };

            if (Report.frames.Count > 0)
                rec.frameTimeMs = Math.Max(0.0, (Time.realtimeSinceStartup - Report.frames[Report.frames.Count - 1].realtimeSinceStartup) * 1000.0);
            else
                rec.frameTimeMs = rec.unscaledDeltaTimeMs;
            rec.fps = rec.frameTimeMs > 1e-4 ? 1000.0 / rec.frameTimeMs : 0.0;

            CaptureTimingMetrics(rec);
            CaptureCounterMetrics(rec);

            rec.totalUsedMemoryBytes = Profiler.GetTotalAllocatedMemoryLong();
            rec.monoUsedMemoryBytes = Profiler.GetMonoUsedSizeLong();

            rec.activeScene = SceneManager.GetActiveScene().name;
            rec.loadedSceneCount = SceneManager.sceneCount;
            rec.renderedCameraCount = effectiveCameras.Length;

            if (Report.config.captureCameraDetails)
            {
                rec.cameras = new List<CameraRenderInfo>(effectiveCameras.Length);
                foreach (Camera cam in effectiveCameras)
                    rec.cameras.Add(BuildCameraInfo(cam));
            }

            CaptureSceneStats(rec);

            Report.frames.Add(rec);
            return true;
        }

        private Camera[] FilterCameras(Camera[] renderedCameras)
        {
            List<Camera> source = new List<Camera>();
            if (renderedCameras != null && renderedCameras.Length > 0)
            {
                foreach (Camera cam in renderedCameras)
                {
                    if (cam == null || !cam.enabled) continue;
                    if (!Report.config.includeSceneViewCameras && cam.cameraType == CameraType.SceneView) continue;
                    source.Add(cam);
                }
            }
            else
            {
                foreach (Camera cam in Camera.allCameras)
                {
                    if (cam == null || !cam.enabled) continue;
                    if (!Report.config.includeSceneViewCameras && cam.cameraType == CameraType.SceneView) continue;
                    source.Add(cam);
                }
            }
            return source.ToArray();
        }

        private void CaptureTimingMetrics(FrameRenderRecord rec)
        {
            FrameTimingManager.CaptureFrameTimings();
            uint count = FrameTimingManager.GetLatestTimings(1, _timings);
            bool hasFrameTiming = count > 0 && (_timings[0].cpuMainThreadFrameTime > 0 || _timings[0].cpuFrameTime > 0);
            if (hasFrameTiming)
            {
                FrameTiming ft = _timings[0];
                rec.cpuFrameTimeMs = ft.cpuFrameTime;
                rec.cpuMainThreadMs = ft.cpuMainThreadFrameTime;
                rec.cpuRenderThreadMs = ft.cpuRenderThreadFrameTime;
                rec.cpuPresentWaitMs = ft.cpuMainThreadPresentWaitTime;
                rec.gpuFrameTimeMs = ft.gpuFrameTime;
            }
            else
            {
                rec.cpuMainThreadMs = ReadTimeCounterNs(CounterCpuMain) / 1000000.0;
                rec.cpuRenderThreadMs = ReadTimeCounterNs(CounterCpuRender) / 1000000.0;
                rec.gpuFrameTimeMs = ReadTimeCounterNs(CounterGpu) / 1000000.0;
            }
        }

        private void CaptureCounterMetrics(FrameRenderRecord rec)
        {
            rec.drawCalls = UnityStats.drawCalls;
            rec.batches = UnityStats.batches;
            rec.setPassCalls = UnityStats.setPassCalls;
            rec.triangles = UnityStats.triangles;
            rec.vertices = UnityStats.vertices;
            rec.shadowCasters = UnityStats.shadowCasters;
            rec.renderTexturesCount = UnityStats.renderTextureCount;
            rec.renderTexturesBytes = UnityStats.renderTextureBytes;
            rec.usedTexturesCount = UnityStats.usedTextureCount;
            rec.usedTexturesBytes = UnityStats.usedTextureMemorySize;
            rec.staticBatches = UnityStats.staticBatches;
            rec.dynamicBatches = UnityStats.dynamicBatches;
            rec.instancedBatches = UnityStats.instancedBatches;
            rec.staticBatchedDrawCalls = UnityStats.staticBatchedDrawCalls;
            rec.dynamicBatchedDrawCalls = UnityStats.dynamicBatchedDrawCalls;
            rec.instancedBatchedDrawCalls = UnityStats.instancedBatchedDrawCalls;
            rec.renderTextureChanges = UnityStats.renderTextureChanges;
            rec.visibleSkinnedMeshesCounter = UnityStats.visibleSkinnedMeshes;

            CounterSlot gc = _counters[CounterGcAllocInFrame];
            if (gc.recorder.Valid)
                rec.gcAllocBytes = gc.recorder.CurrentValue;
        }

        private double ReadTimeCounterNs(int i)
        {
            CounterSlot slot = _counters[i];
            if (!slot.recorder.Valid) return 0.0;
            if (slot.recorder.Count > 0) return slot.recorder.LastValue;
            return slot.recorder.CurrentValue;
        }

        private void RefreshCachesIfNeeded()
        {
            Scene active = SceneManager.GetActiveScene();
            int refreshSpan = Mathf.Max(1, Report.config.rendererCacheRefreshFrames * Report.config.captureEveryNFrames);
            bool cacheDue = Time.renderedFrameCount - _lastCacheRefreshRenderedFrame >= refreshSpan;
            if (!_hierarchyDirty && !cacheDue && active.handle == _sceneHandle)
                return;

            _cachedRenderers = UnityEngine.Object.FindObjectsOfType<Renderer>();
            _cachedLights = UnityEngine.Object.FindObjectsOfType<Light>();
            _cachedCanvases = UnityEngine.Object.FindObjectsOfType<Canvas>();
            _cachedCanvasRenderers = UnityEngine.Object.FindObjectsOfType<CanvasRenderer>();
            _lastCacheRefreshRenderedFrame = Time.renderedFrameCount;
            _hierarchyDirty = false;
            _sceneHandle = active.handle;
            _rendererTriangleCache.Clear();
        }

        private void CaptureSceneStats(FrameRenderRecord rec)
        {
            if (!Report.config.captureSceneSummary && !Report.config.captureGroupBreakdown
                && Report.config.fullRendererSnapshotInterval <= 0 && !Report.config.snapshotRenderersOnLastFrame)
                return;

            SceneRenderSummary summary = new SceneRenderSummary { cachedRendererCount = _cachedRenderers.Length };
            bool needGroups = Report.config.captureGroupBreakdown && Report.config.topGroupCount > 0;
            if (needGroups)
            {
                _shaderGroups.Clear();
                _materialGroups.Clear();
            }

            bool snapshotThisFrame = ShouldTakeSnapshot(rec.frameIndex);
            List<RendererDetailRecord> snapshot = snapshotThisFrame ? new List<RendererDetailRecord>() : null;

            foreach (Renderer r in _cachedRenderers)
            {
                if (r == null) continue;
                bool active = r.gameObject.activeInHierarchy;
                if (active) summary.activeRendererCount++;
                if (!active || !r.enabled || !r.isVisible) continue;

                summary.visibleRendererCount++;
                if (r.shadowCastingMode != ShadowCastingMode.Off)
                    summary.visibleShadowCastingRenderers++;

                long tris = EstimateTriangles(r);
                summary.approxVisibleTriangles += tris;

                if (r is SkinnedMeshRenderer) summary.visibleSkinnedMeshRenderers++;
                else if (r is MeshRenderer) summary.visibleMeshRenderers++;
                else if (r is SpriteRenderer) summary.visibleSpriteRenderers++;
                else if (r is ParticleSystemRenderer) summary.visibleParticleRenderers++;
                else summary.visibleOtherRenderers++;

                if (needGroups)
                {
                    Material sharedMat = r.sharedMaterial;
                    string shaderName = sharedMat != null && sharedMat.shader != null ? sharedMat.shader.name : "<no material>";
                    string matName = sharedMat != null ? sharedMat.name + " [" + shaderName + "]" : "<no material>";
                    AccumulateGroup(_shaderGroups, shaderName, tris);
                    AccumulateGroup(_materialGroups, matName, tris);
                }

                if (snapshotThisFrame)
                    snapshot.Add(BuildRendererDetail(r, tris));
            }

            foreach (Light l in _cachedLights)
            {
                if (l == null || !l.enabled || !l.gameObject.activeInHierarchy) continue;
                summary.activeLightCount++;
                if (l.type == LightType.Directional) summary.directionalLightCount++;
                else if (l.type == LightType.Point) summary.pointLightCount++;
                else if (l.type == LightType.Spot) summary.spotLightCount++;
                if (l.shadows != LightShadows.None) summary.shadowCastingLightCount++;
            }

            foreach (Canvas c in _cachedCanvases)
            {
                if (c != null && c.enabled && c.gameObject.activeInHierarchy)
                    summary.activeCanvasCount++;
            }

            foreach (CanvasRenderer cr in _cachedCanvasRenderers)
            {
                if (cr != null && cr.gameObject.activeInHierarchy)
                    summary.canvasRendererCount++;
            }

            if (Report.config.captureSceneSummary)
                rec.sceneSummary = summary;
            if (needGroups)
            {
                rec.topShaderGroups = TopGroups(_shaderGroups, Report.config.topGroupCount);
                rec.topMaterialGroups = TopGroups(_materialGroups, Report.config.topGroupCount);
            }
            if (snapshotThisFrame)
            {
                rec.isFullSnapshot = true;
                rec.rendererSnapshot = snapshot;
            }
        }

        private bool ShouldTakeSnapshot(int frameIndex)
        {
            int interval = Report.config.fullRendererSnapshotInterval;
            return interval > 0 && frameIndex % interval == 0;
        }

        public void EnsureLastFrameSnapshot()
        {
            if (Report.frames.Count == 0 || !Report.config.snapshotRenderersOnLastFrame)
                return;
            FrameRenderRecord last = Report.frames[Report.frames.Count - 1];
            if (last.rendererSnapshot != null)
                return;

            RefreshCachesIfNeeded();
            List<RendererDetailRecord> snapshot = new List<RendererDetailRecord>();
            foreach (Renderer r in _cachedRenderers)
            {
                if (r == null || !r.gameObject.activeInHierarchy || !r.enabled) continue;
                snapshot.Add(BuildRendererDetail(r, EstimateTriangles(r)));
            }
            last.rendererSnapshot = snapshot;
            last.isFullSnapshot = true;
        }

        private static void AccumulateGroup(Dictionary<string, GroupAccumulator> dict, string name, long triangles)
        {
            GroupAccumulator acc;
            if (!dict.TryGetValue(name, out acc))
            {
                acc = new GroupAccumulator();
                dict[name] = acc;
            }
            acc.rendererCount++;
            acc.triangles += triangles;
        }

        private static List<RendererGroupStat> TopGroups(Dictionary<string, GroupAccumulator> dict, int topCount)
        {
            List<KeyValuePair<string, GroupAccumulator>> list = new List<KeyValuePair<string, GroupAccumulator>>(dict);
            list.Sort((a, b) =>
            {
                int cmp = b.Value.rendererCount.CompareTo(a.Value.rendererCount);
                return cmp != 0 ? cmp : b.Value.triangles.CompareTo(a.Value.triangles);
            });
            List<RendererGroupStat> result = new List<RendererGroupStat>();
            int limit = Mathf.Min(topCount, list.Count);
            for (int i = 0; i < limit; i++)
            {
                result.Add(new RendererGroupStat
                {
                    name = list[i].Key,
                    rendererCount = list[i].Value.rendererCount,
                    approxTriangles = list[i].Value.triangles
                });
            }
            return result;
        }

        private long EstimateTriangles(Renderer r)
        {
            int rendererId = r.GetInstanceID();
            long cached;
            if (_rendererTriangleCache.TryGetValue(rendererId, out cached))
                return cached;

            Mesh mesh = null;
            MeshRenderer mr = r as MeshRenderer;
            if (mr != null)
            {
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (mf != null) mesh = mf.sharedMesh;
            }
            else if (r is SkinnedMeshRenderer smr)
            {
                mesh = smr.sharedMesh;
            }

            long tris = 0;
            if (mesh != null)
            {
                for (int s = 0; s < mesh.subMeshCount; s++)
                    tris += (long)(mesh.GetIndexCount(s) / 3);
            }
            else if (r is SpriteRenderer)
            {
                tris = 2;
            }
            _rendererTriangleCache[rendererId] = tris;
            return tris;
        }

        private static RendererDetailRecord BuildRendererDetail(Renderer r, long tris)
        {
            Material[] mats = r.sharedMaterials;
            string[] matInfos = new string[mats.Length];
            for (int i = 0; i < mats.Length; i++)
            {
                Material m = mats[i];
                matInfos[i] = m != null
                    ? m.name + " | " + (m.shader != null ? m.shader.name : "<no shader>")
                    : "<null>";
            }

            Mesh mesh = null;
            MeshRenderer mr = r as MeshRenderer;
            if (mr != null)
            {
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (mf != null) mesh = mf.sharedMesh;
            }
            else if (r is SkinnedMeshRenderer smr) mesh = smr.sharedMesh;

            return new RendererDetailRecord
            {
                instanceId = r.GetInstanceID(),
                name = r.name,
                hierarchyPath = BuildHierarchyPath(r.transform),
                rendererType = r.GetType().Name,
                layer = r.gameObject.layer,
                layerName = LayerMask.LayerToName(r.gameObject.layer),
                activeInHierarchy = r.gameObject.activeInHierarchy,
                enabled = r.enabled,
                isVisible = r.isVisible,
                position = FormatVector(r.transform.position),
                boundsCenter = FormatVector(r.bounds.center),
                boundsSize = FormatVector(r.bounds.size),
                shadowCastingMode = r.shadowCastingMode.ToString(),
                receiveShadows = r.receiveShadows,
                lightProbeUsage = r.lightProbeUsage.ToString(),
                meshName = mesh != null ? mesh.name : null,
                approxTriangles = tris,
                materials = matInfos
            };
        }

        private static CameraRenderInfo BuildCameraInfo(Camera cam)
        {
            CameraRenderInfo info = new CameraRenderInfo
            {
                instanceId = cam.GetInstanceID(),
                name = cam.name,
                tag = cam.tag,
                cameraType = cam.cameraType.ToString(),
                depth = cam.depth,
                cullingMask = cam.cullingMask,
                clearFlags = cam.clearFlags.ToString(),
                rect = string.Format(CultureInfo.InvariantCulture, "{0:0.###},{1:0.###},{2:0.###},{3:0.###}", cam.rect.x, cam.rect.y, cam.rect.width, cam.rect.height),
                pixelWidth = cam.pixelWidth,
                pixelHeight = cam.pixelHeight,
                orthographic = cam.orthographic,
                orthographicSize = cam.orthographicSize,
                fieldOfView = cam.fieldOfView,
                nearClipPlane = cam.nearClipPlane,
                farClipPlane = cam.farClipPlane,
                allowHDR = cam.allowHDR,
                allowMSAA = cam.allowMSAA,
                position = FormatVector(cam.transform.position),
                forward = FormatVector(cam.transform.forward)
            };

            UniversalAdditionalCameraData urpData = cam.GetComponent<UniversalAdditionalCameraData>();
            if (urpData != null)
            {
                info.isUrpAdditionalDataPresent = true;
                info.urpRenderType = urpData.renderType.ToString();
                info.urpRenderPostProcessing = urpData.renderPostProcessing;
                info.urpAntialiasing = urpData.antialiasing.ToString();
                info.urpRenderShadows = urpData.renderShadows;
                info.urpRequiresDepthTexture = urpData.requiresDepthTexture;
                info.urpRequiresColorTexture = urpData.requiresColorTexture;
                info.urpRendererType = urpData.scriptableRenderer != null ? urpData.scriptableRenderer.GetType().Name : null;
                info.urpCameraStackCount = urpData.renderType == CameraRenderType.Base && urpData.cameraStack != null
                    ? urpData.cameraStack.Count : 0;
            }
            return info;
        }

        private static string FormatVector(Vector3 v)
        {
            return string.Format(CultureInfo.InvariantCulture, "{0:0.###},{1:0.###},{2:0.###}", v.x, v.y, v.z);
        }

        private static string BuildHierarchyPath(Transform t)
        {
            string path = t.name;
            while (t.parent != null)
            {
                t = t.parent;
                path = t.name + "/" + path;
            }
            return path;
        }

        public void Finish(string stopReason)
        {
            EnsureLastFrameSnapshot();
            Report.stopReason = stopReason;
            Report.endedAtLocalIso = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss.fffzzz");
            Report.wallDurationSeconds = Math.Max(0, EditorApplication.timeSinceStartup - _startEditorTime);
            Report.summary = RenderCaptureStats.ComputeSummary(Report.frames);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            EditorApplication.hierarchyChanged -= OnHierarchyChanged;
            foreach (CounterSlot slot in _counters)
            {
                slot.recorder.Dispose();
            }
            UnityEditor.PlayerSettings.enableFrameTimingStats = _oldFrameTimingStatsEnabled;
        }
    }
}
