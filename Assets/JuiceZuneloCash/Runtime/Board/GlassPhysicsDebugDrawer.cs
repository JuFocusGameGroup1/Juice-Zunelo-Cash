using System.Collections.Generic;
using JuiceZuneloCash.Core.GlassSim;
using UnityEngine;
using UnityEngine.Rendering;

namespace JuiceZuneloCash.Runtime.Board
{
    /// <summary>
    /// Runtime physics debug overlay drawn as a single dynamic Mesh (one material, one draw call),
    /// visible in Game view and on device (unlike Scene-view-only Gizmos).
    /// </summary>
    public sealed class GlassPhysicsDebugDrawer : MonoBehaviour
    {
        private const float LineZ = -1f;

        [SerializeField] private bool _showShapes;
        [SerializeField] private bool _showContacts;
        [SerializeField] private bool _showPairEllipses;

        private BoardController _board;
        private GameObject _lineObject;
        private MeshFilter _filter;
        private MeshRenderer _renderer;
        private Mesh _mesh;
        private Material _material;

        private List<Vector3> _verts;
        private List<Color> _colors;
        private List<int> _tris;
        private readonly HashSet<int> _contactHandles = new HashSet<int>();

        private float _halfWidthWorld = 0.01f;

        public float LineWidthPixels { get; set; } = 2.5f;

        public bool ShowFloatingPanel { get; set; } = false;

        public bool ShowFuseRange { get; set; }

        private bool _panelCollapsed;
        private int _editTier = 1;
        private bool _stylesInitialized;
        private GUIStyle _styleTitle;
        private GUIStyle _styleSmall;
        private GUIStyle _styleButton;

        public bool ShowShapes
        {
            get { return _showShapes; }
            set { _showShapes = value; }
        }

        public bool ShowContacts
        {
            get { return _showContacts; }
            set { _showContacts = value; }
        }

        public bool ShowPairEllipses
        {
            get { return _showPairEllipses; }
            set { _showPairEllipses = value; }
        }

        public bool IsActiveAndEnabledRenderer => _renderer != null && _renderer.enabled;

        public int LastSegmentCount { get; private set; }

        public void Initialize(BoardController board)
        {
            if (board != null) _board = board;
            EnsureResources();
        }

        private void EnsureResources()
        {
            if (_verts == null) _verts = new List<Vector3>(8192);
            if (_colors == null) _colors = new List<Color>(8192);
            if (_tris == null) _tris = new List<int>(12288);

            if (_renderer == null || _mesh == null)
            {
                if (_lineObject == null)
                {
                    Transform existing = transform.Find("PhysicsDebugLines");
                    _lineObject = existing != null ? existing.gameObject : new GameObject("PhysicsDebugLines");
                    _lineObject.transform.SetParent(transform, false);
                    _lineObject.transform.localPosition = Vector3.zero;
                    _lineObject.transform.localRotation = Quaternion.identity;
                    _lineObject.transform.localScale = Vector3.one;
                }

                _filter = _lineObject.GetComponent<MeshFilter>();
                if (_filter == null) _filter = _lineObject.AddComponent<MeshFilter>();
                _renderer = _lineObject.GetComponent<MeshRenderer>();
                if (_renderer == null) _renderer = _lineObject.AddComponent<MeshRenderer>();

                if (_mesh == null)
                {
                    _mesh = new Mesh { name = "GlassPhysicsDebugMesh" };
                    _mesh.MarkDynamic();
                    _mesh.indexFormat = IndexFormat.UInt32;
                }
                _filter.sharedMesh = _mesh;

                if (_material == null)
                {
                    Shader shader = Shader.Find("Sprites/Default");
                    if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
                    if (shader != null) _material = new Material(shader) { name = "GlassPhysicsDebugMat" };
                    if (_material != null)
                    {
                        _material.renderQueue = (int)RenderQueue.Transparent;
                        _renderer.sharedMaterial = _material;
                    }
                }

                _renderer.sortingOrder = 30000;
                _renderer.shadowCastingMode = ShadowCastingMode.Off;
                _renderer.receiveShadows = false;
                _renderer.enabled = false;
            }
        }

