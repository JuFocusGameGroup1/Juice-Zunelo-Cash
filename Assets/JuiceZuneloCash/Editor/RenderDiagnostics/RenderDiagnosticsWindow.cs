using System.IO;
using UnityEditor;
using UnityEngine;

namespace JuiceZuneloCash.EditorTools.RenderDiagnostics
{
    public sealed class RenderDiagnosticsWindow : EditorWindow
    {
        [SerializeField] private string _configJson;
        private RenderCaptureConfig _config;
        private Vector2 _scroll;
        private string _lastSummaryText;

        [MenuItem("Tools/Render Diagnostics/Recorder Window", false, 0)]
        public static void OpenWindowFromToolsMenu()
        {
            OpenWindow();
        }

        [MenuItem("Juice Zunelo Cash/Render Diagnostics Recorder", false, 60)]
        public static void OpenWindow()
        {
            RenderDiagnosticsWindow window = GetWindow<RenderDiagnosticsWindow>();
            window.titleContent = new GUIContent("Render Recorder");
            window.minSize = new Vector2(420, 560);
            window.Show();
        }

        private void OnEnable()
        {
            titleContent = new GUIContent("Render Recorder");
            if (_config == null)
                _config = LoadConfig();
            RenderDiagnosticsRecorder.Updated += OnRecorderUpdated;
        }

        private void OnDisable()
        {
            RenderDiagnosticsRecorder.Updated -= OnRecorderUpdated;
            if (_config != null)
                _configJson = JsonUtility.ToJson(_config);
        }

        private RenderCaptureConfig LoadConfig()
        {
            if (!string.IsNullOrEmpty(_configJson))
            {
                try
                {
                    RenderCaptureConfig cfg = JsonUtility.FromJson<RenderCaptureConfig>(_configJson);
                    if (cfg != null) return cfg;
                }
                catch { /* fall back to defaults */ }
            }
            return RenderCaptureConfig.CreateDefault();
        }

        private void OnRecorderUpdated()
        {
            Repaint();
        }

        private void OnGUI()
        {
            if (_config == null)
                _config = LoadConfig();

            bool recording = RenderDiagnosticsRecorder.IsRecording;

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                GUILayout.Label("Per-Frame Render Capture", EditorStyles.boldLabel);
                string stateLabel = recording
                    ? $"RECORDING — {RenderDiagnosticsRecorder.CurrentSession.Report.frames.Count} frames"
                    : "Idle";
                EditorGUILayout.LabelField("Status", stateLabel);
                EditorGUILayout.LabelField("Mode", Application.isPlaying ? $"Play Mode (frame {Time.frameCount})" : "Edit Mode");
                if (recording)
                {
                    RenderCaptureReport live = RenderDiagnosticsRecorder.CurrentSession.Report;
                    GUILayout.Label($"Capture ID: {live.captureId}");
                    if (live.frames.Count > 0)
                    {
                        FrameRenderRecord last = live.frames[live.frames.Count - 1];
                        GUILayout.Label($"Latest: {last.fps:0.0} FPS ({last.frameTimeMs:0.00} ms), DrawCalls={last.drawCalls}, Batches={last.batches}, Tris={last.triangles}");
                    }
                }
            }

            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            bool prevEnabled = GUI.enabled;
            GUI.enabled = prevEnabled && !recording;

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Timing & Limits", EditorStyles.boldLabel);
            _config.durationSeconds = EditorGUILayout.FloatField(
                new GUIContent("Duration (s)", "0 = record until manually stopped"), _config.durationSeconds);
            _config.maxRecordedFrames = EditorGUILayout.IntField(
                new GUIContent("Max Recorded Frames", "0 = unlimited"), _config.maxRecordedFrames);
            _config.captureEveryNFrames = EditorGUILayout.IntField(
                new GUIContent("Capture Every N Rendered Frames", "1 = every frame"), _config.captureEveryNFrames);
            _config.extraTag = EditorGUILayout.TextField(
                new GUIContent("Tag (folder suffix)", "Optional label added to the output folder name"), _config.extraTag);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Scene & Detail Capture", EditorStyles.boldLabel);
            _config.captureCameraDetails = EditorGUILayout.Toggle(
                new GUIContent("Camera Details Per Frame", "Parameters and URP settings of cameras rendered each frame"), _config.captureCameraDetails);
            _config.captureSceneSummary = EditorGUILayout.Toggle(
                new GUIContent("Scene Render Summary", "Visible/active renderer counts, lights, canvases, approx triangles"), _config.captureSceneSummary);
            _config.captureGroupBreakdown = EditorGUILayout.Toggle(
                new GUIContent("Top Shader / Material Groups", "Group visible renderers by shader and material per frame"), _config.captureGroupBreakdown);
            using (new EditorGUI.DisabledScope(!_config.captureGroupBreakdown))
                _config.topGroupCount = EditorGUILayout.IntSlider("Top Group Count", _config.topGroupCount, 1, 50);
            _config.rendererCacheRefreshFrames = EditorGUILayout.IntField(
                new GUIContent("Scene Scan Refresh Frames", "How often to rescan all renderers/lights/canvases (caches refresh on hierarchy changes too)"), _config.rendererCacheRefreshFrames);

