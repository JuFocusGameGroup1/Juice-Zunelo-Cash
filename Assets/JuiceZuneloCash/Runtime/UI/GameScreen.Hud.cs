using JuiceZuneloCash.Core.Withdraw;
using JuiceZuneloCash.Presentation;
using UnityEngine;
using UnityEngine.UI;

namespace JuiceZuneloCash.Runtime.UI
{
    /// <summary>GameScreen 的快照视图部分：只把只读快照写进 UI 控件，不读取 GameSession / BoardController。</summary>
    public sealed partial class GameScreen : IHudView
    {
        public void ApplyHud(in HudViewState state)
        {
            if (state == null)
            {
                return;
            }

            if (_cashText != null) _cashText.text = state.CashText;
            if (_withdrawText != null) _withdrawText.text = state.WithdrawButtonText;
            if (_withdrawDot != null) _withdrawDot.enabled = state.ShowWithdrawDot;

            if (_levelFill != null) _levelFill.fillAmount = state.LevelBarFill;
            if (_levelText != null) _levelText.text = state.LevelText;
            if (_levelBadgeText != null && _levelBadgeText.Length > 1 && _levelBadgeText[1] != null)
            {
                _levelBadgeText[1].text = state.BadgeLevelText;
            }
            if (_levelTargetText != null && _levelTargetText.Length > 1 && _levelTargetText[1] != null)
            {
                _levelTargetText[1].text = state.BadgeTargetText;
            }
            if (_littleText != null)
            {
                _littleText.text = state.LittleText;
            }

            ApplyChainSnapshot(state.Chain);
            ApplyItemsSnapshot(state.Items);

            if (_nextCup != null && _art != null)
            {
                _nextCup.sprite = state.NextTier > 0 ? _art.Cup(state.NextTier) : null;
            }

            ApplyBubbleSnapshot(state.BubbleState, state.BubbleSignature);
        }

        private void ApplyChainSnapshot(HudChainItem[] items)
        {
            if (items == null || _chainIcons == null)
            {
                return;
            }

            int count = Mathf.Min(Mathf.Min(items.Length, _chainIcons.Length), ChainTiers);
            for (int i = 0; i < count; i++)
            {
                HudChainItem data = items[i];
                Image icon = _chainIcons[i];
                if (icon != null && _art != null)
                {
                    Sprite sprite = _art.CupIcon(data.Tier, data.IsUnlocked);
                    if (!_chainLegacyRows)
                    {
                        if (sprite != null) icon.sprite = sprite;
                    }
                    else if (sprite != null)
                    {
                        Vector2 size = UiKit.Size(sprite);
                        bool firstRow = data.Tier <= ChainColumns;
                        float bottom = firstRow ? ChainRow1Bottom : ChainRow2Bottom;
                        if (!firstRow && size.y > 0f)
                        {
                            size *= ChainRow2Height / size.y;
                        }

                        UiKit.Place(icon, ChainCenterX(data.Tier) - size.x * 0.5f, bottom - size.y, size.x, size.y);
                        icon.sprite = sprite;
                    }
                }

                GameObject textBgObj = _chainTextBgObjects != null && i < _chainTextBgObjects.Length ? _chainTextBgObjects[i] : null;
                GameObject textObj = _chainTextLabelObjects != null && i < _chainTextLabelObjects.Length ? _chainTextLabelObjects[i] : null;
                if (textBgObj != null) textBgObj.SetActive(data.HasReward);
                if (textObj != null) textObj.SetActive(data.HasReward);

                Text label = _chainRewardTexts != null && i < _chainRewardTexts.Length ? _chainRewardTexts[i] : null;
                if (label != null) label.text = data.RewardText;
            }
        }

        private void ApplyItemsSnapshot(HudItemSlot[] items)
        {
            if (items == null || _itemSlots == null)
            {
                return;
            }

            int count = Mathf.Min(items.Length, _itemSlots.Length);
            for (int i = 0; i < count; i++)
            {
                HudItemSlot slot = items[i];
                if (_itemCounts != null && i < _itemCounts.Length && _itemCounts[i] != null)
                {
                    _itemCounts[i].gameObject.SetActive(slot.HasCount);
                }
                if (_itemAdds != null && i < _itemAdds.Length && _itemAdds[i] != null)
                {
                    _itemAdds[i].gameObject.SetActive(!slot.HasCount);
                }
                if (_itemCountTexts != null && i < _itemCountTexts.Length && _itemCountTexts[i] != null)
                {
                    _itemCountTexts[i].text = slot.CountText;
                }
                if (_itemIcons != null && i < _itemIcons.Length && _itemIcons[i] != null)
                {
                    _itemIcons[i].color = Color.white;
                }
            }
        }

        private void ApplyBubbleSnapshot(WithdrawCopy.BubbleState bubble, string signature)
        {
            _lastBubbleState = bubble;
            bool sigChanged = signature != _progressBubbleSignature;
            if (sigChanged) _progressBubbleSignature = signature;

            if (bubble.Visible && !_targetingOverlay)
            {
                UpdateProgressBubbleTexts(bubble);
                if (sigChanged)
                {
                    if (_bubblePhase == BubbleSlidePhase.Visible)
                    {
                        _progressBubbleHideAt = Time.realtimeSinceStartup + Mathf.Max(0.5f, _progressBubbleSeconds);
                    }
                    else
                    {
                        StartBubbleSlideIn();
                    }
                }
            }
            else if (_bubblePhase == BubbleSlidePhase.SlidingIn || _bubblePhase == BubbleSlidePhase.Visible)
            {
                StartBubbleSlideOut();
            }
        }
    }
}
