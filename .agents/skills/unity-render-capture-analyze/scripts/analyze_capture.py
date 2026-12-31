#!/usr/bin/env python3
"""Analyze a render-capture JSON/CSV export from Render Diagnostics Recorder.

Usage:
    python3 analyze_capture.py <capture-dir | *.json | *.csv> [--top N] [--target-fps FPS] [--save]

Uses Python standard library only. Prints a Markdown diagnostic report to stdout;
--save also writes render-capture-analysis.md next to the input capture.
"""
import argparse
import csv
import glob
import json
import os
import sys
from collections import defaultdict


def percentile(sorted_vals, q):
    if not sorted_vals:
        return 0.0
    pos = (len(sorted_vals) - 1) * q
    lo = int(pos)
    hi = min(lo + 1, len(sorted_vals) - 1)
    frac = pos - lo
    return sorted_vals[lo] * (1 - frac) + sorted_vals[hi] * frac


def resolve_json_path(path):
    if os.path.isdir(path):
        candidates = sorted(
            glob.glob(os.path.join(path, "render-capture-*.json")),
            key=os.path.getmtime,
            reverse=True,
        )
        if not candidates:
            candidates = sorted(glob.glob(os.path.join(path, "*.json")), key=os.path.getmtime, reverse=True)
        if not candidates:
            raise FileNotFoundError("No JSON export found in directory: " + path)
        return candidates[0]
    return path


def num(v, default=0.0):
    try:
        return float(v)
    except (TypeError, ValueError):
        return default


def load_from_csv(csv_path):
    frames = []
    with open(csv_path, "r", encoding="utf-8-sig", newline="") as f:
        for row in csv.DictReader(f):
            g = lambda k: num(row.get(k))
            frames.append({
                "frameIndex": int(g("frameIndex")),
                "time": g("time"),
                "frameTimeMs": g("frameTimeMs"),
                "fps": g("fps"),
                "cpuMainThreadMs": g("cpuMainThreadMs"),
                "cpuRenderThreadMs": g("cpuRenderThreadMs"),
                "gpuFrameTimeMs": g("gpuFrameTimeMs"),
                "gcAllocBytes": int(g("gcAllocBytes")),
                "drawCalls": int(g("drawCalls")),
                "batches": int(g("batches")),
                "setPassCalls": int(g("setPassCalls")),
                "triangles": int(g("triangles")),
                "vertices": int(g("vertices")),
                "shadowCasters": int(g("shadowCasters")),
                "renderTextureChanges": int(g("renderTextureChanges")),
                "sceneSummary": {"visibleRendererCount": int(g("visibleRendererCount"))},
            })
    return {"captureId": os.path.basename(csv_path), "frames": frames, "csvOnly": True}


def stat_block(values):
    if not values:
        return 0.0, 0.0, 0.0
    s = sorted(values)
    return sum(values) / len(values), s[0], s[-1]


def fmt_mb(byte_count):
    return "%.1f MB" % (byte_count / (1024.0 * 1024.0))


