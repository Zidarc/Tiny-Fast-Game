using System.Collections.Generic;
using System.IO;
using System.Linq;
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
using UnityEngine.UI;
using static BoneDash.EditorTools.BoneDashContent;

namespace BoneDash.EditorTools
{
    /// <summary>
    /// Builds the "Tiny World" campus scene: the real FAST Karachi campus (FASTverse model) shrunk into a
    /// floating miniature island, with gold / elixir / dark-elixir miners, upgradable FAST buildings,
    /// the Armory (Sports Room), the Arena gate (Futsal ground) and the campus HUD.
    /// </summary>
    public static partial class BoneDashCampus
    {
        public const string ScenePath = P.Scenes + "/Campus.unity";
        const string LayoutFbx = P.Art + "/Campus/FAST_Campus_Layout.fbx";
        const string Props = P.Art + "/CampusProps";

        /// <summary>1 m of the real campus = 25 cm in the tiny world.</summary>
        public const float S = 0.25f;
        public const float KnightScale = 0.7f;
        public const float CameraYaw = 225f; // looks at the campus the way the FASTverse preview does (EE left, Futsal right)

        /// <summary>Centre of the Site model in campus metres (Unity axes). It is moved to the world origin.</summary>
        static readonly Vector2 SiteCentre = new Vector2(6f, -7.25f);
        // walkable area inside the campus boundary wall (campus metres); the main road outside is off limits
        const float MinX = -157f, MaxX = 169f, MinZ = -60f, MaxZ = 72f;

        static readonly Color Sky = new Color(0.56f, 0.78f, 0.98f);
        public static Color SkyColor => Sky;

        /// <summary>Campus metres (Unity axes of the imported FBX) to world position.</summary>
        static Vector3 W(float x, float z, float y = 0f) => new Vector3((x - SiteCentre.x) * S, y, (z - SiteCentre.y) * S);

        static Vector3 Rot(float yaw, Vector3 v) => Quaternion.Euler(0f, yaw, 0f) * v;

        static Sprite UI(string file) => UIFactory.LoadSprite($"{P.UI}/{file}");

        class Mats
        {
            public Material elixir, elixirGlow, elixirBarrel, dark, darkGlow, dirt, rock, cloud, spark;
            public Material grass, grassLight, grassDark, stone, dirtPath, plaza, foliage, foliageLight;
        }

        // ================================================================== scene

        public static void BuildCampusScene(BoneDashPrefabs.Refs r)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>($"{P.Gen}/PostFX.asset");
            BuildDaylight(profile);
            var m = BuildMaterials();
            // ---------------- the Tiny FAST Kingdom (designed base; every building faces the camera)
            var k = BuildKingdom(r, m, true);
            var world = k.world;
            var buildings = k.buildings;
            var miners = k.miners.ToArray();

            // ---------------- player
            var player = (GameObject)PrefabUtility.InstantiatePrefab(r.player);
            player.transform.position = k.W(k.spawnLocal.x, k.spawnLocal.z, 0.05f);
            player.transform.rotation = Quaternion.Euler(0f, VillageYaw, 0f); // facing the camera
            player.transform.localScale = Vector3.one * KnightScale;
            var arenaSpawn = new GameObject("ArenaSpawn").transform;
            arenaSpawn.SetParent(world, false);
            arenaSpawn.position = k.W(k.arenaSpawnLocal.x, k.arenaSpawnLocal.z, 0.05f);
            arenaSpawn.rotation = Quaternion.Euler(0f, VillageYaw, 0f);

            // ---------------- camera (same 2.5D isometric rig as the arena, further away)
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Sky;
            cam.fieldOfView = 36f;
            cam.nearClipPlane = 1f;
            cam.farClipPlane = 300f;
            camGo.AddComponent<AudioListener>();
            var camData = cam.GetUniversalAdditionalCameraData();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            var follow = camGo.AddComponent<IsoCameraFollow>();
            follow.target = player.transform;
            follow.pitch = 50f;
            follow.yaw = CameraYaw;
            follow.distance = 30f;
            follow.lookOffset = new Vector3(0f, 0.6f, 0f);
            follow.clampCenter = Vector2.zero;
            follow.clampHalfSize = new Vector2(IslandR - 12f, IslandR - 12f);
            camGo.transform.rotation = Quaternion.Euler(follow.pitch, follow.yaw, 0f);
            camGo.transform.position = player.transform.position + follow.lookOffset + camGo.transform.rotation * (Vector3.back * follow.distance);

            // ---------------- managers + UI
            var objective = PlaceModel($"{P.Pickups}/star_yellow.fbx", world, new Vector3(0f, 6f, 0f), 0f, 1.4f, "ObjectiveMarker");
            ApplyMaterial(objective, r.pickupMat);
            foreach (var mr in objective.GetComponentsInChildren<MeshRenderer>()) mr.shadowCastingMode = ShadowCastingMode.Off;

