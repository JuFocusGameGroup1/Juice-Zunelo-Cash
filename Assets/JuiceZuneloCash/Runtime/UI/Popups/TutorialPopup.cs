using System;
using UnityEngine;
using UnityEngine.UI;

namespace JuiceZuneloCash.Runtime.UI
{
    /// <summary>教学 tips: "Earning Tips" — Level Up » Withdraw all — and Start (TutorialPopup.prefab).</summary>
    public sealed class TutorialPopup : PopupView
    {
        [SerializeField] private Button _start;

        protected override void Collect()
        {
            _start = Find<Button>("Frame/Start");
        }

        public void Bind(Action start)
        {
            BindClose(_start, start);
        }
    }
}