            _config.fullRendererSnapshotInterval = EditorGUILayout.IntField(
                new GUIContent("Full Renderer Snapshot Every N Frames", "0 = off. Saves per-object hierarchy path, position, bounds, materials, shader, mesh triangles"), _config.fullRendererSnapshotInterval);
            _config.snapshotRenderersOnLastFrame = EditorGUILayout.Toggle(
                new GUIContent("Full Renderer Snapshot on Final Frame"), _config.snapshotRenderersOnLastFrame);
            _config.includeSceneViewCameras = EditorGUILayout.Toggle(
                new GUIContent("Include SceneView Cameras", "Also record SceneView render callbacks (off = game cameras only)"), _config.includeSceneViewCameras);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Output", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                _config.outputDirectory = EditorGUILayout.TextField("Output Folder", _config.outputDirectory);
                if (GUILayout.Button("Browse...", GUILayout.Width(80)))
                {
                    string picked = EditorUtility.OpenFolderPanel("Select Export Folder", _config.outputDirectory, "");
                    if (!string.IsNullOrEmpty(picked))
                        _config.outputDirectory = picked;
                }
            }
            _config.exportJson = EditorGUILayout.Toggle("Export JSON (full detail)", _config.exportJson);
            _config.exportCsv = EditorGUILayout.Toggle("Export CSV (per-frame table)", _config.exportCsv);
            _config.exportSummaryMarkdown = EditorGUILayout.Toggle("Export Markdown Summary", _config.exportSummaryMarkdown);
            _config.revealOutputFolder = EditorGUILayout.Toggle("Reveal Folder in Finder When Done", _config.revealOutputFolder);

            GUI.enabled = prevEnabled;

            EditorGUILayout.Space();
            using (new EditorGUILayout.HorizontalScope())
            {
                if (!recording)
                {
                    GUI.backgroundColor = new Color(0.45f, 0.9f, 0.55f);
                    if (GUILayout.Button("Start Recording", GUILayout.Height(32)))
                    {
                        _config.Sanitize();
                        RenderDiagnosticsRecorder.Start(_config);
                    }
                    GUI.backgroundColor = Color.white;
                }
                else
                {
                    GUI.backgroundColor = new Color(1f, 0.55f, 0.5f);
                    if (GUILayout.Button("Stop & Export", GUILayout.Height(32)))
                        RenderDiagnosticsRecorder.StopAndExport("manual window stop");
                    GUI.backgroundColor = Color.white;
                }
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Last Capture", EditorStyles.boldLabel);
            RenderCaptureReport lastReport = RenderDiagnosticsRecorder.LastReport;
            if (lastReport != null && lastReport.summary != null)
            {
                CaptureSummaryStats s = lastReport.summary;
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    GUILayout.Label($"Frames: {s.frameCount}   Wall duration: {lastReport.wallDurationSeconds:0.00}s   Reason: {lastReport.stopReason}");
                    GUILayout.Label($"FPS: avg {s.avgFps:0.0}, min {s.minFps:0.0}   Frame ms: avg {s.avgFrameTimeMs:0.00}, P95 {s.p95FrameTimeMs:0.00}, P99 {s.p99FrameTimeMs:0.00}");
                    GUILayout.Label($"CPU main/render ms: {s.avgCpuMainThreadMs:0.00} / {s.avgCpuRenderThreadMs:0.00}   GPU ms: {s.avgGpuFrameTimeMs:0.00}");
                    GUILayout.Label($"DrawCalls avg {s.avgDrawCalls:0.0} (min {s.minDrawCalls}, max {s.maxDrawCalls})   Batches avg {s.avgBatches:0.0}   SetPass avg {s.avgSetPassCalls:0.0}");
                    GUILayout.Label($"Triangles avg {s.avgTriangles:0}   Visible renderers avg {s.avgVisibleRenderers:0.0}   GC alloc avg {s.avgGcAllocBytes:0} B");
                    GUILayout.Label($"Tag: {lastReport.extraTag}   Playing: {lastReport.isPlaying}");

                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button("Re-export Last Capture"))
                            RenderDiagnosticsRecorder.ReExportLastReport();
                        string folder = RenderDiagnosticsRecorder.LastExportedDirectory;
                        using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(folder) || !Directory.Exists(folder)))
                        {
                            if (GUILayout.Button("Open Export Folder"))
                                EditorUtility.RevealInFinder(folder);
                        }
                    }
                }
            }
            else
            {
                EditorGUILayout.LabelField(RenderDiagnosticsRecorder.LastStatusMessage);
            }

            EditorGUILayout.EndScrollView();

            EditorGUILayout.HelpBox(
                "Hooks RenderPipelineManager.endFrameRendering to sample actual rendered frames. In Editor Play Mode, Profiler draw calls/batches also include Editor views; use Game view focused or a player build for clean device numbers. Recording survives entering Play Mode (starts a fresh segment after domain reload).",
                MessageType.Info);
        }
    }
}
