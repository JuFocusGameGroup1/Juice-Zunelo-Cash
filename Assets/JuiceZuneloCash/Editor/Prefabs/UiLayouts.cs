using JuiceZuneloCash.Core.Items;
using JuiceZuneloCash.Core.Withdraw;
using JuiceZuneloCash.Runtime.Art;
using JuiceZuneloCash.Runtime.UI;
using UnityEngine;
using UnityEngine.UI;

namespace JuiceZuneloCash.EditorTools
{
    /// <summary>
    /// Layouts of the UI prefabs, measured on the mockups in ~/Downloads/NEW2048 (design px of the
    /// 540×1080 artboard). Each method builds one prefab's hierarchy in memory and resolves the
    /// view's references; UiPrefabBuilder saves the result under Assets/JuiceZuneloCash/UI. Once a
    /// prefab exists it is the source of truth — edit it in the editor, don't regenerate it.
    /// </summary>
    public static class UiLayouts
    {
        private const float DesignWidth = 540f;
        private const float DesignHeight = 1080f;

        /// <summary>Font size whose capitals are <paramref name="cap"/> design pixels tall.</summary>
        private static int Cap(float cap)
        {
            return UiKit.SizeForCap(cap);
        }

        private static readonly Vector2 ThinOutline = new Vector2(1.2f, -1.2f);
        private static readonly Vector2 BoldOutline = new Vector2(1.4f, -1.4f);

        // ---- HUD -----------------------------------------------------------------------------

        public static GameObject GameScreen(GameArt art)
        {
            RectTransform root = UiBuilder.Fill("GameScreen", null);
            var view = root.gameObject.AddComponent<GameScreen>();

            // 金额图标（点击进入提现界面）: money pile over the left end of the pill.
            RectTransform cash = (RectTransform)UiBuilder.HitArea("Cash", root, 22f, 30f, 193f, 40f).transform;
            UiBuilder.Pic("Pill", cash, art.Get("moneybg"), 28f, 6f, 164.5f, 30.6f);
            UiBuilder.Pic("Icon", cash, art.Get(GameArt.CashIcon), 0f, 0f);
            UiBuilder.TxtIn("Amount", cash, "$0", Cap(14f), TextAnchor.MiddleCenter, UiKit.CashOrange, FontStyle.Bold, 54f, 1.5f, 132f, 40f).BestFit(13, Cap(14f));

            // Withdraw 按钮（文案随阶段变化）; the red badge marks a stage that is ready to advance.
            Button withdraw = UiBuilder.ButtonBg("Withdraw", root, art.Get(GameArt.ButtonWithdraw), 211f, 26f, 116f, 51f);
            UiBuilder.BtnLabel(withdraw, "Withdraw", Cap(15f), 4f, 0f, 108f, 51f, UiKit.Paper, UiKit.OutlineGreen).BestFit(12, Cap(15f));
            UiBuilder.Pic("RedDot", withdraw.transform, art.Get("frm_reddot"), 88f, -6f).enabled = false;

            // 当前等级 + 升级进度: the level tab over its track, filled by bar_level_1.
            UiBuilder.Pic("LevelBar", root, art.Get("bar_level"), 156f, 90.5f, 171f, 43.9f);
            Image fill = UiBuilder.Pic("LevelProgress", root, art.Get("bar_level_1"), 158.8f, 115f, 164.3f, 17.2f);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = 0;
            fill.fillAmount = 1f;
            UiBuilder.TxtIn("LevelText", root, "Level 1", Cap(13.5f), TextAnchor.MiddleCenter, UiKit.Ink, FontStyle.Bold, 174.9f, 78f, 132.6f, 47f).BestFit(13, Cap(13.5f));

            // 等级簇: star coin » current level » target level.
            UiBuilder.Pic("LevelPill", root, art.Get(GameArt.LevelPill), 331f, 18.5f, 197f, 57f);
            UiBuilder.Pic("StarCoin", root, art.Get(GameArt.StarCoin), 337.5f, 37.5f);
            Chevrons(root, art, "ChevronA", 373.5f, 48.5f);
            RectTransform levelBadge = UiBuilder.Pic("LevelBadge", root, art.Get(GameArt.LevelBadge), 403f, 36f).rectTransform;
            UiBuilder.Lines("Text", levelBadge, new[] { "Lv", "1" }, Cap(9.5f), UiKit.Paper, FontStyle.Bold, 0f, 2.5f, 35f, 12f);
            Chevrons(root, art, "ChevronB", 447.5f, 48.5f);
            RectTransform levelTarget = UiBuilder.Pic("LevelTarget", root, art.Get(GameArt.LevelTargetBadge), 479f, 17f).rectTransform;
            UiBuilder.Lines("Text", levelTarget, new[] { "Lv", "8" }, Cap(9.5f), UiKit.Paper, FontStyle.Bold, 0f, 21.5f, 39f, 12f);

            // Stage bubble: remaining levels / minutes / cash "to withdraw all".
            RectTransform bubble = UiBuilder.Pic("Bubble", root, art.Get(GameArt.LevelPill), 325.5f, 89f).rectTransform;
            foreach (Text line in UiBuilder.Lines("Text", bubble, new[] { string.Empty, string.Empty }, Cap(13f), UiKit.Ink, FontStyle.Bold, 7.5f, 7.5f, 190f, 14.5f))
            {
                line.BestFit(12, Cap(13f));
            }

            // 合成链展示: tiers 1–8 on the tray's first row, the rewarded tiers 9–16 with 金额标注 below.
            UiBuilder.Pic("ChainTray", root, art.Get(GameArt.ChainTray), 38f, 143f);
            RectTransform chain = UiBuilder.Group("Chain", root);
            for (int tier = 1; tier <= 16; tier++)
            {
                Sprite sprite = art.CupIcon(tier, true) ?? art.CupIcon(tier, false);
                Vector2 size = sprite != null ? UiKit.Size(sprite) : new Vector2(20f, 20f);
                bool firstRow = tier <= 8;
                float bottom = firstRow ? 167f : 214f;
                if (!firstRow)
                {
                    size *= 40f / size.y;
                }

                UiBuilder.Pic("Icon" + tier.ToString("00"), chain, sprite, ChainCenterX(tier) - size.x * 0.5f, bottom - size.y, size.x, size.y);
                if (!firstRow)
                {
                    RectTransform reward = UiBuilder.Pic("Reward" + tier.ToString("00"), chain, art.Get("frm_money"), ChainCenterX(tier) - 13.5f, 215.5f).rectTransform;
                    UiBuilder.TxtIn("Text", reward, "$0", Cap(8f), TextAnchor.MiddleCenter, UiKit.Ink, FontStyle.Bold, 0f, 0f, 27f, 14f);
                }
            }

            // 下次发放元素预览
            UiBuilder.Pic("NextFrame", root, art.Get("frm_next"), 17f, 915f);
            UiBuilder.PicFitted("NextCup", root, art.Cup(3), 25f, 919f, 81f, 50f);
            UiBuilder.TxtIn("NextLabel", root, "Next", Cap(14f), TextAnchor.MiddleCenter, UiKit.Ink, FontStyle.Bold, 17f, 963f, 97f, 34f);

            // 道具: each slot's bottom-right corner shows the count, or a "+" offering a refill when empty.
            RectTransform items = UiBuilder.Group("Items", root);
            for (int i = 0; i < ItemTypes.Count; i++)
            {
                const float slotSize = 65f;
                RectTransform slot = (RectTransform)UiBuilder.ButtonBg("Item" + i, items, art.Get("frm_Props"), 134.5f + i * 112f, 922f, slotSize, slotSize).transform;
                Sprite icon = art.ItemIcon(i);
                Vector2 iconSize = icon != null ? UiKit.Size(icon) : Vector2.zero;
                UiBuilder.Pic("Icon", slot, icon, (slotSize - iconSize.x) * 0.5f, (slotSize - iconSize.y) * 0.5f);
                RectTransform count = UiBuilder.Rect("Count", slot, 43.5f, 42.5f, 28f, 28f);
                UiBuilder.PicOn("Count", count, art.Get("frm_reddot"));
                UiBuilder.TxtIn("Text", count, "1", Cap(11f), TextAnchor.MiddleCenter, UiKit.Paper, FontStyle.Bold, 0f, 0f, 28f, 28f)
                    .Outlined(UiKit.OutlineBrown, new Vector2(1f, -1f));
                UiBuilder.ButtonBg("Add", slot, art.Get(GameArt.ButtonAdd), 46f, 39.5f, 30f, 30f).gameObject.SetActive(false);
            }

            // 设置入口
            UiBuilder.ButtonBg("Settings", root, art.Get(GameArt.IconSetting), 454f, 922f, 56f, 56.5f);

            // Toast / targeting hint bubble above the 发放区 (教学 mockups); hidden until used.
            RectTransform toast = UiBuilder.Pic("Toast", root, art.Get(GameArt.BarTips), 54f, 755.5f).rectTransform;
            toast.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0f);
            UiBuilder.TxtIn("Text", toast, string.Empty, Cap(13f), TextAnchor.MiddleCenter, new Color(UiKit.Blue.r, UiKit.Blue.g, UiKit.Blue.b, 0f), FontStyle.Bold, 16f, 6f, 410f, 83f)
                .LinePitch(16f);

