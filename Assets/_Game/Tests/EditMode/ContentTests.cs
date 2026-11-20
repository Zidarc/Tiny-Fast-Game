using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace BoneDash.Tests
{
    /// <summary>Checks that the generated content is wired correctly (no missing references).</summary>
    public class ContentTests
    {
        const string Prefabs = "Assets/_Game/Prefabs";

        static GameObject Prefab(string name)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>($"{Prefabs}/{name}.prefab");
            Assert.IsNotNull(go, $"Prefab {name} missing");
            return go;
        }

        [Test]
        public void ScenesAreInBuildSettings()
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            Assert.AreEqual("Assets/_Game/Scenes/MainMenu.unity", scenes[0], "MainMenu must be scene 0 (first scene on device)");
            CollectionAssert.Contains(scenes, "Assets/_Game/Scenes/Game.unity");
            CollectionAssert.Contains(scenes, "Assets/_Game/Scenes/Campus.unity");
        }

        [Test]
        public void CampusSceneIsWired()
        {
            EditorSceneManager.OpenScene("Assets/_Game/Scenes/Campus.unity");
            var cm = Object.FindFirstObjectByType<CampusManager>();
            Assert.IsNotNull(cm, "CampusManager missing");
            foreach (var f in typeof(CampusManager).GetFields())
            {
                var v = f.GetValue(cm);
                if (f.FieldType.IsValueType) continue;
                Assert.IsTrue(v != null && !(v is Object o && o == null), $"CampusManager field '{f.Name}' not assigned");
            }
            Assert.AreEqual(5, cm.miners.Length, "2 gold mines, 2 elixir pumps, 1 dark drill");
            Assert.IsTrue(cm.miners.All(m => m != null && m.indicator != null && m.label != null), "miner visuals");
            CollectionAssert.AreEquivalent(Balance.MinerIds, cm.miners.Select(m => m.id).ToArray(), "miner ids match the save keys");
            foreach (var id in new[] { "CS", "EE", "MP", "AI" })
            {
                var b = cm.buildings.FirstOrDefault(x => x != null && x.id == id);
                Assert.IsNotNull(b, "building " + id);
                Assert.AreEqual(BuildingKind.Upgradable, b.kind);
                Assert.IsNotNull(b.visual, id + " visual");
                Assert.AreEqual(4, b.flags.Length, id + " level flags");
                Assert.Greater(b.footprintSize.x, 1f, id + " footprint");
                Assert.IsNotNull(Balance.Building(id), id + " has balance data");
            }
            Assert.AreEqual(1, cm.buildings.Count(b => b.kind == BuildingKind.Armory), "one armory");
            Assert.AreEqual(1, cm.buildings.Count(b => b.kind == BuildingKind.Arena), "one arena gate");
            Assert.IsTrue(cm.buildings.All(b => b.label != null), "every building has a label");

            var hud = cm.hud;
            foreach (var f in typeof(CampusHUD).GetFields())
            {
                var v = f.GetValue(hud);
                if (f.FieldType.IsValueType) continue;
                Assert.IsTrue(v != null && !(v is Object o && o == null), $"CampusHUD field '{f.Name}' not assigned");
                if (v is System.Array arr)
                    foreach (var e in arr) Assert.IsTrue(e != null && !(e is Object eo && eo == null), $"CampusHUD array '{f.Name}' has an empty slot");
            }
            Assert.AreEqual(4, hud.resourceTexts.Length);

            var pc = Object.FindFirstObjectByType<PlayerController>();
            Assert.IsNotNull(pc, "knight");
            Assert.AreEqual(5, pc.weaponPrefabs.Length, "one weapon per level");
            Assert.IsNotNull(pc.weaponSlot, "hand slot");
            Assert.AreEqual(pc.transform, Object.FindFirstObjectByType<IsoCameraFollow>().target);
            Assert.IsNotNull(Object.FindFirstObjectByType<EventSystem>().GetComponent<InputSystemUIInputModule>());
            var tri = NavMesh.CalculateTriangulation();
            Assert.Greater(tri.vertices.Length, 10, "campus NavMesh (used by the demo bot) not baked");
        }

        [Test]
        public void EconomyRules()
        {
            Economy.ResetAll();
            try
            {
                Assert.AreEqual(350, Economy.Get(Res.Gold), "start gold");
                Assert.AreEqual(5, Economy.Get(Res.Diamond), "start diamonds");
                Assert.AreEqual(1, Economy.Level("EE"));
                Assert.AreEqual(1, Economy.WeaponLevel);
                Assert.IsFalse(Economy.Spend(new Cost(99999, 0)), "can't overspend");
                Assert.AreEqual(350, Economy.Get(Res.Gold), "failed spend changes nothing");
                Assert.IsTrue(Economy.Spend(new Cost(100, 50)));
                Assert.AreEqual(250, Economy.Get(Res.Gold));
                Assert.AreEqual(250, Economy.Get(Res.Elixir));
                Economy.Add(Res.Dark, 7);
                Assert.AreEqual(7, Economy.Get(Res.Dark));

                // main hall caps the other buildings and the weapon at its level + 1
                Assert.AreEqual(2, Balance.MaxLevelFor("EE"));
                Assert.AreEqual(Balance.MaxLevel, Balance.MaxLevelFor("CS"));
                Assert.AreEqual(2, Balance.MaxWeaponLevel);
                Economy.SetLevel("CS", 3);
                Assert.AreEqual(4, Balance.MaxLevelFor("AI"));

                // upgrades make miners better
                Assert.Greater(Balance.Rate(Res.Gold, 2), Balance.Rate(Res.Gold, 1));
                Assert.Greater(Balance.Capacity(Res.Elixir, 2), Balance.Capacity(Res.Elixir, 1));
                Assert.Less(Balance.Weapon(2).cooldown, Balance.Weapon(1).cooldown, "better weapon = faster dash");
                Assert.Greater(Balance.ArenaReward(true, 300), Balance.ArenaReward(false, 300), "winning pays more");
                Assert.GreaterOrEqual(Balance.ArenaReward(false, 0), 1, "even a loss pays something");

                // a fresh miner starts full and is emptied by collecting
                Assert.Greater((System.DateTime.UtcNow - Economy.LastCollect("Gold1")).TotalSeconds, 600);
            }
            finally
            {
                Economy.ResetAll();
            }
        }

        [Test]
        public void PlayerPrefabIsComplete()
        {
            var p = Prefab("Player");
            var pc = p.GetComponent<PlayerController>();
            Assert.IsNotNull(pc);
            Assert.IsNotNull(p.GetComponent<Rigidbody>());
            Assert.IsNotNull(p.GetComponent<CapsuleCollider>());
            Assert.IsNotNull(pc.animator, "animator");
            Assert.IsNotNull(pc.animator.runtimeAnimatorController, "animator controller");
            Assert.IsNotNull(pc.dashTrail, "dash trail");
            Assert.IsNotNull(pc.hitFxPrefab, "hit fx");
            Assert.Greater(pc.blinkRenderers.Length, 3, "blink renderers");
            Assert.AreEqual("Player", p.tag);
            Assert.IsTrue(pc.animator.GetComponentsInChildren<SkinnedMeshRenderer>().Length > 0, "knight mesh");
        }

        [TestCase("Skeleton")]
        [TestCase("SkeletonFast")]
        [TestCase("SkeletonBoss")]
        public void SkeletonPrefabIsComplete(string name)
        {
            var s = Prefab(name);
            var se = s.GetComponent<SkeletonEnemy>();
            Assert.IsNotNull(se);
            Assert.IsNotNull(s.GetComponent<NavMeshAgent>());
            Assert.IsNotNull(se.animator);
            Assert.IsNotNull(se.animator.runtimeAnimatorController);
            Assert.IsNotNull(se.hitTrigger);
            Assert.IsTrue(se.hitTrigger.isTrigger);
            Assert.IsTrue(s.GetComponent<Rigidbody>().isKinematic);
            Assert.IsNotNull(se.smashFxPrefab);
        }

        [TestCase("Gem")]
        [TestCase("BigGem")]
        [TestCase("Heart")]
        [TestCase("Star")]
        public void PickupPrefabIsComplete(string name)
        {
            var g = Prefab(name);
            var p = g.GetComponent<Pickup>();
            Assert.IsNotNull(p);
            Assert.IsNotNull(p.visual);
            Assert.IsTrue(g.GetComponent<Collider>().isTrigger);
            Assert.IsNotNull(p.collectFxPrefab);
            Assert.IsTrue(p.visual.GetComponentsInChildren<MeshRenderer>().Length > 0, "visible mesh");
        }

        [Test]
        public void EveryAnimatorClipIsAssigned()
        {
            foreach (var path in AssetDatabase.FindAssets("t:AnimatorController", new[] { "Assets/_Game/Generated" }).Select(AssetDatabase.GUIDToAssetPath))
            {
                var c = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(path);
                foreach (var clip in c.animationClips) Assert.IsNotNull(clip, $"null clip in {path}");
                Assert.Greater(c.animationClips.Length, 0, path);
            }
        }

        [Test]
        public void AudioManagerHasEverySound()
        {
            var am = Prefab("AudioManager").GetComponent<AudioManager>();
            Assert.IsNotNull(am.menuMusic, "menu music");
            Assert.IsNotNull(am.gameMusic, "game music");
            foreach (Sfx id in System.Enum.GetValues(typeof(Sfx)))
            {
                var e = am.sounds.FirstOrDefault(s => s.id == id);
                Assert.IsNotNull(e, $"no entry for {id}");
                Assert.IsTrue(e.clips != null && e.clips.Length > 0 && e.clips.All(c => c != null), $"no clips for {id}");
            }
        }

        [Test]
        public void GameSceneIsWired()
        {
            EditorSceneManager.OpenScene("Assets/_Game/Scenes/Game.unity");
            var gm = Object.FindFirstObjectByType<GameManager>();
            Assert.IsNotNull(gm);
            Assert.IsNotNull(gm.popupPrefab);
            var sp = Object.FindFirstObjectByType<Spawner>();
            Assert.IsNotNull(sp);
            Assert.IsNotNull(sp.gemPrefab); Assert.IsNotNull(sp.bigGemPrefab); Assert.IsNotNull(sp.heartPrefab); Assert.IsNotNull(sp.starPrefab);
            Assert.IsNotNull(sp.normalSkeleton); Assert.IsNotNull(sp.fastSkeleton); Assert.IsNotNull(sp.bossSkeleton);
            Assert.AreEqual(3, sp.bossSkeleton.hitsToKill, "boss needs 3 dashes");
            Assert.IsNotNull(sp.bossSkeleton.dropOnDeath, "boss drops a big gem");
            Assert.AreNotEqual(0, sp.blockingMask.value);
            Assert.IsNotNull(Object.FindFirstObjectByType<PlayerController>());
            Assert.IsNotNull(Object.FindFirstObjectByType<IsoCameraFollow>().target);
            Assert.IsNotNull(Object.FindFirstObjectByType<EventSystem>().GetComponent<InputSystemUIInputModule>());

            var hud = Object.FindFirstObjectByType<HUDController>();
            Assert.IsNotNull(hud);
            foreach (var f in typeof(HUDController).GetFields())
            {
                var v = f.GetValue(hud);
                if (f.FieldType.IsValueType) continue;
                Assert.IsTrue(v != null && !(v is Object o && o == null), $"HUD field '{f.Name}' not assigned");
            }
            Assert.AreEqual(3, hud.hearts.Length);

            var tri = NavMesh.CalculateTriangulation();
            Assert.Greater(tri.vertices.Length, 10, "NavMesh not baked");
            Assert.IsTrue(NavMesh.SamplePosition(Vector3.zero, out _, 1f, NavMesh.AllAreas), "centre of arena not walkable");
        }

        [Test]
        public void ScoreBoardKeepsTopFive()
        {
            string backup = PlayerPrefs.GetString(ScoreBoard.Key, "");
            try
            {
                ScoreBoard.Clear();
                foreach (int s in new[] { 10, 50, 30, 70, 20, 60 }) ScoreBoard.Submit(s);
                CollectionAssert.AreEqual(new[] { 70, 60, 50, 30, 20 }, ScoreBoard.Load(), "keeps the 5 best, sorted");
                Assert.AreEqual(0, ScoreBoard.Submit(5), "too low to rank");
                Assert.AreEqual(2, ScoreBoard.Submit(65), "65 lands in 2nd place");
                Assert.AreEqual(0, ScoreBoard.Submit(0), "zero never ranks");
                PlayerPrefs.SetString(ScoreBoard.Key, "{not json");
                Assert.AreEqual(0, ScoreBoard.Load().Count, "corrupted data is ignored");
            }
            finally
            {
                PlayerPrefs.SetString(ScoreBoard.Key, backup);
                PlayerPrefs.Save();
            }
        }

        [Test]
        public void MenuSceneIsWired()
        {
            EditorSceneManager.OpenScene("Assets/_Game/Scenes/MainMenu.unity");
            var menu = Object.FindFirstObjectByType<MainMenuController>();
            Assert.IsNotNull(menu);
            foreach (var f in typeof(MainMenuController).GetFields())
            {
                var v = f.GetValue(menu);
                Assert.IsTrue(v != null && !(v is Object o && o == null), $"Menu field '{f.Name}' not assigned");
            }
            Assert.IsNotNull(Camera.main);
        }
    }
}
