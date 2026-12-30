using System;
using JuiceZuneloCash.Runtime.Art;
using UnityEngine;

namespace JuiceZuneloCash.Runtime.Board
{
    [System.Serializable]
    public sealed class TierEllipseScale
    {
        [UnityEngine.Range(0.2f, 2f)]
        public float width = 1f;
        [UnityEngine.Range(0.2f, 2f)]
        public float height = 1f;

        public TierEllipseScale() { }

        public TierEllipseScale(float w, float h)
        {
            width = w;
            height = h;
        }
    }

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

        [Header("Physics Table Corners (GlassSim 物理边界四角，设计像素)")]
        /// <summary>关闭时使用原生默认物理梯形（不影响现状）；开启后 _sim.Table 使用下面四个设计像素角换算出的物理四角。</summary>
        [Tooltip("关闭=使用默认物理边界；开启=使用下方自定义四角（Scene 视图拖四角手柄也会自动开启）。拖拽只改物理边界，不改变坐标映射 k/offset。")]
        public bool UseCustomTableCorners = false;

        /// <summary>
        /// 四个角均为设计像素（540×1080 画板，左上角为原点，y 向下，与 ToWorldX/ToWorldY 同一坐标系）。
        /// 顺序严格对应 TableGeometry：farLeft → farRight → nearRight → nearLeft（0 远左、1 远右、2 近右、3 近左），
        /// 不能交换顺序，否则边方向与 InwardNormal 会反转朝桌外。
        /// </summary>
        [Tooltip("设计像素角（左上角原点）。顺序：远左(farLeft)，对应物理边 0→1 起点。")]
        public Vector2 TableFarLeft = new Vector2(84.4f, 328.8f);
        [Tooltip("设计像素角。顺序：远右(farRight)，对应物理边 0→1 终点、边 1→2 起点。")]
        public Vector2 TableFarRight = new Vector2(455.6f, 331.2f);
        [Tooltip("设计像素角。顺序：近右(nearRight)，对应物理边 1→2 终点、边 2→3 起点（注意不是近左）。")]
        public Vector2 TableNearRight = new Vector2(539.9f, 890.7f);
        [Tooltip("设计像素角。顺序：近左(nearLeft)，对应物理边 2→3 终点、边 3→0 起点。")]
        public Vector2 TableNearLeft = new Vector2(0.7f, 889.3f);

        /// <summary>Default shooter X (design px); slides left/right during play and resets on ClearBoard.</summary>
        public float ShooterX = 272f;
        /// <summary>Fixed shooter row (design px from top); position slides left/right, direction tilts slightly toward the rail vanishing point by AimConvergenceScale.</summary>
        public float ShooterY = 826f;

        // ---- Cups --------------------------------------------------------------
        [Header("Cups (杯子碰撞与缩放)")]
        /// <summary>Scale of the pending cup on the shooter (and its shadow). 1 matches the spawned cup size.</summary>
        public float CupScale = 1f;

        [Header("Launch (发射初速度)")]
        /// <summary>瞄准线宽度（世界单位），长度由瞄准距离决定。</summary>
        [Min(0.005f)]
        [Tooltip("瞄准线宽度（世界单位，0.04 对应 4 个设计像素），瞄准线长度根据前方碰撞距离自动计算。")]
        public float AimLineWidth = 0.04f;
        [Range(0f, 2f)]
        [Tooltip("瞄准线与发射方向向桌面侧边消失点内倾的强度：1=与 Juice 一致（左右移动时轻微向中心倾），0=始终竖直向上。")]
        public float AimConvergenceScale = 1f;

        [Header("Collision Mode (碰撞模式)")]
        [Tooltip("关闭=Juice 原版椭圆足印碰撞 PairFootprint（默认，最接近原版摩擦/碰撞方向）；开启=与 Cup.prefab 一致的胶囊碰撞（Capsule）。")]
        public bool UseCapsuleCollision = false;