            view.CollectReferences();
            return root.gameObject;
        }

        private static float ChainCenterX(int tier)
        {
            const int columns = 8;
            return 88f + (450.5f - 88f) * ((tier - 1) % columns) / (columns - 1);
        }

        /// <summary>Three chevrons (jiantou) pointing right, as in the mockup's "Lv 99 ››› Lv 1000".</summary>
        private static void Chevrons(Transform parent, GameArt art, string prefix, float x, float y)
        {
            for (int i = 0; i < 3; i++)
            {
                UiBuilder.Pic(prefix + i, parent, art.Get(GameArt.Chevron), x + 6.3f * i, y, 7f, 11.7f);
            }
        }

        // ---- Floating pieces -------------------------------------------------------------------

        /// <summary>"This one?" + Yes at a tapped cup (教程2). Inactive in the prefab.</summary>
        public static GameObject TargetBubble(GameArt art)
        {
            RectTransform root = UiBuilder.Rect("TargetBubble", null, 0f, 0f, 159f, 125f);
            var view = root.gameObject.AddComponent<TargetBubble>();
            root.gameObject.AddComponent<Image>().sprite = art.Get(GameArt.BubbleSpeech);
            UiBuilder.TxtIn("Text", root, "This one ?", Cap(13f), TextAnchor.MiddleCenter, UiKit.Ink, FontStyle.Bold, 0f, 8f, 159f, 44f);
            Button yes = UiBuilder.ButtonBg("Yes", root, art.Get(GameArt.ButtonYes), 30f, 55f, 101f, 43f);
            UiBuilder.BtnLabel(yes, "Yes", Cap(12f), 0f, 0f, 101f, 43f, UiKit.Paper, UiKit.OutlineGreen);
            view.CollectReferences();
            root.gameObject.SetActive(false);
            return root.gameObject;
        }

        /// <summary>One 提取记录 row of the withdraw screen.</summary>
        public static GameObject HistoryRow(GameArt art)
        {
            RectTransform root = UiBuilder.Rect("HistoryRow", null, 0f, 0f, 464f, 91f);
            var view = root.gameObject.AddComponent<HistoryRow>();
            root.gameObject.AddComponent<Image>().sprite = art.Get(GameArt.RowRecord);
            UiBuilder.TxtIn("When", root, string.Empty, Cap(9.5f), TextAnchor.MiddleLeft, UiKit.Ink, FontStyle.Bold, 24f, 12f, 150f, 30f);
            UiBuilder.TxtIn("Amount", root, string.Empty, Cap(11f), TextAnchor.MiddleLeft, UiKit.Ink, FontStyle.Bold, 24f, 44f, 150f, 34f);
            // Short status only; the Resubmit button next to it says the rest.
            UiBuilder.TxtIn("Status", root, string.Empty, Cap(9.5f), TextAnchor.MiddleLeft, UiKit.InkLight, FontStyle.Normal, 174f, 10f, 172f, 71f);
            Button resubmit = UiBuilder.ButtonBg("Resubmit", root, art.Get(GameArt.ButtonYes), 354f, 22f, 96f, 47f);
            UiBuilder.BtnLabel(resubmit, "Resubmit", Cap(9.5f), 0f, 0f, 96f, 47f).BestFit(12, Cap(9.5f));
            view.CollectReferences();
            return root.gameObject;
        }