        private void Update()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (Input.GetKeyDown(KeyCode.F2))
            {
                ShowFloatingPanel = !ShowFloatingPanel;
            }
            if (Input.GetKeyDown(KeyCode.F3))
            {
                ShowShapes = !ShowShapes;
            }
            if (Input.GetKeyDown(KeyCode.F4))
            {
                ShowContacts = !ShowContacts;
                if (ShowContacts) ShowShapes = true;
            }
#endif
        }

        public void RenderFrame()
        {
            EnsureResources();
            if (!_showShapes && !_showContacts && !ShowFuseRange)
            {
                if (_renderer.enabled) _renderer.enabled = false;
                LastSegmentCount = 0;
                return;
            }

            if (_board == null || _board.Simulation == null)
            {
                _renderer.enabled = false;
                LastSegmentCount = 0;
                return;
            }

            GlassSimulation sim = _board.Simulation;
            GlassBoardMapping map = _board.Mapping;
            ComputeLineWidth();

            _lineObject.transform.position = Vector3.zero;
            _lineObject.transform.rotation = Quaternion.identity;
            _lineObject.transform.localScale = Vector3.one;

            _verts.Clear();
            _colors.Clear();
            _tris.Clear();
            _contactHandles.Clear();

            for (int i = 0; i < sim.RestingContactCount; i++)
            {
                RestingContact c = sim.GetRestingContact(i);
                if (c.SlotB < 0 || c.Fuses) continue;
                _contactHandles.Add((int)(c.Key >> 32));
                _contactHandles.Add((int)(c.Key & 0xffffffffL));
            }

            if (_showShapes)
            {
                DrawTableAndFailLine(sim, map);

                for (int i = 0; i < sim.BodyCount; i++)
                {
                    GlassBody b = sim.GetBodyAt(i);
                    if (b.Retired) continue;
                        DrawBody(sim, map, in b);
                }

                if (_showPairEllipses && sim.CollisionMode != GlassCollisionMode.Capsule)
                {
                    DrawNearPairEllipses(sim, map);
                }
            }

            if (ShowFuseRange)
            {
                for (int i = 0; i < sim.BodyCount; i++)
                {
                    GlassBody b = sim.GetBodyAt(i);
                    if (b.Retired || b.IsBomb) continue;
                    DrawFuseRangeBody(sim, map, in b);
                }
            }

            if (_showContacts)
            {
                DrawContacts(sim, map);
            }

            _mesh.Clear();
            if (_verts.Count > 0)
            {
                _mesh.SetVertices(_verts);
                _mesh.SetColors(_colors);
                _mesh.SetTriangles(_tris, 0);
            }
            _mesh.bounds = new Bounds(new Vector3(2.7f, 5.0f, 0f), new Vector3(60f, 60f, 40f));
            _renderer.enabled = true;
            LastSegmentCount = _tris.Count / 6;
        }

        private void ComputeLineWidth()
        {
            Camera cam = _board != null && _board.BoardCamera != null ? _board.BoardCamera : Camera.main;
            float pixels = Mathf.Max(0.5f, LineWidthPixels);
            if (cam != null && cam.orthographic)
            {
                float worldWidth = pixels * (cam.orthographicSize * 2f / Mathf.Max(1f, Screen.height));
                _halfWidthWorld = Mathf.Max(0.0005f, worldWidth * 0.5f);
            }
            else
            {
                _halfWidthWorld = Mathf.Max(0.002f, pixels * 0.004f);
            }
        }

