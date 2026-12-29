using System;
using JuiceZuneloCash.Runtime.Art;
using UnityEngine;

namespace JuiceZuneloCash.Runtime.Board
{
    /// <summary>
    /// Layout and physics tuning of the table. Positions are given in design pixels of the
    /// 540×1080 artboard (bg_game), measured from the top-left, so they can be read straight off
    /// the mockups; <see cref="ToWorldX"/>/<see cref="ToWorldY"/> convert them to world units.
    /// </summary>
    [Serializable]
    public sealed class BoardSettings
    {
        public const float PixelsPerUnit = 100f;

        [Header("Table Geometry (桌面几何，设计像素)")]
        // ---- Table geometry on bg_game (design px, measured on the mockups) ----
        // The painted table is a trapezoid (≈381 wide at its inner top, ≈500 at the bottom); the
        // physics tray is the rectangle that pokes out of it the least at the heights cups reach.
        /// <summary>Invisible side walls: 合成放置区.</summary>
        public float TrayLeft = 45f;
        public float TrayRight = 495f;

        /// <summary>Inner top edge of the painted table.</summary>
        public float TrayTop = 330f;

        /// <summary>底部虚线警戒线（设计像素 y，无碰撞体）：杯堆向下越过此线并稳定后判失败。</summary>
        public float TrayBottom = 761f;

        /// <summary>Legacy upper fail-line coordinate; failure uses bottom dashed line TrayBottom instead.</summary>
        [HideInInspector]
        public float FailLineY = 355f;

        /// <summary>Legacy top wall coordinate; the solid top rail of the slide area sits at TrayTop.</summary>
        public float WallTop = 150f;

        /// <summary>Solid bottom rail below the shooter spot so pushed cups stay on the table.</summary>
        public float BottomWallY = 890f;

        /// <summary>Shooter spot on the table (design px from top); cup centre sits at this point.</summary>
        public float ShooterX = 272f;
        public float ShooterY = 826f;

        // ---- Cups --------------------------------------------------------------
        [Header("Cups (杯子碰撞与缩放)")]
        /// <summary>Uniform scale applied to every cup (sprite and collider). 1 = design size.</summary>
        public float CupScale = 0.85f;

        /// <summary>Collider width relative to the slice width.</summary>
        public float ColliderWidthRatio = 0.9f;

        /// <summary>Cups taller than this (height / width) get a capsule instead of a circle.</summary>
        public float CapsuleAspect = 1.4f;

        /// <summary>Capsule height relative to the slice height.</summary>
        public float CapsuleHeightRatio = 0.92f;

        // ---- Push (top-down billiard slide, no gravity) ----------------------
        [Header("Launch (发射初速度)")]
        /// <summary>Initial slide speed given to a pushed cup (or bomb) in world units per second.</summary>
        [Min(0f)]
        [Tooltip("杯子发射时的初始速度（单位：世界单位/秒），玩家推杯发射与炸弹发射都读取此值；数值越大初始冲力越强、滑得越快。")]
        public float LaunchSpeed = 14f;

        /// <summary>瞄准线宽度（世界单位），长度由瞄准距离决定。</summary>
        [Min(0.005f)]
        [Tooltip("瞄准线宽度（世界单位，0.04 对应 4 个设计像素），瞄准线长度根据前方碰撞距离自动计算。")]
        public float AimLineWidth = 0.04f;

        [Header("Launch Input (发射触发区域)")]
        [Tooltip("开启后只有按下位置在桌面有效区域内才开始瞄准和发射，避免全屏误触。区域边界取 TrayLeft~TrayRight 与 TrayTop~BottomWallY。")]
        public bool RestrictLaunchArea = true;
        [Tooltip("有效区域横向在 TrayLeft~TrayRight 基础上向两侧额外扩展的距离（世界单位），0 表示严格桌面宽度。")]
        [Min(0f)]
        public float LaunchAreaHorizontalPadding = 0.1f;
        [Tooltip("有效区域纵向在 TrayTop~BottomWallY 基础上向上下额外扩展的距离（世界单位），0 表示严格桌面高度。")]
        [Min(0f)]
        public float LaunchAreaVerticalPadding = 0.1f;

        [Header("Slide Physics (滑动物理)")]
        /// <summary>Zero in top-down mode; rigidbodies also force gravityScale = 0. Kept for prefab serialization.</summary>
        public float Gravity = 0f;
        public float MaxAimAngle = 50f;
        public float LaunchCooldown = 0.25f;
        /// <summary>Legacy linear drag value kept for prefab serialization; rigidbodies use drag = 0 and SlideDecayBase instead.</summary>
        [HideInInspector]
        public float SlideDrag = 3.0f;
        /// <summary>Per-second velocity multiplier applied exponentially in FixedUpdate: velocity *= Pow(SlideDecayBase, dt).</summary>
        public float SlideDecayBase = 0.22f;
        /// <summary>Speed below which a cup's velocity is snapped to zero.</summary>
        public float RestSpeed = 0.04f;
        /// <summary>Wait for sliding cups to settle before allowing the next push (up to MaxPushTravelTime).</summary>
        public bool RequireSettleToPush = true;
        /// <summary>Safety timeout in seconds after which micro-moving cups no longer block the next push.</summary>
        public float MaxPushTravelTime = 1.0f;

