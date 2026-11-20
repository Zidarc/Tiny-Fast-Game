using System;
using System.Collections.Generic;
using UnityEngine;

namespace BoneDash
{
    /// <summary>
    /// Local top-5 scores saved on the phone. Shows how to store a small list in PlayerPrefs
    /// using JsonUtility (PlayerPrefs only stores int/float/string, so we save the list as JSON text).
    /// </summary>
    public static class ScoreBoard
    {
        public const string Key = "BoneDash.Top5";
        public const int Size = 5;

        [Serializable]
        class Data { public List<int> scores = new List<int>(); }

        public static List<int> Load()
        {
            string json = PlayerPrefs.GetString(Key, "");
            if (string.IsNullOrEmpty(json)) return new List<int>();
            try
            {
                var d = JsonUtility.FromJson<Data>(json);
                return d?.scores ?? new List<int>();
            }
            catch (Exception)
            {
                return new List<int>(); // corrupted value: start fresh instead of crashing
            }
        }

        /// <summary>Adds a score. Returns its rank (1 = best) or 0 if it did not make the top 5.</summary>
        public static int Submit(int score)
        {
            if (score <= 0) return 0;
            var list = Load();
            list.Add(score);
            list.Sort((a, b) => b.CompareTo(a));
            if (list.Count > Size) list.RemoveRange(Size, list.Count - Size);
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(new Data { scores = list }));
            PlayerPrefs.Save();
            int index = list.IndexOf(score);
            return index >= 0 ? index + 1 : 0;
        }

        public static void Clear()
        {
            PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.Save();
        }
    }
}