        private void DrawTableAndFailLine(GlassSimulation sim, GlassBoardMapping map)
        {
            Color railColor = new Color(0.22f, 1f, 0.53f, 1f);
            Color inwardColor = new Color(0f, 0.85f, 0.9f, 1f);
            Vector3 p0 = ToV3(map.ToUnity(sim.Table.Corners[0]));
            Vector3 p1 = ToV3(map.ToUnity(sim.Table.Corners[1]));
            Vector3 p2 = ToV3(map.ToUnity(sim.Table.Corners[2]));
            Vector3 p3 = ToV3(map.ToUnity(sim.Table.Corners[3]));
            AddSegment(p0, p1, railColor);
            AddSegment(p1, p2, railColor);
            AddSegment(p2, p3, railColor);
            AddSegment(p3, p0, railColor);

            for (int e = 0; e < 4; e++)
            {
                GlassVec2 cA = sim.Table.EdgeStart[e];
                GlassVec2 cB = sim.Table.EdgeStart[e == 3 ? 0 : e + 1];
                GlassVec2 mid = new GlassVec2((cA.X + cB.X) * 0.5f, (cA.Y + cB.Y) * 0.5f);
                GlassVec2 inwardU = map.ToUnityDirection(sim.Table.InwardNormal[e]);
                Vector3 uMid = ToV3(map.ToUnity(mid));
                Vector3 dir = new Vector3(inwardU.X, inwardU.Y, 0f);
                dir = dir.sqrMagnitude > 1e-8f ? dir.normalized * 0.3f : Vector3.up * 0.3f;
                AddSegment(uMid, uMid + dir, inwardColor);
            }

            float leftX = Mathf.Min(p0.x, p3.x);
            float rightX = Mathf.Max(p1.x, p2.x);
            float floorY = _board.FloorWorldY;
            AddSegment(new Vector3(leftX - 0.2f, floorY, LineZ), new Vector3(rightX + 0.2f, floorY, LineZ), new Color(1f, 0.15f, 0.2f, 1f));
        }

        private void DrawBody(GlassSimulation sim, GlassBoardMapping map, in GlassBody b)
        {
            Color outlineColor = b.InFlight
                ? new Color(1f, 0.75f, 0.1f, 1f)
                : (_contactHandles.Contains(b.Handle) ? new Color(0.25f, 1f, 0.3f, 1f) : new Color(0.1f, 0.95f, 1f, 1f));

            bool capsule = sim.CollisionMode == GlassCollisionMode.Capsule;
            GlassVec2 centerPhys;
            float bottomYU = map.ToUnity(new GlassVec2(0f, sim.GetBottomEdgeY(in b))).Y;
            float halfLineWU;

            if (capsule)
            {
                sim.GetCapsuleGeometry(in b, out centerPhys, out GlassVec2 segHalf, out float r);
                DrawCapsulePhys(map, centerPhys, segHalf, r, outlineColor);
                halfLineWU = Mathf.Max(0.125f, (Mathf.Abs(segHalf.X) + r) * map.UnityPerPhysics);
            }
            else
            {
                // Single-cup collision outline: PairShape.Compute(b, b) gives the pair trigger ellipse (axes = center distance
                // when outlines touch); halving both semi-axes yields each cup's own footprint ellipse so two outlines
                // are externally tangent iff their center separation lies on the original pair ellipse.
                centerPhys = b.FootCenter;
                sim.GetPairScales(b.Tier, b.Tier, out float ws, out float hs);
                PairFootprint fp = PairShape.Compute(in b, in b, ws, hs);
                float bodySemiA = (fp.HalfLength + fp.Radius) * 0.5f;
                float bodySemiB = fp.Radius * 0.5f;
                DrawEllipsePhys(map, centerPhys, bodySemiA, bodySemiB, 32, outlineColor);
                halfLineWU = Mathf.Max(0.125f, bodySemiA * map.UnityPerPhysics);
            }

            Vector3 centerU = ToV3(map.ToUnity(centerPhys));
            Color crossColor = new Color(0.2f, 0.85f, 1f, 1f);
            const float arm = 0.06f;
            AddSegment(new Vector3(centerU.x - arm, centerU.y, LineZ), new Vector3(centerU.x + arm, centerU.y, LineZ), crossColor);
            AddSegment(new Vector3(centerU.x, centerU.y - arm, LineZ), new Vector3(centerU.x, centerU.y + arm, LineZ), crossColor);

            Color bottomColor = new Color(1f, 0.55f, 0.05f, 1f);
            AddSegment(new Vector3(centerU.x - halfLineWU, bottomYU, LineZ), new Vector3(centerU.x + halfLineWU, bottomYU, LineZ), bottomColor);
        }

