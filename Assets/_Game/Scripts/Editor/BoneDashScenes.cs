using System.Collections.Generic;
using TMPro;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static BoneDash.EditorTools.BoneDashContent;

namespace BoneDash.EditorTools
{
    /// <summary>Builds the two scenes (MainMenu, Game): arena, lights, camera, UI, managers.</summary>
    public static class BoneDashScenes
    {
        public const float ArenaHalf = 12f;     // arena is 24 x 24 metres
        static readonly Color Bg = new Color(0.07f, 0.06f, 0.11f);

        // ================================================================== GAME SCENE

        public static void BuildGameScene(BoneDashPrefabs.Refs r)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var volumeProfile = BuildVolumeProfile();
            BuildLighting(volumeProfile);
            var arena = BuildArena(true);
            // phone performance: merge the static arena pieces into a few meshes
            BoneDashCampus.CombineMeshes(arena.transform, "Arena", new System.Collections.Generic.HashSet<Transform>(), true, null);

            var player = (GameObject)PrefabUtility.InstantiatePrefab(r.player);
            player.transform.position = new Vector3(0f, 0.05f, -1f);
            player.transform.rotation = Quaternion.Euler(0f, 45f, 0f);

            // camera
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Bg;
            cam.fieldOfView = 38f;
            cam.nearClipPlane = 1f;
            cam.farClipPlane = 80f;
            camGo.AddComponent<AudioListener>();
            var camData = cam.GetUniversalAdditionalCameraData();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            var follow = camGo.AddComponent<IsoCameraFollow>();
            follow.target = player.transform;
            follow.clampHalfSize = new Vector2(5.5f, 5.5f);
            // put it where it will be at runtime so the Scene/Game view preview is right
            camGo.transform.rotation = Quaternion.Euler(follow.pitch, follow.yaw, 0f);
            camGo.transform.position = player.transform.position + follow.lookOffset + camGo.transform.rotation * (Vector3.back * follow.distance);

            // managers
            var gmGo = new GameObject("GameManager");
            var gm = gmGo.AddComponent<GameManager>();
            gm.popupPrefab = r.popup.GetComponent<FloatingText>();

            var spGo = new GameObject("Spawner");
            var sp = spGo.AddComponent<Spawner>();
            sp.halfSize = new Vector2(ArenaHalf - 1.6f, ArenaHalf - 1.6f);
            sp.blockingMask = 1 << Layer("Obstacle");
            sp.gemPrefab = r.gem.GetComponent<Pickup>();
            sp.bigGemPrefab = r.bigGem.GetComponent<Pickup>();
            sp.heartPrefab = r.heart.GetComponent<Pickup>();
            sp.starPrefab = r.star.GetComponent<Pickup>();
            sp.normalSkeleton = r.skeleton.GetComponent<SkeletonEnemy>();
            sp.fastSkeleton = r.skeletonFast.GetComponent<SkeletonEnemy>();
            sp.bossSkeleton = r.skeletonBoss.GetComponent<SkeletonEnemy>();

            PrefabUtility.InstantiatePrefab(r.audioManager);
            BuildEventSystem();
            BuildHUD();

            BakeNavMesh(arena, "Game");
            Save(scene, $"{P.Scenes}/Game.unity");
        }

        // ================================================================== MENU SCENE

        public static void BuildMenuScene(BoneDashPrefabs.Refs r)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // Tiny World theme on the very first screen: the floating FAST campus, slowly orbited
            BoneDashCampus.BuildMenuBackdrop(r);

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = BoneDashCampus.SkyColor;
            cam.fieldOfView = 40f;
            cam.nearClipPlane = 1f;
            cam.farClipPlane = 320f;
            camGo.AddComponent<AudioListener>();
            var camData = cam.GetUniversalAdditionalCameraData();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            var orbit = camGo.AddComponent<MenuCameraOrbit>();
            orbit.center = new Vector3(0f, 0f, 0f);
            orbit.distance = 66f;
            orbit.height = 46f;
            orbit.degreesPerSecond = 3.5f;
            orbit.startAngle = 45f;               // same side as the in-game camera
            orbit.lookOffset = new Vector3(0f, -4f, 0f);
            orbit.screenShiftYaw = -15f;          // island on the right, buttons on the left
            float a = orbit.startAngle * Mathf.Deg2Rad;
            camGo.transform.position = orbit.center + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * orbit.distance + Vector3.up * orbit.height;
            camGo.transform.LookAt(orbit.center + orbit.lookOffset);
            camGo.transform.Rotate(0f, orbit.screenShiftYaw, 0f, Space.World);