def build_report(data, top_n=10, target_fps=60.0):
    frames = data.get("frames", [])
    s = data.get("summary") or {}
    cfg = data.get("config") or {}
    urp = data.get("urpSettings") or {}
    lines = []
    w = lines.append

    budget_ms = 1000.0 / max(1.0, target_fps)
    # Frame 0's wall interval reaches back before capture start; exclude it from timing/spike analysis.
    timed_frames = frames[1:] if len(frames) > 1 else frames
    times = [num(f.get("frameTimeMs")) for f in frames]
    times_sorted = sorted(times)
    timed = sorted(num(f.get("frameTimeMs")) for f in timed_frames)

    w("# 渲染采集分析报告 (Render Capture Analysis)")
    w("")
    w("## 1. 采集概况")
    w("")
    w("- Capture ID: `%s`  标签: `%s`" % (data.get("captureId", "?"), data.get("extraTag", "")))
    w("- 时间: %s ~ %s  墙钟时长: %.2fs  录制帧数: %d  停止原因: %s" % (
        data.get("startedAtLocalIso", "?"), data.get("endedAtLocalIso", "?"),
        num(data.get("wallDurationSeconds")), len(frames), data.get("stopReason", "?")))
    w("- 环境: Unity %s, PlayMode=%s, 场景=`%s`, 渲染管线=%s" % (
        data.get("unityVersion", "?"), data.get("isPlaying"), data.get("activeSceneAtStart", "?"),
        str(data.get("renderPipelineAsset", "?")).split(".")[-1]))
    w("- 画面/质量: Screen=%sx%s, ColorSpace=%s, Quality=%s, VSync=%s, TargetFPS=%s, SRP Batcher=%s" % (
        data.get("screenWidth"), data.get("screenHeight"), data.get("colorSpace"),
        data.get("qualityLevelName"), data.get("vSyncCount"), data.get("targetFrameRate"),
        data.get("srpBatcherEnabled")))
    if urp.get("active"):
        w("- URP 设置: renderScale=%.2f, MSAA=%s, HDR=%s, ShadowDistance=%.1f, Cascades=%s, SoftShadows=%s, AdditionalLights=%s" % (
            num(urp.get("renderScale")), urp.get("msaaSampleCount"), urp.get("supportsHDR"),
            num(urp.get("shadowDistance")), urp.get("shadowCascadeCount"),
            urp.get("supportsSoftShadows"), urp.get("additionalLightsRenderingMode")))

    if not frames:
        w("")
        w("> 警告：录制帧数为 0。常见原因：采集时 Game View 不可见或被遮挡导致没有渲染帧，或 SceneView-only 回调被过滤。")
        return "\n".join(lines) + "\n"

    under_60 = sum(1 for t in timed if t <= 1000.0 / 60.0) / float(len(timed)) * 100
    under_30 = sum(1 for t in timed if t <= 1000.0 / 30.0) / float(len(timed)) * 100
    w("")
    w("## 2. 帧耗时与帧预算")
    w("")
    if s.get("frameCount"):
        w("- 汇总统计（工具口径，排除首帧间隔）：平均 %.2f ms (%.1f FPS), P50 %.2f ms, P95 %.2f ms, P99 %.2f ms, 最大 %.2f ms, 最短 %.2f ms" % (
            num(s.get("avgFrameTimeMs")), num(s.get("avgFps")), num(s.get("p50FrameTimeMs")),
            num(s.get("p95FrameTimeMs")), num(s.get("p99FrameTimeMs")), num(s.get("maxFrameTimeMs")),
            num(s.get("minFrameTimeMs"))))
    else:
        w("- 平均帧耗时 %.2f ms, P95 %.2f ms, 最大 %.2f ms" % (
            sum(times) / len(times), percentile(times_sorted, 0.95), max(times)))
    w("- 达标率: ≤16.67ms (60fps) 占 **%.1f%%** 帧, ≤33.33ms (30fps) 占 **%.1f%%** 帧" % (under_60, under_30))

    avg_main = num(s.get("avgCpuMainThreadMs")) or sum(num(f.get("cpuMainThreadMs")) for f in frames) / len(frames)
    avg_render = num(s.get("avgCpuRenderThreadMs")) or sum(num(f.get("cpuRenderThreadMs")) for f in frames) / len(frames)
    avg_gpu = num(s.get("avgGpuFrameTimeMs")) or sum(num(f.get("gpuFrameTimeMs")) for f in frames) / len(frames)
    avg_frame = num(s.get("avgFrameTimeMs")) or sum(times) / len(times)
    w("")
    w("## 3. CPU / GPU 耗时构成（均值）")
    w("")
    w("| 指标 | 平均耗时 (ms) | 占平均帧耗时比例 |")
    w("|---|---:|---:|")
    w("| CPU 主线程 | %.2f | %.0f%% |" % (avg_main, 100.0 * avg_main / max(1e-6, avg_frame)))
    w("| CPU 渲染线程 | %.2f | %.0f%% |" % (avg_render, 100.0 * avg_render / max(1e-6, avg_frame)))
    w("| GPU 帧耗时 | %.2f | %.0f%% |" % (avg_gpu, 100.0 * avg_gpu / max(1e-6, avg_frame)))

    gc_list = [num(f.get("gcAllocBytes")) for f in timed_frames]
    avg_gc, _, max_gc = stat_block(gc_list)
    total_gc = sum(num(f.get("gcAllocBytes")) for f in frames)
    gc_spike_threshold = max(2048.0, avg_gc * 3.0)
    gc_spikes = [f for f in timed_frames if num(f.get("gcAllocBytes")) >= gc_spike_threshold]
    slow_frames = [f for f in timed_frames if num(f.get("frameTimeMs")) > budget_ms * 1.5]
    slow_and_gc = sum(1 for f in gc_spikes if num(f.get("frameTimeMs")) > budget_ms * 1.5)

    w("")
    w("## 4. GC 分配与卡顿关联")
    w("")
    w("- 平均每帧 GC 分配: **%.0f B**, 单帧最大: **%.0f B**, 总分配: %s" % (avg_gc, max_gc, fmt_mb(total_gc)))
    w("- GC 尖刺帧（≥ %.0f B）: **%d** 帧；其中同时超过帧预算 1.5 倍（> %.1f ms）的有 **%d** 帧" % (
        gc_spike_threshold, len(gc_spikes), budget_ms * 1.5, slow_and_gc))

    w("")
    w("## 5. 渲染统计（均值 / 最小 / 最大）")
    w("")
    w("| 指标 | 均值 | 最小 | 最大 |")
    w("|---|---:|---:|---:|")
    for label, key in [
        ("Draw Calls", "drawCalls"), ("Batches", "batches"), ("SetPass Calls", "setPassCalls"),
        ("Triangles", "triangles"), ("Vertices", "vertices"), ("Shadow Casters", "shadowCasters"),
        ("RenderTexture 切换次数", "renderTextureChanges"), ("RenderTexture 数量", "renderTexturesCount"),
    ]:
        vals = [num(f.get(key)) for f in frames]
        avg_v, min_v, max_v = stat_block(vals)
        w("| %s | %.1f | %.0f | %.0f |" % (label, avg_v, min_v, max_v))

    w("")
    w("## 6. Top %d 最慢帧明细" % min(top_n, len(frames)))
    w("")
    w("| frameIndex | 时间(s) | 帧耗时(ms) | CPU主线程 | CPU渲染线程 | GPU | GC分配(B) | DrawCalls | SetPass | 可见Renderer |")
    w("|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|")
    worst = sorted(timed_frames, key=lambda f: num(f.get("frameTimeMs")), reverse=True)[:top_n]
    for f in worst:
        sc = f.get("sceneSummary") or {}
        w("| %d | %.2f | %.2f | %.2f | %.2f | %.2f | %d | %d | %d | %s |" % (
            int(num(f.get("frameIndex"))), num(f.get("time")), num(f.get("frameTimeMs")),
            num(f.get("cpuMainThreadMs")), num(f.get("cpuRenderThreadMs")), num(f.get("gpuFrameTimeMs")),
            int(num(f.get("gcAllocBytes"))), int(num(f.get("drawCalls"))), int(num(f.get("setPassCalls"))),
            sc.get("visibleRendererCount", "-")))

    agg_shaders = aggregate_groups(frames, "topShaderGroups")
    agg_mats = aggregate_groups(frames, "topMaterialGroups")
    if agg_shaders or agg_mats:
        w("")
        w("## 7. 跨帧热点分组（按可见 Renderer 平均出现数排序）")
        w("")
        if agg_shaders:
            w("### Top Shader")
            w("")
            w("| Shader | 平均可见 Renderer 数 | 峰值 Renderer 数 | 平均三角形估算 |")
            w("|---|---:|---:|---:|")
            for name, avg_c, max_c, avg_t in agg_shaders[:top_n]:
                w("| %s | %.1f | %d | %.0f |" % (esc_pipe(name), avg_c, max_c, avg_t))
        if agg_mats:
            w("")
            w("### Top Material")
            w("")
            w("| 材质 [Shader] | 平均可见 Renderer 数 | 峰值 Renderer 数 |")
            w("|---|---:|---:|")
            for name, avg_c, max_c, _ in agg_mats[:top_n]:
                w("| %s | %.1f | %d |" % (esc_pipe(name), avg_c, max_c))

    w("")
    w("## 8. 相机与 Renderer 快照")
    w("")
    cam_frames = [f for f in frames if f.get("cameras")]
    if cam_frames:
        cams = cam_frames[0]["cameras"]
        for c in cams[:6]:
            w("- 相机 `%s` (%s): 渲染尺寸 %sx%s, URP类型=%s, Renderer=%s, 后处理=%s, 抗锯齿=%s, 投影=%s" % (
                c.get("name"), c.get("cameraType"), c.get("pixelWidth"), c.get("pixelHeight"),
                c.get("urpRenderType"), c.get("urpRendererType"), c.get("urpRenderPostProcessing"),
                c.get("urpAntialiasing"), "正交" if c.get("orthographic") else "透视"))
    snap_frames = [f for f in frames if f.get("isFullSnapshot") and f.get("rendererSnapshot") is not None]
    w("- 含全量 Renderer 快照的帧数: %d" % len(snap_frames))
    if snap_frames:
        big = max(snap_frames, key=lambda f: len(f["rendererSnapshot"]))
        snap = big["rendererSnapshot"]
        type_counts = defaultdict(int)
        type_vis = defaultdict(int)
        mat_counts = defaultdict(int)
        shadow_on = 0
        for r in snap:
            rt = r.get("rendererType", "?")
            type_counts[rt] += 1
            if r.get("isVisible"):
                type_vis[rt] += 1
            if r.get("shadowCastingMode") not in (None, "Off"):
                shadow_on += 1
            for m in (r.get("materials") or ["<none>"]):
                mat_counts[m] += 1
        w("- 最大快照（frameIndex=%d，共 %d 个活跃 Renderer）：类型分布 %s" % (
            int(num(big.get("frameIndex"))), len(snap),
            ", ".join("%s=%d(可见%d)" % (k, v, type_vis[k]) for k, v in sorted(type_counts.items(), key=lambda x: -x[1]))))
        w("- 开启阴影投射的 Renderer 数: %d" % shadow_on)
        if mat_counts:
            top_mats = sorted(mat_counts.items(), key=lambda x: -x[1])[:8]
            w("- 快照内使用最多的材质: " + "; ".join("%s ×%d" % (esc_pipe(k), v) for k, v in top_mats))

    w("")
    w("## 9. 瓶颈判断与优化建议")
    w("")
    for tip in generate_tips(data, frames, avg_frame, avg_main, avg_render, avg_gpu, avg_gc, max_gc, gc_spikes, slow_frames, budget_ms, agg_shaders, target_fps, data.get("vSyncCount", 0)):
        w("- " + tip)

    return "\n".join(lines) + "\n"


