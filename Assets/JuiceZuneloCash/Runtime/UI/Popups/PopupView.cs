using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace JuiceZuneloCash.Runtime.UI
{
    /// <summary>
    /// Root of a popup prefab (FailPopup, SettingsPopup, …): a dim full-design backdrop that
    /// swallows clicks plus the frame. PopupManager instantiates it on its own node. Closing takes
    /// the popup off the manager's stack at once (<see cref="Closed"/> fires, the board may resume)
    /// and only then lets it shrink away before the object is destroyed. A button bound with
    /// <see cref="BindClose"/> closes the popup first and runs its action afterwards, so an action
    /// may open the next popup safely; one bound with <see cref="Bind"/> leaves the popup open.
    /// </summary>
    public abstract class PopupView : UiView
    {
        /// <summary>How long the default open and close animations take.</summary>
        public const float OpenSeconds = 0.15f;

        public const float CloseSeconds = 0.1f;

        /// <summary>实际关闭动画时长，默认与 CloseSeconds 一致；子类可覆写调整。</summary>
        protected virtual float CloseDurationSeconds => CloseSeconds;

        private const float OpenScale = 0.85f;
        private const float CloseScale = 0.9f;

        [SerializeField]
        [Tooltip("Tapping the dim area around the frame closes the popup.")]
        private bool _closeOnBackdrop = true;

        private CanvasGroup _group;
        private RectTransform _frame;
        private Vector3 _frameScale = Vector3.one;
        private Coroutine _animation;
        private float _readyAt;

        /// <summary>True while the popup is on its manager's stack.</summary>
        public bool IsOpen { get; private set; }

        /// <summary>False until the open animation has played, so a quick second tap cannot press a button twice.</summary>
        public bool AcceptsInput => IsOpen && Time.unscaledTime >= _readyAt;

        public bool CloseOnBackdrop => _closeOnBackdrop;

        public PopupManager Manager { get; private set; }

        public event Action Closed;

        // ---- Binding -----------------------------------------------------------------------

        /// <summary>Runs <paramref name="action"/> after closing the popup.</summary>
        protected void BindClose(Button button, Action action)
        {
            Hook(button, action, true);
        }

        /// <summary>Runs <paramref name="action"/> and leaves the popup open — a toggle, or a link that pushes the next popup on top.</summary>
        protected void Bind(Button button, Action action)
        {
            Hook(button, action, false);
        }

        /// <summary>Runs <paramref name="action"/> first (e.g. dequeueing and granting a reward), then closes the popup.</summary>
        protected void BindActionThenClose(Button button, Action action)
        {
            if (button == null)
            {
                return;
            }

            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() =>
            {
                if (!AcceptsInput)
                {
                    return;
                }

                action?.Invoke();
                Close();
            });
        }

        private void Hook(Button button, Action action, bool close)
        {
            if (button == null)
            {
                return;
            }

            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() =>
            {
                if (!AcceptsInput)
                {
                    return;
                }

                if (close)
                {
                    Close();
                }

                action?.Invoke();
            });
        }

        // ---- Lifecycle ---------------------------------------------------------------------

        public void Close()
        {
            if (!IsOpen)
            {
                return;
            }

            IsOpen = false;
            Closed?.Invoke();
            PopupManager manager = Manager;
            Manager = null;
            manager?.Forget(this);
            PlayClose();
        }

        internal void Show(PopupManager manager)
        {
            EnsureCollected();
            Manager = manager;
            IsOpen = true;
            if (_closeOnBackdrop)
            {
                BindBackdrop();
            }

            PlayOpen();
        }

        /// <summary>Back on top after the popup above closed.</summary>
        internal void Reshow()
        {
            gameObject.SetActive(true);
            PlayOpen();
        }

        /// <summary>Another popup opened on top; it brings this one back when it closes.</summary>
        internal void Hide()
        {
            gameObject.SetActive(false);
        }

        /// <summary>
        /// The backdrop Image already swallows clicks; a Button on the same node makes them close
        /// the popup. One the prefab brings is reused.
        /// </summary>
        private void BindBackdrop()
        {
            Button backdrop = GetComponent<Button>();
            if (backdrop == null)
            {
                backdrop = gameObject.AddComponent<Button>();
                backdrop.transition = Selectable.Transition.None;
                backdrop.targetGraphic = null;
            }

            backdrop.onClick.RemoveAllListeners();
            backdrop.onClick.AddListener(() =>
            {
                if (AcceptsInput)
                {
                    Close();
                }
            });
        }

        // ---- Animation ---------------------------------------------------------------------

        /// <summary>The frame grows into place while the popup fades in. Override where a prefab brings its own.</summary>
        protected virtual void PlayOpen()
        {
            _readyAt = Time.unscaledTime + OpenSeconds;
            if (Application.isPlaying && gameObject.activeInHierarchy)
            {
                Restart(GrowIn());
            }
        }

        /// <summary>The frame shrinks a little while the popup fades out, then the object goes.</summary>
        protected virtual void PlayClose()
        {
            if (!Application.isPlaying)
            {
                DestroyImmediate(gameObject);
            }
            else if (gameObject.activeInHierarchy)
            {
                Restart(ShrinkAway());
            }
            else
            {
                // Hidden under another popup: there is nothing on screen to fade.
                Destroy(gameObject);
            }
        }

        private void Restart(IEnumerator routine)
        {
            if (_animation != null)
            {
                StopCoroutine(_animation);
            }

            _animation = StartCoroutine(routine);
        }

        private IEnumerator GrowIn()
        {
            CanvasGroup group = Group();
            RectTransform frame = Frame();
            Vector3 small = _frameScale * OpenScale;
            float start = Time.unscaledTime;
            float progress;
            do
            {
                progress = Mathf.Clamp01((Time.unscaledTime - start) / OpenSeconds);
                group.alpha = progress;
                if (frame != null)
                {
                    frame.localScale = Vector3.LerpUnclamped(small, _frameScale, EaseOutBack(progress));
                }

                yield return null;
            }
            while (progress < 1f);

            group.alpha = 1f;
            if (frame != null)
            {
                frame.localScale = _frameScale;
            }
        }

        private IEnumerator ShrinkAway()
        {
            CanvasGroup group = Group();
            RectTransform frame = Frame();
            float alpha = group.alpha;
            Vector3 scale = frame != null ? frame.localScale : Vector3.one;
            float start = Time.unscaledTime;
            float progress;
            do
            {
                progress = Mathf.Clamp01((Time.unscaledTime - start) / CloseDurationSeconds);
                group.alpha = Mathf.LerpUnclamped(alpha, 0f, progress);
                if (frame != null)
                {
                    frame.localScale = Vector3.LerpUnclamped(scale, _frameScale * CloseScale, progress);
                }

                yield return null;
            }
            while (progress < 1f);

            Destroy(gameObject);
        }

        /// <summary>Overshoots the end slightly, so the frame lands instead of stopping.</summary>
        private static float EaseOutBack(float progress)
        {
            float back = progress - 1f;
            return 1f + 2.70158f * back * back * back + 1.70158f * back * back;
        }

        private CanvasGroup Group()
        {
            if (_group == null)
            {
                _group = GetComponent<CanvasGroup>();
                if (_group == null)
                {
                    _group = gameObject.AddComponent<CanvasGroup>();
                }
            }

            return _group;
        }

        /// <summary>The node that scales; its prefab size is remembered before the first animation. Null when the prefab has none.</summary>
        private RectTransform Frame()
        {
            if (_frame == null)
            {
                _frame = transform.Find("Frame") as RectTransform;
                _frameScale = _frame != null ? _frame.localScale : Vector3.one;
            }

            return _frame;
        }

        protected override void Collect()
        {
        }
    }
}