        /// <summary>启动画面 (Loading1 mockup).</summary>
        public static GameObject SplashScreen(GameArt art)
        {
            RectTransform root = UiBuilder.Fill("SplashScreen", null);
            root.gameObject.AddComponent<CanvasGroup>();
            Image background = root.gameObject.AddComponent<Image>();
            background.sprite = art.Get(GameArt.LoadingBackground);
            background.raycastTarget = true;
            var view = root.gameObject.AddComponent<SplashScreen>();

            UiBuilder.Pic("Logo", root, art.Get(GameArt.Logo), 98f, 314f);
            RectTransform bar = UiBuilder.Group("Bar", root);
            UiBuilder.Pic("Background", bar, art.Get("bg_barloading"), 127f, 926f, 286f, 70f);
            Image fill = UiBuilder.Pic("Fill", bar, art.Get("bar_loading"), 133f, 931f, 274f, 60f);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = 0;
            fill.fillAmount = 0f;

            // Consent row: checkbox, then white copy with two yellow underlined links, shrunk to fit as a whole.
            const float left = 46f;
            const float width = 470f;
            const float height = 36f;
            Color linkYellow = new Color(0.95f, 0.72f, 0.26f);
            string[] parts = { "I have read and acknowledged ", "Privacy Policy", " and ", "Terms of Use" };
            bool[] links = { false, true, false, true };

            RectTransform row = UiBuilder.Rect("Consent", root, 16.5f, 1023f, left + width, height);
            UiBuilder.ButtonBg("Checkbox", row, art.Get(GameArt.Checkbox), 0f, 3f, 31f, 30.5f);
            UiBuilder.Pic("CheckMark", row, art.Get(GameArt.CheckMark), -2f, 0f);

            var texts = new Text[parts.Length];
            int size = Cap(13f);
            float total;
            do
            {
                total = 0f;
                for (int i = 0; i < parts.Length; i++)
                {
                    if (texts[i] == null)
                    {
                        texts[i] = UiBuilder.TxtIn("Part" + i, row, parts[i], size, TextAnchor.MiddleLeft, links[i] ? linkYellow : UiKit.Paper, FontStyle.Bold, left, 0f, width, height);
                        texts[i].Outlined(UiKit.OutlineBrown, new Vector2(1f, -1f));
                    }

                    texts[i].fontSize = size;
                    total += texts[i].preferredWidth;
                }

                size--;
            }
            while (total > width && size > 10);

            float x = left;
            for (int i = 0; i < texts.Length; i++)
            {
                float textWidth = texts[i].preferredWidth;
                RectTransform rect = texts[i].rectTransform;
                rect.anchoredPosition = new Vector2(x, rect.anchoredPosition.y);
                rect.sizeDelta = new Vector2(textWidth + 2f, height);
                if (links[i])
                {
                    UiBuilder.Block("Underline" + i, row, x, 27f, textWidth, 2f, linkYellow);
                }

                x += textWidth + 2f;
            }

            view.CollectReferences();
            return root.gameObject;
        }

        // ---- Withdraw screen ------------------------------------------------------------------

        /// <summary>提现界面: balance, stage title, goal, progress, the stage's action, the 提现方式 form and 提取记录.</summary>
        public static GameObject WithdrawScreen(GameArt art)
        {
            RectTransform root = UiBuilder.Fill("WithdrawScreen", null);
            Image background = root.gameObject.AddComponent<Image>();
            background.sprite = art.Get(GameArt.GameBackground);
            background.raycastTarget = true;
            var view = root.gameObject.AddComponent<WithdrawScreen>();

            UiBuilder.ButtonBg("Close", root, art.Get(GameArt.ButtonClose), 14f, 14f, 56f, 56f);
            UiBuilder.Pic("BalanceBackground", root, art.Get("moneybg"), 165f, 22f, 210f, 39f);
            UiBuilder.TxtIn("Balance", root, string.Empty, 24f, TextAnchor.MiddleCenter, UiKit.Ink, FontStyle.Bold, 165f, 22f, 210f, 39f);

            // 提现栏标题随阶段
            UiBuilder.Pic("TitleBanner", root, art.Get(GameArt.BannerTitleTips), 56f, 72f, 428f, 139f);
            UiBuilder.TxtIn("Title", root, string.Empty, 26f, TextAnchor.MiddleCenter, UiKit.Ink, FontStyle.Bold, 76f, 136f, 388f, 46f);
            UiBuilder.Pic("DescriptionBackground", root, art.Get(GameArt.BarTips), 49f, 230f, 442f, 95f);
            UiBuilder.TxtIn("Description", root, string.Empty, 17f, TextAnchor.MiddleCenter, UiKit.Ink, FontStyle.Normal, 75f, 238f, 390f, 79f);
            UiBuilder.Pic("BarBackground", root, art.Get("bg_barloading"), 138f, 342f, 264f, 70f);
            Image fill = UiBuilder.Pic("BarFill", root, art.Get("bar_loading"), 150f, 356f, 240f, 43f);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = 0;
            UiBuilder.TxtIn("BarText", root, string.Empty, 17f, TextAnchor.MiddleCenter, UiKit.Paper, FontStyle.Bold, 150f, 356f, 240f, 43f)
                .Outlined(UiKit.OutlineBrown, ThinOutline);
            UiBuilder.TxtIn("Detail", root, string.Empty, Cap(10f), TextAnchor.MiddleCenter, UiKit.Paper, FontStyle.Normal, 50f, 418f, 440f, 70f)
                .Outlined(UiKit.OutlineBrown, new Vector2(1f, -1f));

            // The stage's action; only one of the three is visible at a time (WithdrawScreen.Refresh decides).
            RectTransform actions = UiBuilder.Group("Actions", root);
            UiBuilder.TxtIn("FormHint", actions, "Fill in your withdraw method to continue.", 16f, TextAnchor.MiddleCenter, UiKit.Paper, FontStyle.Bold, 70f, 494f, 400f, 30f)
                .Outlined(UiKit.OutlineBrown, new Vector2(1f, -1f));
            Button withdrawNow = CommonBtn(actions, "WithdrawNow", GameButtonTexture.Claim, false, 119f, 520f);
            CommonLabel(withdrawNow, WithdrawCopy.WithdrawNow, 26f, TextAnchor.MiddleCenter, UiKit.OutlineBrown);
            Button watchAd = CommonBtn(actions, "WatchAd", GameButtonTexture.Claim, true, 119f, 520f);
            Transform watchIcon = watchAd.transform.Find("Icon");
            if (watchIcon != null)
            {
                RectTransform irt = (RectTransform)watchIcon;
                irt.anchorMin = new Vector2(0f, 1f); irt.anchorMax = new Vector2(0f, 1f); irt.pivot = new Vector2(0f, 1f);
                irt.anchoredPosition = new Vector2(74f, -23f); irt.sizeDelta = new Vector2(34f, 34f);
            }
            Text watchLabel = CommonLabel(watchAd, "Video  -0 min", 21f, TextAnchor.MiddleLeft, UiKit.OutlineBrown);
            if (watchLabel != null) watchLabel.rectTransform.sizeDelta = new Vector2(170f, 80f);

            // 提现方式 form
            RectTransform form = UiBuilder.Group("MethodForm", root);
            Sprite rowBackground = art.Get(GameArt.RowLink);
            UiBuilder.Input("MethodType", form, rowBackground, "Method (e.g. PayPal)", 86f, 500f, 368f, 79f, UiKit.Ink);
            UiBuilder.Input("AccountName", form, rowBackground, "Account name", 86f, 586f, 368f, 79f, UiKit.Ink);
            UiBuilder.Input("AccountNumber", form, rowBackground, "Account number / e-mail", 86f, 672f, 368f, 79f, UiKit.Ink);
            Button save = UiBuilder.ButtonBg("Save", form, art.Get(GameArt.ButtonYes), 194f, 776f, 152f, 65f);
            UiBuilder.BtnLabel(save, "Save", 22f, 0f, 0f, 152f, 65f);

            // 提取记录: rows are HistoryRow.prefab instances parented here at run time.
            RectTransform history = UiBuilder.Group("History", root);
            UiBuilder.TxtIn("Title", history, "Withdrawal records", 20f, TextAnchor.MiddleCenter, UiKit.Paper, FontStyle.Bold, 170f, 476f, 200f, 34f)
                .Outlined(UiKit.OutlineBrown, ThinOutline);
            UiBuilder.TxtIn("Empty", history, "No withdrawals yet.", 16f, TextAnchor.MiddleCenter, UiKit.Paper, FontStyle.Bold, 70f, 530f, 400f, 40f)
                .Outlined(UiKit.OutlineBrown, new Vector2(1f, -1f));

            UiBuilder.TxtIn("Hint", root, string.Empty, 15f, TextAnchor.MiddleCenter, UiKit.Paper, FontStyle.Bold, 40f, 1000f, 460f, 40f)
                .Outlined(UiKit.OutlineBrown, ThinOutline);

            view.CollectReferences();
            root.gameObject.SetActive(false);
            return root.gameObject;
        }

