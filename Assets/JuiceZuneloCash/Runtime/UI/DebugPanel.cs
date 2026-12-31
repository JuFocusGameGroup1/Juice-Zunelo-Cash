using System;
using JuiceZuneloCash.Core.Items;
using JuiceZuneloCash.Core.Withdraw;
using JuiceZuneloCash.Runtime.Services;
using UnityEngine;
using UnityEngine.UI;

namespace JuiceZuneloCash.Runtime.UI
{
    /// <summary>
    /// QA shortcuts (fast-forward merges, time, cash, the review countdown) on DebugPanel.prefab:
    /// a DEBUG toggle on the HUD (F1 also toggles) and a panel of buttons, wired by index in <see cref="Bind"/>.
    /// The toggle is only shown in the editor and development builds.
    /// </summary>
    public sealed class DebugPanel : UiView
    {
        private const float MergeOneButtonY = 50f;
        private const float ButtonsGroupOffsetY = 58f;
        private const float ExpandedPanelHeight = 595f;

        [SerializeField] private Button _toggle;
        [SerializeField] private RectTransform _panel;
        [SerializeField] private Button[] _buttons;
        [SerializeField] private Button _mergeOneButton;

        private GameUI _ui;
        private Text _adFailLabel;
        private bool _mergeOneLayoutApplied;

        public bool IsOpen => _panel != null && _panel.gameObject.activeSelf;

        protected override void Collect()
        {
            _toggle = Find<Button>("DebugToggle");
            _panel = Find<RectTransform>("Panel");
            _buttons = FindAll<Button>("Panel/Buttons");
            _mergeOneButton = FindOptional<Button>("Panel/MergeOneButton");
        }

        /// <summary>Wires the buttons to the controller; safe to call again after a session restart.</summary>
        public void Bind(GameUI ui)
        {
            EnsureCollected();
            CleanupLegacyPhysicsButtons();
            EnsureMergeOneButton();
            _ui = ui;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            ConfigureDebugToggleVisible();
#else
            if (_toggle != null) _toggle.gameObject.SetActive(false);
#endif
            if (_toggle != null)
            {
                _toggle.onClick.RemoveAllListeners();
                _toggle.onClick.AddListener(Toggle);
            }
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
        }

        private void CleanupLegacyPhysicsButtons()
        {
            if (_panel == null) return;
            CleanupChildButton("PhysicsShapesButton");
            CleanupChildButton("PhysicsContactsButton");

            // Normalize layout once if a previous build already shifted Buttons/panel for those removed buttons.
            Transform buttonsGroup = _panel.Find("Buttons");
            if (buttonsGroup is RectTransform groupRect && groupRect.anchoredPosition.y < -ButtonsGroupOffsetY - 0.5f)
            {
                groupRect.anchoredPosition = new Vector2(groupRect.anchoredPosition.x, -ButtonsGroupOffsetY);
            }
            if (_panel.sizeDelta.y > ExpandedPanelHeight + 0.5f)
            {
                _panel.sizeDelta = new Vector2(_panel.sizeDelta.x, ExpandedPanelHeight);
            }
        }

        private void CleanupChildButton(string childName)
        {
            Transform child = _panel.Find(childName);
            if (child == null || child.gameObject == _mergeOneButton?.gameObject) return;
            GameObject go = child.gameObject;
            if (Application.isPlaying) Destroy(go);
            else DestroyImmediate(go);
        }

        private bool _suppressedForTargeting;

        public void SetSuppressedForTargeting(bool suppressed)
        {
            _suppressedForTargeting = suppressed;
            if (_toggle != null)
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                _toggle.gameObject.SetActive(!suppressed);
#else
                _toggle.gameObject.SetActive(false);
#endif
            }
        }

        private void ConfigureDebugToggleVisible()
        {
            if (_toggle == null) return;
            _toggle.gameObject.SetActive(!_suppressedForTargeting);

            RectTransform rect = _toggle.transform as RectTransform;
            if (rect != null)
            {
                rect.anchorMin = new Vector2(0f, 1f);
                rect.anchorMax = new Vector2(0f, 1f);
                rect.pivot = new Vector2(0f, 1f);
                rect.sizeDelta = new Vector2(120f, 38f);
                rect.anchoredPosition = new Vector2(12f, -481f);
            }

            Image image = _toggle.GetComponent<Image>();
            if (image != null) image.color = new Color(0.95f, 0.55f, 0.1f, 0.95f);

            Text label = _toggle.GetComponentInChildren<Text>(true);
            if (label != null)
            {
                label.text = "DEBUG";
                label.color = Color.white;
                label.fontSize = 18;
                label.fontStyle = FontStyle.Bold;
                RectTransform lrt = label.rectTransform;
                lrt.anchorMin = new Vector2(0.5f, 0.5f);
                lrt.anchorMax = new Vector2(0.5f, 0.5f);
                lrt.pivot = new Vector2(0.5f, 0.5f);
                lrt.anchoredPosition = Vector2.zero;
                lrt.sizeDelta = new Vector2(110f, 30f);
            }
        }

        private void Update()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (!Input.GetKeyDown(KeyCode.F1) || _ui == null || _panel == null) return;
            // Respect modal-popup exclusivity: with a modal popup open F1 will not force-open the debug panel.
            if (!IsOpen && _ui.IsModalOpen) return;
            Toggle();
#endif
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
            else if (_ui != null && !_ui.IsModalOpen)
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
            if (_ui != null) _ui.OnDebugClosed();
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
