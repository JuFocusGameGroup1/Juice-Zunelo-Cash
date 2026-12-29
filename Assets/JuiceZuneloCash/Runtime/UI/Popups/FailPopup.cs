using System;
using UnityEngine;
using UnityEngine.UI;

namespace JuiceZuneloCash.Runtime.UI
{
    /// <summary>失败界面: "Continue ?" with Play On (rewarded revive) and Restart (FailPopup.prefab).</summary>
    public sealed class FailPopup : PopupView
    {
        [SerializeField] private Button _playOn;
        [SerializeField] private Button _restart;

        protected override void Collect()
        {
            _playOn = Find<Button>("Frame/PlayOn");
            _restart = Find<Button>("Frame/Restart");
        }

        public void Bind(Action playOn, Action restart)
        {
            BindClose(_playOn, playOn);
            BindClose(_restart, restart);
        }
    }
}
