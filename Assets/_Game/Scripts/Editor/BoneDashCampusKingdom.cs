using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static BoneDash.EditorTools.BoneDashContent;

namespace BoneDash.EditorTools
{
    /// <summary>
    /// "Tiny FAST Kingdom": a hand-designed Clash-of-Clans-style base on a round floating island.
    /// A walled castle (Main Hall = CS building) at the back, the other FAST buildings as castles around a
    /// town plaza, a home town (windmill, church, tavern, market, homes), mines and pumps in quarries,
    /// the Futsal ground as the arena and the Sports Room as the armory.
    /// The whole village is laid out in a local frame whose +Z (every building's front) faces the
    /// isometric camera, then turned by <see cref="VillageYaw"/>.
    /// </summary>
    public static partial class BoneDashCampus
    {
        public const float IslandR = 38f;
        /// <summary>Village local +Z (all fronts) points at the camera, which looks from yaw 225.</summary>
        public const float VillageYaw = 45f;

        class Kingdom
        {
            public Transform world, village, cols, deco;
            public bool gameplay;
            public int ground, obstacle;
            public Mats m;
            public BoneDashPrefabs.Refs r;
            public readonly List<CampusBuilding> buildings = new List<CampusBuilding>();
            public readonly List<Miner> miners = new List<Miner>();
            public readonly List<Rect> occupied = new List<Rect>();
            public Vector3 spawnLocal = new Vector3(0f, 0f, 30f);
            public Vector3 arenaSpawnLocal = new Vector3(-10.8f, 0f, 23.1f);
            /// <summary>Village-local point to world position.</summary>
            public Vector3 W(float x, float z, float y = 0f) => village.TransformPoint(new Vector3(x, y, z));
        }

        static string Castle(string n) => $"{Props}/Castle/{n}.fbx";
        static string Town(string n) => $"{Props}/Town/{n}.fbx";
        static string Nature(string n) => $"{Props}/Nature/{n}.fbx";
        static string Hex(string n) => $"{Props}/Hex/{n}.fbx";

        static Kingdom BuildKingdom(BoneDashPrefabs.Refs r, Mats m, bool gameplay)
        {
            var k = new Kingdom { r = r, m = m, gameplay = gameplay, ground = Layer("Ground"), obstacle = Layer("Obstacle") };
            k.world = new GameObject("TinyFastKingdom").transform;
            k.village = new GameObject("Village").transform;
            k.village.SetParent(k.world, false);
            k.village.localRotation = Quaternion.Euler(0f, VillageYaw, 0f);
            k.cols = new GameObject("Colliders").transform;
            k.cols.SetParent(k.village, false);
            k.deco = new GameObject("Decoration").transform;
            k.deco.SetParent(k.village, false);

            BuildRoundIsland(k);
            BuildSkyClouds(k);
            BuildPaths(k);
            BuildCastleWalls(k);
            BuildFastCastles(k);
            BuildHomeTown(k);
            BuildMinerFields(k);
            ScatterNature(k);
            CombineStaticMeshes(k); // phone performance: ~1,150 draw calls -> a few dozen
            return k;
        }

        // ================================================================== island, sky

        static void BuildRoundIsland(Kingdom k)
        {
            var isl = new GameObject("FloatingIsland").transform;
            isl.SetParent(k.world, false);
            var disc = DiscMesh();
            Disc(isl, "Grass", disc, Vector2.zero, IslandR, IslandR, 0.6f, 0f, 0f, k.m.grass);
            Disc(isl, "DirtBand", disc, Vector2.zero, IslandR * 0.995f, IslandR * 0.995f, 2.6f, -0.6f, 0f, k.m.dirt);
            Disc(isl, "Rock1", disc, Vector2.zero, IslandR * 0.86f, IslandR * 0.86f, 3.2f, -3.0f, 0f, k.m.rock);
            Disc(isl, "Rock2", disc, new Vector2(1.5f, -1f), IslandR * 0.62f, IslandR * 0.6f, 3.4f, -5.8f, 0f, k.m.rock);
            Disc(isl, "Dirt2", disc, new Vector2(-1f, 1.5f), IslandR * 0.38f, IslandR * 0.36f, 3.2f, -8.8f, 0f, k.m.dirt);
            Disc(isl, "Tip", disc, new Vector2(0.5f, 0.5f), IslandR * 0.15f, IslandR * 0.15f, 2.8f, -11.6f, 0f, k.m.rock);

            // hand-painted look: lighter and darker grass patches
            var rnd = new System.Random(5);
            for (int i = 0; i < 30; i++)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f, rad = Mathf.Sqrt((float)rnd.NextDouble()) * IslandR * 0.86f;
                float sx = 2.5f + (float)rnd.NextDouble() * 5f, sz = sx * (0.5f + (float)rnd.NextDouble() * 0.6f);
                Disc(isl, "GrassPatch", disc, new Vector2(Mathf.Cos(a) * rad, Mathf.Sin(a) * rad), sx, sz, 0.01f, 0.012f + i * 0.0004f,
                    (float)rnd.NextDouble() * 180f, i % 2 == 0 ? k.m.grassLight : k.m.grassDark);
            }

