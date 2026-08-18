using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ColdChain.Rooms
{
    internal static class RuntimeUiFactory
    {
        private static Font font;

        public static void EnsureEventSystem()
        {
            if (UnityEngine.Object.FindObjectOfType<EventSystem>() == null)
            {
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            }
        }

        public static GameObject Panel(
            Transform parent,
            string name,
            Color color,
            Vector2? anchorMin = null,
            Vector2? anchorMax = null)
        {
            GameObject gameObject = CreateRect(name, parent, anchorMin ?? Vector2.zero, anchorMax ?? Vector2.one);
            Image image = gameObject.AddComponent<Image>();
            image.color = color;
            return gameObject;
        }

        public static Text Text(
            Transform parent,
            string value,
            int size,
            TextAnchor alignment,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2? sizeDelta = null)
        {
            GameObject gameObject = CreateRect("Text", parent, anchorMin, anchorMax);
            RectTransform rect = gameObject.GetComponent<RectTransform>();
            if (sizeDelta.HasValue)
            {
                rect.sizeDelta = sizeDelta.Value;
            }
            Text text = gameObject.AddComponent<Text>();
            text.font = GetFont();
            text.text = value;
            text.fontSize = size;
            text.alignment = alignment;
            text.color = Color.white;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            return text;
        }

        public static Button Button(
            Transform parent,
            string label,
            Action action,
            Vector2 anchorMin,
            Vector2 anchorMax)
        {
            GameObject gameObject = CreateRect(label + "Button", parent, anchorMin, anchorMax);
            Image image = gameObject.AddComponent<Image>();
            image.color = new Color(0.18f, 0.34f, 0.5f, 0.96f);
            Button button = gameObject.AddComponent<Button>();
            ColorBlock colors = button.colors;
            colors.highlightedColor = new Color(0.28f, 0.5f, 0.72f);
            colors.pressedColor = new Color(0.1f, 0.22f, 0.35f);
            colors.disabledColor = new Color(0.18f, 0.18f, 0.18f, 0.7f);
            button.colors = colors;
            if (action != null)
            {
                button.onClick.AddListener(() => action());
            }
            Text text = Text(gameObject.transform, label, 22, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one);
            text.raycastTarget = false;
            return button;
        }

        public static Button LayoutButton(Transform parent, string label, Action action)
        {
            Button button = Button(parent, label, action, Vector2.zero, Vector2.one);
            LayoutElement layout = button.gameObject.AddComponent<LayoutElement>();
            layout.minHeight = 58f;
            layout.preferredHeight = 58f;
            return button;
        }

        public static InputField Input(
            Transform parent,
            string placeholderValue,
            bool password,
            Vector2 anchorMin,
            Vector2 anchorMax)
        {
            GameObject gameObject = CreateRect("Input", parent, anchorMin, anchorMax);
            Image image = gameObject.AddComponent<Image>();
            image.color = new Color(1f, 1f, 1f, 0.12f);
            InputField input = gameObject.AddComponent<InputField>();
            Text value = Text(gameObject.transform, string.Empty, 21, TextAnchor.MiddleLeft,
                new Vector2(0.04f, 0f), new Vector2(0.96f, 1f));
            Text placeholder = Text(gameObject.transform, placeholderValue, 20, TextAnchor.MiddleLeft,
                new Vector2(0.04f, 0f), new Vector2(0.96f, 1f));
            placeholder.color = new Color(1f, 1f, 1f, 0.45f);
            input.textComponent = value;
            input.placeholder = placeholder;
            input.contentType = password ? InputField.ContentType.Password : InputField.ContentType.Standard;
            return input;
        }

        public static Dropdown Dropdown(Transform parent, Vector2 anchorMin, Vector2 anchorMax)
        {
            GameObject root = CreateRect("ProfileDropdown", parent, anchorMin, anchorMax);
            Image image = root.AddComponent<Image>();
            image.color = new Color(0.12f, 0.2f, 0.28f, 0.98f);
            Dropdown dropdown = root.AddComponent<Dropdown>();
            Text caption = Text(root.transform, string.Empty, 20, TextAnchor.MiddleLeft,
                new Vector2(0.05f, 0f), new Vector2(0.86f, 1f));
            Text arrow = Text(root.transform, "▼", 18, TextAnchor.MiddleCenter,
                new Vector2(0.86f, 0f), new Vector2(1f, 1f));
            arrow.raycastTarget = false;

            GameObject template = Panel(root.transform, "Template", new Color(0.08f, 0.12f, 0.18f, 0.98f),
                new Vector2(0f, 0f), new Vector2(1f, 0f));
            RectTransform templateRect = template.GetComponent<RectTransform>();
            templateRect.pivot = new Vector2(0.5f, 1f);
            templateRect.sizeDelta = new Vector2(0f, 160f);
            templateRect.anchoredPosition = Vector2.zero;
            ScrollRect scroll = template.AddComponent<ScrollRect>();
            // UGUI Mask 需要一个具有有效 alpha 的 Graphic 来写入模板缓冲。
            // Color.clear 会让部分平台把整个下拉内容裁掉；Graphic 本身通过
            // showMaskGraphic=false 隐藏即可，不应把颜色 alpha 设为 0。
            GameObject viewport = Panel(template.transform, "Viewport", Color.white);
            viewport.AddComponent<Mask>().showMaskGraphic = false;
            GameObject content = CreateRect("Content", viewport.transform, new Vector2(0f, 1f), new Vector2(1f, 1f));
            RectTransform contentRect = content.GetComponent<RectTransform>();
            contentRect.pivot = new Vector2(0.5f, 1f);
            GameObject item = CreateRect("Item", content.transform, new Vector2(0f, 1f), new Vector2(1f, 1f));
            RectTransform itemRect = item.GetComponent<RectTransform>();
            itemRect.sizeDelta = new Vector2(0f, 40f);
            itemRect.pivot = new Vector2(0.5f, 1f);
            Toggle toggle = item.AddComponent<Toggle>();
            Text itemText = Text(item.transform, "Option", 20, TextAnchor.MiddleLeft,
                new Vector2(0.05f, 0f), new Vector2(0.95f, 1f));
            toggle.targetGraphic = itemText;
            scroll.viewport = viewport.GetComponent<RectTransform>();
            scroll.content = contentRect;
            dropdown.captionText = caption;
            dropdown.template = templateRect;
            dropdown.itemText = itemText;
            template.SetActive(false);
            return dropdown;
        }

        public static GameObject ScrollList(
            Transform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            out RectTransform content)
        {
            GameObject root = Panel(parent, "Scroll", new Color(0f, 0f, 0f, 0.2f), anchorMin, anchorMax);
            ScrollRect scroll = root.AddComponent<ScrollRect>();
            // 与 Dropdown 一致，使用有效的遮罩 Graphic，避免房间行文字被透明 Mask 裁掉。
            GameObject viewport = Panel(root.transform, "Viewport", Color.white);
            Mask mask = viewport.AddComponent<Mask>();
            mask.showMaskGraphic = false;
            GameObject contentObject = CreateRect("Content", viewport.transform, new Vector2(0f, 1f), new Vector2(1f, 1f));
            content = contentObject.GetComponent<RectTransform>();
            content.pivot = new Vector2(0.5f, 1f);
            VerticalLayoutGroup layout = contentObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 7f;
            layout.childControlHeight = true;
            layout.childForceExpandHeight = false;
            ContentSizeFitter fitter = contentObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport.GetComponent<RectTransform>();
            scroll.content = content;
            scroll.horizontal = false;
            return root;
        }

        private static GameObject CreateRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax)
        {
            GameObject gameObject = new GameObject(name, typeof(RectTransform));
            RectTransform rect = gameObject.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return gameObject;
        }

        private static Font GetFont()
        {
            if (font == null)
            {
                font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            }
            return font;
        }
    }
}
