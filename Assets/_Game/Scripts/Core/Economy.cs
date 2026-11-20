using System;
using System.Collections.Generic;
using UnityEngine;

namespace BoneDash
{
    /// <summary>The four currencies of the tiny FAST campus.</summary>
    public enum Res { Gold, Elixir, Dark, Diamond }

    /// <summary>A price in any mix of the four currencies.</summary>
    [Serializable]
    public struct Cost
    {
        public int gold, elixir, dark, diamond;

        public Cost(int gold, int elixir, int dark = 0, int diamond = 0)
        {
            this.gold = gold; this.elixir = elixir; this.dark = dark; this.diamond = diamond;
        }

        public int Get(Res r) => r switch
        {
            Res.Gold => gold,
            Res.Elixir => elixir,
            Res.Dark => dark,
            _ => diamond,
        };
    }

    /// <summary>
    /// Saved progress of the tiny campus: currencies, building levels, weapon level and miner timers.
    /// Everything lives in PlayerPrefs, so it survives closing the app, and the miners keep filling
    /// while the app is closed (each miner stores the time it was last emptied).
    /// </summary>
    public static class Economy
    {
        const string Prefix = "TinyFAST.";
        public static readonly Res[] AllRes = { Res.Gold, Res.Elixir, Res.Dark, Res.Diamond };
        static readonly int[] StartAmount = { 350, 300, 0, 5 };

        /// <summary>Fired whenever a currency, a level or the weapon changes (UI refreshes on it).</summary>
        public static event Action Changed;

        // PlayerPrefs reads go through JNI on Android, so values read every frame are cached in memory.
        static readonly Dictionary<string, int> cache = new Dictionary<string, int>();

        // Writing PlayerPrefs to disk is slow on phones (a full file write each time), so changes are
        // kept in memory and flushed a moment later, or right away when the app is paused or closed.
        static bool dirty;
        static float dirtySince;

        static void MarkDirty()
        {
            if (!Application.isPlaying) { PlayerPrefs.Save(); return; }
            if (!dirty) dirtySince = Time.realtimeSinceStartup;
            dirty = true;
            EconomySaver.Ensure();
        }

        /// <summary>Writes pending changes to disk now (called on pause/quit and a short time after a change).</summary>
        public static void Flush()
        {
            if (!dirty) return;
            dirty = false;
            PlayerPrefs.Save();
        }

        internal static void TickSave()
        {
            if (dirty && Time.realtimeSinceStartup - dirtySince > 2.5f) Flush();
        }

        static int GetInt(string key, int fallback)
        {
            if (cache.TryGetValue(key, out int v)) return v;
            v = PlayerPrefs.GetInt(key, fallback);
            cache[key] = v;
            return v;
        }

        static void SetInt(string key, int value)
        {
            cache[key] = value;
            PlayerPrefs.SetInt(key, value);
        }

        public static int Get(Res r) => GetInt(Prefix + r, StartAmount[(int)r]);

        public static void Add(Res r, int amount)
        {
            if (amount == 0) return;
            SetInt(Prefix + r, Mathf.Max(0, Get(r) + amount));
            MarkDirty();
            Changed?.Invoke();
        }

        public static bool CanAfford(Cost c) =>
            Get(Res.Gold) >= c.gold && Get(Res.Elixir) >= c.elixir && Get(Res.Dark) >= c.dark && Get(Res.Diamond) >= c.diamond;

        /// <summary>Pays the cost if possible. Returns false (and changes nothing) if something is missing.</summary>
        public static bool Spend(Cost c)
        {
            if (!CanAfford(c)) return false;
            foreach (var r in AllRes) SetInt(Prefix + r, Get(r) - c.Get(r));
            MarkDirty();
            Changed?.Invoke();
            return true;
        }

        // ---------------------------------------------------------------- levels

        public static int Level(string buildingId) =>
            Mathf.Clamp(GetInt(Prefix + "Lvl." + buildingId, 1), 1, Balance.MaxLevel);

        public static void SetLevel(string buildingId, int level)
        {
            SetInt(Prefix + "Lvl." + buildingId, Mathf.Clamp(level, 1, Balance.MaxLevel));
            MarkDirty();
            Changed?.Invoke();
        }

