using System;
using UnityEngine;
using UnityEngine.UI;

namespace JuiceZuneloCash.Runtime.UI
{
    /// <summary>
    /// 关卡开始提示 (画板 1, LevelStartHintPopup.prefab): the cash balance on the blue pill and one
    /// multi-line body text; tapping anywhere dismisses it.
    /// </summary>
    public sealed class LevelStartHintPopup : PopupView
    {
        [SerializeField] private Text _amount;
        [SerializeField] private Text _body;
        [SerializeField] private Button _tapToClose;

        protected override void Collect()
        {
            _amount = Find<Text>("Frame/Amount");
            _body = Find<Text>("Frame/Body");
            _tapToClose = Find<Button>("Frame");
        }

        /// <param name="amount">标题标注现有金额.</param>
        /// <param name="body">Body copy with \n for line breaks; rich text allowed.</param>
        public void Bind(string amount, string body)
        {
            _amount.text = amount ?? string.Empty;
            if (_body != null) _body.text = body ?? string.Empty;

            BindClose(_tapToClose, null);
        }
    }
}
