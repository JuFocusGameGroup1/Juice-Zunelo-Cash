using UnityEngine;

namespace JuiceZuneloCash.Runtime.Board
{
    public sealed class BoardVfxEffect : MonoBehaviour
    {
        [SerializeField] private ParticleSystem[] _systems;
        [SerializeField] private float _duration = 1f;
        [SerializeField] private float _maximumLifetime = 0.5f;
        [SerializeField] private Color[] _baseStartColors;
        [SerializeField] private bool[] _tintMask;

        private float _releaseAt;

        public bool IsPlaying { get; private set; }

        public int SystemCount => _systems != null ? _systems.Length : 0;

        public float ReleaseAt => _releaseAt;

        public void Configure(ParticleSystem[] systems, float duration, float maximumLifetime)
        {
            Configure(systems, duration, maximumLifetime, null);
        }

        public void Configure(ParticleSystem[] systems, float duration, float maximumLifetime, bool[] tintMask)
        {
            _systems = systems;
            _duration = duration;
            _maximumLifetime = maximumLifetime;

            int count = systems != null ? systems.Length : 0;
            _baseStartColors = new Color[count];
            _tintMask = new bool[count];
            for (int i = 0; i < count; i++)
            {
                _baseStartColors[i] = systems[i] != null ? systems[i].main.startColor.color : Color.white;
                _tintMask[i] = tintMask == null || i >= tintMask.Length || tintMask[i];
            }
        }

        public void Play(Vector3 position, Color tint, float scale, bool sustained = false)
        {
            transform.SetPositionAndRotation(position, Quaternion.identity);
            transform.localScale = Vector3.one * scale;

            gameObject.SetActive(true);
            IsPlaying = true;
            _releaseAt = sustained ? float.PositiveInfinity : Time.time + _duration;
            for (int i = 0; i < _systems.Length; i++)
            {
                ParticleSystem system = _systems[i];
                if (system == null) continue;
                system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                ParticleSystem.MainModule main = system.main;
                Color baseColor = _baseStartColors != null && i < _baseStartColors.Length
                    ? _baseStartColors[i]
                    : main.startColor.color;
                bool applyTint = _tintMask == null || i >= _tintMask.Length || _tintMask[i];
                Color effectiveTint = applyTint ? tint : Color.white;
                main.startColor = new Color(
                    baseColor.r * effectiveTint.r,
                    baseColor.g * effectiveTint.g,
                    baseColor.b * effectiveTint.b,
                    baseColor.a * effectiveTint.a);
                system.Play(false);
            }
        }

        public void Stop(bool clear = false)
        {
            if (!IsPlaying)
            {
                return;
            }

            IsPlaying = false;
            for (int i = 0; i < _systems.Length; i++)
            {
                _systems[i].Stop(true, clear ? ParticleSystemStopBehavior.StopEmittingAndClear
                    : ParticleSystemStopBehavior.StopEmitting);
            }

            _releaseAt = Time.time + _maximumLifetime;
        }

        public void Recycle()
        {
            for (int i = 0; i < _systems.Length; i++)
            {
                _systems[i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }

            IsPlaying = false;
            gameObject.SetActive(false);
        }
    }
}
