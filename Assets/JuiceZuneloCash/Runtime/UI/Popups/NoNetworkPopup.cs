using System;
using UnityEngine;
using UnityEngine.UI;

namespace JuiceZuneloCash.Runtime.UI
{
    /// <summary>
    /// 断网提示弹窗 (没有网络, NoNetworkPopup.prefab): "No connect" title on the blue plate, wifi icon,
    /// "Connection is unstable" copy, "Try again" button and top-right close button. Bound with BindClose
    /// semantics: clicking Try again or Close closes the popup first and then runs its action, so a
    /// failed retry can safely open the next popup (or push another NoNetworkPopup) from the callback.
    /// </summary>
    public sealed class NoNetworkPopup : PopupView
    {
        [SerializeField] private Text _title;
        [SerializeField] private Image _wifi;
        [SerializeField] private Text _body;
        [SerializeField] private Button _tryAgain;
        [SerializeField] private Text _tryAgainLabel;
        [SerializeField] private Button _close;

        protected override void Collect()
        {
            _title = Find<Text>("Frame/Title");
            _wifi = Find<Image>("Frame/Wifi");
            _body = Find<Text>("Frame/Body");
            _tryAgain = Find<Button>("Frame/TryAgain");
            _tryAgainLabel = Find<Text>("Frame/TryAgain/Label");
            _close = Find<Button>("Frame/Close");
        }

        /// <summary>
        /// Keeps prefab text where an override is null, so Bind(onRetry) shows the mockup copy as-is.
        /// </summary>
        public void Bind(Action onRetry = null, Action onClose = null, string title = null, string body = null, string buttonLabel = null)
        {
            EnsureCollected();
            if (title != null && _title != null) _title.text = title;
            if (body != null && _body != null) _body.text = body;
            if (buttonLabel != null && _tryAgainLabel != null) _tryAgainLabel.text = buttonLabel;

            BindClose(_tryAgain, onRetry);
            BindClose(_close, onClose);
        }
    }
}
