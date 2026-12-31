using System;
using JuiceZuneloCash.Core.Items;
using JuiceZuneloCash.Runtime.Art;
using JuiceZuneloCash.Runtime.Board;
using UnityEngine;
using UnityEngine.UI;

namespace JuiceZuneloCash.Runtime.UI
{
    /// <summary>
    /// "This one?" + Yes at the cup the player tapped while an item waits for a target (教程2:
    /// frm_tips with its tail pointing at the cup, btn_yes underneath; TargetBubble.prefab). Tapping
    /// another cup moves it; Yes runs the item on the cup. Bubble background does not swallow rays so
    /// tapping outside Yes reaches the board (select another cup or close targeting on blank area).
    /// </summary>
    public sealed class TargetBubble : UiView
    {
        private const float Width = 159f;
        private const float Height = 125f;

        /// <summary>Tip of the speech bubble's tail, in frame space.</summary>
        private const float TailX = 54.5f;

        [SerializeField] private Button _yes;

        private MergeElement _target;
        private ItemType _item;
        private Action<MergeElement, ItemType> _onYes;
        private Func<MergeElement, Vector2> _cupTopProvider;
        private Vector2 _lastCupTop;

        public bool IsOpen => gameObject.activeSelf;

        public MergeElement Target => _target;

        protected override void Collect()
        {
            _yes = Find<Button>("Yes");
        }

        protected override void Awake()
        {
            base.Awake();
            ApplyRaycastSetup();
            if (_yes != null)
            {
                _yes.onClick.RemoveAllListeners();
                _yes.onClick.AddListener(Confirm);
            }
        }

        public void Bind(Action<MergeElement, ItemType> onYes, Func<MergeElement, Vector2> cupTopProvider = null)
        {
            _onYes = onYes;
            _cupTopProvider = cupTopProvider;
        }

        private void ApplyRaycastSetup()
        {
            Image rootImage = GetComponent<Image>();
            if (rootImage != null) rootImage.raycastTarget = false;

            foreach (Text text in GetComponentsInChildren<Text>(true))
            {
                text.raycastTarget = false;
            }

            if (_yes != null)
            {
                if (_yes.targetGraphic != null) _yes.targetGraphic.raycastTarget = true;
                else
                {
                    Image yesImage = _yes.GetComponent<Image>();
                    if (yesImage != null) yesImage.raycastTarget = true;
                }
            }
        }

        /// <param name="cupTop">Top-centre of the cup in design coordinates; the tail points there.</param>
        public void Show(MergeElement element, ItemType item, Vector2 cupTop)
        {
            EnsureCollected();
            ApplyRaycastSetup();
            _target = element;
            _item = item;
            _lastCupTop = cupTop;
            ApplyPosition(cupTop);
            gameObject.SetActive(true);
        }

        public void Hide()
        {
            _target = null;
            gameObject.SetActive(false);
        }

        private void LateUpdate()
        {
            if (_target == null || !_target.IsAlive)
            {
                Hide();
                return;
            }

            Vector2 top = _cupTopProvider != null ? _cupTopProvider(_target) : _lastCupTop;
            _lastCupTop = top;
            ApplyPosition(top);
        }

        private void ApplyPosition(Vector2 cupTop)
        {
            RectTransform rect = (RectTransform)transform;
            float x = Mathf.Clamp(cupTop.x - TailX, 6f, GameArt.DesignWidth - Width - 6f);
            float y = Mathf.Max(6f, cupTop.y - Height - 2f);
            rect.anchoredPosition = new Vector2(x, -y);
        }

        private void Confirm()
        {
            MergeElement element = _target;
            ItemType item = _item;
            Hide();
            // 目标已失效也要回调，由上层做收尾（取消瞄准），避免卡在道具蒙层里。
            _onYes?.Invoke(element, item);
        }
    }
}
