using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace JuiceZuneloCash.EditorTools.RenderDiagnostics
{
    public static class RenderCaptureStats
    {
        public static CaptureSummaryStats ComputeSummary(List<FrameRenderRecord> frames)
        {
            CaptureSummaryStats s = new CaptureSummaryStats();
            if (frames == null || frames.Count == 0)
                return s;

            s.frameCount = frames.Count;
            s.minDrawCalls = long.MaxValue;

            double sumFrame = 0, sumMain = 0, sumRender = 0, sumGpu = 0;
            double sumDraw = 0, sumBatches = 0, sumSetPass = 0, sumTri = 0, sumVerts = 0, sumShadow = 0;
            double sumGc = 0, sumVis = 0, sumCam = 0;
            List<double> frameTimes = new List<double>(frames.Count);

            // Frame 0's wall interval reaches back before the capture started, so exclude it from timing stats.
            int timingStart = frames.Count > 1 ? 1 : 0;
            for (int i = 0; i < frames.Count; i++)
            {
                FrameRenderRecord f = frames[i];
                if (i >= timingStart)
                {
                    sumFrame += f.frameTimeMs;
                    frameTimes.Add(f.frameTimeMs);
                    sumMain += f.cpuMainThreadMs;
                    sumRender += f.cpuRenderThreadMs;
                    sumGpu += f.gpuFrameTimeMs;
                }

                sumDraw += f.drawCalls;
                if (f.drawCalls < s.minDrawCalls) s.minDrawCalls = f.drawCalls;
                if (f.drawCalls > s.maxDrawCalls) s.maxDrawCalls = f.drawCalls;
                sumBatches += f.batches;
                sumSetPass += f.setPassCalls;
                sumTri += f.triangles;
                sumVerts += f.vertices;
                sumShadow += f.shadowCasters;

                sumGc += f.gcAllocBytes;
                if (f.gcAllocBytes > s.maxGcAllocBytes) s.maxGcAllocBytes = f.gcAllocBytes;

                if (f.sceneSummary != null)
                {
                    sumVis += f.sceneSummary.visibleRendererCount;
                    if (f.sceneSummary.visibleRendererCount > s.maxVisibleRenderers)
                        s.maxVisibleRenderers = f.sceneSummary.visibleRendererCount;
                }
                sumCam += f.renderedCameraCount;
            }

            frameTimes.Sort();
            double timingN = timingStart < frames.Count ? frames.Count - timingStart : frames.Count;
            double allN = frames.Count;
            s.avgFrameTimeMs = sumFrame / timingN;
            s.avgFps = s.avgFrameTimeMs > 1e-4 ? 1000.0 / s.avgFrameTimeMs : 0;
            s.p50FrameTimeMs = Percentile(frameTimes, 0.50);
            s.p95FrameTimeMs = Percentile(frameTimes, 0.95);
            s.p99FrameTimeMs = Percentile(frameTimes, 0.99);
            s.minFrameTimeMs = frameTimes[0];
            s.maxFrameTimeMs = frameTimes[frameTimes.Count - 1];
            s.minFps = s.maxFrameTimeMs > 1e-4 ? 1000.0 / s.maxFrameTimeMs : 0;
            s.avgCpuMainThreadMs = sumMain / timingN;
            s.avgCpuRenderThreadMs = sumRender / timingN;
            s.avgGpuFrameTimeMs = sumGpu / timingN;
            s.avgDrawCalls = sumDraw / allN;
            s.avgBatches = sumBatches / allN;
            s.avgSetPassCalls = sumSetPass / allN;
            s.avgTriangles = sumTri / allN;
            s.avgVertices = sumVerts / allN;
            s.avgShadowCasters = sumShadow / allN;
            s.avgGcAllocBytes = sumGc / allN;
            s.avgVisibleRenderers = sumVis / allN;
            s.avgActiveCameras = sumCam / allN;
            return s;
        }

        private static double Percentile(List<double> sorted, double q)
        {
            if (sorted.Count == 0) return 0;
            double pos = (sorted.Count - 1) * q;
            int lower = (int)Math.Floor(pos);
            int upper = Math.Min(lower + 1, sorted.Count - 1);
            double frac = pos - lower;
            return sorted[lower] * (1 - frac) + sorted[upper] * frac;
        }

        public static string BuildCsv(RenderCaptureReport report)
        {
            StringBuilder sb = new StringBuilder(1024 * Math.Max(1, report.frames.Count));
            sb.AppendLine(string.Join(",",
                "frameIndex", "unityFrameCount", "renderedFrameCount", "time", "unscaledTime",
                "frameTimeMs", "fps", "deltaTimeMs", "unscaledDeltaTimeMs",
                "cpuFrameTimeMs", "cpuMainThreadMs", "cpuRenderThreadMs", "cpuPresentWaitMs", "gpuFrameTimeMs",
                "gcAllocBytes", "drawCalls", "batches", "setPassCalls", "triangles", "vertices", "shadowCasters",
                "renderTexturesCount", "renderTexturesBytes", "usedTexturesCount", "usedTexturesBytes",
                "staticBatches", "dynamicBatches", "instancedBatches",
                "staticBatchedDrawCalls", "dynamicBatchedDrawCalls", "instancedBatchedDrawCalls",
                "renderTextureChanges", "visibleSkinnedMeshesCounter",
                "totalUsedMemoryBytes", "monoUsedMemoryBytes",
                "renderedCameraCount", "visibleRendererCount", "activeRendererCount", "approxVisibleTriangles",
                "activeLightCount", "activeCanvasCount", "isFullSnapshot"));

            CultureInfo inv = CultureInfo.InvariantCulture;
            foreach (FrameRenderRecord f in report.frames)
            {
                SceneRenderSummary sc = f.sceneSummary;
                sb.Append(f.frameIndex.ToString(inv)).Append(',')
                  .Append(f.unityFrameCount).Append(',')
                  .Append(f.renderedFrameCount).Append(',')
                  .Append(F(f.time, inv)).Append(',')
                  .Append(F(f.unscaledTime, inv)).Append(',')
                  .Append(D(f.frameTimeMs, inv)).Append(',')
                  .Append(D(f.fps, inv)).Append(',')
                  .Append(F(f.deltaTimeMs, inv)).Append(',')
                  .Append(F(f.unscaledDeltaTimeMs, inv)).Append(',')
                  .Append(D(f.cpuFrameTimeMs, inv)).Append(',')
                  .Append(D(f.cpuMainThreadMs, inv)).Append(',')
                  .Append(D(f.cpuRenderThreadMs, inv)).Append(',')
                  .Append(D(f.cpuPresentWaitMs, inv)).Append(',')
                  .Append(D(f.gpuFrameTimeMs, inv)).Append(',')
                  .Append(f.gcAllocBytes).Append(',')
                  .Append(f.drawCalls).Append(',')
                  .Append(f.batches).Append(',')
                  .Append(f.setPassCalls).Append(',')
                  .Append(f.triangles).Append(',')
                  .Append(f.vertices).Append(',')
                  .Append(f.shadowCasters).Append(',')
                  .Append(f.renderTexturesCount).Append(',')
                  .Append(f.renderTexturesBytes).Append(',')
                  .Append(f.usedTexturesCount).Append(',')
                  .Append(f.usedTexturesBytes).Append(',')
                  .Append(f.staticBatches).Append(',')
                  .Append(f.dynamicBatches).Append(',')
                  .Append(f.instancedBatches).Append(',')
                  .Append(f.staticBatchedDrawCalls).Append(',')
                  .Append(f.dynamicBatchedDrawCalls).Append(',')
                  .Append(f.instancedBatchedDrawCalls).Append(',')
                  .Append(f.renderTextureChanges).Append(',')
                  .Append(f.visibleSkinnedMeshesCounter).Append(',')
                  .Append(f.totalUsedMemoryBytes).Append(',')
                  .Append(f.monoUsedMemoryBytes).Append(',')
                  .Append(f.renderedCameraCount).Append(',')
                  .Append(sc != null ? sc.visibleRendererCount : 0).Append(',')
                  .Append(sc != null ? sc.activeRendererCount : 0).Append(',')
                  .Append(sc != null ? sc.approxVisibleTriangles : 0).Append(',')
                  .Append(sc != null ? sc.activeLightCount : 0).Append(',')
                  .Append(sc != null ? sc.activeCanvasCount : 0).Append(',')
                  .Append(f.isFullSnapshot ? 1 : 0)
                  .AppendLine();
            }
            return sb.ToString();
        }

        public static string BuildMarkdownSummary(RenderCaptureReport r)
        {
            CaptureSummaryStats s = r.summary;
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# Render Capture Summary");
            sb.AppendLine();
            sb.AppendLine($"- Capture ID: `{r.captureId}`");
            sb.AppendLine($"- Tag: `{r.extraTag}`");
            sb.AppendLine($"- Started: {r.startedAtLocalIso}  Ended: {r.endedAtLocalIso}");
            sb.AppendLine($"- Wall duration: {r.wallDurationSeconds:F2}s, Stop reason: {r.stopReason}, Recorded frames: {s.frameCount}");
            sb.AppendLine($"- Unity: {r.unityVersion}, Target: {r.buildTarget}, Playing: {r.isPlaying}, Scene: `{r.activeSceneAtStart}`");
            sb.AppendLine($"- Pipeline: {r.renderPipelineAsset}, SRP Batcher: {r.srpBatcherEnabled}, Screen: {r.screenWidth}x{r.screenHeight}, VSync: {r.vSyncCount}, TargetFPS: {r.targetFrameRate}");
            sb.AppendLine($"- GPU: {r.graphicsDeviceName} ({r.graphicsDeviceType}, {r.graphicsMemorySizeMB} MB), CPU: {r.processorName}");
            sb.AppendLine($"- Quality: {r.qualityLevelName}, ColorSpace: {r.colorSpace}, Profiler enabled: {r.profilerEnabledDuringCapture}");
            sb.AppendLine();
            sb.AppendLine("> Note: in Editor Play Mode, draw calls/batches/triangles include Editor views and profiler overhead. FrameTiming stats are most meaningful in Play Mode with Game view focused.");
            sb.AppendLine();
            sb.AppendLine("## Timing (ms)");
            sb.AppendLine();
            sb.AppendLine("| Metric | Avg | Min | P50 | P95 | P99 | Max |");
            sb.AppendLine("|---|---:|---:|---:|---:|---:|---:|");
            sb.AppendLine($"| Frame time | {s.avgFrameTimeMs:F2} | {s.minFrameTimeMs:F2} | {s.p50FrameTimeMs:F2} | {s.p95FrameTimeMs:F2} | {s.p99FrameTimeMs:F2} | {s.maxFrameTimeMs:F2} |");
            sb.AppendLine($"| CPU main thread | {s.avgCpuMainThreadMs:F2} | - | - | - | - | - |");
            sb.AppendLine($"| CPU render thread | {s.avgCpuRenderThreadMs:F2} | - | - | - | - | - |");
            sb.AppendLine($"| GPU frame time | {s.avgGpuFrameTimeMs:F2} | - | - | - | - | - |");
            sb.AppendLine();
            sb.AppendLine($"- FPS: avg {s.avgFps:F1}, min {s.minFps:F1}");
            sb.AppendLine();
            sb.AppendLine("## Rendering Counters");
            sb.AppendLine();
            sb.AppendLine("| Metric | Avg | Min | Max |");
            sb.AppendLine("|---|---:|---:|---:|");
            sb.AppendLine($"| Draw calls | {s.avgDrawCalls:F1} | {s.minDrawCalls} | {s.maxDrawCalls} |");
            sb.AppendLine($"| Batches | {s.avgBatches:F1} | - | - |");
            sb.AppendLine($"| SetPass calls | {s.avgSetPassCalls:F1} | - | - |");
            sb.AppendLine($"| Triangles | {s.avgTriangles:F0} | - | - |");
            sb.AppendLine($"| Vertices | {s.avgVertices:F0} | - | - |");
            sb.AppendLine($"| Shadow casters | {s.avgShadowCasters:F0} | - | - |");
            sb.AppendLine($"| Visible renderers | {s.avgVisibleRenderers:F1} | - | {s.maxVisibleRenderers} |");
            sb.AppendLine($"| GC alloc (bytes/frame) | {s.avgGcAllocBytes:F0} | - | {s.maxGcAllocBytes} |");
            return sb.ToString();
        }

        private static string F(float v, CultureInfo c) => v.ToString("0.###", c);
        private static string D(double v, CultureInfo c) => v.ToString("0.###", c);
    }
}
