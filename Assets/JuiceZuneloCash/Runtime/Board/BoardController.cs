using System;
using System.Collections;
using System.Collections.Generic;
using JuiceZuneloCash.Core.Board;
using JuiceZuneloCash.Core.GlassSim;
using JuiceZuneloCash.Core.Items;
using JuiceZuneloCash.Core.Session;
using JuiceZuneloCash.Runtime.Art;
using UnityEngine;
using UnityEngine.EventSystems;

namespace JuiceZuneloCash.Runtime.Board
{
    public enum BoardState
    {
        Playing,

        Failed,
    }

    public enum FailWarningState
    {
        Normal = 0,
        Approaching = 1,
        Crossing = 2,
    }

    /// <summary>
    /// The board driven by the GlassSimulation kernel. Cups are pure views (MergeElement) synced from
    /// kernel bodies; merges come from GlassSimulation.Fused and are reported to GameSession in Update.
    /// Launch direction is fixed straight up while the shooter slides left/right.
    /// </summary>
    public sealed class BoardController : MonoBehaviour
    {
        [SerializeField] private BoardSettings _settings = new BoardSettings();

        [Header("Cup Prefab")]
        [Tooltip("桌上杯子的 Prefab（视图组件 MergeElement；运行时禁用其刚体与碰撞体）。")]
        [SerializeField] private MergeElement _cupPrefab;

        public MergeElement CupPrefab
        {
            get => _cupPrefab;
            set => _cupPrefab = value;
        }

        [Header("VFX")]
        [SerializeField] private BoardVfxController _vfx;

        [Header("Debug Gizmos")]
        [SerializeField] private bool _debugDrawCupColliders = false;
        [SerializeField] private bool _debugDrawContactEllipses = false;
        [SerializeField] private bool _debugDrawFootprintMarkers = true;

        public BoardVfxController Vfx => _vfx;

        public bool DebugDrawCupColliders { get => _debugDrawCupColliders; set => _debugDrawCupColliders = value; }
        public bool DebugDrawContactEllipses { get => _debugDrawContactEllipses; set => _debugDrawContactEllipses = value; }
        public bool DebugDrawFootprintMarkers { get => _debugDrawFootprintMarkers; set => _debugDrawFootprintMarkers = value; }

        [Header("Cell Target Wall")]

        private readonly List<MergeElement> _elements = new List<MergeElement>();
        private readonly List<BombBehaviour> _bombs = new List<BombBehaviour>();
        private readonly Dictionary<int, MergeElement> _viewsByHandle = new Dictionary<int, MergeElement>();
        private readonly Dictionary<int, BombBehaviour> _bombByHandle = new Dictionary<int, BombBehaviour>();
        private readonly Queue<GlassFusionEvent> _fusionEventQueue = new Queue<GlassFusionEvent>(128);
        private readonly List<int> _tempHandles = new List<int>(128);

        private struct CollapsingCup
        {
            public MergeElement View;
            public Vector3 Start, Target, Scale;
            public float Elapsed;
        }

        private readonly List<CollapsingCup> _collapsing = new List<CollapsingCup>(8);
        private GlassSimulation _sim;
        private GlassBoardMapping _mapping;

        private GameSession _session;
        private Camera _camera;
        private GameArt _art;
        private Transform _root;
        private SpriteRenderer _floorLine;
        private SpriteRenderer _failLine;
        private SpriteRenderer _aimLine;
        private SpriteRenderer _shooterCup;
        private SpriteRenderer _shooterShadow;
        private SpriteRenderer _targetingDimmer;
        private SpriteRenderer _blastGlow;
        private const float BlastFlashSeconds = 0.16f;
        private const float BlastShakeHeight = 0.18f;
        private const float BlastShakeWidth = BlastShakeHeight * 0.27f;
        private AudioClip _bombPop;
        private AudioSource _bombAudio;
        private float _blastGlowStart;
        private float _blastGlowRadius;
        private BoardVfxEffect _shooterFuseGlow;
        private float _shakeUntil;
        private float _shakeDuration;
        private Vector3 _shakeAppliedOffset;
        private SpriteRenderer _backgroundRenderer;
        private const float TargetingDimmerAlpha = 0.78f;
        private SpriteRenderer _cover;
        private CupLayerManager _cupLayers;
        private Vector2 _coverBaseScale;
        private BoardState _state = BoardState.Playing;
        private bool _inputEnabled = true;
        private bool _modalPaused;
        private ItemType? _targetingItem;
        private bool _bombArmed;
        private bool _aiming;
        private float _shooterWorldX = -1f;
        private float _launchCooldownUntil;
        private float _lastPushAt = -100f;
        private float _aboveTimer;
        private float _stableTimer;
        private float _alertTimer;
        private FailWarningState _warningState = FailWarningState.Normal;
        private float _stackTop = float.MinValue;

        public BoardSettings Settings => _settings;

        public Camera BoardCamera => _camera;

        private GlassPhysicsDebugDrawer _physicsDebugDrawer;

        public GlassPhysicsDebugDrawer PhysicsDebug => EnsurePhysicsDebugDrawer();

        private GlassPhysicsDebugDrawer EnsurePhysicsDebugDrawer()
        {
            if (_physicsDebugDrawer == null) _physicsDebugDrawer = GetComponent<GlassPhysicsDebugDrawer>();
            if (_physicsDebugDrawer == null) _physicsDebugDrawer = gameObject.AddComponent<GlassPhysicsDebugDrawer>();
            _physicsDebugDrawer.Initialize(this);
            return _physicsDebugDrawer;
        }

        public GlassSimulation Simulation => _sim;

        public GlassBoardMapping Mapping
        {
            get
            {
                EnsureSimulation();
                return _mapping;
            }
        }

        // Legacy LaunchSpeed 属性已随 BoardSettings 废弃字段一并停用（GlassSimulation 使用 GlassTuning.Launch 初速度）。
        // public float LaunchSpeed
        // {
        //     get { return _settings.LaunchSpeed; }
        //     set { _settings.LaunchSpeed = Mathf.Max(0f, value); }
        // }

        public BoardState State => _state;

        public bool IsInputEnabled => _inputEnabled && _state == BoardState.Playing;

        public bool IsAiming => _aiming;

        public ItemType? TargetingItem => _targetingItem;

        public bool IsBombArmed => _bombArmed;

        public bool IsWarning => _warningState != FailWarningState.Normal;

        public FailWarningState WarningState => _warningState;

