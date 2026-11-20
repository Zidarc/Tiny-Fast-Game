using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BoneDash
{
    /// <summary>Main menu: Play, How to play, Sound toggle, Quit, and the best score.</summary>
    public class MainMenuController : MonoBehaviour
    {
        public Button playButton;
        public Button howToButton;
        public Button soundButton;
        public Button quitButton;
        public TMP_Text soundLabel;
        public TMP_Text bestScoreText;
        public GameObject howToPanel;
        public Button howToCloseButton;
        public Button scoresButton;
        public GameObject scoresPanel;
        public TMP_Text scoresList;
        public Button scoresCloseButton;

        const string SeenHowToKey = "BoneDash.SeenHowTo";

        void Start()
        {
            Time.timeScale = 1f;
            playButton.onClick.AddListener(Play);
            howToButton.onClick.AddListener(() => howToPanel.SetActive(true));
            howToCloseButton.onClick.AddListener(CloseHowTo);
            scoresButton.onClick.AddListener(ShowScores);
            scoresCloseButton.onClick.AddListener(() => scoresPanel.SetActive(false));
            scoresPanel.SetActive(false);
            soundButton.onClick.AddListener(ToggleSound);
            quitButton.onClick.AddListener(Quit);
            // first launch: explain the controls once (a very common mobile pattern)
            howToPanel.SetActive(PlayerPrefs.GetInt(SeenHowToKey, 0) == 0);

            int best = GameManager.BestScore;
            bestScoreText.text = best > 0
                ? $"BEST SCORE  {best}    •    CAMPUS: MAIN HALL LV {Economy.Level(Balance.MainHall)}    •    {Economy.Get(Res.Diamond)} DIAMONDS"
                : "Mine gold and elixir, upgrade your tiny FAST campus, fight skeletons for diamonds!";
            RefreshSound();
            if (AudioManager.Instance != null) AudioManager.Instance.PlayMenuMusic();
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.escapeKey.wasPressedThisFrame) // Android back button
            {
                if (howToPanel.activeSelf) CloseHowTo();
                else if (scoresPanel.activeSelf) scoresPanel.SetActive(false);
                else Quit();
            }
            if (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) Play();
        }

        /// <summary>PLAY opens the tiny campus (the home base); the arena is entered from there.</summary>
        public void Play() => SceneManager.LoadScene(SceneNames.Campus);

        void CloseHowTo()
        {
            howToPanel.SetActive(false);
            PlayerPrefs.SetInt(SeenHowToKey, 1);
            PlayerPrefs.Save();
        }

        void ShowScores()
        {
            var list = ScoreBoard.Load();
            if (list.Count == 0) scoresList.text = "No scores yet." + "\n" + "Go smash some skeletons!";
            else
            {
                var sb = new System.Text.StringBuilder();
                string[] medals = { "<color=#ffd34d>", "<color=#d9e2ef>", "<color=#e09a5b>", "", "" };
                for (int i = 0; i < list.Count; i++)
                    sb.AppendLine($"{medals[i]}{i + 1}.   {list[i]}{(medals[i].Length > 0 ? "</color>" : "")}");
                scoresList.text = sb.ToString();
            }
            scoresPanel.SetActive(true);
        }

        void ToggleSound()
        {
            AudioManager.Muted = !AudioManager.Muted;
            RefreshSound();
        }

        void RefreshSound() => soundLabel.text = AudioManager.Muted ? "SOUND: OFF" : "SOUND: ON";

        void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
