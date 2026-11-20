using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BoneDash
{
    public enum GameState { Countdown, Playing, Paused, GameOver }

    /// <summary>
    /// The "brain" of the Game scene. Owns score, timer, hearts, combo and the game state.
    /// Other scripts read from it (GameManager.Instance) and listen to its events,
    /// so the UI never needs to know about the player or the enemies directly.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("Round")]
        [Tooltip("Seconds the player must survive to win the round.")]
        public float roundDuration = 90f;
        public int maxHearts = 3;
        [Tooltip("Seconds of 3-2-1 countdown before play starts.")]
        public int countdownSeconds = 3;

        [Header("Combo")]
        [Tooltip("Collect another gem within this many seconds to raise the combo multiplier.")]
        public float comboWindow = 2.5f;
        public int maxCombo = 5;

        [Header("Stars (score needed)")]
        public int twoStarScore = 150;
        public int threeStarScore = 350;

        [Header("Popups")]
        public FloatingText popupPrefab;

        public GameState State { get; private set; } = GameState.Countdown;
        public int Score { get; private set; }
        public int Hearts { get; private set; }
        public float TimeLeft { get; private set; }
        public int Combo { get; private set; } = 1;
        public int SkeletonsSmashed { get; private set; }
        public int GemsCollected { get; private set; }
        public bool Won { get; private set; }
        public bool NewBest { get; private set; }
        /// <summary>Place in the local top-5 (1 = best), 0 if not ranked.</summary>
        public int Rank { get; private set; }
        /// <summary>Diamonds paid into the campus treasury for this round (set when the round ends).</summary>
        public int DiamondsEarned { get; private set; }
        public bool IsPlaying => State == GameState.Playing;

        /// <summary>0 at the start of the round, 1 at the end. Spawners use it to ramp difficulty.</summary>
        public float Difficulty => roundDuration <= 0f ? 1f : Mathf.Clamp01(1f - TimeLeft / roundDuration);

        public event Action<int> ScoreChanged;
        public event Action<int> HeartsChanged;
        public event Action<int, float> ComboChanged;       // combo, seconds left in window
        public event Action<GameState> StateChanged;
        public event Action<int> CountdownTick;              // 3, 2, 1, then 0 = "GO!"
        public event Action<string> Announce;               // short centre-screen messages

        public const string BestScoreKey = "BoneDash.BestScore";
        public static int BestScore => PlayerPrefs.GetInt(BestScoreKey, 0);

        float comboTimer;
        bool halfwayAnnounced, finalAnnounced;

        void Awake()
        {
            Instance = this;
            Hearts = maxHearts;
            TimeLeft = roundDuration;
            Time.timeScale = 1f;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Time.timeScale = 1f;
        }

        void Start()
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlayGameMusic();
            StartCoroutine(CountdownRoutine());
        }

        IEnumerator CountdownRoutine()
        {
            yield return null; // wait one frame so every UI script has subscribed in its Start()
            SetState(GameState.Countdown);
            for (int i = countdownSeconds; i > 0; i--)
            {
                CountdownTick?.Invoke(i);
                AudioManager.Play(Sfx.CountdownBeep);
                yield return new WaitForSeconds(1f);
            }
            CountdownTick?.Invoke(0);
            AudioManager.Play(Sfx.CountdownGo);
            SetState(GameState.Playing);
            Announce?.Invoke($"DEFEND TINY FAST!  {Balance.Weapon(Economy.WeaponLevel).name}: DASH into skeletons!");
        }

        void Update()
        {
            if (State != GameState.Playing) return;

            TimeLeft -= Time.deltaTime;

            if (comboTimer > 0f)
            {
                comboTimer -= Time.deltaTime;
                if (comboTimer <= 0f) SetCombo(1);
            }

            if (!halfwayAnnounced && TimeLeft <= roundDuration * 0.5f)
            {
                halfwayAnnounced = true;
                Announce?.Invoke("Halfway! They're getting faster...");
            }
            if (!finalAnnounced && TimeLeft <= 10f)
            {
                finalAnnounced = true;
                Announce?.Invoke("Final 10 seconds!");
            }

            if (TimeLeft <= 0f)
            {
                TimeLeft = 0f;
                EndRound(true);
            }
        }

        // ---------------------------------------------------------------- scoring

        /// <summary>Gem collected: score = value x combo, and the combo grows.</summary>
        public void AddGem(int baseValue, Vector3 worldPos)
        {
            if (State != GameState.Playing) return;
            GemsCollected++;
            int gained = baseValue * Combo;
            AddScore(gained);
            ShowPopup(Combo > 1 ? $"+{gained}  x{Combo}" : $"+{gained}", worldPos, new Color(0.45f, 0.85f, 1f));
            SetCombo(Mathf.Min(Combo + 1, maxCombo));
            comboTimer = comboWindow;
        }

        /// <summary>Skeleton smashed by a dash.</summary>
        public void AddSmash(int value, Vector3 worldPos)
        {
            if (State != GameState.Playing) return;
            SkeletonsSmashed++;
            value += Balance.Weapon(Economy.WeaponLevel).smashBonus; // better weapons from the campus Armory
            AddScore(value);
            ShowPopup($"SMASH +{value}", worldPos, new Color(1f, 0.8f, 0.3f));
        }

        void AddScore(int amount)
        {
            Score += amount;
            ScoreChanged?.Invoke(Score);
        }

        void SetCombo(int value)
        {
            Combo = value;
            ComboChanged?.Invoke(Combo, comboWindow);
        }

        public void ShowPopup(string text, Vector3 worldPos, Color color)
        {
            if (popupPrefab == null) return;
            FloatingText.Spawn(popupPrefab, text, worldPos + Vector3.up * 2.6f, color);
        }

        public void SendAnnouncement(string message) => Announce?.Invoke(message);

        // ---------------------------------------------------------------- hearts

        /// <summary>Returns hearts left after the hit.</summary>
        public int LoseHeart()
        {
            if (State != GameState.Playing) return Hearts;
            Hearts = Mathf.Max(0, Hearts - 1);
            HeartsChanged?.Invoke(Hearts);
            SetCombo(1);
            comboTimer = 0f;
            return Hearts;
        }

        public bool Heal(int amount)
        {
            if (Hearts >= maxHearts) return false;
            Hearts = Mathf.Min(maxHearts, Hearts + amount);
            HeartsChanged?.Invoke(Hearts);
            return true;
        }

        // ---------------------------------------------------------------- flow

        public void EndRound(bool won)
        {
            if (State == GameState.GameOver) return;
            Won = won;
            if (Score > BestScore)
            {
                NewBest = Score > 0;
                PlayerPrefs.SetInt(BestScoreKey, Score);
                PlayerPrefs.Save();
            }
            Rank = ScoreBoard.Submit(Score);
            // pay the campus: diamonds buy better weapons at the Armory
            DiamondsEarned = Balance.ArenaReward(won, Score);
            Economy.Add(Res.Diamond, DiamondsEarned);
            Economy.LastArenaReward = DiamondsEarned;
            SetState(GameState.GameOver);
            AudioManager.Play(won ? Sfx.Win : Sfx.Lose);
        }

        public int StarsEarned()
        {
            if (!Won) return 0;
            if (Score >= threeStarScore) return 3;
            if (Score >= twoStarScore) return 2;
            return 1;
        }

        public void TogglePause()
        {
            if (State == GameState.Playing) Pause();
            else if (State == GameState.Paused) Resume();
        }

        public void Pause()
        {
            if (State != GameState.Playing) return;
            Time.timeScale = 0f;
            SetState(GameState.Paused);
        }

        public void Resume()
        {
            if (State != GameState.Paused) return;
            Time.timeScale = 1f;
            SetState(GameState.Playing);
        }

        public void Restart()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        public void GoToMenu()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneNames.MainMenu);
        }

        /// <summary>Back to the tiny campus. Leaving mid-round (pause menu) pays nothing.</summary>
        public void GoToCampus()
        {
            Time.timeScale = 1f;
            if (State != GameState.GameOver) Economy.LastArenaReward = 0;
            Economy.ReturningFromArena = true;
            SceneManager.LoadScene(SceneNames.Campus);
        }

        void OnApplicationPause(bool paused)
        {
            // Phone call / home button: pause so the player doesn't die while away.
            if (paused) Pause();
        }

        void SetState(GameState s)
        {
            State = s;
            StateChanged?.Invoke(s);
        }
    }

    public static class SceneNames
    {
        public const string MainMenu = "MainMenu";
        public const string Campus = "Campus";
        public const string Game = "Game";
    }
}
