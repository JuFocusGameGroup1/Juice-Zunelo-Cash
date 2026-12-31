using System;
using JuiceZuneloCash.Core.Items;
using JuiceZuneloCash.Core.Session;
using JuiceZuneloCash.Core.Withdraw;
using JuiceZuneloCash.Presentation;
using JuiceZuneloCash.Runtime.Art;
using JuiceZuneloCash.Runtime.Board;
using UnityEngine;
using UnityEngine.UI;

namespace JuiceZuneloCash.Runtime.UI
{
    /// <summary>
    /// 关卡界面 HUD (GameScreen.prefab) over bg_game, laid out like the 游戏界面 mockup: 金额图标,
    /// Withdraw 按钮 and the level cluster on the top row; 当前等级 + 升级进度 and the stage bubble
    /// under it; 合成链展示 as the scrollable CupReward list on the wooden tray (with 金额标注 on
    /// rewarded tiers); 下次发放元素预览, 道具数量状态 and 设置入口 along the
    /// bottom; the toast / targeting-hint bubble above the 发放区. The table itself is world-space
    /// (BoardController).
    /// </summary>
    public sealed partial class GameScreen : UiView
    {
        private const int ChainTiers = 16;
        private const int ChainColumns = 8;

        /// <summary>合成链展示: first / last column centre (the tray's inner area spans x 63→475).</summary>
        private const float ChainFirstX = 88f;
        private const float ChainLastX = 450.5f;
        private const float ChainRow1Bottom = 167f;
        private const float ChainRow2Bottom = 214f;
        private const float ChainRow2Height = 40f;

        private const float ToastSeconds = 2.6f;

        [Header("金额 / Withdraw / 等级")]
        [SerializeField] private Text _cashText;
        [SerializeField] private Text _withdrawText;
        [SerializeField] private Image _withdrawDot;
        [SerializeField] private Image _levelFill;
        [SerializeField] private Text _levelText;
        [SerializeField] private Text[] _levelBadgeText;
        [SerializeField] private Text[] _levelTargetText;
        [SerializeField] private Text _littleText;
        [SerializeField] private Text[] _bubbleLines;

        [Header("合成链 (16 级，按顺序)")]
        [SerializeField] private Image[] _chainIcons;
        [SerializeField] private Image[] _chainRewardPills;
        [SerializeField] private Text[] _chainRewardTexts;
        private GameObject[] _chainTextBgObjects;
        private GameObject[] _chainTextLabelObjects;

        [Header("底部")]
        [SerializeField] private Image _nextCup;
        [SerializeField] private Image[] _itemFrames;
        [SerializeField] private Image[] _itemIcons;
        [SerializeField] private Image[] _itemCounts;
        [SerializeField] private Text[] _itemCountTexts;
        [SerializeField] private Button[] _itemSlots;
        [SerializeField] private Button[] _itemAdds;
        [SerializeField] private Button _settings;

        [Header("提示气泡")]
        [SerializeField] private Image _toastBackground;
        [SerializeField] private Text _toastText;
        [Tooltip("主界面 Bubble 每次显示的持续秒数，到时自动隐藏；切换阶段或回到主界面时重新显示。")]
        [SerializeField] private float _progressBubbleSeconds = 4f;
        [Tooltip("Bubble 从右侧弹入的动画时长（秒）。")]
        [SerializeField] private float _bubbleSlideInSeconds = 0.35f;
        [Tooltip("Bubble 向右弹回隐藏的动画时长（秒）。")]
        [SerializeField] private float _bubbleSlideOutSeconds = 0.25f;

        private GameUI _ui;
        private GameArt _art;
        private bool _chainLegacyRows;
        private GameObject _bubbleRoot;

        /// <summary>Standing hint shown while an item waits for a target; a toast temporarily replaces it.</summary>
        private string _hint = string.Empty;
        private float _toastUntil = float.NegativeInfinity;
        private float _fade = 1f;
        private bool _bubbleShown;
        private bool _targetingOverlay;
        private string _progressBubbleSignature;
        private float _progressBubbleHideAt = float.NegativeInfinity;
        private WithdrawCopy.BubbleState _lastBubbleState;

