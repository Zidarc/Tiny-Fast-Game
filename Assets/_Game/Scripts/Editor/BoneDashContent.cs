using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace BoneDash.EditorTools
{
    /// <summary>
    /// Creates every reusable asset from code: materials, animator controllers,
    /// particle effects and prefabs (Player, Skeletons, Pickups, Popup, AudioManager).
    /// Run from the menu: Tiny FAST > 2. Build Content.
    /// </summary>
    public static class BoneDashContent
    {
        // ------------------------------------------------------------------ helpers

        public static T Load<T>(string path) where T : Object
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a == null) Debug.LogError("[BoneDash] Missing asset: " + path);
            return a;
        }

        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        static T SaveAsset<T>(T asset, string path) where T : Object
        {
            EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        public static int Layer(string name)
        {
            int l = LayerMask.NameToLayer(name);
            return l < 0 ? 0 : l;
        }

        public static void SetLayerRecursive(GameObject go, int layer)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }

        public static Transform FindDeep(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        static AnimationClip Clip(string fbx, string clipName)
        {
            var clip = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>()
                .FirstOrDefault(c => c.name == clipName && !c.name.StartsWith("__preview__"));
            if (clip == null) Debug.LogError($"[BoneDash] Clip '{clipName}' not found in {fbx}");
            return clip;
        }

        // ------------------------------------------------------------------ materials

        public static Material LitMaterial(string name, Texture tex, Color color, float smoothness = 0.15f, Color? emission = null)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.name = name;
            if (tex != null) m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", 0f);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                if (tex != null) m.SetTexture("_EmissionMap", tex);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            return SaveAsset(m, $"{P.Gen}/Materials/{name}.mat");
        }

        /// <summary>Unlit transparent material for particles and trails (additive = glowy).</summary>
        public static Material ParticleMaterial(string name, Texture tex, bool additive)
        {
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var m = new Material(shader) { name = name };
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Surface", 1f);                      // transparent
            m.SetFloat("_Blend", additive ? 2f : 0f);        // 0 alpha, 2 additive
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            return SaveAsset(m, $"{P.Gen}/Materials/{name}.mat");
        }

        public static void ApplyMaterial(GameObject go, Material m)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer || r is TrailRenderer) continue;
                var mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = m;
                r.sharedMaterials = mats;
            }
        }

        // ------------------------------------------------------------------ fonts

        public static void BuildFont()
        {
            var ttf = Load<Font>($"{P.Fonts}/LilitaOne-Regular.ttf");
            if (ttf == null) return;
            string path = $"{P.Gen}/Fonts/LilitaOne SDF.asset";
            var fa = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (fa == null)
            {
                fa = TMP_FontAsset.CreateFontAsset(ttf, 90, 9, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 1024, 1024,
                    AtlasPopulationMode.Dynamic, true);
                fa.name = "LilitaOne SDF";
                EnsureFolder($"{P.Gen}/Fonts");
                AssetDatabase.CreateAsset(fa, path);
                fa.atlasTextures[0].name = "LilitaOne Atlas";
                fa.material.name = "LilitaOne Material";
                AssetDatabase.AddObjectToAsset(fa.atlasTextures[0], fa);
                AssetDatabase.AddObjectToAsset(fa.material, fa);
                // pre-bake the characters we use so the atlas is ready on device
                fa.TryAddCharacters("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 !?+-x:.,'%•/()&");
                EditorUtility.SetDirty(fa);
                AssetDatabase.SaveAssets();
            }
            UIFactory.Font = fa;

            string outlinePath = $"{P.Gen}/Fonts/LilitaOne Outline.mat";
            var outline = AssetDatabase.LoadAssetAtPath<Material>(outlinePath);
            if (outline == null)
            {
                outline = new Material(fa.material) { name = "LilitaOne Outline" };
                outline.EnableKeyword("OUTLINE_ON");
                outline.SetFloat("_OutlineWidth", 0.22f);
                outline.SetColor("_OutlineColor", new Color(0.08f, 0.05f, 0.12f, 1f));
                outline.SetFloat("_FaceDilate", 0.1f);
                outline.EnableKeyword("UNDERLAY_ON");
                outline.SetColor("_UnderlayColor", new Color(0f, 0f, 0f, 0.5f));
                outline.SetFloat("_UnderlayOffsetY", -0.6f);
                outline.SetFloat("_UnderlaySoftness", 0.2f);
                AssetDatabase.CreateAsset(outline, outlinePath);
            }
            UIFactory.FontOutline = outline;
        }

        // ------------------------------------------------------------------ animator controllers

        public static AnimatorController BuildKnightController()
        {
            string basic = $"{P.Anims}/Rig_Medium_MovementBasic.fbx";
            string adv = $"{P.Anims}/Rig_Medium_MovementAdvanced.fbx";
            string gen = $"{P.Anims}/Rig_Medium_General.fbx";

            string path = $"{P.Gen}/Animators/Knight.controller";
            EnsureFolder($"{P.Gen}/Animators");
            AssetDatabase.DeleteAsset(path);
            var c = AnimatorController.CreateAnimatorControllerAtPath(path);
            c.AddParameter("Speed", AnimatorControllerParameterType.Float);
            c.AddParameter("Dash", AnimatorControllerParameterType.Trigger);
            c.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            c.AddParameter("Dead", AnimatorControllerParameterType.Bool);
            c.AddParameter("Cheer", AnimatorControllerParameterType.Trigger);
            var sm = c.layers[0].stateMachine;

            // Locomotion blend tree: Idle -> Walk -> Run driven by "Speed" (0..1)
            var loco = c.CreateBlendTreeInController("Locomotion", out BlendTree tree, 0);
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            tree.AddChild(Clip(gen, "Idle_A"), 0f);
            tree.AddChild(Clip(basic, "Walking_A"), 0.3f);
            tree.AddChild(Clip(basic, "Running_A"), 1f);
            sm.defaultState = loco;

            var dash = sm.AddState("Dash");
            dash.motion = Clip(adv, "Dodge_Forward");
            dash.speed = 1.7f;
            var hit = sm.AddState("Hit");
            hit.motion = Clip(gen, "Hit_A");
            hit.speed = 1.3f;
            var death = sm.AddState("Death");
            death.motion = Clip(gen, "Death_A");
            var cheer = sm.AddState("Cheer");
            cheer.motion = Clip(basic, "Jump_Full_Short");

            AnyTo(sm, dash, 0.05f, ("Dash", AnimatorConditionMode.If, 0f), ("Dead", AnimatorConditionMode.IfNot, 0f));
            AnyTo(sm, hit, 0.05f, ("Hit", AnimatorConditionMode.If, 0f), ("Dead", AnimatorConditionMode.IfNot, 0f));
            AnyTo(sm, death, 0.1f, ("Dead", AnimatorConditionMode.If, 0f));
            AnyTo(sm, cheer, 0.15f, ("Cheer", AnimatorConditionMode.If, 0f), ("Dead", AnimatorConditionMode.IfNot, 0f));
            BackTo(dash, loco, 0.8f, 0.1f);
            BackTo(hit, loco, 0.75f, 0.15f);
            BackTo(cheer, loco, 0.95f, 0.15f); // one jump, then back to walking (campus upgrades)
            EditorUtility.SetDirty(c);
            return c;
        }

        public static AnimatorController BuildSkeletonController()
        {
            string basic = $"{P.Anims}/Rig_Medium_MovementBasic.fbx";
            string special = $"{P.Anims}/Rig_Medium_Special.fbx";

            string path = $"{P.Gen}/Animators/Skeleton.controller";
            AssetDatabase.DeleteAsset(path);
            var c = AnimatorController.CreateAnimatorControllerAtPath(path);
            c.AddParameter("Speed", AnimatorControllerParameterType.Float); // metres per second
            c.AddParameter("Die", AnimatorControllerParameterType.Trigger);
            c.AddParameter("Taunt", AnimatorControllerParameterType.Trigger);
            c.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            var sm = c.layers[0].stateMachine;

            var spawn = sm.AddState("Spawn");
            spawn.motion = Clip(special, "Skeletons_Spawn_Ground");
            spawn.speed = 2.75f; // 3.6 s clip -> ~1.3 s
            sm.defaultState = spawn;

            var loco = c.CreateBlendTreeInController("Locomotion", out BlendTree tree, 0);
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            tree.AddChild(Clip(special, "Skeletons_Idle"), 0f);
            tree.AddChild(Clip(special, "Skeletons_Walking"), 2.2f);
            tree.AddChild(Clip(basic, "Running_A"), 4.6f);

            var die = sm.AddState("Die");
            die.motion = Clip(special, "Skeletons_Death");
            die.speed = 1.4f;
            var taunt = sm.AddState("Taunt");
            taunt.motion = Clip(special, "Skeletons_Taunt");

            var hit = sm.AddState("Hit");
            hit.motion = Clip($"{P.Anims}/Rig_Medium_General.fbx", "Hit_A");
            hit.speed = 1.2f;

            BackTo(spawn, loco, 0.95f, 0.1f);
            BackTo(hit, loco, 0.8f, 0.1f);
            AnyTo(sm, hit, 0.05f, ("Hit", AnimatorConditionMode.If, 0f));
            AnyTo(sm, die, 0.05f, ("Die", AnimatorConditionMode.If, 0f));
            AnyTo(sm, taunt, 0.2f, ("Taunt", AnimatorConditionMode.If, 0f));
            EditorUtility.SetDirty(c);
            return c;
        }

        /// <summary>Menu-only controller: plays one looping clip forever.</summary>
        public static AnimatorController BuildSingleClipController(string name, string fbx, string clipName, float speed = 1f)
        {
            string path = $"{P.Gen}/Animators/{name}.controller";
            AssetDatabase.DeleteAsset(path);
            var c = AnimatorController.CreateAnimatorControllerAtPath(path);
            var s = c.layers[0].stateMachine.AddState(clipName);
            s.motion = Clip(fbx, clipName);
            s.speed = speed;
            c.layers[0].stateMachine.defaultState = s;
            EditorUtility.SetDirty(c);
            return c;
        }

        static void AnyTo(AnimatorStateMachine sm, AnimatorState to, float duration, params (string p, AnimatorConditionMode m, float v)[] conds)
        {
            var t = sm.AddAnyStateTransition(to);
            t.hasExitTime = false;
            t.duration = duration;
            t.canTransitionToSelf = false;
            foreach (var c in conds) t.AddCondition(c.m, c.v, c.p);
        }

        static void BackTo(AnimatorState from, AnimatorState to, float exitTime, float duration)
        {
            var t = from.AddTransition(to);
            t.hasExitTime = true;
            t.exitTime = exitTime;
            t.duration = duration;
        }

        // ------------------------------------------------------------------ particle FX

        public static GameObject BurstFX(string name, Material mat, Color a, Color b, int count, Vector2 speed, Vector2 size,
            Vector2 life, float gravity, float radius = 0.3f, bool upwards = false)
        {
            var go = new GameObject(name);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 1f;
            main.loop = false;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startColor = new ParticleSystem.MinMaxGradient(a, b);
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = Mathf.Max(count * 2, 10);
            main.stopAction = ParticleSystemStopAction.Destroy;

            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

            var sh = ps.shape;
            sh.enabled = true;
            sh.shapeType = upwards ? ParticleSystemShapeType.Cone : ParticleSystemShapeType.Sphere;
            sh.radius = radius;
            if (upwards) { sh.angle = 35f; go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f); }

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var sz = ps.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.1f));

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        public static GameObject SavePrefab(GameObject go, string path)
        {
            EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return prefab;
        }

        // ------------------------------------------------------------------ character models

        /// <summary>Instantiates a KayKit character FBX under parent, assigns material + controller.</summary>
        public static GameObject Model(string fbx, Transform parent, Material mat, RuntimeAnimatorController ctrl)
        {
            var src = Load<GameObject>(fbx);
            var m = (GameObject)PrefabUtility.InstantiatePrefab(src);
            PrefabUtility.UnpackPrefabInstance(m, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            m.name = "Model";
            m.transform.SetParent(parent, false);
            if (mat != null) ApplyMaterial(m, mat);
            var anim = m.GetComponent<Animator>();
            if (anim == null) anim = m.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            foreach (var smr in m.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr.updateWhenOffscreen = false;
                smr.shadowCastingMode = ShadowCastingMode.On;
            }
            return m;
        }

        public static GameObject Attach(string fbx, Transform bone, Material mat, Vector3 euler, Vector3 offset)
        {
            if (bone == null) return null;
            var src = Load<GameObject>(fbx);
            if (src == null) return null;
            var w = (GameObject)PrefabUtility.InstantiatePrefab(src);
            PrefabUtility.UnpackPrefabInstance(w, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            w.transform.SetParent(bone, false);
            w.transform.localPosition = offset;
            w.transform.localRotation = Quaternion.Euler(euler);
            if (mat != null) ApplyMaterial(w, mat);
            foreach (var c in w.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            return w;
        }
    }
}
