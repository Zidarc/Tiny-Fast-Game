using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static BoneDash.EditorTools.BoneDashContent;

namespace BoneDash.EditorTools
{
    public static partial class BoneDashCampus
    {
        const float CombineCell = 40f;

        /// <summary>
        /// Phone performance: the kingdom is ~450 small models (about 1,150 draw calls with shadows), which a
        /// mid-range phone cannot draw at 60 fps. Every static, non-gameplay mesh is merged into a few big meshes
        /// per material (materials that look the same are shared), so the GPU gets tens of draw calls instead.
        /// Colliders stay on the original objects; only their renderers are switched off.
        /// </summary>
        static void CombineStaticMeshes(Kingdom k)
        {
            string tag = k.gameplay ? "Campus" : "Menu";
            // parts that move, grow or blink at runtime keep their own renderers
            var keep = new HashSet<Transform>();
            int vi = 0;
            foreach (var b in k.world.GetComponentsInChildren<BoneDash.CampusBuilding>(true))
            {
                if (b.flags != null) foreach (var f in b.flags) if (f != null) keep.Add(f.transform);
                if (b.visual != null)
                {
                    // a building grows as one piece: merge its own parts under its visual
                    CombineMeshes(b.visual, $"{tag}B{vi++}", keep, false, b.visual);
                    keep.Add(b.visual);
                }
            }
            foreach (var mi in k.world.GetComponentsInChildren<BoneDash.Miner>(true)) keep.Add(mi.transform);
            CombineMeshes(k.world, tag, keep, true, null);
        }

        /// <summary>
        /// Merges the renderers under <paramref name="world"/> per (material, layer, shadow mode, 40 m cell).
        /// staticOnly: only objects flagged static (or under a static parent). parentTo: where the merged meshes go
        /// (null = a new "CombinedStatic" child of world, in world space).
        /// </summary>
        public static void CombineMeshes(Transform world, string tag, HashSet<Transform> keep, bool staticOnly, Transform parentTo)
        {
            string folder = $"{P.Gen}/Meshes/Combined";
            EnsureFolder(folder);
            foreach (var guid in AssetDatabase.FindAssets("t:Mesh", new[] { folder }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (System.IO.Path.GetFileName(p).StartsWith(tag + "_")) AssetDatabase.DeleteAsset(p);
            }

            bool Kept(Transform t)
            {
                for (var c = t; c != null && c != parentTo; c = c.parent) if (keep.Contains(c)) return true;
                return false;
            }

            bool Static(Transform t)
            {
                if (!staticOnly) return true;
                for (var c = t; c != null; c = c.parent) { if (c.gameObject.isStatic) return true; if (c == world) break; }
                return false;
            }

            Matrix4x4 toSpace = parentTo != null ? parentTo.worldToLocalMatrix : Matrix4x4.identity;

            var canon = new Dictionary<string, Material>();
            var groups = new Dictionary<string, (Material mat, int layer, ShadowCastingMode cast, bool receive, List<CombineInstance> parts, int verts)>();
            int merged = 0, skipped = 0;
            foreach (var mr in world.GetComponentsInChildren<MeshRenderer>(false))
            {
                if (!mr.enabled || !Static(mr.transform) || Kept(mr.transform) || mr.GetComponent<TMPro.TMP_Text>() != null) { skipped++; continue; }
                var mf = mr.GetComponent<MeshFilter>();
                var mesh = mf != null ? mf.sharedMesh : null;
                if (mesh == null || mr.transform.localToWorldMatrix.determinant <= 0f) { skipped++; continue; }
                var mats = mr.sharedMaterials;
                if (mats.Length < mesh.subMeshCount || mats.Any(x => x == null || x.renderQueue >= 2450)) { skipped++; continue; }

                Vector3 c = mr.bounds.center;
                string cell = parentTo != null ? "0" : $"{Mathf.FloorToInt(c.x / CombineCell)},{Mathf.FloorToInt(c.z / CombineCell)}";
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    var mat = Canonical(canon, mats[s]);
                    string key = $"{mat.GetInstanceID()}|{mr.gameObject.layer}|{mr.shadowCastingMode}|{mr.receiveShadows}|{cell}";
                    if (!groups.TryGetValue(key, out var g))
                        g = (mat, mr.gameObject.layer, mr.shadowCastingMode, mr.receiveShadows, new List<CombineInstance>(), 0);
                    g.parts.Add(new CombineInstance { mesh = mesh, subMeshIndex = s, transform = toSpace * mr.transform.localToWorldMatrix });
                    g.verts += mesh.vertexCount;
                    groups[key] = g;
                }
                mr.enabled = false;
                merged++;
            }

            if (groups.Count == 0) return;
            Transform root;
            if (parentTo != null) root = parentTo;
            else
            {
                root = new GameObject("CombinedStatic").transform;
                root.SetParent(world, false);
                root.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                root.localScale = Vector3.one;
            }
            int n = 0;
            foreach (var g in groups.Values)
            {
                var mesh = new Mesh { name = $"{tag}_{n:000}_{g.mat.name}" };
                if (g.verts > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.CombineMeshes(g.parts.ToArray(), true, true, false);
                mesh.RecalculateBounds();
                mesh.UploadMeshData(false);
                AssetDatabase.CreateAsset(mesh, $"{folder}/{tag}_{n:000}.asset");
                var go = new GameObject($"Combined_{n:000}_{g.mat.name}");
                go.layer = g.layer;
                go.transform.SetParent(root, false);
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = Vector3.one;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = g.mat;
                r.shadowCastingMode = g.cast;
                r.receiveShadows = g.receive;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                n++;
            }
            Debug.Log($"[BoneDash] {tag}: merged {merged} renderers into {n} meshes ({canon.Values.Distinct().Count()} materials), kept {skipped} separate");
        }

        /// <summary>One shared material for all materials that render identically (each imported model brings its own copy).</summary>
        static Material Canonical(Dictionary<string, Material> canon, Material m)
        {
            string Tex(string p) => m.HasProperty(p) && m.GetTexture(p) != null ? m.GetTexture(p).GetInstanceID().ToString() : "-";
            string Col(string p) => m.HasProperty(p) ? m.GetColor(p).ToString("F3") : "-";
            string Flt(string p) => m.HasProperty(p) ? m.GetFloat(p).ToString("F3") : "-";
            string key = string.Join("|", m.shader.name, Tex("_BaseMap"), Col("_BaseColor"), Tex("_EmissionMap"), Col("_EmissionColor"),
                Flt("_Smoothness"), Flt("_Metallic"), Flt("_Surface"), Flt("_Cull"), Flt("_AlphaClip"), m.renderQueue,
                string.Join(",", m.shaderKeywords.OrderBy(x => x)));
            if (canon.TryGetValue(key, out var c)) return c;
            canon[key] = m;
            return m;
        }
    }
}
