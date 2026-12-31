using System;
using System.Collections.Generic;

namespace JuiceZuneloCash.EditorTools.RenderDiagnostics
{
    [Serializable]
    public sealed class RenderCaptureReport
    {
        public int schemaVersion = 1;
        public string captureId;
        public string startedAtLocalIso;
        public string endedAtLocalIso;
        public double wallDurationSeconds;
        public string stopReason;
        public string extraTag;

        public string unityVersion;
        public string buildTarget;
        public bool isPlaying;
        public string activeSceneAtStart;
        public string graphicsDeviceName;
        public string graphicsDeviceType;
        public int graphicsMemorySizeMB;
        public string processorName;
        public int systemMemorySizeMB;
        public string colorSpace;
        public int qualityLevel;
        public string qualityLevelName;
        public int vSyncCount;
        public int targetFrameRate;
        public int screenWidth;
        public int screenHeight;
        public string renderPipelineAsset;
        public bool srpBatcherEnabled;
        public bool frameTimingStatsSupported;
        public bool profilerEnabledDuringCapture;
        public string profilerNotes;

        public UrpSettingsSnapshot urpSettings;
        public RenderCaptureConfig config;
        public CaptureSummaryStats summary;
        public List<FrameRenderRecord> frames = new List<FrameRenderRecord>();
    }

    [Serializable]
    public sealed class UrpSettingsSnapshot
    {
        public bool active;
        public string assetName;
        public float renderScale;
        public int msaaSampleCount;
        public bool supportsHDR;
        public bool supportsCameraDepthTexture;
        public bool supportsCameraOpaqueTexture;
        public float shadowDistance;
        public int shadowCascadeCount;
        public bool supportsMainLightShadows;
        public bool supportsAdditionalLightShadows;
        public bool supportsSoftShadows;
        public string additionalLightsRenderingMode;
    }

    [Serializable]
    public sealed class CaptureSummaryStats
    {
        public int frameCount;
        public double avgFps;
        public double minFps;
        public double avgFrameTimeMs;
        public double minFrameTimeMs;
        public double p50FrameTimeMs;
        public double p95FrameTimeMs;
        public double p99FrameTimeMs;
        public double maxFrameTimeMs;
        public double avgCpuMainThreadMs;
        public double avgCpuRenderThreadMs;
        public double avgGpuFrameTimeMs;
        public double avgDrawCalls;
        public long minDrawCalls;
        public long maxDrawCalls;
        public double avgBatches;
        public double avgSetPassCalls;
        public double avgTriangles;
        public double avgVertices;
        public double avgShadowCasters;
        public double avgGcAllocBytes;
        public long maxGcAllocBytes;
        public double avgVisibleRenderers;
        public int maxVisibleRenderers;
        public double avgActiveCameras;
    }

    [Serializable]
    public sealed class FrameRenderRecord
    {
        public int frameIndex;
        public int unityFrameCount;
        public int renderedFrameCount;
        public float time;
        public float unscaledTime;
        public double realtimeSinceStartup;
        public double frameTimeMs;
        public float deltaTimeMs;
        public float unscaledDeltaTimeMs;
        public double fps;
        public double cpuFrameTimeMs;
        public double cpuMainThreadMs;
        public double cpuRenderThreadMs;
        public double cpuPresentWaitMs;
        public double gpuFrameTimeMs;
        public long gcAllocBytes;

        public long drawCalls;
        public long batches;
        public long setPassCalls;
        public long triangles;
        public long vertices;
        public long shadowCasters;
        public long renderTexturesCount;
        public long renderTexturesBytes;
        public long usedTexturesCount;
        public long usedTexturesBytes;
        public long staticBatches;
        public long dynamicBatches;
        public long instancedBatches;
        public long staticBatchedDrawCalls;
        public long dynamicBatchedDrawCalls;
        public long instancedBatchedDrawCalls;
        public long renderTextureChanges;
        public long visibleSkinnedMeshesCounter;

        public long totalUsedMemoryBytes;
        public long monoUsedMemoryBytes;

        public bool isFullSnapshot;
        public string activeScene;
        public int loadedSceneCount;
        public int renderedCameraCount;
        public List<CameraRenderInfo> cameras;

        public SceneRenderSummary sceneSummary;
        public List<RendererGroupStat> topShaderGroups;
        public List<RendererGroupStat> topMaterialGroups;
        public List<RendererDetailRecord> rendererSnapshot;
    }

    [Serializable]
    public sealed class CameraRenderInfo
    {
        public int instanceId;
        public string name;
        public string tag;
        public string cameraType;
        public float depth;
        public int cullingMask;
        public string clearFlags;
        public string rect;
        public int pixelWidth;
        public int pixelHeight;
        public bool orthographic;
        public float orthographicSize;
        public float fieldOfView;
        public float nearClipPlane;
        public float farClipPlane;
        public bool allowHDR;
        public bool allowMSAA;
        public bool isUrpAdditionalDataPresent;
        public string urpRenderType;
        public bool urpRenderPostProcessing;
        public string urpAntialiasing;
        public bool urpRenderShadows;
        public bool urpRequiresDepthTexture;
        public bool urpRequiresColorTexture;
        public string urpRendererType;
        public int urpCameraStackCount;
        public string position;
        public string forward;
    }

    [Serializable]
    public sealed class SceneRenderSummary
    {
        public int cachedRendererCount;
        public int activeRendererCount;
        public int visibleRendererCount;
        public int visibleSkinnedMeshRenderers;
        public int visibleMeshRenderers;
        public int visibleSpriteRenderers;
        public int visibleParticleRenderers;
        public int visibleOtherRenderers;
        public int visibleShadowCastingRenderers;
        public long approxVisibleTriangles;
        public int activeLightCount;
        public int directionalLightCount;
        public int pointLightCount;
        public int spotLightCount;
        public int shadowCastingLightCount;
        public int activeCanvasCount;
        public int canvasRendererCount;
    }

    [Serializable]
    public sealed class RendererGroupStat
    {
        public string name;
        public int rendererCount;
        public long approxTriangles;
    }

    [Serializable]
    public sealed class RendererDetailRecord
    {
        public int instanceId;
        public string name;
        public string hierarchyPath;
        public string rendererType;
        public int layer;
        public string layerName;
        public bool activeInHierarchy;
        public bool enabled;
        public bool isVisible;
        public string position;
        public string boundsCenter;
        public string boundsSize;
        public string shadowCastingMode;
        public bool receiveShadows;
        public string lightProbeUsage;
        public string meshName;
        public long approxTriangles;
        public string[] materials;
    }
}