        private void DrawFuseRangeBody(GlassSimulation sim, GlassBoardMapping map, in GlassBody b)
        {
            float fuseHalf = sim.EffectiveFuseGap * 0.5f;
            Color fuseColor = new Color(1f, 0.25f, 0.85f, 1f);
            if (sim.CollisionMode == GlassCollisionMode.Capsule)
            {
                sim.GetCapsuleGeometry(in b, out GlassVec2 center, out GlassVec2 segHalf, out float r);
                DrawCapsulePhys(map, center, segHalf, r + fuseHalf, fuseColor);
            }
            else
            {
                sim.GetPairScales(b.Tier, b.Tier, out float ws, out float hs);
                PairFootprint fp = PairShape.Compute(in b, in b, ws, hs);
                float fuseSemiA = (fp.HalfLength + fp.Radius) * 0.5f + fuseHalf;
                float fuseSemiB = fp.Radius * 0.5f + fuseHalf;
                DrawEllipsePhys(map, b.FootCenter, fuseSemiA, fuseSemiB, 32, fuseColor);
            }
        }

        private void DrawNearPairEllipses(GlassSimulation sim, GlassBoardMapping map)
        {
            int drawnPairs = 0;
            for (int i = 0; i < sim.BodyCount && drawnPairs < 64; i++)
            {
                GlassBody a = sim.GetBodyAt(i);
                if (a.Retired) continue;
                for (int j = i + 1; j < sim.BodyCount && drawnPairs < 64; j++)
                {
                    GlassBody b = sim.GetBodyAt(j);
                    if (b.Retired) continue;
                    if (sim.MeasurePairClearance(i, j, out _) >= 0.5f) continue;

                    sim.GetPairScales(a.Tier, b.Tier, out float ws, out float hs);
                    PairFootprint fp = PairShape.Compute(in a, in b, ws, hs);
                    Vector3 prev = ToV3(map.ToUnity(GlassBoardRules.EvaluateCollisionEllipsePoint(a.FootCenter, in fp, 0f)));
                    for (int s = 1; s <= 24; s++)
                    {
                        float theta = (s * Mathf.PI * 2f) / 24f;
                        Vector3 next = ToV3(map.ToUnity(GlassBoardRules.EvaluateCollisionEllipsePoint(a.FootCenter, in fp, theta)));
                        AddSegment(prev, next, new Color(1f, 0.85f, 0.1f, 0.85f));
                        prev = next;
                    }
                    drawnPairs++;
                }
            }
        }

        private void DrawContacts(GlassSimulation sim, GlassBoardMapping map)
        {
            for (int i = 0; i < sim.RestingContactCount; i++)
            {
                RestingContact c = sim.GetRestingContact(i);
                if (c.SlotB < 0) continue;

                int hA = (int)(c.Key >> 32);
                int hB = (int)(c.Key & 0xffffffffL);
                GlassBody ba, bb;
                if (!sim.TryGetBody(hA, out ba) || !sim.TryGetBody(hB, out bb)) continue;
                if (ba.Retired || bb.Retired) continue;

                GlassVec2 ca = sim.CollisionMode == GlassCollisionMode.Capsule ? sim.GetCapsuleCenter(in ba) : ba.FootCenter;
                GlassVec2 cb = sim.CollisionMode == GlassCollisionMode.Capsule ? sim.GetCapsuleCenter(in bb) : bb.FootCenter;
                Vector3 uA = ToV3(map.ToUnity(ca));
                Vector3 uB = ToV3(map.ToUnity(cb));

                if (c.Fuses)
                {
                    AddSegment(uA, uB, new Color(1f, 0.25f, 0.85f, 1f));
                    continue;
                }

                Color white = new Color(1f, 1f, 1f, 0.8f);
                AddSegment(uA, uB, white);
                Vector3 mid = new Vector3((uA.x + uB.x) * 0.5f, (uA.y + uB.y) * 0.5f, LineZ);
                GlassVec2 nGU = map.ToUnityDirection(c.Normal);
                Vector3 nVec = new Vector3(nGU.X, nGU.Y, 0f);
                Vector3 normDir = nVec.sqrMagnitude > 1e-8f ? nVec.normalized : Vector3.right;
                Vector3 tip = mid + normDir * 0.35f;
                AddSegment(mid, tip, new Color(0.6f, 1f, 1f, 1f));
                Vector3 side = new Vector3(-normDir.y, normDir.x, 0f);
                AddSegment(tip, tip - normDir * 0.09f + side * 0.05f, new Color(0.6f, 1f, 1f, 1f));
                AddSegment(tip, tip - normDir * 0.09f - side * 0.05f, new Color(0.6f, 1f, 1f, 1f));
            }
        }

