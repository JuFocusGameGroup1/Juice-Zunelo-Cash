using System.Collections.Generic;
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
        private readonly List<MergeElement> _struck = new List<MergeElement>();

        private BoardController _board;
        private Rigidbody2D _body;
        private float _explosionRadius;
        private Vector2 _rangeSpriteSize = Vector2.one;
        private BombFuseTimer _fuse;
        private SpriteRenderer _rangeRenderer;
        private BoardVfxEffect _fuseGlow;
        private bool _exploded;

        public BoardVfxEffect FuseGlow => _fuseGlow;

        public Rigidbody2D Body => _body;

        public Vector2 Position => transform.position;

        public BombFuseTimer Fuse => _fuse;

        public SpriteRenderer RangeRenderer => _rangeRenderer;

        public void Setup(BoardController board, GameArt art, PhysicsMaterial2D physicsMaterial)
        {
            _board = board;
            _explosionRadius = board.Settings.BombExplosionRadius;
            _fuse = new BombFuseTimer(board.Settings.BombFuseSeconds, board.Settings.BombBoomLeadSeconds);
            _body = GetComponent<Rigidbody2D>();
            _body.gravityScale = 0f;
            _body.drag = 0f;
            _body.interpolation = RigidbodyInterpolation2D.Interpolate;
            _body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            _body.freezeRotation = true;
            _body.sharedMaterial = physicsMaterial;

            CircleCollider2D collider = GetComponent<CircleCollider2D>();
            collider.sharedMaterial = physicsMaterial;
            collider.radius = 0.5f;

            Sprite sprite = art != null ? art.ItemIcon(1) : null;
            var visual = new GameObject("Visual");
            visual.transform.SetParent(transform, false);
            SpriteRenderer renderer = visual.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;

            float bodyScale = board.Settings.BombRadius * 2f;
            transform.localScale = new Vector3(bodyScale, bodyScale, 1f);
            float sliceWidth = sprite != null ? GameArt.DesignSize(sprite).x / BoardSettings.PixelsPerUnit : 1f;
            visual.transform.localScale = new Vector3(1f / Mathf.Max(0.01f, sliceWidth), 1f / Mathf.Max(0.01f, sliceWidth), 1f);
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

        private void OnCollisionEnter2D(Collision2D collision)
        {
            if (_exploded || _board == null || !_board.Settings.BombStrikeClearOnTouch)
            {
                return;
            }

            MergeElement element = collision.collider.GetComponentInParent<MergeElement>();
            if (element != null && element.IsAlive && !_struck.Contains(element))
            {
                element.MarkMerging();
                _struck.Add(element);
            }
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

            for (int i = 0; i < _struck.Count; i++)
            {
                if (_struck[i] != null)
                {
                    _board.RemoveElement(_struck[i]);
                }
            }

            _struck.Clear();

            if (_fuse.Tick(deltaTime))
            {
                Explode();
                return;
            }

            UpdateRangeRingVisual(Time.time);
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

            if (_board != null)
            {
                _board.NotifyBombGone(this);
                _board.Explode(transform.position, _explosionRadius);
            }

            if (Application.isPlaying)
            {
                Destroy(gameObject);
            }
            else
            {
                DestroyImmediate(gameObject);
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
