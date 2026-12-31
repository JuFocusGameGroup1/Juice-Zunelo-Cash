using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace JuiceZuneloCash.EditorTools.RenderDiagnostics
{
    /// <summary>
    /// Static controller for render captures. Survives entering Play Mode via SessionState and
    /// can also be driven from scripts or menu items without opening the window.
    /// </summary>
    [InitializeOnLoad]
    public static class RenderDiagnosticsRecorder
    {
        private const string SessionActiveKey = "JuiceZuneloCash.RenderDiagnostics.Active";
        private const string SessionConfigKey = "JuiceZuneloCash.RenderDiagnostics.Config";

        private static RenderCaptureSession _session;
        private static RenderCaptureConfig _activeConfig;
        private static double _startEditorTime;
        private static double _lastSrpFrameEditorTime;
        private static double _lastFallbackCaptureEditorTime;
        private static bool _stopping;
        private static bool _hooksAttached;

        public static bool IsRecording => _session != null && !_session.IsDisposed;
        public static RenderCaptureConfig ActiveConfig => _activeConfig;
        public static RenderCaptureSession CurrentSession => _session;
        public static RenderCaptureReport LastReport { get; private set; }
        public static string LastExportedDirectory { get; private set; }
        public static string LastStatusMessage { get; private set; } = "Idle";

        public static event Action Updated;

        static RenderDiagnosticsRecorder()
        {
            AttachEditorHooks();
            AssemblyReloadEvents.beforeAssemblyReload += OnBeforeAssemblyReload;
            EditorApplication.quitting += OnEditorQuitting;

            EditorApplication.delayCall += () =>
            {
                if (!SessionState.GetBool(SessionActiveKey, false))
                    return;
                if (EditorApplication.isCompiling || (EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isPlaying))
                {
                    EditorApplication.playModeStateChanged += OnPlayModeChangedForResume;
                    return;
                }
                ResumeAfterDomainReload();
            };
        }

        private static void OnPlayModeChangedForResume(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode)
                return;
            EditorApplication.playModeStateChanged -= OnPlayModeChangedForResume;
            if (SessionState.GetBool(SessionActiveKey, false) && !IsRecording)
                ResumeAfterDomainReload();
        }

        private static void ResumeAfterDomainReload()
        {
            RenderCaptureConfig cfg = CreateDefaultPersistedConfig();
            string json = SessionState.GetString(SessionConfigKey, "");
            if (!string.IsNullOrEmpty(json))
            {
                try { cfg = JsonUtility.FromJson<RenderCaptureConfig>(json); }
                catch { /* keep defaults */ }
            }
            if (cfg == null)
                cfg = CreateDefaultPersistedConfig();
            StartSession(cfg, isResume: true);
        }

        private static RenderCaptureConfig CreateDefaultPersistedConfig()
        {
            return RenderCaptureConfig.CreateDefault();
        }

        private static void AttachEditorHooks()
        {
            if (_hooksAttached) return;
            RenderPipelineManager.endFrameRendering += OnEndFrameRendering;
            EditorApplication.update += OnEditorUpdate;
            _hooksAttached = true;
        }

        private static void DetachFrameHooks()
        {
            RenderPipelineManager.endFrameRendering -= OnEndFrameRendering;
            _hooksAttached = false;
        }

        [MenuItem("Juice Zunelo Cash/Start Render Recording (10s)", false, 61)]
        public static void QuickStartMenu()
        {
            RenderCaptureConfig config = RenderCaptureConfig.CreateDefault();
            config.durationSeconds = 10f;
            Start(config);
        }

        [MenuItem("Juice Zunelo Cash/Stop Render Recording", false, 62)]
        public static void StopMenu()
        {
            if (IsRecording)
                StopAndExport("manual menu stop");
        }

        [MenuItem("Tools/Render Diagnostics/Start Render Recording (10s)", false, 10)]
        public static void QuickStartToolsMenu()
        {
            QuickStartMenu();
        }

        [MenuItem("Tools/Render Diagnostics/Stop Render Recording", false, 11)]
        public static void StopToolsMenu()
        {
            StopMenu();
        }

        public static bool Start(RenderCaptureConfig config = null)
        {
            if (IsRecording)
                StopAndExport("replaced by new recording");

            config = config != null ? config.Clone() : RenderCaptureConfig.CreateDefault();
            config.Sanitize();

            EditorApplication.playModeStateChanged -= OnPlayModeChangedForResume;
            SessionState.SetBool(SessionActiveKey, true);
            SessionState.SetString(SessionConfigKey, JsonUtility.ToJson(config));
            StartSession(config, isResume: false);
            return true;
        }

        private static void StartSession(RenderCaptureConfig config, bool isResume)
        {
            if (_session != null)
                _session.Dispose();

            AttachEditorHooks();
            _activeConfig = config;
            _activeConfig.Sanitize();

            string timestamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            string tagSuffix = string.IsNullOrWhiteSpace(_activeConfig.extraTag)
                ? ""
                : "-" + SanitizeFileName(_activeConfig.extraTag);
            string captureId = timestamp + tagSuffix;

            _session = new RenderCaptureSession(_activeConfig, captureId);
            _startEditorTime = EditorApplication.timeSinceStartup;
            _lastSrpFrameEditorTime = _startEditorTime;
            _lastFallbackCaptureEditorTime = 0;
            _stopping = false;
            LastStatusMessage = isResume
                ? "Resumed recording after domain reload (frames: 0)"
                : "Recording...";

            Debug.Log($"[RenderDiagnostics] Recording started (captureId={captureId}, isResume={isResume}, duration={_activeConfig.durationSeconds}s, maxFrames={_activeConfig.maxRecordedFrames}, isPlaying={Application.isPlaying}).");
            Updated?.Invoke();
        }

        private static void OnEndFrameRendering(ScriptableRenderContext context, Camera[] cameras)
        {
            if (!IsRecording)
                return;

            _lastSrpFrameEditorTime = EditorApplication.timeSinceStartup;
            _session.TryCaptureFrame(cameras);
            CheckAutoStop();
        }

        private static void OnEditorUpdate()
        {
            if (!IsRecording)
                return;

            double now = EditorApplication.timeSinceStartup;
            double duration = _activeConfig.durationSeconds;
            if (duration > 0 && now - _startEditorTime >= duration)
            {
                StopAndExport($"duration reached ({duration:F1}s)");
                return;
            }

            if (_activeConfig.maxRecordedFrames > 0 && _session.Report.frames.Count >= _activeConfig.maxRecordedFrames)
            {
                StopAndExport($"max recorded frames reached ({_activeConfig.maxRecordedFrames})");
                return;
            }

            // Fallback for Built-in RP or when SRP endFrameRendering is not firing.
            if (now - _lastSrpFrameEditorTime > 0.5 && now - _lastFallbackCaptureEditorTime > 0.1)
            {
                _lastFallbackCaptureEditorTime = now;
                if (_session.TryCaptureFrame(null))
                    CheckAutoStop();
            }

            Updated?.Invoke();
        }

        private static void CheckAutoStop()
        {
            if (!IsRecording)
                return;
            if (_activeConfig.maxRecordedFrames > 0 && _session.Report.frames.Count >= _activeConfig.maxRecordedFrames)
                StopAndExport($"max recorded frames reached ({_activeConfig.maxRecordedFrames})");
        }

        public static RenderCaptureReport StopAndExport(string reason = "manual stop")
        {
            if (_stopping || !IsRecording)
                return LastReport;

            _stopping = true;
            SessionState.SetBool(SessionActiveKey, false);
            SessionState.EraseString(SessionConfigKey);
            EditorApplication.playModeStateChanged -= OnPlayModeChangedForResume;
            DetachFrameHooks();

            RenderCaptureSession finishedSession = _session;
            RenderCaptureConfig config = _activeConfig;
            finishedSession.Finish(reason);
            finishedSession.Dispose();

            _session = null;
            LastReport = finishedSession.Report;
            _stopping = false;

            try
            {
                LastExportedDirectory = ExportReport(LastReport, config);
                LastStatusMessage = $"Exported {LastReport.summary.frameCount} frames to {LastExportedDirectory}";
                Debug.Log($"[RenderDiagnostics] {LastStatusMessage}");
                if (config.revealOutputFolder && !string.IsNullOrEmpty(LastExportedDirectory))
                    EditorUtility.RevealInFinder(LastExportedDirectory);
            }
            catch (Exception ex)
            {
                LastStatusMessage = "Export failed: " + ex.Message;
                Debug.LogException(ex);
            }

            Updated?.Invoke();
            return LastReport;
        }

        public static string ReExportLastReport()
        {
            if (LastReport == null)
                return null;
            RenderCaptureConfig config = LastReport.config != null ? LastReport.config.Clone() : RenderCaptureConfig.CreateDefault();
            config.Sanitize();
            LastExportedDirectory = ExportReport(LastReport, config);
            Updated?.Invoke();
            return LastExportedDirectory;
        }

        private static string ExportReport(RenderCaptureReport report, RenderCaptureConfig config)
        {
            string rootDir = Path.GetFullPath(config.outputDirectory);
            Directory.CreateDirectory(rootDir);

            string captureId = string.IsNullOrEmpty(report.captureId)
                ? DateTime.Now.ToString("yyyyMMdd-HHmmss")
                : SanitizeFileName(report.captureId);
            string targetDir = Path.Combine(rootDir, captureId);
            if (Directory.Exists(targetDir))
                targetDir = Path.Combine(rootDir, captureId + "-" + DateTime.Now.ToString("HHmmss"));
            Directory.CreateDirectory(targetDir);

            string baseName = "render-capture-" + captureId;
            if (config.exportJson)
            {
                string jsonPath = Path.Combine(targetDir, baseName + ".json");
                string json = JsonUtility.ToJson(report, true);
                File.WriteAllText(jsonPath, json, new UTF8Encoding(false));
            }

            if (config.exportCsv)
            {
                string csvPath = Path.Combine(targetDir, baseName + ".csv");
                string csv = RenderCaptureStats.BuildCsv(report);
                File.WriteAllText(csvPath, csv, new UTF8Encoding(true));
            }

            if (config.exportSummaryMarkdown)
            {
                string mdPath = Path.Combine(targetDir, baseName + "-summary.md");
                File.WriteAllText(mdPath, RenderCaptureStats.BuildMarkdownSummary(report), new UTF8Encoding(false));
            }

            return targetDir;
        }

        private static string SanitizeFileName(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "tag";
            char[] invalid = Path.GetInvalidFileNameChars();
            StringBuilder sb = new StringBuilder(value.Length);
            foreach (char c in value.Trim())
            {
                if (Array.IndexOf(invalid, c) < 0 && c != '/' && c != '\\' && c != ' ')
                    sb.Append(c);
            }
            return sb.Length > 0 ? sb.ToString() : "tag";
        }

        private static void OnBeforeAssemblyReload()
        {
            DetachFrameHooks();
            if (_session != null)
            {
                // Leave SessionState active so the domain reload resumes a fresh capture segment.
                _session.Dispose();
                _session = null;
            }
        }

        private static void OnEditorQuitting()
        {
            SessionState.SetBool(SessionActiveKey, false);
            OnBeforeAssemblyReload();
        }
    }
}
