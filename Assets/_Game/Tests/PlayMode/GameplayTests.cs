using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace BoneDash.Tests
{
    /// <summary>
    /// Plays the real Game scene and checks the rules: countdown, gems, combo, dash smash,
    /// damage, death and winning by surviving the timer. Also saves screenshots for review.
    /// </summary>
    public class GameplayTests
    {
        IEnumerator LoadGame()
        {
            PlayerController.BotInput = null;
            SceneManager.LoadScene("Game");
            yield return null;
            yield return null;
            Assert.IsNotNull(GameManager.Instance, "GameManager missing");
            // wait for the 3-2-1 countdown
            float t = 0f;
            while (GameManager.Instance.State != GameState.Playing && t < 6f) { t += Time.deltaTime; yield return null; }
            Assert.AreEqual(GameState.Playing, GameManager.Instance.State, "countdown never finished");
        }

        static void Shot(string name)
        {
            var cam = Camera.main;
            if (cam == null) return;
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Builds/Screenshots"));
            Directory.CreateDirectory(dir);
            var rt = new RenderTexture(1600, 900, 24) { antiAliasing = 2 };
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(dir, $"playmode_{name}.png"), tex.EncodeToPNG());
            cam.targetTexture = null;
            RenderTexture.active = null;
            Object.Destroy(rt);
            Object.Destroy(tex);
        }

        [UnityTest]
        public IEnumerator GemsGiveScoreAndCombo()
        {
            yield return LoadGame();
            var gm = GameManager.Instance;
            var player = PlayerController.Instance;
            yield return new WaitForSeconds(0.3f); // spawner places gems on its first Update
            var gems = Object.FindObjectsByType<Pickup>(FindObjectsSortMode.None);
            Assert.GreaterOrEqual(gems.Length, 3, "spawner should keep gems on the field");
            Shot("start");

            int before = gm.Score;
            int collected = 0;
            foreach (var g in gems)
            {
                if (g == null || g.type == PickupType.Heart || g.type == PickupType.Star) continue;
                player.GetComponent<Rigidbody>().position = g.transform.position;
                player.transform.position = g.transform.position;
                yield return new WaitForFixedUpdate();
                yield return null;
                collected++;
                if (collected == 2) break;
            }
            Assert.Greater(gm.Score, before, "collecting gems must add score");
            Assert.GreaterOrEqual(gm.Combo, 2, "two quick gems should build a combo");
            Assert.GreaterOrEqual(gm.GemsCollected, 2);
        }

        [UnityTest]
        public IEnumerator DashSmashesSkeleton()
        {
            yield return LoadGame();
            var gm = GameManager.Instance;
            var player = PlayerController.Instance;
            var spawner = Object.FindFirstObjectByType<Spawner>();
            var enemy = Object.Instantiate(spawner.normalSkeleton, player.transform.position + player.transform.forward * 3f, Quaternion.identity);
            yield return new WaitForSeconds(enemy.spawnDuration + 0.3f);
            Shot("skeleton_spawned");
            Assert.IsTrue(enemy.IsActive, "skeleton should be active after rising");

            // aim at the skeleton and dash
            Vector3 dir = enemy.transform.position - player.transform.position; dir.y = 0f;
            float yaw = Camera.main.transform.eulerAngles.y;
            Vector3 local = Quaternion.Euler(0f, -yaw, 0f) * dir.normalized;
            PlayerController.BotInput = new Vector2(local.x, local.z);
            yield return null;
            int smashedBefore = gm.SkeletonsSmashed;
            player.TryDash();
            float t = 0f;
            while (!enemy.IsDead && t < 1.5f) { t += Time.deltaTime; yield return null; }
            PlayerController.BotInput = null;
            Shot("after_dash");
            Assert.IsTrue(enemy.IsDead, "dash should smash the skeleton");
            Assert.AreEqual(smashedBefore + 1, gm.SkeletonsSmashed);
            Assert.AreEqual(gm.maxHearts, gm.Hearts, "player must not lose hearts while dashing");
        }

        [UnityTest]
        public IEnumerator BossNeedsThreeDashes()
        {
            yield return LoadGame();
            var gm = GameManager.Instance;
            var player = PlayerController.Instance;
            var spawner = Object.FindFirstObjectByType<Spawner>();
            var boss = Object.Instantiate(spawner.bossSkeleton, player.transform.position + player.transform.forward * 3f, Quaternion.identity);
            yield return new WaitForSeconds(boss.spawnDuration + 0.3f);
            Assert.IsTrue(boss.IsActive);
            for (int i = 0; i < 2; i++)
            {
                boss.Smash(player.transform.position);
                Assert.IsFalse(boss.IsDead, $"boss must survive hit {i + 1}");
                yield return new WaitForSeconds(0.6f);
            }
            Assert.AreEqual(1, boss.HitsLeft);
            Shot("boss_staggered");
            boss.Smash(player.transform.position);
            Assert.IsTrue(boss.IsDead, "third hit kills the boss");
            yield return null;
            bool dropped = false;
            foreach (var p in Object.FindObjectsByType<Pickup>(FindObjectsSortMode.None)) if (p.type == PickupType.BigGem) dropped = true;
            Assert.IsTrue(dropped, "boss drops a big gem");
        }

        [UnityTest]
        public IEnumerator ThreeHitsEndTheRound()
        {
            yield return LoadGame();
            var gm = GameManager.Instance;
            var player = PlayerController.Instance;
            for (int i = 0; i < 3; i++)
            {
                Assert.IsTrue(player.TakeHit(player.transform.position + Vector3.forward), $"hit {i} should land");
                if (i < 2) yield return new WaitForSeconds(player.invulnerableTime + 0.1f);
            }
            Assert.AreEqual(0, gm.Hearts);
            Assert.IsTrue(player.IsDead);
            float t = 0f;
            while (gm.State != GameState.GameOver && t < 4f) { t += Time.deltaTime; yield return null; }
            Assert.AreEqual(GameState.GameOver, gm.State);
            Assert.IsFalse(gm.Won);
            yield return new WaitForSeconds(1f);
            Shot("defeated");
        }

        [UnityTest]
        public IEnumerator SurvivingTheTimerWins()
        {
            yield return LoadGame();
            var gm = GameManager.Instance;
            // fast-forward: pretend only 1 second is left
            var field = typeof(GameManager).GetProperty("TimeLeft");
            field.SetValue(gm, 1f);
            float t = 0f;
            while (gm.State != GameState.GameOver && t < 4f) { t += Time.deltaTime; yield return null; }
            Assert.AreEqual(GameState.GameOver, gm.State);
            Assert.IsTrue(gm.Won);
            Assert.GreaterOrEqual(gm.StarsEarned(), 1);
            yield return new WaitForSeconds(2.5f);
            Shot("won");
        }

        [UnityTest]
        public IEnumerator HalfMinuteSoakWithBot()
        {
            // the demo bot plays for 30 s: no exceptions, enemies spawn, score goes up
            yield return LoadGame();
            var gm = GameManager.Instance;
            var bot = new GameObject("TestBot").AddComponent<TestBotDriver>();
            float t = 0f;
            bool shotTaken = false;
            while (t < 30f && gm.State == GameState.Playing)
            {
                t += Time.deltaTime;
                if (!shotTaken && t > 15f) { Shot("soak_15s"); shotTaken = true; }
                yield return null;
            }
            Object.Destroy(bot);
            PlayerController.BotInput = null;
            Debug.Log($"[Soak] score={gm.Score} gems={gm.GemsCollected} smashed={gm.SkeletonsSmashed} hearts={gm.Hearts} state={gm.State}");
            Assert.Greater(gm.Score, 0, "bot should score something in 30 s");
            Assert.Greater(Object.FindObjectsByType<SkeletonEnemy>(FindObjectsSortMode.None).Length + gm.SkeletonsSmashed, 0, "skeletons should spawn");
        }

        [UnityTest]
        public IEnumerator CampusLoopCollectUpgradeAndArena()
        {
            Economy.ResetAll();
            PlayerController.BotInput = null;
            SceneManager.LoadScene("Campus");
            yield return null;
            yield return new WaitForSeconds(0.5f);
            var cm = CampusManager.Instance;
            Assert.IsNotNull(cm, "CampusManager missing");
            var player = PlayerController.Instance;
            Assert.IsNotNull(player, "knight missing");
            Shot("campus_start");

            // walking up to a full gold mine empties it into the treasury
            var mine = System.Array.Find(cm.miners, m => m.res == Res.Gold);
            Assert.GreaterOrEqual(mine.Fill01, 0.99f, "new mines start full");
            int goldBefore = Economy.Get(Res.Gold);
            Teleport(player, mine.transform.position + new Vector3(cm.RangeOf(mine) - 0.4f, 0f, 0f));
            yield return new WaitForSeconds(0.4f);
            Assert.Greater(Economy.Get(Res.Gold), goldBefore, "standing at the mine should collect gold");
            Assert.Less(mine.Fill01, 0.2f, "mine is emptied");

            // standing next to the EE building opens its card; the button upgrades it
            var ee = System.Array.Find(cm.buildings, b => b.id == "EE");
            Teleport(player, ee.ApproachPoint(player.transform.position, 0.6f));
            yield return new WaitForSeconds(0.4f);
            Assert.AreEqual(ee, cm.Current, "EE card should open next to the EE building");
            Assert.IsTrue(cm.hud.CardVisible, "card visible");
            Shot("campus_card");
            cm.DoAction();
            Assert.AreEqual(2, Economy.Level("EE"), "EE upgraded to level 2");
            yield return new WaitForSeconds(0.6f);
            Shot("campus_upgraded");

            // the futsal ground is the arena gate
            var arena = System.Array.Find(cm.buildings, b => b.kind == BuildingKind.Arena);
            Teleport(player, arena.FrontPoint(0.6f)); // the side facing the camera
            yield return new WaitForSeconds(0.4f);
            Assert.AreEqual(arena, cm.Current, "arena card");
            cm.DoAction();
            yield return null;
            yield return null;
            Assert.AreEqual("Game", SceneManager.GetActiveScene().name, "FIGHT! loads the arena");

            // finishing a round pays diamonds into the campus treasury
            yield return null;
            int diamonds = Economy.Get(Res.Diamond);
            GameManager.Instance.EndRound(true);
            Assert.Greater(Economy.Get(Res.Diamond), diamonds, "winning pays diamonds");
            Economy.ResetAll();
        }

        static void Teleport(PlayerController p, Vector3 pos)
        {
            pos.y = 0.05f;
            var rb = p.GetComponent<Rigidbody>();
            p.transform.position = pos;
            rb.position = pos;
            rb.linearVelocity = Vector3.zero;
        }

        [UnityTest]
        public IEnumerator MenuPlayButtonLoadsGame()
        {
            SceneManager.LoadScene("MainMenu");
            yield return null;
            yield return new WaitForSeconds(0.5f);
            Shot("menu");
            var menu = Object.FindFirstObjectByType<MainMenuController>();
            Assert.IsNotNull(menu);
            menu.playButton.onClick.Invoke();
            yield return null;
            yield return null;
            Assert.AreEqual("Campus", SceneManager.GetActiveScene().name, "PLAY opens the tiny campus");
        }
    }

    /// <summary>Same steering as DemoBot, usable inside a test.</summary>
    public class TestBotDriver : MonoBehaviour
    {
        void Update()
        {
            var p = PlayerController.Instance;
            var gm = GameManager.Instance;
            if (p == null || gm == null || !gm.IsPlaying) return;
            Vector3 me = p.transform.position;
            SkeletonEnemy foe = null; float fd = 999f;
            foreach (var e in Object.FindObjectsByType<SkeletonEnemy>(FindObjectsSortMode.None))
            {
                if (!e.IsActive) continue;
                float d = Vector3.Distance(me, e.transform.position);
                if (d < fd) { fd = d; foe = e; }
            }
            Pickup gem = null; float gd = 999f;
            foreach (var g in Object.FindObjectsByType<Pickup>(FindObjectsSortMode.None))
            {
                float d = Vector3.Distance(me, g.transform.position);
                if (d < gd) { gd = d; gem = g; }
            }
            Vector3 dir = Vector3.zero;
            if (foe != null && fd < 3.5f && p.DashReady01 >= 1f) { dir = foe.transform.position - me; Steer(dir); p.TryDash(); return; }
            if (foe != null && fd < 2.5f) dir = me - foe.transform.position;
            else if (gem != null) dir = gem.transform.position - me;
            Steer(dir);
        }

        static void Steer(Vector3 dir)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) { PlayerController.BotInput = Vector2.zero; return; }
            float yaw = Camera.main != null ? Camera.main.transform.eulerAngles.y : 45f;
            Vector3 l = Quaternion.Euler(0f, -yaw, 0f) * dir.normalized;
            PlayerController.BotInput = new Vector2(l.x, l.z);
        }
    }
}