        private enum BubbleSlidePhase { Hidden, SlidingIn, Visible, SlidingOut }

        private const float BubbleSlideOffsetX = 260f;
        private RectTransform _bubbleRt;
        private Vector2 _bubbleRestAnchoredPos;
        private bool _bubbleRestCached;
        private BubbleSlidePhase _bubblePhase = BubbleSlidePhase.Hidden;
        private Vector2 _slideFromPos;
        private Vector2 _slideToPos;
        private float _bubbleAnimStart;

        private Vector2 OffscreenBubblePos => _bubbleRestAnchoredPos + new Vector2(BubbleSlideOffsetX, 0f);
        private readonly System.Collections.Generic.List<GameObject> _hiddenByTargeting = new System.Collections.Generic.List<GameObject>();

        /// <summary>道具选杯时隐藏除底部提示条以外的 HUD 子节点，退出时只恢复原先激活的节点。</summary>
        public void SetTargetingOverlay(bool active)
        {
            if (_targetingOverlay == active) return;
            _targetingOverlay = active;
            if (active)
            {
                _hiddenByTargeting.Clear();
                foreach (Transform child in transform)
                {
                    if (child.name == "Toast" || child.name == "Bubble" || !child.gameObject.activeSelf) continue;
                    child.gameObject.SetActive(false);
                    _hiddenByTargeting.Add(child.gameObject);
                }

                SnapHideProgressBubble();
                if (_toastBackground != null) _toastBackground.transform.SetAsLastSibling();
            }
            else
            {
                foreach (GameObject go in _hiddenByTargeting)
                {
                    if (go != null) go.SetActive(true);
                }

                _hiddenByTargeting.Clear();
                if (_lastBubbleState.Visible) StartBubbleSlideIn();
            }

            if (_toastBackground != null) _toastBackground.raycastTarget = false;
        }

        /// <summary>Wires the buttons to the controller; safe to call again after a session restart.</summary>
        public void Bind(GameUI ui)
        {
            EnsureCollected();
            _ui = ui;
            _art = ui.Art;
            BindButton(Find<Button>("Cash"), _ui.OnCashClicked);
            BindButton(Find<Button>("Withdraw"), _ui.OnWithdrawClicked);
            for (int i = 0; i < ItemTypes.Count && i < _itemSlots.Length; i++)
            {
                ItemType type = ItemTypes.All[i];
                BindButton(_itemSlots[i], () => _ui.OnItemClicked(type));
                BindButton(_itemAdds[i], () => _ui.OnAddItemClicked(type));
            }

            BindButton(_settings, _ui.OnSettingsClicked);
        }

        private static void BindButton(Button button, Action onClick)
        {
            if (button == null)
            {
                return;
            }

            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => onClick());
        }

