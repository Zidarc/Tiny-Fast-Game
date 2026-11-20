using System;
using System.Collections;
using UnityEngine;

namespace BoneDash
{
    /// <summary>Every sound effect in the game. Add a value here, then fill its slot on the AudioManager prefab.</summary>
    public enum Sfx
    {
        Click, Gem, BigGem, Heart, PowerUp, Dash, Smash, PlayerHit, EnemySpawn,
        CountdownBeep, CountdownGo, Win, Lose,
        Collect, Upgrade, Denied
    }

    [Serializable]
    public class SfxEntry
    {
        public Sfx id;
        public AudioClip[] clips;            // one is picked at random for variety
        [Range(0f, 1f)] public float volume = 1f;
        [Range(0f, 0.3f)] public float pitchJitter = 0.06f;
    }

    /// <summary>
    /// Plays music and sound effects. Survives scene changes (DontDestroyOnLoad),
    /// so music keeps playing from menu to game. Mute state is saved in PlayerPrefs.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        public AudioClip menuMusic;
        public AudioClip gameMusic;
        public AudioClip campusMusic;
        [Range(0f, 1f)] public float musicVolume = 0.55f;
        public SfxEntry[] sounds;
        public int voices = 10;

        const string MuteKey = "BoneDash.Muted";
        public static bool Muted
        {
            get => PlayerPrefs.GetInt(MuteKey, 0) == 1;
            set { PlayerPrefs.SetInt(MuteKey, value ? 1 : 0); PlayerPrefs.Save(); AudioListener.volume = value ? 0f : 1f; }
        }

        AudioSource musicA, musicB;
        AudioSource[] pool;
        int next;
        Coroutine fade;

        void Awake()
        {
            // Only one AudioManager may exist. The one from the first scene wins.
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            musicA = CreateSource("Music A", true);
            musicB = CreateSource("Music B", true);
            pool = new AudioSource[Mathf.Max(1, voices)];
            for (int i = 0; i < pool.Length; i++) pool[i] = CreateSource("Sfx " + i, false);
            AudioListener.volume = Muted ? 0f : 1f;
        }

        AudioSource CreateSource(string n, bool loop)
        {
            var go = new GameObject(n);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = loop;
            s.spatialBlend = 0f; // 2D sound: same volume everywhere, best for small mobile games
            return s;
        }

        public void PlayMenuMusic() => PlayMusic(menuMusic);
        public void PlayGameMusic() => PlayMusic(gameMusic);
        public void PlayCampusMusic() => PlayMusic(campusMusic != null ? campusMusic : menuMusic);

        public void PlayMusic(AudioClip clip, float fadeTime = 0.8f)
        {
            if (clip == null) return;
            if (musicA.clip == clip && musicA.isPlaying) return;
            // swap sources and cross-fade
            (musicA, musicB) = (musicB, musicA);
            musicA.clip = clip;
            musicA.volume = 0f;
            musicA.Play();
            if (fade != null) StopCoroutine(fade);
            fade = StartCoroutine(CrossFade(fadeTime));
        }

        IEnumerator CrossFade(float t)
        {
            float startB = musicB.volume;
            for (float e = 0f; e < t; e += Time.unscaledDeltaTime)
            {
                float k = e / t;
                musicA.volume = Mathf.Lerp(0f, musicVolume, k);
                musicB.volume = Mathf.Lerp(startB, 0f, k);
                yield return null;
            }
            musicA.volume = musicVolume;
            musicB.Stop();
            musicB.volume = 0f;
        }

        /// <summary>Static helper so any script can write AudioManager.Play(Sfx.Gem).</summary>
        public static void Play(Sfx id)
        {
            if (Instance != null) Instance.PlaySfx(id);
        }

        public void PlaySfx(Sfx id)
        {
            if (sounds == null) return;
            foreach (var e in sounds)
            {
                if (e.id != id || e.clips == null || e.clips.Length == 0) continue;
                var clip = e.clips[UnityEngine.Random.Range(0, e.clips.Length)];
                if (clip == null) return;
                var src = pool[next];
                next = (next + 1) % pool.Length;
                src.pitch = 1f + UnityEngine.Random.Range(-e.pitchJitter, e.pitchJitter);
                src.volume = e.volume;
                src.clip = clip;
                src.Play();
                return;
            }
        }
    }
}