        private void DrawEllipsePhys(GlassBoardMapping map, GlassVec2 center, float a, float b, int segments, Color color)
        {
            GlassVec2 prev = new GlassVec2(center.X + a, center.Y);
            Vector3 uPrev = ToV3(map.ToUnity(prev));
            for (int s = 1; s <= segments; s++)
            {
                float theta = (s * Mathf.PI * 2f) / segments;
                GlassVec2 cur = new GlassVec2(center.X + a * Mathf.Cos(theta), center.Y + b * Mathf.Sin(theta));
                Vector3 uCur = ToV3(map.ToUnity(cur));
                AddSegment(uPrev, uCur, color);
                uPrev = uCur;
            }
        }

        private void DrawCapsulePhys(GlassBoardMapping map, GlassVec2 center, GlassVec2 segHalf, float r, Color color)
        {
            GlassVec2 seg = segHalf;
            if (seg.Length < 1e-5f)
            {
                DrawEllipsePhys(map, center, Mathf.Max(0.001f, r), Mathf.Max(0.001f, r), 24, color);
                return;
            }

            GlassVec2 axis = seg.Normalize();
            GlassVec2 perp = new GlassVec2(-axis.Y, axis.X);
            GlassVec2 a = center - seg;
            GlassVec2 b = center + seg;

            Vector3 prev = ToV3(map.ToUnity(a + perp * r));
            Vector3 next = ToV3(map.ToUnity(b + perp * r));
            AddSegment(prev, next, color);
            prev = next;

            for (int i = 1; i <= 12; i++)
            {
                float phi = (Mathf.PI * 0.5f) - (i * Mathf.PI / 12f);
                GlassVec2 p = b + (axis * Mathf.Cos(phi) + perp * Mathf.Sin(phi)) * r;
                next = ToV3(map.ToUnity(p));
                AddSegment(prev, next, color);
                prev = next;
            }

            next = ToV3(map.ToUnity(a - perp * r));
            AddSegment(prev, next, color);
            prev = next;

            for (int i = 1; i <= 12; i++)
            {
                float phi = (-Mathf.PI * 0.5f) - (i * Mathf.PI / 12f);
                GlassVec2 p = a + (axis * Mathf.Cos(phi) + perp * Mathf.Sin(phi)) * r;
                next = ToV3(map.ToUnity(p));
                AddSegment(prev, next, color);
                prev = next;
            }
        }

        private void AddSegment(Vector3 a, Vector3 b, Color color)
        {
            float dx = b.x - a.x;
            float dy = b.y - a.y;
            float lenSq = dx * dx + dy * dy;
            if (lenSq < 1e-12f) return;

            float invLen = 1f / Mathf.Sqrt(lenSq);
            float px = -dy * invLen * _halfWidthWorld;
            float py = dx * invLen * _halfWidthWorld;

            int baseIndex = _verts.Count;
            _verts.Add(new Vector3(a.x + px, a.y + py, LineZ));
            _verts.Add(new Vector3(a.x - px, a.y - py, LineZ));
            _verts.Add(new Vector3(b.x - px, b.y - py, LineZ));
            _verts.Add(new Vector3(b.x + px, b.y + py, LineZ));
            for (int i = 0; i < 4; i++) _colors.Add(color);

            _tris.Add(baseIndex);
            _tris.Add(baseIndex + 1);
            _tris.Add(baseIndex + 2);
            _tris.Add(baseIndex);
            _tris.Add(baseIndex + 2);
            _tris.Add(baseIndex + 3);
        }

