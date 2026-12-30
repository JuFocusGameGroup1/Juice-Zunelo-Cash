using System;
using JuiceZuneloCash.Core.Items;
using JuiceZuneloCash.Core.Withdraw;
using JuiceZuneloCash.Runtime.Board;
using JuiceZuneloCash.Runtime.Services;
using UnityEngine;
using UnityEngine.UI;

namespace JuiceZuneloCash.Runtime.UI
{
    /// <summary>
    /// QA shortcuts (fast-forward merges, time, cash, the review countdown) on DebugPanel.prefab:
    /// a DEBUG toggle on the HUD and a panel of buttons, wired by index in <see cref="Bind"/>. The
    /// toggle is only shown in the editor and development builds.
    /// </summary>
    public sealed class DebugPanel : UiView
    {
        private const float MergeOneButtonY = 50f;
        private const float PhysicsShapesButtonY = 104f;
        private const float PhysicsContactsButtonY = 158f;
        private const float PhysicsButtonsExtraOffsetY = 112f;
        private const float ButtonsGroupOffsetY = 58f;
        private const float ExpandedPanelHeight = 595f;
        private static readonly Color PhysButtonOnColor = new Color(0.2f, 0.62f, 0.32f, 1f);

        [SerializeField] private Button _toggle;
        [SerializeField] private RectTransform _panel;
        [SerializeField] private Button[] _buttons;
        [SerializeField] private Button _mergeOneButton;

        private GameUI _ui;
        private Text _adFailLabel;
        private bool _mergeOneLayoutApplied;
        private Button _physShapesButton;
        private Button _physContactsButton;
        private Text _physShapesLabel;
        private Text _physContactsLabel;
        private bool _physicsButtonsLayoutApplied;
        private Color _physButtonOffColor = Color.white;
        private float _physLabelRefreshTimer;

        public bool IsOpen => _panel != null && _panel.gameObject.activeSelf;

        protected override void Collect()
        {
            _toggle = Find<Button>("DebugToggle");
            _panel = Find<RectTransform>("Panel");
            _buttons = FindAll<Button>("Panel/Buttons");
            _mergeOneButton = Find<Button>("Panel/MergeOneButton");
        }

        /// <summary>Wires the buttons to the controller; safe to call again after a session restart.</summary>
        public void Bind(GameUI ui)
        {
            EnsureCollected();
            EnsureMergeOneButton();
            EnsurePhysicsDebugButtons();
            _ui = ui;
#if !UNITY_EDITOR && !DEVELOPMENT_BUILD
            _toggle.gameObject.SetActive(false);
#endif
            _toggle.onClick.RemoveAllListeners();
            _toggle.onClick.AddListener(Toggle);
            if (_buttons.Length > 0 && _buttons[0] != null)
            {
                _adFailLabel = _buttons[0].GetComponentInChildren<Text>(true);
            }

            Bind(0, ToggleAdFail);
            Bind(1, AddMerges);
            Bind(2, () => { _ui.Session.Wallet.Credit(500); _ui.Toast("+$500"); });
            Bind(3, () => { _ui.Session.AddPlaySeconds(600); _ui.Toast("+10 min"); });
            Bind(4, AdvanceDays);
            Bind(5, () => { foreach (ItemType type in ItemTypes.All) _ui.Session.Inventory.Add(type, 5); });
            Bind(6, CompleteReview);
            Bind(7, ConfirmResetSave);
            Bind(8, Close);

            if (_mergeOneButton != null)
            {
                _mergeOneButton.onClick.RemoveAllListeners();
                _mergeOneButton.onClick.AddListener(AddOneMerge);
            }

            if (_physShapesButton != null)
            {
                _physShapesButton.onClick.RemoveAllListeners();
                _physShapesButton.onClick.AddListener(TogglePhysicsShapes);
            }
            if (_physContactsButton != null)
            {
                _physContactsButton.onClick.RemoveAllListeners();
                _physContactsButton.onClick.AddListener(TogglePhysicsContacts);
            }
            RefreshPhysicsDebugButtons();
        }