            if (!k.gameplay) return;
            Box("Ground", k.cols, new Vector3(0f, -0.5f, 0f), new Vector3(IslandR * 2f + 6f, 1f, IslandR * 2f + 6f), k.ground);
            // invisible ring wall at the island edge
            int n = 44;
            float ringR = IslandR - 0.5f, seg = 2f * Mathf.PI * ringR / n * 1.25f;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                var b = Box("EdgeWall", k.world, new Vector3(Mathf.Cos(a) * ringR, 1.5f, Mathf.Sin(a) * ringR), new Vector3(seg, 3f, 1f), k.obstacle);
                b.transform.rotation = Quaternion.Euler(0f, -90f - a * Mathf.Rad2Deg, 0f);
            }
        }

        static void BuildSkyClouds(Kingdom k)
        {
            var root = new GameObject("Clouds").transform;
            root.SetParent(k.world, false);
            var rnd = new System.Random(21);
            for (int i = 0; i < 26; i++)
            {
                bool deep = i >= 14;
                float a = (deep ? i - 14 : i) / (deep ? 12f : 14f) * Mathf.PI * 2f + (float)rnd.NextDouble() * 0.4f;
                float rad = deep ? 14f + (float)rnd.NextDouble() * 34f : IslandR + 8f + (float)rnd.NextDouble() * 22f;
                float y = deep ? -20f - (float)rnd.NextDouble() * 12f : -4f - (float)rnd.NextDouble() * 9f;
                var c = PlaceModel(Hex(rnd.Next(2) == 0 ? "cloud_big" : "cloud_small"), root,
                    new Vector3(Mathf.Cos(a) * rad, y, Mathf.Sin(a) * rad), (float)rnd.NextDouble() * 360f, (deep ? 7f : 5f) + (float)rnd.NextDouble() * 3f, "Cloud");
                foreach (var mr in c.GetComponentsInChildren<MeshRenderer>()) { mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false; }
                GameObjectUtility.SetStaticEditorFlags(c, StaticEditorFlags.BatchingStatic);
            }
        }

        // ================================================================== paths

        static void BuildPaths(Kingdom k)
        {
            var root = new GameObject("Paths").transform;
            root.SetParent(k.village, false);
            Disc(root, "Plaza", DiscMesh(), new Vector2(0f, -2f), 8.2f, 8.2f, 0.06f, 0.06f, 0f, k.m.plaza, local: true);
            Register(k, new Rect(-8.2f, -10.2f, 16.4f, 16.4f));
            // stone streets (top 0.045) and dirt tracks (top 0.035) never sit at the same height
            Slab(k, root, "MainRoad", new Rect(-1.7f, 6f, 3.4f, 30.5f), k.m.stone, 0.045f);
            Slab(k, root, "CastleRoad", new Rect(-1.7f, -19.9f, 3.4f, 10.5f), k.m.stone, 0.045f);
            Slab(k, root, "ToGoldPower", new Rect(-22f, 0.2f, 14.6f, 2.4f), k.m.stone, 0.045f);
            Slab(k, root, "ToElixirLab", new Rect(7.6f, 2.5f, 14.6f, 2.4f), k.m.stone, 0.045f);
            Slab(k, root, "FrontStreet", new Rect(-20.5f, 13.3f, 41f, 2.4f), k.m.stone, 0.045f);
            Slab(k, root, "QuarryTrack", new Rect(-28f, -11.4f, 56f, 2.0f), k.m.dirtPath, 0.035f);
            Slab(k, root, "ArenaWalk", new Rect(-13f, 22f, 11.3f, 2.2f), k.m.dirtPath, 0.035f);
            Slab(k, root, "DrillWalk", new Rect(20f, 15.5f, 5f, 2f), k.m.dirtPath, 0.035f);
        }

        static void Slab(Kingdom k, Transform parent, string name, Rect r, Material mat, float top)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(g.GetComponent<Collider>());
            g.name = name;
            g.transform.SetParent(parent, false);
            g.transform.localPosition = new Vector3(r.center.x, top - 0.02f, r.center.y);
            g.transform.localScale = new Vector3(r.width, 0.04f, r.height);
            var mr = g.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.BatchingStatic);
            Register(k, new Rect(r.x - 0.4f, r.y - 0.4f, r.width + 0.8f, r.height + 0.8f));
        }

        // ================================================================== castle walls

        static void BuildCastleWalls(Kingdom k)
        {
            var root = new GameObject("Castle").transform;
            root.SetParent(k.village, false);
            const float x0 = -14f, x1 = 14f, z0 = -33f, z1 = -13f, gate = 2.9f;
            WallLine(k, root, x0, z1, -gate, z1);
            WallLine(k, root, gate, z1, x1, z1);
            WallLine(k, root, x0, z0, x1, z0);
            WallLine(k, root, x0, z0, x0, z1);
            WallLine(k, root, x1, z0, x1, z1);
            foreach (var (cx, cz) in new[] { (x0, z0), (x1, z0), (x0, z1), (x1, z1) })
            {
                Tower(k, root, cx, cz, 2.6f, true);
                PlaceLocal(k, root, Castle("flag"), new Vector3(cx, 4.03f * 2.6f - 0.3f, cz), 0f, 2.4f, "TowerFlag", false);
            }
            foreach (var gx in new[] { -gate - 1.3f, gate + 1.3f })
            {
                Tower(k, root, gx, z1, 2.4f, false);
                PlaceLocal(k, root, Castle("flag-banner-long"), new Vector3(gx, 0.3f, z1 + 1.45f), 90f, 1.6f, "GateBanner", false);
            }
            // siege engines guard the walls
            PlaceLocal(k, root, Castle("siege-trebuchet"), new Vector3(-18.6f, 0f, -29.5f), 20f, 2.6f, "Trebuchet", true);
            PlaceLocal(k, root, Castle("siege-catapult"), new Vector3(18.6f, 0f, -29.5f), -20f, 2.6f, "Catapult", true);
            PlaceLocal(k, root, Castle("siege-ballista"), new Vector3(-6.5f, 0f, -9.0f), 180f, 1.8f, "Ballista", true);
            PlaceLocal(k, root, Castle("siege-ballista"), new Vector3(6.5f, 0f, -9.0f), 180f, 1.8f, "Ballista", true);
            Register(k, new Rect(x0 - 2.2f, z0 - 2.2f, x1 - x0 + 4.4f, z1 - z0 + 4.4f));
        }

        static void WallLine(Kingdom k, Transform root, float ax, float az, float bx, float bz)
        {
            var a = new Vector3(ax, 0f, az);
            var b = new Vector3(bx, 0f, bz);
            float len = Vector3.Distance(a, b);
            int n = Mathf.Max(1, Mathf.RoundToInt(len / 2.4f));
            float piece = len / n;
            bool alongX = Mathf.Abs(bx - ax) > Mathf.Abs(bz - az);
            for (int i = 0; i < n; i++)
            {
                var c = Vector3.Lerp(a, b, (i + 0.5f) / n);
                var w = PlaceLocal(k, root, Castle("wall"), c, alongX ? 0f : 90f, 1f, "Wall", false);
                w.transform.GetChild(0).localScale = new Vector3(piece * 1.02f, 2.4f, 2.4f);
                RecentreChild(w.transform, c.y);
            }
            if (!k.gameplay) return;
            var mid = (a + b) * 0.5f;
            var box = new GameObject("WallBlocker");
            box.transform.SetParent(k.cols, false);
            box.transform.localPosition = new Vector3(mid.x, 1.6f, mid.z);
            box.layer = k.obstacle;
            box.AddComponent<BoxCollider>().size = alongX ? new Vector3(len + 0.4f, 3.2f, 2.4f) : new Vector3(2.4f, 3.2f, len + 0.4f);
        }

        /// <summary>Square castle tower: base (+ middle) + pointed roof.</summary>
        static void Tower(Kingdom k, Transform root, float x, float z, float s, bool tall)
        {
            float y = 0f;
            PlaceLocal(k, root, Castle("tower-square-base"), new Vector3(x, y, z), 0f, s, "TowerBase", false);
            y += 1.01f * s;
            if (tall)
            {
                PlaceLocal(k, root, Castle("tower-square-mid"), new Vector3(x, y, z), 0f, s, "TowerMid", false);
                y += 1.01f * s;
            }
            PlaceLocal(k, root, Castle("tower-square-roof"), new Vector3(x, y, z), 0f, s, "TowerRoof", false);
            if (!k.gameplay) return;
            var box = new GameObject("TowerBlocker");
            box.transform.SetParent(k.cols, false);
            box.transform.localPosition = new Vector3(x, 1.6f, z);
            box.layer = k.obstacle;
            box.AddComponent<BoxCollider>().size = new Vector3(s * 1.02f, 3.2f, s * 1.02f);
        }

        // ================================================================== FAST castles

        static void BuildFastCastles(Kingdom k)
        {
            var cs = PlaceFast(k, "CS", new Vector3(0f, 0f, -24.5f), 0f, 0.19f);
            var ee = PlaceFast(k, "EE", new Vector3(-19f, 0f, -4f), 90f, 0.14f);
            var mp = PlaceFast(k, "Multipurpose", new Vector3(19f, 0f, -3.5f), 180f, 0.185f);
            var ai = PlaceFast(k, "AI", new Vector3(16f, 0f, 11f), 0f, 0.24f);
            var sports = PlaceFast(k, "SportsRoom", new Vector3(-16f, 0f, 11f), 0f, 0.32f);
            var futsal = PlaceFast(k, "Futsal", new Vector3(-18f, 0f, 23f), 90f, 0.22f);
            var mosque = PlaceFast(k, "Mosque", new Vector3(-7f, 0f, 19f), 0f, 0.32f);
            var juice = PlaceFast(k, "JuiceCorner", new Vector3(8f, 0f, 19f), 180f, 0.3f);

            // armory extras: forge + weapon rack + training target next to the Sports Room
            var forge = PlaceLocal(k, k.deco, Hex("building_blacksmith_red"), new Vector3(-23f, 0f, 10.6f), 0f, 2.8f, "Forge", true);
            PlaceLocal(k, k.deco, $"{P.Env}/weaponRack.fbx", new Vector3(-11f, 0f, 8.6f), 0f, 0.8f, "WeaponRack", true);
            PlaceLocal(k, k.deco, Hex("target"), new Vector3(-21.5f, 0f, 15.6f), 0f, 3.5f, "Target", false);
            // arena gate: pillars, banners and red flags around the futsal ground
            foreach (var z in new[] { 20.7f, 25.3f })
            {
                PlaceLocal(k, k.deco, $"{P.Env}/pillar.fbx", new Vector3(-12.7f, 0f, z), 0f, 0.6f, "GatePillar", true);
                PlaceLocal(k, k.deco, $"{P.Env}/banner.fbx", new Vector3(-12.3f, 0f, z + (z < 23f ? -1.1f : 1.1f)), 90f, 0.6f, "GateBanner", false);
            }
            foreach (var (fx, fz) in new[] { (-22.6f, 19.9f), (-22.6f, 26.1f), (-13.4f, 26.1f) })
                PlaceLocal(k, k.deco, Hex("flag_red"), new Vector3(fx, 0f, fz), 0f, 7f, "ArenaFlag", false);

            if (!k.gameplay) return;
            foreach (var t in new[] { cs, ee, mp, ai, sports, mosque, juice })
                FootprintCollidersLocal(t, k.village, k.cols, k.obstacle);

            k.buildings.Add(MakeBuildingLocal(k, cs, "CS", BuildingKind.Upgradable, "CS BUILDING", "MAIN HALL", Hex("flag_yellow")));
            k.buildings.Add(MakeBuildingLocal(k, ee, "EE", BuildingKind.Upgradable, "EE BUILDING", "GOLD POWER", Hex("flag_blue")));
            k.buildings.Add(MakeBuildingLocal(k, mp, "MP", BuildingKind.Upgradable, "MULTIPURPOSE", "ELIXIR LAB", Hex("flag_green")));
            k.buildings.Add(MakeBuildingLocal(k, ai, "AI", BuildingKind.Upgradable, "AI DEPARTMENT", "DARK LAB", Hex("flag_red")));
            var armory = MakeBuildingLocal(k, sports, "ARMORY", BuildingKind.Armory, "SPORTS ROOM", "ARMORY", null);
            GrowFootprintLocal(k, armory, forge);
            k.buildings.Add(armory);
            k.buildings.Add(MakeBuildingLocal(k, futsal, "ARENA", BuildingKind.Arena, "FUTSAL GROUND", "ARENA - FIGHT!", null));
            k.buildings.Add(MakeBuildingLocal(k, mosque, "MOSQUE", BuildingKind.Decor, "FAST MOSQUE", "", null, 5f));
            k.buildings.Add(MakeBuildingLocal(k, juice, "JUICE", BuildingKind.Decor, "JUICE CORNER", "", null, 5f));
        }

        /// <summary>One FAST building (split FBX, pivot at the base centre) placed in the village frame.</summary>
        static Transform PlaceFast(Kingdom k, string file, Vector3 local, float localYaw, float scale)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>($"{P.Art}/Campus/FAST_{file}.fbx"));
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = "FAST_" + file;
            go.transform.SetParent(k.village, false);
            go.transform.localPosition = local;
            go.transform.localRotation = Quaternion.Euler(0f, localYaw, 0f);
            go.transform.localScale = Vector3.one * scale;
            foreach (var mr in go.GetComponentsInChildren<MeshRenderer>()) { mr.shadowCastingMode = ShadowCastingMode.On; mr.receiveShadows = true; }
            var lb = LocalBounds(go, k.village);
            Register(k, new Rect(lb.min.x - 1.2f, lb.min.z - 1.2f, lb.size.x + 2.4f, lb.size.z + 2.4f));
            return go.transform;
        }

        static CampusBuilding MakeBuildingLocal(Kingdom k, Transform part, string id, BuildingKind kind, string display, string role, string flagFbx, float labelSize = 7f)
        {
            var lb = LocalBounds(part.gameObject, k.village);
            var centre = k.W(lb.center.x, lb.center.z);
            var go = new GameObject("Building_" + id);
            go.transform.SetParent(k.world, false);
            go.transform.position = centre;
            var cb = go.AddComponent<CampusBuilding>();
            cb.id = id;
            cb.kind = kind;
            cb.displayName = display;
            cb.role = role;
            cb.visual = kind == BuildingKind.Upgradable ? part : null;
            cb.footprintCenter = centre;
            cb.footprintSize = new Vector3(lb.size.x, lb.max.y, lb.size.z);
            cb.footprintYaw = VillageYaw;
            cb.label = MakeLabel(go.transform, new Vector3(0f, lb.max.y + (kind == BuildingKind.Decor ? 0.6f : 1.2f), 0f), labelSize);
            cb.flags = flagFbx != null ? MakeFlagsLocal(k, part, lb, flagFbx) : new GameObject[0];
            return cb;
        }

        static void GrowFootprintLocal(Kingdom k, CampusBuilding b, GameObject extra)
        {
            // the armory has no 'visual': rebuild its local rectangle from the stored footprint
            var centreLocal = k.village.InverseTransformPoint(b.footprintCenter);
            var fb = new Bounds(new Vector3(centreLocal.x, 0f, centreLocal.z), new Vector3(b.footprintSize.x, 0.1f, b.footprintSize.z));
            var eb = LocalBounds(extra, k.village);
            fb.Encapsulate(new Vector3(eb.min.x, 0f, eb.min.z));
            fb.Encapsulate(new Vector3(eb.max.x, 0f, eb.max.z));
            b.footprintCenter = k.W(fb.center.x, fb.center.z);
            b.footprintSize = new Vector3(fb.size.x, Mathf.Max(b.footprintSize.y, eb.size.y), fb.size.z);
            b.transform.position = b.footprintCenter;
        }

        /// <summary>Four roof flags at the building's corners (found with downward rays); one more shows per level.</summary>
        static GameObject[] MakeFlagsLocal(Kingdom k, Transform part, Bounds lb, string flagFbx)
        {
            var mf = part.GetComponentInChildren<MeshFilter>();
            var mc = mf.gameObject.AddComponent<MeshCollider>();
            mc.sharedMesh = mf.sharedMesh;
            Physics.SyncTransforms();
            float ix = Mathf.Min(1.0f, lb.extents.x * 0.3f), iz = Mathf.Min(1.0f, lb.extents.z * 0.3f);
            var corners = new[]
            {
                new Vector2(lb.max.x - ix, lb.max.z - iz), new Vector2(lb.min.x + ix, lb.max.z - iz),
                new Vector2(lb.min.x + ix, lb.min.z + iz), new Vector2(lb.max.x - ix, lb.min.z + iz),
            };
            var flags = new GameObject[corners.Length];
            for (int i = 0; i < corners.Length; i++)
            {
                var top = k.W(corners[i].x, corners[i].y, lb.max.y + 1f);
                float y = lb.max.y;
                if (mc.Raycast(new Ray(top, Vector3.down), out var hit, lb.size.y + 2f)) y = hit.point.y;
                var f = PlaceModel(flagFbx, null, new Vector3(top.x, y, top.z), VillageYaw, 5.5f, "LevelFlag" + (i + 2));
                f.transform.SetParent(part, true); // grows with the building
                flags[i] = f;
            }
            Object.DestroyImmediate(mc);
            return flags;
        }

        /// <summary>
        /// Box colliders that follow the building's real footprint in the village frame (CS is U-shaped):
        /// a grid of downward rays finds cells taller than a kerb, then cells are merged into few boxes.
        /// </summary>
        static void FootprintCollidersLocal(Transform part, Transform frame, Transform parent, int layer, float cell = 0.4f, float minHeight = 0.3f)
        {
            var mf = part.GetComponentInChildren<MeshFilter>();
            if (mf == null) return;
            var lb = LocalBounds(part.gameObject, frame);
            var mc = mf.gameObject.AddComponent<MeshCollider>();
            mc.sharedMesh = mf.sharedMesh;
            Physics.SyncTransforms();
            int nx = Mathf.Max(1, Mathf.CeilToInt(lb.size.x / cell)), nz = Mathf.Max(1, Mathf.CeilToInt(lb.size.z / cell));
            var solid = new bool[nx, nz];
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    var o = frame.TransformPoint(new Vector3(lb.min.x + (i + 0.5f) * cell, lb.max.y + 1f, lb.min.z + (j + 0.5f) * cell));
                    if (mc.Raycast(new Ray(o, Vector3.down), out var hit, lb.size.y + 2f) && hit.point.y > lb.min.y + minHeight) solid[i, j] = true;
                }
            Object.DestroyImmediate(mc);

            var root = new GameObject(part.name + "_Blockers");
            root.transform.SetParent(parent, false);
            root.layer = layer;
            var used = new bool[nx, nz];
            int boxes = 0;
            float h = Mathf.Max(lb.size.y, 2f);
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    if (!solid[i, j] || used[i, j]) continue;
                    int w = 1;
                    while (i + w < nx && solid[i + w, j] && !used[i + w, j]) w++;
                    int d = 1;
                    bool grow = true;
                    while (grow && j + d < nz)
                    {
                        for (int q = 0; q < w; q++)
                            if (!solid[i + q, j + d] || used[i + q, j + d]) { grow = false; break; }
                        if (grow) d++;
                    }
                    for (int a = 0; a < w; a++)
                        for (int c = 0; c < d; c++) used[i + a, j + c] = true;
                    var box = root.AddComponent<BoxCollider>();
                    box.center = new Vector3(lb.min.x + (i + w * 0.5f) * cell, lb.min.y + h * 0.5f, lb.min.z + (j + d * 0.5f) * cell);
                    box.size = new Vector3(w * cell, h, d * cell);
                    boxes++;
                }
            Debug.Log($"[BoneDash] {part.name}: {boxes} footprint boxes");
        }

        // ================================================================== home town

        static void BuildHomeTown(Kingdom k)
        {
            var t = k.deco;
            // plaza: fountain, market stalls, lanterns
            PlaceLocal(k, t, Town("fountain-round-detail"), new Vector3(0f, 0.06f, -2f), 0f, 3f, "Fountain", true, 0.9f);
            PlaceLocal(k, t, Town("stall-red"), new Vector3(-5.6f, 0.06f, 3.2f), 0f, 2.1f, "Stall", true);
            PlaceLocal(k, t, Town("stall-green"), new Vector3(5.6f, 0.06f, 3.2f), 0f, 2.1f, "Stall", true);
            PlaceLocal(k, t, Town("cart"), new Vector3(-6.2f, 0.06f, -6.4f), 30f, 1.8f, "Cart", true);
            foreach (var a in new[] { 25f, 155f, 205f, 335f })
            {
                float r = a * Mathf.Deg2Rad;
                PlaceLocal(k, t, Town("lantern"), new Vector3(Mathf.Cos(r) * 7.4f, 0.06f, -2f + Mathf.Sin(r) * 7.4f), 0f, 1.7f, "Lantern", true, 0.5f);
            }
            // home town buildings
            PlaceLocal(k, t, Hex("building_windmill_yellow"), new Vector3(-31f, 0f, 4f), 0f, 3.2f, "Windmill", true);
            PlaceLocal(k, t, Hex("building_church_red"), new Vector3(30f, 0f, 3f), 0f, 3.2f, "Church", true);
            PlaceLocal(k, t, Hex("building_tavern_yellow"), new Vector3(-8f, 0f, 9f), 0f, 2.8f, "Tavern", true);
            PlaceLocal(k, t, Hex("building_market_green"), new Vector3(8.5f, 0f, 9f), 0f, 2.6f, "Market", true);
            PlaceLocal(k, t, Hex("building_home_A_blue"), new Vector3(-28f, 0f, 13f), 0f, 3.0f, "Home", true);
            PlaceLocal(k, t, Hex("building_home_B_red"), new Vector3(29f, 0f, 12f), 0f, 3.0f, "Home", true);
            PlaceLocal(k, t, Hex("building_barracks_blue"), new Vector3(-31f, 0f, -4f), 0f, 2.8f, "Barracks", true);
            PlaceLocal(k, t, Hex("building_archeryrange_red"), new Vector3(30f, 0f, -5f), 0f, 2.6f, "ArcheryRange", true);
            PlaceLocal(k, t, Hex("building_tower_A_red"), new Vector3(-28.5f, 0f, 20f), 0f, 2.8f, "DefenseTower", true);
            PlaceLocal(k, t, Hex("building_tower_catapult_blue"), new Vector3(-33f, 0f, -14f), 0f, 2.8f, "DefenseTower", true);
            PlaceLocal(k, t, Hex("building_tower_catapult_blue"), new Vector3(33f, 0f, -14f), 0f, 2.8f, "DefenseTower", true);
            PlaceLocal(k, t, Hex("building_well_blue"), new Vector3(-23f, 0f, 3.6f), 0f, 2.4f, "Well", true);
            PlaceLocal(k, t, Hex("tent"), new Vector3(-26.5f, 0f, -26f), 30f, 3.2f, "Tent", true);
            // kingdom entrance where the main road starts: two gate towers with banners
            foreach (var gx in new[] { -3.1f, 3.1f })
            {
                Tower(k, t, gx, 33.2f, 1.7f, false);
                PlaceLocal(k, t, Castle("flag-banner-long"), new Vector3(gx, 0.2f, 34.2f), 90f, 1.3f, "EntranceBanner", false);
            }
        }

        // ================================================================== miners

        static void BuildMinerFields(Kingdom k)
        {
            var root = new GameObject("Miners").transform;
            root.SetParent(k.world, false);
            var spots = new (string id, Res res, Vector2 p)[]
            {
                ("Gold1", Res.Gold, new Vector2(-27f, -15f)), ("Gold2", Res.Gold, new Vector2(-21f, -21.5f)),
                ("Elixir1", Res.Elixir, new Vector2(27f, -15f)), ("Elixir2", Res.Elixir, new Vector2(21f, -21.5f)),
                ("Dark1", Res.Dark, new Vector2(25f, 18f)),
            };
            foreach (var (id, res, p) in spots)
            {
                var mi = BuildMiner(root, k.gameplay ? id : "Menu" + id, res, k.W(p.x, p.y), VillageYaw, k.m, k.gameplay ? k.obstacle : 0);
                Register(k, new Rect(p.x - 3.2f, p.y - 3.2f, 6.4f, 6.4f));
                if (k.gameplay) { k.miners.Add(mi); continue; }
                Object.DestroyImmediate(mi.label.gameObject);
                Object.DestroyImmediate(mi.GetComponent<CapsuleCollider>());
                mi.label = null;
            }
            // quarry look: mountain, hills and rocks behind the gold mines, hills behind the pumps
            PlaceLocal(k, k.deco, Hex("mountain_A_grass_trees"), new Vector3(-20f, 0f, -29f), 0f, 2.6f, "Mountain", true);
            PlaceLocal(k, k.deco, Hex("hills_A_trees"), new Vector3(21f, 0f, -29f), 0f, 2.8f, "Hills", true);
            PlaceLocal(k, k.deco, Castle("rocks-large"), new Vector3(-30f, 0f, -21f), 40f, 2.2f, "Rocks", true);
            PlaceLocal(k, k.deco, Castle("rocks-small"), new Vector3(-24f, 0f, -25.5f), 10f, 1.8f, "Rocks", true);
            PlaceLocal(k, k.deco, Hex("resource_stone"), new Vector3(-23.5f, 0f, -16f), 0f, 4f, "StonePile", false);
            PlaceLocal(k, k.deco, Hex("resource_lumber"), new Vector3(-27f, 0f, -9f), 30f, 4f, "Lumber", false);
            PlaceLocal(k, k.deco, Castle("rocks-large"), new Vector3(30f, 0f, -21f), -40f, 2.0f, "Rocks", true);
        }

        // ================================================================== nature

        static void ScatterNature(Kingdom k)
        {
            var trees = new[] { Nature("tree_oak"), Nature("tree_default"), Nature("tree_fat"), Nature("tree_pineRoundA"), Nature("tree_pineDefaultA"), Hex("trees_A_small"), Hex("trees_B_medium") };
            var treeScale = new[] { 2.6f, 2.4f, 2.6f, 2.5f, 2.4f, 2.4f, 2.3f };
            var small = new[] { Nature("plant_bushLarge"), Nature("plant_bush"), Nature("flower_redA"), Nature("flower_yellowA"), Nature("flower_purpleA"), Nature("rock_largeA"), Nature("mushroom_redGroup"), Nature("grass_large"), Nature("stump_round"), Nature("log_stack") };
            var smallScale = new[] { 3.2f, 3.2f, 3.4f, 3.4f, 3.4f, 2.4f, 3.2f, 3.4f, 3.0f, 2.6f };
            var rnd = new System.Random(77);
            var root = new GameObject("Nature").transform;
            root.SetParent(k.village, false);
            // trees ring the island (none on the camera side, they would hide the knight)
            Scatter(k, root, rnd, trees, treeScale, 46, 27f, IslandR - 2.2f, 2.6f, true, p => p.y < 21f);
            Scatter(k, root, rnd, trees, treeScale, 14, 14f, 27f, 2.8f, true, p => p.y < 6f);
            // bushes, flowers, rocks everywhere else (low, so they never block the view)
            Scatter(k, root, rnd, small, smallScale, 120, 5f, IslandR - 1.2f, 1.1f, false, p => true);
        }

        static void Scatter(Kingdom k, Transform root, System.Random rnd, string[] models, float[] scales, int count, float rMin, float rMax,
            float clearance, bool solid, System.Func<Vector2, bool> allowed)
        {
            int placed = 0, tries = 0;
            while (placed < count && tries < count * 60)
            {
                tries++;
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f;
                float rad = Mathf.Lerp(rMin, rMax, Mathf.Sqrt((float)rnd.NextDouble()));
                var p = new Vector2(Mathf.Cos(a) * rad, Mathf.Sin(a) * rad);
                if (!allowed(p) || IsOccupied(k, p, clearance)) continue;
                int i = rnd.Next(models.Length);
                var go = PlaceLocal(k, root, models[i], new Vector3(p.x, 0f, p.y), (float)rnd.NextDouble() * 360f,
                    scales[i] * (0.8f + 0.4f * (float)rnd.NextDouble()), "Nature", false);
                RecolorTeal(go, rnd.Next(2) == 0 ? k.m.foliage : k.m.foliageLight);
                if (solid && k.gameplay)
                {
                    var col = go.AddComponent<CapsuleCollider>();
                    col.radius = 0.45f;
                    col.height = 3f;
                    col.center = new Vector3(0f, 1.5f, 0f);
                    go.layer = k.obstacle;
                }
                k.occupied.Add(new Rect(p.x - clearance * 0.5f, p.y - clearance * 0.5f, clearance, clearance));
                placed++;
            }
        }

        /// <summary>The Kenney nature kit is mint/teal; repaint those parts with our grass-friendly greens.</summary>
        static void RecolorTeal(GameObject go, Material green)
        {
            foreach (var rend in go.GetComponentsInChildren<Renderer>())
            {
                var mats = rend.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    var c = mats[i].HasProperty("_BaseColor") ? mats[i].GetColor("_BaseColor") : mats[i].color;
                    if (c.b > c.r + 0.08f && c.g > c.r + 0.08f) { mats[i] = green; changed = true; }
                }
                if (changed) rend.sharedMaterials = mats;
            }
        }

        static bool IsOccupied(Kingdom k, Vector2 p, float clearance)
        {
            var probe = new Rect(p.x - clearance * 0.5f, p.y - clearance * 0.5f, clearance, clearance);
            foreach (var r in k.occupied) if (r.Overlaps(probe)) return true;
            return false;
        }

        static void Register(Kingdom k, Rect r) => k.occupied.Add(r);

        // ================================================================== placement helpers (village frame)

        /// <summary>Places a model at a village-local point, sitting on the ground (or at y), facing local yaw.</summary>
        static GameObject PlaceLocal(Kingdom k, Transform parent, string path, Vector3 local, float localYaw, float scale, string name, bool solid, float solidScale = 0.85f)
        {
            var go = PlaceModel(path, parent, k.W(local.x, local.z, local.y), VillageYaw + localYaw, scale, name);
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            foreach (Transform c in go.GetComponentsInChildren<Transform>()) GameObjectUtility.SetStaticEditorFlags(c.gameObject, StaticEditorFlags.BatchingStatic);
            var lb = LocalBounds(go, k.village);
            if (solid)
            {
                Register(k, new Rect(lb.min.x - 0.6f, lb.min.z - 0.6f, lb.size.x + 1.2f, lb.size.z + 1.2f));
                if (k.gameplay)
                {
                    var col = go.AddComponent<CapsuleCollider>();
                    col.center = go.transform.InverseTransformPoint(k.village.TransformPoint(lb.center));
                    col.radius = Mathf.Max(0.3f, Mathf.Min(lb.extents.x, lb.extents.z) * solidScale);
                    col.height = Mathf.Max(lb.size.y, col.radius * 2f);
                    go.layer = k.obstacle;
                }
            }
            return go;
        }

        /// <summary>After scaling a holder's child non-uniformly, sit it back on the ground centred on the holder.</summary>
        static void RecentreChild(Transform holder, float groundY)
        {
            var child = holder.GetChild(0);
            child.localPosition = Vector3.zero;
            var b = BoneDashScenes.Bounds(child.gameObject);
            child.position += new Vector3(holder.position.x - b.center.x, holder.position.y + groundY - b.min.y, holder.position.z - b.center.z);
        }

        /// <summary>Bounds of all meshes of <paramref name="go"/> expressed in <paramref name="frame"/>'s local space.</summary>
        static Bounds LocalBounds(GameObject go, Transform frame)
        {
            bool first = true;
            var result = new Bounds();
            if (go == null) return result;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                var m = frame.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = m.MultiplyPoint3x4(c);
                    if (first) { result = new Bounds(p, Vector3.zero); first = false; }
                    else result.Encapsulate(p);
                }
            }
            return result;
        }

        // ================================================================== disc mesh

        /// <summary>Smooth 64-sided cylinder (radius 0.5, height 1, centred) saved as an asset.</summary>
        static Mesh DiscMesh()
        {
            const string path = P.Gen + "/Meshes/Disc64.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) return existing;
            const int n = 64;
            var v = new List<Vector3>();
            var nr = new List<Vector3>();
            var uv = new List<Vector2>();
            var tri = new List<int>();
            // top cap
            v.Add(new Vector3(0f, 0.5f, 0f)); nr.Add(Vector3.up); uv.Add(new Vector2(0.5f, 0.5f));
            for (int i = 0; i <= n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                v.Add(new Vector3(Mathf.Cos(a) * 0.5f, 0.5f, Mathf.Sin(a) * 0.5f)); nr.Add(Vector3.up);
                uv.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
            }
            for (int i = 0; i < n; i++) { tri.Add(0); tri.Add(2 + i); tri.Add(1 + i); }
            // side wall
            int s0 = v.Count;
            for (int i = 0; i <= n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                v.Add(d * 0.5f + Vector3.up * 0.5f); nr.Add(d); uv.Add(new Vector2((float)i / n, 1f));
                v.Add(d * 0.5f - Vector3.up * 0.5f); nr.Add(d); uv.Add(new Vector2((float)i / n, 0f));
            }
            for (int i = 0; i < n; i++)
            {
                int ti = s0 + 2 * i, bi = ti + 1, tj = s0 + 2 * (i + 1), bj = tj + 1;
                tri.Add(ti); tri.Add(tj); tri.Add(bj);
                tri.Add(ti); tri.Add(bj); tri.Add(bi);
            }
            // bottom cap
            int b0 = v.Count;
            v.Add(new Vector3(0f, -0.5f, 0f)); nr.Add(Vector3.down); uv.Add(new Vector2(0.5f, 0.5f));
            for (int i = 0; i <= n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                v.Add(new Vector3(Mathf.Cos(a) * 0.5f, -0.5f, Mathf.Sin(a) * 0.5f)); nr.Add(Vector3.down);
                uv.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
            }
            for (int i = 0; i < n; i++) { tri.Add(b0); tri.Add(b0 + 1 + i); tri.Add(b0 + 2 + i); }
            var mesh = new Mesh { name = "Disc64" };
            mesh.SetVertices(v);
            mesh.SetNormals(nr);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tri, 0);
            mesh.RecalculateBounds();
            EnsureFolder(P.Gen + "/Meshes");
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        /// <summary>A disc: centre (x,z), radii (rx, rz), height, top y, yaw.</summary>
        static GameObject Disc(Transform parent, string name, Mesh mesh, Vector2 centre, float rx, float rz, float height, float top, float yaw, Material mat, bool local = false)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            var pos = new Vector3(centre.x, top - height * 0.5f, centre.y);
            if (local) g.transform.localPosition = pos; else g.transform.position = pos;
            g.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            g.transform.localScale = new Vector3(rx * 2f, height, rz * 2f);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = g.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = height > 0.2f ? ShadowCastingMode.On : ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.BatchingStatic);
            return g;
        }
    }
}