        protected override void Collect()
        {
            _cashText = Find<Text>("Cash/Amount");
            _withdrawText = Find<Text>("Withdraw/Label");
            _withdrawDot = Find<Image>("Withdraw/RedDot");
            _levelFill = FindAny<Image>("LevelBar/LevelProgress", "LevelProgress");
            _levelText = FindAny<Text>("LevelBar/LevelText", "LevelText");
            _levelBadgeText = new[] { FindAny<Text>("LevelBoard/LevelBadge/Text0", "LevelBadge/Text0"), FindAny<Text>("LevelBoard/LevelBadge/Text1", "LevelBadge/Text1") };
            _levelTargetText = new[] { FindAny<Text>("LevelBoard/LevelTarget/Text0", "LevelTarget/Text0"), FindAny<Text>("LevelBoard/LevelTarget/Text1", "LevelTarget/Text1") };
            _littleText = FindOptional<Text>("LevelBoard/LevelBadge/LittleText");
            Transform bubbleNode = transform.Find("Bubble");
            _bubbleRoot = bubbleNode != null ? bubbleNode.gameObject : null;
            _bubbleRt = bubbleNode as RectTransform;
            if (_bubbleRt != null && !_bubbleRestCached)
            {
                _bubbleRestAnchoredPos = _bubbleRt.anchoredPosition;
                _bubbleRestCached = true;
            }
            Text bubble0 = Find<Text>("Bubble/Text0");
            Text bubble1 = FindOptional<Text>("Bubble/Text1");   // a bubble with one line is fine
            _bubbleLines = bubble1 != null
                ? new[] { bubble0, bubble1 }
                : (bubble0 != null ? new[] { bubble0 } : new Text[0]);

            Transform chainContent = transform.Find("ChainTray/Chain/Scroll View/Viewport/Content");
            _chainLegacyRows = false;
            if (chainContent != null && chainContent.childCount > 0)
            {
                int count = Mathf.Min(ChainTiers, chainContent.childCount);
                _chainIcons = new Image[count];
                _chainRewardPills = new Image[count];
                _chainRewardTexts = new Text[count];
                _chainTextBgObjects = new GameObject[count];
                _chainTextLabelObjects = new GameObject[count];
                for (int i = 0; i < count; i++)
                {
                    Transform item = chainContent.GetChild(i);
                    Transform iconNode = item.Find("CupIcon");
                    Transform textBgNode = item.Find("TextBg");
                    Transform textNode = textBgNode != null ? textBgNode.Find("Text") : null;
                    if (textNode == null) textNode = item.Find("Text");

                    if (iconNode != null) _chainIcons[i] = iconNode.GetComponent<Image>();
                    if (textBgNode != null)
                    {
                        _chainRewardPills[i] = textBgNode.GetComponent<Image>();
                        _chainTextBgObjects[i] = textBgNode.gameObject;
                    }
                    if (textNode != null)
                    {
                        _chainRewardTexts[i] = textNode.GetComponent<Text>();
                        _chainTextLabelObjects[i] = textNode.gameObject;
                    }
                }
            }
            else
            {
                _chainLegacyRows = true;
                _chainIcons = new Image[ChainTiers];
                _chainRewardPills = new Image[ChainTiers];
                _chainRewardTexts = new Text[ChainTiers];
                _chainTextBgObjects = new GameObject[ChainTiers];
                _chainTextLabelObjects = new GameObject[ChainTiers];
                for (int tier = 1; tier <= ChainTiers; tier++)
                {
                    _chainIcons[tier - 1] = Find<Image>("Chain/Icon" + tier.ToString("00"));
                    _chainRewardPills[tier - 1] = Find<Image>("Chain/Reward" + tier.ToString("00"));
                    _chainRewardTexts[tier - 1] = Find<Text>("Chain/Reward" + tier.ToString("00") + "/Text");
                    _chainTextBgObjects[tier - 1] = _chainRewardPills[tier - 1] != null ? _chainRewardPills[tier - 1].gameObject : null;
                    _chainTextLabelObjects[tier - 1] = _chainRewardTexts[tier - 1] != null ? _chainRewardTexts[tier - 1].gameObject : null;
                }
            }

            _nextCup = FindAny<Image>("NextFrame/NextCup", "NextCup");
            _itemFrames = new Image[ItemTypes.Count];
            _itemIcons = new Image[ItemTypes.Count];
            _itemCounts = new Image[ItemTypes.Count];
            _itemCountTexts = new Text[ItemTypes.Count];
            _itemSlots = new Button[ItemTypes.Count];
            _itemAdds = new Button[ItemTypes.Count];
            // Item bar may be named ItemBar on the scene instance or Items on the prefab; take components directly off found nodes.
            Transform itemsRoot = FindAny<Transform>("ItemBar", "Items");
            if (itemsRoot != null)
            {
                for (int i = 0; i < ItemTypes.Count; i++)
                {
                    Transform itemNode = FindItemNode(i, itemsRoot);
                    if (itemNode == null)
                    {
                        continue;
                    }

                    _itemSlots[i] = itemNode.GetComponent<Button>();
                    _itemFrames[i] = itemNode.GetComponent<Image>();
                    Transform iconNode = itemNode.Find("Icon");
                    if (iconNode != null) _itemIcons[i] = iconNode.GetComponent<Image>();
                    Transform countNode = itemNode.Find("Count");
                    if (countNode != null)
                    {
                        _itemCounts[i] = countNode.GetComponent<Image>();
                        Transform countTextNode = countNode.Find("Text");
                        if (countTextNode != null) _itemCountTexts[i] = countTextNode.GetComponent<Text>();
                    }
                    Transform addNode = itemNode.Find("Add");
                    if (addNode != null) _itemAdds[i] = addNode.GetComponent<Button>();
                }
            }
            else
            {
                // Report once for diagnostics when neither node exists.
                Find<Transform>("ItemBar");
            }

            _settings = Find<Button>("Settings");
            _toastBackground = Find<Image>("Toast");
            _toastText = Find<Text>("Toast/Text");
        }