        // ---- Debug panel ----------------------------------------------------------------------

        /// <summary>QA shortcuts: a DEBUG toggle on the HUD, a +1 merge button and nine index-wired shortcut buttons.</summary>
        public static GameObject DebugPanel()
        {
            RectTransform root = UiBuilder.Fill("DebugPanel", null);
            var view = root.gameObject.AddComponent<DebugPanel>();

            RectTransform toggle = UiBuilder.Rect("DebugToggle", root, 482f, 640f, 50f, 22f);
            Image toggleImage = toggle.gameObject.AddComponent<Image>();
            toggleImage.color = new Color(0f, 0f, 0f, 0.35f);
            toggleImage.raycastTarget = true;
            UiBuilder.TapTarget(toggleImage);
            UiBuilder.TxtIn("Label", toggle, "DEBUG", 12f, TextAnchor.MiddleCenter, UiKit.Paper, FontStyle.Bold, 0f, 0f, 50f, 22f);

            RectTransform panel = UiBuilder.Rect("Panel", root, 90f, 290f, 360f, 595f);
            Image background = panel.gameObject.AddComponent<Image>();
            background.color = new Color(0.1f, 0.1f, 0.14f, 0.96f);
            background.raycastTarget = true;
            UiBuilder.TxtIn("Title", panel, "Debug shortcuts", 20f, TextAnchor.MiddleCenter, UiKit.Paper, FontStyle.Bold, 0f, 12f, 360f, 30f);

            RectTransform mergeOneHost = UiBuilder.Rect("MergeOneButton", panel, 24f, 50f, 312f, 46f);
            Image mergeOneImage = mergeOneHost.gameObject.AddComponent<Image>();
            mergeOneImage.color = new Color(0.2f, 0.48f, 0.34f, 1f);
            mergeOneImage.raycastTarget = true;
            UiBuilder.TapTarget(mergeOneImage);
            UiBuilder.TxtIn("Label", mergeOneHost, "+1 merge", 16f, TextAnchor.MiddleCenter, UiKit.Paper, FontStyle.Bold, 8f, 0f, 296f, 46f);

            string[] labels =
            {
                "Ad fail chance: 0%", "+100 merges (tier 5)", "+$500 cash", "+10 min play time", "+8 days (ends review countdown)",
                "Give 5 of each item", "Complete review (server path)", "Reset save (new game)", "Close",
            };

            RectTransform buttons = UiBuilder.Group("Buttons", panel);
            buttons.anchoredPosition = new Vector2(0f, -58f);
            for (int i = 0; i < labels.Length; i++)
            {
                RectTransform host = UiBuilder.Rect("Button" + i, buttons, 24f, 52f + i * 54f, 312f, 46f);
                Image image = host.gameObject.AddComponent<Image>();
                image.color = i == labels.Length - 1 ? UiKit.Green : new Color(0.27f, 0.3f, 0.4f, 1f);
                image.raycastTarget = true;
                UiBuilder.TapTarget(image);
                UiBuilder.TxtIn("Label", host, labels[i], 16f, TextAnchor.MiddleCenter, UiKit.Paper, FontStyle.Bold, 8f, 0f, 296f, 46f);
            }

            view.CollectReferences();
            panel.gameObject.SetActive(false);
            return root.gameObject;
        }

        // ---- Transition -----------------------------------------------------------------------

        /// <summary>过渡界面: "Processing withdrawal..." with a four-row checklist (rows beyond a run's step count stay hidden).</summary>
        public static GameObject TransitionScreen(GameArt art)
        {
            var popup = Popup<TransitionScreen>("TransitionScreen", art, GameArt.FramePropTall, 34f, 214.5f, 472f, 651f, DimSoft);
            RectTransform frame = popup.Frame;

            UiBuilder.TxtIn("Title", frame, "Processing withdrawal...", 24f, TextAnchor.MiddleCenter, UiKit.Paper, FontStyle.Bold, 61.5f, -17.5f, 370f, 125f)
                .Outlined(UiKit.OutlineBrown, BoldOutline);

            RectTransform steps = UiBuilder.Group("Steps", frame);
            for (int i = 0; i < 4; i++)
            {
                RectTransform step = UiBuilder.Rect("Step" + i, steps, 30f, 150f + i * 30f, 412f, 28f);
                UiBuilder.Pic("Check", step, art.Get("finish"), 66f, 3f, 26f, 22f).enabled = false;
                UiBuilder.TxtIn("Text", step, string.Empty, 18f, TextAnchor.MiddleLeft, UiKit.Ink, FontStyle.Normal, 102f, 0f, 260f, 28f);
            }

            RectTransform bar = UiBuilder.Group("Bar", frame);
            UiBuilder.Pic("Background", bar, art.Get("bg_barloading"), 104f, 330f, 264f, 70f);
            Image fill = UiBuilder.Pic("Fill", bar, art.Get("bar_loading"), 116f, 344f, 240f, 43f);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = 0;
            fill.fillAmount = 0f;

            UiBuilder.TxtIn("Final", frame, string.Empty, 18f, TextAnchor.MiddleCenter, UiKit.Ink, FontStyle.Bold, 50f, 430f, 372f, 64f);
            Button proceed = UiBuilder.ButtonBg("Continue", frame, art.Get(GameArt.ButtonYes), 160f, 510f, 152f, 65f);
            UiBuilder.BtnLabel(proceed, "Continue", 20f, 0f, 0f, 152f, 65f);

            popup.View.CollectReferences();
            return popup.Root.gameObject;
        }

