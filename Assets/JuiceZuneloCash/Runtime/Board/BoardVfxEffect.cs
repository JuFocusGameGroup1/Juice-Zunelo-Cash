using UnityEngine;

namespace JuiceZuneloCash.Runtime.Board
{
    public sealed class BoardVfxEffect : MonoBehaviour
    {
        [SerializeField] private ParticleSystem[] _systems;
        [SerializeField] private float _duration = 1f;
        [SerializeField] private float _maximumLifetime = 0.5f;

        private float _releaseAt;

        public bool IsPlaying { get; private set; }

        public int SystemCount => _systems != null ? _systems.Length : 0;

        public float ReleaseAt => _releaseAt;

        public void Configure(ParticleSystem[] systems, float duration, float maximumLifetime)
        {
            _systems = systems;
            _duration = duration;
            _maximumLifetime = maximumLifetime;
        }

        public void Play(Vector3 position, Color tint, float scale)
        {
            transform.SetPositionAndRotation(position, Quaternion.identity);
            transform.localScale = Vector3.one * scale;
            Play(tint);
        }

        private void Play(Color tint)
        {
            gameObject.SetActive(true);
            IsPlaying = true;
            _releaseAt = Time.time + _duration;
            for (int i = 0; i < _systems.Length; i++)
            {
                ParticleSystem system = _systems[i];
                system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                ParticleSystem.MainModule main = system.main;
                Color start = main.startColor.color;
                main.startColor = new Color(start.r * tint.r, start.g * tint.g, start.b * tint.b, start.a * tint.a);
                system.Play(false);
            }
        }

        public void Stop()
        {
            if (!IsPlaying)
            {
                return;
            }

            IsPlaying = false;
            for (int i = 0; i < _systems.Length; i++)
            {
                _systems[i].Stop(true, ParticleSystemStopBehavior.StopEmitting);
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
