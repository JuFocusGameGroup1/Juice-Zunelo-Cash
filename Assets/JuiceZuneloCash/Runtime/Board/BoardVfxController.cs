using System.Collections.Generic;
using UnityEngine;

namespace JuiceZuneloCash.Runtime.Board
{
    [DefaultExecutionOrder(110)] // Follow the wick after the board syncs sprite transforms.
    public sealed class BoardVfxController : MonoBehaviour
    {
        // The lit star is near the top-right of ic_Props_02. Use sprite space so it follows tilt and squash.
        private static Vector3 FusePosition(SpriteRenderer target)
        {
            if (target.sprite == null) return target.transform.position;
            Bounds bounds = target.sprite.bounds;
            return target.transform.TransformPoint(bounds.center +
                new Vector3(bounds.size.x * 0.30f, bounds.size.y * 0.36f, -0.02f));
        }

        private const float FuseWorldScale = 0.69f;
        private const string MergeBurstAssetPath = "Assets/JuiceZuneloCash/ABResources/Board/VFX/MergeBurst.prefab";

        [SerializeField] private BoardVfxEffect _hammerHitPrefab;
        [SerializeField] private BoardVfxEffect _bombDustPrefab;
        [SerializeField] private BoardVfxEffect _bombSplashPrefab;
        [SerializeField] private BoardVfxEffect _fuseGlowPrefab;
        [SerializeField] private BoardVfxEffect _mergeBurstPrefab;

        private readonly Dictionary<BoardVfxEffect, Stack<BoardVfxEffect>> _pool =
            new Dictionary<BoardVfxEffect, Stack<BoardVfxEffect>>();
        private readonly Dictionary<BoardVfxEffect, BoardVfxEffect> _sources =
            new Dictionary<BoardVfxEffect, BoardVfxEffect>();
        private readonly Dictionary<BoardVfxEffect, SpriteRenderer> _followTargets =
            new Dictionary<BoardVfxEffect, SpriteRenderer>();
        private readonly List<BoardVfxEffect> _active = new List<BoardVfxEffect>();

        public BoardVfxEffect HammerHitPrefab => _hammerHitPrefab;

        public BoardVfxEffect BombDustPrefab => _bombDustPrefab;

        public BoardVfxEffect BombSplashPrefab => _bombSplashPrefab;

        public BoardVfxEffect FuseGlowPrefab => _fuseGlowPrefab;

        public BoardVfxEffect MergeBurstPrefab => _mergeBurstPrefab;

        public int ActiveEffectCount => _active.Count;

        public int PooledEffectCount
        {
            get
            {
                int count = 0;
                foreach (Stack<BoardVfxEffect> effects in _pool.Values)
                {
                    count += effects.Count;
                }

                return count;
            }
        }

        public void Configure(BoardVfxEffect hammerHit, BoardVfxEffect bombDust, BoardVfxEffect fuseGlow)
        {
            Configure(hammerHit, bombDust, fuseGlow, _mergeBurstPrefab);
        }

        public void Configure(BoardVfxEffect hammerHit, BoardVfxEffect bombDust, BoardVfxEffect fuseGlow,
            BoardVfxEffect mergeBurst, BoardVfxEffect bombSplash = null)
        {
            _hammerHitPrefab = hammerHit;
            _bombDustPrefab = bombDust;
            _fuseGlowPrefab = fuseGlow;
            _mergeBurstPrefab = mergeBurst;
            if (bombSplash != null) _bombSplashPrefab = bombSplash;
        }

        public BoardVfxEffect PlayHammerHit(Vector2 position, int tier)
        {
            return Play(_hammerHitPrefab, position, Color.white, 0.28f);
        }

        public BoardVfxEffect PlayBombSplash(Vector2 position, int tier, float cupWidth)
        {
            float scale = Mathf.Clamp(cupWidth * 0.52f, 0.34f, 0.49f);
            Color tint = MergeVfxPalette.Get(tier);
            return Play(_bombSplashPrefab != null ? _bombSplashPrefab : _hammerHitPrefab, position, tint, scale);
        }

