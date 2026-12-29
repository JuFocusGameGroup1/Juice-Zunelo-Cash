using JuiceZuneloCash.Runtime.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace JuiceZuneloCash.EditorTools
{
    /// <summary>
    /// Editor-only node helpers used by the prefab layouts (see UiPrefabBuilder). Coordinates are
    /// design pixels from the top-left of the parent rect, y downwards — the same space the mockups
    /// are measured in. Nothing here runs in play mode: the result is saved as a prefab.
    /// </summary>
    public static class UiBuilder
    {
        public static RectTransform Rect(string name, Transform parent, float x, float y, float w, float h)
        {
            var gameObject = new GameObject(name, typeof(RectTransform));
            gameObject.transform.SetParent(parent, false);
            RectTransform rect = gameObject.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = new Vector2(w, h);
            rect.anchoredPosition = new Vector2(x, -y);
            return rect;
        }

        /// <summary>Rect given by its centre (design coordinates) and size.</summary>
        public static RectTransform Centered(string name, Transform parent, float cx, float cy, float w, float h)
        {
            return Rect(name, parent, cx - w * 0.5f, cy - h * 0.5f, w, h);
        }

        /// <summary>
        /// Moves anchorMin/Max and pivot to the centre without moving the rect or any direct child on
        /// screen, so scale animations (e.g. PopupView's open/close) grow from the centre instead of the corner.
        /// </summary>
        public static void CenterPivotKeepLayout(RectTransform rect)
        {
            if (rect == null) return;

            // A standalone prefab root can report a 0×0 rect; fall back to the 540×1080 design canvas so
            // anchor conversion matches what the rect will see under the real Popups parent.
            RectTransform parent = rect.parent as RectTransform;
            Rect parentLocalRect = parent != null && parent.rect.width > 1f && parent.rect.height > 1f
                ? parent.rect
                : new Rect(-GameArtDesignWidth * 0.5f, -GameArtDesignHeight * 0.5f, GameArtDesignWidth, GameArtDesignHeight);

            Vector2 oldAnchorPointLocal = parentLocalRect.min + new Vector2(
                rect.anchorMin.x * parentLocalRect.width,
                rect.anchorMin.y * parentLocalRect.height);
            Vector2 oldPivotInParentLocal = oldAnchorPointLocal + rect.anchoredPosition;
            Vector2 oldCenterInParentLocal = oldPivotInParentLocal + Vector2.Scale(rect.rect.center, new Vector2(rect.localScale.x, rect.localScale.y));

            var children = new System.Collections.Generic.List<Transform>();
            var childOffsetFromRectCenter = new System.Collections.Generic.List<Vector3>();
            foreach (Transform child in rect)
            {
                children.Add(child);
                Vector3 childLocalInRect = child.localPosition;
                Vector3 offset = new Vector3(
                    childLocalInRect.x - rect.rect.center.x,
                    childLocalInRect.y - rect.rect.center.y,
                    childLocalInRect.z);
                childOffsetFromRectCenter.Add(offset);
            }

            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            Vector2 newAnchorPointLocal = parentLocalRect.min + new Vector2(parentLocalRect.width * 0.5f, parentLocalRect.height * 0.5f);
            rect.anchoredPosition = oldCenterInParentLocal - newAnchorPointLocal;

            Vector3 newCenterInRectLocal = new Vector3(rect.rect.center.x, rect.rect.center.y, 0f);
            for (int i = 0; i < children.Count; i++)
            {
                children[i].localPosition = newCenterInRectLocal + childOffsetFromRectCenter[i];
            }
        }

        /// <summary>Root rect: stretches over its parent (the design root).</summary>
        public static RectTransform Fill(string name, Transform parent)
        {
            var gameObject = new GameObject(name, typeof(RectTransform));
            gameObject.transform.SetParent(parent, false);
            RectTransform rect = gameObject.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }

        public static RectTransform StretchInside(Transform parent, float left, float top, float right, float bottom)
        {
            RectTransform rect = Fill("Inset", parent);
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
            return rect;
        }

        /// <summary>Container that only groups children; they keep design coordinates.</summary>
        public static RectTransform Group(string name, Transform parent)
        {
            return Rect(name, parent, 0f, 0f, GameArtDesignWidth, GameArtDesignHeight);
        }

        public const float GameArtDesignWidth = 540f;
        public const float GameArtDesignHeight = 1080f;

        /// <summary>Slice at native size unless w/h are given. Not a raycast target by default.</summary>
        public static Image Pic(string name, Transform parent, Sprite sprite, float x, float y, float w = 0f, float h = 0f, bool raycast = false)
        {
            Vector2 size = sprite != null ? UiKit.Size(sprite) : Vector2.zero;
            RectTransform rect = Rect(name, parent, x, y, w > 0f ? w : size.x, h > 0f ? h : size.y);
            return PicOn(name, rect, sprite, raycast);
        }

        /// <summary>Slice scaled uniformly so it fits into a w×h box, centred in it.</summary>
        public static Image PicFitted(string name, Transform parent, Sprite sprite, float x, float y, float w, float h, bool raycast = false)
        {
            RectTransform box = Rect(name, parent, x, y, w, h);
            Image image = box.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = raycast;
            return image;
        }

        public static Image PicOn(string name, RectTransform host, Sprite sprite, bool raycast = false)
        {
            host.name = name;
            Image image = host.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = raycast;
            return image;
        }

        /// <summary>Plain coloured block (no sprite).</summary>
        public static Image Block(string name, Transform parent, float x, float y, float w, float h, Color color, bool raycast = false)
        {
            RectTransform rect = Rect(name, parent, x, y, w, h);
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = raycast;
            return image;
        }

        public static Text Txt(string name, Transform parent, string text, float size, TextAnchor align, Color color, FontStyle style = FontStyle.Normal, RectTransform host = null)
        {
            RectTransform rect = host ?? Rect(name, parent, 0f, 0f, 100f, 30f);
            if (host != null)
            {
                rect.name = name;
            }

            Text label = rect.gameObject.AddComponent<Text>();
            label.font = UiKit.Font;
            label.text = text ?? string.Empty;
            label.fontSize = Mathf.RoundToInt(size);
            label.alignment = align;
            label.color = color;
            // The design font is extra-bold already; only the fallback needs the synthesised bold.
            label.fontStyle = UiKit.DesignFontLoaded ? FontStyle.Normal : style;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            label.lineSpacing = 1.15f;
            if (IsMiddle(align))
            {
                // Optically centre the capitals, not the (much taller) line box.
                rect.anchoredPosition += new Vector2(0f, UiKit.CenterOffset * size);
            }

            return label;
        }

        private static bool IsMiddle(TextAnchor align)
        {
            return align == TextAnchor.MiddleCenter || align == TextAnchor.MiddleLeft || align == TextAnchor.MiddleRight;
        }

        /// <summary>Label stretched over a box.</summary>
        public static Text TxtIn(string name, Transform parent, string text, float size, TextAnchor align, Color color, FontStyle style, float x, float y, float w, float h)
        {
            RectTransform host = Rect(name, parent, x, y, w, h);
            return Txt(name, parent, text, size, align, color, style, host);
        }

        /// <summary>
        /// Centred text lines, each on its own row of <paramref name="pitch"/> design pixels
        /// starting at <paramref name="y"/>, so multi-line copy keeps the mockup's tight leading
        /// whatever the font's own line height is. The nodes are named <paramref name="name"/>0…;
        /// an empty string leaves a blank row.
        /// </summary>
        public static Text[] Lines(string name, Transform parent, string[] lines, float size, Color color, FontStyle style, float x, float y, float w, float pitch)
        {
            var result = new Text[lines.Length];
            float rowHeight = size * 1.7f;
            for (int i = 0; i < lines.Length; i++)
            {
                float rowCenter = y + pitch * (i + 0.5f);
                result[i] = TxtIn(name + i, parent, lines[i], size, TextAnchor.MiddleCenter, color, style, x, rowCenter - rowHeight * 0.5f, w, rowHeight);
            }

            return result;
        }

        public static T Outlined<T>(this T graphic, Color color, Vector2 distance) where T : Graphic
        {
            Outline outline = graphic.gameObject.AddComponent<Outline>();
            outline.effectColor = color;
            outline.effectDistance = distance;
            return graphic;
        }

        /// <summary>Button with a slice background and no label. w/h of 0 mean native size.</summary>
        public static Button ButtonBg(string name, Transform parent, Sprite sprite, float x, float y, float w, float h)
        {
            Vector2 size = sprite != null ? UiKit.Size(sprite) : Vector2.zero;
            if (w <= 0f) w = size.x;
            if (h <= 0f) h = size.y;
            RectTransform rect = Rect(name, parent, x, y, w, h);
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = true;
            rect.gameObject.AddComponent<Button>().targetGraphic = image;
            return rect.GetComponent<Button>();
        }

        /// <summary>Invisible click area (for art that is drawn by separate slices).</summary>
        public static Button HitArea(string name, Transform parent, float x, float y, float w, float h)
        {
            RectTransform rect = Rect(name, parent, x, y, w, h);
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = new Color(0f, 0f, 0f, 0f);
            image.raycastTarget = true;
            Button button = rect.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = image;
            return button;
        }

        /// <summary>Centred label over part of a button (design px, button space).</summary>
        public static Text BtnLabel(Button button, string label, float size, float x, float y, float w, float h)
        {
            return BtnLabel(button, label, size, x, y, w, h, UiKit.Paper, UiKit.OutlineBrown);
        }

        public static Text BtnLabel(Button button, string label, float size, float x, float y, float w, float h, Color color, Color outline)
        {
            Text text = TxtIn("Label", button.transform, label, size, TextAnchor.MiddleCenter, color, FontStyle.Bold, x, y, w, h);
            text.Outlined(outline, new Vector2(1.3f, -1.3f));
            return text;
        }

        public static InputField Input(string name, Transform parent, Sprite background, string placeholder, float x, float y, float w, float h, Color textColor)
        {
            RectTransform rect = Rect(name, parent, x, y, w, h);
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = background;
            image.raycastTarget = true;

            RectTransform textHost = StretchInside(rect, 26f, 6f, 26f, 6f);
            Text text = Txt("Text", textHost, string.Empty, 20f, TextAnchor.MiddleLeft, textColor, FontStyle.Normal, textHost);
            RectTransform placeholderHost = StretchInside(rect, 26f, 6f, 26f, 6f);
            // Stays active like on a stock InputField: the InputField itself hides it once there is text.
            Text placeholderText = Txt("Placeholder", placeholderHost, placeholder, 20f, TextAnchor.MiddleLeft, new Color(textColor.r, textColor.g, textColor.b, 0.45f), FontStyle.Italic, placeholderHost);

            InputField input = rect.gameObject.AddComponent<InputField>();
            input.textComponent = text;
            input.placeholder = placeholderText;
            input.targetGraphic = image;
            input.contentType = InputField.ContentType.Standard;
            return input;
        }

        /// <summary>A Button that reacts to taps on an existing graphic without tinting it.</summary>
        public static Button TapTarget(Graphic target)
        {
            Button button = target.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.targetGraphic = target;
            return button;
        }

        /// <summary>Sets a private serialized reference (object, asset or prefab) on a view.</summary>
        public static void SetField(Object target, string field, Object value)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = serialized.FindProperty(field);
            if (property == null)
            {
                Debug.LogError("[Juice Zunelo Cash] No serialized field '" + field + "' on " + target.GetType().Name + ".");
                return;
            }

            property.objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