        private void EnsurePhysicsDebugButtons()
        {
            if (_panel == null)
            {
                return;
            }

            EnsureMergeOneButton();

            GameObject template = _mergeOneButton != null
                ? _mergeOneButton.gameObject
                : (_buttons != null && _buttons.Length > 1 && _buttons[1] != null ? _buttons[1].gameObject : null);
            if (template == null)
            {
                return;
            }

            if (_physShapesButton == null)
            {
                Transform existing = _panel.Find("PhysicsShapesButton");
                _physShapesButton = existing != null
                    ? existing.GetComponent<Button>()
                    : Instantiate(template, _panel, false).GetComponent<Button>();
                _physShapesButton.gameObject.name = "PhysicsShapesButton";
            }

            if (_physContactsButton == null)
            {
                Transform existing = _panel.Find("PhysicsContactsButton");
                _physContactsButton = existing != null
                    ? existing.GetComponent<Button>()
                    : Instantiate(template, _panel, false).GetComponent<Button>();
                _physContactsButton.gameObject.name = "PhysicsContactsButton";
            }

            _physShapesLabel = _physShapesButton.GetComponentInChildren<Text>(true);
            _physContactsLabel = _physContactsButton.GetComponentInChildren<Text>(true);

            LayoutPhysButton(_physShapesButton, PhysicsShapesButtonY);
            LayoutPhysButton(_physContactsButton, PhysicsContactsButtonY);

            if (!_physicsButtonsLayoutApplied)
            {
                _physicsButtonsLayoutApplied = true;
                if (_buttons != null && _buttons.Length > 1 && _buttons[1] != null)
                {
                    Image srcImage = _buttons[1].GetComponent<Image>();
                    if (srcImage != null) _physButtonOffColor = srcImage.color;
                }
                else if (_mergeOneButton != null)
                {
                    Image srcImage = _mergeOneButton.GetComponent<Image>();
                    if (srcImage != null) _physButtonOffColor = new Color(srcImage.color.r, srcImage.color.g, srcImage.color.b, srcImage.color.a);
                }

                Transform buttonsGroup = _panel.Find("Buttons");
                if (buttonsGroup is RectTransform groupRect)
                {
                    groupRect.anchoredPosition = new Vector2(
                        groupRect.anchoredPosition.x,
                        groupRect.anchoredPosition.y - PhysicsButtonsExtraOffsetY);
                }

                Vector2 panelSize = _panel.sizeDelta;
                _panel.sizeDelta = new Vector2(panelSize.x, panelSize.y + PhysicsButtonsExtraOffsetY);
            }
        }

        private static void LayoutPhysButton(Button button, float yOffset)
        {
            if (button == null) return;
            RectTransform rect = button.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = new Vector2(312f, 46f);
            rect.anchoredPosition = new Vector2(24f, -yOffset);
        }

        private void TogglePhysicsShapes()
        {
            BoardController board = _ui != null && _ui.Boot != null ? _ui.Boot.Board : null;
            if (board != null)
            {
                board.PhysicsDebug.ShowShapes = !board.PhysicsDebug.ShowShapes;
            }
            RefreshPhysicsDebugButtons();
        }

        private void TogglePhysicsContacts()
        {
            BoardController board = _ui != null && _ui.Boot != null ? _ui.Boot.Board : null;
            if (board != null)
            {
                GlassPhysicsDebugDrawer dbg = board.PhysicsDebug;
                dbg.ShowContacts = !dbg.ShowContacts;
                if (dbg.ShowContacts && !dbg.ShowShapes) dbg.ShowShapes = true;
            }
            RefreshPhysicsDebugButtons();
        }

        private void RefreshPhysicsDebugButtons()
        {
            BoardController board = _ui != null && _ui.Boot != null ? _ui.Boot.Board : null;
            GlassPhysicsDebugDrawer dbg = board != null ? board.GetComponent<GlassPhysicsDebugDrawer>() : null;
            bool shapesOn = dbg != null && dbg.ShowShapes;
            bool contactsOn = dbg != null && dbg.ShowContacts;

            SetPhysButtonState(_physShapesButton, _physShapesLabel, "Phys Shapes", shapesOn);
            SetPhysButtonState(_physContactsButton, _physContactsLabel, "Phys Contacts", contactsOn);
        }

        private void SetPhysButtonState(Button button, Text label, string title, bool on)
        {
            if (label != null) label.text = title + ": " + (on ? "ON" : "OFF");
            if (button != null)
            {
                Image image = button.GetComponent<Image>();
                if (image != null) image.color = on ? PhysButtonOnColor : _physButtonOffColor;
            }
        }

        private void Update()
        {
            if (!IsOpen || _physShapesButton == null) return;
            _physLabelRefreshTimer -= Time.unscaledDeltaTime;
            if (_physLabelRefreshTimer <= 0f)
            {
                _physLabelRefreshTimer = 0.2f;
                RefreshPhysicsDebugButtons();
            }
        }