        public BoardVfxEffect PlayBombDust(Vector2 position, float radius)
        {
            return Play(_bombDustPrefab, position, Color.white, Mathf.Max(0.1f, radius) * 0.75f);
        }

        public BoardVfxEffect PlayMergeBurst(Vector2 position, int sourceTier, float scale)
        {
            if (_mergeBurstPrefab == null)
            {
#if UNITY_EDITOR
                _mergeBurstPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<BoardVfxEffect>(MergeBurstAssetPath);
#endif
            }
            if (_mergeBurstPrefab == null)
            {
                return null;
            }

            return Play(_mergeBurstPrefab, position, MergeVfxPalette.Get(sourceTier), scale);
        }

        public BoardVfxEffect AttachFuseGlow(SpriteRenderer parent, BoardVfxEffect armedGlow = null)
        {
            if (parent == null || _fuseGlowPrefab == null)
            {
                return null;
            }

            // Transfer the live particles on release so no flame lingers on the next cup.
            if (armedGlow != null && _followTargets.ContainsKey(armedGlow))
            {
                _followTargets[armedGlow] = parent;
                armedGlow.transform.position = FusePosition(parent);
                return armedGlow;
            }

            BoardVfxEffect effect = Take(_fuseGlowPrefab);
            Vector3 position = FusePosition(parent);
            _followTargets[effect] = parent;
            effect.Play(position, Color.white, FuseWorldScale, sustained: true);
            return effect;
        }

        public void Stop(BoardVfxEffect effect)
        {
            if (effect != null && _active.Contains(effect))
            {
                bool wasWick = _followTargets.Remove(effect);
                effect.Stop(clear: wasWick);
            }
        }

        public void StopMissingTargets()
        {
            foreach (KeyValuePair<BoardVfxEffect, SpriteRenderer> pair in _followTargets)
            {
                if (pair.Key != null && (pair.Value == null || !pair.Value.gameObject.activeInHierarchy))
                {
                    pair.Key.Stop();
                }
            }
        }

        private BoardVfxEffect Play(BoardVfxEffect prefab, Vector2 position, Color tint, float scale)
        {
            if (prefab == null)
            {
                return null;
            }

            BoardVfxEffect effect = Take(prefab);
            effect.Play(position, tint, scale);
            return effect;
        }

        private BoardVfxEffect Take(BoardVfxEffect prefab)
        {
            if (!_pool.TryGetValue(prefab, out Stack<BoardVfxEffect> effects))
            {
                effects = new Stack<BoardVfxEffect>();
                _pool.Add(prefab, effects);
            }

            BoardVfxEffect effect = null;
            while (effect == null && effects.Count > 0)
            {
                effect = effects.Pop();
            }

            if (effect == null)
            {
                effect = Instantiate(prefab, transform);
                _sources.Add(effect, prefab);
            }

            _active.Add(effect);
            return effect;
        }

        private void LateUpdate()
        {
            Tick();
        }

        public void Tick()
        {
            StopMissingTargets();
            foreach (KeyValuePair<BoardVfxEffect, SpriteRenderer> pair in _followTargets)
            {
                if (pair.Key != null && pair.Value != null)
                {
                    pair.Key.transform.position = FusePosition(pair.Value);
                }
            }

            for (int i = _active.Count - 1; i >= 0; i--)
            {
                if (_active[i] == null || Time.time >= _active[i].ReleaseAt)
                {
                    ReleaseAt(i);
                }
            }
        }

        private void ReleaseAt(int index)
        {
            BoardVfxEffect effect = _active[index];
            _active.RemoveAt(index);
            _followTargets.Remove(effect);
            if (effect == null)
            {
                return;
            }
            effect.Recycle();
            effect.transform.SetParent(transform, false);
            effect.transform.localPosition = Vector3.zero;
            effect.transform.localScale = Vector3.one;
            _pool[_sources[effect]].Push(effect);
        }

        private void OnDestroy()
        {
            _active.Clear();
            _pool.Clear();
            _sources.Clear();
            _followTargets.Clear();
        }
    }
}