        public int AliveBombCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _bombs.Count; i++)
                {
                    if (_bombs[i] != null) count++;
                }
                return count;
            }
        }

        public float StackTop => _stackTop;

        public float FailLineWorldY => BoardSettings.ToWorldY(_settings.FailLineY);

        public float FloorWorldY => _floorLine != null ? _floorLine.transform.position.y : BoardSettings.ToWorldY(_settings.TrayBottom);

        public Vector2 ShooterPosition => new Vector2(ShooterWorldX, BoardSettings.ToWorldY(_settings.ShooterY));

        public float ShooterWorldX => _shooterWorldX >= 0f ? _shooterWorldX : BoardSettings.ToWorldX(_settings.ShooterX);

        public int ShooterTier => _bombArmed || _session == null ? 0 : _session.Dispenser.CurrentTier;

        public bool IsBombOnShooter => _bombArmed;

        public int AliveCount
        {
            get
            {
                if (_sim == null) return 0;
                int count = 0;
                for (int i = 0; i < _sim.BodyCount; i++)
                {
                    GlassBody b = _sim.GetBodyAt(i);
                    if (!b.Retired) count++;
                }
                return count;
            }
        }

        public bool HasHighTier
        {
            get
            {
                if (_sim == null) return false;
                int threshold = _session != null ? _session.Config.Dispenser.HighTierThreshold : int.MaxValue;
                for (int i = 0; i < _sim.BodyCount; i++)
                {
                    GlassBody b = _sim.GetBodyAt(i);
                    if (!b.Retired && !b.IsBomb && b.Tier >= threshold) return true;
                }
                return false;
            }
        }

        public event Action Failed;

        public event Action<MergeReport> Merged;

        /// <summary>最近一次合成的世界坐标位置，供 UI 飞钱动效定位起点。</summary>
        public Vector2 LastMergeUnityPosition { get; private set; }

        public event Action<bool> WarningChanged;

        public event Action<int> Launched;

        public event Action<int> ElementDestroyed;

        public event Action<MergeElement, ItemType> ElementSelected;

        public event Action<ItemType?> TargetingChanged;

        public event Action<bool> BombArmedChanged;

        public event Action<int> BombExploded;

        public event Action<int> Revived;

        public event Action Restarted;

        public event Action DispenserChanged;

        public void Initialize(GameSession session, Camera camera, GameArt art)
        {
            if (_session != null)
            {
                _session.Dispenser.Changed -= RefreshShooterVisuals;
                _session.Dispenser.Changed -= OnDispenserChanged;
            }

            _session = session;
            _camera = camera;
            _art = art;
            _session.Dispenser.Changed += RefreshShooterVisuals;
            _session.Dispenser.Changed += OnDispenserChanged;

            EnsureSimulation();

            EnsureCupLayerManager();
            Build();
            ClearBoard();
        }

        private static readonly GlassVec2[] DefaultPhysicsCorners =
        {
            new GlassVec2(-6.24f, 8.50f),
            new GlassVec2(6.36f, 8.42f),
            new GlassVec2(9.22f, -10.57f),
            new GlassVec2(-9.08f, -10.52f)
        };

        private float _mappingTrayTop = float.MinValue;
        private float _mappingBottomWall = float.MinValue;
        private float _mappingCenterX = float.MinValue;
        private float _appliedCapsuleScale = -1f;
        private float _appliedCapsuleFuseGapUnity = -1f;
        private float _appliedCapsuleK = -1f;

        private void EnsureSimulation()
        {
            if (_sim == null)
            {
                _sim = new GlassSimulation { MaxTierVanishes = true };
                SubscribeSim();
            }
            EnsurePhysicsDebugDrawer();
            SyncImpactSettings();
            // Mapping is ALWAYS built from the baseline table so custom corners never change k or offset.
            // Rebuild only when baseline inputs change (zero allocation per frame in steady state).
            float topY = BoardSettings.ToWorldY(_settings.TrayTop);
            float bottomY = BoardSettings.ToWorldY(_settings.BottomWallY);
            float centerX = BoardSettings.ToWorldX((_settings.TrayLeft + _settings.TrayRight) * 0.5f);
            if (_mapping == null || _mappingTrayTop != topY || _mappingBottomWall != bottomY || _mappingCenterX != centerX)
            {
                _mapping = GlassBoardMapping.FromTable(TableGeometry.CreateDefault(), topY, bottomY, centerX);
                _mappingTrayTop = topY;
                _mappingBottomWall = bottomY;
                _mappingCenterX = centerX;
                _appliedCapsuleK = -1f;
            }
            SyncCollisionModeSettings();
        }

        private void SyncImpactSettings()
        {
            if (_sim == null || _settings == null) return;
            _sim.LandingSpeedCap = Mathf.Max(0f, _settings.LandingSpeedCap);
            _sim.LandingBounce = Mathf.Clamp01(_settings.LandingBounce);
            _sim.BombLandingBounce = Mathf.Clamp01(_settings.BombLandingBounce);
            _sim.LandingGrip = Mathf.Max(0f, _settings.LandingGrip);
            _sim.RicochetKeepHeadOn = Mathf.Clamp01(_settings.RicochetKeepHeadOn);
            _sim.RicochetKeepGlancing = Mathf.Clamp01(_settings.RicochetKeepGlancing);
            _sim.MaxRicochets = Mathf.Max(0, _settings.MaxSideRailRicochets);
            _sim.WallGrip = Mathf.Max(0f, _settings.WallGrip);
            _sim.FlightDecayBase = Mathf.Max(0f, _settings.FlightDecayBase);
            _sim.SlideDecayBase = Mathf.Max(0f, _settings.SlideDecayBase);
            _sim.RestSpeed = Mathf.Max(0f, _settings.RestSpeed);
            _sim.PairWidthScale = Mathf.Max(0.05f, _settings.EllipseWidthScale);
            _sim.PairHeightScale = Mathf.Max(0.05f, _settings.EllipseHeightScale);
            TierEllipseScale[] scales = _settings.TierEllipseScales;
            for (int i = 0; i < 16; i++)
            {
                float w = 1f, h = 1f;
                if (scales != null && i < scales.Length && scales[i] != null)
                {
                    if (scales[i].width > 0f) w = scales[i].width;
                    if (scales[i].height > 0f) h = scales[i].height;
                }
                if (_sim.PairTierWidthScale != null && i < _sim.PairTierWidthScale.Length) _sim.PairTierWidthScale[i] = w;
                if (_sim.PairTierHeightScale != null && i < _sim.PairTierHeightScale.Length) _sim.PairTierHeightScale[i] = h;
            }
        }

        private void SyncCollisionModeSettings()
        {
            if (_sim == null || _settings == null || _mapping == null) return;
            bool capsule = _settings.UseCapsuleCollision;
            bool modeChanged = _sim.CollisionMode != (capsule ? GlassCollisionMode.Capsule : GlassCollisionMode.PairFootprint);
            float k = _mapping.UnityPerPhysics;

            if (!capsule)
            {
                _sim.CollisionMode = GlassCollisionMode.PairFootprint;
                _sim.FuseGapOverride = -1f;
            }
            else
            {
                _sim.CollisionMode = GlassCollisionMode.Capsule;
                _sim.FuseGapOverride = Mathf.Max(0f, _settings.CapsuleFuseGap) * _mapping.PhysicsPerUnity;
                _appliedCapsuleFuseGapUnity = _settings.CapsuleFuseGap;

                bool scaleOrKChanged = _appliedCapsuleScale != _settings.CapsuleColliderScale || _appliedCapsuleK != k;
                if (modeChanged || scaleOrKChanged)
                {
                    foreach (KeyValuePair<int, MergeElement> kv in _viewsByHandle)
                    {
                        SyncCapsuleToKernel(kv.Value);
                    }
                    _appliedCapsuleScale = _settings.CapsuleColliderScale;
                }
            }

            _appliedCapsuleK = k;
        }

        public GlassBoardMapping GetBaselineMapping()
        {
            return GlassBoardMapping.FromTable(
                TableGeometry.CreateDefault(),
                BoardSettings.ToWorldY(_settings.TrayTop),
                BoardSettings.ToWorldY(_settings.BottomWallY),
                BoardSettings.ToWorldX((_settings.TrayLeft + _settings.TrayRight) * 0.5f));
        }

        /// <summary>
        /// Applies UseCustomTableCorners / TableFarLeft..TableNearLeft to _sim.Table. Idempotent and zero-allocation
        /// when corners are unchanged; k/offset of _mapping never change. Callable in Edit or Play mode.
        /// </summary>
        public void ApplyTableGeometryFromSettings()
        {
            EnsureSimulation();
            GlassVec2 c0, c1, c2, c3;
            if (_settings.UseCustomTableCorners)
            {
                GlassBoardMapping map = _mapping;
                float ppu = BoardSettings.PixelsPerUnit;
                float dh = GameArt.DesignHeight;
                GlassVec2 u0 = GlassBoardMapping.DesignPxToUnity(new GlassVec2(_settings.TableFarLeft.x, _settings.TableFarLeft.y), ppu, dh);
                GlassVec2 u1 = GlassBoardMapping.DesignPxToUnity(new GlassVec2(_settings.TableFarRight.x, _settings.TableFarRight.y), ppu, dh);
                GlassVec2 u2 = GlassBoardMapping.DesignPxToUnity(new GlassVec2(_settings.TableNearRight.x, _settings.TableNearRight.y), ppu, dh);
                GlassVec2 u3 = GlassBoardMapping.DesignPxToUnity(new GlassVec2(_settings.TableNearLeft.x, _settings.TableNearLeft.y), ppu, dh);
                c0 = map.ToPhysics(u0);
                c1 = map.ToPhysics(u1);
                c2 = map.ToPhysics(u2);
                c3 = map.ToPhysics(u3);

                if (!CornersEqual(_sim.Table.Corners, c0, c1, c2, c3))
                {
                    _sim.Table = new TableGeometry(c0, c1, c2, c3);
                }
            }
            else
            {
                c0 = DefaultPhysicsCorners[0];
                c1 = DefaultPhysicsCorners[1];
                c2 = DefaultPhysicsCorners[2];
                c3 = DefaultPhysicsCorners[3];
                if (!CornersEqual(_sim.Table.Corners, c0, c1, c2, c3))
                {
                    _sim.Table = TableGeometry.CreateDefault();
                }
            }
        }

        private static bool CornersEqual(GlassVec2[] corners, GlassVec2 c0, GlassVec2 c1, GlassVec2 c2, GlassVec2 c3)
        {
            return corners != null && corners.Length == 4
                && Near(corners[0], c0) && Near(corners[1], c1) && Near(corners[2], c2) && Near(corners[3], c3);
        }

        private static bool Near(GlassVec2 a, GlassVec2 b)
        {
            return Mathf.Abs(a.X - b.X) <= 1e-5f && Mathf.Abs(a.Y - b.Y) <= 1e-5f;
        }

        public void GetConfiguredPhysicsCorners(out GlassVec2 c0, out GlassVec2 c1, out GlassVec2 c2, out GlassVec2 c3)
        {
            if (!_settings.UseCustomTableCorners)
            {
                c0 = DefaultPhysicsCorners[0];
                c1 = DefaultPhysicsCorners[1];
                c2 = DefaultPhysicsCorners[2];
                c3 = DefaultPhysicsCorners[3];
                return;
            }

            GlassBoardMapping map = _mapping ?? GetBaselineMapping();
            float ppu = BoardSettings.PixelsPerUnit;
            float dh = GameArt.DesignHeight;
            c0 = map.ToPhysics(GlassBoardMapping.DesignPxToUnity(new GlassVec2(_settings.TableFarLeft.x, _settings.TableFarLeft.y), ppu, dh));
            c1 = map.ToPhysics(GlassBoardMapping.DesignPxToUnity(new GlassVec2(_settings.TableFarRight.x, _settings.TableFarRight.y), ppu, dh));
            c2 = map.ToPhysics(GlassBoardMapping.DesignPxToUnity(new GlassVec2(_settings.TableNearRight.x, _settings.TableNearRight.y), ppu, dh));
            c3 = map.ToPhysics(GlassBoardMapping.DesignPxToUnity(new GlassVec2(_settings.TableNearLeft.x, _settings.TableNearLeft.y), ppu, dh));
        }

        private void SubscribeSim()
        {
            _sim.Spawned += OnSimSpawned;
            _sim.Removed += OnSimRemoved;
            _sim.Fused += OnSimFused;
            _sim.CupImpact += OnBombImpact;
        }

        private void UnsubscribeSim()
        {
            if (_sim == null) return;
            _sim.Spawned -= OnSimSpawned;
            _sim.Removed -= OnSimRemoved;
            _sim.Fused -= OnSimFused;
            _sim.CupImpact -= OnBombImpact;
        }

        private void OnDestroy()
        {
            UnsubscribeSim();
            if (_session != null)
            {
                _session.Dispenser.Changed -= RefreshShooterVisuals;
                _session.Dispenser.Changed -= OnDispenserChanged;
            }
        }

        // ---- Setup ------------------------------------------------------------

        public void BuildStaticContentInEditor(GameArt art)
        {
            if (art != null)
            {
                _art = art;
            }

            Build();
        }

        private void Build()
        {
            Transform existingTable = transform.Find("Table");
            _root = existingTable != null ? existingTable : new GameObject("Table").transform;
            if (_root.parent != transform)
            {
                _root.SetParent(transform, false);
            }

            BuildBackgrounds();
            BuildBounds();

            Sprite deadline = _art.Get(GameArt.FailLine);
            Vector2 lineSize = deadline != null ? GameArt.DesignSize(deadline) / BoardSettings.PixelsPerUnit : new Vector2(5f, 0.06f);
            float trayWidth = BoardSettings.ToWorldX(_settings.TrayRight - _settings.TrayLeft);
            float lineX = BoardSettings.ToWorldX((_settings.TrayLeft + _settings.TrayRight) * 0.5f);
            Vector3 lineScale = new Vector3(trayWidth / lineSize.x, 1f, 1f);

            _floorLine = EnsureWorldSprite("FloorLine", deadline, new Vector2(lineX, FloorWorldY), 0, out bool floorCreated);
            if (floorCreated) _floorLine.transform.localScale = lineScale;
            _failLine = EnsureWorldSprite("FailLine", deadline, new Vector2(lineX, FailLineWorldY), 0, out bool failCreated);
            if (failCreated) _failLine.transform.localScale = lineScale;
            _failLine.enabled = false;

            _aimLine = EnsureWorldSprite("AimLine", _art.Get(GameArt.AimLine), ShooterPosition, CupLayerManager.AimLineSortingOrder, out bool aimCreated);
            if (aimCreated) _aimLine.transform.localScale = Vector3.one;
            _aimLine.enabled = false;

            _shooterCup = EnsureWorldSprite("ShooterCup", null, ShooterPosition, CupLayerManager.ShooterSortingOrder, out _);
            _shooterShadow = EnsureWorldSprite("ShooterShadow", _art.Get(GameArt.CupShadow), ShooterPosition + new Vector2(0f, -0.2f), CupLayerManager.MaxShadowSortingOrder, out _);

            // Older board prefabs include a shared marker. Each live bomb now owns its range.
            EnsureWorldSprite("Explosion", _art.Get(GameArt.Explosion), ShooterPosition, CupLayerManager.ExplosionSortingOrder, out _).enabled = false;

            _blastGlow = EnsureWorldSprite("BlastGlow", _art.Get(GameArt.Glow), ShooterPosition, CupLayerManager.ExplosionSortingOrder + 1, out _);
            _blastGlow.enabled = false;

            Transform existingDimmer = _root.Find("TargetingDimmer");
            if (existingDimmer != null)
            {
                if (Application.isPlaying) Destroy(existingDimmer.gameObject);
                else DestroyImmediate(existingDimmer.gameObject);
            }

            if (_backgroundRenderer != null)
            {
                GameObject dimGo = Instantiate(_backgroundRenderer.gameObject, _root, false);
                dimGo.name = "TargetingDimmer";
                dimGo.transform.localScale = _backgroundRenderer.transform.localScale;
                dimGo.transform.position = new Vector3(ShooterPosition.x, ShooterPosition.y, _backgroundRenderer.transform.position.z);
                _targetingDimmer = dimGo.GetComponent<SpriteRenderer>();
                _targetingDimmer.sortingOrder = CupLayerManager.MinCupSortingOrder - 1;
                _targetingDimmer.color = new Color(0f, 0f, 0f, TargetingDimmerAlpha);
                _targetingDimmer.enabled = false;
            }
        }

        private void BuildBackgrounds()
        {
            Sprite background = _art.Get(GameArt.GameBackground);
            if (background == null)
            {
                return;
            }

            Sprite cover = _art.Get(GameArt.CoverBackground) ?? background;
            Vector2 size = GameArt.DesignSize(background) / BoardSettings.PixelsPerUnit;
            Vector2 coverSize = GameArt.DesignSize(cover) / BoardSettings.PixelsPerUnit;
            float width = GameArt.DesignWidth / BoardSettings.PixelsPerUnit;
            float height = GameArt.DesignHeight / BoardSettings.PixelsPerUnit;

            _coverBaseScale = new Vector2(width / coverSize.x, height / coverSize.y);
            _cover = EnsureWorldSprite("BackgroundCover", cover, new Vector2(width * 0.5f, height * 0.5f), -11, out bool coverCreated);
            if (coverCreated)
            {
                _cover.transform.localScale = new Vector3(_coverBaseScale.x, _coverBaseScale.y, 1f);
            }

            SpriteRenderer main = EnsureWorldSprite("Background", background, new Vector2(width * 0.5f, height * 0.5f), -10, out bool mainCreated);
            _backgroundRenderer = main;
            if (mainCreated)
            {
                main.transform.localScale = new Vector3(width / size.x, height / size.y, 1f);
            }
        }

        private void BuildBounds()
        {
            // Legacy rectangular BoxCollider2D walls are kept as named nodes for prefab hierarchy only;
            // they never participate in collision (GlassSimulation.TableGeometry owns trapezoid edges).
            float left = BoardSettings.ToWorldX(_settings.TrayLeft);
            float right = BoardSettings.ToWorldX(_settings.TrayRight);
            float bottom = BoardSettings.ToWorldY(_settings.BottomWallY);
            float top = BoardSettings.ToWorldY(_settings.TrayTop);
            float wallHeight = top - bottom;
            float wallThickness = 0.2f;

            EnsureBox("WallLeft", new Vector2(left - wallThickness * 0.5f, bottom + wallHeight * 0.5f), new Vector2(wallThickness, wallHeight));
            EnsureBox("WallRight", new Vector2(right + wallThickness * 0.5f, bottom + wallHeight * 0.5f), new Vector2(wallThickness, wallHeight));
            EnsureBox("Ceiling", new Vector2((left + right) * 0.5f, top + wallThickness * 0.5f), new Vector2(right - left + wallThickness * 2f, wallThickness));
            EnsureBox("BottomWall", new Vector2((left + right) * 0.5f, bottom - wallThickness * 0.5f), new Vector2(right - left + wallThickness * 2f, wallThickness));
        }

        private void EnsureBox(string name, Vector2 position, Vector2 size)
        {
            Transform child = _root.Find(name);
            if (child != null)
            {
                BoxCollider2D existing = child.GetComponent<BoxCollider2D>();
                if (existing != null) existing.enabled = false;
                return;
            }

            GameObject created = CreateBox(name, position, size);
            BoxCollider2D col = created.GetComponent<BoxCollider2D>();
            if (col != null) col.enabled = false;
        }

        private SpriteRenderer EnsureWorldSprite(string name, Sprite sprite, Vector2 position, int sortingOrder, out bool created)
        {
            Transform child = _root.Find(name);
            if (child != null)
            {
                SpriteRenderer existing = child.GetComponent<SpriteRenderer>();
                if (existing != null)
                {
                    if (existing.sprite == null && sprite != null)
                    {
                        existing.sprite = sprite;
                    }
                    existing.sortingOrder = sortingOrder;
                    created = false;
                    return existing;
                }
            }

            created = true;
            return CreateWorldSprite(name, sprite, position, sortingOrder);
        }

        public void FrameVisibleArea(float worldWidth, float worldHeight)
        {
            if (_cover == null)
            {
                return;
            }

            float baseWidth = GameArt.DesignWidth / BoardSettings.PixelsPerUnit;
            float baseHeight = GameArt.DesignHeight / BoardSettings.PixelsPerUnit;
            // Leave bleed on the backing sprite only. The aligned tabletop stays at design scale.
            float scaleX = Mathf.Max(baseWidth, worldWidth) / baseWidth;
            float scaleY = (Mathf.Max(baseHeight, worldHeight) + 2f * BlastShakeHeight) / baseHeight;
            _cover.transform.localScale = new Vector3(_coverBaseScale.x * scaleX, _coverBaseScale.y * scaleY, 1f);
            _cover.transform.position = new Vector2(baseWidth * 0.5f, Mathf.Max(baseHeight, worldHeight) * 0.5f);
        }

        private GameObject CreateBox(string name, Vector2 position, Vector2 size)
        {
            var gameObject = new GameObject(name);
            gameObject.transform.SetParent(_root, false);
            gameObject.transform.position = position;
            BoxCollider2D collider = gameObject.AddComponent<BoxCollider2D>();
            collider.size = size;
            collider.enabled = false;
            return gameObject;
        }

        private SpriteRenderer CreateWorldSprite(string name, Sprite sprite, Vector2 position, int sortingOrder)
        {
            var gameObject = new GameObject(name);
            gameObject.transform.SetParent(_root, false);
            gameObject.transform.position = position;
            SpriteRenderer renderer = gameObject.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = sortingOrder;
            return renderer;
        }

        // ---- Frame ------------------------------------------------------------

        private void Update()
        {
            if (_session == null || _sim == null)
            {
                return;
            }

            ApplyTableGeometryFromSettings();
            SyncCollisionModeSettings();
            SyncImpactSettings();
            TickCupFeedback(Time.deltaTime);
            _sim.AdvanceFrame(Time.deltaTime);
            ProcessMergeQueue();
            UpdateBombTouchClear();
            // A detonation removes its own entry. Tick after physics, before checking the fail line.
            for (int i = _bombs.Count - 1; i >= 0; i--)
            {
                if (_bombs[i] != null) _bombs[i].TickFuse(Time.deltaTime);
            }
            UpdateTableBounds();
            UpdateFailDetection(Time.deltaTime);
            UpdateInput();
            UpdateVisuals();
        }

        private void LateUpdate()
        {
            TickCameraShake();
            SyncViews();
            if (_physicsDebugDrawer != null) _physicsDebugDrawer.RenderFrame();
        }

        private void TickCameraShake()
        {
            if (_camera == null)
            {
                return;
            }

            if (_shakeAppliedOffset != Vector3.zero)
            {
                _camera.transform.position -= _shakeAppliedOffset;
                _shakeAppliedOffset = Vector3.zero;
            }

            if (!Application.isPlaying || Time.unscaledTime >= _shakeUntil || _shakeDuration <= 0f)
            {
                return;
            }

            float t = 1f - (_shakeUntil - Time.unscaledTime) / _shakeDuration;
            float envelope = Mathf.Pow(1f - Mathf.Clamp01(t), 1.8f);
            float phase = t * 2f * Mathf.PI * 2f;
            // Never expose the side of the backing sprite on edge-to-edge phones.
            float sideRoom = _cover != null ? _cover.bounds.extents.x - _camera.orthographicSize * _camera.aspect : 0f;
            Vector3 offset = new Vector3(
                Mathf.Cos(phase) * Mathf.Clamp(sideRoom, 0f, BlastShakeWidth) * envelope,
                Mathf.Cos(phase * 1.12f) * BlastShakeHeight * envelope,
                0f);
            _camera.transform.position += offset;
            _shakeAppliedOffset = offset;
        }

        // ---- Kernel events and views -------------------------------------------

        private void OnSimSpawned(GlassSpawnEvent e)
        {
            if (_sim == null) return;
            _sim.TryGetBody(e.Handle, out GlassBody body);

            if (body.IsBomb || e.Tier == 17)
            {
                if (_bombByHandle.ContainsKey(e.Handle)) return;
                var gameObject = new GameObject("Bomb");
                gameObject.transform.SetParent(_root, false);
                gameObject.AddComponent<Rigidbody2D>();
                gameObject.AddComponent<CircleCollider2D>();
                gameObject.transform.position = GetViewRootUnity(in body);
                var bomb = gameObject.AddComponent<BombBehaviour>();
                bomb.PhysicsHandle = e.Handle;
                bomb.Setup(this, _art, _shooterFuseGlow);
                _shooterFuseGlow = null;
                float bombPhysR = Mathf.Max(0.05f, _settings.BombRadius * _mapping.PhysicsPerUnity * Mathf.Max(0.05f, _settings.CapsuleColliderScale));
                _sim.ConfigureCapsule(e.Handle, 0f, 0f, bombPhysR * 2f, bombPhysR * 2f);
                _bombByHandle.Add(e.Handle, bomb);
                _bombs.Add(bomb);
                return;
            }

            if (_viewsByHandle.ContainsKey(e.Handle)) return;
            Vector2 worldPos = GetViewRootUnity(in body);
            MergeElement element;
            GameObject cupGo;
            if (_cupPrefab != null)
            {
                element = Instantiate(_cupPrefab, _root, false);
                cupGo = element.gameObject;
                cupGo.transform.position = worldPos;
            }
            else
            {
                cupGo = new GameObject("Cup" + e.Tier);
                cupGo.transform.SetParent(_root, false);
                cupGo.transform.position = worldPos;
                cupGo.AddComponent<Rigidbody2D>();
                var visual = new GameObject("Visual");
                visual.transform.SetParent(cupGo.transform, false);
                visual.AddComponent<SpriteRenderer>();
                element = cupGo.AddComponent<MergeElement>();
            }

            cupGo.name = "Cup" + e.Tier;
            element.PhysicsHandle = e.Handle;
            element.Setup(this, e.Tier, _art);
            _viewsByHandle.Add(e.Handle, element);
            _elements.Add(element);
            EnsureCupLayerManager().Register(element);
            element.ApplyViewTransform(worldPos, body.Growth);
            SyncCapsuleToKernel(element);
        }

        private void OnSimRemoved(GlassRemoveEvent e)
        {
            if (_bombByHandle.TryGetValue(e.Handle, out BombBehaviour bomb))
            {
                _bombByHandle.Remove(e.Handle);
                _bombs.Remove(bomb);
                if (bomb != null && !bomb.IsExploded)
                {
                    DestroyObject(bomb.gameObject);
                }
                return;
            }

            if (_viewsByHandle.TryGetValue(e.Handle, out MergeElement element))
            {
                _viewsByHandle.Remove(e.Handle);
                _elements.Remove(element);
                if (_cupLayers != null) _cupLayers.Unregister(element);
                if (element != null)
                {
                    element.MarkMerging();
                    if (e.FusionPoint.HasValue && _settings.MergeCollapseSeconds > 0f &&
                        element.transform.localScale.x > 0f)
                    {
                        // Already unregistered from gameplay. Only the old image lives on briefly.
                        // The view still shows the previous LateUpdate, up to two simulation ticks behind.
                        bool ellipse = _sim.CollisionMode == GlassCollisionMode.PairFootprint;
                        GlassVec2 anchor = ellipse ? e.Position + GlassBody.FootShiftForTier(e.Tier) : e.Position;
                        Vector2 start = ToVec(_mapping.ToUnity(anchor));
                        if (ellipse) start -= CollisionOffsetUnity;
                        element.transform.position = start;
                        _collapsing.Add(new CollapsingCup
                        {
                            View = element, Start = start, Scale = element.transform.localScale,
                            Target = ToVec(_mapping.ToUnity(e.FusionPoint.Value))
                        });
                    }
                    else DestroyObject(element.gameObject);
                }
            }
        }

        private void OnBombImpact(int first, int second, GlassVec2 normal, float speed)
        {
            if (_bombByHandle.Count == 0) return;
            float strength = 0.055f * Mathf.InverseLerp(2f, 24f, speed);
            float deformation = Mathf.Abs(normal.Y) >= Mathf.Abs(normal.X) ? strength : -strength;
            if (_bombByHandle.TryGetValue(first, out BombBehaviour bombA) && bombA != null) bombA.PlayImpact(deformation);
            if (_bombByHandle.TryGetValue(second, out BombBehaviour bombB) && bombB != null) bombB.PlayImpact(deformation);
        }

        private void TickCupFeedback(float dt)
        {
            if (_sim.Frozen) return;

            for (int i = _collapsing.Count - 1; i >= 0; i--)
            {
                CollapsingCup cup = _collapsing[i];
                cup.Elapsed += dt;
                if (cup.View == null || cup.Elapsed >= _settings.MergeCollapseSeconds)
                {
                    if (cup.View != null) DestroyObject(cup.View.gameObject);
                    _collapsing.RemoveAt(i);
                    continue;
                }
                float t = cup.Elapsed / _settings.MergeCollapseSeconds;
                float gather = t * t;
                cup.View.transform.position = Vector3.Lerp(cup.Start, cup.Target, gather);
                cup.View.transform.localScale = cup.Scale * (1f - gather * gather);
                _collapsing[i] = cup;
            }
        }

        private void OnSimFused(GlassFusionEvent evt)
        {
            // Business updates run in Update via ProcessMergeQueue, never inside a kernel callback.
            _fusionEventQueue.Enqueue(evt);
        }

        private void ProcessMergeQueue()
        {
            while (_fusionEventQueue.Count > 0)
            {
                GlassFusionEvent evt = _fusionEventQueue.Dequeue();
                if (_session == null) continue;

                int sessionTier = GlassBoardRules.SessionResultingTier(in evt);
                Vector2 unityPoint = ToVec(_mapping.ToUnity(evt.Point));
                LastMergeUnityPosition = unityPoint;
                MergeReport report = _session.OnMerge(sessionTier);
                Merged?.Invoke(report);
                if (_vfx != null)
                {
                    if (GlassBoardRules.IsVanishResult(in evt))
                    {
                        _vfx.PlayBombDust(unityPoint, 0.56f);
                    }

                    float tierScale = Mathf.Lerp(0.82f, 1.32f, Mathf.InverseLerp(1f, 10f, evt.SourceTier));
                    Vector2 vfxPos = unityPoint + Vector2.up * (0.10f * tierScale);
                    float vfxScale = _settings.MergeVfxScale * _mapping.UnityPerPhysics * tierScale;
                    _vfx.PlayMergeBurst(vfxPos, evt.SourceTier, vfxScale);
                }
            }
        }

        private void SyncCapsuleToKernel(MergeElement view)
        {
            if (view == null || _sim == null || _mapping == null) return;
            if (_sim.CollisionMode != GlassCollisionMode.Capsule) return;
            CapsuleCollider2D capsule = view.Capsule;
            if (capsule == null) return;

            float scale = Mathf.Max(0.01f, _settings.CapsuleColliderScale);
            float invK = _mapping.PhysicsPerUnity;
            float bsx = view.BaseScale.x;
            float bsy = view.BaseScale.y;

            float centerLocalX = capsule.transform.localPosition.x + capsule.offset.x;
            float centerLocalY = capsule.transform.localPosition.y + capsule.offset.y;

            float offPhysX = centerLocalX * bsx * scale * invK;
            float offPhysY = centerLocalY * bsy * scale * invK;
            float sizePhysX = capsule.size.x * bsx * scale * invK;
            float sizePhysY = capsule.size.y * bsy * scale * invK;
            _sim.ConfigureCapsule(view.PhysicsHandle, offPhysX, offPhysY, sizePhysX, sizePhysY);
        }

        private void SyncViews()
        {
            if (_sim == null || _mapping == null) return;

            for (int i = 0; i < _sim.BodyCount; i++)
            {
                GlassBody b = _sim.GetBodyAt(i);
                if (b.Retired) continue;

                if (_bombByHandle.TryGetValue(b.Handle, out BombBehaviour bomb))
                {
                    if (bomb != null)
                    {
                        bomb.SyncPosition(GetViewRootUnity(in b));
                    }
                    continue;
                }

                if (_viewsByHandle.TryGetValue(b.Handle, out MergeElement view) && view != null)
                {
                    if (view.Tier != b.Tier)
                    {
                        view.ApplyTier(b.Tier, _art);
                        SyncCapsuleToKernel(view);
                    }
                    view.ApplyViewTransform(GetViewRootUnity(in b), b.Growth);
                }
            }
        }

        private Vector2 CollisionOffsetUnity => _settings == null
            ? Vector2.zero
            : new Vector2(_settings.CollisionOffsetXPixels / BoardSettings.PixelsPerUnit, _settings.CollisionLiftPixels / BoardSettings.PixelsPerUnit);

        private Vector2 GetViewRootUnity(in GlassBody b)
        {
            if (_sim != null && _sim.CollisionMode == GlassCollisionMode.Capsule)
            {
                return ToVec(_mapping.ToUnity(b.Position));
            }
            Vector2 off = CollisionOffsetUnity;
            GlassVec2 fcU = _mapping.ToUnity(b.FootCenter);
            // View root moves opposite to the collision ellipse: ellipse lifts by off.y relative to the sprite root.
            return new Vector2(fcU.X - off.x, fcU.Y - off.y);
        }

        private GlassVec2 PhysicsBodyPositionForViewRoot(Vector2 unityViewRoot, int tier)
        {
            if (_sim != null && _sim.CollisionMode == GlassCollisionMode.Capsule)
            {
                return _mapping.ToPhysics(ToGv(unityViewRoot));
            }
            Vector2 off = CollisionOffsetUnity;
            Vector2 fcUnity = new Vector2(unityViewRoot.x + off.x, unityViewRoot.y + off.y);
            GlassVec2 phys = _mapping.ToPhysics(ToGv(fcUnity));
            GlassVec2 fs = GlassBody.FootShiftForTier(tier);
            return new GlassVec2(phys.X - fs.X, phys.Y - fs.Y);
        }

        public MergeElement SpawnElement(int tier, Vector2 position)
        {
            EnsureSimulation();
            GlassVec2 physPos = PhysicsBodyPositionForViewRoot(position, tier);
            int handle = _sim.SpawnGlass(tier, physPos, default(GlassVec2), 1f);
            return _viewsByHandle.TryGetValue(handle, out MergeElement view) ? view : null;
        }

        public CupLayerManager CupLayers
        {
            get { return EnsureCupLayerManager(); }
        }

        private CupLayerManager EnsureCupLayerManager()
        {
            if (_cupLayers == null) _cupLayers = GetComponent<CupLayerManager>();
            if (_cupLayers == null) _cupLayers = gameObject.AddComponent<CupLayerManager>();
            return _cupLayers;
        }

        public void RemoveElement(MergeElement element)
        {
            if (element == null) return;

            if (_sim != null && element.PhysicsHandle > 0 && _sim.TryGetSlot(element.PhysicsHandle, out _))
            {
                int handle = element.PhysicsHandle;
                _sim.RemoveGlass(handle);
                _sim.FlushRetired();
                return;
            }

            if (_elements.Contains(element))
            {
                int tier = element.Tier;
                DestroyElementObject(element);
                ElementDestroyed?.Invoke(tier);
            }
        }

        private void RemoveElementByHandle(int handle)
        {
            if (_sim != null && _sim.TryGetSlot(handle, out _))
            {
                _sim.RemoveGlass(handle);
            }
        }

        private void DestroyElementObject(MergeElement element)
        {
            element.MarkMerging();
            _elements.Remove(element);
            _viewsByHandle.Remove(element.PhysicsHandle);
            if (_cupLayers != null) _cupLayers.Unregister(element);
            DestroyObject(element.gameObject);
        }

        private static void DestroyObject(GameObject target)
        {
            if (target == null) return;
            if (Application.isPlaying)
            {
                Destroy(target);
            }
            else
            {
                DestroyImmediate(target);
            }
        }

        // ---- Fail detection ---------------------------------------------------

        private void UpdateTableBounds()
        {
            _stackTop = float.MinValue;
            if (_sim == null) return;

            float liftPhys = _sim.CollisionMode == GlassCollisionMode.Capsule ? 0f : CollisionOffsetUnity.y * _mapping.PhysicsPerUnity;
            for (int i = 0; i < _sim.BodyCount; i++)
            {
                GlassBody b = _sim.GetBodyAt(i);
                if (b.Retired || b.IsBomb) continue;
                float topPhys = _sim.CollisionMode == GlassCollisionMode.Capsule ? _sim.GetTopEdgeY(in b) : b.TopEdgeY - liftPhys;
                float topY = _mapping.ToUnity(new GlassVec2(0f, topPhys)).Y;
                if (topY > _stackTop) _stackTop = topY;
            }

            if (_stackTop == float.MinValue)
            {
                _stackTop = FloorWorldY;
            }
        }

        private void UpdateFailDetection(float deltaTime)
        {
            if (_state != BoardState.Playing)
            {
                ResetFailTimers();
                SetWarningState(FailWarningState.Normal);
                return;
            }

            float lineY = FloorWorldY;
            float maxSettledSpeedSq = _settings.StableSpeed * _settings.StableSpeed * 4f;
            bool hasNearSettled = false;
            bool anyCrossing = false;
            bool anySettledCrossing = false;

            if (_sim != null)
            {
                for (int i = 0; i < _sim.BodyCount; i++)
                {
                    GlassBody body = _sim.GetBodyAt(i);
                    if (body.Retired || body.IsBomb) continue;

                    _viewsByHandle.TryGetValue(body.Handle, out MergeElement view);
                    bool recentlyLaunched = view != null && view.WasLaunchedWithin(_settings.LaunchGraceSeconds);
                    if (recentlyLaunched || (body.FromLauncher && body.InFlight))
                    {
                        continue;
                    }

                    float metricY;
                    if (_sim.CollisionMode == GlassCollisionMode.Capsule)
                    {
                        float physY = _settings.WholeItemPastLine ? _sim.GetTopEdgeY(in body) : _sim.GetBottomEdgeY(in body);
                        metricY = _mapping.ToUnity(new GlassVec2(0f, physY)).Y;
                    }
                    else
                    {
                        float liftPhys = CollisionOffsetUnity.y * _mapping.PhysicsPerUnity;
                        float refPhysY = _settings.WholeItemPastLine ? body.TopEdgeY - liftPhys : body.FootCenter.Y - liftPhys;
                        metricY = _mapping.ToUnity(new GlassVec2(body.FootCenter.X, refPhysY)).Y;
                    }

                    GlassVec2 velU = _mapping.ToUnityDirection(body.Velocity);
                    bool settled = velU.X * velU.X + velU.Y * velU.Y <= maxSettledSpeedSq && !recentlyLaunched;

                    if (metricY < lineY)
                    {
                        anyCrossing = true;
                        if (settled) anySettledCrossing = true;
                    }
                    else if (settled && metricY <= lineY + _settings.WarningDistance)
                    {
                        hasNearSettled = true;
                    }
                }
            }

            if (anyCrossing)
            {
                _alertTimer = 0f;
                _aboveTimer += deltaTime;
                _stableTimer = anySettledCrossing ? _stableTimer + deltaTime : 0f;
                if (_stableTimer >= _settings.FailStableSeconds || _aboveTimer >= _settings.MaxSecondsAboveLine)
                {
                    SetWarningState(FailWarningState.Normal);
                    Fail();
                    return;
                }

                SetWarningState(FailWarningState.Crossing);
            }
            else
            {
                _aboveTimer = 0f;
                _stableTimer = 0f;
                if (hasNearSettled)
                {
                    _alertTimer += deltaTime;
                    SetWarningState(_alertTimer >= _settings.AlertOnDelay ? FailWarningState.Approaching : FailWarningState.Normal);
                }
                else
                {
                    _alertTimer = 0f;
                    SetWarningState(FailWarningState.Normal);
                }
            }
        }

        private void SetWarningState(FailWarningState state)
        {
            bool wasFlashing = _warningState != FailWarningState.Normal;
            bool isFlashing = state != FailWarningState.Normal;
            _warningState = state;
            if (wasFlashing != isFlashing)
            {
                WarningChanged?.Invoke(isFlashing);
            }
        }

        public static Color EvaluateFloorLineColor(FailWarningState state, float time)
        {
            switch (state)
            {
                case FailWarningState.Crossing:
                    float fastPulse = 0.5f + 0.5f * Mathf.Sin(time * 16f);
                    return Color.Lerp(new Color(1f, 0.35f, 0.15f, 0.7f), new Color(1f, 0.05f, 0.05f, 1f), fastPulse);

                case FailWarningState.Approaching:
                    float pulse = 0.5f + 0.5f * Mathf.Sin(time * 8f);
                    return Color.Lerp(new Color(1f, 0.85f, 0.4f, 0.45f), new Color(1f, 0.3f, 0.3f, 0.95f), pulse);

                default:
                    return new Color(1f, 1f, 1f, 0.9f);
            }
        }

        private void Fail()
        {
            _state = BoardState.Failed;
            _aiming = false;
            CancelTargeting();
            if (_bombArmed)
            {
                DisarmBomb();
            }

            Failed?.Invoke();
        }

        private void ResetFailTimers()
        {
            _aboveTimer = 0f;
            _stableTimer = 0f;
            _alertTimer = 0f;
        }

        // ---- Input / launching -------------------------------------------------

        private void UpdateInput()
        {
            if (!IsInputEnabled)
            {
                _aiming = false;
                return;
            }

            if (Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1))
            {
                if (_targetingItem.HasValue)
                {
                    if (Input.GetMouseButtonDown(1))
                    {
                        CancelTargeting();
                    }
                    else if (Input.GetMouseButtonDown(0) && !IsPointerOverUi())
                    {
                        HandleTargetingTap();
                    }
                    return;
                }

                if (Input.GetMouseButtonDown(1) || IsPointerOverUi())
                {
                    return;
                }

                bool canStart = _bombArmed ? CanStartBombPush() : CanStartPush();
                if (!IsInLaunchArea(Input.mousePosition) || Input.touchCount > 1 || !canStart)
                {
                    return;
                }

                _aiming = true;
                UpdateAim(Input.mousePosition);
            }
            else if (_aiming && Input.GetMouseButton(0))
            {
                UpdateAim(Input.mousePosition);
            }

            if (_aiming && Input.GetMouseButtonUp(0))
            {
                _aiming = false;
                Launch();
            }
        }

        private void UpdateAim(Vector3 screenPosition)
        {
            Vector2 world = ScreenToWorld(screenPosition);
            _shooterWorldX = ClampShooterWorldX(world.x);
            RefreshShooterVisuals();

            float radius = _bombArmed ? _settings.BombRadius : CurrentColliderWidth() * 0.5f;
            Sprite lineSprite = _art != null && _art.Get(GameArt.AimLine) != null ? _art.Get(GameArt.AimLine) : _aimLine.sprite;
            if (lineSprite != null) _aimLine.sprite = lineSprite;

            Vector2 lineSize = lineSprite != null ? lineSprite.bounds.size : new Vector2(0.04f, 3.325f);
            _aimLine.enabled = true;
            _aimLine.sortingOrder = CupLayerManager.AimLineSortingOrder;
            // 方向指向左右侧轨延长线消失点（按 AimConvergenceScale 内倾，与发射方向一致）；底端锚在发射杯上方，长度用贴图原长
            Vector2 baseWorldPos = ShooterPosition + Vector2.up * radius;
            Vector2 dir = ComputeAimDirection(baseWorldPos);
            Quaternion rot = Quaternion.FromToRotation(Vector2.up, dir);
            float scaleX = lineSize.x > 0.0001f ? _settings.AimLineWidth / lineSize.x : 1f;
            Vector3 scale = new Vector3(scaleX, 1f, 1f);
            Bounds b = lineSprite != null ? lineSprite.bounds : new Bounds(Vector3.zero, new Vector3(0.04f, 3.325f, 0f));
            Vector3 localBottomMid = new Vector3(b.center.x * scale.x, b.min.y * scale.y, 0f);
            Vector3 bottomOffsetWorld = rot * localBottomMid;
            float lineZ = _aimLine.transform.position.z;
            _aimLine.transform.position = new Vector3(baseWorldPos.x - bottomOffsetWorld.x, baseWorldPos.y - bottomOffsetWorld.y, lineZ);
            _aimLine.transform.rotation = rot;
            _aimLine.transform.localScale = scale;
        }

        private bool TryGetAimVanishingPoint(out Vector2 vpUnity)
        {
            vpUnity = Vector2.zero;
            if (_sim == null || _mapping == null || _sim.Table == null) return false;
            TableGeometry t = _sim.Table;
            if (t.Corners == null || t.Corners.Length < 4) return false;

            GlassVec2 nearL = t.Corners[3];
            GlassVec2 farL = t.Corners[0];
            GlassVec2 nearR = t.Corners[2];
            GlassVec2 farR = t.Corners[1];

            GlassVec2 d1 = farL - nearL;
            GlassVec2 d2 = farR - nearR;
            float denom = d1.X * d2.Y - d1.Y * d2.X;
            if (Mathf.Abs(denom) < 1e-4f) return false;

            float tParam = ((nearR.X - nearL.X) * d2.Y - (nearR.Y - nearL.Y) * d2.X) / denom;
            GlassVec2 vpPhys = new GlassVec2(nearL.X + d1.X * tParam, nearL.Y + d1.Y * tParam);
            GlassVec2 u = _mapping.ToUnity(vpPhys);
            vpUnity = new Vector2(u.X, u.Y);
            return true;
        }

        private Vector2 ComputeAimDirection(Vector2 fromWorldPos)
        {
            Vector2 fallback = Vector2.up;
            if (!TryGetAimVanishingPoint(out Vector2 vp)) return fallback;
            float scale = _settings != null ? Mathf.Max(0f, _settings.AimConvergenceScale) : 1f;
            Vector2 delta = new Vector2((vp.x - fromWorldPos.x) * scale, vp.y - fromWorldPos.y);
            if (delta.y <= 0.05f || delta.sqrMagnitude < 1e-8f) return fallback;
            return delta.normalized;
        }

        private float ClampShooterWorldX(float worldX)
        {
            float halfWidth = CurrentShooterHalfWidth() + 0.02f;
            float minX = BoardSettings.ToWorldX(_settings.TrayLeft) + halfWidth;
            float maxX = BoardSettings.ToWorldX(_settings.TrayRight) - halfWidth;
            return maxX >= minX ? Mathf.Clamp(worldX, minX, maxX) : (minX + maxX) * 0.5f;
        }

        private float CurrentShooterHalfWidth()
        {
            if (_bombArmed)
            {
                return _settings.BombRadius;
            }

            Sprite sprite = _session != null && _art != null ? _art.Cup(_session.Dispenser.CurrentTier) : null;
            if (sprite != null)
            {
                return (GameArt.DesignSize(sprite).x / BoardSettings.PixelsPerUnit) * Mathf.Max(0.01f, _settings.CupScale) * 0.5f;
            }

            return CurrentColliderWidth() * 0.5f;
        }

        private float CurrentColliderWidth()
        {
            if (_mapping == null) EnsureSimulation();
            int tier = _session != null && _session.Dispenser.CurrentTier > 0 ? _session.Dispenser.CurrentTier : 1;
            GlassTierDefinition def = GlassTierCatalog.Get(tier);
            float radiusUnity = def.BodyRadius * GlassTuning.Fusion.BodyRadiusBoost * _mapping.UnityPerPhysics;
            return radiusUnity * 2f;
        }

        private bool CanStartBombPush()
        {
            if (Time.time < _launchCooldownUntil)
            {
                return false;
            }

            if (_sim != null)
            {
                float spotRadius = Mathf.Max(0.15f, _settings.BombRadius);
                Vector2 shooterP = ShooterPosition;
                for (int i = 0; i < _sim.BodyCount; i++)
                {
                    GlassBody b = _sim.GetBodyAt(i);
                    if (b.Retired || b.IsBomb) continue;
                    Vector2 cupU = GetViewRootUnity(in b);
                    float dx = cupU.x - shooterP.x;
                    float dy = cupU.y - shooterP.y;
                    float reach = spotRadius + b.RimRadius * _mapping.UnityPerPhysics;
                    if (dx * dx + dy * dy <= reach * reach) return false;
                }
            }

            return true;
        }

        private bool CanStartPush()
        {
            if (Time.time < _launchCooldownUntil)
            {
                return false;
            }

            if (_sim != null)
            {
                if (_settings.RequireSettleToPush && Time.time - _lastPushAt < _settings.MaxPushTravelTime)
                {
                    float maxSpeedSq = _settings.StableSpeed * _settings.StableSpeed * 4f;
                    for (int i = 0; i < _sim.BodyCount; i++)
                    {
                        GlassBody b = _sim.GetBodyAt(i);
                        if (b.Retired) continue;
                        GlassVec2 vu = _mapping.ToUnityDirection(b.Velocity);
                        if (vu.X * vu.X + vu.Y * vu.Y > maxSpeedSq) return false;
                    }
                }

                float spotRadius = CurrentColliderWidth() * 0.5f * 0.85f;
                GlassVec2 shooterP = ToGv(ShooterPosition);
                for (int i = 0; i < _sim.BodyCount; i++)
                {
                    GlassBody b = _sim.GetBodyAt(i);
                    if (b.Retired) continue;
                    GlassVec2 cupU = _mapping.ToUnity(b.FootCenter);
                    float dx = cupU.X - shooterP.X;
                    float dy = cupU.Y - shooterP.Y;
                    float reach = spotRadius + b.RimRadius * _mapping.UnityPerPhysics;
                    if (dx * dx + dy * dy <= reach * reach) return false;
                }
            }

            return true;
        }

        public void Launch()
        {
            if (_session == null || _state != BoardState.Playing)
            {
                return;
            }

            EnsureSimulation();

            if (_bombArmed)
            {
                if (!_session.TryUseItem(ItemType.Bomb))
                {
                    DisarmBomb();
                    return;
                }

                _launchCooldownUntil = Time.time + _settings.LaunchCooldown;
                _lastPushAt = Time.time;
                _bombArmed = false;
                Vector2 launchDir = ComputeAimDirection(ShooterPosition);
                SpawnBomb(launchDir);
                BombArmedChanged?.Invoke(false);
                Launched?.Invoke(0);
            }
            else
            {
                _launchCooldownUntil = Time.time + _settings.LaunchCooldown;
                _lastPushAt = Time.time;
                int tier = _session.Dispenser.Pop(HasHighTier);
                float speed = GlassBoardRules.LaunchSpeedForTier(tier);
                Vector2 launchWorldPos = ShooterPosition + Vector2.up * 0.05f;
                Vector2 dirU = ComputeAimDirection(launchWorldPos);
                GlassVec2 physPos = PhysicsBodyPositionForViewRoot(launchWorldPos, tier);
                int handle = _sim.Launch(tier, physPos, new GlassVec2(dirU.x * speed, dirU.y * speed));
                if (_viewsByHandle.TryGetValue(handle, out MergeElement element) && element != null)
                {
                    element.MarkLaunched();
                    if (_sim.TryGetBody(handle, out GlassBody lb))
                    {
                        element.ApplyViewTransform(GetViewRootUnity(in lb), lb.Growth);
                    }
                    else
                    {
                        element.ApplyViewTransform(launchWorldPos, 1f);
                    }
                }
                Launched?.Invoke(tier);
            }

            RefreshShooterVisuals();
        }

        public bool IsInLaunchArea(Vector3 screenPosition)
        {
            if (!_settings.RestrictLaunchArea)
            {
                return true;
            }

            if (_camera == null)
            {
                return false;
            }

            Vector2 world = ScreenToWorld(screenPosition);
            float minX = BoardSettings.ToWorldX(_settings.TrayLeft) - _settings.LaunchAreaHorizontalPadding;
            float maxX = BoardSettings.ToWorldX(_settings.TrayRight) + _settings.LaunchAreaHorizontalPadding;
            float minY = BoardSettings.ToWorldY(_settings.BottomWallY) - _settings.LaunchAreaVerticalPadding;
            float maxY = BoardSettings.ToWorldY(_settings.TrayTop) + _settings.LaunchAreaVerticalPadding;
            return world.x >= minX && world.x <= maxX && world.y >= minY && world.y <= maxY;
        }

        public Vector2 ScreenToWorld(Vector3 screenPosition)
        {
            if (_camera == null)
            {
                return Vector2.zero;
            }

            float distance = Mathf.Abs(_camera.transform.position.z);
            return _camera.ScreenToWorldPoint(new Vector3(screenPosition.x, screenPosition.y, distance));
        }

        private static bool IsPointerOverUi()
        {
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null)
            {
                return false;
            }

            if (Input.touchCount > 0)
            {
                return eventSystem.IsPointerOverGameObject(Input.GetTouch(0).fingerId);
            }

            return eventSystem.IsPointerOverGameObject();
        }

        // ---- Items --------------------------------------------------------------

        public bool BeginTargeting(ItemType item)
        {
            if ((item != ItemType.Hammer && item != ItemType.Upgrade) || !IsInputEnabled)
            {
                return false;
            }

            if (_bombArmed)
            {
                DisarmBomb();
            }

            _targetingItem = item;
            _aiming = false;
            ApplyPhysicsFreeze();
            UpdateTargetingPresentation();
            TargetingChanged?.Invoke(item);
            return true;
        }

        public void CancelTargeting()
        {
            if (!_targetingItem.HasValue)
            {
                ApplyPhysicsFreeze();
                return;
            }

            _targetingItem = null;
            ApplyPhysicsFreeze();
            UpdateTargetingPresentation();
            TargetingChanged?.Invoke(null);
        }

        private void ApplyPhysicsFreeze()
        {
            if (_sim != null)
            {
                _sim.Frozen = _modalPaused || _targetingItem.HasValue;
            }
        }

        private void HandleTargetingTap()
        {
            Vector2 world = ScreenToWorld(Input.mousePosition);
            MergeElement best = null;
            int bestSortingOrder = int.MinValue;
            float bestDistanceSq = float.MaxValue;

            if (_sim != null)
            {
                for (int i = 0; i < _sim.BodyCount; i++)
                {
                    GlassBody b = _sim.GetBodyAt(i);
                    if (b.Retired || b.IsBomb) continue;
                    if (!_viewsByHandle.TryGetValue(b.Handle, out MergeElement candidate) || candidate == null || !candidate.IsAlive)
                    {
                        continue;
                    }

                    if (!IsPointOnCupBody(in b, world, out float normSq))
                    {
                        continue;
                    }

                    // 重叠时优先选最上层的可见杯（sortingOrder 大者在上），同层再比离杯身中心距离。
                    int order = candidate.Renderer != null ? candidate.Renderer.sortingOrder : candidate.gameObject.GetInstanceID();
                    if (best == null || order > bestSortingOrder || (order == bestSortingOrder && normSq < bestDistanceSq))
                    {
                        bestSortingOrder = order;
                        bestDistanceSq = normSq;
                        best = candidate;
                    }
                }
            }

            if (best != null && _targetingItem.HasValue)
            {
                ElementSelected?.Invoke(best, _targetingItem.Value);
            }
            else
            {
                // 道具蒙层上点击空白位置：关闭本次道具使用界面。
                CancelTargeting();
            }
        }

        private bool IsPointOnCupBody(in GlassBody b, Vector2 world, out float normalizedDistanceSq)
        {
            normalizedDistanceSq = float.MaxValue;
            if (_mapping == null) return false;

            float unityPerPhys = _mapping.UnityPerPhysics;
            Vector2 centerU;
            float rx;
            float ry;

            if (_sim != null && _sim.CollisionMode == GlassCollisionMode.Capsule)
            {
                _sim.GetCapsuleGeometry(in b, out GlassVec2 center, out GlassVec2 segHalf, out float r);
                centerU = ToVec(_mapping.ToUnity(center));
                rx = Mathf.Max(0.12f, (r + Mathf.Abs(segHalf.X)) * unityPerPhys);
                ry = Mathf.Max(0.14f, (r + Mathf.Abs(segHalf.Y)) * unityPerPhys);
            }
            else
            {
                centerU = ToVec(_mapping.ToUnity(b.FootCenter));
                rx = Mathf.Max(0.12f, b.BodyRadius * unityPerPhys * 0.95f);
                ry = Mathf.Max(0.14f, b.BodyRadius * unityPerPhys * 1.15f);
            }

            float nx = (world.x - centerU.x) / rx;
            float ny = (world.y - centerU.y) / ry;
            normalizedDistanceSq = nx * nx + ny * ny;
            return normalizedDistanceSq <= 1f;
        }

        public bool ApplyTargetedItem(MergeElement element, ItemType item)
        {
            if (element == null || !element.IsAlive) return false;

            if (element.PhysicsHandle > 0 && _sim != null && _sim.TryGetSlot(element.PhysicsHandle, out int slot))
            {
                int handle = element.PhysicsHandle;
                switch (item)
                {
                    case ItemType.Hammer:
                        if (_vfx != null)
                        {
                            _vfx.PlayHammerHit(element.transform.position, element.Tier);
                        }
                        RemoveElement(element);
                        return true;

                    case ItemType.Upgrade:
                        int fromTier = element.Tier;
                        if (_session == null || fromTier < 1 || fromTier >= _session.Chain.MaxTier)
                        {
                            return false;
                        }

                        Vector2 viewRootBefore = GetViewRootUnity(_sim.GetBodyAt(slot));
                        int newTier = fromTier + 1;
                        if (!_sim.SetTier(handle, newTier))
                        {
                            return false;
                        }

                        _sim.GetBodyRef(slot).Position = PhysicsBodyPositionForViewRoot(viewRootBefore, newTier);
                        element.ApplyTier(newTier, _art);
                        SyncCapsuleToKernel(element);
                        if (_sim.TryGetBody(handle, out GlassBody upgradedBody))
                        {
                            Vector2 posU = GetViewRootUnity(in upgradedBody);
                            element.ApplyViewTransform(posU, upgradedBody.Growth);
                        }

                        _session.OnUpgradeItem(fromTier, out _);
                        if (_vfx != null)
                        {
                            Vector2 burstPos = element.Renderer != null
                                ? (Vector2)element.Renderer.bounds.center
                                : (Vector2)element.transform.position;
                            _vfx.PlayMergeBurst(burstPos, newTier, 1f);
                        }
                        return true;

                    default:
                        return false;
                }
            }

            return false;
        }

        public bool ArmBomb()
        {
            if (!IsInputEnabled || _bombArmed)
            {
                return false;
            }

            CancelTargeting();
            if (Application.isPlaying && _bombPop == null)
            {
                _bombPop = Resources.Load<AudioClip>("BombPop");
            }
            _bombArmed = true;
            RefreshShooterVisuals();
            AttachShooterFuseGlow();
            BombArmedChanged?.Invoke(true);
            return true;
        }

        public void DisarmBomb()
        {
            if (!_bombArmed)
            {
                return;
            }

            _bombArmed = false;
            StopShooterFuseGlow();
            RefreshShooterVisuals();
            BombArmedChanged?.Invoke(false);
        }

        private void AttachShooterFuseGlow()
        {
            if (!Application.isPlaying || _vfx == null || _shooterCup == null || _shooterFuseGlow != null)
            {
                return;
            }

            _shooterFuseGlow = _vfx.AttachFuseGlow(_shooterCup);
        }

        private void StopShooterFuseGlow()
        {
            if (_shooterFuseGlow != null && _vfx != null)
            {
                _vfx.Stop(_shooterFuseGlow);
            }

            _shooterFuseGlow = null;
        }

        private BombBehaviour SpawnBomb(Vector2 direction)
        {
            EnsureSimulation();
            // Keep the sprite continuous from the shooter. Its range and shadow sit on the table.
            Vector2 root = ShooterPosition - Vector2.up * (2f * _settings.BombRadius * BombBehaviour.ArtLift);
            GlassVec2 physPos = PhysicsBodyPositionForViewRoot(root, 17);
            float speed = GlassTuning.Launch.Speed * _settings.BombSpeedScale;
            int handle = _sim.Launch(17, physPos, new GlassVec2(direction.x * speed, direction.y * speed));
            return _bombByHandle.TryGetValue(handle, out BombBehaviour bomb) ? bomb : null;
        }

        // Read the latest physics anchor, even when the fuse expires before LateUpdate syncs the view.
        public Vector2 GetSimUnityPosition(int handle, Vector2 fallback)
        {
            if (_sim != null && _mapping != null && _sim.TryGetBody(handle, out GlassBody b))
            {
                return GetViewRootUnity(in b);
            }
            return fallback;
        }

        public void RemoveBombFromSimulation(int handle)
        {
            if (_sim != null && handle > 0 && _sim.TryGetSlot(handle, out _))
            {
                _sim.RemoveGlass(handle);
            }
        }

        private void UpdateBombTouchClear()
        {
            if (!_settings.BombStrikeClearOnTouch || _sim == null || _bombs.Count == 0) return;

            for (int b = 0; b < _bombs.Count; b++)
            {
                BombBehaviour bomb = _bombs[b];
                if (bomb == null || bomb.IsExploded || !_sim.TryGetBody(bomb.PhysicsHandle, out GlassBody bb) || bb.Retired) continue;

                GlassVec2 bombFc = bb.FootCenter;
                _tempHandles.Clear();
                for (int i = 0; i < _sim.BodyCount; i++)
                {
                    GlassBody other = _sim.GetBodyAt(i);
                    if (other.Retired || other.IsBomb || other.Handle == bb.Handle) continue;
                    GlassVec2 fc = other.FootCenter;
                    float dx = fc.X - bombFc.X;
                    float dy = fc.Y - bombFc.Y;
                    float reach = bb.RimRadius + other.RimRadius;
                    if (dx * dx + dy * dy <= reach * reach)
                    {
                        _tempHandles.Add(other.Handle);
                    }
                }
                for (int k = 0; k < _tempHandles.Count; k++)
                {
                    _sim.RemoveGlass(_tempHandles[k]);
                }
            }
        }

        private static bool IsInsideEllipse(Vector2 delta, Vector2 radii)
        {
            if (radii.x <= 0.0001f || radii.y <= 0.0001f)
            {
                return false;
            }

            float nx = delta.x / radii.x;
            float ny = delta.y / radii.y;
            return nx * nx + ny * ny <= 1f;
        }

        public Vector2 GetExplosionRadii(float radius)
        {
            float rx = Mathf.Max(0f, radius);
            return new Vector2(rx, rx * Mathf.Clamp(_settings.BombRangeAspect, 0.25f, 1f));
        }

        public void Explode(Vector2 position, float radius)
        {
            EnsureSimulation();
            Vector2 radii = GetExplosionRadii(radius);
            // Smoke originates at the lifted sprite. The range and radial force stay on the table.
            Vector2 burst = position + Vector2.up * (2f * _settings.BombRadius * BombBehaviour.ArtLift);
            int destroyed = 0;
            if (_vfx != null)
            {
                _vfx.PlayBombDust(burst, radius * 1.7f);
            }

            // The clear test uses view roots. Convert the same origin back to the solver's foot plane.
            Vector2 offset = _sim.CollisionMode == GlassCollisionMode.PairFootprint ? CollisionOffsetUnity : Vector2.zero;
            GlassVec2 centerPhys = _mapping.ToPhysics(ToGv(position + offset));
            _tempHandles.Clear();
            for (int i = 0; i < _sim.BodyCount; i++)
            {
                GlassBody body = _sim.GetBodyAt(i);
                if (body.Retired || body.IsBomb || body.NoFuse) continue;

                Vector2 viewPosU = GetViewRootUnity(in body);
                Vector2 delta = new Vector2(viewPosU.x - position.x, viewPosU.y - position.y);
                float cupRadius = body.RimRadius * _mapping.UnityPerPhysics;
                Vector2 clearRadii = new Vector2(radii.x + cupRadius, radii.y + cupRadius);
                if (IsInsideEllipse(delta, clearRadii))
                {
                    _tempHandles.Add(body.Handle);
                    if (_vfx != null)
                    {
                        // Cup roots sit on the table. Center the splash on the drink itself.
                        Vector2 splash = viewPosU;
                        float width = 2f * cupRadius;
                        if (_viewsByHandle.TryGetValue(body.Handle, out MergeElement cup) && cup != null && cup.Renderer != null)
                        {
                            Bounds bounds = cup.Renderer.bounds;
                            splash += (Vector2)(bounds.center - cup.transform.position);
                            width = bounds.size.x;
                        }
                        _vfx.PlayBombSplash(splash, body.Tier, width);
                    }
                }
            }

            for (int k = 0; k < _tempHandles.Count; k++)
            {
                RemoveElementByHandle(_tempHandles[k]);
            }
            destroyed = _tempHandles.Count;
            _tempHandles.Clear();

            float outerRadiusPhys = Mathf.Max(radii.x, radii.y) * 2f * _mapping.PhysicsPerUnity;
            float blastForcePhys = _settings.BombBlastForce * _mapping.PhysicsPerUnity;
            _sim.ApplyRadialImpulse(centerPhys, outerRadiusPhys, blastForcePhys);

            // The dashed marker belongs only to the fuse. A single warm flash leads into smoke.
            if (Application.isPlaying && _bombPop != null && _session != null && _session.Settings.Sound)
            {
                if (_bombAudio == null)
                {
                    _bombAudio = gameObject.AddComponent<AudioSource>();
                    _bombAudio.playOnAwake = false;
                    _bombAudio.spatialBlend = 0f;
                }
                _bombAudio.PlayOneShot(_bombPop, 0.8f);
            }

            if (_blastGlow != null && _blastGlow.sprite != null)
            {
                _blastGlow.transform.position = new Vector3(burst.x, burst.y, _blastGlow.transform.position.z);
                _blastGlowRadius = Mathf.Max(radii.x, radii.y) * 0.85f;
                _blastGlowStart = Time.unscaledTime;
                _blastGlow.color = new Color(1f, 0.72f, 0.25f, 1f);
                _blastGlow.enabled = true;
            }

            if (Application.isPlaying && _camera != null)
            {
                _shakeDuration = 0.28f;
                _shakeUntil = Time.unscaledTime + _shakeDuration;
            }

            if (Application.isPlaying && _art != null)
            {
                if (_bombShockwave == null)
                {
                    _bombShockwave = EnsureWorldSprite("BombShockwave", _art.Get(GameArt.Explosion), position,
                        CupLayerManager.ExplosionSortingOrder - 1, out _);
                    if (_bombShockwave != null) _bombShockwave.enabled = false;
                }

                if (_bombShockwave != null)
                {
                    _bombShockwave.transform.position = new Vector3(position.x, position.y, _bombShockwave.transform.position.z);
                    _bombShockwaveRadii = radii;
                    _bombShockwaveStart = Time.unscaledTime;
                    _bombShockwave.color = new Color(1f, 0.9f, 0.6f, 0.9f);
                    _bombShockwave.enabled = true;
                }
            }

            BombExploded?.Invoke(destroyed);
        }

        public void NotifyBombGone(BombBehaviour bomb)
        {
            _bombs.Remove(bomb);
            if (bomb != null) _bombByHandle.Remove(bomb.PhysicsHandle);
        }

        // ---- Revive / restart ------------------------------------------------

        public int PerformRevive()
        {
            _state = BoardState.Playing;
            ResetFailTimers();

            var infos = new List<BoardElementInfo>(_elements.Count);
            for (int i = 0; i < _elements.Count; i++)
            {
                MergeElement element = _elements[i];
                if (element != null && element.IsAlive)
                {
                    infos.Add(new BoardElementInfo(element.GetInstanceID(), element.Tier, FloorWorldY - element.Bottom));
                }
            }

            List<BoardElementInfo> removal = ReviveRule.SelectElementsToRemove(infos, _session.Config.Revive);
            for (int i = 0; i < removal.Count; i++)
            {
                MergeElement target = _elements.Find(e => e != null && e.GetInstanceID() == removal[i].Id);
                if (target != null)
                {
                    StartCoroutine(RemoveAfter(target, i * _settings.ReviveRemovalStagger));
                }
            }

            Revived?.Invoke(removal.Count);
            return removal.Count;
        }

        private IEnumerator RemoveAfter(MergeElement element, float delay)
        {
            if (delay > 0f)
            {
                yield return new WaitForSecondsRealtime(delay);
            }

            RemoveElement(element);
        }

        public void ClearBoard()
        {
            StopAllCoroutines();
            foreach (CollapsingCup cup in _collapsing)
                if (cup.View != null) DestroyObject(cup.View.gameObject);
            _collapsing.Clear();
            _shakeUntil = 0f;
            if (_blastGlow != null) _blastGlow.enabled = false;
            if (_bombAimPreviewRing != null) _bombAimPreviewRing.enabled = false;
            if (_bombShockwave != null) _bombShockwave.enabled = false;

            foreach (KeyValuePair<int, MergeElement> kv in _viewsByHandle)
            {
                if (kv.Value != null) DestroyObject(kv.Value.gameObject);
            }
            foreach (KeyValuePair<int, BombBehaviour> kv in _bombByHandle)
            {
                if (kv.Value != null) DestroyObject(kv.Value.gameObject);
            }

            _viewsByHandle.Clear();
            _bombByHandle.Clear();
            _elements.Clear();
            _bombs.Clear();
            if (_cupLayers != null) _cupLayers.Clear();
            _fusionEventQueue.Clear();
            _tempHandles.Clear();
            if (_sim != null) _sim.Clear();
            ApplyTableGeometryFromSettings();

            _state = BoardState.Playing;
            _inputEnabled = true;
            _modalPaused = false;
            _aiming = false;
            _shooterWorldX = -1f;
            ResetFailTimers();
            SetWarningState(FailWarningState.Normal);
            CancelTargeting();
            ApplyPhysicsFreeze();
            if (_bombArmed)
            {
                _bombArmed = false;
                StopShooterFuseGlow();
                BombArmedChanged?.Invoke(false);
            }

            if (_aimLine != null)
            {
                _aimLine.enabled = false;
            }

            RefreshShooterVisuals();
            Restarted?.Invoke();
        }

        public void SetPaused(bool paused)
        {
            _modalPaused = paused;
            _inputEnabled = !paused;
            if (paused)
            {
                _aiming = false;
            }

            ApplyPhysicsFreeze();
            UpdateTargetingPresentation();
        }

        private void UpdateTargetingPresentation()
        {
            if (_backgroundRenderer == null)
            {
                Transform bgNode = transform.Find("Table/Background");
                if (bgNode != null) _backgroundRenderer = bgNode.GetComponent<SpriteRenderer>();
            }

            if (_targetingDimmer == null)
            {
                Transform node = transform.Find("Table/TargetingDimmer");
                if (node != null) _targetingDimmer = node.GetComponent<SpriteRenderer>();
            }

            if (_shooterCup == null)
            {
                Transform node = transform.Find("Table/ShooterCup");
                if (node != null) _shooterCup = node.GetComponent<SpriteRenderer>();
            }

            bool active = _targetingItem.HasValue && IsInputEnabled;
            if (_targetingDimmer != null)
            {
                if (_backgroundRenderer != null)
                {
                    if (_targetingDimmer.sprite == null) _targetingDimmer.sprite = _backgroundRenderer.sprite;
                    if (_targetingDimmer.sharedMaterial != _backgroundRenderer.sharedMaterial) _targetingDimmer.sharedMaterial = _backgroundRenderer.sharedMaterial;
                }

                _targetingDimmer.color = new Color(0f, 0f, 0f, TargetingDimmerAlpha);
                if (active)
                {
                    float viewH = _camera != null && _camera.orthographic ? _camera.orthographicSize * 2f : 12f;
                    float viewW = _camera != null && _camera.orthographic ? viewH * _camera.aspect : 8f;
                    Vector3 center = _camera != null
                        ? new Vector3(_camera.transform.position.x, _camera.transform.position.y, _targetingDimmer.transform.position.z)
                        : new Vector3(ShooterPosition.x, ShooterPosition.y, _targetingDimmer.transform.position.z);
                    _targetingDimmer.transform.position = center;
                    Vector2 spriteSize = _targetingDimmer.sprite != null ? _targetingDimmer.sprite.bounds.size : new Vector2(5.4f, 10.8f);
                    _targetingDimmer.transform.localScale = new Vector3((viewW + 0.8f) / spriteSize.x, (viewH + 0.8f) / spriteSize.y, 1f);
                }

                _targetingDimmer.enabled = active;
            }

            if (!active)
            {
                if (_shooterCup != null) _shooterCup.enabled = true;
                RefreshShooterVisuals();
                return;
            }

            if (_shooterCup != null) _shooterCup.enabled = false;
            if (_shooterShadow != null) _shooterShadow.enabled = false;
        }

        // ---- Visuals ----------------------------------------------------------

        private void UpdateVisuals()
        {
            if (_aimLine != null && !_aiming)
            {
                _aimLine.enabled = false;
            }

            if (_floorLine != null)
            {
                _floorLine.enabled = true;
                _floorLine.color = EvaluateFloorLineColor(_warningState, Time.time);
            }

            if (_failLine != null)
            {
                _failLine.enabled = false;
            }

            if (_blastGlow != null && _blastGlow.enabled)
            {
                float p = Mathf.Clamp01((Time.unscaledTime - _blastGlowStart) / BlastFlashSeconds);
                Vector2 glowBounds = _blastGlow.sprite != null ? _blastGlow.sprite.bounds.size : Vector2.one;
                float diameter = _blastGlowRadius * 2f * Mathf.Lerp(0.45f, 1.2f, 1f - Mathf.Pow(1f - p, 3f));
                float gx = glowBounds.x > 0.0001f ? diameter / glowBounds.x : 1f;
                float gy = glowBounds.y > 0.0001f ? diameter / glowBounds.y : 1f;
                _blastGlow.transform.localScale = new Vector3(gx, gy, 1f);
                Color glowColor = _blastGlow.color;
                glowColor.a = 0.68f * Mathf.Pow(1f - p, 1.6f);
                _blastGlow.color = glowColor;
                if (p >= 1f)
                {
                    _blastGlow.enabled = false;
                }
            }

            if (_bombShockwave != null && _bombShockwave.enabled)
            {
                float p = Mathf.Clamp01((Time.unscaledTime - _bombShockwaveStart) / ShockwaveSeconds);
                Vector2 b = _bombShockwave.sprite != null ? (Vector2)_bombShockwave.sprite.bounds.size : Vector2.one;
                float grow = Mathf.Lerp(0.45f, 2.1f, 1f - Mathf.Pow(1f - p, 3f));
                float sx = b.x > 0.0001f ? (2f * _bombShockwaveRadii.x * grow) / b.x : 1f;
                float sy = b.y > 0.0001f ? (2f * _bombShockwaveRadii.y * grow) / b.y : 1f;
                Vector3 ps = _root != null ? _root.localScale : Vector3.one;
                _bombShockwave.transform.localScale = new Vector3(sx / Mathf.Max(0.01f, ps.x), sy / Mathf.Max(0.01f, ps.y), 1f);
                Color c = _bombShockwave.color;
                c.a = 0.85f * Mathf.Pow(1f - p, 1.5f);
                _bombShockwave.color = c;
                if (p >= 1f)
                {
                    _bombShockwave.enabled = false;
                }
            }

            UpdateBombAimPreview();
        }

        private SpriteRenderer _bombAimPreviewRing;
        private SpriteRenderer _bombShockwave;
        private Vector2 _bombShockwaveRadii;
        private float _bombShockwaveStart;
        private const float ShockwaveSeconds = 0.38f;

        private void UpdateBombAimPreview()
        {
            if (!_bombArmed || _sim == null || _state != BoardState.Playing || !IsInputEnabled || _art == null)
            {
                if (_bombAimPreviewRing != null) _bombAimPreviewRing.enabled = false;
                return;
            }

            if (_bombAimPreviewRing == null)
            {
                _bombAimPreviewRing = EnsureWorldSprite("BombAimPreviewRing", _art.Get(GameArt.Explosion),
                    ShooterPosition, CupLayerManager.MinCupSortingOrder - 1, out _);
                if (_bombAimPreviewRing != null) _bombAimPreviewRing.enabled = false;
            }

            if (_bombAimPreviewRing == null || _bombAimPreviewRing.sprite == null) return;

            Vector2 start = ShooterPosition;
            Vector2 dir = ComputeAimDirection(start);
            float travel = ComputeBombRayTravel(start, dir, 14f);
            Vector2 target = start + dir * travel;
            Vector2 radii = GetExplosionRadii(_settings.BombExplosionRadius);
            Vector2 size = _bombAimPreviewRing.sprite.bounds.size;
            Vector3 ps = _root != null ? _root.localScale : Vector3.one;
            float sx = size.x > 0.0001f ? (2f * radii.x) / (size.x * Mathf.Max(0.01f, ps.x)) : 1f;
            float sy = size.y > 0.0001f ? (2f * radii.y) / (size.y * Mathf.Max(0.01f, ps.y)) : 1f;

            _bombAimPreviewRing.transform.position = new Vector3(target.x, target.y, _bombAimPreviewRing.transform.position.z);
            _bombAimPreviewRing.transform.localScale = new Vector3(sx, sy, 1f);
            _bombAimPreviewRing.color = new Color(1f, 0.96f, 0.8f, 0.65f + 0.2f * Mathf.Sin(Time.unscaledTime * 8f));
            _bombAimPreviewRing.enabled = true;
        }

        private float ComputeBombRayTravel(Vector2 start, Vector2 dir, float maxTravel)
        {
            float bestT = maxTravel;
            if (_sim == null || _mapping == null) return bestT;

            for (int i = 0; i < _sim.BodyCount; i++)
            {
                GlassBody b = _sim.GetBodyAt(i);
                if (b.Retired || b.IsBomb) continue;
                Vector2 center = GetViewRootUnity(in b);
                float radius = Mathf.Max(0.15f, b.BodyRadius * _mapping.UnityPerPhysics + _settings.BombRadius * 0.5f);
                Vector2 oc = start - center;
                float bHalf = Vector2.Dot(oc, dir);
                float c = Vector2.Dot(oc, oc) - radius * radius;
                if (c <= 0f)
                {
                    bestT = Mathf.Min(bestT, 1.2f);
                    continue;
                }

                float disc = bHalf * bHalf - c;
                if (disc < 0f) continue;
                float t = -bHalf - Mathf.Sqrt(disc);
                if (t > 0.4f && t < bestT) bestT = t;
            }
            return bestT;
        }

        private void OnDisable()
        {
            if (_camera != null && _shakeAppliedOffset != Vector3.zero)
            {
                _camera.transform.position -= _shakeAppliedOffset;
                _shakeAppliedOffset = Vector3.zero;
            }
            StopShooterFuseGlow();
        }

        private void OnDispenserChanged()
        {
            DispenserChanged?.Invoke();
        }

        private void RefreshShooterVisuals()
        {
            if (_shooterCup == null)
            {
                return;
            }

            _shooterCup.enabled = true;
            if (_session == null || _art == null)
            {
                return;
            }

            if (_bombArmed)
            {
                Sprite bomb = _art.ItemIcon(1);
                _shooterCup.sprite = bomb;
                Vector2 bombSize = bomb != null ? GameArt.DesignSize(bomb) / BoardSettings.PixelsPerUnit : Vector2.one;
                float bodyScale = _settings.BombRadius * 2f;
                float bombLocalScale = bodyScale / bombSize.x;
                _shooterCup.transform.localScale = new Vector3(bombLocalScale, bombLocalScale, 1f);
                _shooterCup.transform.position = ShooterPosition;
                UpdateShooterShadow(bomb, bombLocalScale, true);
                return;
            }

            int tier = _session.Dispenser.CurrentTier;
            Sprite sprite = tier > 0 ? _art.Cup(tier) : null;
            _shooterCup.sprite = sprite;
            float factor = sprite != null ? _settings.CupScale : 1f;
            _shooterCup.transform.localScale = Vector3.one * factor;

            float pivotOffsetY = sprite != null && sprite.pixelsPerUnit > 0f
                ? (sprite.pivot.y / sprite.pixelsPerUnit) * factor
                : 0f;
            _shooterCup.transform.position = ShooterPosition + new Vector2(0f, pivotOffsetY);
            UpdateShooterShadow(sprite, factor, false);
        }

        private void UpdateShooterShadow(Sprite bodySprite, float bodyScale, bool isBomb)
        {
            if (_shooterShadow == null) return;
            Sprite shadowSprite = _art.Get(GameArt.CupShadow);
            _shooterShadow.sprite = shadowSprite;
            if (shadowSprite == null || bodySprite == null)
            {
                _shooterShadow.enabled = false;
                return;
            }

            _shooterShadow.enabled = true;
            Vector2 bodyWorldSize = (GameArt.DesignSize(bodySprite) / BoardSettings.PixelsPerUnit) * bodyScale;
            Sprite refCup = _art.Cup(1);
            float refCupHeight = refCup != null ? GameArt.DesignSize(refCup).y / BoardSettings.PixelsPerUnit : 0.48f;
            float factor = isBomb
                ? bodyWorldSize.x / Mathf.Max(0.01f, shadowSprite.bounds.size.x)
                : bodyWorldSize.y / Mathf.Max(0.01f, refCupHeight);

            _shooterShadow.transform.localScale = new Vector3(factor, factor, 1f);
            if (isBomb)
            {
                _shooterShadow.transform.position = ShooterPosition - new Vector2(0f, bodyWorldSize.y * 0.45f);
            }
            else
            {
                _shooterShadow.transform.position = ShooterPosition + new Vector2(0f, 0.02f * factor);
            }
        }

        private void OnDrawGizmos()
        {
            if (_settings == null) return;
            GlassBoardMapping map = _mapping ?? GetBaselineMapping();
            GetConfiguredPhysicsCorners(out GlassVec2 c0, out GlassVec2 c1, out GlassVec2 c2, out GlassVec2 c3);
            Vector3 u0 = ToV3(map.ToUnity(c0));
            Vector3 u1 = ToV3(map.ToUnity(c1));
            Vector3 u2 = ToV3(map.ToUnity(c2));
            Vector3 u3 = ToV3(map.ToUnity(c3));
            Vector3[] pts = { u0, u1, u2, u3 };

            Gizmos.color = Color.green;
            for (int e = 0; e < 4; e++)
            {
                Vector3 a = pts[e];
                Vector3 b = pts[(e + 1) % 4];
                Gizmos.DrawLine(a, b);
                Gizmos.DrawWireSphere(a, 0.08f);

                Vector3 mid = (a + b) * 0.5f;
                GlassVec2 dir = map.ToUnityDirection(e == 0 ? DefaultInward(c0, c1) : e == 1 ? DefaultInward(c1, c2) : e == 2 ? DefaultInward(c2, c3) : DefaultInward(c3, c0));
                GlassVec2 dirNorm = dir.Length > 1e-6f ? dir.Normalize() : new GlassVec2(0f, 1f);
                Gizmos.color = Color.cyan;
                Gizmos.DrawLine(mid, mid + new Vector3(dirNorm.X, dirNorm.Y, 0f) * 0.4f);
                Gizmos.color = Color.green;
            }

            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(new Vector3(ShooterPosition.x, ShooterPosition.y, 0f), 0.1f);

            Gizmos.color = Color.red;
            float leftX = BoardSettings.ToWorldX(_settings.TrayLeft);
            float rightX = BoardSettings.ToWorldX(_settings.TrayRight);
            Gizmos.DrawLine(new Vector3(leftX, FloorWorldY, 0f), new Vector3(rightX, FloorWorldY, 0f));

            DrawCupCollisionDebugGizmos(map);
        }

        private void DrawCupCollisionDebugGizmos(GlassBoardMapping map)
        {
            if (_sim == null || map == null || _settings == null) return;
            if (!_debugDrawCupColliders && !_debugDrawContactEllipses) return;

            if (_sim.CollisionMode == GlassCollisionMode.Capsule)
            {
                DrawCapsuleModeDebugGizmos(map);
                return;
            }

            int n = _sim.BodyCount;
            float k = map.UnityPerPhysics;
            if (_debugDrawCupColliders)
            {
                for (int i = 0; i < n; i++)
                {
                    GlassBody body = _sim.GetBodyAt(i);
                    if (body.Retired) continue;
                    GlassVec2 fc = body.FootCenter;
                    Vector3 fcU = ToV3(map.ToUnity(fc));
                    if (_debugDrawFootprintMarkers)
                    {
                        const float arm = 0.04f;
                        Gizmos.color = Color.cyan;
                        Gizmos.DrawLine(fcU + new Vector3(-arm, 0f, 0f), fcU + new Vector3(arm, 0f, 0f));
                        Gizmos.DrawLine(fcU + new Vector3(0f, -arm, 0f), fcU + new Vector3(0f, arm, 0f));
                        float bottomYU = map.ToUnity(new GlassVec2(0f, body.BottomEdgeY)).Y;
                        float halfW = 0.5f * Mathf.Max(0.05f, 2f * body.PackDepth * k);
                        Gizmos.color = new Color(1f, 0.55f, 0.05f);
                        Gizmos.DrawLine(new Vector3(fcU.x - halfW, bottomYU, 0f), new Vector3(fcU.x + halfW, bottomYU, 0f));
                    }
                    Gizmos.color = Color.green;
                    DrawPhysicsEllipseLoop(map, fc, body.RimRadius + _sim.Table.EdgeRim(in body, 1), body.RimRadius + _sim.Table.EdgeRim(in body, 1), 32);
                    Gizmos.color = new Color(0.45f, 0.8f, 1f);
                    DrawPhysicsEllipseLoop(map, fc, body.BodyRadius, body.BodyRadius, 32);
                }
            }

            if (_debugDrawContactEllipses)
            {
                float fuseGap = _sim.EffectiveFuseGap;
                for (int i = 0; i < n; i++)
                {
                    GlassBody a = _sim.GetBodyAt(i);
                    if (a.Retired) continue;
                    for (int j = i + 1; j < n; j++)
                    {
                        GlassBody b = _sim.GetBodyAt(j);
                        if (b.Retired) continue;
                        if (_sim.ProvablyApart(i, j, fuseGap + 0.3f)) continue;

                        _sim.GetPairScales(a.Tier, b.Tier, out float ws, out float hs);
                        PairFootprint fp = PairShape.Compute(in a, in b, ws, hs);
                        Gizmos.color = new Color(1f, 0.85f, 0.1f);
                        DrawPairFootprintEllipse(map, in a, in fp, 0f);
                        Gizmos.color = new Color(1f, 0.3f, 0.8f);
                        DrawPairFootprintEllipse(map, in a, in fp, fuseGap);
                    }
                }
            }
        }

        private static void DrawPairFootprintEllipse(GlassBoardMapping map, in GlassBody a, in PairFootprint fp, float expandSemiAxes)
        {
            const int segments = 48;
            GlassVec2 prevPhys = GlassBoardRules.EvaluateCollisionEllipsePoint(a.FootCenter, in fp, expandSemiAxes, 0f);
            Vector3 prev = ToV3(map.ToUnity(prevPhys));
            for (int s = 1; s <= segments; s++)
            {
                float theta = (s * Mathf.PI * 2f) / segments;
                GlassVec2 phys = GlassBoardRules.EvaluateCollisionEllipsePoint(a.FootCenter, in fp, expandSemiAxes, theta);
                Vector3 next = ToV3(map.ToUnity(phys));
                Gizmos.DrawLine(prev, next);
                prev = next;
            }
        }

        private void DrawCapsuleModeDebugGizmos(GlassBoardMapping map)
        {
            GlassSimulation sim = _sim;
            float k = map.UnityPerPhysics;
            float fuseGapPhys = sim.EffectiveFuseGap;

            for (int i = 0; i < sim.BodyCount; i++)
            {
                GlassBody b = sim.GetBodyAt(i);
                if (b.Retired) continue;

                sim.GetCapsuleGeometry(in b, out GlassVec2 center, out GlassVec2 segHalf, out float r);

                if (_debugDrawCupColliders)
                {
                    // Exact kernel capsule outline (bright green).
                    Gizmos.color = new Color(0.2f, 1f, 0.35f);
                    DrawCapsuleOutlineGizmo(map, center, segHalf.X, segHalf.Y, r);

                    if (_debugDrawFootprintMarkers)
                    {
                        Vector3 centerU = ToV3(map.ToUnity(center));
                        const float arm = 0.04f;
                        Gizmos.color = Color.cyan;
                        Gizmos.DrawLine(centerU + new Vector3(-arm, 0f, 0f), centerU + new Vector3(arm, 0f, 0f));
                        Gizmos.DrawLine(centerU + new Vector3(0f, -arm, 0f), centerU + new Vector3(0f, arm, 0f));

                        float bottomYU = map.ToUnity(new GlassVec2(0f, sim.GetBottomEdgeY(in b))).Y;
                        float halfW = 0.5f * Mathf.Max(0.05f, 2f * (r + Mathf.Abs(segHalf.X)) * k);
                        Gizmos.color = new Color(1f, 0.55f, 0.05f);
                        Gizmos.DrawLine(new Vector3(centerU.x - halfW, bottomYU, 0f), new Vector3(centerU.x + halfW, bottomYU, 0f));

                        // Thin grey tick showing body.Position (view root anchor) vs CapsuleCenter.
                        float rootYU = map.ToUnity(b.Position).Y;
                        Gizmos.color = new Color(0.6f, 0.6f, 0.6f);
                        Gizmos.DrawLine(new Vector3(centerU.x - halfW * 0.5f, rootYU, 0f), new Vector3(centerU.x + halfW * 0.5f, rootYU, 0f));
                    }
                }

                if (_debugDrawContactEllipses)
                {
                    // Exact isometric expansion of a capsule for gap <= fuseGap: radius + fuseGap, segment unchanged.
                    Gizmos.color = new Color(1f, 0.3f, 0.8f);
                    DrawCapsuleOutlineGizmo(map, center, segHalf.X, segHalf.Y, r + fuseGapPhys);
                }
            }
        }

        private static void DrawCapsuleOutlineGizmo(GlassBoardMapping map, GlassVec2 center, float segX, float segY, float r)
        {
            GlassVec2 seg = new GlassVec2(segX, segY);
            GlassVec2 axis = seg.Length > 1e-5f ? seg.Normalize() : new GlassVec2(1f, 0f);
            GlassVec2 perp = new GlassVec2(-axis.Y, axis.X);
            float radius = Mathf.Max(0.001f, r);
            GlassVec2 a = center - seg;
            GlassVec2 b = center + seg;

            Gizmos.DrawLine(ToV3(map.ToUnity(a + perp * radius)), ToV3(map.ToUnity(b + perp * radius)));

            Vector3 prev = ToV3(map.ToUnity(b + perp * radius));
            for (int i = 1; i <= 16; i++)
            {
                float phi = (Mathf.PI * 0.5f) - (i * Mathf.PI / 16f);
                GlassVec2 p = b + (axis * Mathf.Cos(phi) + perp * Mathf.Sin(phi)) * radius;
                Vector3 next = ToV3(map.ToUnity(p));
                Gizmos.DrawLine(prev, next);
                prev = next;
            }

            Gizmos.DrawLine(ToV3(map.ToUnity(b - perp * radius)), ToV3(map.ToUnity(a - perp * radius)));

            prev = ToV3(map.ToUnity(a - perp * radius));
            for (int i = 1; i <= 16; i++)
            {
                float phi = (-Mathf.PI * 0.5f) - (i * Mathf.PI / 16f);
                GlassVec2 p = a + (axis * Mathf.Cos(phi) + perp * Mathf.Sin(phi)) * radius;
                Vector3 next = ToV3(map.ToUnity(p));
                Gizmos.DrawLine(prev, next);
                prev = next;
            }
        }

        private static void DrawPhysicsEllipseLoop(GlassBoardMapping map, GlassVec2 centerPhys, float aPhys, float bPhys, int segments)
        {
            Vector3 centerU = ToV3(map.ToUnity(centerPhys));
            Vector3 prev = centerU + new Vector3(aPhys * map.UnityPerPhysics, 0f, 0f);
            for (int s = 1; s <= segments; s++)
            {
                float theta = (s * Mathf.PI * 2f) / segments;
                float xPhys = aPhys * Mathf.Cos(theta);
                float yPhys = bPhys * Mathf.Sin(theta);
                GlassVec2 dirU = map.ToUnityDirection(new GlassVec2(xPhys, yPhys));
                Vector3 next = new Vector3(centerU.x + dirU.X, centerU.y + dirU.Y, 0f);
                Gizmos.DrawLine(prev, next);
                prev = next;
            }
        }

        private static GlassVec2 DefaultInward(GlassVec2 a, GlassVec2 b)
        {
            // EdgeDir = normalize(b - a); InwardNormal = (dir.Y, -dir.X) (unit dir, scale irrelevant before normalize).
            GlassVec2 dir = (b - a).Normalize();
            return new GlassVec2(dir.Y, -dir.X);
        }

        private static Vector3 ToV3(GlassVec2 v) => new Vector3(v.X, v.Y, 0f);

        private static GlassVec2 ToGv(Vector2 v) => new GlassVec2(v.x, v.y);

        private static Vector2 ToVec(GlassVec2 v) => new Vector2(v.X, v.Y);
    }
}
