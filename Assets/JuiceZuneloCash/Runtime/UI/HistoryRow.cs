using System;
using UnityEngine;
using UnityEngine.UI;

namespace JuiceZuneloCash.Runtime.UI
{
    /// <summary>
    /// One 提取记录 row of the withdraw screen (HistoryRow.prefab): time + amount on the left,
    /// status on the right, and Resubmit when a failed review can be sent again.
    /// </summary>
    public sealed class HistoryRow : UiView
    {
        [SerializeField] private Text _when;
        [SerializeField] private Text _amount;
        [SerializeField] private Text _status;
        [SerializeField] private Button _resubmit;

        protected override void Collect()
        {
            _when = Find<Text>("When");
            _amount = Find<Text>("Amount");
            _status = Find<Text>("Status");
            _resubmit = Find<Button>("Resubmit");
        }

        public void Bind(string when, string amount, string status, bool canResubmit, Action onResubmit)
        {
            _when.text = when ?? string.Empty;
            _amount.text = amount ?? string.Empty;
            _status.text = status ?? string.Empty;
            _resubmit.gameObject.SetActive(canResubmit);
            _resubmit.onClick.RemoveAllListeners();
            if (canResubmit)
            {
                _resubmit.onClick.AddListener(() => onResubmit?.Invoke());
            }
        }
    }
}
