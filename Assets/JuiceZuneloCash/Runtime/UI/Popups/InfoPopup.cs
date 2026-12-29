using System;
using UnityEngine;
using UnityEngine.UI;

namespace JuiceZuneloCash.Runtime.UI
{
    /// <summary>
    /// Plain notice on frm_re (InfoPopup.prefab): title, body and one OK button — or No / a
    /// labelled Yes when <see cref="Bind"/> gets an action.
    /// </summary>
    public sealed class InfoPopup : PopupView
    {
        [SerializeField] private Text _title;
        [SerializeField] private Text _body;
        [SerializeField] private Button _yes;
        [SerializeField] private Text _yesLabel;
        [SerializeField] private Button _no;

        private float _yesCentreX;

        protected override void Collect()
        {
            _title = Find<Text>("Frame/Title");
            _body = Find<Text>("Frame/Body");
            _yes = Find<Button>("Frame/Yes");
            _yesLabel = Find<Text>("Frame/Yes/Label");
            _no = Find<Button>("Frame/No");
            _yesCentreX = ((RectTransform)_yes.transform).anchoredPosition.x;
        }

        public void Bind(string title, string body, string yesLabel, Action yes)
        {
            _title.text = title ?? string.Empty;
            _body.text = body ?? string.Empty;
            _yesLabel.text = yesLabel ?? "OK";
            bool paired = yes != null;
            _no.gameObject.SetActive(paired);

            // Alone the button sits centred; with a No next to it, it moves to the mirrored spot.
            RectTransform yesRect = (RectTransform)_yes.transform;
            RectTransform noRect = (RectTransform)_no.transform;
            Vector2 position = yesRect.anchoredPosition;
            position.x = paired ? ((RectTransform)yesRect.parent).rect.width - noRect.anchoredPosition.x - noRect.rect.width : _yesCentreX;
            yesRect.anchoredPosition = position;

            BindClose(_yes, yes);
            BindClose(_no, null);
        }
    }
}
