using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using JuiceZuneloCash.EditorTools.RenderDiagnostics;
using NUnit.Framework;
using UnityEngine;

namespace JuiceZuneloCash.Tests
{
    public sealed class RenderDiagnosticsTests
    {
        [Test]
        public void Summary_ExcludesFirstFrameInterval_FromTimingStats()
        {
            List<FrameRenderRecord> frames = new List<FrameRenderRecord>
            {
                new FrameRenderRecord { frameTimeMs = 500, fps = 2, drawCalls = 10, sceneSummary = new SceneRenderSummary { visibleRendererCount = 3 } },
                new FrameRenderRecord { frameTimeMs = 10, fps = 100, drawCalls = 20, sceneSummary = new SceneRenderSummary { visibleRendererCount = 4 } },
                new FrameRenderRecord { frameTimeMs = 20, fps = 50, drawCalls = 30, sceneSummary = new SceneRenderSummary { visibleRendererCount = 5 } },
            };

            CaptureSummaryStats s = RenderCaptureStats.ComputeSummary(frames);

            Assert.AreEqual(3, s.frameCount);
            Assert.AreEqual(15.0, s.avgFrameTimeMs, 1e-6);
            Assert.AreEqual(10.0, s.minFrameTimeMs, 1e-6);
            Assert.AreEqual(20.0, s.maxFrameTimeMs, 1e-6);
            Assert.AreEqual(50.0, s.minFps, 0.01);
            Assert.AreEqual(1000.0 / 15.0, s.avgFps, 1e-6);
            Assert.AreEqual(20.0, s.avgDrawCalls, 1e-6);
            Assert.AreEqual(10, s.minDrawCalls);
            Assert.AreEqual(30, s.maxDrawCalls);
            Assert.AreEqual(4.0, s.avgVisibleRenderers, 1e-6);
        }

        [Test]
        public void Csv_UsesInvariantCultureAndProducesOneRowPerFrame()
        {
            CultureInfo previous = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo("de-DE");
                RenderCaptureReport report = new RenderCaptureReport
                {
                    frames = new List<FrameRenderRecord>
                    {
                        new FrameRenderRecord { frameIndex = 0, frameTimeMs = 16.5, fps = 60.5, drawCalls = 42, sceneSummary = new SceneRenderSummary() },
                        new FrameRenderRecord { frameIndex = 1, frameTimeMs = 17.25, fps = 58, drawCalls = 43, sceneSummary = new SceneRenderSummary() }
                    }
                };

                string csv = RenderCaptureStats.BuildCsv(report);
                string[] lines = csv.Split('\n');

                Assert.AreEqual(3, lines.Length - 1);
                StringAssert.Contains("16.5", lines[1]);
                Assert.IsFalse(lines[1].Contains("16,5"));
                StringAssert.Contains(",42,", lines[1]);
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = previous;
            }
        }

        [Test]
        public void Report_JsonRoundTrip_PreservesNestedFrameDetails()
        {
            RenderCaptureReport report = new RenderCaptureReport
            {
                captureId = "test-capture",
                urpSettings = new UrpSettingsSnapshot { active = true, assetName = "UniversalRP", msaaSampleCount = 4 },
                frames = new List<FrameRenderRecord>
                {
                    new FrameRenderRecord
                    {
                        frameIndex = 0,
                        drawCalls = 12,
                        cameras = new List<CameraRenderInfo>
                        {
                            new CameraRenderInfo { name = "Main Camera", urpRendererType = "Renderer2D", pixelWidth = 1080 }
                        },
                        sceneSummary = new SceneRenderSummary { visibleRendererCount = 7 },
                        topShaderGroups = new List<RendererGroupStat>
                        {
                            new RendererGroupStat { name = "Sprites/Default", rendererCount = 7 }
                        },
                        isFullSnapshot = true,
                        rendererSnapshot = new List<RendererDetailRecord>
                        {
                            new RendererDetailRecord { name = "Cup", materials = new[] { "CupMat | Shader" }, approxTriangles = 2 }
                        }
                    }
                }
            };

            string json = JsonUtility.ToJson(report, true);
            RenderCaptureReport restored = JsonUtility.FromJson<RenderCaptureReport>(json);

            Assert.AreEqual("test-capture", restored.captureId);
            Assert.AreEqual("UniversalRP", restored.urpSettings.assetName);
            Assert.AreEqual(1, restored.frames.Count);
            FrameRenderRecord f = restored.frames[0];
            Assert.AreEqual(12, f.drawCalls);
            Assert.AreEqual("Renderer2D", f.cameras[0].urpRendererType);
            Assert.AreEqual(7, f.sceneSummary.visibleRendererCount);
            Assert.AreEqual("Sprites/Default", f.topShaderGroups[0].name);
            Assert.AreEqual("CupMat | Shader", f.rendererSnapshot[0].materials[0]);
        }
    }
}