        [Header("Ellipse Scale (椭圆碰撞范围缩放：全局乘数)")]
        [Range(0.2f, 2f)]
        [Tooltip("全局横向乘数（叠乘在下方各档位单独倍率之上），1.0=不额外缩放；各档单独调请用 Inspector 下方的“按档位椭圆倍率”面板或 Game 视图右上角调试面板滑条。")]
        public float EllipseWidthScale = 1f;
        [Range(0.2f, 2f)]
        [Tooltip("全局纵向乘数（叠乘在下方各档位单独倍率之上），1.0=不额外缩放；各档单独调请用 Inspector 下方的“按档位椭圆倍率”面板或 Game 视图右上角调试面板滑条。")]
        public float EllipseHeightScale = 1f;

        [HideInInspector]
        public TierEllipseScale[] TierEllipseScales = CreateDefaultTierScales();

        [Header("Collision Offset (碰撞椭圆相对贴图位置偏移)")]
        [Range(-30f, 80f)]
        [Tooltip("碰撞椭圆中心相对贴图锚点向上抬升的设计像素，默认 14 使椭圆从贴图底部上移到杯身内更贴合外边缘；0=贴在足印中心，负值下移；与 Scene 预览一致（仅椭圆模式生效）。")]
        public float CollisionLiftPixels = 14f;
        [Range(-40f, 40f)]
        [Tooltip("碰撞椭圆相对贴图的水平偏移（设计像素，正=右，负=左），默认 0，用于微调左右对齐贴图外边缘（仅椭圆模式生效）。")]
        public float CollisionOffsetXPixels = 0f;

        [Header("Capsule Physics (与 Cup.prefab 胶囊一致的物理碰撞)")]
        [Min(0.05f)]
        [Tooltip("胶囊碰撞缩放：1.0 = 与 Cup.prefab 胶囊完全一致（按档位贴图比例 FitCapsuleToSprite 后的尺寸），>1 放大、<1 缩小；同时缩放中心偏移与半径/半长。仅在开启 UseCapsuleCollision（胶囊碰撞模式）时生效。")]
        public float CapsuleColliderScale = 1f;

        [Min(0f)]
        [Tooltip("胶囊融合触发间隙（Unity 世界单位，0.03 ≈ 3 设计像素）：两胶囊外轮廓间隙 ≤ 此值即可融合。换算成物理单位传给内核 FuseGapOverride。仅在开启 UseCapsuleCollision（胶囊碰撞模式）时生效；关闭时恢复 Juice 原生 FuseGap=0.1。")]
        public float CapsuleFuseGap = 0.03f;

        [Header("Merge (合成表现)")]
        [Range(0f, 0.16f)]
        [Tooltip("合成旧杯向接触点收拢的秒数，0 关闭。")]
        public float MergeCollapseSeconds = 0.10f;

        [Min(0.1f)]
        [Tooltip("合成飞溅基准倍率。按原杯档位适度放大，限制高档连锁遮挡。")]
        public float MergeVfxScale = 1.4f;

        [Header("Bounce / Impact (弹力与冲击)")]
        [Min(0f)]
        [Tooltip("杯子初次碰撞时的相对速度上限（物理单位/秒），保持入射角，限制擦边滑速。发射合成的余速上限为该值的一半。0 关闭限速。")]
        public float LandingSpeedCap = 12f;

        [Range(0f, 1f)]
        [Tooltip("杯子首次撞击的恢复系数，决定沿碰撞法线分离的速度。低速接触和已经落地的杯子之间不回弹。")]
        public float LandingBounce = 0.16f;

        [Min(0f)]
        [Tooltip("落地/飞行非融合接触的切向摩擦系数，Juice 原值 0.1（普通桌面接触仍用 Grip 0.15）。")]
        public float LandingGrip = 0.1f;

        [Range(0f, 1f)]
        [Tooltip("飞行侧轨正碰反弹速度保留比例，Juice 原值 0.6（正碰反弹后速度大小按比例缩放）。")]
        public float RicochetKeepHeadOn = 0.6f;

