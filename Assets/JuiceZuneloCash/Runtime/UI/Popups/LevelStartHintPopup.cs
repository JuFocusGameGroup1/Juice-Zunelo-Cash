using System.Collections;
using JuiceZuneloCash.Core.Withdraw;
using UnityEngine;
using UnityEngine.UI;

namespace JuiceZuneloCash.Runtime.UI
{
    /// <summary>
    /// 关卡开始提示 (LevelStartHintPopup.prefab)：文案与动画对齐 Casual LevelStartNode。
    /// 上方蓝色条显示当前钱包余额，下方显示目标数值 + "left to withdraw all instantly"（或达成时的
    /// "You can now withdraw cash."）。横条 0.4s OutCubic 左入、停留 2s（可实时刷新文案）、0.25s InCubic 右出，
    /// 背景遮罩 0.12s 淡入、0.25s 淡出；点击横幅或遮罩均不关闭。
    /// </summary>
    public sealed class LevelStartHintPopup : PopupView
    {
        public const float EnterSeconds = 0.4f;
        public const float ExitSeconds = 0.25f;
        public const float BackdropEnterSeconds = 0.12f;

        [SerializeField] private Text _amount;
        [SerializeField] private Text _target;
        [SerializeField] private Text _hint;
        [SerializeField] private Text _readyHint;
        [SerializeField, Min(0.1f)] private float _displaySeconds = 2f;

        private RectTransform _money;
        private RectTransform _frame;
        private Image _dim;
        private Vector2 _moneyOrigin;
        private Vector2 _frameOrigin;
        private float _dimAlpha = 0.62f;
        private bool _originsCaptured;
        private CanvasGroup _group;
        private Coroutine _motion;
        private bool _autoExitDone;

        protected override void Collect()
        {
            _amount = Find<Text>("Frame/Amount");
            _target = Find<Text>("Frame/Target");
            _hint = Find<Text>("Frame/Hint");
            _readyHint = Find<Text>("Frame/ReadyHint");
            _money = FindOptional<RectTransform>("Money");
            _frame = transform.Find("Frame") as RectTransform;
            _dim = GetComponent<Image>();
            if (!_originsCaptured)
            {
                if (_money != null) _moneyOrigin = _money.anchoredPosition;
                if (_frame != null) _frameOrigin = _frame.anchoredPosition;
                if (_dim != null) _dimAlpha = _dim.color.a;
                _originsCaptured = true;
            }
        }

        /// <summary>balance 为当前钱包余额；target 为剩余目标行（Level N / N minutes / $金额）。</summary>
        public void Bind(string balance, string target, bool ready)
        {
            EnsureCollected();
            if (_amount != null) _amount.text = balance ?? string.Empty;
            if (_target != null)
            {
                _target.text = target ?? string.Empty;
                _target.gameObject.SetActive(!ready);
            }

            if (_hint != null) _hint.gameObject.SetActive(!ready);
            if (_readyHint != null)
            {
                _readyHint.text = WithdrawCopy.LevelComplete;
                _readyHint.gameObject.SetActive(ready);
            }
        }

        protected override void PlayOpen()
        {
            if (!Application.isPlaying) return;
            StopMotion();
            Group().alpha = 1f;
            Group().blocksRaycasts = true;
            _motion = StartCoroutine(EnterAndHold());
        }

        protected override void PlayClose()
        {
            StopMotion();
            if (!Application.isPlaying || _autoExitDone)
            {
                if (_autoExitDone) Destroy(gameObject);
                else DestroyImmediate(gameObject);
            }
            else if (gameObject.activeInHierarchy)
            {
                Group().blocksRaycasts = false;
                _motion = StartCoroutine(Exit());
            }
            else
            {
                Destroy(gameObject);
            }
        }

        private IEnumerator EnterAndHold()
        {
            float width = SlideWidth();
            SetSlideOffset(-width);
            SetBackdropAlpha(0f);

            float start = Time.unscaledTime;
            float elapsed = 0f;
            while (elapsed < EnterSeconds)
            {
                elapsed = Time.unscaledTime - start;
                float t = Mathf.Clamp01(elapsed / EnterSeconds);
                float eased = 1f - (1f - t) * (1f - t) * (1f - t);
                SetSlideOffset(Mathf.LerpUnclamped(-width, 0f, eased));
                SetBackdropAlpha(Mathf.LerpUnclamped(0f, _dimAlpha, Mathf.Clamp01(elapsed / BackdropEnterSeconds)));
                yield return null;
            }

            SetSlideOffset(0f);
            SetBackdropAlpha(_dimAlpha);

            float holdEnd = Time.unscaledTime + _displaySeconds;
            while (Time.unscaledTime < holdEnd)
            {
                yield return null;
            }

            // 先在栈内完成右滑退场再 Close 出栈，避免队列里的下一个弹窗叠在未退完的横幅上
            Group().blocksRaycasts = false;
            yield return ExitSlide();
            _autoExitDone = true;
            Close();
        }

        private IEnumerator Exit()
        {
            yield return ExitSlide();
            Destroy(gameObject);
        }

        private IEnumerator ExitSlide()
        {
            float width = SlideWidth();
            float startOffset = _frame != null ? _frame.anchoredPosition.x - _frameOrigin.x : 0f;
            float startAlpha = _dim != null ? _dim.color.a : _dimAlpha;

            float start = Time.unscaledTime;
            float elapsed = 0f;
            while (elapsed < ExitSeconds)
            {
                elapsed = Time.unscaledTime - start;
                float t = Mathf.Clamp01(elapsed / ExitSeconds);
                float eased = t * t * t;
                SetSlideOffset(Mathf.LerpUnclamped(startOffset, width, eased));
                SetBackdropAlpha(Mathf.LerpUnclamped(startAlpha, 0f, t));
                yield return null;
            }

            SetSlideOffset(width);
            SetBackdropAlpha(0f);
        }

        private void StopMotion()
        {
            if (_motion != null)
            {
                StopCoroutine(_motion);
                _motion = null;
            }
        }

        private float SlideWidth()
        {
            float w = (transform as RectTransform)?.rect.width ?? 0f;
            return w > 1f ? w : 540f;
        }

        private void SetSlideOffset(float dx)
        {
            if (_money != null) _money.anchoredPosition = _moneyOrigin + new Vector2(dx, 0f);
            if (_frame != null) _frame.anchoredPosition = _frameOrigin + new Vector2(dx, 0f);
        }

        private void SetBackdropAlpha(float alpha)
        {
            if (_dim == null) return;
            Color c = _dim.color;
            c.a = alpha;
            _dim.color = c;
        }

        private CanvasGroup Group()
        {
            if (_group == null)
            {
                _group = GetComponent<CanvasGroup>();
                if (_group == null) _group = gameObject.AddComponent<CanvasGroup>();
            }

            return _group;
        }

        private void OnDestroy()
        {
            StopMotion();
        }
    }
}
