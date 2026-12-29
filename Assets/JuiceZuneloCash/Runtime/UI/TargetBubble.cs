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
    /// another cup moves it; Yes runs the item on the cup.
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

        public bool IsOpen => gameObject.activeSelf;

        protected override void Collect()
        {
            _yes = Find<Button>("Yes");
        }

        protected override void Awake()
        {
            base.Awake();
            if (_yes != null)
            {
                _yes.onClick.RemoveAllListeners();
                _yes.onClick.AddListener(Confirm);
            }
        }

        public void Bind(Action<MergeElement, ItemType> onYes)
        {
            _onYes = onYes;
        }

        /// <param name="cupTop">Top-centre of the cup in design coordinates; the tail points there.</param>
        public void Show(MergeElement element, ItemType item, Vector2 cupTop)
        {
            _target = element;
            _item = item;
            RectTransform rect = (RectTransform)transform;
            float x = Mathf.Clamp(cupTop.x - TailX, 6f, GameArt.DesignWidth - Width - 6f);
            float y = Mathf.Max(6f, cupTop.y - Height - 2f);
            rect.anchoredPosition = new Vector2(x, -y);
            gameObject.SetActive(true);
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }

        private void Confirm()
        {
            MergeElement element = _target;
            ItemType item = _item;
            Hide();
            if (element != null)
            {
                _onYes?.Invoke(element, item);
            }
        }
    }
}
