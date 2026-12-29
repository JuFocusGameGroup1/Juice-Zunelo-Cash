using System;
using UnityEngine;
using UnityEngine.UI;

namespace JuiceZuneloCash.Runtime.UI
{
    /// <summary>
    /// 道具补充 / 激励提示 on frm_moneytips (AdOfferPopup.prefab): a title on the blue pill, two
    /// lines of copy and the video button. Tapping the card dismisses it.
    /// </summary>
    public sealed class AdOfferPopup : PopupView
    {
        [SerializeField] private Text _title;
        [SerializeField] private Text[] _lines;
        [SerializeField] private Button _watch;
        [SerializeField] private Text _watchLabel;
        [SerializeField] private Button _tapToClose;

        protected override void Collect()
        {
            _title = Find<Text>("Frame/Title");
            _lines = FindAll<Text>("Frame/Body");
            _watch = Find<Button>("Frame/Watch");
            _watchLabel = Find<Text>("Frame/Watch/Label");
            _tapToClose = Find<Button>("Frame");
        }

        public void Bind(string title, string[] bodyLines, string buttonLabel, Action watch)
        {
            _title.text = title ?? string.Empty;
            for (int i = 0; i < _lines.Length; i++)
            {
                _lines[i].text = bodyLines != null && i < bodyLines.Length ? bodyLines[i] ?? string.Empty : string.Empty;
            }

            _watchLabel.text = buttonLabel ?? string.Empty;
            BindClose(_watch, watch);
            BindClose(_tapToClose, null);
        }
    }
}
