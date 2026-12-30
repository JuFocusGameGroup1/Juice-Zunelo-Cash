using System.Collections.Generic;
using UnityEngine;

namespace JuiceZuneloCash.Runtime.Board
{
    public sealed class BoardVfxController : MonoBehaviour
    {
        private static readonly Vector3 FuseWorldOffset = new Vector3(0f, 0.23f, -0.02f);
        private const float FuseWorldScale = 0.7f;
        private const string MergeBurstAssetPath = "Assets/JuiceZuneloCash/ABResources/Board/VFX/MergeBurst.prefab";

        [SerializeField] private BoardVfxEffect _hammerHitPrefab;
        [SerializeField] private BoardVfxEffect _bombDustPrefab;
        [SerializeField] private BoardVfxEffect _fuseGlowPrefab;
        [SerializeField] private BoardVfxEffect _mergeBurstPrefab;

        private readonly Dictionary<BoardVfxEffect, Stack<BoardVfxEffect>> _pool =
            new Dictionary<BoardVfxEffect, Stack<BoardVfxEffect>>();
        private readonly Dictionary<BoardVfxEffect, BoardVfxEffect> _sources =
            new Dictionary<BoardVfxEffect, BoardVfxEffect>();
        private readonly Dictionary<BoardVfxEffect, Transform> _followTargets =
            new Dictionary<BoardVfxEffect, Transform>();
        private readonly List<BoardVfxEffect> _active = new List<BoardVfxEffect>();

        public BoardVfxEffect HammerHitPrefab => _hammerHitPrefab;

        public BoardVfxEffect BombDustPrefab => _bombDustPrefab;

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
            BoardVfxEffect mergeBurst)
        {
            _hammerHitPrefab = hammerHit;
            _bombDustPrefab = bombDust;
            _fuseGlowPrefab = fuseGlow;
            _mergeBurstPrefab = mergeBurst;
        }

        public BoardVfxEffect PlayHammerHit(Vector2 position, int tier)
        {
            return Play(_hammerHitPrefab, position, Color.white, 0.28f);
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

        public BoardVfxEffect AttachFuseGlow(Transform parent)
        {
            if (parent == null || _fuseGlowPrefab == null)
            {
                return null;
            }

            BoardVfxEffect effect = Take(_fuseGlowPrefab);
            Vector3 position = parent.position + FuseWorldOffset;
            _followTargets[effect] = parent;
            effect.Play(position, Color.white, FuseWorldScale);
            return effect;
        }

        public void Stop(BoardVfxEffect effect)
        {
            if (effect != null && _active.Contains(effect))
            {
                _followTargets.Remove(effect);
                effect.Stop();
            }
        }

        public void StopMissingTargets()
        {
            foreach (KeyValuePair<BoardVfxEffect, Transform> pair in _followTargets)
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
            foreach (KeyValuePair<BoardVfxEffect, Transform> pair in _followTargets)
            {
                if (pair.Key != null && pair.Value != null)
                {
                    pair.Key.transform.position = pair.Value.position + FuseWorldOffset;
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
