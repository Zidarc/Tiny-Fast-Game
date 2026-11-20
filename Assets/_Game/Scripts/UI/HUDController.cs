using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BoneDash
{
    /// <summary>
    /// Everything on screen during a round: hearts, timer, score, combo, countdown,
    /// pause menu and the results panel. It only LISTENS to GameManager events,
    /// so game logic and UI stay separate (easy to change the look without breaking rules).
    /// </summary>
    public class HUDController : MonoBehaviour
    {
        [Header("Top bar")]
        public Image[] hearts;
        public Color heartFull = Color.white;
        public Color heartEmpty = new Color(1f, 1f, 1f, 0.18f);
        public TMP_Text timerText;
        public TMP_Text scoreText;
        public TMP_Text comboText;
        public Button pauseButton;

        [Header("Centre messages")]
        public TMP_Text countdownText;
        public TMP_Text announceText;

        [Header("Controls (hidden on menus)")]
        public GameObject controlsRoot;

        [Header("Pause panel")]
        public GameObject pausePanel;
        public Button resumeButton;
        public Button pauseRestartButton;
        public Button pauseMenuButton;
        public Button soundButton;
        public TMP_Text soundButtonLabel;

        [Header("Results panel")]
        public GameObject resultsPanel;
        public TMP_Text resultsTitle;
        public TMP_Text resultsScore;
        public TMP_Text resultsBest;
        public TMP_Text resultsStats;
        public TMP_Text resultsReward;
        public GameObject newBestBadge;
        public Image[] stars;
        public Color starOn = new Color(1f, 0.82f, 0.2f);
        public Color starOff = new Color(0.2f, 0.18f, 0.27f, 1f); // dark silhouette = not earned
        public Button retryButton;
        public Button menuButton;

        GameManager gm;
        int shownScore, shownSecs = -1;
        float scorePunch, announceTimer;
        Coroutine countdownRoutine;

        void Start()
        {
            gm = GameManager.Instance;
            gm.ScoreChanged += OnScore;
            gm.HeartsChanged += OnHearts;
            gm.ComboChanged += OnCombo;
            gm.StateChanged += OnState;
            gm.CountdownTick += OnCountdown;
            gm.Announce += OnAnnounce;

            pauseButton.onClick.AddListener(gm.Pause);
            resumeButton.onClick.AddListener(gm.Resume);
            pauseRestartButton.onClick.AddListener(gm.Restart);
            pauseMenuButton.onClick.AddListener(gm.GoToCampus);
            retryButton.onClick.AddListener(gm.Restart);
            menuButton.onClick.AddListener(gm.GoToCampus);
            soundButton.onClick.AddListener(ToggleSound);

            pausePanel.SetActive(false);
            resultsPanel.SetActive(false);
            countdownText.gameObject.SetActive(false);
            announceText.gameObject.SetActive(false);
            comboText.gameObject.SetActive(false);
            OnHearts(gm.Hearts);
            OnScore(gm.Score);
            RefreshSoundLabel();
        }

        void OnDestroy()
        {
            if (gm == null) return;
            gm.ScoreChanged -= OnScore;
            gm.HeartsChanged -= OnHearts;
            gm.ComboChanged -= OnCombo;
            gm.StateChanged -= OnState;
            gm.CountdownTick -= OnCountdown;
            gm.Announce -= OnAnnounce;
        }

        void Update()
        {
            // timer: m:ss, turns red in the last 10 seconds
            float t = Mathf.Max(0f, gm.TimeLeft);
            int secs = Mathf.CeilToInt(t);
            if (secs != shownSecs) { shownSecs = secs; timerText.text = $"{secs / 60}:{secs % 60:00}"; } // only rebuild text when it changes
            timerText.color = t <= 10f && gm.IsPlaying ? Color.Lerp(Color.white, new Color(1f, 0.3f, 0.3f), Mathf.PingPong(Time.time * 3f, 1f)) : Color.white;

            // score counts up quickly instead of jumping (feels rewarding)
            if (shownScore != gm.Score)
            {
                shownScore = (int)Mathf.MoveTowards(shownScore, gm.Score, Mathf.Max(1f, Mathf.Abs(gm.Score - shownScore) * 10f * Time.unscaledDeltaTime));
                scoreText.text = shownScore.ToString();
            }
            scorePunch = Mathf.MoveTowards(scorePunch, 0f, Time.unscaledDeltaTime * 4f);
            scoreText.transform.localScale = Vector3.one * (1f + 0.25f * scorePunch);

            if (announceTimer > 0f)
            {
                announceTimer -= Time.unscaledDeltaTime;
                if (announceTimer <= 0f) announceText.gameObject.SetActive(false);
            }

            // Android back button arrives as the Escape key.
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                if (gm.State == GameState.Playing) gm.Pause();
                else if (gm.State == GameState.Paused) gm.Resume();
            }
        }

        void OnScore(int s) => scorePunch = 1f;

        void OnHearts(int h)
        {
            for (int i = 0; i < hearts.Length; i++)
            {
                hearts[i].color = i < h ? heartFull : heartEmpty;
                hearts[i].transform.localScale = Vector3.one * (i < h ? 1f : 0.8f);
            }
        }

        void OnCombo(int combo, float window)
        {
            comboText.gameObject.SetActive(combo > 1);
            comboText.text = $"COMBO x{combo}";
            comboText.transform.localScale = Vector3.one * 1.3f;
            StopCoroutine(nameof(ShrinkCombo));
            StartCoroutine(nameof(ShrinkCombo));
        }

        IEnumerator ShrinkCombo()
        {
            for (float t = 0f; t < 0.2f; t += Time.unscaledDeltaTime)
            {
                comboText.transform.localScale = Vector3.one * Mathf.Lerp(1.3f, 1f, t / 0.2f);
                yield return null;
            }
            comboText.transform.localScale = Vector3.one;
        }

        void OnCountdown(int n)
        {
            if (countdownRoutine != null) StopCoroutine(countdownRoutine);
            countdownRoutine = StartCoroutine(CountdownPop(n == 0 ? "GO!" : n.ToString()));
        }

        IEnumerator CountdownPop(string text)
        {
            countdownText.gameObject.SetActive(true);
            countdownText.text = text;
            for (float t = 0f; t < 0.9f; t += Time.unscaledDeltaTime)
            {
                float k = t / 0.9f;
                countdownText.transform.localScale = Vector3.one * Mathf.Lerp(1.6f, 1f, Mathf.Min(1f, k * 4f));
                countdownText.alpha = k < 0.7f ? 1f : Mathf.Lerp(1f, 0f, (k - 0.7f) / 0.3f);
                yield return null;
            }
            countdownText.gameObject.SetActive(false);
        }

        void OnAnnounce(string message)
        {
            announceText.text = message;
            announceText.gameObject.SetActive(true);
            announceTimer = 2.2f;
        }

        void OnState(GameState s)
        {
            pausePanel.SetActive(s == GameState.Paused);
            if (controlsRoot != null) controlsRoot.SetActive(s == GameState.Playing || s == GameState.Countdown);
            pauseButton.gameObject.SetActive(s == GameState.Playing);
            if (s == GameState.GameOver) StartCoroutine(ShowResults());
        }

        IEnumerator ShowResults()
        {
            yield return new WaitForSecondsRealtime(gm.Won ? 1.2f : 0.3f);
            resultsPanel.SetActive(true);
            resultsTitle.text = gm.Won ? "YOU SURVIVED!" : "DEFEATED";
            resultsTitle.color = gm.Won ? new Color(1f, 0.85f, 0.3f) : new Color(1f, 0.45f, 0.45f);
            resultsScore.text = gm.Score.ToString();
            resultsBest.text = gm.Rank > 0 ? $"BEST  {GameManager.BestScore}   •   TOP 5: #{gm.Rank}" : $"BEST  {GameManager.BestScore}";
            resultsStats.text = $"Gems {gm.GemsCollected}   •   Skeletons smashed {gm.SkeletonsSmashed}";
            resultsReward.text = $"+{gm.DiamondsEarned} DIAMONDS";
            newBestBadge.SetActive(gm.NewBest);

            int earned = gm.StarsEarned();
            for (int i = 0; i < stars.Length; i++)
            {
                stars[i].color = starOff;
                stars[i].transform.localScale = Vector3.one;
            }
            for (int i = 0; i < earned && i < stars.Length; i++)
            {
                yield return new WaitForSecondsRealtime(0.35f);
                stars[i].color = starOn;
                AudioManager.Play(Sfx.Gem);
                for (float t = 0f; t < 0.2f; t += Time.unscaledDeltaTime)
                {
                    stars[i].transform.localScale = Vector3.one * Mathf.Lerp(1.6f, 1f, t / 0.2f);
                    yield return null;
                }
                stars[i].transform.localScale = Vector3.one;
            }
        }

        void ToggleSound()
        {
            AudioManager.Muted = !AudioManager.Muted;
            RefreshSoundLabel();
        }

        void RefreshSoundLabel()
        {
            if (soundButtonLabel != null) soundButtonLabel.text = AudioManager.Muted ? "SOUND: OFF" : "SOUND: ON";
        }
    }
}
