using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace TimeForScience
{
    /// <summary>Widget factory on the stock PopupDialog prefabs, styled with
    /// UISkinManager.defaultSkin (same scheme as RjoandeFix KerbalRename).</summary>
    internal static class Ui
    {
        internal static readonly Color Dim = new Color(0.58f, 0.61f, 0.64f);
        internal static readonly Color Heading = new Color(1f, 0.78f, 0.29f);
        internal static readonly Color Good = new Color(0.55f, 0.88f, 0.31f);
        internal static readonly Color Warn = new Color(1f, 0.62f, 0.17f);
        internal static readonly Color Selected = new Color(0.23f, 0.33f, 0.41f, 1f);
        internal static readonly Color RowIdle = new Color(1f, 1f, 1f, 0.02f);
        internal static readonly Color Opaque = new Color(0.16f, 0.18f, 0.2f, 1f);

        internal static UISkinDef Skin { get { return UISkinManager.defaultSkin; } }

        internal static string Hex(Color c)
        {
            return "#" + ColorUtility.ToHtmlStringRGB(c);
        }

        private static GameObject Instantiate(string prefabName, Transform parent)
        {
            GameObject prefab = UISkinManager.GetPrefab(prefabName);
            if (prefab == null)
            {
                return null;
            }
            GameObject go = Object.Instantiate(prefab);
            go.name = prefabName;
            go.SetActive(true);
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one;
            return go;
        }

        private static void SetupText(TextMeshProUGUI t, string text, UIStyle style)
        {
            UISkinDef skin = Skin;
            if (style == null && skin != null)
            {
                style = skin.label;
            }
            if (style != null && skin != null)
            {
                DialogGUIBase.SetUpTextObject(t, text, style, skin);
            }
            else
            {
                t.text = text;
                t.font = UISkinManager.TMPFont;
                t.fontSize = 14;
            }
            t.richText = true;
            t.enableWordWrapping = false;
            t.overflowMode = TextOverflowModes.Ellipsis;
            t.raycastTarget = false;
        }

        internal static LayoutElement Layout(GameObject go, float prefW, float prefH, float flexW, float flexH)
        {
            LayoutElement le = go.GetComponent<LayoutElement>() ?? go.AddComponent<LayoutElement>();
            if (prefW >= 0f)
            {
                le.preferredWidth = prefW;
                le.minWidth = prefW;
            }
            if (prefH >= 0f)
            {
                le.preferredHeight = prefH;
                le.minHeight = prefH;
            }
            le.flexibleWidth = flexW;
            le.flexibleHeight = flexH;
            return le;
        }

        internal static GameObject Row(Transform parent, string name, float height, float spacing)
        {
            var row = new GameObject(name, typeof(RectTransform));
            row.transform.SetParent(parent, false);
            HorizontalLayoutGroup h = row.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = true;
            h.childControlWidth = true;
            h.childControlHeight = true;
            Layout(row, -1f, height, 1f, 0f);
            return row;
        }

        internal static GameObject Column(Transform parent, string name, float spacing, RectOffset padding)
        {
            var col = new GameObject(name, typeof(RectTransform));
            col.transform.SetParent(parent, false);
            VerticalLayoutGroup v = col.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.padding = padding;
            v.childAlignment = TextAnchor.UpperLeft;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            v.childControlWidth = true;
            v.childControlHeight = true;
            return col;
        }

        /// <summary>Gives a container the stock inset box look.</summary>
        internal static Image Box(GameObject go)
        {
            Image img = go.GetComponent<Image>() ?? go.AddComponent<Image>();
            UISkinDef skin = Skin;
            Sprite s = skin != null && skin.box != null && skin.box.normal != null ? skin.box.normal.background : null;
            img.sprite = s;
            img.type = Image.Type.Sliced;
            img.color = s != null ? Color.white : new Color(0f, 0f, 0f, 0.35f);
            return img;
        }

        internal static TextMeshProUGUI Label(Transform parent, string text, float prefW, float prefH)
        {
            GameObject go = Instantiate("UITextPrefab", parent) ?? new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            TextMeshProUGUI t = go.GetComponent<TextMeshProUGUI>() ?? go.AddComponent<TextMeshProUGUI>();
            SetupText(t, text, null);
            t.alignment = TextAlignmentOptions.MidlineLeft;
            Layout(go, prefW, prefH, prefW < 0f ? 1f : 0f, 0f);
            return t;
        }

        /// <summary>A wrapping paragraph whose height follows its text.</summary>
        internal static TextMeshProUGUI Para(Transform parent, string text, float fontSize, Color color)
        {
            TextMeshProUGUI t = Label(parent, text, -1f, -1f);
            t.enableWordWrapping = true;
            t.overflowMode = TextOverflowModes.Overflow;
            t.alignment = TextAlignmentOptions.TopLeft;
            if (fontSize > 0f)
            {
                t.fontSize = fontSize;
            }
            t.color = color;
            LayoutElement le = t.GetComponent<LayoutElement>();
            le.minHeight = -1f;
            le.preferredHeight = -1f;
            return t;
        }

        internal static Button Button(Transform parent, string text, float prefW, float prefH, UnityAction onClick, out TextMeshProUGUI label)
        {
            UISkinDef skin = Skin;
            GameObject go = Instantiate("UIButtonPrefab", parent);
            Button btn = go.GetComponent<Button>();
            GameObject textGo = go.GetChild("Text");
            label = textGo != null ? textGo.GetComponent<TextMeshProUGUI>() : null;
            if (label != null)
            {
                SetupText(label, text, skin != null ? skin.button : null);
                label.overflowMode = TextOverflowModes.Overflow;
            }
            ApplyStyle(btn, skin != null ? skin.button : null);
            if (onClick != null)
            {
                btn.onClick.AddListener(onClick);
            }
            Layout(go, prefW, prefH, prefW < 0f ? 1f : 0f, 0f);
            return btn;
        }

        internal static void ApplyStyle(Selectable sel, UIStyle style)
        {
            if (style == null || style.normal == null || style.normal.background == null)
            {
                return;
            }
            Image img = sel.GetComponent<Image>();
            if (img != null)
            {
                img.sprite = style.normal.background;
            }
            var ss = new SpriteState
            {
                highlightedSprite = style.highlight != null ? style.highlight.background : null,
                pressedSprite = style.active != null ? style.active.background : null,
                disabledSprite = style.disabled != null ? style.disabled.background : null,
            };
            ss.selectedSprite = ss.highlightedSprite;
            sel.spriteState = ss;
            sel.transition = Selectable.Transition.SpriteSwap;
        }

        internal static Toggle Toggle(Transform parent, string text, bool isOn, float prefW, float prefH, UnityAction<bool> onChanged)
        {
            UISkinDef skin = Skin;
            GameObject go = Instantiate("UITogglePrefab", parent);
            Toggle tg = go.GetComponent<Toggle>();
            GameObject labelGo = go.GetChild("Label");
            TextMeshProUGUI label = labelGo != null ? labelGo.GetComponent<TextMeshProUGUI>() : null;
            UIStyle style = skin != null ? skin.toggle : null;
            if (label != null)
            {
                SetupText(label, text, style);
                label.overflowMode = TextOverflowModes.Overflow;
            }
            if (style != null && style.normal != null && style.normal.background != null)
            {
                var ss = new SpriteState
                {
                    highlightedSprite = style.highlight != null ? style.highlight.background : null,
                    pressedSprite = style.active != null ? style.active.background : null,
                    disabledSprite = style.disabled != null ? style.disabled.background : null,
                };
                ss.selectedSprite = ss.highlightedSprite;
                tg.spriteState = ss;
            }
            tg.isOn = isOn;
            if (onChanged != null)
            {
                tg.onValueChanged.AddListener(onChanged);
            }
            Layout(go, prefW, prefH, prefW < 0f ? 1f : 0f, 0f);
            return tg;
        }

        /// <summary>Sets interactable and fades the control: the skin has no visible disabled sprite.</summary>
        internal static void SetInteractable(Selectable sel, bool on)
        {
            sel.interactable = on;
            CanvasGroup group = sel.GetComponent<CanvasGroup>();
            if (group == null)
            {
                group = sel.gameObject.AddComponent<CanvasGroup>();
            }
            group.alpha = on ? 1f : 0.4f;
        }

        internal static TMP_InputField Input(Transform parent, string text, float prefW, float prefH)
        {
            UISkinDef skin = Skin;
            GameObject go = Instantiate("UITextInputPrefab", parent);
            TMP_InputField field = go.GetComponent<TMP_InputField>();
            field.lineType = TMP_InputField.LineType.SingleLine;
            Image img = go.GetComponent<Image>();
            if (img != null && skin != null && skin.box != null && skin.box.normal != null)
            {
                img.sprite = skin.box.normal.background;
            }
            foreach (string child in new[] { "Text", "Placeholder" })
            {
                GameObject tgo = go.GetChild(child);
                TextMeshProUGUI t = tgo != null ? tgo.GetComponent<TextMeshProUGUI>() : null;
                if (t != null)
                {
                    SetupText(t, "", skin != null ? skin.label : null);
                    t.overflowMode = TextOverflowModes.Overflow;
                }
            }
            field.text = text;
            Layout(go, prefW, prefH, prefW < 0f ? 1f : 0f, 0f);
            return field;
        }

        internal static void SetPlaceholder(TMP_InputField field, string text)
        {
            TextMeshProUGUI p = field.placeholder as TextMeshProUGUI;
            if (p != null)
            {
                p.text = text;
                p.color = Dim;
                p.fontStyle = FontStyles.Italic;
            }
        }

        /// <summary>Vertical scroll list; returns the content to add rows to.</summary>
        internal static RectTransform ScrollList(Transform parent, out ScrollRect scrollRect)
        {
            UISkinDef skin = Skin;
            GameObject go = Instantiate("UIScrollViewPrefab", parent);
            scrollRect = go.GetComponentInChildren<ScrollRect>(true);
            if (scrollRect.verticalScrollbar != null && skin != null)
            {
                scrollRect.verticalScrollbar.gameObject.SetActive(true);
                Image sbi = scrollRect.verticalScrollbar.GetComponent<Image>();
                if (sbi != null && skin.verticalScrollbar != null && skin.verticalScrollbar.normal != null)
                {
                    sbi.sprite = skin.verticalScrollbar.normal.background;
                }
                if (scrollRect.verticalScrollbar.targetGraphic != null && skin.verticalScrollbarThumb != null && skin.verticalScrollbarThumb.normal != null)
                {
                    Image hi = scrollRect.verticalScrollbar.targetGraphic.GetComponent<Image>();
                    if (hi != null)
                    {
                        hi.sprite = skin.verticalScrollbarThumb.normal.background;
                    }
                }
            }
            if (scrollRect.horizontalScrollbar != null)
            {
                scrollRect.horizontalScrollbar.gameObject.SetActive(false);
                scrollRect.horizontalScrollbar = null;
            }

            // The stock 16-wide scrollbar is drawn over the viewport: keep the content clear of it.
            bool overlay = scrollRect.verticalScrollbar != null
                && scrollRect.verticalScrollbarVisibility != ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.scrollSensitivity = 40f;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            Layout(go, -1f, -1f, 1f, 1f);

            RectTransform content = scrollRect.content;
            if (content == null)
            {
                var c = new GameObject("Content", typeof(RectTransform));
                c.transform.SetParent(scrollRect.viewport != null ? scrollRect.viewport : scrollRect.transform, false);
                content = (RectTransform)c.transform;
                scrollRect.content = content;
            }
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;
            VerticalLayoutGroup v = content.GetComponent<VerticalLayoutGroup>() ?? content.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = 1f;
            v.padding = new RectOffset(2, overlay ? 22 : 2, 2, 2);
            v.childAlignment = TextAnchor.UpperLeft;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            v.childControlWidth = true;
            v.childControlHeight = true;
            ContentSizeFitter f = content.GetComponent<ContentSizeFitter>() ?? content.gameObject.AddComponent<ContentSizeFitter>();
            f.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            f.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return content;
        }

        private const float DropdownItemHeight = 22f;
        private static Sprite arrowSprite;

        /// <summary>A drop-down menu (TMP_Dropdown) in the stock skin; its list
        /// scrolls past maxItems rows. The caption is ours to set: the dropdown
        /// doesn't write it, so options may carry rich text such as indents.</summary>
        internal static TMP_Dropdown Dropdown(Transform parent, float prefW, float prefH, int maxItems, out TextMeshProUGUI caption)
        {
            UISkinDef skin = Skin;
            GameObject go = TMP_DefaultControls.CreateDropdown(new TMP_DefaultControls.Resources());
            go.transform.SetParent(parent, false);
            go.transform.localScale = Vector3.one;
            // Built on layer 0: the UI camera culls the list's own canvas there
            // (still clickable, never drawn). Move it all, template included, to UI.
            go.transform.SetLayerRecursive(LayerMask.NameToLayer("UI"));
            TMP_Dropdown dd = go.GetComponent<TMP_Dropdown>();
            dd.ClearOptions();

            Image img = go.GetComponent<Image>();
            img.color = Color.white;
            img.type = Image.Type.Sliced;
            ApplyStyle(dd, skin != null ? skin.button : null);

            caption = go.transform.Find("Label").GetComponent<TextMeshProUGUI>();
            SetupText(caption, "", skin != null ? skin.button : null);
            caption.alignment = TextAlignmentOptions.MidlineLeft;
            caption.color = Color.white;
            var captionRect = (RectTransform)caption.transform;
            captionRect.offsetMin = new Vector2(8f, 1f);
            captionRect.offsetMax = new Vector2(-22f, -1f);
            dd.captionText = null;

            Image arrow = go.transform.Find("Arrow").GetComponent<Image>();
            arrow.sprite = ArrowSprite();
            arrow.color = new Color(0.85f, 0.87f, 0.9f);
            arrow.raycastTarget = false;
            var arrowRect = (RectTransform)arrow.transform;
            arrowRect.sizeDelta = new Vector2(10f, 6f);
            arrowRect.anchoredPosition = new Vector2(-12f, 0f);

            RectTransform template = dd.template;
            template.sizeDelta = new Vector2(0f, maxItems * DropdownItemHeight + 4f);
            // The list gets its own sorting canvas; on KSP's Default layer it would sit
            // under the main canvas, unseen and unclickable. Its blocker copies this layer.
            Canvas mainCanvas = MainCanvasUtil.MainCanvas;
            if (mainCanvas != null)
            {
                Canvas listCanvas = template.GetComponent<Canvas>() ?? template.gameObject.AddComponent<Canvas>();
                listCanvas.overrideSorting = true;
                listCanvas.sortingLayerID = mainCanvas.sortingLayerID;
            }
            Image templateImg = template.GetComponent<Image>();
            templateImg.sprite = null;
            templateImg.color = new Color(0.11f, 0.125f, 0.14f, 1f);
            Outline outline = template.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.42f, 0.47f, 0.52f, 1f);
            outline.effectDistance = new Vector2(1f, -1f);
            ScrollRect scroll = template.GetComponent<ScrollRect>();
            scroll.scrollSensitivity = 30f;

            var content = (RectTransform)template.Find("Viewport/Content");
            content.sizeDelta = new Vector2(0f, DropdownItemHeight);
            var item = (RectTransform)content.Find("Item");
            item.sizeDelta = new Vector2(0f, DropdownItemHeight);
            Toggle itemToggle = item.GetComponent<Toggle>();
            ColorBlock colors = itemToggle.colors;
            colors.normalColor = new Color(1f, 1f, 1f, 0f);
            colors.highlightedColor = Selected;
            colors.pressedColor = Selected;
            colors.selectedColor = new Color(1f, 1f, 1f, 0.06f);
            colors.colorMultiplier = 1f;
            itemToggle.colors = colors;
            item.Find("Item Background").GetComponent<Image>().color = Color.white;

            Image check = item.Find("Item Checkmark").GetComponent<Image>();
            check.sprite = null;
            check.color = Heading;
            var checkRect = (RectTransform)check.transform;
            checkRect.sizeDelta = new Vector2(3f, 14f);
            checkRect.anchoredPosition = new Vector2(4f, 0f);

            TextMeshProUGUI itemLabel = item.Find("Item Label").GetComponent<TextMeshProUGUI>();
            SetupText(itemLabel, "", skin != null ? skin.label : null);
            itemLabel.color = Color.white;
            itemLabel.alignment = TextAlignmentOptions.MidlineLeft;
            var itemLabelRect = (RectTransform)itemLabel.transform;
            itemLabelRect.offsetMin = new Vector2(12f, 1f);
            itemLabelRect.offsetMax = new Vector2(-6f, -1f);

            Scrollbar bar = scroll.verticalScrollbar;
            if (bar != null && skin != null)
            {
                Image track = bar.GetComponent<Image>();
                if (track != null && skin.verticalScrollbar != null && skin.verticalScrollbar.normal != null)
                {
                    track.sprite = skin.verticalScrollbar.normal.background;
                    track.type = Image.Type.Sliced;
                }
                Image thumb = bar.targetGraphic as Image;
                if (thumb != null && skin.verticalScrollbarThumb != null && skin.verticalScrollbarThumb.normal != null)
                {
                    thumb.sprite = skin.verticalScrollbarThumb.normal.background;
                    thumb.type = Image.Type.Sliced;
                }
                var barRect = (RectTransform)bar.transform;
                barRect.sizeDelta = new Vector2(14f, barRect.sizeDelta.y);
            }

            go.AddComponent<DropdownGuard>().Dropdown = dd;
            Layout(go, prefW, prefH, prefW < 0f ? 1f : 0f, 0f);
            return dd;
        }

        /// <summary>Closes an open list when its dropdown goes away: TMP_Dropdown
        /// would otherwise leave its full-screen click blocker behind.</summary>
        private sealed class DropdownGuard : MonoBehaviour
        {
            internal TMP_Dropdown Dropdown;

            private void OnDisable()
            {
                if (Dropdown != null && Dropdown.IsExpanded)
                {
                    Dropdown.Hide();
                }
            }
        }

        /// <summary>A small down-pointing triangle, drawn once.</summary>
        private static Sprite ArrowSprite()
        {
            if (arrowSprite != null)
            {
                return arrowSprite;
            }

            const int w = 20;
            const int h = 12;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                // Row y = 0 is the bottom: the tip.
                float half = (y + 0.5f) / h * (w / 2f);
                for (int x = 0; x < w; x++)
                {
                    float d = Mathf.Abs(x + 0.5f - w / 2f);
                    float a = Mathf.Clamp01(half - d + 0.5f);
                    pixels[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            tex.hideFlags = HideFlags.HideAndDontSave;
            arrowSprite = Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f));
            arrowSprite.hideFlags = HideFlags.HideAndDontSave;
            return arrowSprite;
        }

        /// <summary>The object ScrollList put under parent (the ScrollRect may be its child).</summary>
        internal static GameObject RootUnder(Component c, Transform parent)
        {
            Transform t = c.transform;
            while (t.parent != null && t.parent != parent)
            {
                t = t.parent;
            }
            return t.gameObject;
        }
    }
}
