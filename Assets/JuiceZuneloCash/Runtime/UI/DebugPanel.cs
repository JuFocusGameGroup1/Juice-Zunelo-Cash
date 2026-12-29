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
    /// a DEBUG toggle on the HUD and a panel of buttons, wired by index in <see cref="Bind"/>. The
    /// toggle is only shown in the editor and development builds.
    /// </summary>
    public sealed class DebugPanel : UiView
    {
        [SerializeField] private Button _toggle;
        [SerializeField] private RectTransform _panel;
        [SerializeField] private Button[] _buttons;

        private GameUI _ui;
        private Text _adFailLabel;

        public bool IsOpen => _panel != null && _panel.gameObject.activeSelf;

        protected override void Collect()
        {
            _toggle = Find<Button>("DebugToggle");
            _panel = Find<RectTransform>("Panel");
            _buttons = FindAll<Button>("Panel/Buttons");
        }

        /// <summary>Wires the buttons to the controller; safe to call again after a session restart.</summary>
        public void Bind(GameUI ui)
        {
            EnsureCollected();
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