        // ---- Popups ----------------------------------------------------------------------------

        /// <summary>失败界面: "Continue ?" with Play On and Restart.</summary>
        public static GameObject FailPopup(GameArt art)
        {
            var popup = Popup<FailPopup>("FailPopup", art, GameArt.FramePropTall, 40.5f, 124f, 472f, 651f);
            RectTransform frame = popup.Frame;
            PlateTitle(frame, "Continue ?", 61.5f, 13.5f, 370f, 62.5f, 17f);
            UiBuilder.Pic("Loser", frame, art.Get(GameArt.LuckyChick), 111.5f, 114f);
            UiBuilder.Lines("Body", frame,
                new[] { "Don't lose your merge progress", "easily ! There's still a chance", "keep going !" },
                Cap(13f), UiKit.Ink, FontStyle.Bold, 10f, 359.5f, 452f, 24f);

            AdClaim(frame, art, "PlayOn", 86.5f, 447f, "Play On");
            Button restart = UiBuilder.ButtonBg("Restart", frame, art.Get(GameArt.ButtonRestart), 98.5f, 543f, 278f, 70f);
            UiBuilder.BtnLabel(restart, "Restart", Cap(15f), 0f, 0f, 278f, 70f, UiKit.Blue, UiKit.OutlineWhite);
            popup.View.CollectReferences();
            return popup.Root.gameObject;
        }

        /// <summary>重玩界面: "Restart ?" with ×, Yes and No. The mockup uses the tall frame 16% shorter, so it is squeezed vertically.</summary>
        public static GameObject RestartPopup(GameArt art)
        {
            var popup = Popup<RestartPopup>("RestartPopup", art, GameArt.FramePropTall, 36.6f, 178.5f, 472f, 651f * 0.84f);
            RectTransform frame = popup.Frame;
            PlateTitle(frame, "Restart?", 61.5f, 11.3f, 370f, 52.5f, 15f);
            UiBuilder.ButtonBg("Close", frame, art.Get(GameArt.ButtonClose), 416.4f, 50.5f, 47.6f, 47.6f);
            UiBuilder.Pic("Panel", frame, art.Get(GameArt.FramePlain), 39f, 132.5f);
            UiBuilder.Lines("Body", frame,
                new[] { "Are you sure you want to restart?", string.Empty, "All items on the table will be", "cleared and you'll lose your", "merge progress." },
                Cap(12.5f), UiKit.Ink, FontStyle.Bold, 59f, 173.5f, 354f, 24.5f);

            Button yes = UiBuilder.ButtonBg("Yes", frame, art.Get(GameArt.ButtonSmall), 43f, 383f, 186f, 80f);
            UiBuilder.BtnLabel(yes, "Yes", Cap(17f), 0f, 0f, 186f, 80f, UiKit.Paper, UiKit.OutlineGreen);
            Button no = UiBuilder.ButtonBg("No", frame, art.Get(GameArt.ButtonSmallYellow), 236f, 383f, 186f, 80f);
            UiBuilder.BtnLabel(no, "No", Cap(17f), 0f, 0f, 186f, 80f, UiKit.Paper, UiKit.OutlineBrown);
            popup.View.CollectReferences();
            return popup.Root.gameObject;
        }

        /// <summary>设置01: toggles, the two link rows and Restart.</summary>
        public static GameObject SettingsPopup(GameArt art)
        {
            var popup = Popup<SettingsPopup>("SettingsPopup", art, GameArt.FrameProp, 34.5f, 155f, 477f, 597f, DimSoft);
            RectTransform frame = popup.Frame;
            PlateTitle(frame, "Settings", 103.5f, 32.5f, 277.5f, 85f, 17f);
            UiBuilder.ButtonBg("Close", frame, art.Get(GameArt.ButtonClose), 418.5f, 74f, 47.6f, 47.6f);

            // 音乐 / 音效 / 震动: the round on-state icons; a red slash (Off) marks the ones that are off.
            RectTransform toggles = UiBuilder.Group("Toggles", frame);
            for (int i = 0; i < GameArt.SettingIcons.Length; i++)
            {
                Button toggle = UiBuilder.ButtonBg("Toggle" + i, toggles, art.Get(GameArt.SettingIcons[i]), 68.5f + i * 121f, 126f, 100.6f, 103.4f);
                UiBuilder.Pic("Off", toggle.transform, art.Get(GameArt.OffSlash), 23.5f, 24.5f).gameObject.SetActive(false);
            }

            UiBuilder.Pic("Separator", frame, art.Get("separator_line"), 55.5f, 237f);
            LinkRow(frame, art, "Policy", "ic_policy", "Privacy Policy", 245f);
            LinkRow(frame, art, "Terms", "ic_term", "Terms of Use", 326f);
            LinkRow(frame, art, "ClearSave", "ic_setting", "Reset Progress", 407f);
            Button ok = CommonBtn(frame, "OK", GameButtonTexture.Green, false, 86.5f, 498f);
            CommonLabel(ok, "Restart", Cap(16f), TextAnchor.MiddleCenter, UiKit.OutlineBrown);
            popup.View.CollectReferences();
            return popup.Root.gameObject;
        }

        /// <summary>断网提示 (没有网络 mockup): No connect title, wifi icon, body line and Try again, on the same frame as Settings.</summary>
        public static GameObject NoNetworkPopup(GameArt art)
        {
            var popup = Popup<NoNetworkPopup>("NoNetworkPopup", art, GameArt.FrameProp, 34.5f, 155f, 477f, 597f, DimSoft);
            RectTransform frame = popup.Frame;
            PlateTitle(frame, "No connect", 88.5f, 32.5f, 300f, 85f, 25f);
            UiBuilder.ButtonBg("Close", frame, art.Get(GameArt.ButtonClose), 418.5f, 74f, 47.6f, 47.6f);

            UiBuilder.Pic("Wifi", frame, art.Get(GameArt.NoConnection), 80f, 140f, 322f, 201f);
            UiBuilder.TxtIn("Body", frame, "Connection is unstable", Cap(16.5f), TextAnchor.MiddleCenter, UiKit.Ink, FontStyle.Bold, 28.5f, 382f, 420f, 48f);

            Button tryAgain = CommonBtn(frame, "TryAgain", GameButtonTexture.Green, false, 87.5f, 465f);
            CommonLabel(tryAgain, "Try again", Cap(22f), TextAnchor.MiddleCenter, UiKit.OutlineBrown);

            var so = new UnityEditor.SerializedObject(popup.View);
            so.FindProperty("_closeOnBackdrop").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
            popup.View.CollectReferences();
            return popup.Root.gameObject;
        }

