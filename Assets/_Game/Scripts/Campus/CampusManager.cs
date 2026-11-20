using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace BoneDash
{
    /// <summary>
    /// The tiny FAST campus (home base, "Tiny World" theme). The knight walks around the miniature
    /// FAST Karachi campus: standing next to a miner empties it into the treasury, standing next to a
    /// building opens its card (upgrade it, forge a weapon, or enter the arena to fight for diamonds).
    /// All progress is saved by <see cref="Economy"/>.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class CampusManager : MonoBehaviour
    {
        public static CampusManager Instance { get; private set; }

        [Header("Scene references (filled by the scene builder)")]
        public CampusBuilding[] buildings;
        public Miner[] miners;
        public CampusHUD hud;
        public FloatingText popupPrefab;
        public Transform arenaSpawn;
        public Transform objectiveMarker;
        public GameObject upgradeFx;
        public GameObject upgradeDustFx;
        public GameObject collectFxGold, collectFxElixir, collectFxDark;

        [Header("Tuning")]
        public float minerRange = 2.4f;
        [Tooltip("Normal play distance of the camera, and the see-the-whole-tiny-world distance.")]
        public float playDistance = 30f;
        public float overviewDistance = 84f;
        public float buildingRange = 1.3f;
        public float campusMoveSpeed = 8f;

        /// <summary>The building whose card is open (the knight stands next to it), or null.</summary>
        public CampusBuilding Current { get; private set; }
        public string Objective { get; private set; } = "";
        public bool Overview { get; private set; }

        PlayerController player;
        float cardRefresh, objectiveTimer;
        Transform objectiveTarget;
        Component objectiveOwner;

        void Awake()
        {
            Instance = this;
            Time.timeScale = 1f;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Economy.Changed -= OnEconomyChanged;
            IsoCameraFollow.Zoomed -= OnZoomed;
            IsoCameraFollow.ViewChanged -= OnViewChanged;
        }

        void Start()
        {
            player = PlayerController.Instance;
            if (player != null)
            {
                player.moveSpeed = campusMoveSpeed;
                if (Economy.ReturningFromArena && arenaSpawn != null)
                {
                    player.transform.SetPositionAndRotation(arenaSpawn.position, arenaSpawn.rotation);
                    var rb = player.GetComponent<Rigidbody>();
                    if (rb != null) { rb.position = arenaSpawn.position; rb.rotation = arenaSpawn.rotation; }
                    if (IsoCameraFollow.Instance != null) IsoCameraFollow.Instance.Snap();
                }
            }
            Economy.Changed += OnEconomyChanged;
            IsoCameraFollow.Zoomed += OnZoomed;
            IsoCameraFollow.ViewChanged += OnViewChanged;
            if (AudioManager.Instance != null) AudioManager.Instance.PlayCampusMusic();

            // first visit: start far out over the whole floating campus, then swoop down to the knight
            var cam = IsoCameraFollow.Instance;
            if (cam != null)
            {
                cam.distance = Economy.ReturningFromArena ? playDistance : overviewDistance + 18f;
                cam.targetDistance = playDistance;
                cam.focusPoint = Vector3.zero;                       // centre of the island
                cam.focusBlend = Economy.ReturningFromArena ? 0f : 1f;
                cam.focusBlendTarget = 0f;                           // ...then glide down to the knight
                cam.isoZoomRange = new Vector2(18f, overviewDistance); // pinch / mouse wheel limits
            }

            if (Economy.ReturningFromArena)
            {
                int d = Economy.LastArenaReward;
                hud.Toast(d > 0 ? $"+{d} DIAMONDS FROM THE ARENA!" : "Welcome back to campus!");
                if (d > 0 && player != null) hud.Fly(Res.Diamond, player.transform.position + Vector3.up * 2f, d);
                if (d > 0) AudioManager.Play(Sfx.BigGem);
            }
            else hud.Toast("Welcome to your TINY FAST campus!");
            Economy.ReturningFromArena = false;
            Economy.LastArenaReward = 0;
            UpdateObjective();
        }

        void OnEconomyChanged()
        {
            foreach (var b in buildings) if (b != null) b.Refresh(false);
            cardRefresh = 0f;
            objectiveTimer = 0f;
        }

        void Update()
        {
            if (player == null)
            {
                player = PlayerController.Instance;
                if (player == null) return;
            }
            Vector3 p = player.transform.position;

            // miners: walk past to empty them
            foreach (var m in miners)
            {
                if (m == null) continue;
                if (Flat(p, m.transform.position) > RangeOf(m)) continue;
                if (m.Stored >= MinCollect(m) && Time.realtimeSinceStartup - m.LastCollectRealtime > 1.2f) Collect(m);
            }

            // building card: nearest interactive building in range
            CampusBuilding best = null;
            float bestD = buildingRange;
            foreach (var b in buildings)
            {
                if (b == null || b.kind == BuildingKind.Decor) continue;
                float d = b.DistanceTo(p);
                if (d < bestD) { bestD = d; best = b; }
            }
            if (best != Current)
            {
                Current = best;
                cardRefresh = 0f;
                if (best != null) AudioManager.Play(Sfx.Click);
            }
            cardRefresh -= Time.unscaledDeltaTime;
            if (cardRefresh <= 0f)
            {
                cardRefresh = 0.25f;
                if (Current == null) hud.HideCard();
                else hud.ShowCard(BuildCard(Current));
            }

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (Current != null && (kb.eKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)) DoAction();
                if (kb.zKey.wasPressedThisFrame) ToggleOverview();
                if (kb.escapeKey.wasPressedThisFrame) SceneManager.LoadScene(SceneNames.MainMenu); // Android back button
            }
            // pinch / mouse-wheel zoom lives in CameraTouchControls (see OnZoomed)

            objectiveTimer -= Time.deltaTime;
            if (objectiveTimer <= 0f) UpdateObjective();
            AnimateMarker(p);
        }

        static float Flat(Vector3 a, Vector3 b)
        {
            a.y = 0f; b.y = 0f;
            return Vector3.Distance(a, b);
        }

        static int MinCollect(Miner m) => Mathf.Max(1, Mathf.CeilToInt(m.Capacity * 0.05f));

        /// <summary>Collect distance of a miner (its own radius, which depends on the model size).</summary>
        public float RangeOf(Miner m) => m.collectRadius > 0f ? m.collectRadius : minerRange;

        // ---------------------------------------------------------------- miners

        public int Collect(Miner m)
        {
            int n = m.Collect();
            if (n <= 0) return 0;
            Vector3 at = m.transform.position + Vector3.up * 2.4f;
            if (popupPrefab != null) FloatingText.Spawn(popupPrefab, $"+{n} {Miner.Name(m.res)}", at, Miner.Colour(m.res));
            var fx = m.res == Res.Gold ? collectFxGold : m.res == Res.Elixir ? collectFxElixir : collectFxDark;
            if (fx != null) Instantiate(fx, m.transform.position + Vector3.up * 1.2f, Quaternion.identity);
            AudioManager.Play(Sfx.Collect);
            hud.Fly(m.res, at, Mathf.Clamp(n / 15, 3, 12));
            objectiveTimer = 0f;
            return n;
        }

        // ---------------------------------------------------------------- cards

        public CampusHUD.CardInfo BuildCard(CampusBuilding b)
        {
            var c = new CampusHUD.CardInfo { title = b.role, subtitle = b.displayName, clickable = true };
            switch (b.kind)
            {
                case BuildingKind.Upgradable:
                {
                    var def = Balance.Building(b.id);
                    int lvl = Economy.Level(b.id), max = Balance.MaxLevelFor(b.id);
                    c.level = $"LEVEL {lvl} / {Balance.MaxLevel}";
                    c.body = def.effect + "\n" + StatLine(def, lvl);
                    if (lvl >= Balance.MaxLevel) { c.action = "MAX LEVEL"; c.clickable = false; }
                    else if (lvl >= max)
                    {
                        c.action = "LOCKED";
                        c.clickable = false;
                        c.body += "\n<color=#ff8a8a>Upgrade the MAIN HALL (CS) first!</color>";
                    }
                    else
                    {
                        c.cost = Balance.UpgradeCost(b.id, lvl);
                        c.showCost = true;
                        c.affordable = Economy.CanAfford(c.cost);
                        c.action = "UPGRADE";
                    }
                    break;
                }
                case BuildingKind.Armory:
                {
                    int lvl = Economy.WeaponLevel;
                    var w = Balance.Weapon(lvl);
                    c.level = $"WEAPON LV {lvl}:  {w.name}";
                    if (lvl >= Balance.MaxLevel)
                    {
                        c.body = "Your blade is legendary.\nGo and smash some skeletons!";
                        c.action = "MAX LEVEL";
                        c.clickable = false;
                    }
                    else
                    {
                        var n = Balance.Weapon(lvl + 1);
                        c.body = $"Next: <color=#ffd34d>{n.name}</color>\nDash every {n.cooldown:0.##}s <color=#9aa>(now {w.cooldown:0.##}s)</color>, +{n.smashBonus} per smash";
                        if (lvl >= Balance.MaxWeaponLevel)
                        {
                            c.action = "LOCKED";
                            c.clickable = false;
                            c.body += "\n<color=#ff8a8a>Upgrade the MAIN HALL (CS) first!</color>";
                        }
                        else
                        {
                            c.cost = n.upgrade;
                            c.showCost = true;
                            c.affordable = Economy.CanAfford(c.cost);
                            c.action = "FORGE";
                        }
                    }
                    break;
                }
                case BuildingKind.Arena:
                    c.level = $"YOUR WEAPON:  {Balance.Weapon(Economy.WeaponLevel).name}";
                    c.body = "Survive 90 seconds of skeletons.\nWin the fight to earn <color=#7fe3ff>DIAMONDS</color>!";
                    c.action = "FIGHT!";
                    c.affordable = true;
                    c.fight = true;
                    break;
            }
            return c;
        }

        static string StatLine(Balance.BuildingDef def, int lvl)
        {
            bool maxed = lvl >= Balance.MaxLevel;
            int next = Mathf.Min(lvl + 1, Balance.MaxLevel);
            if (def.boosts == Res.Diamond)
            {
                int now = Balance.Capacity(Res.Gold, lvl), after = Balance.Capacity(Res.Gold, next);
                return maxed ? $"Mine storage: {now}" : $"Mine storage: {now}  <color=#7dff8a>> {after}</color>";
            }
            float a = Balance.Rate(def.boosts, lvl) * 60f, b = Balance.Rate(def.boosts, next) * 60f;
            return maxed ? $"Speed: {a:0}/min" : $"Speed: {a:0}/min  <color=#7dff8a>> {b:0}/min</color>";
        }

        // ---------------------------------------------------------------- actions

        /// <summary>The card's button (or E / Enter on a keyboard).</summary>
        public void DoAction()
        {
            if (Current == null) return;
            switch (Current.kind)
            {
                case BuildingKind.Upgradable: TryUpgrade(Current); break;
                case BuildingKind.Armory: TryUpgradeWeapon(); break;
                case BuildingKind.Arena: EnterArena(); break;
            }
        }

        public bool TryUpgrade(CampusBuilding b)
        {
            if (b == null || b.kind != BuildingKind.Upgradable) return false;
            int lvl = Economy.Level(b.id);
            if (lvl >= Balance.MaxLevelFor(b.id))
            {
                Denied(lvl >= Balance.MaxLevel ? "Already at max level!" : "Upgrade the MAIN HALL (CS) first!");
                return false;
            }
            if (!Economy.Spend(Balance.UpgradeCost(b.id, lvl)))
            {
                Denied("Not enough resources - collect from your mines!");
                return false;
            }
            Economy.SetLevel(b.id, lvl + 1);
            Celebrate(b, $"{b.role} is now LEVEL {lvl + 1}!");
            return true;
        }

        public bool TryUpgradeWeapon()
        {
            int lvl = Economy.WeaponLevel;
            if (lvl >= Balance.MaxWeaponLevel)
            {
                Denied(lvl >= Balance.MaxLevel ? "Your weapon is already legendary!" : "Upgrade the MAIN HALL (CS) first!");
                return false;
            }
            if (!Economy.Spend(Balance.Weapon(lvl + 1).upgrade))
            {
                Denied("Not enough - win DIAMONDS in the arena!");
                return false;
            }
            Economy.WeaponLevel = lvl + 1;
            if (player != null) player.ApplyWeapon();
            Celebrate(Array.Find(buildings, x => x != null && x.kind == BuildingKind.Armory), $"NEW WEAPON: {Balance.Weapon(lvl + 1).name}!");
            return true;
        }

        void Celebrate(CampusBuilding b, string message)
        {
            if (b != null)
            {
                b.Refresh(true);
                Vector3 top = new Vector3(b.footprintCenter.x, b.footprintSize.y + 0.5f, b.footprintCenter.z);
                if (upgradeFx != null) Instantiate(upgradeFx, top, Quaternion.identity);
                if (upgradeDustFx != null)
                {
                    // construction dust puffs at the corners of the building
                    foreach (var (sx, sz) in new[] { (1f, 1f), (-1f, 1f), (1f, -1f), (-1f, -1f) })
                        Instantiate(upgradeDustFx, b.Corner(sx, sz, 0.3f) + Vector3.up * 0.2f, Quaternion.identity);
                }
                if (popupPrefab != null) FloatingText.Spawn(popupPrefab, "LEVEL UP!", top, new Color(0.5f, 1f, 0.55f));
            }
            AudioManager.Play(Sfx.Upgrade);
            if (player != null) player.Cheer();
            hud.Toast(message);
            if (IsoCameraFollow.Instance != null) IsoCameraFollow.Instance.Shake(0.25f, 0.3f);
            Haptics.Buzz();
            cardRefresh = 0f;
            objectiveTimer = 0f;
        }

        void Denied(string message)
        {
            AudioManager.Play(Sfx.Denied);
            hud.Toast(message, true);
        }

        public void EnterArena()
        {
            AudioManager.Play(Sfx.CountdownGo);
            Economy.LastArenaReward = 0;
            SceneManager.LoadScene(SceneNames.Game);
        }

        /// <summary>Pinch / wheel zoom: zooming far out drifts the view to the island centre, like Clash of Clans.</summary>
        void OnZoomed()
        {
            var c = IsoCameraFollow.Instance;
            if (c == null || c.thirdPerson) return;
            float d = c.targetDistance > 0f ? c.targetDistance : c.distance;
            c.focusBlendTarget = Mathf.Clamp01(Mathf.InverseLerp(playDistance + 8f, overviewDistance - 6f, d));
            bool over = d > (playDistance + overviewDistance) * 0.5f;
            if (over != Overview) { Overview = over; hud.SetZoomIcon(Overview); }
        }

        /// <summary>Switching to the 3D view ends the overview, so coming back lands on the knight.</summary>
        void OnViewChanged()
        {
            var c = IsoCameraFollow.Instance;
            if (c == null || !c.thirdPerson) return;
            Overview = false;
            c.targetDistance = playDistance;
            c.focusBlendTarget = 0f;
            hud.SetZoomIcon(false);
        }

        /// <summary>Zoom button: see the whole tiny campus, tap again to go back to the knight.</summary>
        public void ToggleOverview()
        {
            Overview = !Overview;
            if (IsoCameraFollow.Instance != null && IsoCameraFollow.Instance.thirdPerson)
            {
                IsoCameraFollow.Instance.SetThirdPerson(false); // the overview is a 2.5D view
                Overview = true;
            }
            if (IsoCameraFollow.Instance != null)
            {
                IsoCameraFollow.Instance.targetDistance = Overview ? overviewDistance : playDistance;
                IsoCameraFollow.Instance.focusBlendTarget = Overview ? 1f : 0f; // whole island vs the knight
            }
            AudioManager.Play(Sfx.Click);
            hud.SetZoomIcon(Overview);
        }

        // ---------------------------------------------------------------- goal + marker

        void UpdateObjective()
        {
            objectiveTimer = 0.5f;
            // the most useful miner to visit: nearest full one, else the fullest one above 30%
            Miner fullest = null;
            float fill = 0.3f, nearestFull = float.MaxValue;
            Vector3 me = player != null ? player.transform.position : Vector3.zero;
            foreach (var m in miners)
            {
                if (m == null) continue;
                float f = m.Fill01;
                if (f >= 0.99f)
                {
                    float d = Flat(me, m.transform.position);
                    if (fill < 0.99f || d < nearestFull) { nearestFull = d; fill = f; fullest = m; }
                }
                else if (fill < 0.99f && f >= fill) { fill = f; fullest = m; }
            }

            CampusBuilding upgradable = null, armory = null, arena = null;
            foreach (var b in buildings)
            {
                if (b == null) continue;
                if (b.kind == BuildingKind.Armory) armory = b;
                else if (b.kind == BuildingKind.Arena) arena = b;
                else if (b.kind == BuildingKind.Upgradable && upgradable == null)
                {
                    int lvl = Economy.Level(b.id);
                    if (lvl < Balance.MaxLevelFor(b.id) && Economy.CanAfford(Balance.UpgradeCost(b.id, lvl))) upgradable = b;
                }
            }
            int wl = Economy.WeaponLevel;
            bool weaponReady = wl < Balance.MaxWeaponLevel && Economy.CanAfford(Balance.Weapon(wl + 1).upgrade);

            string text;
            Component owner;
            if (fullest != null && fill >= 0.99f) { text = $"Your {fullest.displayName} is full - collect it!"; owner = fullest; }
            else if (upgradable != null) { text = $"Upgrade the {upgradable.role} ({upgradable.displayName})!"; owner = upgradable; }
            else if (weaponReady && armory != null) { text = "Forge a new weapon at the ARMORY (Sports Room)!"; owner = armory; }
            else if (fullest != null) { text = $"Collect from the {fullest.displayName}!"; owner = fullest; }
            else if (arena != null) { text = "Fight in the ARENA (Futsal ground) to win diamonds!"; owner = arena; }
            else { text = ""; owner = null; }

            Objective = text;
            hud.SetObjective(text);
            objectiveOwner = owner;
            objectiveTarget = owner is Miner om ? (om.label != null ? om.label.transform : om.transform)
                            : owner is CampusBuilding ob ? (ob.label != null ? ob.label.transform : ob.transform)
                            : null;
        }

        void AnimateMarker(Vector3 playerPos)
        {
            if (objectiveMarker == null) return;
            bool arrived = objectiveOwner is CampusBuilding b && b == Current
                        || objectiveOwner is Miner m && Flat(playerPos, m.transform.position) < RangeOf(m);
            bool show = objectiveTarget != null && !arrived;
            if (objectiveMarker.gameObject.activeSelf != show) objectiveMarker.gameObject.SetActive(show);
            if (!show) return;
            objectiveMarker.position = objectiveTarget.position + Vector3.up * (1.4f + 0.3f * Mathf.Abs(Mathf.Sin(Time.time * 3.5f)));
            objectiveMarker.Rotate(Vector3.up, 140f * Time.deltaTime, Space.World);
        }
    }
}
