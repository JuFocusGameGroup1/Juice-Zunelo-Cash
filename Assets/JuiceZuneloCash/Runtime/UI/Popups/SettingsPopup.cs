using System;
using JuiceZuneloCash.Core.Session;
using UnityEngine;
using UnityEngine.UI;

namespace JuiceZuneloCash.Runtime.UI
{
    /// <summary>设置01: 音乐 / 音效 / 震动 toggles, Privacy Policy and Terms of Use rows, Restart (SettingsPopup.prefab).</summary>
    public sealed class SettingsPopup : PopupView
    {
        [SerializeField] private Button[] _toggles;
        [SerializeField] private Image[] _offSlashes;
        [SerializeField] private Button _close;
        [SerializeField] private Button _policy;
        [SerializeField] private Button _terms;
        [SerializeField] private Button _ok;
        [SerializeField] private Text _okLabel;
        [SerializeField] private Button _clearSave;

        protected override void Collect()
        {
            _toggles = FindAll<Button>("Frame/Toggles");
            _offSlashes = new Image[_toggles.Length];
            for (int i = 0; i < _toggles.Length; i++)
            {
                _offSlashes[i] = _toggles[i] != null ? _toggles[i].transform.Find("Off")?.GetComponent<Image>() : null;
            }

            _close = Find<Button>("Frame/Close");
            _policy = Find<Button>("Frame/Policy");
            _terms = Find<Button>("Frame/Terms");
            _ok = Find<Button>("Frame/OK");
            _okLabel = Find<Text>("Frame/OK/Label");
            _clearSave = Find<Button>("Frame/ClearSave");
        }

        /// <param name="settings">Read again after every toggle, so the slashes follow the session.</param>
        /// <param name="toggleSetting">Receives 0 = music, 1 = sound, 2 = vibration.</param>
        /// <param name="openPolicy">Opens the policy above this popup, which stays underneath until it closes.</param>
        /// <param name="openTerms">As <paramref name="openPolicy"/>, for the terms.</param>
        /// <param name="restart">When provided, the bottom button becomes Restart and runs this after closing settings.</param>
        /// <param name="clearSave">When provided, shows the Reset Progress row and runs this without closing settings underneath.</param>
        public void Bind(Func<SessionSettings> settings, Action<int> toggleSetting, Action openPolicy, Action openTerms, Action restart = null, Action clearSave = null)
        {
            EnsureCollected();
            Apply(settings());
            for (int i = 0; i < _toggles.Length; i++)
            {
                int index = i;
                Bind(_toggles[i], () =>
                {
                    toggleSetting(index);
                    Apply(settings());
                });
            }

            if (_okLabel != null)
            {
                _okLabel.text = restart != null ? "Restart" : "OK";
            }

            if (_clearSave != null)
            {
                _clearSave.gameObject.SetActive(clearSave != null);
            }

            BindClose(_close, null);
            Bind(_policy, openPolicy);
            Bind(_terms, openTerms);
            BindClose(_ok, restart);
            Bind(_clearSave, clearSave);
        }

        private void Apply(SessionSettings settings)
        {
            bool[] values = { settings.Music, settings.Sound, settings.Vibration };
            for (int i = 0; i < _offSlashes.Length; i++)
            {
                if (_offSlashes[i] != null)
                {
                    _offSlashes[i].gameObject.SetActive(i < values.Length && !values[i]);
                }
            }
        }
    }
}
