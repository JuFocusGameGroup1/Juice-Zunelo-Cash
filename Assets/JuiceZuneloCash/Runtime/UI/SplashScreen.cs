using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace JuiceZuneloCash.Runtime.UI
{
    /// <summary>
    /// 启动画面 (Loading1 mockup, SplashScreen.prefab): logo over the beach background, a loading
    /// bar and the "I have read and acknowledged Privacy Policy and Terms of Use" row with its
    /// checkbox. Purely visual; it swallows clicks until it fades out.
    /// </summary>
    public sealed class SplashScreen : UiView
    {
        [SerializeField] private CanvasGroup _group;
        [SerializeField] private Image _fill;
        [SerializeField] private Button _checkbox;
        [SerializeField] private Image _checkMark;

        public static SplashScreen Show(SplashScreen prefab, Transform parent, float seconds, Action onDone)
        {
            SplashScreen splash = Instantiate(prefab, parent, false);
            splash.StartCoroutine(splash.Play(seconds, onDone));
            return splash;
        }

        protected override void Collect()
        {
            _group = GetComponent<CanvasGroup>();
            _fill = Find<Image>("Bar/Fill");
            _checkbox = Find<Button>("Consent/Checkbox");
            _checkMark = Find<Image>("Consent/CheckMark");
        }

        protected override void Awake()
        {
            base.Awake();
            if (_checkbox != null)
            {
                _checkbox.onClick.AddListener(ToggleConsent);
            }
        }

        /// <summary>Drives the bar from outside (loading scene); value is clamped to [0, 1].</summary>
        public void SetProgress(float normalized)
        {
            EnsureCollected();
            if (_fill != null)
            {
                _fill.fillAmount = Mathf.Clamp01(normalized);
            }
        }

        private void ToggleConsent()
        {
            _checkMark.enabled = !_checkMark.enabled;
        }

        private IEnumerator Play(float seconds, Action onDone)
        {
            // The first frame after start-up can be a long one; it does not count.
            yield return null;
            float elapsed = 0f;
            // Slow frames (shader warm-up, loading) may not eat the splash: each counts at most 0.1 s.
            while (elapsed < seconds)
            {
                elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
                _fill.fillAmount = Mathf.Clamp01(elapsed / seconds);
                yield return null;
            }

            float fade = 0f;
            while (fade < 0.25f)
            {
                fade += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                _group.alpha = 1f - Mathf.Clamp01(fade / 0.25f);
                yield return null;
            }

            Destroy(gameObject);
            onDone?.Invoke();
        }
    }
}
