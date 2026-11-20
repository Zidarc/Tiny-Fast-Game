using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace BoneDash.EditorTools
{
    /// <summary>Small helpers that create uGUI objects from code (Canvas, Image, Text, Button...).</summary>
    public static class UIFactory
    {
        public static TMP_FontAsset Font;
        public static Material FontOutline;   // outline preset for big titles

        static Sprite roundedSprite;
        public static Sprite Rounded
        {
            get
            {
                if (roundedSprite == null) roundedSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
                return roundedSprite;
            }
        }

        public static Sprite LoadSprite(string path)
        {
            var s = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (s == null) Debug.LogWarning("[BoneDash] Sprite missing: " + path);
            return s;
        }

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI");
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        /// <summary>anchor = (x,y) in 0..1 of the parent; pivot same as anchor by default.</summary>
        public static RectTransform Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot ?? anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        public static RectTransform Stretch(RectTransform rt, float inset = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
            return rt;
        }

        public static Image Image(string name, Transform parent, Sprite sprite, Color color, bool raycast = false, bool sliced = false)
        {
            var rt = Rect(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = raycast;
            if (sliced && sprite != null) img.type = UnityEngine.UI.Image.Type.Sliced;
            else img.preserveAspect = sprite != null;
            return img;
        }

        public static TextMeshProUGUI Text(string name, Transform parent, string text, float size, Color color,
            TextAlignmentOptions align = TextAlignmentOptions.Center, bool outline = false)
        {
            var rt = Rect(name, parent);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (Font != null) t.font = Font;
            if (outline && FontOutline != null) t.fontSharedMaterial = FontOutline;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            return t;
        }

        /// <summary>A Kenney-style button: sprite background + label (+ optional icon) + squish FX.</summary>
        public static Button Button(string name, Transform parent, Sprite bg, Color bgColor, string label, float fontSize,
            Vector2 anchor, Vector2 pos, Vector2 size, Sprite icon = null)
        {
            var img = Image(name, parent, bg, bgColor, true, true);
            if (bg == null) { img.sprite = Rounded; img.type = UnityEngine.UI.Image.Type.Sliced; }
            Place(img.rectTransform, anchor, pos, size);
            var btn = img.gameObject.AddComponent<Button>();
            var colors = btn.colors;
            colors.highlightedColor = new Color(1f, 1f, 1f, 1f);
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            colors.fadeDuration = 0.05f;
            btn.colors = colors;
            img.gameObject.AddComponent<UIButtonFX>();

            if (!string.IsNullOrEmpty(label))
            {
                var t = Text("Label", img.transform, label, fontSize, Color.white, TextAlignmentOptions.Center, true);
                Stretch(t.rectTransform);
                t.margin = new Vector4(icon != null ? size.y * 0.7f : 10f, 0f, 10f, 8f);
            }
            if (icon != null)
            {
                var ic = Image("Icon", img.transform, icon, Color.white);
                float s = size.y * 0.55f;
                if (string.IsNullOrEmpty(label)) Place(ic.rectTransform, new Vector2(0.5f, 0.55f), Vector2.zero, new Vector2(s, s));
                else Place(ic.rectTransform, new Vector2(0f, 0.55f), new Vector2(size.y * 0.45f, 0f), new Vector2(s, s), new Vector2(0.5f, 0.5f));
            }
            return btn;
        }

        public static Canvas Canvas(string name, int sortOrder = 0)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI");
            var c = go.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = sortOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f; // phones are wide AND tall-ish: balance both
            go.AddComponent<GraphicRaycaster>();
            return c;
        }

        public static GameObject Dim(Transform parent, string name, float alpha = 0.65f)
        {
            var img = Image(name, parent, null, new Color(0.04f, 0.03f, 0.08f, alpha), true);
            Stretch(img.rectTransform);
            return img.gameObject;
        }

        public static Image Panel(Transform parent, string name, Vector2 size, Color color)
        {
            var img = Image(name, parent, Rounded, color, true, true);
            img.pixelsPerUnitMultiplier = 0.35f; // bigger rounded corners
            Place(img.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, size);
            return img;
        }
    }
}