            var hud = BuildHUD();
            var cmGo = new GameObject("CampusManager");
            var cm = cmGo.AddComponent<CampusManager>();
            cm.buildings = buildings.ToArray();
            cm.miners = miners;
            cm.hud = hud;
            cm.popupPrefab = r.popup.GetComponent<FloatingText>();
            cm.arenaSpawn = arenaSpawn;
            cm.playDistance = 30f;
            cm.overviewDistance = 84f;
            cm.objectiveMarker = objective.transform;
            cm.upgradeFx = r.fxStar;
            cm.upgradeDustFx = r.fxDust;
            string fx = $"{P.Prefabs}/FX";
            cm.collectFxGold = SavePrefab(BurstFX("FX_CollectGold", m.spark, new Color(1f, 0.85f, 0.25f), new Color(1f, 1f, 0.6f), 26, new Vector2(3f, 7f), new Vector2(0.25f, 0.55f), new Vector2(0.4f, 0.8f), 0.6f, 0.6f, true), $"{fx}/FX_CollectGold.prefab");
            cm.collectFxElixir = SavePrefab(BurstFX("FX_CollectElixir", m.spark, new Color(1f, 0.4f, 0.85f), new Color(1f, 0.8f, 1f), 26, new Vector2(3f, 7f), new Vector2(0.25f, 0.55f), new Vector2(0.4f, 0.8f), 0.6f, 0.6f, true), $"{fx}/FX_CollectElixir.prefab");
            cm.collectFxDark = SavePrefab(BurstFX("FX_CollectDark", m.spark, new Color(0.6f, 0.35f, 1f), new Color(0.85f, 0.7f, 1f), 26, new Vector2(3f, 7f), new Vector2(0.25f, 0.55f), new Vector2(0.4f, 0.8f), 0.6f, 0.6f, true), $"{fx}/FX_CollectDark.prefab");

            PrefabUtility.InstantiatePrefab(r.audioManager);
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();

            BakeNavMesh(world.gameObject);
            EnsureFolder(P.Scenes);
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log("[BoneDash] Campus scene built: " + ScenePath);
        }

        /// <summary>The FASTverse campus at tiny-world scale, centred on the origin.</summary>
        static GameObject InstantiateCampus(Transform parent, bool keepUpgradablesDynamic)
        {
            var campus = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(LayoutFbx), parent);
            PrefabUtility.UnpackPrefabInstance(campus, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            campus.name = "FAST_Karachi_Campus";
            campus.transform.localScale = Vector3.one * S;
            campus.transform.position = new Vector3(-SiteCentre.x * S, 0f, -SiteCentre.y * S);
            foreach (var mr in campus.GetComponentsInChildren<MeshRenderer>())
            {
                mr.shadowCastingMode = ShadowCastingMode.On;
                mr.receiveShadows = true;
            }
            // parts that never move are static-batched (upgradable buildings grow in the game, so they stay dynamic)
            var dynamicParts = keepUpgradablesDynamic ? new[] { "CS", "EE", "Multipurpose", "AI" } : new string[0];
            foreach (Transform t in campus.transform)
                if (!dynamicParts.Contains(t.name))
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
            return campus;
        }