        private static Vector3 ToV3(GlassVec2 v) => new Vector3(v.X, v.Y, 0f);

        private void EnsureFloatingStyles()
        {
            if (_stylesInitialized) return;
            _stylesInitialized = true;
            _styleTitle = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold };
            _styleTitle.normal.textColor = Color.white;
            _styleSmall = new GUIStyle(GUI.skin.label) { fontSize = 11 };
            _styleSmall.normal.textColor = new Color(0.85f, 0.92f, 0.95f, 1f);
            _styleButton = new GUIStyle(GUI.skin.button) { fontSize = 12, fontStyle = FontStyle.Bold };
        }

        private static void SetPhysButtonTint(bool active, Color defaultColor)
        {
            GUI.backgroundColor = active ? new Color(0.25f, 0.85f, 0.45f, 1f) : defaultColor;
        }

        private void OnGUI()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (!ShowFloatingPanel) return;
            EnsureFloatingStyles();

            float scale = Mathf.Clamp(Screen.width / 540f, 0.8f, 4f);
            float logicalW = Screen.width / scale;
            Matrix4x4 prevMatrix = GUI.matrix;
            Color prevBg = GUI.backgroundColor;
            Color prevColor = GUI.color;
            // 下移避开顶部等级徽章与合成链区域，避免调试框挡住 HUD
            const float topShiftLogical = 190f;
            GUI.matrix = Matrix4x4.Translate(new Vector3(0f, topShiftLogical, 0f)) * Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            try
            {
                if (_panelCollapsed)
                {
                    const float cw = 152f, ch = 40f;
                    float cx = logicalW - cw - 12f;
                    GUI.backgroundColor = new Color(0.2f, 0.68f, 0.95f, 1f);
                    if (GUI.Button(new Rect(cx, 12f, cw, ch), "Physics Debug", _styleButton))
                    {
                        _panelCollapsed = false;
                    }
                    return;
                }

                const float w = 222f, h = 350f;
                float x = logicalW - w - 12f;
                float halfW = (w - 24f) * 0.5f;
                var boxRect = new Rect(x, 12f, w, h);

                GUI.color = new Color(0.05f, 0.07f, 0.1f, 0.88f);
                GUI.DrawTexture(boxRect, Texture2D.whiteTexture);
                GUI.color = prevColor;
                GUI.Box(boxRect, GUIContent.none);

                GUI.Label(new Rect(x + 10f, 16f, w - 70f, 22f), "Physics Debug (F2/F3/F4)", _styleTitle);

                GUI.backgroundColor = prevBg;
                if (GUI.Button(new Rect(x + w - 56f, 16f, 46f, 22f), "Hide", _styleSmall))
                {
                    _panelCollapsed = true;
                    return;
                }

                SetPhysButtonTint(ShowShapes, prevBg);
                if (GUI.Button(new Rect(x + 8f, 44f, w - 16f, 34f), "Shapes: " + (ShowShapes ? "ON" : "OFF"), _styleButton))
                {
                    ShowShapes = !ShowShapes;
                }

                SetPhysButtonTint(ShowContacts, prevBg);
                if (GUI.Button(new Rect(x + 8f, 84f, halfW, 32f), "Contacts " + (ShowContacts ? "ON" : "OFF"), _styleButton))
                {
                    ShowContacts = !ShowContacts;
                    if (ShowContacts) ShowShapes = true;
                }

                SetPhysButtonTint(ShowPairEllipses, prevBg);
                if (GUI.Button(new Rect(x + 16f + halfW, 84f, halfW, 32f), "Pair Ell " + (ShowPairEllipses ? "ON" : "OFF"), _styleButton))
                {
                    ShowPairEllipses = !ShowPairEllipses;
                    if (ShowPairEllipses) ShowShapes = true;
                }

                bool capsuleMode = _board != null && _board.Simulation != null &&
                    _board.Simulation.CollisionMode == GlassCollisionMode.Capsule;
                GUI.Label(new Rect(x + 8f, 122f, w - 16f, 20f), "Mode: " + (capsuleMode ? "Capsule" : "PairFootprint"), _styleSmall);

                SetPhysButtonTint(!capsuleMode, prevBg);
                if (GUI.Button(new Rect(x + 8f, 144f, halfW, 30f), "Ellipse", _styleButton))
                {
                    if (_board != null) _board.Settings.UseCapsuleCollision = false;
                }

                SetPhysButtonTint(capsuleMode, prevBg);
                if (GUI.Button(new Rect(x + 16f + halfW, 144f, halfW, 30f), "Capsule", _styleButton))
                {
                    if (_board != null) _board.Settings.UseCapsuleCollision = true;
                }

                SetPhysButtonTint(ShowFuseRange, prevBg);
                if (GUI.Button(new Rect(x + 8f, 180f, w - 16f, 28f), "FuseGap " + (ShowFuseRange ? "ON" : "OFF"), _styleButton))
                {
                    ShowFuseRange = !ShowFuseRange;
                }

                GUI.backgroundColor = prevBg;
                if (GUI.Button(new Rect(x + 8f, 212f, 32f, 24f), "<", _styleButton))
                {
                    _editTier = _editTier <= 1 ? 16 : _editTier - 1;
                }
                GUI.Label(new Rect(x + 44f, 212f, w - 88f, 24f), "Cup T" + _editTier, _styleButton);
                if (GUI.Button(new Rect(x + w - 40f, 212f, 32f, 24f), ">", _styleButton))
                {
                    _editTier = _editTier >= 16 ? 1 : _editTier + 1;
                }

                TierEllipseScale[] tierScales = _board != null ? _board.Settings.TierEllipseScales : null;
                bool hasTierScale = tierScales != null && _editTier >= 1 && _editTier <= tierScales.Length
                    && tierScales[_editTier - 1] != null;
                if (hasTierScale)
                {
                    TierEllipseScale ts = tierScales[_editTier - 1];
                    float wScale = Mathf.Clamp(ts.width, 0.3f, 2f);
                    float hScale = Mathf.Clamp(ts.height, 0.3f, 2f);

                    GUI.Label(new Rect(x + 8f, 240f, w - 16f, 18f), "T" + _editTier + " W: " + wScale.ToString("0.00"), _styleSmall);
                    float newW = GUI.HorizontalSlider(new Rect(x + 8f, 258f, w - 16f, 18f), wScale, 0.3f, 2f);
                    if (Mathf.Abs(newW - wScale) > 1e-5f) ts.width = Mathf.Clamp(newW, 0.3f, 2f);

                    GUI.Label(new Rect(x + 8f, 280f, w - 16f, 18f), "T" + _editTier + " H: " + hScale.ToString("0.00"), _styleSmall);
                    float newH = GUI.HorizontalSlider(new Rect(x + 8f, 298f, w - 16f, 18f), hScale, 0.3f, 2f);
                    if (Mathf.Abs(newH - hScale) > 1e-5f) ts.height = Mathf.Clamp(newH, 0.3f, 2f);
                }

                GUI.backgroundColor = prevBg;
                GUI.Label(new Rect(x + 8f, 320f, w - 16f, 18f), "Cyan=Body Magenta=Fuse", _styleSmall);
                GUI.Label(new Rect(x + 8f, 338f, w - 16f, 16f), "Green btn = ON  |  F3/F4", _styleSmall);
            }
            finally
            {
                GUI.backgroundColor = prevBg;
                GUI.color = prevColor;
                GUI.matrix = prevMatrix;
            }
#endif
        }

        private void OnDestroy()
        {
            if (_lineObject != null)
            {
                DestroySafe(_lineObject);
                _lineObject = null;
            }
            if (_mesh != null)
            {
                DestroySafe(_mesh);
                _mesh = null;
            }
            if (_material != null)
            {
                DestroySafe(_material);
                _material = null;
            }
        }

        private static void DestroySafe(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Object.Destroy(obj);
            else Object.DestroyImmediate(obj);
        }
    }
}