        /// <summary>升级结算 (奖励01): the CONGRATULATIONS! ribbon over the dimmed table.</summary>
        public static GameObject LevelUpPopup(GameArt art)
        {
            var popup = Popup<RewardPopup>("LevelUpPopup", art, null, 0f, 0f, DesignWidth, DesignHeight);
            RectTransform frame = popup.Frame;
            Glow(frame, art, 53f, 265f, 414f);
            UiBuilder.Pic("Banner", frame, art.Get(GameArt.FrameTitleCongratulations), 54f, 136f);
            UiBuilder.Pic("Money", frame, art.Get("cash_pile"), 192f, 387f);

            // 不显示进度条，金额为看激励获得的值
            UiBuilder.TxtIn("Amount", frame, "$+0", Cap(30f), TextAnchor.MiddleCenter, UiKit.Orange, FontStyle.Bold, 70f, 529f, 400f, 60f)
                .Outlined(UiKit.OutlineWhite, new Vector2(1.6f, -1.6f))
                .BestFit(30, Cap(30f));
            AdClaim(frame, art, "ClaimAll", 119f, 646f, "Claim All");
            SmallLink(frame, art, 40f, 734f, "Only Claim +$0", UiKit.Paper);
            popup.View.CollectReferences();
            return popup.Root.gameObject;
        }

        /// <summary>幸运加成 (奖励02) on frm_reward; the orange plate of the frame carries the title.</summary>
        public static GameObject LuckyBonusPopup(GameArt art)
        {
            var popup = Popup<RewardPopup>("LuckyBonusPopup", art, GameArt.FrameReward, 26f, 152f, 486f, 648f);
            RectTransform frame = popup.Frame;
            UiBuilder.TxtIn("Title", frame, "Lucky Bonus", Cap(20f), TextAnchor.MiddleCenter, UiKit.Paper, FontStyle.Bold, 43f, 58f, 400f, 82f)
                .Outlined(UiKit.OutlineBrown, BoldOutline)
                .BestFit(20, Cap(20f));
            Glow(frame, art, 0.5f, 62.5f, 385f);
            UiBuilder.Pic("Money", frame, art.Get("cash_pile"), 166f, 235f);
            UiBuilder.Pic("TenX", frame, art.Get(GameArt.TenX), 354f, 188f);

            UiBuilder.TxtIn("Amount", frame, "$+0", Cap(30f), TextAnchor.MiddleCenter, UiKit.Orange, FontStyle.Bold, 43f, 373f, 400f, 62f)
                .Outlined(UiKit.OutlineWhite, new Vector2(1.6f, -1.6f))
                .BestFit(30, Cap(30f));
            AdClaim(frame, art, "ClaimAll", 93f, 444f, "Claim All");
            SmallLink(frame, art, 13f, 533f, "Only Claim +$0", UiKit.Ink);
            popup.View.CollectReferences();
            return popup.Root.gameObject;
        }

        /// <summary>教学 tips: "Earning Tips" — Level Up » Withdraw all — and Start.</summary>
        public static GameObject TutorialPopup(GameArt art)
        {
            var popup = Popup<TutorialPopup>("TutorialPopup", art, null, 0f, 0f, DesignWidth, DesignHeight);
            RectTransform frame = popup.Frame;
            UiBuilder.Pic("Title", frame, art.Get(GameArt.BannerTitleTips), 55f, 147f);
            UiBuilder.TxtIn("TitleText", frame, "Earning Tips", Cap(20f), TextAnchor.MiddleCenter, UiKit.Ink, FontStyle.Bold, 75f, 170f, 393f, 82f);

            // 星星 »»» Lv 5 »»» Lv 8 → Level Up
            RectTransform levelCard = UiBuilder.Pic("LevelCard", frame, art.Get(GameArt.FrameLevelUp), 54f, 300f).rectTransform;
            UiBuilder.Pic("StarCoin", levelCard, art.Get(GameArt.StarCoin), 38f, 56.2f, 56f, 57.6f);
            for (int i = 0; i < 3; i++)
            {
                UiBuilder.Pic("ChevronA" + i, levelCard, art.Get(GameArt.Chevron), 108f + i * 15f, 73.5f, 14.4f, 23f);
                UiBuilder.Pic("ChevronB" + i, levelCard, art.Get(GameArt.Chevron), 249f + i * 15f, 73.5f, 14.4f, 23f);
            }

            RectTransform levelBadge = UiBuilder.Pic("LevelBadge", levelCard, art.Get(GameArt.LevelBadge), 172f, 53f, 61.25f, 66.5f).rectTransform;
            UiBuilder.Lines("Text", levelBadge, new[] { "Lv", "5" }, Cap(13f), UiKit.Paper, FontStyle.Bold, 0f, 4.75f, 61.25f, 17.5f);
            RectTransform levelTarget = UiBuilder.Pic("LevelTarget", levelCard, art.Get(GameArt.LevelTargetBadge), 318f, 26f, 68.25f, 94.5f).rectTransform;
            UiBuilder.Lines("Text", levelTarget, new[] { "Lv", "8" }, Cap(13f), UiKit.Paper, FontStyle.Bold, 0f, 44.25f, 68.25f, 17.5f);
            CardLabel(levelCard, art, "Level Up");

            // ↓ (the mockup's blue arrow is not among the slices; the brown chevron stands in)
            RectTransform arrow = UiBuilder.Rect("Arrow", frame, 252.35f, 525.35f, 32.3f, 51.3f);
            arrow.pivot = new Vector2(0.5f, 0.5f);
            arrow.anchoredPosition = new Vector2(268.5f, -551f);
            arrow.localEulerAngles = new Vector3(0f, 0f, -90f);
            UiBuilder.PicOn("Arrow", arrow, art.Get(GameArt.Chevron));

            // 钞票 → Withdraw all
            RectTransform moneyCard = UiBuilder.Pic("MoneyCard", frame, art.Get(GameArt.FrameLevelUp), 54f, 594f).rectTransform;
            UiBuilder.Pic("Money", moneyCard, art.Get("cash_pile"), 154f, 18f, 122f, 116.6f);
            CardLabel(moneyCard, art, "Withdraw all");

            Button start = CommonBtn(frame, "Start", GameButtonTexture.Green, false, 119f, 826f);
            CommonLabel(start, "Start", Cap(16f), TextAnchor.MiddleCenter, UiKit.OutlineBrown);
            popup.View.CollectReferences();
            return popup.Root.gameObject;
        }

