using System;
using UnityEngine;
using UnityEngine.UI;

namespace JuiceZuneloCash.Runtime.UI
{
    /// <summary>
    /// 升级结算 (奖励01, LevelUpPopup.prefab) and 幸运加成 (奖励02, LuckyBonusPopup.prefab): the ad
    /// amount over Claim All, with the smaller "Only Claim" link underneath. LevelUpPopup.prefab also
    /// serves the out-of-items rewarded-video refill (BindItemRefill).
    /// </summary>
    public sealed class RewardPopup : PopupView
    {
        [SerializeField] private Text _amount;
        [SerializeField] private Button _claimAd;
        [SerializeField] private Text _linkLabel;
        [SerializeField] private RectTransform _underline;
        [SerializeField] private Button _claimNoAd;
        [SerializeField] private Image _money;
        [SerializeField] private Text _claimAdLabel;
        [SerializeField] private RectTransform _onlyClaim;

        protected override float CloseDurationSeconds => 0.15f;

        private Sprite _defaultMoneySprite;
        private bool _defaultMoneyAspect;
        private string _defaultClaimAdLabel;

        protected override void Collect()
        {
            _amount = Find<Text>("Frame/Amount");
            _claimAd = Find<Button>("Frame/ClaimAll");
            _linkLabel = Find<Text>("Frame/OnlyClaim/Text");
            _underline = Find<RectTransform>("Frame/OnlyClaim/Underline");
            _claimNoAd = Find<Button>("Frame/OnlyClaim/Link");
            _money = Find<Image>("Frame/Money");
            _claimAdLabel = Find<Text>("Frame/ClaimAll/Label");
            _onlyClaim = Find<RectTransform>("Frame/OnlyClaim");

            if (_money != null) _defaultMoneySprite = _money.sprite;
            _defaultMoneyAspect = _money != null && _money.preserveAspect;
            if (_claimAdLabel != null) _defaultClaimAdLabel = _claimAdLabel.text;
        }

        /// <param name="adAmount">Headline amount ("$+20"), earned by watching the video.</param>
        /// <param name="linkLabel">The smaller offer ("Only Claim +$0.99") for taking it without the video.</param>
        public void Bind(string adAmount, string linkLabel, Action claimAd, Action claimNoAd, bool actionBeforeClose = false)
        {
            if (_onlyClaim != null) _onlyClaim.gameObject.SetActive(true);
            if (_money != null)
            {
                _money.sprite = _defaultMoneySprite != null ? _defaultMoneySprite : _money.sprite;
                _money.preserveAspect = _defaultMoneyAspect;
            }

            if (_claimAdLabel != null && !string.IsNullOrEmpty(_defaultClaimAdLabel)) _claimAdLabel.text = _defaultClaimAdLabel;

            _amount.text = adAmount ?? string.Empty;
            _linkLabel.text = linkLabel ?? string.Empty;

            // The underline is as long as the words, which only now are known.
            if (_underline != null)
            {
                float width = ((RectTransform)_linkLabel.transform).rect.width;
                float lineWidth = Mathf.Min(_linkLabel.preferredWidth, 320f);
                _underline.sizeDelta = new Vector2(lineWidth, _underline.sizeDelta.y);
                _underline.anchoredPosition = new Vector2((width - lineWidth) * 0.5f, _underline.anchoredPosition.y);
            }

            if (actionBeforeClose)
            {
                BindActionThenClose(_claimAd, claimAd);
                BindActionThenClose(_claimNoAd, claimNoAd);
            }
            else
            {
                BindClose(_claimAd, claimAd);
                BindClose(_claimNoAd, claimNoAd);
            }
        }

        /// <summary>道具补充模式：复用升级结算界面展示道具图标与激励按钮，隐藏 Only Claim 现金链接，点背景可关闭。</summary>
        /// <param name="itemIcon">道具图标（替换钞票图位置）。</param>
        /// <param name="headline">金额行文案，例如 "+1 Hammer"。</param>
        /// <param name="claimLabel">激励按钮文案（如 "Watch Video"）。</param>
        /// <param name="claimAd">点击激励按钮关窗后执行的看 RV 逻辑。</param>
        public void BindItemRefill(Sprite itemIcon, string headline, string claimLabel, Action claimAd)
        {
            if (_money != null)
            {
                if (itemIcon != null) _money.sprite = itemIcon;
                _money.preserveAspect = true;
            }

            if (_amount != null) _amount.text = headline ?? string.Empty;
            if (_claimAdLabel != null) _claimAdLabel.text = string.IsNullOrEmpty(claimLabel) ? "Watch Video" : claimLabel;
            if (_onlyClaim != null) _onlyClaim.gameObject.SetActive(false);

            BindClose(_claimAd, claimAd);
            BindClose(_claimNoAd, null);
        }
    }
}