        [Range(0f, 1f)]
        [Tooltip("飞行侧轨擦碰反弹速度保留比例，Juice 原值 0.9（与正碰比例按入射角正余弦混合）。")]
        public float RicochetKeepGlancing = 0.9f;

        [Min(0)]
        [Tooltip("单颗飞行杯侧轨最多反弹次数，Juice 原值 4；发射出生时写入 RicochetsLeft，用完后侧轨按普通墙不弹处理。")]
        public int MaxSideRailRicochets = 4;

        [Header("Friction / Decay (摩擦与滑动衰减)")]
        [Min(0f)]
        [Tooltip("墙摩擦/切向削减系数，Juice 原值 0.17：作用于墙接触切向摩擦与飞行撞墙切向衰减，调大贴墙更不易滑。")]
        public float WallGrip = 0.17f;
        [Min(0f)]
        [Tooltip("飞行期每秒衰减基数（pow(base, dt)），Juice 原值 0.9，调小如 0.8 可减少飞行/贴墙滑行距离。")]
        public float FlightDecayBase = 0.9f;
        [Min(0f)]
        [Tooltip("普通滑行每秒衰减基数（pow(base, dt)）。Juice 线上配置也是 0.1398，但实测线上撞击后滑行仅约 0.3~0.5 杯身（残余初速更小），故按实测滑行距离标定为 0.008（约 0.5~0.9 杯身）；调回 0.1398 为 Juice 配置值。")]
        public float SlideDecayBase = 0.008f;
        [Min(0f)]
        [Tooltip("滑行停止速度阈值（物理单位/秒），低于此速度直接归零停住。Juice 配置值 0.0098 会拖长低速蠕滑；默认 0.5 保留轻推后的短滑。")]
        public float RestSpeed = 0.5f;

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
        public float LaunchCooldown = 0.25f;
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

        // ---- Push gating & fail settings -----------------------------------------
        /// <summary>Speed threshold in Unity units used for fail/settle and push gating checks (read from mapped kernel velocity).</summary>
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
        [Header("Bomb (炸弹)")]
        [Min(0.05f)]
        public float BombRadius = 0.31f;
        [Min(0.1f)]
        [Tooltip("炸弹发射速度相对普通杯子的倍率。")]
        public float BombSpeedScale = 0.86f;
        [Range(0f, 1f)]
        [Tooltip("炸弹碰杯的恢复系数，独立于杯子之间的碰撞。")]
        public float BombLandingBounce = 0.05f;
        [HideInInspector]
        public float BombLingerSeconds = 1.2f;
        [Min(0.05f)]
        [Tooltip("炸弹固定引信秒数，从发射瞬间开始计时，不依赖碰撞，到点必爆。")]
        public float BombFuseSeconds = 2f;
        [Min(0f)]
        [Tooltip("引爆前多少秒渐显白色范围圈。设为 0 可隐藏范围提示。")]
        public float BombRangeLeadSeconds = 1.1f;
        [Min(0f)]
        [Tooltip("引爆前弹体轻微蓄力的时长，不影响范围圈。")]
        public float BombBoomLeadSeconds = 0.5f;
        [Tooltip("开启后炸弹碰撞到杯子立即消除该杯子（旧行为）；默认关闭，只靠到点爆炸。")]
        public bool BombStrikeClearOnTouch = false;
        [Min(0.05f)]
        [Tooltip("范围圈与实际爆炸共用的横向半径（世界单位）。")]
        public float BombExplosionRadius = 0.70f;
        [Range(0.25f, 1f)]
        [Tooltip("桌面透视下范围圈的高宽比，纵向清除判定同步变化。")]
        public float BombRangeAspect = 0.60f;
        [Min(0f)]
        [Tooltip("爆炸外圈（2 倍半径内）对未清除杯子的径向推离速度冲量基准。")]
        public float BombBlastForce = 4.5f;
        public float ReviveRemovalStagger = 0.06f;

        private static TierEllipseScale[] CreateDefaultTierScales()
        {
            var result = new TierEllipseScale[16];
            for (int i = 0; i < result.Length; i++) result[i] = new TierEllipseScale(1f, 1f);
            return result;
        }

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