        /// <summary>
        /// 老版本预制体里没有独立的 +1 按钮时，克隆 +100 按钮补到 Panel 顶部，不依赖修改磁盘上的 prefab。
        /// 放在 Panel/Buttons 之外，保持原有按钮索引不变。
        /// </summary>
        private void EnsureMergeOneButton()
        {
            if (_panel == null)
            {
                return;
            }

            Transform buttonsGroup = _panel.Find("Buttons");
            if (_mergeOneButton == null && _buttons != null && _buttons.Length > 1 && _buttons[1] != null)
            {
                GameObject clone = Instantiate(_buttons[1].gameObject, _panel, false);
                clone.name = "MergeOneButton";
                _mergeOneButton = clone.GetComponent<Button>();
                Text label = clone.GetComponentInChildren<Text>(true);
                if (label != null)
                {
                    label.text = "+1 merge";
                }
            }

            if (_mergeOneLayoutApplied)
            {
                return;
            }

            _mergeOneLayoutApplied = true;
            Vector2 panelSize = _panel.sizeDelta;
            if (panelSize.y < ExpandedPanelHeight)
            {
                _panel.sizeDelta = new Vector2(panelSize.x, ExpandedPanelHeight);
            }

            if (buttonsGroup is RectTransform groupRect && groupRect.anchoredPosition.y > -ButtonsGroupOffsetY + 0.01f)
            {
                groupRect.anchoredPosition = new Vector2(groupRect.anchoredPosition.x, groupRect.anchoredPosition.y - ButtonsGroupOffsetY);
            }

            if (_mergeOneButton != null)
            {
                RectTransform rect = _mergeOneButton.GetComponent<RectTransform>();
                rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
                rect.pivot = new Vector2(0f, 1f);
                rect.sizeDelta = new Vector2(312f, 46f);
                rect.anchoredPosition = new Vector2(24f, -MergeOneButtonY);
                Image image = _mergeOneButton.GetComponent<Image>();
                if (image != null)
                {
                    image.color = new Color(0.2f, 0.48f, 0.34f, 1f);
                }

                _mergeOneButton.transform.SetAsFirstSibling();
            }
        }

        private void Bind(int index, Action onClick)
        {
            if (index >= _buttons.Length || _buttons[index] == null)
            {
                Debug.LogWarning("[Juice Zunelo Cash] DebugPanel prefab has no button " + index + ".");
                return;
            }

            _buttons[index].onClick.RemoveAllListeners();
            _buttons[index].onClick.AddListener(() => onClick());
        }

        public void Toggle()
        {
            if (IsOpen)
            {
                Close();
            }
            else if (!_ui.IsModalOpen)
            {
                _ui.OnDebugOpened();
                _panel.gameObject.SetActive(true);
            }
        }

        public void Close()
        {
            if (!IsOpen)
            {
                return;
            }

            _panel.gameObject.SetActive(false);
            _ui.OnDebugClosed();
        }

        private void ToggleAdFail()
        {
            MockAdService ads = _ui.Boot.Ads;
            ads.RewardedFailChance = ads.RewardedFailChance > 0f ? 0f : 1f;
            if (_adFailLabel != null)
            {
                _adFailLabel.text = "Ad fail chance: " + (ads.RewardedFailChance > 0f ? "100%" : "0%");
            }
        }

        private void AddOneMerge()
        {
            if (_ui == null)
            {
                return;
            }

            _ui.Session.OnMerge(5);
            _ui.Toast("+1 merge (Lv " + _ui.Session.Levels.Level + ")");
        }

        private void AddMerges()
        {
            Close();
            for (int i = 0; i < 100; i++)
            {
                _ui.Session.OnMerge(5);
            }

            _ui.Toast("+100 merges");
        }

        private void AdvanceDays()
        {
            _ui.Boot.Clock.Advance(TimeSpan.FromDays(8));
            _ui.Session.Tick();
            _ui.Toast("+8 days");
        }

        private void CompleteReview()
        {
            WithdrawController withdraw = _ui.Session.Withdraw;
            ReviewEntry active = null;
            for (int i = 0; i < withdraw.History.Count; i++)
            {
                if (withdraw.History[i].Status == ReviewStatus.Extracting)
                {
                    active = withdraw.History[i];
                }
            }

            if (active == null || !_ui.Session.CompleteReview(active.Id))
            {
                _ui.Toast("No review in progress.");
                return;
            }

            Close();
        }

        private void ConfirmResetSave()
        {
            Close();
            _ui.ConfirmResetSave();
        }
    }
}
