using JuiceZuneloCash.Runtime.Art;
using UnityEngine;

namespace JuiceZuneloCash.Runtime.Board
{
    public sealed class BombFuseTimer
    {
        public float FuseSeconds { get; }

        public float LeadSeconds { get; }

        public float Elapsed { get; private set; }

        public bool InLeadWindow => Elapsed >= Mathf.Max(0f, FuseSeconds - LeadSeconds);

        public bool Finished => Elapsed >= FuseSeconds;

        public BombFuseTimer(float fuseSeconds, float leadSeconds)
        {
            FuseSeconds = Mathf.Max(0f, fuseSeconds);
            LeadSeconds = Mathf.Clamp(leadSeconds, 0f, Mathf.Max(0f, fuseSeconds));
        }

        public bool Tick(float deltaTime)
        {
            if (deltaTime > 0f)
            {
                Elapsed += deltaTime;
            }

            return Finished;
        }
    }

    /// <summary>
    /// Bomb launched from the shooter with a fixed fuse starting immediately on launch (no collision
    /// needed). The elliptical blast-range ring stays visible (solid white tint) for the whole fuse,
    /// then it explodes: inner-ellipse cups are cleared and outer-ellipse cups are pushed radially.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(CircleCollider2D))]
    public sealed class BombBehaviour : MonoBehaviour
    {
        private BoardController _board;
        public int PhysicsHandle { get; set; }
        private Rigidbody2D _body;
        private float _explosionRadius;
        private Vector2 _rangeSpriteSize = Vector2.one;
        private BombFuseTimer _fuse;
        private SpriteRenderer _rangeRenderer;
        private BoardVfxEffect _fuseGlow;
        private SpriteRenderer _visualRenderer;
        private Vector3 _visualBaseScale = Vector3.one;
        private bool _exploded;

        public BoardVfxEffect FuseGlow => _fuseGlow;

        public Rigidbody2D Body => _body;

        public Vector2 Position => transform.position;

        public bool IsExploded => _exploded;

        public BombFuseTimer Fuse => _fuse;

        public SpriteRenderer RangeRenderer => _rangeRenderer;

        public void Setup(BoardController board, GameArt art)
        {
            _board = board;
            _explosionRadius = board.Settings.BombExplosionRadius;
            _fuse = new BombFuseTimer(board.Settings.BombFuseSeconds, board.Settings.BombBoomLeadSeconds);
            _body = GetComponent<Rigidbody2D>();
            if (_body != null)
            {
                _body.gravityScale = 0f;
                _body.drag = 0f;
                _body.velocity = Vector2.zero;
                _body.simulated = false;
            }

            CircleCollider2D collider = GetComponent<CircleCollider2D>();
            if (collider != null)
            {
                collider.radius = 0.5f;
                collider.enabled = false;
            }

            Sprite sprite = art != null ? art.ItemIcon(1) : null;
            var visual = new GameObject("Visual");
            visual.transform.SetParent(transform, false);
            SpriteRenderer renderer = visual.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;

            float bodyScale = board.Settings.BombRadius * 2f;
            transform.localScale = new Vector3(bodyScale, bodyScale, 1f);
            float sliceWidth = sprite != null ? GameArt.DesignSize(sprite).x / BoardSettings.PixelsPerUnit : 1f;
            float visualScale = 1f / Mathf.Max(0.01f, sliceWidth);
            visual.transform.localScale = new Vector3(visualScale, visualScale, 1f);
            _visualRenderer = renderer;
            _visualBaseScale = visual.transform.localScale;
            if (board.Vfx != null)
            {
                _fuseGlow = board.Vfx.AttachFuseGlow(visual.transform);
            }

            var rangeObject = new GameObject("RangeRing");
            rangeObject.transform.SetParent(transform, false);
            rangeObject.transform.localPosition = Vector3.zero;
            _rangeRenderer = rangeObject.AddComponent<SpriteRenderer>();
            _rangeRenderer.sprite = art != null ? art.Get(GameArt.Explosion) : null;
            _rangeRenderer.sortingOrder = CupLayerManager.ExplosionSortingOrder;
            _rangeSpriteSize = _rangeRenderer.sprite != null ? _rangeRenderer.sprite.bounds.size : new Vector2(1.7f, 1.7f);
            _rangeRenderer.enabled = true;
            UpdateRangeRingVisual(0f);
        }