        private T FindAny<T>(params string[] paths) where T : Component
        {
            for (int i = 0; i < paths.Length; i++)
            {
                T found = FindOptional<T>(paths[i]);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        private Transform FindItemNode(int itemIndex, Transform itemsRoot)
        {
            string expectedIcon = itemIndex < GameArt.ItemIcons.Length ? GameArt.ItemIcons[itemIndex] : null;
            for (int c = 0; c < itemsRoot.childCount; c++)
            {
                Transform child = itemsRoot.GetChild(c);
                Transform iconNode = child.Find("Icon");
                Image iconImage = iconNode != null ? iconNode.GetComponent<Image>() : null;
                if (iconImage != null && iconImage.sprite != null && iconImage.sprite.name == expectedIcon)
                {
                    return child;
                }
            }

            return itemIndex < itemsRoot.childCount ? itemsRoot.GetChild(itemIndex) : null;
        }

        // ---- Refresh -------------------------------------------------------------------

        public void RefreshAll(GameSession session, BoardController board)
        {
            RefreshCash(session);
            RefreshLevel(session);
            RefreshWithdraw(session);
            RefreshChain(session);
            RefreshItems(session, board);
            RefreshNext(session);
        }

        /// <summary>飞钱动画期间锁定顶部金额文本，由 CashFlyEffect 按到达进度递增，避免 HUD 快照覆盖闪烁。</summary>
        public bool CashLabelLocked { get; set; }

        public void RefreshCash(GameSession session)
        {
            if (_cashText != null && !CashLabelLocked) _cashText.text = WithdrawCopy.FormatCash(session.Wallet.Balance);
        }

        public Text CashLabel => _cashText;

        public Image LevelProgressImage => _levelFill;

        /// <summary>顶部现金栏的图标位置，钞票飞行动画的落点。</summary>
        public RectTransform CashTarget
        {
            get
            {
                Transform cashRoot = transform.Find("Cash");
                if (cashRoot != null)
                {
                    Transform icon = cashRoot.Find("Icon");
                    if (icon is RectTransform iconRt)
                    {
                        return iconRt;
                    }
                    return (RectTransform)cashRoot;
                }
                return _cashText != null ? _cashText.rectTransform : (RectTransform)transform;
            }
        }

        public void RefreshLevel(GameSession session)
        {
            // LevelBar 遵从文档第3条: 实际玩家等级 + 到下一级的合成进度; LevelBadge/Target 遵从 8.1 提现等级映射.
            LevelDisplayInfo display = session.GetLevelDisplay();
            if (_levelFill != null) _levelFill.fillAmount = (float)session.Levels.ProgressToNextLevel;
            if (_levelText != null) _levelText.text = "Level " + session.Levels.Level;
            bool isTargetBigLevel = display.Level >= display.TargetLevel;
            ApplyLevelBoardRule(display.Level == 1, isTargetBigLevel, display.Level.ToString());
            if (_levelTargetText.Length > 1 && _levelTargetText[1] != null) _levelTargetText[1].text = display.TargetLevel.ToString();
            ApplyLittleProgress(HudSnapshotMapper.FormatLittleProgress(display), display.SubLevelCount > 1, isTargetBigLevel);
        }

        private RectTransform _littleBgRect;
        private bool _littlePlacementCached;
        private Transform _littleOriginalParent;
        private Transform _littleBgOriginalParent;
        private Vector2 _littleOriginalAnchoredPos;
        private Vector2 _littleBgOriginalAnchoredPos;

        private void ApplyLittleProgress(string text, bool visible, bool moveUnderTarget)
        {
            if (_littleText == null)
            {
                _littleText = FindOptional<Text>("LevelBoard/LevelBadge/LittleText");
            }

            if (_littleBgRect == null && _littleText != null && _littleText.transform.parent != null)
            {
                Transform parent = _littleText.transform.parent;
                foreach (Transform child in parent)
                {
                    if (child != _littleText.transform && child.name.StartsWith("LittleText") && child.GetComponent<Image>() != null)
                    {
                        _littleBgRect = (RectTransform)child;
                        break;
                    }
                }
            }

            if (_littleBgRect == null)
            {
                Transform fallback = transform.Find("LevelBoard/LevelBadge/Image (1)");
                if (fallback != null) _littleBgRect = (RectTransform)fallback;
            }

            if (_littleText != null)
            {
                _littleText.text = text ?? string.Empty;
                _littleText.gameObject.SetActive(visible);
            }
            if (_littleBgRect != null)
            {
                _littleBgRect.gameObject.SetActive(visible);
            }

            if (_littleText == null || _littleBgRect == null)
            {
                return;
            }

            RectTransform textRect = (RectTransform)_littleText.transform;
            if (!_littlePlacementCached)
            {
                _littlePlacementCached = true;
                _littleOriginalParent = textRect.parent;
                _littleOriginalAnchoredPos = textRect.anchoredPosition;
                _littleBgOriginalParent = _littleBgRect.parent;
                _littleBgOriginalAnchoredPos = _littleBgRect.anchoredPosition;
            }

            var badgeRt = transform.Find("LevelBoard/LevelBadge") as RectTransform;
            var targetRt = transform.Find("LevelBoard/LevelTarget") as RectTransform;
            var boardRt = badgeRt != null ? badgeRt.parent as RectTransform : null;
            PlaceLittleNode(_littleBgRect, _littleBgOriginalParent, _littleBgOriginalAnchoredPos, boardRt, badgeRt, targetRt, moveUnderTarget);
            PlaceLittleNode(textRect, _littleOriginalParent, _littleOriginalAnchoredPos, boardRt, badgeRt, targetRt, moveUnderTarget);
            textRect.SetAsLastSibling();
        }

        private static void PlaceLittleNode(RectTransform rt, Transform originalParent, Vector2 originalPos, RectTransform boardRt, RectTransform badgeRt, RectTransform targetRt, bool moveUnderTarget)
        {
            rt.SetParent(originalParent, false);
            rt.anchoredPosition = originalPos;
            if (moveUnderTarget && boardRt != null && badgeRt != null && targetRt != null)
            {
                Vector3 localInBoard = boardRt.InverseTransformPoint(rt.position);
                float badgeCenterX = boardRt.InverseTransformPoint(badgeRt.TransformPoint(new Vector3((0.5f - badgeRt.pivot.x) * badgeRt.rect.width, 0f, 0f))).x;
                float targetCenterX = boardRt.InverseTransformPoint(targetRt.TransformPoint(new Vector3((0.5f - targetRt.pivot.x) * targetRt.rect.width, 0f, 0f))).x;
                localInBoard.x += targetCenterX - badgeCenterX;
                rt.position = boardRt.TransformPoint(localInBoard);
                rt.SetParent(targetRt, true);
            }
        }

        public void RefreshWithdraw(GameSession session)
        {
            WithdrawController withdraw = session.Withdraw;
            bool ready = withdraw.IsStageRequirementMet && withdraw.Stage != WithdrawStage.Review;
            if (_withdrawText != null) _withdrawText.text = ready ? WithdrawCopy.WithdrawNow : "Withdraw";
            if (_withdrawDot != null) _withdrawDot.enabled = ready;

            ApplyProgressBubble(withdraw, session.GetLevelDisplay());
        }

        /// <summary>主界面 Bubble 只在可提现（Withdraw Now）时显示，其余阶段隐藏。</summary>
        private void ApplyProgressBubble(WithdrawController withdraw, in LevelDisplayInfo display)
        {
            bool withdrawReady = withdraw.IsStageRequirementMet && withdraw.Stage != WithdrawStage.Review;
            WithdrawCopy.BubbleState state = withdrawReady
                ? new WithdrawCopy.BubbleState(true, WithdrawCopy.WithdrawNow, string.Empty)
                : new WithdrawCopy.BubbleState(false, string.Empty, string.Empty);
            _lastBubbleState = state;

            // Re-show on stage changes and on entering/leaving Withdraw Now; counter ticks alone don't reset the timer.
            bool stageReady = state.Visible && state.Line1 == WithdrawCopy.WithdrawNow;
            string signature = withdraw.Stage + "|" + stageReady;
            bool sigChanged = signature != _progressBubbleSignature;
            if (sigChanged) _progressBubbleSignature = signature;

            if (state.Visible && !_targetingOverlay)
            {
                UpdateProgressBubbleTexts(state);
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

        private void UpdateProgressBubbleTexts(WithdrawCopy.BubbleState state)
        {
            const string GreenOpen = "<color=#5CC21F>";
            string line1 = GreenOpen + state.Line1 + "</color>";
            if (_bubbleLines.Length > 1 && _bubbleLines[0] != null && _bubbleLines[1] != null)
            {
                _bubbleLines[0].supportRichText = true;
                _bubbleLines[0].text = line1;
                _bubbleLines[1].text = state.Line2;
            }
            else if (_bubbleLines.Length >= 1 && _bubbleLines[0] != null)
            {
                Text label = _bubbleLines[0];
                label.supportRichText = true;
                label.text = string.IsNullOrEmpty(state.Line2) ? line1 : line1 + "\n" + state.Line2;
            }
        }

        /// <summary>合成链展示: coloured icon when unlocked, orange silhouette when not. CupReward 子项内只换图和金额，位置交给分段布局组件；旧的静态 Chain/IconXX 布局才由本方法摆位置。</summary>
        public void RefreshChain(GameSession session)
        {
            int count = Mathf.Min(ChainTiers, _chainIcons.Length);
            for (int i = 0; i < count; i++)
            {
                int tier = i + 1;
                Image icon = _chainIcons[i];
                Sprite sprite = _art.CupIcon(tier, session.Chain.IsUnlocked(tier));
                double reward = session.Config.Merge.GetTierReward(tier);
                bool rewarded = reward > 0d;
                GameObject textBgObj = _chainTextBgObjects != null && i < _chainTextBgObjects.Length ? _chainTextBgObjects[i] : null;
                GameObject textObj = _chainTextLabelObjects != null && i < _chainTextLabelObjects.Length ? _chainTextLabelObjects[i] : null;

                if (!_chainLegacyRows)
                {
                    if (icon != null && sprite != null) icon.sprite = sprite;
                    Text label = _chainRewardTexts[i];
                    if (label != null) label.text = rewarded ? WithdrawCopy.FormatCash(reward) : string.Empty;
                    if (textBgObj != null) textBgObj.SetActive(rewarded);
                    if (textObj != null) textObj.SetActive(rewarded);
                    continue;
                }

                if (icon != null && sprite != null)
                {
                    Vector2 size = UiKit.Size(sprite);
                    bool firstRow = tier <= ChainColumns;
                    float bottom = firstRow ? ChainRow1Bottom : ChainRow2Bottom;
                    if (!firstRow)
                    {
                        size *= ChainRow2Height / size.y;
                    }

                    UiKit.Place(icon, ChainCenterX(tier) - size.x * 0.5f, bottom - size.y, size.x, size.y);
                    icon.sprite = sprite;
                }

                if (textBgObj != null) textBgObj.SetActive(rewarded);
                if (textObj != null) textObj.SetActive(rewarded);
                Text pillText = _chainRewardTexts[i];
                if (pillText != null) pillText.text = rewarded ? WithdrawCopy.FormatCash(reward) : string.Empty;
            }
        }

        private static float ChainCenterX(int tier)
        {
            int column = (tier - 1) % ChainColumns;
            return ChainFirstX + (ChainLastX - ChainFirstX) * column / (ChainColumns - 1);
        }

        public void RefreshItems(GameSession session, BoardController board)
        {
            for (int i = 0; i < ItemTypes.Count && i < _itemSlots.Length; i++)
            {
                int count = session.Inventory.GetCount(ItemTypes.All[i]);
                bool empty = count <= 0;
                if (_itemCounts[i] != null) _itemCounts[i].gameObject.SetActive(!empty);
                if (_itemAdds[i] != null) _itemAdds[i].gameObject.SetActive(empty);
                if (_itemCountTexts[i] != null) _itemCountTexts[i].text = count.ToString();
                if (_itemIcons[i] != null) _itemIcons[i].color = Color.white;
            }
        }

        public void RefreshNext(GameSession session)
        {
            if (_nextCup == null) return;
            int next = session.Dispenser.NextTier;
            _nextCup.sprite = next > 0 ? _art.Cup(next) : null;
        }

        /// <summary>Items being targeted or an armed bomb glow so the player sees the pending action.</summary>
        public void UpdateHighlight(BoardController board)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f);
            for (int i = 0; i < ItemTypes.Count && i < _itemFrames.Length; i++)
            {
                if (_itemFrames[i] == null) continue;
                ItemType type = ItemTypes.All[i];
                bool active = board.TargetingItem == type || (type == ItemType.Bomb && board.IsBombArmed);
                _itemFrames[i].color = active ? Color.Lerp(UiKit.Gold, Color.white, pulse) : Color.white;
            }
        }

        /// <summary>回到主界面（开局弹窗关闭等）时让 Bubble 从右侧滑入展示一次。</summary>
        public void ShowProgressBubbleAgain()
        {
            if (!_lastBubbleState.Visible || _targetingOverlay) return;
            if (_bubblePhase == BubbleSlidePhase.Visible)
            {
                _progressBubbleHideAt = Time.realtimeSinceStartup + Mathf.Max(0.5f, _progressBubbleSeconds);
            }

            StartBubbleSlideIn();
        }

        private void StartBubbleSlideIn()
        {
            if (_bubbleRt == null) return;
            EnsureBubbleRestPos();
            if (_bubblePhase == BubbleSlidePhase.SlidingIn || _bubblePhase == BubbleSlidePhase.Visible) return;

            _slideFromPos = _bubblePhase == BubbleSlidePhase.SlidingOut && _bubbleRt.gameObject.activeSelf
                ? _bubbleRt.anchoredPosition
                : OffscreenBubblePos;
            _slideToPos = _bubbleRestAnchoredPos;
            _bubbleAnimStart = Time.realtimeSinceStartup;
            _bubblePhase = BubbleSlidePhase.SlidingIn;
            _bubbleRt.gameObject.SetActive(true);
        }

        private void StartBubbleSlideOut()
        {
            if (_bubbleRt == null || _bubblePhase == BubbleSlidePhase.Hidden) return;
            EnsureBubbleRestPos();
            if (!_bubbleRt.gameObject.activeSelf)
            {
                _bubblePhase = BubbleSlidePhase.Hidden;
                return;
            }

            _slideFromPos = _bubbleRt.anchoredPosition;
            _slideToPos = OffscreenBubblePos;
            _bubbleAnimStart = Time.realtimeSinceStartup;
            _bubblePhase = BubbleSlidePhase.SlidingOut;
        }

        private void SnapHideProgressBubble()
        {
            _bubblePhase = BubbleSlidePhase.Hidden;
            if (_bubbleRt == null) return;
            EnsureBubbleRestPos();
            _bubbleRt.anchoredPosition = _bubbleRestAnchoredPos;
            _bubbleRt.gameObject.SetActive(false);
        }

        private void EnsureBubbleRestPos()
        {
            if (_bubbleRestCached || _bubbleRt == null) return;
            _bubbleRestAnchoredPos = _bubbleRt.anchoredPosition;
            _bubbleRestCached = true;
        }

        private void TickBubbleSlide()
        {
            if (_bubbleRt == null) return;
            float now = Time.realtimeSinceStartup;
            switch (_bubblePhase)
            {
                case BubbleSlidePhase.SlidingIn:
                    float inT = Mathf.Clamp01((now - _bubbleAnimStart) / Mathf.Max(0.05f, _bubbleSlideInSeconds));
                    _bubbleRt.anchoredPosition = Vector2.LerpUnclamped(_slideFromPos, _slideToPos, BubbleEaseOutBack(inT));
                    if (inT >= 1f)
                    {
                        _bubbleRt.anchoredPosition = _slideToPos;
                        _bubblePhase = BubbleSlidePhase.Visible;
                        _progressBubbleHideAt = now + Mathf.Max(0.5f, _progressBubbleSeconds);
                    }
                    break;

                case BubbleSlidePhase.Visible:
                    if (now >= _progressBubbleHideAt) StartBubbleSlideOut();
                    break;

                case BubbleSlidePhase.SlidingOut:
                    float outT = Mathf.Clamp01((now - _bubbleAnimStart) / Mathf.Max(0.05f, _bubbleSlideOutSeconds));
                    _bubbleRt.anchoredPosition = Vector2.LerpUnclamped(_slideFromPos, _slideToPos, BubbleEaseInBack(outT));
                    if (outT >= 1f) SnapHideProgressBubble();
                    break;
            }
        }

        private static float BubbleEaseOutBack(float progress)
        {
            float back = progress - 1f;
            return 1f + 2.70158f * back * back * back + 1.70158f * back * back;
        }

        private static float BubbleEaseInBack(float progress)
        {
            return 2.70158f * progress * progress * progress - 1.70158f * progress * progress;
        }

        public void UpdateToast()
        {
            TickBubbleSlide();

            if (!_bubbleShown)
            {
                return;
            }

            float now = Time.unscaledTime;
            if (now < _toastUntil)
            {
                return;
            }

            if (!string.IsNullOrEmpty(_hint))
            {
                // The toast gives way to the standing targeting hint.
                if (!float.IsPositiveInfinity(_toastUntil))
                {
                    SetBubbleText(_hint);
                    _toastUntil = float.PositiveInfinity;
                }

                return;
            }

            _fade = Mathf.Max(0f, _fade - Time.unscaledDeltaTime / 0.4f);
            SetBubbleAlpha(_fade);
        }

        /// <summary>普通 toast 提醒已按反馈隐藏，只保留锤子/升级蒙层上的提示（ShowTargetingHint）。</summary>
        public void Toast(string message)
        {
        }

        /// <summary>在道具蒙层的提示条上临时显示一条提示，到期后自动恢复原来的瞄准提示文案。</summary>
        public void ShowTargetingNotice(string message, float seconds = 2f)
        {
            if (string.IsNullOrEmpty(message))
            {
                return;
            }

            _toastUntil = Time.unscaledTime + Mathf.Max(0.5f, seconds);
            _fade = 1f;
            SetBubbleText(message);
            SetBubbleAlpha(1f);
        }

        /// <summary>Standing hint in the bubble while an item waits for a target (教学 mockups); null or empty hides it.</summary>
        public void ShowTargetingHint(string hint)
        {
            _hint = hint ?? string.Empty;
            if (string.IsNullOrEmpty(_hint))
            {
                _toastUntil = float.NegativeInfinity;
                _fade = 0f;
                SetBubbleAlpha(0f);
                return;
            }

            _toastUntil = float.PositiveInfinity;
            _fade = 1f;
            SetBubbleText(_hint);
            SetBubbleAlpha(1f);
        }

        private void SetBubbleText(string message)
        {
            _bubbleShown = !string.IsNullOrEmpty(message);
            if (_toastText != null) _toastText.text = message ?? string.Empty;
        }

        private void SetBubbleAlpha(float alpha)
        {
            _bubbleShown = alpha > 0.01f;
            if (_toastBackground != null)
            {
                Color background = _toastBackground.color;
                background.a = alpha;
                _toastBackground.color = background;
            }

            if (_toastText != null)
            {
                Color text = _toastText.color;
                text.a = alpha;
                _toastText.color = text;
            }
        }
    }
}
