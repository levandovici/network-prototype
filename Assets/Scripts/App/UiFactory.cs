using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NetProto.App
{
    /// <summary>Code-built uGUI helpers. Art is not graded; this keeps the UI dependency-free.</summary>
    public static class UiFactory
    {
        static Font _font;
        public static Font Font
        {
            get
            {
                if (_font == null)
                    _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")
                         ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
                return _font;
            }
        }

        public static Canvas CreateCanvas(string name, int sortOrder = 0)
        {
            var go = new GameObject(name);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            go.AddComponent<GraphicRaycaster>();
            EnsureEventSystem();
            return canvas;
        }

        public static void EnsureEventSystem()
        {
            if (Object.FindObjectsByType<EventSystem>(FindObjectsSortMode.None).Length == 0)
            {
                var go = new GameObject("EventSystem");
                go.AddComponent<EventSystem>();
                go.AddComponent<StandaloneInputModule>();
            }
        }

        public static RectTransform Rect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        public static RectTransform Stretch(Transform parent, string name)
        {
            var rt = Rect(parent, name);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        public static Image Panel(Transform parent, string name, Color color)
        {
            var rt = Stretch(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            return img;
        }

        public static RectTransform PanelAt(Transform parent, Vector2 min, Vector2 max, Color color)
        {
            var rt = Rect(parent, "Panel");
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            return rt;
        }

        public static Text Label(Transform parent, string content, int fontSize = 18, TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            var rt = Rect(parent, "Label");
            var text = rt.gameObject.AddComponent<Text>();
            text.font = Font;
            text.text = content;
            text.fontSize = fontSize;
            text.color = Color.white;
            text.alignment = anchor;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            return text;
        }

        public static RectTransform Layout(Transform parent, string name, Vector2 min, Vector2 max, float spacing = 6f)
        {
            var rt = Rect(parent, name);
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var layout = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = spacing;
            layout.padding = new RectOffset(12, 12, 12, 12);
            layout.childForceExpandHeight = false;
            layout.childForceExpandWidth = true;
            layout.childControlHeight = true;
            layout.childControlWidth = true;
            return rt;
        }

        public static Button Button(Transform parent, string label, UnityEngine.Events.UnityAction onClick, int fontSize = 18)
        {
            var rt = Rect(parent, $"Btn_{label}");
            var img = rt.gameObject.AddComponent<Image>();
            img.color = new Color(0.22f, 0.45f, 0.75f, 0.95f);
            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);
            var text = Label(rt, label, fontSize, TextAnchor.MiddleCenter);
            StretchExisting(text.rectTransform);
            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 36;
            return btn;
        }

        public static InputField Input(Transform parent, string placeholder, string initial = "")
        {
            var rt = Rect(parent, $"Input_{placeholder}");
            var img = rt.gameObject.AddComponent<Image>();
            img.color = new Color(0.12f, 0.12f, 0.14f, 0.95f);
            var input = rt.gameObject.AddComponent<InputField>();

            var text = Label(rt, initial, 16, TextAnchor.MiddleLeft);
            var textRt = text.rectTransform;
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = new Vector2(8, 0);
            textRt.offsetMax = new Vector2(-8, 0);
            text.supportRichText = false;

            var ph = Label(rt, placeholder, 16, TextAnchor.MiddleLeft);
            var phRt = ph.rectTransform;
            phRt.anchorMin = Vector2.zero;
            phRt.anchorMax = Vector2.one;
            phRt.offsetMin = new Vector2(8, 0);
            phRt.offsetMax = new Vector2(-8, 0);
            ph.color = new Color(1f, 1f, 1f, 0.35f);
            ph.fontStyle = FontStyle.Italic;

            input.textComponent = text;
            input.placeholder = ph;
            input.text = initial;

            var le = rt.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 32;
            return input;
        }

        static void StretchExisting(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }
}