        public static readonly float[] TierMasses =
        {
            0.53f, 0.73f, 0.78f, 1.00f, 1.08f, 1.30f, 1.68f, 2.29f,
            3.38f, 6.64f, 7.20f, 7.20f, 7.20f, 7.20f, 7.20f, 7.20f,
        };

        public static float GetTierMass(int tier)
        {
            int index = Mathf.Clamp(tier - 1, 0, TierMasses.Length - 1);
            return TierMasses[index];
        }

        // ---- Cell target merge ---------------------------------------------------
        [Header("Cell Target Merge (可选：限制只在 Cell 墙附近合成)")]
        /// <summary>True: cups merge only when gathered at the Cell target wall. False (default): any same-tier contact merges.</summary>
        [Tooltip("默认关闭：发射过来的杯子撞到桌面上的同级杯子就直接合成，被碰撞的杯子原地升一级。开启后退回仅在 Cell 墙附近合成的规则。")]
        public bool MergeOnlyAtCell = false;
        /// <summary>Extra reach in world units around cup half-width to count a cup as gathered at the Cell wall.</summary>
        public float CellMergeReach = 0.6f;

        [Header("Merge Inertia")]
        [Tooltip("合成后给升级杯的小惯性速度（世界单位/秒），沿被撞方向轻轻滑出一小段后自然减速停住；设为 0 可关闭。")]
        public float MergeInertiaSpeed = 0.5f;

        [Header("Proximity Merge (近距离开缝合成)")]
        [Min(0f)]
        [Tooltip("同档杯碰撞体间距小于等于该世界单位距离即可融合（兼容 0 碰撞穿透缝隙）。")]
        public float MergeGap = 0.035f;
        [Min(0.01f)]
        [Tooltip("非碰撞配对扫描间隔（秒），避免每帧全量两两检测。")]
        public float MergeScanInterval = 0.05f;
        [Min(0f)]
        [Tooltip("一次合成后全局近距扫描冷却秒数，默认 0 表示不额外限制。")]
        public float MergeCooldown = 0f;

        // ---- Push gating & fail settings -----------------------------------------
        /// <summary>Bodies slower than this count as settled (used by the push cooldown check).</summary>
        public float StableSpeed = 0.15f;

        [Header("Fail Warning (底部虚线失败判定)")]
        [Min(0f)]
        [Tooltip("最低杯底距离底部虚线小于该距离（世界单位）且未越线时，虚线闪烁预警。")]
        public float WarningDistance = 0.9f;
        [Min(0f)]
        [Tooltip("稳定杯子进入警戒距离后，持续达到该秒数才开始红黄脉冲预警。")]
        public float AlertOnDelay = 0.25f;
        [Min(0f)]
        [Tooltip("发射后的保护秒数，保护期内不参与警戒线预警和越线失败判定。")]
        public float LaunchGraceSeconds = 0.7f;
        [Tooltip("false 按杯底越过警戒线判定；true 按整杯越过（杯顶过线）判定。")]
        public bool WholeItemPastLine = false;
        [Min(0f)]
        [Tooltip("杯堆越线并稳定（低速）持续多少秒后判定失败。")]
        public float FailStableSeconds = 0.8f;
        [Min(0f)]
        [Tooltip("杯底越过底部虚线持续超过该时长（即使偶尔微动）也判定失败的安全兜底时间。")]
        public float MaxSecondsAboveLine = 6f;

        // ---- Items ----------------------------------------------------------------
        public float BombRadius = 0.26f;
        [HideInInspector]
        public float BombLingerSeconds = 1.2f;
        [Min(0.05f)]
        [Tooltip("炸弹固定引信秒数，从发射瞬间开始计时，不依赖碰撞，到点必爆。")]
        public float BombFuseSeconds = 1.5f;
        [Min(0f)]
        [Tooltip("引信预警窗口秒数（计时器保留字段；范围圈目前已改为全程显示，不再受此值控制）。")]
        public float BombBoomLeadSeconds = 0.5f;
        [Tooltip("开启后炸弹碰撞到杯子立即消除该杯子（旧行为）；默认关闭，只靠到点爆炸。")]
        public bool BombStrikeClearOnTouch = false;
        [Min(0.05f)]
        [Tooltip("椭圆爆炸的横向半径 rx（世界单位）；纵向半径 ry 按 explosion_range 图片宽高比（238/314）自动计算。")]
        public float BombExplosionRadius = 0.85f;
        [Min(0f)]
        [Tooltip("爆炸外圈（2 倍半径内）对未清除杯子的径向推离速度冲量基准。")]
        public float BombBlastForce = 4.5f;
        public float ReviveRemovalStagger = 0.06f;

        // ---- Materials ---------------------------------------------------------
        public float ElementBounciness = 0.02f;
        public float ElementFriction = 0.2f;
        public float WallFriction = 0.17f;

        public static float ToWorldX(float designX)
        {
            return designX / PixelsPerUnit;
        }

        public static float ToWorldY(float designYFromTop)
        {
            return (GameArt.DesignHeight - designYFromTop) / PixelsPerUnit;
        }

        public static Vector2 ToWorld(float designX, float designYFromTop)
        {
            return new Vector2(ToWorldX(designX), ToWorldY(designYFromTop));
        }

        public Vector2 TrayCenter => ToWorld((TrayLeft + TrayRight) * 0.5f, (TrayTop + TrayBottom) * 0.5f);
    }
}
