using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using static BoneDash.EditorTools.BoneDashContent;

namespace BoneDash.EditorTools
{
    /// <summary>Builds all gameplay prefabs. Every prefab is a normal asset you can open and tweak afterwards.</summary>
    public static class BoneDashPrefabs
    {
        public class Refs
        {
            public GameObject player, skeleton, skeletonFast, skeletonBoss, gem, bigGem, heart, star, popup, audioManager;
            public GameObject[] weapons;   // one per weapon level (campus Armory)
            public GameObject fxDust, fxSmash, fxGem, fxBigGem, fxHeart, fxStar, fxHit;
            public Material knightMat, skeletonMat, skeletonFastMat, pickupMat, trailMat, rageTrailMat, barbarianMat;
            public RuntimeAnimatorController knightCtrl, skeletonCtrl, knightMenuCtrl, skeletonTauntCtrl, skeletonIdleCtrl;
        }

        public static Refs BuildAll()
        {
            var r = new Refs();
            BuildFont();

            // ---------- materials
            var knightTex = Load<Texture2D>($"{P.Chars}/Knight/knight_texture.png");
            var skelTex = Load<Texture2D>($"{P.Chars}/Skeletons/skeleton_texture.png");
            var pickTex = Load<Texture2D>($"{P.Pickups}/platformer_texture.png");
            var soft = Load<Texture2D>($"{P.FX}/fx_softcircle.png");
            var spark = Load<Texture2D>($"{P.FX}/fx_spark.png");
            var ring = Load<Texture2D>($"{P.FX}/fx_ring.png");

            r.knightMat = LitMaterial("M_Knight", knightTex, Color.white, 0.25f);
            r.barbarianMat = LitMaterial("M_Barbarian", Load<Texture2D>($"{P.Chars}/Knight/Props/barbarian_texture.png"), Color.white, 0.25f);
            r.skeletonMat = LitMaterial("M_Skeleton", skelTex, Color.white, 0.2f);
            r.skeletonFastMat = LitMaterial("M_SkeletonFast", skelTex, new Color(1f, 0.62f, 0.55f), 0.2f, new Color(0.25f, 0.02f, 0.0f));
            r.pickupMat = LitMaterial("M_PickupGlow", pickTex, Color.white, 0.6f, new Color(0.55f, 0.55f, 0.55f));
            r.trailMat = ParticleMaterial("M_FX_SoftAdd", soft, true);
            var sparkMat = ParticleMaterial("M_FX_SparkAdd", spark, true);
            var smokeMat = ParticleMaterial("M_FX_Smoke", soft, false);
            var ringMat = ParticleMaterial("M_FX_RingAdd", ring, true);

            // ---------- animators
            r.knightCtrl = BuildKnightController();
            r.skeletonCtrl = BuildSkeletonController();
            r.knightMenuCtrl = BuildSingleClipController("KnightMenu", $"{P.Anims}/Rig_Medium_General.fbx", "Idle_B");
            r.skeletonTauntCtrl = BuildSingleClipController("SkeletonTaunt", $"{P.Anims}/Rig_Medium_Special.fbx", "Skeletons_Taunt_Longer");
            r.skeletonIdleCtrl = BuildSingleClipController("SkeletonIdle", $"{P.Anims}/Rig_Medium_Special.fbx", "Skeletons_Idle");

            // ---------- one-shot particle prefabs
            string fx = $"{P.Prefabs}/FX";
            r.fxDust = SavePrefab(Group("FX_SpawnDust",
                BurstFX("Smoke", smokeMat, new Color(0.45f, 0.4f, 0.36f, 0.8f), new Color(0.3f, 0.27f, 0.25f, 0.7f), 16, new Vector2(1f, 3f), new Vector2(0.8f, 1.6f), new Vector2(0.6f, 1.1f), -0.05f, 0.8f),
                BurstFX("Ring", ringMat, new Color(0.7f, 0.85f, 1f, 0.9f), new Color(0.5f, 0.7f, 1f, 0.8f), 1, new Vector2(0f, 0f), new Vector2(3.5f, 3.5f), new Vector2(0.45f, 0.45f), 0f, 0f)),
                $"{fx}/FX_SpawnDust.prefab");
            r.fxSmash = SavePrefab(Group("FX_Smash",
                BurstFX("Bones", sparkMat, new Color(1f, 0.95f, 0.8f), new Color(1f, 0.75f, 0.35f), 22, new Vector2(4f, 9f), new Vector2(0.25f, 0.6f), new Vector2(0.35f, 0.7f), 1.5f, 0.5f),
                BurstFX("Puff", smokeMat, new Color(0.9f, 0.88f, 0.8f, 0.7f), new Color(0.6f, 0.58f, 0.55f, 0.6f), 10, new Vector2(1f, 3f), new Vector2(0.7f, 1.4f), new Vector2(0.4f, 0.8f), -0.1f, 0.6f)),
                $"{fx}/FX_Smash.prefab");
            r.fxGem = SavePrefab(BurstFX("FX_Gem", sparkMat, new Color(0.4f, 0.85f, 1f), new Color(0.8f, 1f, 1f), 16, new Vector2(2.5f, 6f), new Vector2(0.25f, 0.55f), new Vector2(0.3f, 0.6f), -0.3f, 0.3f), $"{fx}/FX_Gem.prefab");
            r.fxBigGem = SavePrefab(BurstFX("FX_BigGem", sparkMat, new Color(1f, 0.35f, 0.4f), new Color(1f, 0.8f, 0.5f), 28, new Vector2(3f, 8f), new Vector2(0.3f, 0.7f), new Vector2(0.35f, 0.7f), -0.3f, 0.4f), $"{fx}/FX_BigGem.prefab");
            r.fxHeart = SavePrefab(BurstFX("FX_Heart", sparkMat, new Color(1f, 0.4f, 0.55f), new Color(1f, 0.75f, 0.8f), 20, new Vector2(2f, 5f), new Vector2(0.3f, 0.6f), new Vector2(0.4f, 0.8f), -0.6f, 0.4f, true), $"{fx}/FX_Heart.prefab");
            r.fxStar = SavePrefab(BurstFX("FX_Star", sparkMat, new Color(1f, 0.85f, 0.2f), new Color(1f, 1f, 0.6f), 30, new Vector2(4f, 9f), new Vector2(0.3f, 0.7f), new Vector2(0.4f, 0.8f), -0.2f, 0.5f), $"{fx}/FX_Star.prefab");
            r.fxHit = SavePrefab(BurstFX("FX_Hit", sparkMat, new Color(1f, 0.25f, 0.2f), new Color(1f, 0.6f, 0.3f), 18, new Vector2(3f, 7f), new Vector2(0.25f, 0.5f), new Vector2(0.25f, 0.5f), 0.5f, 0.4f), $"{fx}/FX_Hit.prefab");

            r.popup = BuildPopup();
            r.weapons = BuildWeapons(r);
            r.player = BuildPlayer(r, sparkMat);
            r.skeleton = BuildSkeleton("Skeleton", $"{P.Chars}/Skeletons/Skeleton_Minion.fbx", r.skeletonMat, r, 1f, 3, 1f, $"{P.Chars}/Skeletons/Props/Skeleton_Blade.fbx");
            r.skeletonFast = BuildSkeleton("SkeletonFast", $"{P.Chars}/Skeletons/Skeleton_Rogue.fbx", r.skeletonFastMat, r, 1.4f, 5, 0.92f, $"{P.Chars}/Skeletons/Props/Skeleton_Blade.fbx");
            r.gem = BuildPickup("Gem", $"{P.Pickups}/diamond_blue.fbx", PickupType.Gem, 1, 0f, 1f, r.pickupMat, r.fxGem);
            r.bigGem = BuildPickup("BigGem", $"{P.Pickups}/diamond_red.fbx", PickupType.BigGem, 5, 9f, 1.35f, r.pickupMat, r.fxBigGem);
            r.heart = BuildPickup("Heart", $"{P.Pickups}/heart_red.fbx", PickupType.Heart, 1, 10f, 1.15f, r.pickupMat, r.fxHeart);
            r.star = BuildPickup("Star", $"{P.Pickups}/star_yellow.fbx", PickupType.Star, 0, 10f, 1.1f, r.pickupMat, r.fxStar);
            r.skeletonBoss = BuildSkeleton("SkeletonBoss", $"{P.Chars}/Skeletons/Skeleton_Warrior.fbx", r.skeletonMat, r, 0.8f, 20, 1.6f, $"{P.Chars}/Skeletons/Props/Skeleton_Blade.fbx",
                hitsToKill: 3, drop: r.bigGem.GetComponent<Pickup>());
            r.audioManager = BuildAudioManager();
            AssetDatabase.SaveAssets();
            return r;
        }

