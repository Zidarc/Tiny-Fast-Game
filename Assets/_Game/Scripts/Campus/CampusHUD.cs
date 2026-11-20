using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BoneDash
{
    /// <summary>
    /// Campus screen UI: treasury bar (gold, elixir, dark elixir, diamonds) with count-up and flying coins,
    /// the building card (upgrade / forge / fight), the current goal and short toast messages.
    /// </summary>
    public class CampusHUD : MonoBehaviour
    {
        public struct CardInfo
        {
            public string title, subtitle, level, body, action;
            public bool showCost;      // show the price row
            public bool affordable;    // green button vs grey button
            public bool clickable;     // LOCKED / MAX LEVEL cards can't be pressed
            public bool fight;         // red "FIGHT!" style
            public Cost cost;
        }

        [Header("Treasury (Gold, Elixir, Dark, Diamond)")]
        public TMP_Text[] resourceTexts;
        public RectTransform[] resourceIcons;
        public Sprite[] resourceSprites;

        [Header("Building card")]
        public RectTransform card;
        public TMP_Text cardTitle;
        public TMP_Text cardSubtitle;
        public TMP_Text cardLevel;
        public TMP_Text cardBody;
        public GameObject[] costItems;
        public TMP_Text[] costTexts;
        public Button actionButton;
        public TMP_Text actionLabel;
        public Image actionImage;
        public Sprite buttonGood, buttonOff, buttonFight;

        [Header("Messages")]
        public TMP_Text objectiveText;
        public TMP_Text toastText;
        public Button homeButton;
        public Button zoomButton;
        public Image zoomIcon;
        public Sprite zoomOutSprite, zoomInSprite;
        public RectTransform flyLayer;

        readonly int[] shown = new int[4];
        readonly float[] punch = new float[4];
        float toastTimer, cardAnim = 1f, toastAnim = 1f, lastTick;
        Camera cam;

        // Awake (not Start): CampusManager.Start already shows the welcome toast, which Start would hide again.
        void Awake()
        {
            cam = Camera.main;
            actionButton.onClick.AddListener(() => { if (CampusManager.Instance != null) CampusManager.Instance.DoAction(); });
            homeButton.onClick.AddListener(() => { AudioManager.Play(Sfx.Click); SceneManager.LoadScene(SceneNames.MainMenu); });
            zoomButton.onClick.AddListener(() => { if (CampusManager.Instance != null) CampusManager.Instance.ToggleOverview(); });
            card.gameObject.SetActive(false);
            toastText.gameObject.SetActive(false);
            RefreshResources(true);
        }

        public void RefreshResources(bool instant)
        {
            if (!instant) return; // Update() counts up towards the new values
            for (int i = 0; i < 4; i++)
            {
                shown[i] = Economy.Get(Economy.AllRes[i]);
                resourceTexts[i].text = Format(shown[i]);
            }
        }

        public static string Format(int v) => v >= 100000 ? $"{v / 1000}K" : v >= 10000 ? $"{v / 1000f:0.0}K" : v.ToString();

        void Update()
        {
            for (int i = 0; i < 4; i++)
            {
                int target = Economy.Get(Economy.AllRes[i]);
                if (shown[i] != target)
                {
                    int step = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(target - shown[i]) * 5f * Time.unscaledDeltaTime));
                    shown[i] = (int)Mathf.MoveTowards(shown[i], target, step);
                    resourceTexts[i].text = Format(shown[i]);
                }
                punch[i] = Mathf.MoveTowards(punch[i], 0f, Time.unscaledDeltaTime * 4f);
                resourceIcons[i].localScale = Vector3.one * (1f + 0.35f * punch[i]);
            }

            if (cardAnim < 1f)
            {
                cardAnim = Mathf.Min(1f, cardAnim + Time.unscaledDeltaTime * 5f);
                card.localScale = Vector3.one * EaseBack(cardAnim);
            }
            if (toastTimer > 0f)
            {
                toastTimer -= Time.unscaledDeltaTime;
                toastAnim = Mathf.Min(1f, toastAnim + Time.unscaledDeltaTime * 5f);
                toastText.transform.localScale = Vector3.one * EaseBack(toastAnim);
                toastText.alpha = Mathf.Clamp01(toastTimer / 0.4f);
                if (toastTimer <= 0f) toastText.gameObject.SetActive(false);
            }
        }

        static float EaseBack(float x)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
        }

        // ---------------------------------------------------------------- card

        public bool CardVisible => card.gameObject.activeSelf;

        public void ShowCard(CardInfo c)
        {
            if (!card.gameObject.activeSelf)
            {
                card.gameObject.SetActive(true);
                cardAnim = 0f;
                card.localScale = Vector3.one * 0.01f;
            }
            cardTitle.text = c.title;
            cardSubtitle.text = c.subtitle;
            cardLevel.text = c.level;
            cardBody.text = c.body;
            for (int i = 0; i < 4; i++)
            {
                int need = c.showCost ? c.cost.Get(Economy.AllRes[i]) : 0;
                costItems[i].SetActive(need > 0);
                if (need <= 0) continue;
                costTexts[i].text = Format(need);
                costTexts[i].color = Economy.Get(Economy.AllRes[i]) >= need ? Color.white : new Color(1f, 0.42f, 0.42f);
            }
            actionLabel.text = c.action;
            actionButton.interactable = c.clickable;
            actionImage.sprite = c.fight ? buttonFight : (c.affordable ? buttonGood : buttonOff);
        }

        public void HideCard()
        {
            if (card.gameObject.activeSelf) card.gameObject.SetActive(false);
        }

        // ---------------------------------------------------------------- messages

        public void SetZoomIcon(bool overview) => zoomIcon.sprite = overview ? zoomInSprite : zoomOutSprite;

        public void SetObjective(string text)
        {
            string s = string.IsNullOrEmpty(text) ? "" : "GOAL:  " + text;
            if (objectiveText.text != s) objectiveText.text = s;
        }

        public void Toast(string message, bool bad = false)
        {
            toastText.text = message;
            toastText.color = bad ? new Color(1f, 0.5f, 0.5f) : new Color(1f, 0.88f, 0.35f);
            toastText.gameObject.SetActive(true);
            toastTimer = 2.4f;
            toastAnim = 0f;
        }

        // ---------------------------------------------------------------- flying coins

        /// <summary>Little currency icons fly from a world position to the treasury bar.</summary>
        public void Fly(Res r, Vector3 worldPos, int count)
        {
            if (cam == null) cam = Camera.main;
            if (cam == null || flyLayer == null || !isActiveAndEnabled) return;
            Vector3 sp = cam.WorldToScreenPoint(worldPos);
            if (sp.z < 0f) return;
            StartCoroutine(FlyBurst((int)r, sp, Mathf.Clamp(count, 1, 14)));
        }

        IEnumerator FlyBurst(int i, Vector3 screenStart, int count)
        {
            for (int k = 0; k < count; k++)
            {
                StartCoroutine(FlyOne(i, screenStart + (Vector3)(Random.insideUnitCircle * 45f)));
                yield return new WaitForSecondsRealtime(0.045f);
            }
        }

        IEnumerator FlyOne(int i, Vector3 screenFrom)
        {
            var go = new GameObject("FlyIcon", typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(flyLayer, false);
            rt.sizeDelta = new Vector2(58f, 58f);
            var img = go.GetComponent<Image>();
            img.sprite = resourceSprites[i];
            img.color = Miner.Colour(Economy.AllRes[i]);
            img.raycastTarget = false;
            img.preserveAspect = true;

            RectTransformUtility.ScreenPointToLocalPointInRectangle(flyLayer, screenFrom, null, out Vector2 a);
            Vector2 targetScreen = RectTransformUtility.WorldToScreenPoint(null, resourceIcons[i].position);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(flyLayer, targetScreen, null, out Vector2 b);
            Vector2 mid = (a + b) * 0.5f + new Vector2(Random.Range(-160f, 160f), Random.Range(120f, 260f));
            float dur = Random.Range(0.45f, 0.7f);
            for (float t = 0f; t < dur; t += Time.unscaledDeltaTime)
            {
                float k = t / dur;
                k *= k; // accelerate into the bar
                rt.anchoredPosition = Vector2.Lerp(Vector2.Lerp(a, mid, k), Vector2.Lerp(mid, b, k), k);
                rt.localScale = Vector3.one * Mathf.Lerp(1.35f, 0.75f, k);
                yield return null;
            }
            punch[i] = 1f;
            if (Time.unscaledTime - lastTick > 0.07f)
            {
                lastTick = Time.unscaledTime;
                AudioManager.Play(Sfx.Gem); // coin "tick" as it lands in the treasury
            }
            Destroy(go);
        }
    }
}
