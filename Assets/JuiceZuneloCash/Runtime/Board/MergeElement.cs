using System;
using System.Collections.Generic;
using JuiceZuneloCash.Runtime.Art;
using UnityEngine;

namespace JuiceZuneloCash.Runtime.Board
{
    /// <summary>
    /// Capsule dimensions from the child Collider node, used only as visual layout baseline (collider disabled).
    /// </summary>
    public struct CupShape
    {
        /// <summary>Capsule size in local units.</summary>
        public Vector2 Size;

        public float Height => Size.y;
    }

    /// <summary>
    /// View of one juice cup driven by the GlassSimulation kernel: visuals (sprite/shadow/tier) and
    /// bottom-anchored Growth scale. Rigidbody2D and all Collider2D are disabled at runtime.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class MergeElement : MonoBehaviour
    {
        public int PhysicsHandle { get; set; }

        public int Tier { get; private set; }

        public bool IsMerging { get; private set; }

        public bool IsAlive => !IsMerging && gameObject.activeInHierarchy;

        /// <summary>Baseline capsule dimensions kept only for layout reference; collider stays disabled under GlassSim.</summary>
        public CupShape Shape { get; private set; }

        public Vector3 BaseScale => _baseScale;

        public float Top => _renderer != null ? _renderer.bounds.max.y : transform.position.y;

        public float Bottom => transform.position.y;

        /// <summary>Non-simulated Rigidbody2D retained on prefab; never driven by physics (exposed for disabled-state checks).</summary>
        public Rigidbody2D Body { get; private set; }

        /// <summary>Child capsule used for visual baseline fitting; always disabled at runtime.</summary>
        public CapsuleCollider2D Capsule => FindOrCreateCapsuleCollider();

        /// <summary>The cup's SpriteRenderer (on the child Visual). Sorting order is driven by CupLayerManager.</summary>
        public SpriteRenderer Renderer
        {
            get
            {
                if (_renderer == null) _renderer = FindVisualRenderer();
                return _renderer;
            }
        }

        /// <summary>Ground shadow SpriteRenderer (child Shadow). Sorting order is driven by CupLayerManager below all cups.</summary>
        public SpriteRenderer ShadowRenderer
        {
            get
            {
                if (_shadow == null)
                {
                    Transform child = transform.Find("Shadow");
                    if (child != null) _shadow = child.GetComponent<SpriteRenderer>();
                }
                return _shadow;
            }
        }

        /// <summary>Monotonic stamp set on launch and on merge upgrade; larger stamps count as the active/incoming cup.</summary>
        public int MoveOrder { get; private set; }

        private static int _nextMoveOrder;

        private SpriteRenderer _renderer;
        private SpriteRenderer _shadow;
        private Vector3 _baseScale = Vector3.one;
        private float _launchedAt = -1000f;
        private Vector2 _refSpriteSize;
        private Vector3 _refVisualLocalPosition;
        private Vector3 _refVisualLocalScale = Vector3.one;
        private float _refVisualBottomY;
        private Vector3 _refColliderLocalPosition;
        private Vector2 _refCapsuleSize;
        private Vector2 _refCapsuleOffset;
        private float _refColliderBottomY;
        private Vector3 _refShadowLocalPosition;
        private Vector3 _refShadowLocalScale = Vector3.one;

        public void Setup(BoardController board, int tier, GameArt art)
        {
            DisablePhysicsSimulation();
            _renderer = FindVisualRenderer();
            _shadow = FindOrCreateShadowRenderer();
            _baseScale = transform.localScale;
            CaptureBaselines(FindOrCreateCapsuleCollider());
            ApplyTier(tier, art);
        }

        public void DisablePhysicsSimulation()
        {
            Body = GetComponent<Rigidbody2D>();
            if (Body != null)
            {
                Body.velocity = Vector2.zero;
                Body.angularVelocity = 0f;
                Body.drag = 0f;
                Body.gravityScale = 0f;
                Body.simulated = false;
            }

            foreach (Collider2D c in GetComponentsInChildren<Collider2D>(true))
            {
                c.enabled = false;
            }
        }

        public void ApplyViewTransform(Vector2 worldPosition, float growth)
        {
            Vector3 current = transform.position;
            Vector3 targetPos = new Vector3(worldPosition.x, worldPosition.y, current.z);
            if (current != targetPos)
            {
                transform.position = targetPos;
            }

            // Let the departing pair read first, then reveal the result over the same ten physics ticks.
            float reveal = Mathf.SmoothStep(0f, 1f, growth);
            Vector3 targetScale = _baseScale * reveal;
            if (transform.localScale != targetScale)
            {
                transform.localScale = targetScale;
            }
        }

        /// <summary>
        /// Changes the tier in place (升级道具或合并升级), keeps Cup root as the bottom anchor so the new
        /// Visual sprite bottom stays on the baseline bottom line and grows upward; capsule bottom follows
        /// the same line and Shadow stays on the ground.
        /// </summary>
        public void ApplyTier(int tier, GameArt art)
        {
            Tier = tier;
            Rigidbody2D body = Body != null ? Body : GetComponent<Rigidbody2D>();
            if (body != null)
            {
                body.mass = BoardSettings.GetTierMass(tier);
            }

            Sprite sprite = art != null ? art.Cup(tier) : null;
            if (_renderer != null && sprite != null)
            {
                _renderer.sprite = sprite;
            }

            transform.localScale = _baseScale;

            CapsuleCollider2D capsule = FindOrCreateCapsuleCollider();
            SpriteRenderer shadow = FindOrCreateShadowRenderer();
            if (_refCapsuleSize == Vector2.zero)
            {
                CaptureBaselines(capsule);
            }

            DisablePhysicsSimulation();
            if (shadow != null)
            {
                Sprite shadowSprite = art != null ? art.Get(GameArt.CupShadow) : null;
                if (shadowSprite != null) shadow.sprite = shadowSprite;
                if (_renderer != null && _renderer.sharedMaterial != null)
                {
                    shadow.sharedMaterial = _renderer.sharedMaterial;
                }
            }

            ComputeSpriteScale(sprite, out float scaleX, out float scaleY);
            FitVisualToBottomAnchor(sprite);
            FitCapsuleToSprite(capsule, scaleX, scaleY);
            if (shadow != null)
            {
                Transform st = shadow.transform;
                st.localScale = new Vector3(_refShadowLocalScale.x * scaleX, _refShadowLocalScale.y * scaleY, _refShadowLocalScale.z);
                st.localPosition = new Vector3(
                    _refShadowLocalPosition.x * scaleX,
                    _refShadowLocalPosition.y,
                    _refShadowLocalPosition.z);
            }

            Shape = new CupShape { Size = capsule.size };
        }

        private void ComputeSpriteScale(Sprite sprite, out float scaleX, out float scaleY)
        {
            scaleX = 1f;
            scaleY = 1f;
            Vector2 currentSize = sprite != null ? GameArt.DesignSize(sprite) : Vector2.zero;
            if (_refSpriteSize.x > 0.01f && _refSpriteSize.y > 0.01f && currentSize.x > 0.01f && currentSize.y > 0.01f)
            {
                scaleX = currentSize.x / _refSpriteSize.x;
                scaleY = currentSize.y / _refSpriteSize.y;
            }
        }

        private void CaptureBaselines(CapsuleCollider2D capsule)
        {
            _refSpriteSize = _renderer != null && _renderer.sprite != null
                ? GameArt.DesignSize(_renderer.sprite)
                : Vector2.zero;

            if (_renderer != null)
            {
                _refVisualLocalPosition = _renderer.transform.localPosition;
                _refVisualLocalScale = _renderer.transform.localScale;
                float refPivotOffsetY = _renderer.sprite != null
                    ? (_renderer.sprite.pivot.y / _renderer.sprite.pixelsPerUnit) * _refVisualLocalScale.y
                    : 0f;
                _refVisualBottomY = _refVisualLocalPosition.y - refPivotOffsetY;
            }

            _refColliderLocalPosition = capsule.transform.localPosition;
            _refCapsuleSize = capsule.size;
            _refCapsuleOffset = capsule.offset;
            _refColliderBottomY = _refColliderLocalPosition.y + _refCapsuleOffset.y - _refCapsuleSize.y * 0.5f;

            SpriteRenderer shadow = _shadow != null ? _shadow : FindOrCreateShadowRenderer();
            if (shadow != null)
            {
                _refShadowLocalPosition = shadow.transform.localPosition;
                _refShadowLocalScale = shadow.transform.localScale;
            }
        }

        private void FitVisualToBottomAnchor(Sprite sprite)
        {
            if (_renderer == null)
            {
                return;
            }

            Transform visualTransform = _renderer.transform;
            visualTransform.localScale = _refVisualLocalScale;
            float pivotOffsetY = sprite != null && sprite.pixelsPerUnit > 0f
                ? (sprite.pivot.y / sprite.pixelsPerUnit) * _refVisualLocalScale.y
                : 0f;
            Vector3 pos = _refVisualLocalPosition;
            pos.y = _refVisualBottomY + pivotOffsetY;
            visualTransform.localPosition = pos;
        }

        private void FitCapsuleToSprite(CapsuleCollider2D capsule, float scaleX, float scaleY)
        {
            Transform colliderTransform = capsule.transform;
            colliderTransform.localScale = Vector3.one;
            capsule.offset = new Vector2(_refCapsuleOffset.x * scaleX, _refCapsuleOffset.y * scaleY);
            capsule.size = new Vector2(_refCapsuleSize.x * scaleX, _refCapsuleSize.y * scaleY);
            colliderTransform.localPosition = new Vector3(
                _refColliderLocalPosition.x * scaleX,
                _refColliderBottomY + capsule.size.y * 0.5f - capsule.offset.y,
                _refColliderLocalPosition.z);
        }

        private SpriteRenderer FindVisualRenderer()
        {
            Transform visual = transform.Find("Visual");
            if (visual != null)
            {
                SpriteRenderer sr = visual.GetComponent<SpriteRenderer>();
                if (sr != null) return sr;
            }

            SpriteRenderer shadow = _shadow != null ? _shadow : transform.Find("Shadow")?.GetComponent<SpriteRenderer>();
            foreach (SpriteRenderer candidate in GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (candidate != shadow) return candidate;
            }
            return null;
        }

        private SpriteRenderer FindOrCreateShadowRenderer()
        {
            if (_shadow != null) return _shadow;

            Transform child = transform.Find("Shadow");
            if (child != null)
            {
                _shadow = child.GetComponent<SpriteRenderer>();
                if (_shadow != null) return _shadow;
            }

            var shadowObject = new GameObject("Shadow");
            shadowObject.transform.SetParent(transform, false);
            shadowObject.transform.localPosition = new Vector3(0f, -0.2f, 0f);
            _shadow = shadowObject.AddComponent<SpriteRenderer>();
            return _shadow;
        }

        private CapsuleCollider2D FindOrCreateCapsuleCollider()
        {
            Transform child = transform.Find("Collider");
            CapsuleCollider2D capsule = child != null ? child.GetComponent<CapsuleCollider2D>() : null;
            if (capsule == null)
            {
                foreach (CapsuleCollider2D candidate in GetComponentsInChildren<CapsuleCollider2D>(true))
                {
                    if (candidate.transform != transform)
                    {
                        capsule = candidate;
                        break;
                    }
                }
            }

            if (capsule == null)
            {
                var colliderObject = new GameObject("Collider");
                colliderObject.transform.SetParent(transform, false);
                capsule = colliderObject.AddComponent<CapsuleCollider2D>();
                capsule.size = new Vector2(0.36f, 0.36f);
            }

            return capsule;
        }

        public void MarkLaunched()
        {
            _launchedAt = Time.time;
            MoveOrder = ++_nextMoveOrder;
        }

        public bool WasLaunchedWithin(float seconds)
        {
            return Time.time - _launchedAt < seconds;
        }

        public void MarkMerging()
        {
            IsMerging = true;
        }

    }
}
