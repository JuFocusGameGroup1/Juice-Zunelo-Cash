using System;
using UnityEngine;
using UnityEngine.UI;

namespace JuiceZuneloCash.Runtime.UI
{
    /// <summary>重玩界面: "Restart ?" with ×, Yes and No (RestartPopup.prefab).</summary>
    public sealed class RestartPopup : PopupView
    {
        [SerializeField] private Button _yes;
        [SerializeField] private Button _no;
        [SerializeField] private Button _close;

        protected override void Collect()
        {
            _yes = Find<Button>("Frame/Yes");
            _no = Find<Button>("Frame/No");
            _close = Find<Button>("Frame/Close");
        }

        /// <param name="yes">Clears the table; No and × only close.</param>
        public void Bind(Action yes)
        {
            BindClose(_yes, yes);
            BindClose(_no, null);
            BindClose(_close, null);
        }
    }
}