        // 以下参数在 GlassSim 物理内核下不再生效，故集中注释隐藏并从代码字段移除。
        // Prefab YAML 里已有的同名旧键会被 Unity 反序列化忽略，不会报错（下次重新保存 Prefab 时旧键自动消失）。
        #region 已废弃的 Legacy 物理参数（已注释，不参与编译）
        // // ---- Cups: legacy collider shape ----
        // /// <summary>Legacy Unity collider ratio (colliders are disabled under GlassSim; kept for prefab serialization).</summary>
        // public float ColliderWidthRatio = 0.9f;
        //
        // /// <summary>Cups taller than this (height / width) get a capsule instead of a circle.</summary>
        // public float CapsuleAspect = 1.4f;
        //
        // /// <summary>Capsule height relative to the slice height.</summary>
        // public float CapsuleHeightRatio = 0.92f;
        //
        // /// <summary>Legacy LaunchSpeed (world units/s); GlassSim uses GlassTuning.Launch.Speed 44.08 / Tier1Speed 41.72.</summary>
        // [Min(0f)]
        // [Tooltip("Legacy 字段：GlassSim 下不再生效（初速度使用内核 GlassTuning.Launch 常量），保留仅供 prefab 序列化兼容。")]
        // public float LaunchSpeed = 14f;
        //
        // /// <summary>Zero in top-down mode; rigidbodies also force gravityScale = 0. Kept for prefab serialization.</summary>
        // public float Gravity = 0f;
        // /// <summary>Legacy angled-aim limit; aim direction is now fixed straight up. Kept for prefab serialization.</summary>
        // [HideInInspector]
        // public float MaxAimAngle = 50f;
        // /// <summary>Legacy linear drag value kept for prefab serialization; GlassSim owns velocity decay.</summary>
        // [HideInInspector]
        // public float SlideDrag = 3.0f;
        // /// <summary>Legacy per-second slide decay; GlassSim uses GlassTuning.Slide.DecayBase (0.1398).</summary>
        // public float SlideDecayBase = 0.22f;
        // /// <summary>Legacy rest speed; GlassSim uses GlassTuning.Slide.RestSpeed (0.0098).</summary>
        // public float RestSpeed = 0.04f;
        //
        // [Header("Cell Target Merge (可选：限制只在 Cell 墙附近合成)")]
        // /// <summary>Legacy Cell-wall merge gate (not used by GlassSim; kept for prefab serialization).</summary>
        // [Tooltip("Legacy 字段：GlassSim 下按 fuseGap 接触由内核融合，此开关不再生效，保留仅供序列化兼容。")]
        // public bool MergeOnlyAtCell = false;
        // /// <summary>Legacy Cell merge reach (not used by GlassSim).</summary>
        // public float CellMergeReach = 0.6f;
        //
        // [Header("Merge Inertia")]
        // [Tooltip("Legacy 字段：GlassSim 合成在足印中点生成新杯，不再施加原地升档惯性速度，此值不再生效。")]
        // public float MergeInertiaSpeed = 0.5f;
        //
        // [Header("Proximity Merge (近距离开缝合成)")]
        // [Min(0f)]
        // [Tooltip("Legacy 字段：GlassSim 融合距离使用内核 fusion.fuseGap (0.1)，此值不再生效。")]
        // public float MergeGap = 0.035f;
        // [Min(0.01f)]
        // [Tooltip("Legacy 字段：GlassSim 由内核每步接触扫描驱动，不再使用周期扫描间隔。")]
        // public float MergeScanInterval = 0.05f;
        // [Min(0f)]
        // [Tooltip("Legacy 字段：GlassSim 融合冷却由内核 FuseCooldown / fusion.cooldown 控制，此值不再生效。")]
        // public float MergeCooldown = 0f;
        //
        // public float ElementBounciness = 0.02f;
        // public float ElementFriction = 0.2f;
        // public float WallFriction = 0.17f;
        #endregion
    }
}