def aggregate_groups(frames, key):
    sums = defaultdict(float)
    maxes = defaultdict(int)
    tri_sums = defaultdict(float)
    frame_counts = defaultdict(int)
    for f in frames:
        seen = set()
        for g in f.get(key) or []:
            name = g.get("name", "?")
            rc = int(num(g.get("rendererCount")))
            sums[name] += rc
            maxes[name] = max(maxes[name], rc)
            tri_sums[name] += num(g.get("approxTriangles"))
            if name not in seen:
                frame_counts[name] += 1
                seen.add(name)
    result = []
    for name in sums:
        denom = max(1, frame_counts[name])
        result.append((name, sums[name] / denom, maxes[name], tri_sums[name] / denom))
    result.sort(key=lambda x: (-x[1], -x[2]))
    return result


def esc_pipe(text):
    return str(text).replace("|", "\\|")


def generate_tips(data, frames, avg_frame, avg_main, avg_render, avg_gpu, avg_gc, max_gc, gc_spikes, slow_frames, budget_ms, agg_shaders, target_fps, vsync):
    tips = []
    avg_draws = sum(num(f.get("drawCalls")) for f in frames) / len(frames)
    avg_tris = sum(num(f.get("triangles")) for f in frames) / len(frames)

    if avg_draws < 25 and avg_tris < 1500:
        tips.append("**当前片段负载很轻**（平均 DrawCall=%.1f，三角形=%.0f），可能录到的是主界面/静止场景。若要排查战斗或重负载卡顿，请在玩法激烈进行时录制，并打上 `--extraTag` 区分。" % (avg_draws, avg_tris))

    ratio_main = avg_main / max(1e-6, avg_frame)
    ratio_gpu = avg_gpu / max(1e-6, avg_frame)
    ratio_render = avg_render / max(1e-6, avg_frame)
    if avg_gpu > 0.05 and ratio_gpu >= max(0.7, ratio_main):
        tips.append("**偏 GPU 受限**：GPU 平均 %.2f ms（占平均帧耗时 %.0f%%）。优先降低屏幕分辨率/renderScale、关闭或降低 MSAA、减少全屏后处理（Bloom/ColorGrading）与透明 Overdraw、降低阴影分辨率或关闭 Soft Shadows。" % (avg_gpu, ratio_gpu * 100))
    elif ratio_main >= 0.6 and avg_main >= budget_ms * 0.6:
        tips.append("**偏 CPU 主线程受限**：主线程平均 %.2f ms。建议打开 Unity Profiler CPU 模块录制同一时段，定位脚本 Update/物理/动画/UI 重建热点（本工具记录渲染侧结果，不替代 CPU 函数级采样）。" % avg_main)
    elif ratio_render >= 0.5 and avg_render >= budget_ms * 0.4:
        tips.append("**偏渲染提交（渲染线程）耗时偏高**：渲染线程平均 %.2f ms。关注 DrawCall 与 SetPass 次数（降低材质变体/关键字切换、开启 SRP Batcher、合批静态小物件、减少 RenderTexture 切换）。" % avg_render)
    elif vsync in (0, None) and data.get("targetFrameRate") not in (0, 60):
        tips.append("当前 VSync=0 或 TargetFrameRate 非 60/0，帧率受目标帧率或垂直同步策略影响，解释帧耗时请先确认限速设置（报告 VSync=%s, TargetFPS=%s）。" % (vsync, data.get("targetFrameRate")))
    else:
        tips.append("未呈现明显单点瓶颈：主线程/GPU/渲染线程占帧预算均不高。若仍有卡顿尖刺，重点看第 6 节 Top 最慢帧（偶发尖刺常与 GC、资源加载或瞬时大量物体激活有关）。")

    if max_gc > 16384 and gc_spikes:
        tips.append("**存在明显 GC 分配峰值**（最大单帧 %.1f KB，尖刺帧 %d 个，其中 %d 个同时慢帧）：检查字符串拼接/`ToString`、LINQ、临时 List/数组分配、装箱与频繁 Instantiate。可结合 GC Alloc 排序最慢的帧定位触发时刻。" % (max_gc / 1024.0, len(gc_spikes), sum(1 for f in gc_spikes if num(f.get("frameTimeMs")) > budget_ms * 1.5)))

    avg_sets = sum(num(f.get("setPassCalls")) for f in frames) / len(frames)
    if avg_draws >= 30 and avg_sets / max(1.0, avg_draws) > 0.45 and not data.get("srpBatcherEnabled"):
        tips.append("SRP Batcher 未开启且 SetPass/DrawCall 比值偏高（SetPass 均值 %.1f / DrawCall %.1f），建议在 URP Asset 开启 SRP Batcher 并统一使用 SRP 兼容材质。" % (avg_sets, avg_draws))

    if data.get("urpSettings", {}).get("supportsHDR") and num(data.get("urpSettings", {}).get("msaaSampleCount")) > 1:
        tips.append("URP 同时开启 HDR 与 MSAA=%s，中低端移动设备带宽压力较大，可按目标平台测试关闭 MSAA（改用相机 FXAA/SMAA）或关闭 HDR。" % data["urpSettings"]["msaaSampleCount"])

    if data.get("isPlaying") is False:
        tips.append("本段在 Edit Mode 录制，统计包含编辑器场景/Game 视图交互噪声，请优先用 Play Mode 数据评估性能。")

    snap_count = sum(1 for f in frames if f.get("isFullSnapshot"))
    if snap_count == 0:
        tips.append("本次未生成 Renderer 全量快照。下次录制可将 `Full Renderer Snapshot Every N Frames` 设为例如 60（每 60 帧一份），用于快照间物体增减对比。")
    else:
        tips.append("已包含 %d 份全量 Renderer 快照，可在 JSON 的 `frames[i].rendererSnapshot` 中查看具体物体层级路径、bounds、材质与 Mesh（如做两次玩法对比，可按 hierarchyPath 找出新增的可见渲染物体）。" % snap_count)

    return tips


