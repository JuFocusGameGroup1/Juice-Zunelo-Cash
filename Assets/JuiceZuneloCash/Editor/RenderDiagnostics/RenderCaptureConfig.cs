using System;
using UnityEngine;

namespace JuiceZuneloCash.EditorTools.RenderDiagnostics
{
    [Serializable]
    public sealed class RenderCaptureConfig
    {
        public string outputDirectory = "Artifacts/RenderDiagnostics";
        public float durationSeconds = 10f;
        public int maxRecordedFrames;
        public int captureEveryNFrames = 1;
        public bool captureCameraDetails = true;
        public bool captureSceneSummary = true;
        public bool captureGroupBreakdown = true;
        public int topGroupCount = 15;
        public int rendererCacheRefreshFrames = 30;
        public int fullRendererSnapshotInterval;
        public bool snapshotRenderersOnLastFrame = true;
        public bool includeSceneViewCameras;
        public bool exportJson = true;
        public bool exportCsv = true;
        public bool exportSummaryMarkdown = true;
        public bool revealOutputFolder;
        public string extraTag = "";

        public static RenderCaptureConfig CreateDefault()
        {
            return new RenderCaptureConfig
            {
                outputDirectory = DefaultOutputDirectory()
            };
        }

        public static string DefaultOutputDirectory()
        {
            string root = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, ".."));
            return System.IO.Path.Combine(root, "Artifacts", "RenderDiagnostics");
        }

        public RenderCaptureConfig Clone()
        {
            return JsonUtility.FromJson<RenderCaptureConfig>(JsonUtility.ToJson(this));
        }

        public void Sanitize()
        {
            durationSeconds = Mathf.Max(0f, durationSeconds);
            maxRecordedFrames = Mathf.Max(0, maxRecordedFrames);
            captureEveryNFrames = Mathf.Max(1, captureEveryNFrames);
            topGroupCount = Mathf.Max(0, topGroupCount);
            rendererCacheRefreshFrames = Mathf.Max(1, rendererCacheRefreshFrames);
            fullRendererSnapshotInterval = Mathf.Max(0, fullRendererSnapshotInterval);
            if (string.IsNullOrWhiteSpace(outputDirectory))
                outputDirectory = DefaultOutputDirectory();
        }
    }
}