        private void Update()
        {
            TickFuse(Time.deltaTime);
        }

        public void TickFuse(float deltaTime)
        {
            if (_exploded)
            {
                return;
            }

            if (_board == null)
            {
                Explode();
                return;
            }

            if (_fuse.Tick(deltaTime))
            {
                Explode();
                return;
            }

            UpdateRangeRingVisual(Time.time);
            UpdateFuseLeadVisual();
        }

        /// <summary>引信最后 LeadSeconds（默认 0.5s）预警窗口：炸弹膨胀抖动并橙红闪，给玩家即将爆炸的提示。</summary>
        private void UpdateFuseLeadVisual()
        {
            if (_visualRenderer == null || _fuse == null)
            {
                return;
            }

            if (_fuse.InLeadWindow && !_fuse.Finished)
            {
                float leadSpan = Mathf.Max(0.01f, _fuse.LeadSeconds);
                float remain = Mathf.Clamp01((_fuse.FuseSeconds - _fuse.Elapsed) / leadSpan);
                float grow = (1f - remain) * 0.14f;
                float jitter = Mathf.Sin(Time.time * 32f) * 0.06f;
                float scale = 1f + grow + jitter;
                Transform visualNode = _visualRenderer.transform;
                visualNode.localScale = _visualBaseScale * scale;
                float flash = 0.5f + 0.5f * Mathf.Sin(Time.time * 24f);
                _visualRenderer.color = Color.Lerp(new Color(1f, 0.55f, 0.4f, 1f), Color.white, flash);
            }
            else
            {
                _visualRenderer.transform.localScale = _visualBaseScale;
                _visualRenderer.color = Color.white;
            }
        }

        private void UpdateRangeRingVisual(float time)
        {
            if (_rangeRenderer == null || _fuse == null)
            {
                return;
            }

            // 范围圈从发射到爆炸全程显示，保持原图颜色、不透明、不闪红
            _rangeRenderer.enabled = true;
            _rangeRenderer.color = Color.white;

            if (_board != null)
            {
                _explosionRadius = _board.Settings.BombExplosionRadius;
            }

            Vector3 parentScale = transform.localScale;
            Vector2 radii = _board != null
                ? _board.GetExplosionRadii(_explosionRadius)
                : new Vector2(_explosionRadius, _explosionRadius);
            float sx = (radii.x * 2f) / Mathf.Max(0.01f, _rangeSpriteSize.x * parentScale.x);
            float sy = (radii.y * 2f) / Mathf.Max(0.01f, _rangeSpriteSize.y * parentScale.y);
            _rangeRenderer.transform.localScale = new Vector3(sx, sy, 1f);
        }

        public void Explode()
        {
            if (_exploded)
            {
                return;
            }

            _exploded = true;
            StopFuseGlow();
            if (_rangeRenderer != null)
            {
                _rangeRenderer.enabled = false;
            }

            Vector2 blastPosition = _board != null ? _board.GetSimUnityPosition(PhysicsHandle, transform.position) : transform.position;
            if (_board != null)
            {
                _board.NotifyBombGone(this);
                _board.RemoveBombFromSimulation(PhysicsHandle);
                _board.Explode(blastPosition, _explosionRadius);
            }

            if (this != null && gameObject != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(gameObject);
                }
                else
                {
                    DestroyImmediate(gameObject);
                }
            }
        }

        private void StopFuseGlow()
        {
            if (_fuseGlow != null && _board != null && _board.Vfx != null)
            {
                _board.Vfx.Stop(_fuseGlow);
            }

            _fuseGlow = null;
        }

        private void OnDisable()
        {
            StopFuseGlow();
            if (_board != null && _board.Vfx != null)
            {
                _board.Vfx.StopMissingTargets();
            }
        }

        private void OnDestroy()
        {
            StopFuseGlow();
            if (_board != null)
            {
                if (_board.Vfx != null)
                {
                    _board.Vfx.StopMissingTargets();
                }

                _board.NotifyBombGone(this);
            }
        }
    }
}
