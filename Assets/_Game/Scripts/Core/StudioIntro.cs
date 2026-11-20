using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BoneDash
{
    /// <summary>
    /// Studio intro card shown once when the app starts (Supercell-style): black screen,
    /// the maker's name fades in, then the whole card fades away to the main menu.
    /// Built entirely from code at runtime, so no scene or prefab changes are needed.
    /// Tap anywhere to skip.
    /// </summary>
    public class StudioIntro : MonoBehaviour
    {
        public const string Name = "TEAM TAFREEH";
        public const string Title = "PRESENTS";

        static bool shown;
        /// <summary>Set true to never show the intro (tests do this automatically in batch mode).</summary>
        public static bool Disabled { get; set; }

        CanvasGroup card, text;
        RectTransform nameRect;
        bool skip;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (shown || Disabled || Application.isBatchMode) return;
            shown = true;
            var go = new GameObject("StudioIntro");
            DontDestroyOnLoad(go);
            go.AddComponent<StudioIntro>().Build();
        }

        void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000; // above every game UI
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            gameObject.AddComponent<GraphicRaycaster>(); // the black image eats taps so the menu can't be pressed behind it

            card = gameObject.AddComponent<CanvasGroup>();
            var black = NewChild<Image>("Black", transform);
            Stretch(black.rectTransform);
            black.color = Color.black;

            var textRoot = new GameObject("Text", typeof(RectTransform)).GetComponent<RectTransform>();
            textRoot.SetParent(transform, false);
            Stretch(textRoot);
            text = textRoot.gameObject.AddComponent<CanvasGroup>();
            text.alpha = 0;

            // Reuse the game's font (LilitaOne) from whatever text is already in the scene.
            var existing = FindFirstObjectByType<TMP_Text>();
            var font = existing != null ? existing.font : TMP_Settings.defaultFontAsset;

            var nameText = Label(textRoot, "Name", Name, font, 112, Color.white, new Vector2(0, 40));
            nameText.characterSpacing = 6;
            nameRect = nameText.rectTransform;

            var line = NewChild<Image>("Line", textRoot);
            line.rectTransform.sizeDelta = new Vector2(560, 5);
            line.rectTransform.anchoredPosition = new Vector2(0, -42);
            line.color = new Color(1f, 0.78f, 0.25f); // gold accent

            var title = Label(textRoot, "Title", Title, font, 52, new Color(1f, 0.78f, 0.25f), new Vector2(0, -100));
            title.characterSpacing = 28;

            StartCoroutine(Play());
        }

        void Update()
        {
            var p = Pointer.current;
            if (p != null && p.press.wasPressedThisFrame) skip = true;
        }

        IEnumerator Play()
        {
            yield return Wait(0.35f);
            // Name fades in while gently growing (0.94 -> 1.0 scale).
            for (float t = 0; t < 1f && !skip; t += Time.unscaledDeltaTime / 0.8f)
            {
                float e = 1f - Mathf.Pow(1f - t, 3f); // ease-out
                text.alpha = e;
                nameRect.localScale = Vector3.one * Mathf.Lerp(0.94f, 1f, e);
                yield return null;
            }
            text.alpha = 1; nameRect.localScale = Vector3.one;
            SaveShotIfAsked();
            yield return Wait(1.7f);
            yield return Fade(text, 0.45f);
            yield return Fade(card, 0.5f);
            Destroy(gameObject);
        }

        // With "-bonedash-shots <folder>" on the command line, save a picture of the card (used to check builds).
        static void SaveShotIfAsked()
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i] == "-bonedash-shots")
                    ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(args[i + 1], "00_studio_intro.png"));
        }

        IEnumerator Wait(float seconds)
        {
            for (float t = 0; t < seconds && !skip; t += Time.unscaledDeltaTime) yield return null;
        }

        static IEnumerator Fade(CanvasGroup g, float seconds)
        {
            float start = g.alpha;
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / seconds)
            {
                g.alpha = Mathf.Lerp(start, 0, t);
                yield return null;
            }
            g.alpha = 0;
        }

        static TextMeshProUGUI Label(Transform parent, string name, string value, TMP_FontAsset font, float size, Color color, Vector2 pos)
        {
            var t = NewChild<TextMeshProUGUI>(name, parent);
            t.font = font;
            t.text = value;
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.raycastTarget = false;
            t.rectTransform.sizeDelta = new Vector2(1800, 160);
            t.rectTransform.anchoredPosition = pos;
            return t;
        }

        static T NewChild<T>(string name, Transform parent) where T : Component
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go.AddComponent<T>();
        }

        static void Stretch(RectTransform r)
        {
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
            r.offsetMin = r.offsetMax = Vector2.zero;
        }
    }
}
