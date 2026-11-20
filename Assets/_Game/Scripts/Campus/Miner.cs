using System;
using UnityEngine;

namespace BoneDash
{
    /// <summary>
    /// A gold mine, elixir pump or dark elixir drill. It fills up over real time (also while the app is
    /// closed) until it is full. Walk the knight next to it to empty it into the treasury.
    /// </summary>
    public class Miner : MonoBehaviour
    {
        public string id = "Gold1";
        public Res res = Res.Gold;
        public string displayName = "GOLD MINE";
        [Tooltip("Floating resource icon; it appears and grows as the miner fills.")]
        public Transform indicator;
        public WorldLabel label;
        [Tooltip("Part that squashes and stretches while the miner works (optional).")]
        public Transform worker;
        [Tooltip("The knight empties the miner when his centre is this close (metres, measured flat).")]
        public float collectRadius = 2.6f;

        DateTime lastCollect;
        float labelTimer, workPhase;
        Vector3 indicatorHome, workerScale;

        public int Capacity => Balance.Capacity(res);

        public int Stored
        {
            get
            {
                double secs = (DateTime.UtcNow - lastCollect).TotalSeconds;
                if (secs < 0) secs = 0; // phone clock moved backwards: treat as empty, never negative
                return Mathf.Min(Capacity, Mathf.FloorToInt((float)(secs * Balance.Rate(res))));
            }
        }

        public float Fill01 => Capacity <= 0 ? 0f : Stored / (float)Capacity;

        /// <summary>Time.realtimeSinceStartup of the last collection (used to avoid collecting every frame).</summary>
        public float LastCollectRealtime { get; private set; } = -10f;

        void Awake()
        {
            lastCollect = Economy.LastCollect(id);
            if (indicator != null) indicatorHome = indicator.localPosition;
            if (worker != null) workerScale = worker.localScale;
        }

        /// <summary>Empties the miner into the treasury. Returns the amount collected.</summary>
        public int Collect()
        {
            int n = Stored;
            if (n <= 0) return 0;
            lastCollect = DateTime.UtcNow;
            Economy.SetLastCollect(id, lastCollect);
            Economy.Add(res, n);
            LastCollectRealtime = Time.realtimeSinceStartup;
            labelTimer = 0f;
            return n;
        }

        void Update()
        {
            float fill = Fill01;
            if (indicator != null)
            {
                bool show = fill >= 0.15f;
                if (indicator.gameObject.activeSelf != show) indicator.gameObject.SetActive(show);
                if (show)
                {
                    float fullPulse = fill >= 0.999f ? 1f + 0.15f * Mathf.Sin(Time.time * 8f) : 1f;
                    indicator.localScale = Vector3.one * Mathf.Lerp(0.55f, 1.1f, fill) * fullPulse;
                    indicator.localPosition = indicatorHome + Vector3.up * (Mathf.Sin(Time.time * 2.4f + id.Length) * 0.15f);
                    indicator.Rotate(Vector3.up, 90f * Time.deltaTime, Space.World);
                }
            }
            if (worker != null)
            {
                // the machine "works" (squash and stretch) until it is full
                if (fill < 0.999f) workPhase += Time.deltaTime * 6f;
                float s = 1f + 0.035f * Mathf.Sin(workPhase);
                worker.localScale = new Vector3(workerScale.x * (2f - s), workerScale.y * s, workerScale.z * (2f - s));
            }
            labelTimer -= Time.deltaTime;
            if (labelTimer <= 0f && label != null)
            {
                labelTimer = 0.25f;
                int stored = Stored, cap = Capacity;
                string colour = ColourHex(res);
                label.Set(stored >= cap
                    ? $"<size=70%>{displayName}</size>\n<color={colour}>FULL!  {stored}</color>"
                    : $"<size=70%>{displayName}</size>\n<color={colour}>{stored}</color><size=70%> / {cap}</size>");
            }
        }

        public static string ColourHex(Res r) => r switch
        {
            Res.Gold => "#ffd34d",
            Res.Elixir => "#ff7ad9",
            Res.Dark => "#b98cff",
            _ => "#7fe3ff",
        };

        public static Color Colour(Res r)
        {
            ColorUtility.TryParseHtmlString(ColourHex(r), out var c);
            return c;
        }

        public static string Name(Res r) => r switch
        {
            Res.Gold => "GOLD",
            Res.Elixir => "ELIXIR",
            Res.Dark => "DARK ELIXIR",
            _ => "DIAMONDS",
        };
    }
}