        static GameObject Group(string name, params GameObject[] children)
        {
            var root = new GameObject(name);
            foreach (var c in children) c.transform.SetParent(root.transform, false);
            // children destroy themselves (stopAction), parent needs its own timer
            root.AddComponent<AutoDestroy>().delay = 2f;
            foreach (var ps in root.GetComponentsInChildren<ParticleSystem>())
            {
                var main = ps.main;
                main.stopAction = ParticleSystemStopAction.None;
            }
            return root;
        }

        // ------------------------------------------------------------------ popup

        static GameObject BuildPopup()
        {
            var go = new GameObject("Popup");
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.font = UIFactory.Font;
            tmp.fontSharedMaterial = UIFactory.FontOutline;
            tmp.fontSize = 9.5f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.text = "+1";
            tmp.rectTransform.sizeDelta = new Vector2(8f, 2f);
            var r = go.GetComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            var ft = go.AddComponent<FloatingText>();
            ft.label = tmp;
            return SavePrefab(go, $"{P.Prefabs}/Popup.prefab");
        }

        // ------------------------------------------------------------------ player

        static GameObject BuildPlayer(Refs r, Material sparkMat)
        {
            var root = new GameObject("Player");
            root.tag = "Player";
            var rb = root.AddComponent<Rigidbody>();
            rb.mass = 1f;
            rb.linearDamping = 0f;
            rb.angularDamping = 0f;
            rb.constraints = RigidbodyConstraints.FreezeRotation;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            var cap = root.AddComponent<CapsuleCollider>();
            cap.center = new Vector3(0f, 1.1f, 0f);
            cap.radius = 0.5f;
            cap.height = 2.2f;
            var pm = new PhysicsMaterial("Player_NoFriction") { dynamicFriction = 0f, staticFriction = 0f, frictionCombine = PhysicsMaterialCombine.Minimum, bounciness = 0f };
            AssetDatabase.DeleteAsset($"{P.Gen}/Materials/Player_NoFriction.asset");
            AssetDatabase.CreateAsset(pm, $"{P.Gen}/Materials/Player_NoFriction.asset");
            cap.sharedMaterial = pm;

            var model = Model($"{P.Chars}/Knight/Knight.fbx", root.transform, r.knightMat, r.knightCtrl);
            // sword in right hand, shield in left hand (KayKit rigs have "handslot" bones for this)
            var sword = Attach($"{P.Chars}/Knight/Props/sword_1handed.fbx", FindDeep(model.transform, "handslot.r"), r.knightMat, Vector3.zero, Vector3.zero);
            var shield = Attach($"{P.Chars}/Knight/Props/shield_badge_color.fbx", FindDeep(model.transform, "handslot.l"), r.knightMat, Vector3.zero, Vector3.zero);

            // dash trail
            var trailGo = new GameObject("DashTrail");
            trailGo.transform.SetParent(root.transform, false);
            trailGo.transform.localPosition = new Vector3(0f, 1.0f, 0f);
            var trail = trailGo.AddComponent<TrailRenderer>();
            trail.time = 0.25f;
            trail.minVertexDistance = 0.1f;
            trail.widthCurve = AnimationCurve.EaseInOut(0f, 1.4f, 1f, 0f);
            trail.sharedMaterial = r.trailMat;
            var tg = new Gradient();
            tg.SetKeys(new[] { new GradientColorKey(new Color(0.55f, 0.9f, 1f), 0f), new GradientColorKey(new Color(0.3f, 0.5f, 1f), 1f) },
                new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = tg;
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.emitting = false;

            // burst when dash starts
            var burst = BurstFX("DashBurst", sparkMat, new Color(0.6f, 0.9f, 1f), Color.white, 14, new Vector2(2f, 5f), new Vector2(0.2f, 0.45f), new Vector2(0.2f, 0.4f), 0f, 0.4f);
            burst.transform.SetParent(root.transform, false);
            burst.transform.localPosition = new Vector3(0f, 1f, 0f);
            var bps = burst.GetComponent<ParticleSystem>();
            var bm = bps.main; bm.playOnAwake = false; bm.stopAction = ParticleSystemStopAction.None;

            // rage aura (looping golden sparks while the star power-up is active)
            var aura = BurstFX("RageAura", sparkMat, new Color(1f, 0.8f, 0.2f), new Color(1f, 0.5f, 0.1f), 0, new Vector2(0.5f, 1.5f), new Vector2(0.25f, 0.5f), new Vector2(0.4f, 0.7f), -0.5f, 0.7f);
            aura.transform.SetParent(root.transform, false);
            aura.transform.localPosition = new Vector3(0f, 1f, 0f);
            var aps = aura.GetComponent<ParticleSystem>();
            var am = aps.main; am.loop = true; am.playOnAwake = false; am.stopAction = ParticleSystemStopAction.None; am.maxParticles = 80;
            var aem = aps.emission; aem.rateOverTime = 35f; aem.SetBursts(new ParticleSystem.Burst[0]);

            var pc = root.AddComponent<PlayerController>();
            pc.animator = model.GetComponent<Animator>();
            pc.dashTrail = trail;
            pc.dashBurst = bps;
            pc.rageAura = aps;
            pc.hitFxPrefab = r.fxHit;
            var blink = new List<Renderer>(model.GetComponentsInChildren<SkinnedMeshRenderer>(true));
            if (sword != null) blink.AddRange(sword.GetComponentsInChildren<MeshRenderer>());
            if (shield != null) blink.AddRange(shield.GetComponentsInChildren<MeshRenderer>());
            pc.blinkRenderers = blink.ToArray();
            pc.weaponSlot = FindDeep(model.transform, "handslot.r");
            pc.weaponPrefabs = r.weapons;

            SetLayerRecursive(root, Layer("Player"));
            trailGo.layer = 0; burst.layer = 0; aura.layer = 0;
            return SavePrefab(root, $"{P.Prefabs}/Player.prefab");
        }

        // ------------------------------------------------------------------ weapons

        /// <summary>One prefab per weapon level, forged at the campus Armory: sword, axe, great sword, war axe, royal blade.</summary>
        static GameObject[] BuildWeapons(Refs r)
        {
            string[] files = { "sword_1handed", "axe_1handed", "sword_2handed", "axe_2handed", "sword_2handed_color" };
            var result = new GameObject[files.Length];
            for (int i = 0; i < files.Length; i++)
            {
                var src = Load<GameObject>($"{P.Chars}/Knight/Props/{files[i]}.fbx");
                var w = (GameObject)PrefabUtility.InstantiatePrefab(src);
                PrefabUtility.UnpackPrefabInstance(w, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                w.name = $"Weapon{i + 1}_{files[i]}";
                ApplyMaterial(w, files[i].StartsWith("axe") ? r.barbarianMat : r.knightMat);
                foreach (var c in w.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                foreach (var mr in w.GetComponentsInChildren<MeshRenderer>()) mr.shadowCastingMode = ShadowCastingMode.On;
                result[i] = SavePrefab(w, $"{P.Prefabs}/Weapons/{w.name}.prefab");
            }
            return result;
        }

        // ------------------------------------------------------------------ skeletons

        static GameObject BuildSkeleton(string name, string fbx, Material mat, Refs r, float speedMul, int score, float scale, string weaponFbx,
            int hitsToKill = 1, Pickup drop = null)
        {
            var root = new GameObject(name);
            var agent = root.AddComponent<NavMeshAgent>();
            agent.radius = 0.55f * Mathf.Max(1f, scale * 0.85f);
            agent.height = 2f * scale;
            agent.speed = 3f;
            agent.angularSpeed = 540f;
            agent.acceleration = 25f;
            agent.stoppingDistance = 0f;
            agent.autoBraking = false;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.MedQualityObstacleAvoidance;
            var rb = root.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            var trig = root.AddComponent<CapsuleCollider>();
            trig.isTrigger = true;
            trig.center = new Vector3(0f, 1f * scale, 0f);
            trig.radius = 0.62f * scale;
            trig.height = 2f * scale;

            var model = Model(fbx, root.transform, mat, r.skeletonCtrl);
            model.transform.localScale = Vector3.one * scale;
            if (!string.IsNullOrEmpty(weaponFbx))
                Attach(weaponFbx, FindDeep(model.transform, "handslot.r"), mat, Vector3.zero, Vector3.zero);

            var se = root.AddComponent<SkeletonEnemy>();
            se.animator = model.GetComponent<Animator>();
            se.hitTrigger = trig;
            se.speedMultiplier = speedMul;
            se.smashScore = score;
            se.spawnFxPrefab = r.fxDust;
            se.smashFxPrefab = r.fxSmash;
            se.hitsToKill = hitsToKill;
            se.dropOnDeath = drop;
            SetLayerRecursive(root, Layer("Enemy"));
            return SavePrefab(root, $"{P.Prefabs}/{name}.prefab");
        }

        // ------------------------------------------------------------------ pickups

        static GameObject BuildPickup(string name, string fbx, PickupType type, int value, float lifetime, float scale, Material mat, GameObject fx)
        {
            var root = new GameObject(name);
            var col = root.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.center = new Vector3(0f, 1f, 0f);
            col.radius = 0.95f;

            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            visual.localPosition = new Vector3(0f, 1f, 0f);
            var src = Load<GameObject>(fbx);
            var m = (GameObject)PrefabUtility.InstantiatePrefab(src);
            PrefabUtility.UnpackPrefabInstance(m, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            m.transform.SetParent(visual, false);
            m.transform.localScale = Vector3.one * scale;
            // centre the mesh on the Visual pivot so it spins around its middle
            var b = new Bounds(m.transform.position, Vector3.zero);
            bool first = true;
            foreach (var rr in m.GetComponentsInChildren<Renderer>()) { if (first) { b = rr.bounds; first = false; } else b.Encapsulate(rr.bounds); }
            m.transform.position -= (b.center - visual.position);
            ApplyMaterial(m, mat);
            foreach (var rr in m.GetComponentsInChildren<Renderer>()) rr.shadowCastingMode = ShadowCastingMode.Off;

            // soft shadow blob so pickups read as "on the floor"
            var p = root.AddComponent<Pickup>();
            p.type = type;
            p.value = value;
            p.lifetime = lifetime;
            p.visual = visual;
            p.collectFxPrefab = fx;
            SetLayerRecursive(root, Layer("Pickup"));
            return SavePrefab(root, $"{P.Prefabs}/{name}.prefab");
        }

        // ------------------------------------------------------------------ audio

        static GameObject BuildAudioManager()
        {
            var go = new GameObject("AudioManager");
            var am = go.AddComponent<AudioManager>();
            am.menuMusic = Load<AudioClip>($"{P.Music}/menu_theme.ogg");
            am.gameMusic = Load<AudioClip>($"{P.Music}/battle_theme.ogg");
            am.campusMusic = Load<AudioClip>($"{P.Music}/campus_theme.ogg");
            AudioClip[] C(params string[] names) => names.Select(n => AssetDatabase.LoadAssetAtPath<AudioClip>($"{P.SFX}/{n}")).Where(c => c != null).ToArray();
            am.sounds = new[]
            {
                new SfxEntry { id = Sfx.Click, clips = C("click1.ogg", "click2.ogg"), volume = 0.7f },
                new SfxEntry { id = Sfx.Gem, clips = C("Coin.wav", "Coin2.wav", "Coin3.wav"), volume = 0.7f },
                new SfxEntry { id = Sfx.BigGem, clips = C("Gold1.wav", "Gold2.wav"), volume = 0.8f },
                new SfxEntry { id = Sfx.Heart, clips = C("Bonus.wav"), volume = 0.8f },
                new SfxEntry { id = Sfx.PowerUp, clips = C("PowerUp1.wav"), volume = 0.9f },
                new SfxEntry { id = Sfx.Dash, clips = C("Whoosh.wav", "Whoosh2.wav"), volume = 0.75f },
                new SfxEntry { id = Sfx.Smash, clips = C("impactPlank_medium_000.ogg", "impactPlank_medium_001.ogg", "impactPlank_medium_002.ogg", "impactWood_heavy_000.ogg"), volume = 0.9f, pitchJitter = 0.12f },
                new SfxEntry { id = Sfx.PlayerHit, clips = C("impactPunch_heavy_000.ogg", "impactPunch_heavy_001.ogg"), volume = 1f },
                new SfxEntry { id = Sfx.EnemySpawn, clips = C("creak1.ogg", "creak2.ogg"), volume = 0.35f, pitchJitter = 0.15f },
                new SfxEntry { id = Sfx.CountdownBeep, clips = C("tone1.ogg"), volume = 0.6f, pitchJitter = 0f },
                new SfxEntry { id = Sfx.CountdownGo, clips = C("highUp.ogg"), volume = 0.7f, pitchJitter = 0f },
                new SfxEntry { id = Sfx.Win, clips = C("Success1.wav"), volume = 0.9f, pitchJitter = 0f },
                new SfxEntry { id = Sfx.Lose, clips = C("GameOver.wav"), volume = 0.9f, pitchJitter = 0f },
                new SfxEntry { id = Sfx.Collect, clips = C("Gold1.wav", "Gold2.wav"), volume = 0.85f },
                new SfxEntry { id = Sfx.Upgrade, clips = C("maximize_006.ogg", "confirmation_002.ogg"), volume = 0.9f, pitchJitter = 0.03f },
                new SfxEntry { id = Sfx.Denied, clips = C("error_004.ogg"), volume = 0.7f, pitchJitter = 0f },
            };
            return SavePrefab(go, $"{P.Prefabs}/AudioManager.prefab");
        }
    }
}