        /// <summary>关卡开始提示: 余额 + 目标数值 / left to withdraw all instantly（或达成提示），自动左入右出，不可点击关闭。</summary>
        public static GameObject LevelStartHintPopup(GameArt art)
        {
            RectTransform root = UiBuilder.Fill("LevelStartHintPopup", null);
            Image dim = root.gameObject.AddComponent<Image>();
            dim.color = new Color(0f, 0f, 0f, 0.62f);
            dim.raycastTarget = true;
            var view = root.gameObject.AddComponent<LevelStartHintPopup>();

            RectTransform money = UiBuilder.Pic("Money", root, art.Get(GameArt.Money), 0f, 0f, 399f, 249f).rectTransform;
            money.anchorMin = money.anchorMax = money.pivot = new Vector2(0.5f, 0.5f);
            money.anchoredPosition = new Vector2(0f, 198f);

            RectTransform frame = UiBuilder.Rect("Frame", root, 0f, 0f, 511f, 302f);
            frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(0.5f, 0.5f);
            frame.anchoredPosition = new Vector2(0f, 54f);
            Image frameImage = frame.gameObject.AddComponent<Image>();
            frameImage.sprite = art.Get(GameArt.FrameTips);
            frameImage.raycastTarget = true;

            Text amount = UiBuilder.TxtIn("Amount", frame, "$0", Cap(22f), TextAnchor.MiddleCenter, UiKit.Yellow, FontStyle.Bold, 0f, 0f, 320f, 92f)
                .Outlined(new Color(0.95f, 0.5f, 0.1f), new Vector2(1.6f, -1.6f));
            amount.BestFit(22, 60);
            amount.rectTransform.anchorMin = amount.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            amount.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            amount.rectTransform.anchoredPosition = new Vector2(0f, -46f);

            Color orange = new Color(0.9098f, 0.5137f, 0.1725f, 1f);
            Color blue = new Color(0.2667f, 0.4392f, 0.8157f, 1f);
            Text target = CenteredLabel("Target", frame, "Level 8", 30, orange);
            target.BestFit(18, 30);
            target.rectTransform.anchoredPosition = new Vector2(0f, -2f);
            target.rectTransform.sizeDelta = new Vector2(420f, 42f);

            Text hint = CenteredLabel("Hint", frame, WithdrawCopy.LevelStartHintTail, 24, blue);
            hint.BestFit(15, 24);
            hint.rectTransform.anchoredPosition = new Vector2(0f, -40f);
            hint.rectTransform.sizeDelta = new Vector2(420f, 36f);

            Text ready = CenteredLabel("ReadyHint", frame, WithdrawCopy.LevelComplete, 24, blue);
            ready.BestFit(15, 24);
            ready.rectTransform.anchoredPosition = new Vector2(0f, -21f);
            ready.rectTransform.sizeDelta = new Vector2(400f, 44f);
            ready.gameObject.SetActive(false);

            view.CollectReferences();
            return root.gameObject;
        }

        /// <summary>道具补充 / 激励提示 on frm_moneytips; tapping the card dismisses it.</summary>
        public static GameObject AdOfferPopup(GameArt art)
        {
            var popup = Popup<AdOfferPopup>("AdOfferPopup", art, GameArt.FrameTips, 14.5f, 389f, 511f, 302f);
            RectTransform frame = popup.Frame;
            UiBuilder.TapTarget(frame.GetComponent<Image>());
            UiBuilder.TxtIn("Title", frame, "Free item!", Cap(17f), TextAnchor.MiddleCenter, UiKit.Yellow, FontStyle.Bold, 97f, -6f, 320f, 92f)
                .Outlined(new Color(0.95f, 0.5f, 0.1f), new Vector2(1.6f, -1.6f))
                .BestFit(16, Cap(17f));
            RectTransform body = UiBuilder.Group("Body", frame);
            UiBuilder.Lines("Line", body, new[] { string.Empty, string.Empty }, Cap(13f), UiKit.Ink, FontStyle.Bold, 30f, 86f, 451f, 26f);
            AdClaim(frame, art, "Watch", 104.5f, 166f, "Watch Video");
            popup.View.CollectReferences();
            return popup.Root.gameObject;
        }

        /// <summary>Plain notice / confirmation on frm_re: with an action it shows No + a labelled Yes, otherwise a centred OK.</summary>
        public static GameObject InfoPopup(GameArt art)
        {
            var popup = Popup<InfoPopup>("InfoPopup", art, GameArt.FramePlain, 73f, 426.5f, 394f, 227f, DimSoft);
            RectTransform frame = popup.Frame;
            UiBuilder.TxtIn("Title", frame, string.Empty, Cap(15f), TextAnchor.MiddleCenter, UiKit.Ink, FontStyle.Bold, 20f, 18f, 354f, 42f);
            UiBuilder.TxtIn("Body", frame, string.Empty, Cap(11.5f), TextAnchor.MiddleCenter, UiKit.Ink, FontStyle.Bold, 30f, 62f, 334f, 84f).LinePitch(24f);
            Button yes = UiBuilder.ButtonBg("Yes", frame, art.Get(GameArt.ButtonYes), 146.5f, 150f, 101f, 43f);
            UiBuilder.BtnLabel(yes, "OK", Cap(12f), 0f, 0f, 101f, 43f);
            Button no = UiBuilder.ButtonBg("No", frame, art.Get(GameArt.ButtonYes), 68f, 150f, 101f, 43f);
            UiBuilder.BtnLabel(no, "No", Cap(12f), 0f, 0f, 101f, 43f);
            no.gameObject.SetActive(false);
            popup.View.CollectReferences();
            return popup.Root.gameObject;
        }

        // ---- Shared pieces ----------------------------------------------------------------------

        /// <summary>A popup root: dim backdrop + view component, and its frame.</summary>
        private struct PopupRoot<T> where T : UiView
        {
            public RectTransform Root;
            public RectTransform Frame;
            public T View;
            public Image Dim;
        }

        /// <param name="frameSprite">Frame slice, or null for a full-artboard host whose children use design coordinates.</param>
        // The project renders in Linear colour space, where a black overlay of opacity a leaves
        // (1 - a) of the light, i.e. (1 - a)^(1/2.2) of the sRGB value. The mockups darken white to
        // 18% (big popups) and 35% (notices), so the overlays need 98% and 90% to look the same.
        private const float DimStrong = 0.98f;
        private const float DimSoft = 0.9f;

