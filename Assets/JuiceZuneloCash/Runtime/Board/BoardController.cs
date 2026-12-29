using System;
using System.Collections;
using System.Collections.Generic;
using JuiceZuneloCash.Core.Board;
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

        /// <summary>堆积越过失败线并稳定后判定失败, waiting for 复活 or 重新开始.</summary>
        Failed,
    }

    public enum FailWarningState
    {
        Normal = 0,
        Approaching = 1,
        Crossing = 2,
    }

    /// <summary>
    /// The table: pushes cups from the shooter spot like billiards on a gravity-free plane, and merges
    /// same-tier contacts so the hit cup absorbs the incoming one and levels up in place. Setting
    /// <see cref="BoardSettings.MergeOnlyAtCell"/> restricts merges to the Cell target wall.
    /// Rules live in <see cref="GameSession"/>; laid out on bg_game (540×1080 design pixels).
    /// </summary>
    public sealed class BoardController : MonoBehaviour
    {
        [SerializeField] private BoardSettings _settings = new BoardSettings();

        [Header("Cup Prefab")]
        [Tooltip("桌上杯子的 Prefab（带 MergeElement 与 Rigidbody2D）。留空时退回纯代码 new GameObject。")]
        [SerializeField] private MergeElement _cupPrefab;

        public MergeElement CupPrefab
        {
            get => _cupPrefab;
            set => _cupPrefab = value;
        }

        [Header("VFX")]
        [SerializeField] private BoardVfxController _vfx;

        public BoardVfxController Vfx => _vfx;

        [Header("Cell Target Wall")]
        [Tooltip("仅勾选 Settings.MergeOnlyAtCell 时生效：在这面碰撞墙附近才触发同级 Merge。留空时自动找 Table/Cell，没有再找 Table/Ceiling。")]
        [SerializeField] private BoxCollider2D _cellWall;

        private readonly List<MergeElement> _elements = new List<MergeElement>();
        private readonly List<BombBehaviour> _bombs = new List<BombBehaviour>();
        private readonly Queue<(MergeElement A, MergeElement B)> _mergeQueue = new Queue<(MergeElement, MergeElement)>();
        private readonly Collider2D[] _overlapBuffer = new Collider2D[16];

        private GameSession _session;
        private Camera _camera;
        private GameArt _art;
        private PhysicsMaterial2D _physicsMaterial;
        private PhysicsMaterial2D _wallMaterial;
        private Transform _root;
        private SpriteRenderer _floorLine;
        private SpriteRenderer _failLine;
        private SpriteRenderer _aimLine;
        private SpriteRenderer _shooterCup;
        private SpriteRenderer _shooterShadow;
        private SpriteRenderer _targetingDimmer;
        private SpriteRenderer _explosion;
        private SpriteRenderer _backgroundRenderer;
        private const float TargetingDimmerAlpha = 0.78f;
        private SpriteRenderer _cover;
        private CupLayerManager _cupLayers;
        private Vector2 _coverBaseScale;
        private BoardState _state = BoardState.Playing;
        private bool _inputEnabled = true;
        private ItemType? _targetingItem;
        private bool _bombArmed;
        private bool _aiming;
        private Vector2 _aimDirection = Vector2.up;
        private float _launchCooldownUntil;
        private float _lastPushAt = -100f;
        private float _aboveTimer;
        private float _stableTimer;
        private float _alertTimer;
        private FailWarningState _warningState = FailWarningState.Normal;
        private float _mergeScanTimer;
        private float _mergeCooldownUntil;
        private float _stackTop = float.MinValue;
        private float _explosionUntil;

        public BoardSettings Settings => _settings;

        /// <summary>Initial launch speed in world units/s, editable in Inspector under BoardController → Settings → Launch.</summary>
        public float LaunchSpeed
        {
            get { return _settings.LaunchSpeed; }
            set { _settings.LaunchSpeed = Mathf.Max(0f, value); }
        }

        public BoardState State => _state;

        public bool IsInputEnabled => _inputEnabled && _state == BoardState.Playing;

        public bool IsAiming => _aiming;

        /// <summary>Item waiting for the player to tap a cup (锤子 / 升级道具).</summary>
        public ItemType? TargetingItem => _targetingItem;

        public bool IsBombArmed => _bombArmed;

        public bool IsWarning => _warningState != FailWarningState.Normal;

        public FailWarningState WarningState => _warningState;

        public PhysicsMaterial2D WallPhysicsMaterial => _wallMaterial;

        public int AliveBombCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _bombs.Count; i++)
                {
                    if (_bombs[i] != null)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        /// <summary>Top of the stack in world units, float.MinValue when the table is empty.</summary>
        public float StackTop => _stackTop;

        public float FailLineWorldY => BoardSettings.ToWorldY(_settings.FailLineY);

        /// <summary>底部虚线节点 FloorLine 的世界 Y 坐标（失败检测与预警闪烁都以该节点实际位置为准）。</summary>
        public float FloorWorldY => _floorLine != null ? _floorLine.transform.position.y : BoardSettings.ToWorldY(_settings.TrayBottom);

        public Vector2 ShooterPosition => BoardSettings.ToWorld(_settings.ShooterX, _settings.ShooterY);

        /// <summary>Tier waiting on the sand, 0 when a bomb is armed or nothing is dispensed.</summary>
        public int ShooterTier => _bombArmed || _session == null ? 0 : _session.Dispenser.CurrentTier;

        public bool IsBombOnShooter => _bombArmed;

        public PhysicsMaterial2D PhysicsMaterial => _physicsMaterial;

        public int AliveCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _elements.Count; i++)
                {
                    if (_elements[i] != null && _elements[i].IsAlive)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        /// <summary>场上有 Tier 10 及以上 switches the dispenser to the second probability set.</summary>
        public bool HasHighTier
        {
            get
            {
                int threshold = _session != null ? _session.Config.Dispenser.HighTierThreshold : int.MaxValue;
                for (int i = 0; i < _elements.Count; i++)
                {
                    MergeElement element = _elements[i];
                    if (element != null && element.IsAlive && element.Tier >= threshold)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        public event Action Failed;

        public event Action<MergeReport> Merged;

        public event Action<bool> WarningChanged;

        public event Action<int> Launched;

        public event Action<int> ElementDestroyed;

        /// <summary>Tap on a cup while an item is being targeted.</summary>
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
            }

            _session = session;
            _camera = camera;
            _art = art;
            _session.Dispenser.Changed += RefreshShooterVisuals;
            _session.Dispenser.Changed += OnDispenserChanged;

            if (_physicsMaterial == null)
            {
                _physicsMaterial = new PhysicsMaterial2D("ElementMaterial");
            }

            _physicsMaterial.bounciness = _settings.ElementBounciness;
            _physicsMaterial.friction = _settings.ElementFriction;

            if (_wallMaterial == null)
            {
                _wallMaterial = new PhysicsMaterial2D("WallMaterial");
            }

            _wallMaterial.bounciness = _settings.ElementBounciness;
            _wallMaterial.friction = _settings.WallFriction;

            Physics2D.velocityIterations = 10;
            Physics2D.positionIterations = 10;

            EnsureCupLayerManager();
            Build();
            ApplyWallMaterials();

            Physics2D.gravity = new Vector2(0f, _settings.Gravity);
            ClearBoard();
        }

        // ---- Setup ------------------------------------------------------------

        /// <summary>
        /// Editor helper for building/saving Board.prefab: fills missing static Table children
        /// without duplicating or moving ones already placed in the prefab.
        /// </summary>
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
            // Reuse the Table hierarchy stored in Board.prefab (or create it if absent); never
            // duplicate walls or overwrite hand-edited positions/scales on existing children.
            Transform existingTable = transform.Find("Table");
            _root = existingTable != null ? existingTable : new GameObject("Table").transform;
            if (_root.parent != transform)
            {
                _root.SetParent(transform, false);
            }

            BuildBackgrounds();
            BuildBounds();

            if (_cellWall == null)
            {
                Transform cellNode = _root.Find("Cell");
                if (cellNode == null) cellNode = _root.Find("Ceiling");
                if (cellNode != null) _cellWall = cellNode.GetComponent<BoxCollider2D>();
            }

            // The dashed slice is a visual reference line across the slide area; a second, red copy
            // is the 警戒线 and only shows once the pile gets pushed close to it.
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

            _explosion = EnsureWorldSprite("Explosion", _art.Get(GameArt.Explosion), ShooterPosition, CupLayerManager.ExplosionSortingOrder, out _);
            _explosion.enabled = false;

            // Dark backdrop for item targeting: above background/shadows/lines, below all cups.
            // Clone Background's GameObject directly — verified to render in URP 2D Renderer with intact sprite/material setup.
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

        /// <summary>The game background at design size, plus a stretched beach copy behind it that fills wide or tall screens.</summary>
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
            // Closed four-wall slide arena: side walls run from the bottom rail (below the shooter)
            // up to the inner top edge of the table. Existing prefab walls are left untouched.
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

        private void ApplyWallMaterials()
        {
            ApplyWallMaterialTo("WallLeft");
            ApplyWallMaterialTo("WallRight");
            ApplyWallMaterialTo("Ceiling");
            ApplyWallMaterialTo("BottomWall");
        }

        private void ApplyWallMaterialTo(string name)
        {
            Transform child = _root != null ? _root.Find(name) : null;
            if (child == null) return;
            BoxCollider2D box = child.GetComponent<BoxCollider2D>();
            if (box != null)
            {
                box.sharedMaterial = _wallMaterial;
            }
        }

        private void EnsureBox(string name, Vector2 position, Vector2 size)
        {
            Transform child = _root.Find(name);
            if (child != null)
            {
                if (child.GetComponent<BoxCollider2D>() == null)
                {
                    child.gameObject.AddComponent<BoxCollider2D>();
                }
                return;
            }

            CreateBox(name, position, size);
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

        /// <summary>Extends the background cover to whatever the camera shows (called when the aspect changes).</summary>
        public void FrameVisibleArea(float worldWidth, float worldHeight)
        {
            if (_cover == null)
            {
                return;
            }

            float baseWidth = GameArt.DesignWidth / BoardSettings.PixelsPerUnit;
            float baseHeight = GameArt.DesignHeight / BoardSettings.PixelsPerUnit;
            float scaleX = Mathf.Max(baseWidth, worldWidth) / baseWidth;
            float scaleY = Mathf.Max(baseHeight, worldHeight) / baseHeight;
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

        private void FixedUpdate()
        {
            if (_state != BoardState.Playing)
            {
                return;
            }

            float deltaTime = Time.fixedDeltaTime;
            float decay = Mathf.Pow(_settings.SlideDecayBase, deltaTime);
            float restSpeedSq = _settings.RestSpeed * _settings.RestSpeed;

            for (int i = 0; i < _elements.Count; i++)
            {
                MergeElement element = _elements[i];
                if (element == null || !element.IsAlive || element.Body == null)
                {
                    continue;
                }

                Rigidbody2D body = element.Body;
                body.drag = 0f;
                if (body.IsSleeping())
                {
                    continue;
                }

                Vector2 velocity = body.velocity;
                body.velocity = velocity.sqrMagnitude < restSpeedSq ? Vector2.zero : velocity * decay;
            }
        }

        private void Update()
        {
            if (_session == null)
            {
                return;
            }

            UpdateProximityMerges(Time.deltaTime);
            ProcessMergeQueue();
            UpdateTableBounds();
            UpdateFailDetection(Time.deltaTime);
            UpdateInput();
            UpdateVisuals();
        }

        // ---- Merging ------------------------------------------------------------

        /// <summary>Called from a physics callback; only flags the pair, the merge itself runs next Update.</summary>
        public void RequestMerge(MergeElement a, MergeElement b)
        {
            if (a == null || b == null || a == b || a.IsMerging || b.IsMerging || a.Tier != b.Tier)
            {
                return;
            }

            if (_settings.MergeCooldown > 0f && Time.time < _mergeCooldownUntil)
            {
                return;
            }

            ResolveMergeRoles(a, b, out MergeElement target, out MergeElement incoming);
            target.MarkMerging();
            incoming.MarkMerging();
            _mergeQueue.Enqueue((target, incoming));
        }

        private static void ResolveMergeRoles(MergeElement a, MergeElement b, out MergeElement target, out MergeElement incoming)
        {
            if (a.MoveOrder != b.MoveOrder)
            {
                incoming = a.MoveOrder > b.MoveOrder ? a : b;
                target = a.MoveOrder > b.MoveOrder ? b : a;
                return;
            }

            Vector2 velocityA = a.Body != null ? a.Body.velocity : Vector2.zero;
            Vector2 velocityB = b.Body != null ? b.Body.velocity : Vector2.zero;
            if (velocityA.sqrMagnitude > velocityB.sqrMagnitude + 0.001f)
            {
                incoming = a;
                target = b;
            }
            else
            {
                target = a;
                incoming = b;
            }
        }

        private void ProcessMergeQueue()
        {
            while (_mergeQueue.Count > 0)
            {
                (MergeElement target, MergeElement incoming) = _mergeQueue.Dequeue();
                if (target == null || incoming == null
                    || !target.gameObject.activeInHierarchy || !incoming.gameObject.activeInHierarchy)
                {
                    continue;
                }

                Merge(target, incoming);
            }
        }

        private void Merge(MergeElement target, MergeElement incoming)
        {
            if (_settings.MergeCooldown > 0f)
            {
                _mergeCooldownUntil = Time.time + _settings.MergeCooldown;
            }

            int resultingTier = target.Tier + 1;
            Vector2 impactOffset = target.transform.position - incoming.transform.position;
            Vector2 incomingVelocity = incoming.Body != null ? incoming.Body.velocity : Vector2.zero;

            DestroyElementObject(incoming);

            // resultingTier above the max means two top-tier cups vanished.
            MergeReport report = _session.OnMerge(resultingTier);
            if (report.Vanished)
            {
                DestroyElementObject(target);
            }
            else
            {
                target.CompleteMergeUpgrade();
                target.ApplyTier(resultingTier, _art);
            }

            Merged?.Invoke(report);

            if (!report.Vanished)
            {
                TryChainMerge(target);
                if (!target.IsMerging && target.IsAlive)
                {
                    ApplyMergeInertia(target, impactOffset, incomingVelocity);
                }
            }
        }

        private void ApplyMergeInertia(MergeElement cup, Vector2 impactOffset, Vector2 incomingVelocity)
        {
            if (_settings.MergeInertiaSpeed <= 0f || cup == null || !cup.IsAlive || cup.Body == null)
            {
                return;
            }

            Vector2 direction = impactOffset.sqrMagnitude > 0.0004f
                ? impactOffset.normalized
                : (incomingVelocity.sqrMagnitude > 0.01f ? incomingVelocity.normalized : Vector2.up);
            cup.Body.velocity = direction * _settings.MergeInertiaSpeed;
            cup.Body.WakeUp();
        }

        private void TryChainMerge(MergeElement upgraded)
        {
            for (int i = 0; i < _elements.Count; i++)
            {
                MergeElement other = _elements[i];
                if (other == null || other == upgraded || !other.IsAlive || other.IsMerging || other.Tier != upgraded.Tier)
                {
                    continue;
                }

                float reach = (upgraded.Shape.Size.x * Mathf.Abs(upgraded.transform.localScale.x)
                    + other.Shape.Size.x * Mathf.Abs(other.transform.localScale.x)) * 0.5f + _settings.MergeGap;
                Vector2 delta = (Vector2)(other.transform.position - upgraded.transform.position);
                if (delta.sqrMagnitude <= reach * reach)
                {
                    RequestMerge(upgraded, other);
                    break;
                }
            }
        }

        public MergeElement SpawnElement(int tier, Vector2 position)
        {
            GameObject gameObject;
            MergeElement element;
            if (_cupPrefab != null)
            {
                element = Instantiate(_cupPrefab, _root, false);
                gameObject = element.gameObject;
                gameObject.transform.position = position;
            }
            else
            {
                gameObject = new GameObject("Cup" + tier);
                gameObject.transform.SetParent(_root, false);
                gameObject.transform.position = position;

                gameObject.AddComponent<Rigidbody2D>();
                var visual = new GameObject("Visual");
                visual.transform.SetParent(gameObject.transform, false);
                visual.AddComponent<SpriteRenderer>();
                element = gameObject.AddComponent<MergeElement>();
            }

            gameObject.name = "Cup" + tier;
            Rigidbody2D body = gameObject.GetComponent<Rigidbody2D>();
            if (body == null) body = gameObject.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            body.drag = 0f;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            body.freezeRotation = true;
            body.sharedMaterial = _physicsMaterial;

            element.Setup(this, tier, _art);
            body.mass = BoardSettings.GetTierMass(tier);
            _elements.Add(element);
            EnsureCupLayerManager().Register(element);
            return element;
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
            if (element == null || !_elements.Contains(element))
            {
                return;
            }

            int tier = element.Tier;
            DestroyElementObject(element);
            ElementDestroyed?.Invoke(tier);
        }

        private void DestroyElementObject(MergeElement element)
        {
            element.MarkMerging();
            _elements.Remove(element);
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

        // ---- Cell target wall merging ---------------------------------------------

        /// <summary>True when this collider is the configured Cell target wall.</summary>
        public bool IsCellWall(Collider2D collider)
        {
            return _cellWall != null && collider != null && collider == _cellWall;
        }

        /// <summary>
        /// Cup-to-cup contact callback: any same-tier contact merges by default (the hit cup absorbs
        /// the incoming one); when MergeOnlyAtCell is enabled only contacts at the Cell wall merge.
        /// </summary>
        public void NotifyCupTouch(MergeElement a, MergeElement b)
        {
            if (_settings.MergeOnlyAtCell && !IsCupAtCell(a) && !IsCupAtCell(b))
            {
                return;
            }

            RequestMerge(a, b);
        }

        /// <summary>Whether a cup is within the Cell wall's merge reach.</summary>
        public bool IsCupAtCell(MergeElement cup)
        {
            if (_cellWall == null || cup == null || !cup.IsAlive)
            {
                return false;
            }

            Vector2 pos = cup.transform.position;
            Vector2 closest = _cellWall.bounds.ClosestPoint(pos);
            float reach = cup.Shape.Size.x * 0.5f * Mathf.Abs(cup.transform.localScale.x) + _settings.CellMergeReach;
            Vector2 delta = pos - closest;
            return delta.sqrMagnitude <= reach * reach;
        }

        private void UpdateProximityMerges(float deltaTime)
        {
            if (_state != BoardState.Playing)
            {
                return;
            }

            _mergeScanTimer += deltaTime;
            if (_mergeScanTimer < Mathf.Max(0.01f, _settings.MergeScanInterval))
            {
                return;
            }

            _mergeScanTimer = 0f;
            ScanProximityMerges();
        }

        /// <summary>
        /// Periodic non-collision pairing scan: same-tier alive cups whose collider gap is at most
        /// MergeGap are enqueued through RequestMerge. Iteration order follows _elements so pairs are stable.
        /// </summary>
        public void ScanProximityMerges()
        {
            if (_state != BoardState.Playing)
            {
                return;
            }

            if (_settings.MergeCooldown > 0f && Time.time < _mergeCooldownUntil)
            {
                return;
            }

            Physics2D.SyncTransforms();
            float gap = Mathf.Max(0f, _settings.MergeGap);

            for (int i = 0; i < _elements.Count; i++)
            {
                MergeElement a = _elements[i];
                if (a == null || !a.IsAlive || a.IsMerging)
                {
                    continue;
                }

                Collider2D colliderA = a.Collider;
                if (colliderA == null || !colliderA.enabled)
                {
                    continue;
                }

                for (int j = i + 1; j < _elements.Count; j++)
                {
                    MergeElement b = _elements[j];
                    if (b == null || !b.IsAlive || b.IsMerging || b.Tier != a.Tier)
                    {
                        continue;
                    }

                    if (_settings.MergeOnlyAtCell && !IsCupAtCell(a) && !IsCupAtCell(b))
                    {
                        continue;
                    }

                    Collider2D colliderB = b.Collider;
                    if (colliderB == null || !colliderB.enabled)
                    {
                        continue;
                    }

                    if (Physics2D.Distance(colliderA, colliderB).distance <= gap)
                    {
                        RequestMerge(a, b);
                        break;
                    }
                }
            }
        }

        /// <summary>
        /// Maintains StackTop display value and a soft safety net for cups squeezed far outside the arena walls.
        /// </summary>
        private void UpdateTableBounds()
        {
            _stackTop = float.MinValue;
            float floor = FloorWorldY;
            float minX = BoardSettings.ToWorldX(_settings.TrayLeft) - 0.5f;
            float maxX = BoardSettings.ToWorldX(_settings.TrayRight) + 0.5f;
            float minY = BoardSettings.ToWorldY(_settings.BottomWallY) - 0.5f;
            float maxY = BoardSettings.ToWorldY(_settings.TrayTop) + 0.5f;

            for (int i = 0; i < _elements.Count; i++)
            {
                MergeElement element = _elements[i];
                if (element == null || !element.IsAlive)
                {
                    continue;
                }

                _stackTop = Mathf.Max(_stackTop, element.Top);

                Vector2 pos = element.transform.position;
                if (pos.x < minX || pos.x > maxX || pos.y < minY || pos.y > maxY)
                {
                    float clampedX = Mathf.Clamp(pos.x, minX + 0.5f, maxX - 0.5f);
                    float clampedY = Mathf.Clamp(pos.y, minY + 0.5f, maxY - 0.5f);
                    element.Body.position = new Vector2(clampedX, clampedY);
                    element.Body.velocity = Vector2.zero;
                }
            }

            if (_elements.Count == 0)
            {
                _stackTop = floor;
            }
        }

        /// <summary>
        /// Three-state bottom line: Normal -> Approaching (settled cup within WarningDistance for
        /// AlertOnDelay, yellow-red pulse) -> Crossing (past line but not failed yet, faster and redder
        /// flash until Fail or back to safety). Cups inside LaunchGraceSeconds never warn or fail.
        /// </summary>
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

            for (int i = 0; i < _elements.Count; i++)
            {
                MergeElement element = _elements[i];
                if (element == null || !element.IsAlive || element.Body == null)
                {
                    continue;
                }

                if (element.WasLaunchedWithin(_settings.LaunchGraceSeconds))
                {
                    continue;
                }

                float metricY = _settings.WholeItemPastLine ? element.Top : element.Bottom;
                bool settled = IsSettledCup(element, maxSettledSpeedSq);

                if (metricY < lineY)
                {
                    anyCrossing = true;
                    if (settled)
                    {
                        anySettledCrossing = true;
                    }
                }
                else if (settled && metricY <= lineY + _settings.WarningDistance)
                {
                    hasNearSettled = true;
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

        private bool IsSettledCup(MergeElement element, float maxSpeedSq)
        {
            return element.Body != null
                && element.Body.velocity.sqrMagnitude <= maxSpeedSq
                && !element.WasLaunchedWithin(_settings.LaunchGraceSeconds);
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

            if (Input.GetMouseButtonDown(0))
            {
                if (IsPointerOverUi())
                {
                    return;
                }

                if (_targetingItem.HasValue)
                {
                    HandleTargetingTap();
                    return;
                }

                if (!IsInLaunchArea(Input.mousePosition) || Input.touchCount > 1 || !CanStartPush())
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
            Vector2 offset = ScreenToWorld(screenPosition) - ShooterPosition;
            if (offset.y <= 0.05f)
            {
                offset = Vector2.up;
            }

            float angle = Mathf.Clamp(Vector2.SignedAngle(Vector2.up, offset), -_settings.MaxAimAngle, _settings.MaxAimAngle);
            _aimDirection = Quaternion.Euler(0f, 0f, angle) * (Vector3)Vector2.up;

            float radius = _bombArmed ? _settings.BombRadius : CurrentColliderWidth() * 0.5f;
            Sprite lineSprite = _art != null && _art.Get(GameArt.AimLine) != null ? _art.Get(GameArt.AimLine) : _aimLine.sprite;
            if (lineSprite != null) _aimLine.sprite = lineSprite;

            Vector2 lineSize = lineSprite != null ? lineSprite.bounds.size : new Vector2(0.04f, 3.325f);
            _aimLine.enabled = true;
            _aimLine.sortingOrder = CupLayerManager.AimLineSortingOrder;
            // 长度固定用贴图原始长度（localScale.y = 1，不拉伸），只调宽度
            _aimLine.transform.position = ShooterPosition + _aimDirection * (radius + lineSize.y * 0.5f);
            _aimLine.transform.rotation = Quaternion.Euler(0f, 0f, angle);
            _aimLine.transform.localScale = new Vector3(
                lineSize.x > 0.0001f ? _settings.AimLineWidth / lineSize.x : 1f,
                1f,
                1f);
        }

        private float CurrentColliderWidth()
        {
            if (_cupPrefab != null)
            {
                CapsuleCollider2D capsule = _cupPrefab.GetComponentInChildren<CapsuleCollider2D>(true);
                if (capsule != null)
                {
                    return capsule.size.x * Mathf.Abs(capsule.transform.lossyScale.x);
                }
            }

            return 0.36f;
        }

        /// <summary>Player input gate for a billiard push: cooldown, previous push settled (or timed out), spot clear.</summary>
        private bool CanStartPush()
        {
            if (Time.time < _launchCooldownUntil)
            {
                return false;
            }

            if (_settings.RequireSettleToPush && Time.time - _lastPushAt < _settings.MaxPushTravelTime)
            {
                float maxSpeedSq = _settings.StableSpeed * _settings.StableSpeed * 4f;
                for (int i = 0; i < _elements.Count; i++)
                {
                    MergeElement element = _elements[i];
                    if (element != null && element.IsAlive && element.Body != null
                        && element.Body.velocity.sqrMagnitude > maxSpeedSq)
                    {
                        return false;
                    }
                }

                for (int i = 0; i < _bombs.Count; i++)
                {
                    if (_bombs[i] != null && _bombs[i].Body != null
                        && _bombs[i].Body.velocity.sqrMagnitude > maxSpeedSq)
                    {
                        return false;
                    }
                }
            }

            float spotRadius = CurrentColliderWidth() * 0.5f * 0.85f;
            int overlapCount = Physics2D.OverlapCircleNonAlloc(ShooterPosition, spotRadius, _overlapBuffer);
            for (int i = 0; i < overlapCount; i++)
            {
                if (_overlapBuffer[i] != null && _overlapBuffer[i].GetComponentInParent<MergeElement>() != null)
                {
                    return false;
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
                SpawnBomb(_aimDirection);
                BombArmedChanged?.Invoke(false);
                Launched?.Invoke(0);
            }
            else
            {
                _launchCooldownUntil = Time.time + _settings.LaunchCooldown;
                _lastPushAt = Time.time;
                int tier = _session.Dispenser.Pop(HasHighTier);
                MergeElement element = SpawnElement(tier, ShooterPosition + _aimDirection * 0.05f);
                element.Body.velocity = _aimDirection * _settings.LaunchSpeed;
                element.MarkLaunched();
                Launched?.Invoke(tier);
            }

            RefreshShooterVisuals();
        }

        /// <summary>True when a screen press lands inside the table/launcher band (between TrayTop and BottomWallY, plus margins).</summary>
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
            UpdateTargetingPresentation();
            TargetingChanged?.Invoke(item);
            return true;
        }

        public void CancelTargeting()
        {
            if (!_targetingItem.HasValue)
            {
                return;
            }

            _targetingItem = null;
            UpdateTargetingPresentation();
            TargetingChanged?.Invoke(null);
        }

        private void HandleTargetingTap()
        {
            Vector2 world = ScreenToWorld(Input.mousePosition);
            int count = Physics2D.OverlapCircleNonAlloc(world, 0.15f, _overlapBuffer);
            MergeElement best = null;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                MergeElement element = _overlapBuffer[i] != null ? _overlapBuffer[i].GetComponentInParent<MergeElement>() : null;
                if (element == null || !element.IsAlive)
                {
                    continue;
                }

                float distance = ((Vector2)element.transform.position - world).sqrMagnitude;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = element;
                }
            }

            if (best != null)
            {
                ElementSelected?.Invoke(best, _targetingItem.Value);
            }
        }

        /// <summary>Runs the targeted item on the chosen cup (after the "This one?" confirmation).</summary>
        public bool ApplyTargetedItem(MergeElement element, ItemType item)
        {
            if (element == null || !element.IsAlive || !_elements.Contains(element))
            {
                return false;
            }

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
                    if (!_session.OnUpgradeItem(element.Tier, out int newTier))
                    {
                        return false;
                    }

                    element.ApplyTier(newTier, _art);
                    return true;

                default:
                    return false;
            }
        }

        public bool ArmBomb()
        {
            if (!IsInputEnabled || _bombArmed)
            {
                return false;
            }

            CancelTargeting();
            _bombArmed = true;
            RefreshShooterVisuals();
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
            RefreshShooterVisuals();
            BombArmedChanged?.Invoke(false);
        }

        private BombBehaviour SpawnBomb(Vector2 direction)
        {
            var gameObject = new GameObject("Bomb");
            gameObject.transform.SetParent(_root, false);
            gameObject.transform.position = ShooterPosition + direction * 0.1f;
            gameObject.AddComponent<Rigidbody2D>();
            gameObject.AddComponent<CircleCollider2D>();

            var bomb = gameObject.AddComponent<BombBehaviour>();
            bomb.Setup(this, _art, _physicsMaterial);
            bomb.Body.velocity = direction * _settings.LaunchSpeed;
            bomb.Body.WakeUp();
            _bombs.Add(bomb);
            return bomb;
        }

        public static Vector2 ComputeOuterBlastVelocity(Vector2 cupPosition, Vector2 blastCenter, float outerRadius, float blastForce, float mass)
        {
            return ComputeOuterBlastVelocity(cupPosition, blastCenter, new Vector2(outerRadius, outerRadius), blastForce, mass);
        }

        /// <summary>Elliptical outer blast push: semi-axes outerRadii=(outerRx, outerRy), normalized distance 0..1 falloff.</summary>
        public static Vector2 ComputeOuterBlastVelocity(Vector2 cupPosition, Vector2 blastCenter, Vector2 outerRadii, float blastForce, float mass)
        {
            if (outerRadii.x <= 0f || outerRadii.y <= 0f)
            {
                return Vector2.zero;
            }

            Vector2 delta = cupPosition - blastCenter;
            float nx = delta.x / outerRadii.x;
            float ny = delta.y / outerRadii.y;
            float normalizedDistance = Mathf.Sqrt(nx * nx + ny * ny);
            if (normalizedDistance > 1f)
            {
                return Vector2.zero;
            }

            float distance = delta.magnitude;
            Vector2 direction = distance > 0.0001f ? delta / distance : Vector2.up;
            float falloff = Mathf.Max(0f, 1f - normalizedDistance);
            float speed = falloff * blastForce / Mathf.Max(0.2f, mass);
            return direction * speed;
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

        /// <summary>Explosion ellipse semi-axes: (rx, ry) with ry derived from the explosion_range sprite aspect ratio.</summary>
        public Vector2 GetExplosionRadii(float radius)
        {
            float rx = Mathf.Max(0f, radius);
            Sprite sprite = _art != null && _art.Get(GameArt.Explosion) != null
                ? _art.Get(GameArt.Explosion)
                : (_explosion != null ? _explosion.sprite : null);
            Vector2 spriteSize = sprite != null ? sprite.bounds.size : new Vector2(1.57f, 1.19f);
            float ry = spriteSize.x > 0.0001f ? rx * (spriteSize.y / spriteSize.x) : rx;
            return new Vector2(rx, ry);
        }

        private static float GetCupCollisionRadius(MergeElement cup)
        {
            Collider2D collider = cup.Collider;
            if (collider != null)
            {
                Vector2 extents = collider.bounds.extents;
                return Mathf.Max(extents.x, extents.y);
            }

            return 0.18f;
        }

        /// <summary>
        /// Elliptical blast around <paramref name="position"/> matching explosion_range proportions:
        /// inner ellipse (semi-axes rx+cupR, ry+cupR) clears cups; remaining cups inside 2x outer ellipse
        /// receive a radial velocity scaled by normalized elliptical distance and mass.
        /// </summary>
        public void Explode(Vector2 position, float radius)
        {
            Physics2D.SyncTransforms();
            Vector2 radii = GetExplosionRadii(radius);
            Vector2 outerRadii = radii * 2f;
            int destroyed = 0;
            if (_vfx != null)
            {
                _vfx.PlayBombDust(position, radius);
            }

            for (int i = _elements.Count - 1; i >= 0; i--)
            {
                MergeElement element = _elements[i];
                if (element == null || !element.IsAlive)
                {
                    continue;
                }

                float cupRadius = GetCupCollisionRadius(element);
                Vector2 clearRadii = new Vector2(radii.x + cupRadius, radii.y + cupRadius);
                Vector2 delta = (Vector2)element.transform.position - position;
                if (IsInsideEllipse(delta, clearRadii))
                {
                    if (_vfx != null)
                    {
                        _vfx.PlayHammerHit(element.transform.position, element.Tier);
                    }

                    RemoveElement(element);
                    destroyed++;
                }
            }

            for (int i = 0; i < _elements.Count; i++)
            {
                MergeElement element = _elements[i];
                if (element == null || !element.IsAlive || element.Body == null)
                {
                    continue;
                }

                Vector2 blastVelocity = ComputeOuterBlastVelocity(
                    element.transform.position, position, outerRadii, _settings.BombBlastForce, element.Body.mass);
                if (blastVelocity.sqrMagnitude <= 0f)
                {
                    continue;
                }

                element.Body.velocity += blastVelocity;
                element.Body.WakeUp();
            }

            if (_explosion != null && _explosion.sprite != null)
            {
                Vector2 size = _explosion.sprite.bounds.size;
                _explosion.transform.position = position;
                _explosion.transform.localScale = new Vector3(
                    size.x > 0.0001f ? (radii.x * 2f) / size.x : 1f,
                    size.y > 0.0001f ? (radii.y * 2f) / size.y : 1f,
                    1f);
                _explosion.enabled = true;
                _explosionUntil = Time.time + 0.45f;
            }

            BombExploded?.Invoke(destroyed);
        }

        public void NotifyBombGone(BombBehaviour bomb)
        {
            _bombs.Remove(bomb);
        }

        // ---- Revive / restart ------------------------------------------------

        /// <summary>复活: removes up to 10 low-tier cups starting from the 警戒线 and resumes play.</summary>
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
                    // 警戒线现在是底部虚线：用“距底部虚线的距离”作为 Height 传入，配合 ReviveRule 的降序排序实现从警戒线往里消除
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

        /// <summary>重新开始会清除桌面所有元素.</summary>
        public void ClearBoard()
        {
            StopAllCoroutines();
            for (int i = 0; i < _elements.Count; i++)
            {
                if (_elements[i] != null)
                {
                    DestroyObject(_elements[i].gameObject);
                }
            }

            for (int i = 0; i < _bombs.Count; i++)
            {
                if (_bombs[i] != null)
                {
                    DestroyObject(_bombs[i].gameObject);
                }
            }

            _elements.Clear();
            _bombs.Clear();
            if (_cupLayers != null) _cupLayers.Clear();
            _mergeQueue.Clear();
            _mergeScanTimer = 0f;
            _mergeCooldownUntil = 0f;
            _state = BoardState.Playing;
            _inputEnabled = true;
            _aiming = false;
            ResetFailTimers();
            SetWarningState(FailWarningState.Normal);
            CancelTargeting();
            if (_bombArmed)
            {
                _bombArmed = false;
                BombArmedChanged?.Invoke(false);
            }

            if (_aimLine != null)
            {
                _aimLine.enabled = false;
            }

            RefreshShooterVisuals();
            Restarted?.Invoke();
        }

        /// <summary>Pauses the simulation and input while a popup is on screen.</summary>
        public void SetPaused(bool paused)
        {
            _inputEnabled = !paused;
            if (paused)
            {
                _aiming = false;
            }

            Physics2D.simulationMode = paused ? SimulationMode2D.Script : SimulationMode2D.FixedUpdate;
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

            // Legacy upper fail line stays hidden; bottom dashed line (_floorLine) is the warning/fail line.
            if (_failLine != null)
            {
                _failLine.enabled = false;
            }

            if (_explosion != null && _explosion.enabled)
            {
                Color color = _explosion.color;
                color.a = Mathf.Clamp01((_explosionUntil - Time.unscaledTime) / 0.45f);
                _explosion.color = color;
                if (Time.unscaledTime >= _explosionUntil)
                {
                    _explosion.enabled = false;
                }
            }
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
                UpdateShooterShadow(bomb, bombLocalScale, true);
                return;
            }

            int tier = _session.Dispenser.CurrentTier;
            Sprite sprite = tier > 0 ? _art.Cup(tier) : null;
            _shooterCup.sprite = sprite;
            float factor = sprite != null ? _settings.CupScale : 1f;
            _shooterCup.transform.localScale = Vector3.one * factor;

            // 待发杯底边对齐发射锚点 ShooterPosition（与发射后根节点在杯底的杯子一致）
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
                // 待发杯以 ShooterPosition 为底部锚点，阴影贴近底部锚线
                _shooterShadow.transform.position = ShooterPosition + new Vector2(0f, 0.02f * factor);
            }
        }
    }
}