        public static int WeaponLevel
        {
            get => Mathf.Clamp(GetInt(Prefix + "Weapon", 1), 1, Balance.MaxLevel);
            set
            {
                SetInt(Prefix + "Weapon", Mathf.Clamp(value, 1, Balance.MaxLevel));
                MarkDirty();
                Changed?.Invoke();
            }
        }

        // ---------------------------------------------------------------- miners

        /// <summary>UTC time the miner was last emptied. A miner that was never emptied starts full.</summary>
        public static DateTime LastCollect(string minerId)
        {
            string s = PlayerPrefs.GetString(Prefix + "Miner." + minerId, "");
            if (long.TryParse(s, out long ticks) && ticks > 0) return new DateTime(ticks, DateTimeKind.Utc);
            return DateTime.UtcNow.AddHours(-1);
        }

        public static void SetLastCollect(string minerId, DateTime utc)
        {
            PlayerPrefs.SetString(Prefix + "Miner." + minerId, utc.Ticks.ToString());
            MarkDirty();
        }

        // ---------------------------------------------------------------- arena hand-over (not saved)

        /// <summary>Diamonds won in the last arena round (shown when the knight walks back into the campus).</summary>
        public static int LastArenaReward { get; set; }
        /// <summary>True while loading the campus from the arena, so the knight appears at the arena gate.</summary>
        public static bool ReturningFromArena { get; set; }

        /// <summary>Wipes all campus progress (new game). Used by tests and the "-bonedash-reset" flag.</summary>
        public static void ResetAll()
        {
            cache.Clear();
            foreach (var r in AllRes) PlayerPrefs.DeleteKey(Prefix + r);
            foreach (var b in Balance.Buildings) PlayerPrefs.DeleteKey(Prefix + "Lvl." + b.id);
            PlayerPrefs.DeleteKey(Prefix + "Weapon");
            foreach (var id in Balance.MinerIds) PlayerPrefs.DeleteKey(Prefix + "Miner." + id);
            PlayerPrefs.Save();
            dirty = false;
            LastArenaReward = 0;
            ReturningFromArena = false;
            Changed?.Invoke();
        }
    }

    /// <summary>Hidden helper that flushes <see cref="Economy"/> saves in the background and on pause/quit.</summary>
    public class EconomySaver : MonoBehaviour
    {
        static EconomySaver instance;

        internal static void Ensure()
        {
            if (instance != null) return;
            var go = new GameObject("EconomySaver") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(go);
            instance = go.AddComponent<EconomySaver>();
        }

        void Update() => Economy.TickSave();
        void OnApplicationPause(bool paused) { if (paused) Economy.Flush(); }
        void OnApplicationFocus(bool focus) { if (!focus) Economy.Flush(); }
        void OnApplicationQuit() => Economy.Flush();
        void OnDestroy() { Economy.Flush(); if (instance == this) instance = null; }
    }

    /// <summary>All game-balance numbers of the campus and the arena rewards, in one place.</summary>
    public static class Balance
    {
        public const int MaxLevel = 5;
        public const string MainHall = "CS";

        public class BuildingDef
        {
            public string id;        // save key
            public string name;      // real FAST building
            public string title;     // role in the game
            public string effect;    // one line shown on the upgrade card
            public Res boosts;       // currency it improves (Diamond = storage of every miner)
            public Cost[] upgrade;   // [0] = price of level 2 ... [3] = price of level 5
        }

        public static readonly BuildingDef[] Buildings =
        {
            new BuildingDef
            {
                id = "CS", name = "CS BUILDING", title = "MAIN HALL", boosts = Res.Diamond,
                effect = "Every mine stores more. Unlocks higher levels for all buildings.",
                upgrade = new[] { new Cost(400, 300), new Cost(1100, 900), new Cost(2500, 2000, 40), new Cost(5000, 4000, 120) },
            },
            new BuildingDef
            {
                id = "EE", name = "EE BUILDING", title = "GOLD POWER", boosts = Res.Gold,
                effect = "Gold mines dig faster.",
                upgrade = new[] { new Cost(200, 250), new Cost(650, 700), new Cost(1500, 1600, 25), new Cost(3200, 3400, 80) },
            },
            new BuildingDef
            {
                id = "MP", name = "MULTIPURPOSE", title = "ELIXIR LAB", boosts = Res.Elixir,
                effect = "Elixir pumps fill faster.",
                upgrade = new[] { new Cost(250, 200), new Cost(700, 650), new Cost(1600, 1500, 25), new Cost(3400, 3200, 80) },
            },
            new BuildingDef
            {
                id = "AI", name = "AI DEPARTMENT", title = "DARK LAB", boosts = Res.Dark,
                effect = "The dark elixir drill works faster.",
                upgrade = new[] { new Cost(300, 300), new Cost(900, 900, 15), new Cost(2000, 2000, 50), new Cost(4000, 4000, 150) },
            },
        };

