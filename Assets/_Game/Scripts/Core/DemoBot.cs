using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace BoneDash
{
    /// <summary>
    /// Automatic tester. Start the game with "-bonedash-bot" and it plays the whole loop by itself:
    /// menu > campus (collect every miner, upgrade buildings) > arena (gems + dashes) > back to the
    /// campus with diamonds > forge a weapon > quit.
    /// "-bonedash-shots &lt;folder&gt;" saves screenshots along the way, "-bonedash-reset" starts a fresh save.
    /// </summary>
    public class DemoBot : MonoBehaviour
    {
        public static bool Enabled { get; set; }
        public static string ShotsDir { get; set; }

        static DemoBot instance;
        int shotIndex, campusVisits;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            bool reset = false;
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "-bonedash-bot") Enabled = true;
                if (args[i] == "-bonedash-shots" && i + 1 < args.Length) ShotsDir = args[i + 1];
                if (args[i] == "-bonedash-reset") reset = true;
            }
            if (!Enabled || instance != null) return;
            if (reset) Economy.ResetAll();
            var go = new GameObject("DemoBot");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<DemoBot>();
        }

        void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
        void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

        void Start() => OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);

        void OnSceneLoaded(Scene s, LoadSceneMode m)
        {
            StopAllCoroutines();
            PlayerController.BotInput = null;
            if (s.name == SceneNames.MainMenu) StartCoroutine(MenuRoutine());
            else if (s.name == SceneNames.Campus) StartCoroutine(CampusRoutine());
            else if (s.name == SceneNames.Game) StartCoroutine(GameRoutine());
        }

        IEnumerator MenuRoutine()
        {
            yield return new WaitForSeconds(3f);
            Shot("menu");
            yield return new WaitForSeconds(0.5f);
            SceneManager.LoadScene(SceneNames.Campus);
        }

        // ---------------------------------------------------------------- campus

        IEnumerator CampusRoutine()
        {
            campusVisits++;
            yield return new WaitForSeconds(1.5f);
            var cm = CampusManager.Instance;
            if (cm == null) { Debug.LogError("[DemoBot] no CampusManager"); yield break; }
            Shot(campusVisits == 1 ? "campus_start" : "campus_back_from_arena");
            Log("campus " + campusVisits);

            if (campusVisits == 1)
            {
                // 1) empty every miner
                foreach (var m in cm.miners)
                {
                    if (m == null) continue;
                    yield return WalkTo(m.transform.position, cm.RangeOf(m) - 0.6f, 15f);
                    yield return new WaitForSeconds(0.5f);
                    Log("after " + m.id);
                }
                Shot("campus_collected");

                // 2) upgrade every building we can afford
                foreach (var b in cm.buildings)
                {
                    if (b == null || b.kind != BuildingKind.Upgradable) continue;
                    yield return WalkToBuilding(b, 15f);
                    yield return new WaitForSeconds(0.5f);
                    if (cm.Current == b)
                    {
                        Shot("card_" + b.id);
                        cm.DoAction();
                        yield return new WaitForSeconds(1.2f);
                    }
                    Log("after upgrade try " + b.id);
                }
                Shot("campus_upgraded");

                // 3) into the arena
                var arena = System.Array.Find(cm.buildings, x => x != null && x.kind == BuildingKind.Arena);
                yield return WalkToBuilding(arena, 20f);
                yield return new WaitForSeconds(0.6f);
                Shot("arena_card");
                if (cm.Current == arena) cm.DoAction();
                else { Debug.LogError("[DemoBot] could not reach the arena gate"); cm.EnterArena(); }
            }
            else
            {
                // back from the arena with diamonds: forge a weapon, then finish
                yield return new WaitForSeconds(1.5f);
                var armory = System.Array.Find(cm.buildings, x => x != null && x.kind == BuildingKind.Armory);
                yield return WalkToBuilding(armory, 20f);
                yield return new WaitForSeconds(0.6f);
                Shot("armory_card");
                if (cm.Current == armory) cm.DoAction();
                yield return new WaitForSeconds(1.5f);
                Shot("weapon_forged");
                Log("final");
                yield return new WaitForSecondsRealtime(1f);
                Application.Quit();
            }
        }

        static void Log(string where) =>
            Debug.Log($"[DemoBot] {where}: gold={Economy.Get(Res.Gold)} elixir={Economy.Get(Res.Elixir)} dark={Economy.Get(Res.Dark)} " +
                      $"diamonds={Economy.Get(Res.Diamond)} CS={Economy.Level("CS")} EE={Economy.Level("EE")} MP={Economy.Level("MP")} " +
                      $"AI={Economy.Level("AI")} weapon={Economy.WeaponLevel} objective='{(CampusManager.Instance != null ? CampusManager.Instance.Objective : "")}'");

        IEnumerator WalkToBuilding(CampusBuilding b, float timeout)
        {
            if (b == null) yield break;
            var p = PlayerController.Instance;
            if (p == null) yield break;
            Vector3 target = b.ApproachPoint(p.transform.position, 0.6f);
            yield return WalkTo(target, 0.35f, timeout, b);
        }

        /// <summary>Follows a NavMesh path to the target (around the buildings) by faking joystick input.</summary>
        IEnumerator WalkTo(Vector3 target, float stopDist, float timeout, CampusBuilding until = null)
        {
            var path = new NavMeshPath();
            Vector3[] corners = null;
            int corner = 1;
            float t = 0f, repath = 0f;
            while (t < timeout)
            {
                var p = PlayerController.Instance;
                var cm = CampusManager.Instance;
                if (p == null) yield break;
                Vector3 me = p.transform.position;
                if (Flat(me, target) <= stopDist) break;
                if (until != null && cm != null && cm.Current == until) break;

                repath -= Time.deltaTime;
                if (repath <= 0f)
                {
                    repath = 0.6f;
                    corners = null;
                    if (NavMesh.SamplePosition(me, out var a, 2f, NavMesh.AllAreas) &&
                        NavMesh.SamplePosition(target, out var b, 5f, NavMesh.AllAreas) &&
                        NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) && path.corners.Length > 1)
                    {
                        corners = path.corners;
                        corner = 1;
                    }
                }
                Vector3 next = target;
                if (corners != null)
                {
                    while (corner < corners.Length - 1 && Flat(me, corners[corner]) < 0.7f) corner++;
                    next = corners[corner];
                    if (corner == corners.Length - 1) next = target; // last leg: aim at the real target
                }
                SetInput(next - me);
                t += Time.deltaTime;
                yield return null;
            }
            PlayerController.BotInput = Vector2.zero;
        }

        static float Flat(Vector3 a, Vector3 b)
        {
            a.y = 0f; b.y = 0f;
            return Vector3.Distance(a, b);
        }

        // ---------------------------------------------------------------- arena

        IEnumerator GameRoutine()
        {
            float start = Time.time;
            bool shotPlay1 = false, shotPlay2 = false, shotPlay3 = false;
            yield return new WaitForSeconds(1.2f);
            Shot("countdown");
            while (GameManager.Instance != null && GameManager.Instance.State != GameState.GameOver)
            {
                Steer();
                float t = Time.time - start;
                if (!shotPlay1 && t > 12f) { shotPlay1 = true; Shot("play_early"); }
                if (!shotPlay2 && t > 40f) { shotPlay2 = true; Shot("play_mid"); }
                if (!shotPlay3 && t > 75f) { shotPlay3 = true; Shot("play_late"); }
                yield return null;
            }
            PlayerController.BotInput = Vector2.zero;
            yield return new WaitForSecondsRealtime(3.5f);
            Shot("results");
            var gm = GameManager.Instance;
            if (gm != null)
            {
                Debug.Log($"[DemoBot] RESULT won={gm.Won} score={gm.Score} gems={gm.GemsCollected} smashed={gm.SkeletonsSmashed} hearts={gm.Hearts} diamonds={gm.DiamondsEarned}");
                yield return new WaitForSecondsRealtime(1f);
                PlayerController.BotInput = null;
                gm.GoToCampus();
            }
        }

        void Steer()
        {
            var p = PlayerController.Instance;
            var gm = GameManager.Instance;
            if (p == null || gm == null || !gm.IsPlaying) return;
            Vector3 me = p.transform.position;

            SkeletonEnemy nearestEnemy = null; float enemyDist = float.MaxValue;
            foreach (var e in FindObjectsByType<SkeletonEnemy>(FindObjectsSortMode.None))
            {
                if (!e.IsActive) continue;
                float d = Vector3.Distance(me, e.transform.position);
                if (d < enemyDist) { enemyDist = d; nearestEnemy = e; }
            }
            Pickup nearestGem = null; float gemDist = float.MaxValue;
            foreach (var g in FindObjectsByType<Pickup>(FindObjectsSortMode.None))
            {
                float d = Vector3.Distance(me, g.transform.position);
                if (g.type == PickupType.Heart && gm.Hearts >= gm.maxHearts) continue;
                if (d < gemDist) { gemDist = d; nearestGem = g; }
            }

            Vector3 dir = Vector3.zero;
            if (nearestEnemy != null && enemyDist < 4.5f && p.DashReady01 >= 1f)
            {
                dir = nearestEnemy.transform.position - me;          // charge!
                if (enemyDist < 3.5f) { SetInput(dir); p.TryDash(); return; }
            }
            else if (nearestEnemy != null && enemyDist < 3f && !p.IsRaging)
            {
                dir = me - nearestEnemy.transform.position;          // back off while dash recharges
            }
            else if (nearestGem != null)
            {
                dir = nearestGem.transform.position - me;
            }
            SetInput(dir);
        }

        static void SetInput(Vector3 worldDir)
        {
            worldDir.y = 0f;
            if (worldDir.sqrMagnitude < 0.01f) { PlayerController.BotInput = Vector2.zero; return; }
            // undo the camera yaw that PlayerController applies to stick input
            float yaw = Camera.main != null ? Camera.main.transform.eulerAngles.y : 45f;
            Vector3 local = Quaternion.Euler(0f, -yaw, 0f) * worldDir.normalized;
            PlayerController.BotInput = new Vector2(local.x, local.z);
        }

        void Shot(string label)
        {
            if (string.IsNullOrEmpty(ShotsDir)) return;
            Directory.CreateDirectory(ShotsDir);
            string file = Path.Combine(ShotsDir, $"{shotIndex++:00}_{label}.png");
            ScreenCapture.CaptureScreenshot(file);
            Debug.Log("[DemoBot] screenshot " + file);
        }
    }
}