        /// <summary>
        /// Main-menu backdrop: daylight, the tiny floating campus with its miners and a sea of clouds.
        /// The menu camera orbits it slowly, so the Tiny World theme is the first thing players see.
        /// </summary>
        public static void BuildMenuBackdrop(BoneDashPrefabs.Refs r)
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>($"{P.Gen}/PostFX.asset");
            BuildDaylight(profile);
            var m = BuildMaterials();
            var k = BuildKingdom(r, m, false);
            // the knight waves from the town plaza
            var holder = new GameObject("MenuKnight");
            holder.transform.position = k.W(0f, 7.5f);
            holder.transform.rotation = Quaternion.Euler(0f, VillageYaw, 0f);
            var knight = Model($"{P.Chars}/Knight/Knight.fbx", holder.transform, r.knightMat, r.knightMenuCtrl);
            knight.transform.localScale = Vector3.one * KnightScale * 1.4f;
            Attach($"{P.Chars}/Knight/Props/sword_1handed.fbx", FindDeep(knight.transform, "handslot.r"), r.knightMat, Vector3.zero, Vector3.zero);
            knight.GetComponent<Animator>().cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }

        // ================================================================== materials, light, island

        static Mats cachedMats;

        static Mats BuildMaterials()
        {
            // built once per editor session, so the menu and the campus share the same material assets
            if (cachedMats != null && cachedMats.grass != null && cachedMats.cloud != null) return cachedMats;
            cachedMats = CreateMaterials();
            return cachedMats;
        }

        static Mats CreateMaterials()
        {
            var resTex = Load<Texture2D>($"{Props}/Resources/resource_bits_texture.png");
            return new Mats
            {
                elixir = LitMaterial("M_ElixirPink", null, new Color(1f, 0.36f, 0.8f), 0.75f, new Color(0.3f, 0.03f, 0.22f)),
                elixirGlow = LitMaterial("M_ElixirGlow", null, new Color(1f, 0.45f, 0.9f), 0.8f, new Color(0.85f, 0.18f, 0.65f)),
                elixirBarrel = LitMaterial("M_ElixirBarrel", resTex, new Color(1f, 0.55f, 0.88f), 0.35f),
                dark = LitMaterial("M_DarkPurple", null, new Color(0.34f, 0.2f, 0.55f), 0.6f, new Color(0.08f, 0.02f, 0.16f)),
                darkGlow = LitMaterial("M_DarkGlow", null, new Color(0.62f, 0.38f, 1f), 0.8f, new Color(0.5f, 0.22f, 0.95f)),
                dirt = LitMaterial("M_IslandDirt", null, new Color(0.5f, 0.35f, 0.23f), 0.05f),
                rock = LitMaterial("M_IslandRock", null, new Color(0.42f, 0.37f, 0.34f), 0.08f),
                cloud = LitMaterial("M_Cloud", null, new Color(0.97f, 0.98f, 1f), 0f, new Color(0.22f, 0.24f, 0.28f)),
                spark = Load<Material>($"{P.Gen}/Materials/M_FX_SparkAdd.mat"),
                grass = LitMaterial("M_Grass", null, new Color(0.42f, 0.7f, 0.3f), 0.05f),
                grassLight = LitMaterial("M_GrassLight", null, new Color(0.52f, 0.78f, 0.34f), 0.05f),
                grassDark = LitMaterial("M_GrassDark", null, new Color(0.33f, 0.6f, 0.26f), 0.05f),
                stone = LitMaterial("M_PathStone", null, new Color(0.78f, 0.74f, 0.66f), 0.1f),
                dirtPath = LitMaterial("M_PathDirt", null, new Color(0.7f, 0.56f, 0.38f), 0.05f),
                plaza = LitMaterial("M_PlazaStone", null, new Color(0.85f, 0.82f, 0.74f), 0.12f),
                foliage = LitMaterial("M_Foliage", null, new Color(0.24f, 0.55f, 0.2f), 0.05f),
                foliageLight = LitMaterial("M_FoliageLight", null, new Color(0.36f, 0.66f, 0.24f), 0.05f),
            };
        }

        static void BuildDaylight(VolumeProfile profile)
        {
            var sun = new GameObject("Sun");
            var l = sun.AddComponent<Light>();
            l.type = LightType.Directional;
            l.color = new Color(1f, 0.95f, 0.86f);
            l.intensity = 1.35f;
            l.shadows = LightShadows.Soft;
            l.shadowStrength = 0.7f;
            // light from behind the camera (slightly left): every front facade of the kingdom is lit
            sun.transform.rotation = Quaternion.Euler(50f, 195f, 0f);
            if (!sun.TryGetComponent<UniversalAdditionalLightData>(out _)) sun.AddComponent<UniversalAdditionalLightData>();

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.78f, 0.84f, 0.96f);
            RenderSettings.ambientEquatorColor = new Color(0.62f, 0.64f, 0.62f);
            RenderSettings.ambientGroundColor = new Color(0.42f, 0.38f, 0.34f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Sky;
            RenderSettings.fogStartDistance = 110f;  // clear enough to see the whole island when zoomed out
            RenderSettings.fogEndDistance = 240f;
            RenderSettings.skybox = null;
            RenderSettings.sun = l;

            if (profile != null)
            {
                var vol = new GameObject("Global Volume").AddComponent<Volume>();
                vol.isGlobal = true;
                vol.sharedProfile = profile;
            }
        }

        /// <summary>The campus floats in the sky like a tiny world: stepped rock layers under the site.</summary>
        static void BuildIsland(Transform parent, Mats m)
        {
            float w = 334f * S, d = 166.5f * S;
            var isl = new GameObject("FloatingIsland").transform;
            isl.SetParent(parent, false);
            Cube("Top", isl, new Vector3(0f, -1.47f, 0f), new Vector3(w + 0.3f, 2f, d + 0.3f), m.dirt);
            Cube("Middle", isl, new Vector3(0f, -3.9f, 0f), new Vector3(w * 0.88f, 3f, d * 0.8f), m.rock);
            Cube("Lower", isl, new Vector3(0f, -6.6f, 0f), new Vector3(w * 0.62f, 3f, d * 0.52f), m.rock);
            Cube("Tip", isl, new Vector3(0f, -9f, 0f), new Vector3(w * 0.3f, 2.5f, d * 0.26f), m.dirt);
        }

        static void BuildClouds(Transform parent, Mats m)
        {
            var root = new GameObject("Clouds").transform;
            root.SetParent(parent, false);
            var rnd = new System.Random(11);
            float w = 334f * S * 0.5f, d = 166.5f * S * 0.5f;
            for (int i = 0; i < 34; i++)
            {
                bool deep = i >= 18; // second ring far below: a sea of clouds under the tiny world
                float ang = (deep ? i - 18 : i) / (deep ? 16f : 18f) * Mathf.PI * 2f + (float)rnd.NextDouble() * 0.35f;
                float rad = deep ? 0.35f + (float)rnd.NextDouble() * 1.2f : 1.05f + (float)rnd.NextDouble() * 0.35f;
                var c = new GameObject("Cloud").transform;
                c.SetParent(root, false);
                c.position = new Vector3(Mathf.Cos(ang) * w * rad, (deep ? -22f : -5f) - (float)rnd.NextDouble() * 9f, Mathf.Sin(ang) * d * rad * 1.3f);
                float size = (deep ? 6f : 3f) + (float)rnd.NextDouble() * 3f;
                for (int k = 0; k < 3; k++)
                {
                    var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Object.DestroyImmediate(s.GetComponent<Collider>());
                    s.name = "Puff";
                    s.transform.SetParent(c, false);
                    s.transform.localPosition = new Vector3((k - 1) * size * 0.7f, k == 1 ? size * 0.25f : 0f, 0f);
                    s.transform.localScale = new Vector3(1.4f, 0.8f, 1.1f) * size * (k == 1 ? 1.25f : 1f);
                    var mr = s.GetComponent<MeshRenderer>();
                    mr.sharedMaterial = m.cloud;
                    mr.shadowCastingMode = ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                }
            }
        }

        static GameObject Cube(string name, Transform parent, Vector3 pos, Vector3 size, Material mat)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(g.GetComponent<Collider>());
            g.name = name;
            g.transform.SetParent(parent, false);
            g.transform.position = pos;
            g.transform.localScale = size;
            g.GetComponent<MeshRenderer>().sharedMaterial = mat;
            GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.BatchingStatic);
            return g;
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

        // ================================================================== models and colliders

        /// <summary>Instantiates a model under a holder at pos (with yaw), scales it and sits it centred on the ground there.</summary>
        static GameObject PlaceModel(string path, Transform parent, Vector3 pos, float yaw, float scale, string name)
        {
            var src = Load<GameObject>(path);
            if (src == null) return new GameObject(name + "_MISSING");
            var holder = new GameObject(name).transform;
            holder.SetParent(parent, false);
            holder.position = pos;
            holder.rotation = Quaternion.Euler(0f, yaw, 0f);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(src);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.transform.SetParent(holder, false);
            go.transform.localScale = Vector3.one * scale;
            var b = BoneDashScenes.Bounds(go);
            go.transform.position += new Vector3(pos.x - b.center.x, pos.y - b.min.y, pos.z - b.center.z);
            foreach (var c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            foreach (var mr in go.GetComponentsInChildren<MeshRenderer>()) mr.shadowCastingMode = ShadowCastingMode.On;
            return holder.gameObject;
        }

        static void Remap(GameObject go, string materialName, Material to)
        {
            foreach (var rend in go.GetComponentsInChildren<Renderer>())
            {
                var mats = rend.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] != null && mats[i].name == materialName) { mats[i] = to; changed = true; }
                if (changed) rend.sharedMaterials = mats;
            }
        }

        /// <summary>Capsule blocker around a placed prop.</summary>
        static void Solid(GameObject go, int layer, float radiusScale = 0.8f)
        {
            var b = BoneDashScenes.Bounds(go);
            var col = go.AddComponent<CapsuleCollider>();
            col.center = go.transform.InverseTransformPoint(b.center);
            col.radius = Mathf.Min(b.extents.x, b.extents.z) * radiusScale;
            col.height = Mathf.Max(b.size.y, col.radius * 2f);
            go.layer = layer;
        }

        /// <summary>
        /// Smooth box colliders that follow the building's real footprint (the CS building is U-shaped):
        /// a grid of downward rays against the mesh finds the cells that are taller than a kerb,
        /// then neighbouring cells are merged into as few boxes as possible.
        /// </summary>
        static void FootprintColliders(Transform part, Transform parent, int layer, float cell = 0.45f, float minHeight = 0.3f)
        {
            if (part == null) return;
            var mf = part.GetComponent<MeshFilter>();
            var rend = part.GetComponent<Renderer>();
            if (mf == null || rend == null) return;
            var b = rend.bounds;
            var mc = part.gameObject.AddComponent<MeshCollider>();
            mc.sharedMesh = mf.sharedMesh;
            Physics.SyncTransforms();
            int nx = Mathf.Max(1, Mathf.CeilToInt(b.size.x / cell)), nz = Mathf.Max(1, Mathf.CeilToInt(b.size.z / cell));
            var solid = new bool[nx, nz];
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    var o = new Vector3(b.min.x + (i + 0.5f) * cell, b.max.y + 1f, b.min.z + (j + 0.5f) * cell);
                    if (mc.Raycast(new Ray(o, Vector3.down), out var hit, b.size.y + 2f) && hit.point.y > b.min.y + minHeight) solid[i, j] = true;
                }
            Object.DestroyImmediate(mc);

            var root = new GameObject(part.name + "_Blockers");
            root.transform.SetParent(parent, false);
            root.layer = layer;
            var used = new bool[nx, nz];
            int boxes = 0;
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    if (!solid[i, j] || used[i, j]) continue;
                    int w = 1;
                    while (i + w < nx && solid[i + w, j] && !used[i + w, j]) w++;
                    int h = 1;
                    bool grow = true;
                    while (grow && j + h < nz)
                    {
                        for (int k = 0; k < w; k++)
                            if (!solid[i + k, j + h] || used[i + k, j + h]) { grow = false; break; }
                        if (grow) h++;
                    }
                    for (int a = 0; a < w; a++)
                        for (int c = 0; c < h; c++) used[i + a, j + c] = true;
                    var box = root.AddComponent<BoxCollider>();
                    box.center = new Vector3(b.min.x + (i + w * 0.5f) * cell, b.min.y + Mathf.Max(b.size.y, 2f) * 0.5f, b.min.z + (j + h * 0.5f) * cell);
                    box.size = new Vector3(w * cell, Mathf.Max(b.size.y, 2f), h * cell);
                    boxes++;
                }
            Debug.Log($"[BoneDash] {part.name}: {boxes} footprint boxes ({nx}x{nz} cells)");
        }

        static CampusBuilding MakeBuilding(Transform world, Transform part, string id, BuildingKind kind, string display, string role, string flagFbx, float labelSize = 7f)
        {
            var bb = part.GetComponent<Renderer>().bounds;
            var go = new GameObject("Building_" + id);
            go.transform.SetParent(world, false);
            go.transform.position = new Vector3(bb.center.x, 0f, bb.center.z);
            var cb = go.AddComponent<CampusBuilding>();
            cb.id = id;
            cb.kind = kind;
            cb.displayName = display;
            cb.role = role;
            cb.visual = kind == BuildingKind.Upgradable ? part : null;
            cb.footprintCenter = new Vector3(bb.center.x, 0f, bb.center.z);
            cb.footprintSize = new Vector3(bb.size.x, bb.max.y, bb.size.z);
            cb.label = MakeLabel(go.transform, new Vector3(0f, bb.max.y + (kind == BuildingKind.Decor ? 0.5f : 1.1f), 0f), labelSize);
            cb.flags = flagFbx != null ? MakeFlags(part, flagFbx) : new GameObject[0];
            return cb;
        }

        /// <summary>Extends the "near the building" footprint so it also covers an extra prop.</summary>
        static void GrowFootprint(CampusBuilding b, GameObject extra)
        {
            var fb = new Bounds(b.footprintCenter, new Vector3(b.footprintSize.x, 0.1f, b.footprintSize.z));
            var eb = BoneDashScenes.Bounds(extra);
            fb.Encapsulate(new Vector3(eb.min.x, 0f, eb.min.z));
            fb.Encapsulate(new Vector3(eb.max.x, 0f, eb.max.z));
            b.footprintCenter = new Vector3(fb.center.x, 0f, fb.center.z);
            b.footprintSize = new Vector3(fb.size.x, Mathf.Max(b.footprintSize.y, eb.size.y), fb.size.z);
        }

        /// <summary>Four flags on the roof corners; the building raises one more per level.</summary>
        static GameObject[] MakeFlags(Transform part, string flagFbx)
        {
            var b = part.GetComponent<Renderer>().bounds;
            var mc = part.gameObject.AddComponent<MeshCollider>();
            mc.sharedMesh = part.GetComponent<MeshFilter>().sharedMesh;
            Physics.SyncTransforms();
            float ix = Mathf.Min(1.2f, b.extents.x * 0.3f), iz = Mathf.Min(1.2f, b.extents.z * 0.3f);
            var spots = new[]
            {
                new Vector3(b.max.x - ix, 0f, b.max.z - iz),
                new Vector3(b.min.x + ix, 0f, b.min.z + iz),
                new Vector3(b.min.x + ix, 0f, b.max.z - iz),
                new Vector3(b.max.x - ix, 0f, b.min.z + iz),
            };
            var flags = new GameObject[spots.Length];
            for (int i = 0; i < spots.Length; i++)
            {
                var s = spots[i];
                float y = b.max.y;
                if (mc.Raycast(new Ray(new Vector3(s.x, b.max.y + 1f, s.z), Vector3.down), out var hit, b.size.y + 2f)) y = hit.point.y;
                var f = PlaceModel(flagFbx, null, new Vector3(s.x, y, s.z), 45f, 6f, "LevelFlag" + (i + 2));
                f.transform.SetParent(part, true); // grows with the building
                flags[i] = f;
            }
            Object.DestroyImmediate(mc);
            return flags;
        }

        static WorldLabel MakeLabel(Transform parent, Vector3 localPos, float fontSize)
        {
            var go = new GameObject("Label");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.font = UIFactory.Font;
            tmp.fontSharedMaterial = UIFactory.FontOutline;
            tmp.fontSize = fontSize;
            tmp.alignment = TextAlignmentOptions.Bottom;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.rectTransform.sizeDelta = new Vector2(24f, 3f);
            tmp.text = "";
            var mr = go.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            var wl = go.AddComponent<WorldLabel>();
            wl.text = tmp;
            return wl;
        }

        static Miner BuildMiner(Transform parent, string id, Res res, Vector3 pos, float yaw, Mats m, int obstacle)
        {
            var root = new GameObject("Miner_" + id);
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            var miner = root.AddComponent<Miner>();
            miner.id = id;
            miner.res = res;
            GameObject main, icon;
            float iconY;
            switch (res)
            {
                case Res.Gold:
                    miner.displayName = "GOLD MINE";
                    main = PlaceModel($"{Props}/Hex/building_mine_yellow.fbx", root.transform, pos, yaw, 2.3f, "Mine");
                    PlaceModel($"{Props}/Resources/Gold_Nuggets.fbx", root.transform, pos + Rot(yaw, new Vector3(2.1f, 0f, 1.3f)), yaw + 30f, 1.5f, "Nuggets");
                    PlaceModel($"{Props}/Resources/Gold_Bars_Stack_Small.fbx", root.transform, pos + Rot(yaw, new Vector3(-2.1f, 0f, 1.2f)), yaw + 15f, 1.3f, "GoldBars");
                    iconY = 4.6f;
                    icon = PlaceModel($"{Props}/Resources/Gold_Bar.fbx", root.transform, pos + Vector3.up * iconY, 0f, 1.8f, "Indicator");
                    break;
                case Res.Elixir:
                    miner.displayName = "ELIXIR PUMP";
                    main = PlaceModel($"{Props}/Space/machine_barrelLarge.fbx", root.transform, pos, yaw, 4.2f, "Pump");
                    Remap(main, "metalRed", m.elixir);
                    var barrels = PlaceModel($"{Props}/Resources/Fuel_B_Barrels.fbx", root.transform, pos + Rot(yaw, new Vector3(2.2f, 0f, 1.1f)), yaw, 1.2f, "Barrels");
                    ApplyMaterial(barrels, m.elixir);
                    iconY = 4.4f;
                    icon = PlaceModel($"{P.Pickups}/diamond_red.fbx", root.transform, pos + Vector3.up * iconY, 0f, 1.5f, "Indicator");
                    ApplyMaterial(icon, m.elixirGlow);
                    break;
                default:
                    miner.displayName = "DARK DRILL";
                    main = PlaceModel($"{Props}/Space/machine_generatorLarge.fbx", root.transform, pos, yaw, 3.2f, "Drill");
                    Remap(main, "metalRed", m.dark);
                    var crystals = PlaceModel($"{Props}/Space/rock_crystalsLargeA.fbx", root.transform, pos + Rot(yaw, new Vector3(2.1f, 0f, 1.2f)), yaw, 2.6f, "Crystals");
                    Remap(crystals, "crystal", m.darkGlow);
                    iconY = 4.4f;
                    icon = PlaceModel($"{P.Pickups}/diamond_red.fbx", root.transform, pos + Vector3.up * iconY, 0f, 1.5f, "Indicator");
                    ApplyMaterial(icon, m.darkGlow);
                    break;
            }
            foreach (var mr in icon.GetComponentsInChildren<MeshRenderer>()) mr.shadowCastingMode = ShadowCastingMode.Off;
            miner.indicator = icon.transform;
            miner.worker = main.transform;
            miner.label = MakeLabel(root.transform, new Vector3(0f, 2.9f, 0f), 6f);

            // the model is turned 45 degrees, so its world bounds are ~1.4x too big: keep the blocker small
            var mb = BoneDashScenes.Bounds(main);
            var col = root.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 1.2f, 0f);
            col.radius = Mathf.Min(mb.extents.x, mb.extents.z) * 0.58f;
            col.height = 2.4f;
            root.layer = obstacle;
            miner.collectRadius = col.radius + 1.25f; // knight touching the blocker (+ his own radius) is inside
            return miner;
        }

        static void BakeNavMesh(GameObject root)
        {
            // only used by the demo bot to walk around buildings; players steer themselves
            var surface = root.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.All;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = (1 << Layer("Ground")) | (1 << Layer("Obstacle"));
            surface.BuildNavMesh();
            string path = $"{P.Gen}/NavMesh-Campus.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(surface.navMeshData, path);
            EditorUtility.SetDirty(surface);
        }

        // ================================================================== HUD

        static CampusHUD BuildHUD()
        {
            var canvas = UIFactory.Canvas("CampusUI", 10);
            var hud = canvas.gameObject.AddComponent<CampusHUD>();
            var root = canvas.transform;

            // ---- floating joystick on the left half (same as the arena)
            var controls = UIFactory.Rect("Controls", root);
            UIFactory.Stretch(controls);
            var zone = UIFactory.Image("JoystickZone", controls, null, new Color(1f, 1f, 1f, 0f), true);
            zone.rectTransform.anchorMin = new Vector2(0f, 0f);
            zone.rectTransform.anchorMax = new Vector2(0.5f, 0.8f);
            zone.rectTransform.offsetMin = zone.rectTransform.offsetMax = Vector2.zero;
            var joy = zone.gameObject.AddComponent<VirtualJoystick>();
            var group = zone.gameObject.AddComponent<CanvasGroup>();
            var pad = UIFactory.Image("Pad", zone.transform, UI("joystick_pad.png"), new Color(1f, 1f, 1f, 0.9f));
            UIFactory.Place(pad.rectTransform, Vector2.zero, new Vector2(300f, 280f), new Vector2(300f, 300f), new Vector2(0.5f, 0.5f));
            var knob = UIFactory.Image("Knob", pad.transform, UI("joystick_knob.png"), Color.white);
            UIFactory.Place(knob.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(140f, 140f));
            joy.background = pad.rectTransform;
            joy.handle = knob.rectTransform;
            joy.radius = 115f;
            joy.visualGroup = group;
            var hint = UIFactory.Text("Hint", zone.transform, "WALK", 34f, new Color(1f, 1f, 1f, 0.5f));
            UIFactory.Place(hint.rectTransform, Vector2.zero, new Vector2(300f, 90f), new Vector2(300f, 60f), new Vector2(0.5f, 0.5f));

            var safe = UIFactory.Rect("SafeArea", root);
            UIFactory.Stretch(safe);
            safe.gameObject.AddComponent<SafeAreaFitter>();

            // ---- top-left: home button + title
            hud.homeButton = UIFactory.Button("Home", safe, UI("button_square.png"), new Color(1f, 1f, 1f, 0.92f), null, 0f,
                new Vector2(0f, 1f), new Vector2(30f, -30f), new Vector2(110f, 110f), UI("icon_home.png"));
            hud.homeButton.transform.Find("Icon").GetComponent<Image>().color = new Color(0.15f, 0.15f, 0.25f);
            // zoom: see the whole tiny world
            hud.zoomButton = UIFactory.Button("Zoom", safe, UI("button_square.png"), new Color(1f, 1f, 1f, 0.92f), null, 0f,
                new Vector2(0f, 1f), new Vector2(30f, -160f), new Vector2(110f, 110f), UI("icon_zoom.png"));
            hud.zoomIcon = hud.zoomButton.transform.Find("Icon").GetComponent<Image>();
            hud.zoomIcon.color = new Color(0.15f, 0.15f, 0.25f);
            hud.zoomOutSprite = UI("icon_zoom.png");
            hud.zoomInSprite = UI("icon_zoomIn.png");
            // camera view switch: 2.5D <-> 3D (third-person)
            var view = UIFactory.Button("ViewButton", safe, UI("button_blue.png"), Color.white, "3D", 40f,
                new Vector2(0f, 1f), new Vector2(30f, -290f), new Vector2(110f, 110f));
            view.gameObject.AddComponent<ViewToggleButton>();
            var title = UIFactory.Text("Title", safe, "TINY FAST", 70f, new Color(1f, 0.86f, 0.35f), TextAlignmentOptions.Left, true);
            UIFactory.Place(title.rectTransform, new Vector2(0f, 1f), new Vector2(165f, -24f), new Vector2(620f, 84f));
            var sub = UIFactory.Text("Subtitle", safe, "FAST KARACHI  •  A TINY WORLD", 28f, new Color(1f, 1f, 1f, 0.85f), TextAlignmentOptions.Left, true);
            UIFactory.Place(sub.rectTransform, new Vector2(0f, 1f), new Vector2(170f, -104f), new Vector2(620f, 40f));

            // ---- top-right: treasury
            var sprites = new[] { UI("icon_coin.png"), UI("icon_flask.png"), UI("icon_flask.png"), UI("icon_diamond.png") };
            var texts = new TMP_Text[4];
            var icons = new RectTransform[4];
            for (int i = 0; i < 4; i++)
            {
                var pill = UIFactory.Image("Treasury_" + Economy.AllRes[i], safe, UIFactory.Rounded, new Color(0.07f, 0.05f, 0.13f, 0.72f), false, true);
                pill.pixelsPerUnitMultiplier = 0.4f;
                UIFactory.Place(pill.rectTransform, new Vector2(1f, 1f), new Vector2(-30f - (3 - i) * 268f, -30f), new Vector2(252f, 86f));
                var ic = UIFactory.Image("Icon", pill.transform, sprites[i], Miner.Colour(Economy.AllRes[i]));
                UIFactory.Place(ic.rectTransform, new Vector2(0f, 0.5f), new Vector2(48f, 0f), new Vector2(64f, 64f), new Vector2(0.5f, 0.5f));
                var tx = UIFactory.Text("Value", pill.transform, "0", 52f, Color.white, TextAlignmentOptions.Right, true);
                UIFactory.Place(tx.rectTransform, new Vector2(1f, 0.5f), new Vector2(-22f, 0f), new Vector2(170f, 70f), new Vector2(1f, 0.5f));
                texts[i] = tx;
                icons[i] = ic.rectTransform;
            }
            hud.resourceTexts = texts;
            hud.resourceIcons = icons;
            hud.resourceSprites = sprites;

            hud.objectiveText = UIFactory.Text("Goal", safe, "GOAL:", 36f, Color.white, TextAlignmentOptions.Right, true);
            UIFactory.Place(hud.objectiveText.rectTransform, new Vector2(1f, 1f), new Vector2(-34f, -128f), new Vector2(1250f, 52f));

            hud.toastText = UIFactory.Text("Toast", safe, "", 64f, new Color(1f, 0.88f, 0.35f), TextAlignmentOptions.Center, true);
            UIFactory.Place(hud.toastText.rectTransform, new Vector2(0.5f, 0.7f), Vector2.zero, new Vector2(1600f, 90f));

            // ---- building card (bottom-right, away from the joystick)
            var card = UIFactory.Panel(safe, "Card", new Vector2(680f, 480f), new Color(0.1f, 0.08f, 0.17f, 0.95f));
            UIFactory.Place(card.rectTransform, new Vector2(1f, 0f), new Vector2(-34f, 34f), new Vector2(680f, 480f));
            hud.card = card.rectTransform;
            hud.cardTitle = UIFactory.Text("Title", card.transform, "MAIN HALL", 62f, new Color(1f, 0.86f, 0.35f), TextAlignmentOptions.Left, true);
            UIFactory.Place(hud.cardTitle.rectTransform, new Vector2(0f, 1f), new Vector2(34f, -20f), new Vector2(620f, 74f));
            hud.cardSubtitle = UIFactory.Text("Subtitle", card.transform, "CS BUILDING", 30f, new Color(1f, 1f, 1f, 0.7f), TextAlignmentOptions.Left);
            UIFactory.Place(hud.cardSubtitle.rectTransform, new Vector2(0f, 1f), new Vector2(36f, -92f), new Vector2(620f, 40f));
            hud.cardLevel = UIFactory.Text("Level", card.transform, "LEVEL 1 / 5", 34f, new Color(0.5f, 0.9f, 1f), TextAlignmentOptions.Left, true);
            UIFactory.Place(hud.cardLevel.rectTransform, new Vector2(0f, 1f), new Vector2(36f, -134f), new Vector2(620f, 44f));
            hud.cardBody = UIFactory.Text("Body", card.transform, "", 29f, Color.white, TextAlignmentOptions.TopLeft);
            hud.cardBody.textWrappingMode = TextWrappingModes.Normal;
            hud.cardBody.lineSpacing = 6f;
            UIFactory.Place(hud.cardBody.rectTransform, new Vector2(0f, 1f), new Vector2(36f, -186f), new Vector2(610f, 130f));

            var costRow = UIFactory.Rect("CostRow", card.transform);
            UIFactory.Place(costRow, new Vector2(0f, 0f), new Vector2(36f, 140f), new Vector2(610f, 56f), new Vector2(0f, 0f));
            var hl = costRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 22f;
            hl.childControlWidth = hl.childControlHeight = false;
            hl.childForceExpandWidth = hl.childForceExpandHeight = false;
            hl.childAlignment = TextAnchor.MiddleLeft;
            var costItems = new GameObject[4];
            var costTexts = new TMP_Text[4];
            for (int i = 0; i < 4; i++)
            {
                var item = UIFactory.Rect("Cost_" + Economy.AllRes[i], costRow);
                item.sizeDelta = new Vector2(140f, 56f);
                var ic = UIFactory.Image("Icon", item, sprites[i], Miner.Colour(Economy.AllRes[i]));
                UIFactory.Place(ic.rectTransform, new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(48f, 48f), new Vector2(0.5f, 0.5f));
                var tx = UIFactory.Text("Value", item, "0", 40f, Color.white, TextAlignmentOptions.Left, true);
                UIFactory.Place(tx.rectTransform, new Vector2(0f, 0.5f), new Vector2(54f, 0f), new Vector2(90f, 50f), new Vector2(0f, 0.5f));
                costItems[i] = item.gameObject;
                costTexts[i] = tx;
            }
            hud.costItems = costItems;
            hud.costTexts = costTexts;

            var yellow = UI("button_yellow.png");
            hud.actionButton = UIFactory.Button("Action", card.transform, yellow, Color.white, "UPGRADE", 56f, new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(610f, 104f));
            hud.actionLabel = hud.actionButton.GetComponentInChildren<TMP_Text>();
            hud.actionImage = hud.actionButton.GetComponent<Image>();
            hud.buttonGood = yellow;
            hud.buttonOff = UI("button_grey.png");
            hud.buttonFight = UI("button_blue.png");

            // ---- flying coins draw on top of everything
            var fly = UIFactory.Rect("FlyLayer", root);
            UIFactory.Stretch(fly);
            fly.SetAsLastSibling();
            hud.flyLayer = fly;
            return hud;
        }

        // ================================================================== review shots

        /// <summary>Renders an overview and close-ups of the campus scene to Builds/Screenshots/campus_*.png.</summary>
        [MenuItem("Tiny FAST/6. Capture Campus Shots", priority = 6)]
        public static void CaptureCampusShots()
        {
            EditorSceneManager.OpenScene(ScenePath);
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Builds/Screenshots/campus_editor"));
            Directory.CreateDirectory(dir);
            var cm = Object.FindFirstObjectByType<CampusManager>();
            foreach (var b in cm.buildings) b.label.Set($"<size=65%>{b.displayName}</size>\n{b.role}");
            foreach (var mi in cm.miners) mi.label.Set($"<size=70%>{mi.displayName}</size>\n120 / 120");
            var go = new GameObject("ShotCam");
            var cam = go.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Sky;
            cam.fieldOfView = 36f;
            cam.farClipPlane = 400f;
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            void Shot(string name, Vector3 focus, float distance)
            {
                go.transform.rotation = Quaternion.Euler(50f, CameraYaw, 0f);
                go.transform.position = focus - go.transform.forward * distance;
                foreach (var l in Object.FindObjectsByType<WorldLabel>(FindObjectsSortMode.None)) l.transform.rotation = go.transform.rotation;
                BoneDashPipeline.RenderCamera(cam, Path.Combine(dir, $"campus_{name}.png"), 1600, 900, false);
            }
            Shot("overview", Vector3.zero, 92f);
            Shot("gold", cm.miners[0].transform.position, 26f);
            Shot("elixir", cm.miners[2].transform.position, 26f);
            Shot("dark", cm.miners[4].transform.position, 26f);
            foreach (var b in cm.buildings.Where(x => x.kind != BuildingKind.Decor))
                Shot(b.id.ToLower(), b.footprintCenter, 34f);
            var pc = Object.FindFirstObjectByType<PlayerController>();
            Shot("spawn", pc.transform.position, 30f);
            Shot("zoomed_out", pc.transform.position, 84f);
            // knight hidden behind the CS building: the silhouette pass should show him in blue
            var cs = cm.buildings.First(x => x.id == "CS");
            pc.transform.position = cs.footprintCenter + Quaternion.Euler(0f, cs.footprintYaw, 0f) * new Vector3(-2f, 0.05f, -(cs.footprintSize.z * 0.5f + 0.8f));
            Shot("silhouette", pc.transform.position, 30f);
            Object.DestroyImmediate(go);
            Debug.Log("[BoneDash] campus shots -> " + dir);
        }

        public static void Batch_CaptureCampus()
        {
            try { CaptureCampusShots(); EditorApplication.Exit(0); }
            catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        }

        // ================================================================== knight silhouette through buildings

        /// <summary>
        /// Adds two URP "Render Objects" passes so the knight shows as a blue silhouette when a building hides him:
        /// pass 1 marks the visible knight pixels in the stencil buffer, pass 2 draws the hidden parts
        /// (depth test Greater) everywhere the knight is NOT visible.
        /// </summary>
        public static void EnsurePlayerSilhouette()
        {
            string matPath = $"{P.Gen}/Materials/M_PlayerSilhouette.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "M_PlayerSilhouette" };
                mat.SetColor("_BaseColor", new Color(0.35f, 0.82f, 1f));
                EnsureFolder($"{P.Gen}/Materials");
                AssetDatabase.CreateAsset(mat, matPath);
            }
            int layer = Layer("Player");
            foreach (var path in new[] { "Assets/Settings/Mobile_Renderer.asset", "Assets/Settings/PC_Renderer.asset" })
            {
                var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
                if (data == null) continue;
                if (data.rendererFeatures.Any(f => f != null && f.name == "PlayerSilhouette")) continue;
                AddFeature(data, MakeFeature("PlayerMask", layer, null, CompareFunction.LessEqual, CompareFunction.Always, StencilOp.Replace));
                AddFeature(data, MakeFeature("PlayerSilhouette", layer, mat, CompareFunction.Greater, CompareFunction.NotEqual, StencilOp.Keep));
                data.SetDirty();
                EditorUtility.SetDirty(data);
                Debug.Log("[BoneDash] Knight silhouette passes added to " + path);
            }
            AssetDatabase.SaveAssets();
        }

        static RenderObjects MakeFeature(string name, int layer, Material overrideMat, CompareFunction depth, CompareFunction stencilCompare, StencilOp pass)
        {
            var f = ScriptableObject.CreateInstance<RenderObjects>();
            f.name = name;
            var s = f.settings;
            s.passTag = name;
            s.Event = RenderPassEvent.AfterRenderingOpaques;
            s.filterSettings.RenderQueueType = RenderQueueType.Opaque;
            s.filterSettings.LayerMask = 1 << layer;
            s.overrideMode = overrideMat != null ? RenderObjects.RenderObjectsSettings.OverrideMaterialMode.Material : RenderObjects.RenderObjectsSettings.OverrideMaterialMode.None;
            s.overrideMaterial = overrideMat;
            s.overrideMaterialPassIndex = 0;
            s.overrideDepthState = true;
            s.depthCompareFunction = depth;
            s.enableWrite = false;
            s.stencilSettings.overrideStencilState = true;
            s.stencilSettings.stencilReference = 1;
            s.stencilSettings.stencilCompareFunction = stencilCompare;
            s.stencilSettings.passOperation = pass;
            s.stencilSettings.failOperation = StencilOp.Keep;
            s.stencilSettings.zFailOperation = StencilOp.Keep;
            return f;
        }

        static void AddFeature(UniversalRendererData data, ScriptableRendererFeature feature)
        {
            AssetDatabase.AddObjectToAsset(feature, data);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string _, out long localId);
            var so = new SerializedObject(data);
            var list = so.FindProperty("m_RendererFeatures");
            var map = so.FindProperty("m_RendererFeatureMap");
            list.arraySize++;
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = feature;
            map.arraySize++;
            map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