        public static BuildingDef Building(string id) => Array.Find(Buildings, b => b.id == id);

        /// <summary>The Main Hall caps the others: a building can be at most one level above the Main Hall.</summary>
        public static int MaxLevelFor(string id) => id == MainHall ? MaxLevel : Mathf.Min(MaxLevel, Economy.Level(MainHall) + 1);

        /// <summary>Price to go from <paramref name="currentLevel"/> to the next level.</summary>
        public static Cost UpgradeCost(string id, int currentLevel)
        {
            var b = Building(id);
            return b.upgrade[Mathf.Clamp(currentLevel - 1, 0, b.upgrade.Length - 1)];
        }

        // ---------------------------------------------------------------- miners

        public static readonly string[] MinerIds = { "Gold1", "Gold2", "Elixir1", "Elixir2", "Dark1" };

        static float LevelMultiplier(int level) => 1f + 0.6f * (level - 1);

        /// <summary>Units per second a miner of this currency produces (depends on its booster building).</summary>
        public static float Rate(Res r, int boosterLevel) => r switch
        {
            Res.Gold => 2.5f * LevelMultiplier(boosterLevel),
            Res.Elixir => 2.5f * LevelMultiplier(boosterLevel),
            Res.Dark => 0.3f * LevelMultiplier(boosterLevel),
            _ => 0f,
        };

        public static float Rate(Res r) => Rate(r, Economy.Level(BoosterOf(r)));

        /// <summary>How much one miner can hold before it must be emptied (grows with the Main Hall).</summary>
        public static int Capacity(Res r, int mainHallLevel) =>
            Mathf.RoundToInt((r == Res.Dark ? 15f : 120f) * (1f + 0.75f * (mainHallLevel - 1)));

        public static int Capacity(Res r) => Capacity(r, Economy.Level(MainHall));

        public static string BoosterOf(Res r) => r switch
        {
            Res.Gold => "EE",
            Res.Elixir => "MP",
            Res.Dark => "AI",
            _ => MainHall,
        };

        // ---------------------------------------------------------------- weapons (used in the arena)

        public struct WeaponDef
        {
            public string name;
            public float cooldown, dashSpeed, dashDuration;
            public int smashBonus;
            public Cost upgrade; // price to reach THIS level
        }

        public static readonly WeaponDef[] Weapons =
        {
            new WeaponDef { name = "KNIGHT SWORD", cooldown = 0.9f, dashSpeed = 21f, dashDuration = 0.24f, smashBonus = 0 },
            new WeaponDef { name = "BATTLE AXE", cooldown = 0.8f, dashSpeed = 22f, dashDuration = 0.25f, smashBonus = 1, upgrade = new Cost(200, 0, 0, 6) },
            new WeaponDef { name = "GREAT SWORD", cooldown = 0.7f, dashSpeed = 23f, dashDuration = 0.26f, smashBonus = 2, upgrade = new Cost(600, 0, 20, 15) },
            new WeaponDef { name = "WAR AXE", cooldown = 0.62f, dashSpeed = 24f, dashDuration = 0.27f, smashBonus = 3, upgrade = new Cost(1500, 0, 60, 30) },
            new WeaponDef { name = "ROYAL BLADE", cooldown = 0.52f, dashSpeed = 25f, dashDuration = 0.28f, smashBonus = 5, upgrade = new Cost(3000, 0, 150, 60) },
        };

        public static WeaponDef Weapon(int level) => Weapons[Mathf.Clamp(level, 1, MaxLevel) - 1];

        /// <summary>The weapon can be at most one level above the Main Hall.</summary>
        public static int MaxWeaponLevel => Mathf.Min(MaxLevel, Economy.Level(MainHall) + 1);

        // ---------------------------------------------------------------- arena

        /// <summary>Diamonds for one arena round: winning pays much more, and score adds a bonus.</summary>
        public static int ArenaReward(bool won, int score) => won ? 5 + score / 25 : 1 + score / 50;
    }
}
