using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace BoneDash.EditorTools
{
    /// <summary>
    /// Counts what each scene asks the GPU to draw (renderers, sub-meshes = draw calls, shadow casters, triangles,
    /// lights, particles) so phone performance problems can be found without a device. Batch entry:
    /// -executeMethod BoneDash.EditorTools.BoneDashPerfAudit.Batch_Audit  (results in the log, lines start with [Audit]).
    /// </summary>
    public static class BoneDashPerfAudit
    {
        [MenuItem("Tiny FAST/Perf Audit (log)")]
        public static void AuditAll()
        {
            foreach (var path in new[] { "Assets/_Game/Scenes/Campus.unity", "Assets/_Game/Scenes/Game.unity", "Assets/_Game/Scenes/MainMenu.unity" })
            {
                if (!System.IO.File.Exists(path)) { Debug.Log($"[Audit] missing {path}"); continue; }
                EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                Debug.Log(Audit(path));
            }
        }

        public static void Batch_Audit()
        {
            AuditAll();
            EditorApplication.Exit(0);
        }

        static string Audit(string path)
        {
            var sb = new StringBuilder();
            var renderers = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .Where(r => r.enabled && !(r is ParticleSystemRenderer) && !(r is TrailRenderer) && !(r is LineRenderer)).ToList();
            int draws = 0, shadowDraws = 0, tris = 0, staticR = 0, casters = 0;
            var mats = new HashSet<Material>();
            var shaders = new HashSet<Shader>();
            var byGroup = new Dictionary<string, (int r, int d, int t)>();
            var byMesh = new Dictionary<string, (int n, int t)>();
            foreach (var r in renderers)
            {
                Mesh mesh = r is SkinnedMeshRenderer smr ? smr.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
                if (r is SpriteRenderer || r.GetComponent<TMPro.TMP_Text>() != null) mesh = null;
                int sub = mesh != null ? mesh.subMeshCount : 1;
                int t = mesh != null && mesh.isReadable ? mesh.triangles.Length / 3 : (mesh != null ? (int)(mesh.GetIndexCount(0) / 3) : 2);
                if (mesh != null && !mesh.isReadable) { t = 0; for (int i = 0; i < mesh.subMeshCount; i++) t += (int)mesh.GetIndexCount(i) / 3; }
                draws += sub;
                tris += t;
                if (r.shadowCastingMode != ShadowCastingMode.Off) { casters++; shadowDraws += sub; }
                if (r.gameObject.isStatic) staticR++;
                foreach (var m in r.sharedMaterials) if (m != null) { mats.Add(m); shaders.Add(m.shader); }
                string g = GroupOf(r.transform);
                byGroup.TryGetValue(g, out var gv);
                byGroup[g] = (gv.r + 1, gv.d + sub, gv.t + t);
                string mn = mesh != null ? mesh.name : r.GetType().Name;
                byMesh.TryGetValue(mn, out var mv);
                byMesh[mn] = (mv.n + 1, mv.t + t);
            }
            var lights = Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            var ps = Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            var anims = Object.FindObjectsByType<Animator>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            var tmps = Object.FindObjectsByType<TMPro.TMP_Text>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            var cols = Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            var monos = Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);

            sb.AppendLine($"[Audit] ===== {path}");
            sb.AppendLine($"[Audit] renderers={renderers.Count} drawsEst={draws} shadowCasters={casters} shadowDrawsEst={shadowDraws} tris={tris} static={staticR} materials={mats.Count} shaders={shaders.Count}");
            sb.AppendLine($"[Audit] lights={lights.Length} ({string.Join(", ", lights.Select(l => $"{l.name}:{l.type}/{l.lightmapBakeType}/sh={l.shadows}"))})");
            sb.AppendLine($"[Audit] particleSystems={ps.Length} playingOnAwake={ps.Count(p => p.main.playOnAwake)} maxParticlesSum={ps.Sum(p => p.main.maxParticles)} animators={anims.Length} tmp={tmps.Length} colliders={cols.Length} behaviours={monos.Length}");
            sb.AppendLine("[Audit] shaders: " + string.Join(", ", shaders.Select(s => s.name)));
            foreach (var kv in byGroup.OrderByDescending(k => k.Value.d).Take(25))
                sb.AppendLine($"[Audit]   group {kv.Key,-40} renderers={kv.Value.r,4} draws={kv.Value.d,4} tris={kv.Value.t}");
            foreach (var kv in byMesh.OrderByDescending(k => k.Value.t).Take(15))
                sb.AppendLine($"[Audit]   mesh  {kv.Key,-40} count={kv.Value.n,4} tris={kv.Value.t}");
            var monoTypes = monos.GroupBy(m => m.GetType().Name).OrderByDescending(g => g.Count()).Take(12);
            sb.AppendLine("[Audit] behaviours: " + string.Join(", ", monoTypes.Select(g => $"{g.Key}x{g.Count()}")));
            return sb.ToString();
        }

        /// <summary>Second-level group name (e.g. "TinyKingdom/Nature") so heavy areas stand out.</summary>
        static string GroupOf(Transform t)
        {
            var chain = new List<string>();
            for (var c = t; c != null; c = c.parent) chain.Add(c.name);
            chain.Reverse();
            return chain.Count >= 2 ? chain[0] + "/" + chain[1] : chain[0];
        }
    }
}