            PrefabUtility.InstantiatePrefab(r.audioManager);
            BuildEventSystem();
            BuildMenuUI();
            Save(scene, $"{P.Scenes}/MainMenu.unity");
        }

        static GameObject Diorama(string fbx, Material mat, RuntimeAnimatorController ctrl, Vector3 pos, float yaw, float scale)
        {
            var holder = new GameObject(System.IO.Path.GetFileNameWithoutExtension(fbx));
            holder.transform.position = pos;
            holder.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            var m = Model(fbx, holder.transform, mat, ctrl);
            m.transform.localScale = Vector3.one * scale;
            m.GetComponent<Animator>().cullingMode = AnimatorCullingMode.AlwaysAnimate;
            return m;
        }

        // ================================================================== SHARED PIECES

        static void Save(Scene scene, string path)
        {
            EnsureFolder(P.Scenes);
            EditorSceneManager.SaveScene(scene, path);
        }

        static VolumeProfile BuildVolumeProfile()
        {
            string path = $"{P.Gen}/PostFX.asset";
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.85f);
            bloom.intensity.Override(0.7f);
            bloom.scatter.Override(0.6f);
            // phone GPU: start the glow at quarter size with fewer blur steps (looks the same, much cheaper)
            bloom.highQualityFiltering.Override(false);
            bloom.downscale.Override(BloomDownscaleMode.Quarter);
            bloom.maxIterations.Override(4);
            var vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.28f);
            vig.smoothness.Override(0.45f);
            var ca = profile.Add<ColorAdjustments>(true);
            ca.postExposure.Override(0.15f);
            ca.contrast.Override(12f);
            ca.saturation.Override(28f);
            ca.colorFilter.Override(new Color(1f, 0.96f, 0.9f));
            var tm = profile.Add<Tonemapping>(true);
            tm.mode.Override(TonemappingMode.Neutral);
            foreach (var c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        static void BuildLighting(VolumeProfile profile)
        {
            var sun = new GameObject("Directional Light");
            var l = sun.AddComponent<Light>();
            l.type = LightType.Directional;
            l.color = new Color(1f, 0.89f, 0.74f);
            l.intensity = 1.3f;
            l.shadows = LightShadows.Soft;
            l.shadowStrength = 0.75f;
            sun.transform.rotation = Quaternion.Euler(55f, -35f, 0f);
            if (!sun.TryGetComponent<UniversalAdditionalLightData>(out _)) sun.AddComponent<UniversalAdditionalLightData>();

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.6f, 0.58f, 0.78f);
            RenderSettings.ambientEquatorColor = new Color(0.5f, 0.42f, 0.45f);
            RenderSettings.ambientGroundColor = new Color(0.3f, 0.22f, 0.22f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Bg;
            RenderSettings.fogStartDistance = 32f;
            RenderSettings.fogEndDistance = 62f;
            RenderSettings.skybox = null;
            RenderSettings.sun = l;

            var volGo = new GameObject("Global Volume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = profile;
        }

        static void BuildEventSystem()
        {
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>(); // new Input System: touch + mouse + gamepad
        }

        // ------------------------------------------------------------------ arena

        static GameObject Prop(string file, Transform parent, Vector3 pos, float yaw, float scale = 1f, bool onFloor = true)
        {
            var src = Load<GameObject>($"{P.Env}/{file}.fbx");
            if (src == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(src, parent);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * scale;
            if (onFloor)
            {
                var b = Bounds(go);
                go.transform.position += Vector3.up * (pos.y - b.min.y);
            }
            foreach (var mr in go.GetComponentsInChildren<MeshRenderer>()) mr.shadowCastingMode = ShadowCastingMode.On;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            return go;
        }

        public static Bounds Bounds(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        static BoxCollider Box(string name, Transform parent, Vector3 center, Vector3 size, int layer)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            go.layer = layer;
            var c = go.AddComponent<BoxCollider>();
            c.size = size;
            return c;
        }

        static void Solid(GameObject go, int layer, float radiusScale = 0.5f)
        {
            if (go == null) return;
            var b = Bounds(go);
            var col = go.AddComponent<CapsuleCollider>();
            col.center = go.transform.InverseTransformPoint(b.center);
            col.radius = Mathf.Max(b.extents.x, b.extents.z) / Mathf.Max(0.01f, go.transform.lossyScale.x) * (radiusScale * 2f);
            col.height = b.size.y / Mathf.Max(0.01f, go.transform.lossyScale.y);
            SetLayerRecursive(go, layer);
        }

        /// <summary>
        /// 24x24 m dungeon arena. Tall walls only on the FAR sides (north/east): the camera looks
        /// from the south-west, so tall walls there would hide the player. Near sides get low props
        /// and invisible colliders instead — a classic trick for isometric games.
        /// </summary>
        public static GameObject BuildArena(bool gameplay)
        {
            var root = new GameObject("Arena");
            int ground = Layer("Ground"), obstacle = Layer("Obstacle");
            float h = ArenaHalf;
            var rnd = new System.Random(7);

            // floor: 4x4 large tiles inside, a ring of tiles outside so the edges don't look empty
            var floor = new GameObject("Floor").transform;
            floor.SetParent(root.transform, false);
            for (int i = -2; i < 6; i++)
            for (int j = -2; j < 6; j++)
            {
                bool inside = i >= 0 && i < 4 && j >= 0 && j < 4;
                if (!inside && !gameplay && (i < -1 || i > 4 || j < -1 || j > 4)) continue;
                string tile = inside ? ((i + j) % 2 == 0 ? "tileBrickA_large" : "tileBrickB_large")
                                     : (rnd.Next(3) == 0 ? "tileBrickB_largeCrackedA" : "tileBrickB_large");
                var t = Prop(tile, floor, new Vector3(-9f + 6f * i, 0f, -9f + 6f * j), 90f * rnd.Next(4), 1f, false);
                if (t == null) continue;
                var b = Bounds(t);
                t.transform.position += Vector3.up * (inside ? -b.max.y : -b.max.y - 0.35f); // outside ring sits lower
                SetLayerRecursive(t, ground);
            }
            Box("FloorCollider", root.transform, new Vector3(0f, -0.5f, 0f), new Vector3(2f * h + 8f, 1f, 2f * h + 8f), ground);

            var walls = new GameObject("Walls").transform;
            walls.SetParent(root.transform, false);
            // north wall (far side) and east wall (far side)
            for (int k = 0; k < 6; k++)
            {
                float x = -h + 2f + 4f * k;
                Prop(k == 2 ? "wall_window" : "wall", walls, new Vector3(x, 0f, h + 0.75f), 0f);
                Prop(k == 3 ? "wall_window" : "wall", walls, new Vector3(h + 0.75f, 0f, x), 90f);
            }
            Prop("pillar", walls, new Vector3(h + 0.8f, 0f, h + 0.8f), 0f);
            Prop("pillar", walls, new Vector3(-h - 0.8f, 0f, h + 0.8f), 0f);
            Prop("pillar", walls, new Vector3(h + 0.8f, 0f, -h - 0.8f), 0f);
            Prop("pillar_broken", walls, new Vector3(-h - 0.8f, 0f, -h - 0.8f), 0f);
            Box("WallN", walls, new Vector3(0f, 2f, h + 0.75f), new Vector3(2f * h + 4f, 4f, 1.5f), obstacle);
            Box("WallE", walls, new Vector3(h + 0.75f, 2f, 0f), new Vector3(1.5f, 4f, 2f * h + 4f), obstacle);
            // near sides: invisible walls + low props
            Box("WallS_Invisible", walls, new Vector3(0f, 1.5f, -h - 0.75f), new Vector3(2f * h + 4f, 3f, 1.5f), obstacle);
            Box("WallW_Invisible", walls, new Vector3(-h - 0.75f, 1.5f, 0f), new Vector3(1.5f, 3f, 2f * h + 4f), obstacle);
            string[] low = { "barrel", "crate", "barrel", "crateDark", "barrelDark", "crate" };
            for (int k = 0; k < 8; k++)
            {
                float t = -h + 1.5f + k * 3f;
                Prop(low[k % low.Length], walls, new Vector3(t + (float)rnd.NextDouble() * 0.6f, 0f, -h - 0.9f), rnd.Next(360));
                Prop(low[(k + 2) % low.Length], walls, new Vector3(-h - 0.9f, 0f, t + (float)rnd.NextDouble() * 0.6f), rnd.Next(360));
            }

            // torches with warm point lights on the far walls
            var torches = new GameObject("Torches").transform;
            torches.SetParent(root.transform, false);
            Vector3[] torchPos = { new Vector3(-6f, 2.4f, h - 0.1f), new Vector3(6f, 2.4f, h - 0.1f), new Vector3(h - 0.1f, 2.4f, -6f), new Vector3(h - 0.1f, 2.4f, 6f) };
            float[] torchYaw = { 180f, 180f, 270f, 270f };
            for (int k = 0; k < torchPos.Length; k++)
            {
                Prop("torchWall", torches, torchPos[k], torchYaw[k], 1f, false);
                var lg = new GameObject("TorchLight");
                lg.transform.SetParent(torches, false);
                lg.transform.position = torchPos[k] + Quaternion.Euler(0f, torchYaw[k], 0f) * Vector3.forward * 0.8f + Vector3.up * 0.6f;
                var pl = lg.AddComponent<Light>();
                pl.type = LightType.Point;
                pl.color = new Color(1f, 0.6f, 0.25f);
                pl.range = 9f;
                pl.intensity = 2.2f;
                pl.shadows = LightShadows.None;
                if (!lg.TryGetComponent<UniversalAdditionalLightData>(out _)) lg.AddComponent<UniversalAdditionalLightData>();
                lg.AddComponent<TorchFlicker>();
            }

            // decoration against the far walls (outside the play area)
            var deco = new GameObject("Decoration").transform;
            deco.SetParent(root.transform, false);
            Prop("banner", deco, new Vector3(-2f, 0f, h - 0.05f), 180f);
            Prop("banner", deco, new Vector3(h - 0.05f, 0f, 2f), 270f);
            Prop("chest_rare", deco, new Vector3(h - 1.6f, 0f, h - 1.6f), 225f);
            Prop("weaponRack", deco, new Vector3(-9f, 0f, h - 0.6f), 180f);
            Prop("bookcaseFilled", deco, new Vector3(h - 0.6f, 0f, -9.5f), 270f);

            // obstacles inside the arena (low, so they never hide the knight)
            var obs = new GameObject("Obstacles").transform;
            obs.SetParent(root.transform, false);
            Vector3[] spots = { new Vector3(-6f, 0f, 5f), new Vector3(6f, 0f, -5f), new Vector3(-5.5f, 0f, -6f), new Vector3(5.5f, 0f, 6f) };
            for (int k = 0; k < spots.Length; k++)
            {
                var a = Prop(k % 2 == 0 ? "barrel" : "crate", obs, spots[k], rnd.Next(360));
                Solid(a, obstacle);
                var b2 = Prop(k % 2 == 0 ? "crate" : "barrelDark", obs, spots[k] + new Vector3(1.1f, 0f, 0.4f), rnd.Next(360));
                Solid(b2, obstacle);
            }
            var p1 = Prop("pillar_broken", obs, new Vector3(0f, 0f, 7.5f), 0f);
            Solid(p1, obstacle, 0.45f);
            var p2 = Prop("pillar_broken", obs, new Vector3(7.5f, 0f, 0f), 90f);
            Solid(p2, obstacle, 0.45f);

            return root;
        }

        static void BakeNavMesh(GameObject arena, string sceneName)
        {
            var surface = arena.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = (1 << Layer("Ground")) | (1 << Layer("Obstacle"));
            surface.BuildNavMesh();
            string path = $"{P.Gen}/NavMesh-{sceneName}.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(surface.navMeshData, path);
            EditorUtility.SetDirty(surface);
        }

        // ================================================================== HUD (Game scene)

        static Sprite UISprite(string file) => UIFactory.LoadSprite($"{P.UI}/{file}");

        static void BuildHUD()
        {
            var canvas = UIFactory.Canvas("HUD", 10);
            var hud = canvas.gameObject.AddComponent<HUDController>();
            var root = canvas.transform;

            // ---- controls (outside the safe area so the joystick zone can be big)
            var controls = UIFactory.Rect("Controls", root);
            UIFactory.Stretch(controls);
            hud.controlsRoot = controls.gameObject;

            var zone = UIFactory.Image("JoystickZone", controls, null, new Color(1f, 1f, 1f, 0f), true);
            zone.rectTransform.anchorMin = new Vector2(0f, 0f);
            zone.rectTransform.anchorMax = new Vector2(0.5f, 0.78f);
            zone.rectTransform.offsetMin = zone.rectTransform.offsetMax = Vector2.zero;
            var joy = zone.gameObject.AddComponent<VirtualJoystick>();
            var group = zone.gameObject.AddComponent<CanvasGroup>();
            var pad = UIFactory.Image("Pad", zone.transform, UISprite("joystick_pad.png"), new Color(1f, 1f, 1f, 0.9f));
            UIFactory.Place(pad.rectTransform, Vector2.zero, new Vector2(300f, 280f), new Vector2(300f, 300f), new Vector2(0.5f, 0.5f));
            var knob = UIFactory.Image("Knob", pad.transform, UISprite("joystick_knob.png"), Color.white);
            UIFactory.Place(knob.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(140f, 140f));
            joy.background = pad.rectTransform;
            joy.handle = knob.rectTransform;
            joy.radius = 115f;
            joy.visualGroup = group;
            var hint = UIFactory.Text("Hint", zone.transform, "MOVE", 34f, new Color(1f, 1f, 1f, 0.5f));
            UIFactory.Place(hint.rectTransform, Vector2.zero, new Vector2(300f, 90f), new Vector2(300f, 60f), new Vector2(0.5f, 0.5f));

            var dashImg = UIFactory.Image("DashButton", controls, UISprite("button_circle.png"), new Color(0.55f, 0.85f, 1f, 0.95f), true);
            UIFactory.Place(dashImg.rectTransform, new Vector2(1f, 0f), new Vector2(-250f, 250f), new Vector2(250f, 250f), new Vector2(0.5f, 0.5f));
            var fill = UIFactory.Image("Cooldown", dashImg.transform, UISprite("ui_disc.png"), new Color(0.05f, 0.05f, 0.1f, 0.55f));
            UIFactory.Stretch(fill.rectTransform, 18f);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Radial360;
            fill.fillOrigin = (int)Image.Origin360.Top;
            fill.fillClockwise = false;
            fill.preserveAspect = true;
            fill.fillAmount = 0f;
            var dashIcon = UIFactory.Image("Icon", dashImg.transform, UISprite("icon_sword.png"), new Color(0.1f, 0.15f, 0.3f));
            UIFactory.Place(dashIcon.rectTransform, new Vector2(0.5f, 0.58f), Vector2.zero, new Vector2(100f, 100f));
            var dashLabel = UIFactory.Text("Label", dashImg.transform, "DASH", 40f, new Color(0.1f, 0.15f, 0.3f));
            UIFactory.Place(dashLabel.rectTransform, new Vector2(0.5f, 0.24f), Vector2.zero, new Vector2(200f, 50f));
            var db = dashImg.gameObject.AddComponent<DashButton>();
            db.cooldownFill = fill;
            db.icon = dashIcon;
            db.punchTarget = dashImg.rectTransform;

            // ---- safe-area HUD
            var safe = UIFactory.Rect("SafeArea", root);
            UIFactory.Stretch(safe);
            safe.gameObject.AddComponent<SafeAreaFitter>();

            var heartsRow = UIFactory.Rect("Hearts", safe);
            UIFactory.Place(heartsRow, new Vector2(0f, 1f), new Vector2(40f, -30f), new Vector2(330f, 100f));
            var hl = heartsRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 12f;
            hl.childControlWidth = hl.childControlHeight = false;
            hl.childForceExpandWidth = hl.childForceExpandHeight = false;
            var hearts = new List<Image>();
            for (int i = 0; i < 3; i++)
            {
                var hImg = UIFactory.Image("Heart" + i, heartsRow, UISprite("ui_heart.png"), new Color(1f, 0.3f, 0.38f));
                hImg.rectTransform.sizeDelta = new Vector2(92f, 92f);
                hearts.Add(hImg);
            }
            hud.hearts = hearts.ToArray();
            hud.heartFull = new Color(1f, 0.3f, 0.38f);
            hud.heartEmpty = new Color(0.25f, 0.2f, 0.25f, 0.6f);

            var timerBg = UIFactory.Image("TimerBg", safe, UIFactory.Rounded, new Color(0f, 0f, 0f, 0.35f), false, true);
            UIFactory.Place(timerBg.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(240f, 110f));
            hud.timerText = UIFactory.Text("Timer", timerBg.transform, "1:30", 84f, Color.white, TextAlignmentOptions.Center, true);
            UIFactory.Stretch(hud.timerText.rectTransform);

            hud.scoreText = UIFactory.Text("Score", safe, "0", 92f, new Color(1f, 0.88f, 0.4f), TextAlignmentOptions.Right, true);
            UIFactory.Place(hud.scoreText.rectTransform, new Vector2(1f, 1f), new Vector2(-170f, -20f), new Vector2(400f, 110f));
            var gemIcon = UIFactory.Image("ScoreIcon", safe, UISprite("icon_star.png"), new Color(1f, 0.88f, 0.4f));
            UIFactory.Place(gemIcon.rectTransform, new Vector2(1f, 1f), new Vector2(-590f, -40f), new Vector2(70f, 70f));
            gemIcon.gameObject.SetActive(false);
            hud.comboText = UIFactory.Text("Combo", safe, "COMBO x2", 52f, new Color(0.5f, 0.9f, 1f), TextAlignmentOptions.Right, true);
            UIFactory.Place(hud.comboText.rectTransform, new Vector2(1f, 1f), new Vector2(-170f, -130f), new Vector2(500f, 70f));

            hud.pauseButton = UIFactory.Button("PauseButton", safe, UISprite("button_square.png"), new Color(1f, 1f, 1f, 0.9f), null, 0f,
                new Vector2(1f, 1f), new Vector2(-30f, -30f), new Vector2(110f, 110f), UISprite("icon_pause.png"));
            hud.pauseButton.transform.Find("Icon").GetComponent<Image>().color = new Color(0.15f, 0.15f, 0.25f);
            // camera view switch: 2.5D <-> 3D
            var view = UIFactory.Button("ViewButton", safe, UISprite("button_blue.png"), Color.white, "3D", 40f,
                new Vector2(1f, 1f), new Vector2(-155f, -30f), new Vector2(110f, 110f));
            view.gameObject.AddComponent<ViewToggleButton>();

            hud.countdownText = UIFactory.Text("Countdown", safe, "3", 260f, Color.white, TextAlignmentOptions.Center, true);
            UIFactory.Place(hud.countdownText.rectTransform, new Vector2(0.5f, 0.55f), Vector2.zero, new Vector2(800f, 320f));
            hud.announceText = UIFactory.Text("Announce", safe, "Halfway!", 64f, new Color(1f, 0.85f, 0.35f), TextAlignmentOptions.Center, true);
            UIFactory.Place(hud.announceText.rectTransform, new Vector2(0.5f, 0.78f), Vector2.zero, new Vector2(1400f, 100f));

            // ---- pause panel
            var pause = UIFactory.Dim(root, "PausePanel");
            var pp = UIFactory.Panel(pause.transform, "Panel", new Vector2(760f, 720f), new Color(0.13f, 0.11f, 0.2f, 0.97f));
            var pt = UIFactory.Text("Title", pp.transform, "PAUSED", 110f, Color.white, TextAlignmentOptions.Center, true);
            UIFactory.Place(pt.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(700f, 140f));
            var yellow = UISprite("button_yellow.png");
            var blue = UISprite("button_blue.png");
            var grey = UISprite("button_grey.png");
            hud.resumeButton = UIFactory.Button("Resume", pp.transform, yellow, Color.white, "RESUME", 64f, new Vector2(0.5f, 1f), new Vector2(0f, -250f), new Vector2(520f, 120f));
            hud.pauseRestartButton = UIFactory.Button("Restart", pp.transform, blue, Color.white, "RESTART", 56f, new Vector2(0.5f, 1f), new Vector2(0f, -390f), new Vector2(520f, 110f));
            hud.soundButton = UIFactory.Button("Sound", pp.transform, grey, Color.white, "SOUND: ON", 48f, new Vector2(0.5f, 1f), new Vector2(0f, -520f), new Vector2(520f, 100f));
            hud.soundButtonLabel = hud.soundButton.GetComponentInChildren<TMP_Text>();
            hud.pauseMenuButton = UIFactory.Button("Menu", pp.transform, grey, Color.white, "CAMPUS", 48f, new Vector2(0.5f, 1f), new Vector2(0f, -640f), new Vector2(520f, 100f));
            hud.pausePanel = pause;

            // ---- results panel
            var res = UIFactory.Dim(root, "ResultsPanel", 0.7f);
            var rp = UIFactory.Panel(res.transform, "Panel", new Vector2(980f, 930f), new Color(0.13f, 0.11f, 0.2f, 0.97f));
            hud.resultsTitle = UIFactory.Text("Title", rp.transform, "YOU SURVIVED!", 104f, new Color(1f, 0.85f, 0.3f), TextAlignmentOptions.Center, true);
            UIFactory.Place(hud.resultsTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(940f, 130f));
            var starRow = UIFactory.Rect("Stars", rp.transform);
            UIFactory.Place(starRow, new Vector2(0.5f, 1f), new Vector2(0f, -185f), new Vector2(560f, 170f));
            var stars = new List<Image>();
            for (int i = 0; i < 3; i++)
            {
                var s = UIFactory.Image("Star" + i, starRow, UISprite("star.png"), new Color(0.2f, 0.18f, 0.27f, 1f));
                float size = i == 1 ? 170f : 135f;
                UIFactory.Place(s.rectTransform, new Vector2(0.5f, 0.5f), new Vector2((i - 1) * 185f, i == 1 ? 12f : -10f), new Vector2(size, size));
                stars.Add(s);
            }
            hud.stars = stars.ToArray();
            var scoreLabel = UIFactory.Text("ScoreLabel", rp.transform, "SCORE", 44f, new Color(1f, 1f, 1f, 0.6f));
            UIFactory.Place(scoreLabel.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -375f), new Vector2(600f, 60f));
            hud.resultsScore = UIFactory.Text("Score", rp.transform, "0", 150f, new Color(1f, 0.88f, 0.4f), TextAlignmentOptions.Center, true);
            UIFactory.Place(hud.resultsScore.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -420f), new Vector2(700f, 170f));
            hud.resultsBest = UIFactory.Text("Best", rp.transform, "BEST 0", 46f, Color.white);
            UIFactory.Place(hud.resultsBest.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -585f), new Vector2(700f, 60f));
            var badge = UIFactory.Image("NewBest", rp.transform, UIFactory.Rounded, new Color(1f, 0.3f, 0.4f), false, true);
            UIFactory.Place(badge.rectTransform, new Vector2(0.5f, 1f), new Vector2(330f, -440f), new Vector2(230f, 70f));
            badge.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -12f);
            var bt = UIFactory.Text("Text", badge.transform, "NEW BEST!", 40f, Color.white);
            UIFactory.Stretch(bt.rectTransform);
            hud.newBestBadge = badge.gameObject;
            hud.resultsStats = UIFactory.Text("Stats", rp.transform, "Gems 0 • Skeletons smashed 0", 38f, new Color(1f, 1f, 1f, 0.75f));
            UIFactory.Place(hud.resultsStats.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -628f), new Vector2(900f, 56f));
            hud.resultsReward = UIFactory.Text("Reward", rp.transform, "+0 DIAMONDS", 56f, new Color(0.5f, 0.9f, 1f), TextAlignmentOptions.Center, true);
            UIFactory.Place(hud.resultsReward.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -690f), new Vector2(900f, 70f));
            hud.retryButton = UIFactory.Button("Retry", rp.transform, yellow, Color.white, "PLAY AGAIN", 58f, new Vector2(0.5f, 0f), new Vector2(-215f, 36f), new Vector2(400f, 120f));
            hud.menuButton = UIFactory.Button("Menu", rp.transform, grey, Color.white, "CAMPUS", 52f, new Vector2(0.5f, 0f), new Vector2(215f, 36f), new Vector2(360f, 120f));
            hud.resultsPanel = res;

            // runtime shows these when needed; keep the scene tidy in the editor
            pause.SetActive(false);
            res.SetActive(false);
            hud.countdownText.gameObject.SetActive(false);
            hud.announceText.gameObject.SetActive(false);
            hud.comboText.gameObject.SetActive(false);
        }

        // ================================================================== MENU UI

        static void BuildMenuUI()
        {
            var canvas = UIFactory.Canvas("MenuUI", 10);
            var menu = canvas.gameObject.AddComponent<MainMenuController>();
            var safe = UIFactory.Rect("SafeArea", canvas.transform);
            UIFactory.Stretch(safe);
            safe.gameObject.AddComponent<SafeAreaFitter>();

            // left side gradient so text stays readable over the 3D scene
            var shade = UIFactory.Image("Shade", canvas.transform, UISprite("ui_gradient.png"), new Color(0.05f, 0.03f, 0.1f, 0.85f));
            shade.preserveAspect = false;
            shade.rectTransform.anchorMin = new Vector2(0f, 0f);
            shade.rectTransform.anchorMax = new Vector2(0.62f, 1f);
            shade.rectTransform.offsetMin = shade.rectTransform.offsetMax = Vector2.zero;
            shade.transform.SetAsFirstSibling();

            var title = UIFactory.Text("Title", safe, "TINY FAST", 190f, new Color(1f, 0.86f, 0.35f), TextAlignmentOptions.Left, true);
            UIFactory.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(90f, -70f), new Vector2(1100f, 220f));
            title.characterSpacing = 4f;
            var sub = UIFactory.Text("Subtitle", safe, "TINY WORLD: grow your FAST kingdom", 50f, new Color(1f, 1f, 1f, 0.85f), TextAlignmentOptions.Left, true);
            UIFactory.Place(sub.rectTransform, new Vector2(0f, 1f), new Vector2(98f, -285f), new Vector2(1100f, 70f));

            var yellow = UISprite("button_yellow.png");
            var blue = UISprite("button_blue.png");
            var grey = UISprite("button_grey.png");
            menu.playButton = UIFactory.Button("Play", safe, yellow, Color.white, "PLAY", 88f, new Vector2(0f, 0.5f), new Vector2(98f, -20f), new Vector2(560f, 160f), UISprite("icon_play.png"));
            menu.playButton.GetComponent<RectTransform>().pivot = new Vector2(0f, 0.5f);
            menu.howToButton = UIFactory.Button("HowTo", safe, blue, Color.white, "HOW TO", 46f, new Vector2(0f, 0.5f), new Vector2(98f, -200f), new Vector2(270f, 115f));
            menu.howToButton.GetComponent<RectTransform>().pivot = new Vector2(0f, 0.5f);
            menu.scoresButton = UIFactory.Button("Scores", safe, blue, Color.white, "SCORES", 46f, new Vector2(0f, 0.5f), new Vector2(388f, -200f), new Vector2(270f, 115f));
            menu.scoresButton.GetComponent<RectTransform>().pivot = new Vector2(0f, 0.5f);
            menu.soundButton = UIFactory.Button("Sound", safe, grey, Color.white, "SOUND: ON", 46f, new Vector2(0f, 0.5f), new Vector2(98f, -335f), new Vector2(270f, 100f));
            menu.soundButton.GetComponent<RectTransform>().pivot = new Vector2(0f, 0.5f);
            menu.soundLabel = menu.soundButton.GetComponentInChildren<TMP_Text>();
            menu.soundLabel.fontSize = 36f;
            menu.quitButton = UIFactory.Button("Quit", safe, grey, Color.white, "QUIT", 46f, new Vector2(0f, 0.5f), new Vector2(388f, -335f), new Vector2(270f, 100f));
            menu.quitButton.GetComponent<RectTransform>().pivot = new Vector2(0f, 0.5f);

            menu.bestScoreText = UIFactory.Text("Best", safe, "BEST SCORE 0", 44f, new Color(1f, 0.88f, 0.4f), TextAlignmentOptions.Left, true);
            UIFactory.Place(menu.bestScoreText.rectTransform, new Vector2(0f, 0f), new Vector2(98f, 60f), new Vector2(1500f, 60f));
            var credit = UIFactory.Text("Credits", safe, "FAST Karachi campus: FASTverse (own model) • Assets: KayKit, Kenney, Pixel-Boy (CC0) • Font: Lilita One (OFL)", 26f, new Color(1f, 1f, 1f, 0.45f), TextAlignmentOptions.Right);
            UIFactory.Place(credit.rectTransform, new Vector2(1f, 0f), new Vector2(-40f, 24f), new Vector2(1300f, 40f));

            // how-to-play panel
            var how = UIFactory.Dim(canvas.transform, "HowToPanel", 0.75f);
            var hp = UIFactory.Panel(how.transform, "Panel", new Vector2(1250f, 800f), new Color(0.13f, 0.11f, 0.2f, 0.97f));
            var ht = UIFactory.Text("Title", hp.transform, "HOW TO PLAY", 96f, new Color(1f, 0.86f, 0.35f), TextAlignmentOptions.Center, true);
            UIFactory.Place(ht.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(1100f, 120f));
            string body =
                "<color=#8fe3ff>LEFT THUMB</color>  drag to walk around your tiny FAST campus\n" +
                "Walk past <color=#ffd34d>GOLD MINES</color>, <color=#ff7ad9>ELIXIR PUMPS</color> and the <color=#b98cff>DARK DRILL</color>\n" +
                "Stand next to <color=#ffd34d>CS, EE, MULTIPURPOSE, AI</color> to UPGRADE them\n" +
                "<color=#ff6b7a>ARENA</color> (Futsal ground): DASH into skeletons for 90 s\n" +
                "Win fights for <color=#7fe3ff>DIAMONDS</color>, forge weapons at the <color=#7fe3ff>ARMORY</color>\n" +
                "Your mines keep filling even when the game is closed!";
            var hb = UIFactory.Text("Body", hp.transform, body, 40f, Color.white, TextAlignmentOptions.Left);
            hb.textWrappingMode = TextWrappingModes.Normal;
            hb.lineSpacing = 18f;
            UIFactory.Place(hb.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -190f), new Vector2(1100f, 450f));
            menu.howToCloseButton = UIFactory.Button("Close", hp.transform, yellow, Color.white, "GOT IT!", 60f, new Vector2(0.5f, 0f), new Vector2(0f, 50f), new Vector2(440f, 120f));
            menu.howToPanel = how;
            how.SetActive(false);

            // top-5 scores panel
            var sc = UIFactory.Dim(canvas.transform, "ScoresPanel", 0.75f);
            var sp = UIFactory.Panel(sc.transform, "Panel", new Vector2(760f, 800f), new Color(0.13f, 0.11f, 0.2f, 0.97f));
            var st = UIFactory.Text("Title", sp.transform, "TOP SCORES", 96f, new Color(1f, 0.86f, 0.35f), TextAlignmentOptions.Center, true);
            UIFactory.Place(st.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(700f, 120f));
            menu.scoresList = UIFactory.Text("List", sp.transform, "1.  0", 64f, Color.white, TextAlignmentOptions.Top, true);
            menu.scoresList.textWrappingMode = TextWrappingModes.Normal;
            menu.scoresList.lineSpacing = 12f;
            UIFactory.Place(menu.scoresList.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -190f), new Vector2(600f, 430f));
            menu.scoresCloseButton = UIFactory.Button("Back", sp.transform, yellow, Color.white, "BACK", 60f, new Vector2(0.5f, 0f), new Vector2(0f, 50f), new Vector2(380f, 120f));
            menu.scoresPanel = sc;
            sc.SetActive(false);
        }
    }
}