        /// <param name="dimAlpha">Opacity of the backdrop.</param>
        private static PopupRoot<T> Popup<T>(string name, GameArt art, string frameSprite, float x, float y, float w, float h, float dimAlpha = DimStrong) where T : UiView
        {
            RectTransform root = UiBuilder.Fill(name, null);
            Image dim = root.gameObject.AddComponent<Image>();
            dim.color = new Color(0f, 0f, 0f, dimAlpha);
            dim.raycastTarget = true;
            T view = root.gameObject.AddComponent<T>();

            RectTransform frame = UiBuilder.Rect("Frame", root, x, y, w, h);
            UiBuilder.CenterPivotKeepLayout(frame);
            Image image = frame.gameObject.AddComponent<Image>();
            image.sprite = art.Get(frameSprite);
            image.raycastTarget = true;
            if (image.sprite == null)
            {
                image.color = new Color(0f, 0f, 0f, 0f);
            }

            return new PopupRoot<T> { Root = root, Frame = frame, View = view, Dim = dim };
        }

        /// <summary>White title on a frame's blue title plate (plate rect in frame space).</summary>
        private static void PlateTitle(Transform frame, string text, float x, float y, float w, float h, float cap)
        {
            int size = Cap(cap);
            UiBuilder.TxtIn("Title", frame, text, size, TextAnchor.MiddleCenter, UiKit.Paper, FontStyle.Bold, x, y - h * 0.5f, w, h * 2f)
                .BestFit(Mathf.Max(12, size - 10), size);
        }

        /// <summary>The light burst behind rewards, spinning around its centre.</summary>
        private static void Glow(Transform frame, GameArt art, float x, float y, float size)
        {
            RectTransform rect = UiBuilder.Rect("Glow", frame, x, y, size, size);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(x + size * 0.5f, -(y + size * 0.5f));
            UiBuilder.PicOn("Glow", rect, art.Get(GameArt.Glow));
            rect.gameObject.AddComponent<Spin>();
        }

        /// <summary>The peach label pill at the bottom of a frm_levelup card.</summary>
        private static Text CenteredLabel(string name, Transform parent, string text, float fontSize, Color color)
        {
            Text label = UiBuilder.TxtIn(name, parent, text, fontSize, TextAnchor.MiddleCenter, color, FontStyle.Normal, 0f, 0f, 451f, 40f);
            label.lineSpacing = 1f;
            label.rectTransform.anchorMin = label.rectTransform.anchorMax = label.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            return label;
        }

        private static void CardLabel(Transform card, GameArt art, string text)
        {
            UiBuilder.Pic("LabelPill", card, art.Get(GameArt.LevelPill), 112f, 149f, 205f, 41.5f);
            UiBuilder.TxtIn("LabelText", card, text, Cap(14f), TextAnchor.MiddleCenter, UiKit.Ink, FontStyle.Bold, 112f, 143f, 205f, 54f);
        }

        /// <summary>btn_claim with the video icon left of a centred label (Claim All / Play On / Watch Video).</summary>
        private static void AdClaim(Transform frame, GameArt art, string name, float x, float y, string label)
        {
            Button button = CommonBtn(frame, name, GameButtonTexture.Claim, true, x, y);
            CommonLabel(button, label, Cap(15f), TextAnchor.MiddleCenter, UiKit.OutlineGreen).BestFit(14, Cap(15f));
        }

        private const string CommonButtonPrefabPath = "Assets/JuiceZuneloCash/ABResources/UI/Component/GameButton.prefab";

        private static Button CommonBtn(Transform parent, string name, GameButtonTexture texture, bool hasRv, float x, float y)
        {
            GameButton template = UnityEditor.AssetDatabase.LoadAssetAtPath<GameButton>(CommonButtonPrefabPath);
            GameObject go;
            if (template != null)
            {
                go = (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(template);
                go.transform.SetParent(parent, false);
            }
            else
            {
                go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
                go.transform.SetParent(parent, false);
            }

            go.name = name;
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(302f, 80f);
            rt.localScale = Vector3.one;

            Button button = go.GetComponent<Button>();
            button.targetGraphic = go.GetComponent<Image>();
            GameButton gb = go.GetComponent<GameButton>();
            if (gb == null) gb = go.AddComponent<GameButton>();
            gb.Configure(texture, hasRv);
            return button;
        }

        private static Text CommonLabel(Button button, string label, float size, TextAnchor align, Color outlineColor)
        {
            Transform node = button.transform.Find("Label");
            Text text = node != null ? node.GetComponent<Text>() : null;
            if (text == null) return UiBuilder.BtnLabel(button, label, size, 0f, 0f, 302f, 80f);

            RectTransform rt = (RectTransform)text.transform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(210f, 80f);
            text.text = label;
            text.fontSize = Mathf.RoundToInt(size);
            text.alignment = align;
            text.color = UiKit.Paper;
            text.fontStyle = FontStyle.Bold;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.Outlined(outlineColor, new Vector2(1.3f, -1.3f));
            return text;
        }

        /// <summary>"Only Claim +$x": an underlined text link centred on the frame, with its click area.</summary>
        private static void SmallLink(Transform frame, GameArt art, float x, float y, string label, Color color)
        {
            const float width = 460f;
            RectTransform link = UiBuilder.Rect("OnlyClaim", frame, x, y, width, 34f);
            Text text = UiBuilder.TxtIn("Text", link, label, Cap(13f), TextAnchor.MiddleCenter, color, FontStyle.Bold, 0f, 0f, width, 34f);

            // The underline follows the text: the brown slice on cream frames, plain white on the dimmed table.
            float underlineWidth = Mathf.Min(text.preferredWidth, 320f);
            float underlineX = (width - underlineWidth) * 0.5f;
            if (color == UiKit.Paper)
            {
                UiBuilder.Block("Underline", link, underlineX, 26f, underlineWidth, 2f, UiKit.Paper);
            }
            else
            {
                UiBuilder.Pic("Underline", link, art.Get(GameArt.Underline), underlineX, 25f, underlineWidth, 3f);
            }

            UiBuilder.HitArea("Link", link, 0f, -4f, width, 42f);
        }

        /// <summary>frm_link row with its icon, a label and a chevron.</summary>
        private static void LinkRow(Transform frame, GameArt art, string name, string icon, string label, float y)
        {
            Button button = UiBuilder.ButtonBg(name, frame, art.Get(GameArt.RowLink), 53.5f, y, 368f, 79f);
            UiBuilder.Pic("Icon", button.transform, art.Get(icon), 10f, 7.5f);
            UiBuilder.TxtIn("Label", button.transform, label, Cap(14f), TextAnchor.MiddleLeft, UiKit.Ink, FontStyle.Bold, 76.5f, 0f, 215f, 79f);
            UiBuilder.Pic("Chevron", button.transform, art.Get(GameArt.Chevron), 340f, 30f, 11f, 17.5f);
        }
    }
}
