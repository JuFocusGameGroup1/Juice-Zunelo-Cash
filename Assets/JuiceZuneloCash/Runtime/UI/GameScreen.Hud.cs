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

            if (_cashText != null && !CashLabelLocked) _cashText.text = state.CashText;
            if (_withdrawText != null) _withdrawText.text = state.WithdrawButtonText;
            if (_withdrawDot != null) _withdrawDot.enabled = state.ShowWithdrawDot;

            if (_levelFill != null) _levelFill.fillAmount = state.LevelBarFill;
            if (_levelText != null) _levelText.text = state.LevelText;
            ApplyLevelBoardRule(state.IsFirstBigLevel, state.IsTargetBigLevel, state.BadgeLevelText);
            if (_levelTargetText != null && _levelTargetText.Length > 1 && _levelTargetText[1] != null)
            {
                _levelTargetText[1].text = state.BadgeTargetText;
            }
            ApplyLittleProgress(state.LittleText, state.ShowLittleProgress, state.IsTargetBigLevel);

            ApplyChainSnapshot(state.Chain);
            ApplyItemsSnapshot(state.Items);

            if (_nextCup != null && _art != null)
            {
                _nextCup.sprite = state.NextTier > 0 ? _art.Cup(state.NextTier) : null;
            }

            ApplyBubbleSnapshot(state.BubbleState, state.BubbleSignature);
        }

        private GameObject _startLv1Badge;
        private bool _startLv1BadgeBuilt;
        private Image _levelBadgeImage;
        private Sprite _levelBadgeDefaultSprite;
        private bool _levelBadgeDefaultPreserveAspect;

        /// <summary>
        /// 第一级（Lv1）时 StarCoin 隐藏，在 StarCoin 位置显示 Lv1 徽章副本，原 LevelBadge 显示 Lv2；
        /// 中间级恢复 StarCoin 并显示当前大等级；到达目标大等级（表1第8关）时中间 LevelBadge 也显示为 StarCoin 图标。
        /// </summary>
        private void ApplyLevelBoardRule(bool isFirstLevel, bool isTargetBigLevel, string normalBadgeText)
        {
            Transform starCoinNode = transform.Find("LevelBoard/StarCoin");
            Transform levelBadgeNode = transform.Find("LevelBoard/LevelBadge");
            if (levelBadgeNode == null)
            {
                return;
            }

            if (!_startLv1BadgeBuilt && starCoinNode != null)
            {
                EnsureStartLv1Badge((RectTransform)levelBadgeNode, (RectTransform)starCoinNode);
            }

            if (starCoinNode != null)
            {
                starCoinNode.gameObject.SetActive(!isFirstLevel);
            }
            if (_startLv1Badge != null)
            {
                _startLv1Badge.SetActive(isFirstLevel && !isTargetBigLevel);
            }

            if (_levelBadgeImage == null)
            {
                _levelBadgeImage = levelBadgeNode.GetComponent<Image>();
                if (_levelBadgeImage != null)
                {
                    _levelBadgeDefaultSprite = _levelBadgeImage.sprite;
                    _levelBadgeDefaultPreserveAspect = _levelBadgeImage.preserveAspect;
                }
            }

            Text labelText = _levelBadgeText != null && _levelBadgeText.Length > 0 ? _levelBadgeText[0] : null;
            Text numText = _levelBadgeText != null && _levelBadgeText.Length > 1 ? _levelBadgeText[1] : null;

            if (isTargetBigLevel)
            {
                Image starImage = starCoinNode != null ? starCoinNode.GetComponent<Image>() : null;
                if (_levelBadgeImage != null && starImage != null && starImage.sprite != null)
                {
                    _levelBadgeImage.sprite = starImage.sprite;
                    _levelBadgeImage.preserveAspect = true;
                }

                if (labelText != null) labelText.gameObject.SetActive(false);
                if (numText != null) numText.gameObject.SetActive(false);
            }
            else
            {
                if (_levelBadgeImage != null && _levelBadgeDefaultSprite != null)
                {
                    _levelBadgeImage.sprite = _levelBadgeDefaultSprite;
                    _levelBadgeImage.preserveAspect = _levelBadgeDefaultPreserveAspect;
                }

                if (labelText != null) labelText.gameObject.SetActive(true);
                if (numText != null)
                {
                    numText.gameObject.SetActive(true);
                    numText.text = isFirstLevel ? "2" : normalBadgeText;
                }
            }
        }

        private void EnsureStartLv1Badge(RectTransform levelBadgeRt, RectTransform starCoinRt)
        {
            _startLv1BadgeBuilt = true;
            var clone = Instantiate(levelBadgeRt.gameObject, levelBadgeRt.parent, false);
            clone.name = "LevelBadgeLv1";
            RectTransform cloneRt = (RectTransform)clone.transform;
            cloneRt.anchorMin = starCoinRt.anchorMin;
            cloneRt.anchorMax = starCoinRt.anchorMax;
            cloneRt.pivot = starCoinRt.pivot;
            cloneRt.anchoredPosition = starCoinRt.anchoredPosition;
            cloneRt.sizeDelta = levelBadgeRt.sizeDelta;
            cloneRt.localScale = Vector3.one;

            // 只保留徽章框 + Lv / 1，隐藏下方的小进度底框和小进度文字
            Transform littleText = cloneRt.Find("LittleText");
            if (littleText != null) littleText.gameObject.SetActive(false);
            foreach (Transform child in cloneRt)
            {
                if ((child.name.StartsWith("Image") || child.name.StartsWith("LittleText")) && child.GetComponent<Image>() != null)
                {
                    child.gameObject.SetActive(false);
                }
            }

            Text t1 = cloneRt.Find("Text1")?.GetComponent<Text>();
            if (t1 != null) t1.text = "1";
            _startLv1Badge = clone;
            _startLv1Badge.SetActive(false);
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