def main():
    ap = argparse.ArgumentParser(description="Analyze Unity Render Diagnostics Recorder exports.")
    ap.add_argument("path", help="Capture folder, render-capture-*.json, or render-capture-*.csv")
    ap.add_argument("--top", type=int, default=10, help="Number of top rows to list (default 10)")
    ap.add_argument("--target-fps", type=float, default=60.0, help="Frame budget target FPS (default 60)")
    ap.add_argument("--save", action="store_true", help="Also write render-capture-analysis.md next to the input")
    args = ap.parse_args()

    resolved = resolve_json_path(args.path)
    if resolved.endswith(".csv"):
        data = load_from_csv(resolved)
    else:
        with open(resolved, "r", encoding="utf-8-sig") as f:
            data = json.load(f)

    report = build_report(data, top_n=max(1, args.top), target_fps=args.target_fps)
    sys.stdout.write(report)

    if args.save:
        out_dir = args.path if os.path.isdir(args.path) else os.path.dirname(os.path.abspath(resolved))
        out_file = os.path.join(out_dir, "render-capture-analysis.md")
        with open(out_file, "w", encoding="utf-8") as f:
            f.write(report)
        sys.stderr.write("\nSaved analysis to: " + out_file + "\n")


if __name__ == "__main__":
    main()
