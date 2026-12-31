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

    /// <summary>Board-driven fuse. Only the artwork moves during the throw, keeping the range
    /// and the blast centered on the same simulation position.</summary>
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(CircleCollider2D))]
    public sealed class BombBehaviour : MonoBehaviour
    {
        // Fractions of the bomb diameter. The icon includes the lit wick above the ball.
        internal const float ArtLift = 0.36f;
        private const float ImpactSeconds = 0.16f;
        private float _impactTime;
        private float _deformation;
        private BoardController _board;
        public int PhysicsHandle { get; set; }
        private Rigidbody2D _body;
        private float _explosionRadius;
        private float _rangeLead;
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

        public void Setup(BoardController board, GameArt art, BoardVfxEffect armedGlow = null)
        {
            _board = board;
            _explosionRadius = board.Settings.BombExplosionRadius;
            _fuse = new BombFuseTimer(board.Settings.BombFuseSeconds, board.Settings.BombBoomLeadSeconds);
            _rangeLead = Mathf.Clamp(board.Settings.BombRangeLeadSeconds, 0f, _fuse.FuseSeconds);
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
            renderer.sortingOrder = CupLayerManager.ComputeSortingOrder(transform.position.y);

            float bodyScale = board.Settings.BombRadius * 2f;
            transform.localScale = new Vector3(bodyScale, bodyScale, 1f);
            float sliceWidth = sprite != null ? GameArt.DesignSize(sprite).x / BoardSettings.PixelsPerUnit : 1f;
            float visualScale = 1f / Mathf.Max(0.01f, sliceWidth);
            visual.transform.localScale = new Vector3(visualScale, visualScale, 1f);
            visual.transform.localPosition = Vector3.up * ArtLift;
            _visualRenderer = renderer;
            _visualBaseScale = visual.transform.localScale;
            Sprite shadow = art != null ? art.Get(GameArt.CupShadow) : null;
            if (shadow != null)
            {
                var node = new GameObject("Shadow");
                node.transform.SetParent(transform, false);
                node.transform.localPosition = Vector3.down * 0.18f;
                node.transform.localScale = Vector3.one / Mathf.Max(0.01f, shadow.bounds.size.x);
                var ground = node.AddComponent<SpriteRenderer>();
                ground.sprite = shadow;
                ground.sortingOrder = CupLayerManager.MaxShadowSortingOrder;
            }

            if (board.Vfx != null)
            {
                _fuseGlow = board.Vfx.AttachFuseGlow(renderer, armedGlow);
            }

            var rangeObject = new GameObject("RangeRing");
            rangeObject.transform.SetParent(transform, false);
            rangeObject.transform.localPosition = Vector3.zero;
            _rangeRenderer = rangeObject.AddComponent<SpriteRenderer>();
            _rangeRenderer.sprite = art != null ? art.Get(GameArt.Explosion) : null;
            // 放在桌面层（阴影之上、杯子之下），避免虚线范围圈盖住炸弹与杯身
            _rangeRenderer.sortingOrder = CupLayerManager.MinCupSortingOrder - 1;
            Vector2 size = _rangeRenderer.sprite != null ? _rangeRenderer.sprite.bounds.size : Vector2.one;
            Vector2 radii = board.GetExplosionRadii(_explosionRadius);
            _rangeRenderer.transform.localScale = new Vector3(
                2f * radii.x / Mathf.Max(0.01f, size.x * bodyScale),
                2f * radii.y / Mathf.Max(0.01f, size.y * bodyScale), 1f);
            _rangeRenderer.enabled = false;
        }

        internal void SyncPosition(Vector2 position)
        {
            transform.position = position;
            _visualRenderer.sortingOrder = CupLayerManager.ComputeSortingOrder(position.y);
        }

        internal void PlayImpact(float deformation)
        {
            _impactTime = ImpactSeconds;
            _deformation = deformation;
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

            if (_board.Simulation != null && _board.Simulation.Frozen) return;
            if (_fuse.Tick(deltaTime))
            {
                Explode();
                return;
            }

            float remaining = _fuse.FuseSeconds - _fuse.Elapsed;
            if (remaining < _rangeLead)
            {
                float fade = Mathf.Min(0.25f, _rangeLead * 0.5f);
                float alpha = Mathf.SmoothStep(0f, 1f, (_rangeLead - remaining) / fade);
                _rangeRenderer.enabled = true;
                _rangeRenderer.color = new Color(1f, 1f, 1f, alpha);
            }

            // A small hop and tilt on release, followed by two subtle pulses before detonation.
            float throwPhase = Mathf.Clamp01(_fuse.Elapsed / 0.36f);
            float hop = Mathf.Sin(throwPhase * Mathf.PI);
            _impactTime = Mathf.Max(0f, _impactTime - deltaTime);
            float impact = _impactTime / ImpactSeconds;
            float squash = -Mathf.Sin(impact * 2f * Mathf.PI) * impact * _deformation;
            float windup = _fuse.InLeadWindow && _fuse.LeadSeconds > 0f
                ? 1f - remaining / _fuse.LeadSeconds : 0f;
            float pulse = windup * (0.06f + 0.07f * Mathf.Sin(windup * 14f * Mathf.PI));
            if (_visualRenderer != null)
            {
                float heat = windup * (0.5f + 0.5f * Mathf.Sin(windup * 24f * Mathf.PI));
                _visualRenderer.color = windup > 0f
                    ? Color.Lerp(Color.white, new Color(1f, 0.5f, 0.3f, 1f), Mathf.Clamp01(heat))
                    : Color.white;
            }

            Transform visual = _visualRenderer.transform;
            visual.localPosition = Vector3.up * (ArtLift + 0.07f * hop - 0.35f * squash);
            visual.localRotation = Quaternion.Euler(0f, 0f, -9f * hop + 20f * squash);
            visual.localScale = new Vector3(_visualBaseScale.x * (1f + pulse + squash),
                _visualBaseScale.y * (1f + pulse - squash), 1f);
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
