using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BoneDash.EditorTools
{
    /// <summary>
    /// One-click pipeline. In the Unity menu bar: "Tiny FAST" -> steps 1..4.
    /// The same steps run from the command line (batch mode) via the Batch_* methods,
    /// which is how the project was assembled automatically.
    /// </summary>
    public static class BoneDashPipeline
    {
        static readonly string[] Scenes = { $"{P.Scenes}/MainMenu.unity", BoneDashCampus.ScenePath, $"{P.Scenes}/Game.unity" };
        static string BuildsDir => Path.GetFullPath(Path.Combine(Application.dataPath, "../../Builds"));

        // ------------------------------------------------------------------ menu items

        [MenuItem("Tiny FAST/1. Setup Project Settings", priority = 1)]
        public static void SetupProject()
        {
            EnsureLayers("Obstacle", "Player", "Enemy", "Pickup", "Ground");

            PlayerSettings.companyName = "GameJamPractice";
            PlayerSettings.productName = "Tiny FAST";
            PlayerSettings.bundleVersion = "1.0.0";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.gamejampractice.bonedash");
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, "com.gamejampractice.bonedash");
            PlayerSettings.Android.bundleVersionCode = 1;

            // landscape only (either way up)
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.useAnimatedAutorotation = true;

            // Android: IL2CPP + ARM64 is what Google Play and modern phones need
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android, ManagedStrippingLevel.Low);
            EditorUserBuildSettings.buildAppBundle = false; // .apk, not .aab

            // desktop test build: windowed 1280x720
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;

            PlayerSettings.SplashScreen.backgroundColor = new Color(0.07f, 0.06f, 0.11f);
            PlayerSettings.SplashScreen.unityLogoStyle = PlayerSettings.SplashScreen.UnityLogoStyle.LightOnDark;

            Physics.defaultContactOffset = 0.01f;
            ImportTMPEssentials();
            UseVSCodeInsiders();
            AssetDatabase.SaveAssets();
            Debug.Log("[BoneDash] Project settings applied.");
        }

        /// <summary>Makes double-clicking a script open VS Code Insiders (Preferences > External Tools).</summary>
        static void UseVSCodeInsiders()
        {
            string exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Microsoft VS Code Insiders", "Code - Insiders.exe");
            if (File.Exists(exe)) Unity.CodeEditor.CodeEditor.SetExternalScriptEditor(exe);
        }

        /// <summary>Same as Window > TextMeshPro > Import TMP Essential Resources (needed once per project).</summary>
        public static void ImportTMPEssentials()
        {
            if (File.Exists("Assets/TextMesh Pro/Resources/TMP Settings.asset")) return;
            var info = UnityEditor.PackageManager.PackageInfo.FindForPackageName("com.unity.ugui");
            string pkg = Path.Combine(info.resolvedPath, "Package Resources", "TMP Essential Resources.unitypackage");
            AssetDatabase.ImportPackage(pkg, false);
            AssetDatabase.Refresh();
            Debug.Log("[BoneDash] TMP Essential Resources imported: " + File.Exists("Assets/TextMesh Pro/Resources/TMP Settings.asset"));
        }

        [MenuItem("Tiny FAST/2. Build Prefabs + Scenes", priority = 2)]
        public static void BuildContent()
        {
            AssetDatabase.Refresh();
            var refs = BoneDashPrefabs.BuildAll();
            BoneDashScenes.BuildGameScene(refs);
            BoneDashScenes.BuildMenuScene(refs);
            BoneDashCampus.BuildCampusScene(refs);
            BoneDashCampus.EnsurePlayerSilhouette();
            EditorBuildSettings.scenes = Scenes.Select(s => new EditorBuildSettingsScene(s, true)).ToArray();
            MakeAppIcon(refs);
            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(Scenes[0]);
            Debug.Log("[BoneDash] Content built: prefabs, MainMenu.unity, Campus.unity, Game.unity.");
        }

        [MenuItem("Tiny FAST/3. Build Android APK", priority = 3)]
        public static void BuildAndroid() => Build(BuildTarget.Android, Path.Combine(BuildsDir, "TinyFAST.apk"));

        /// <summary>
        /// Quick test APK: Mono + ARMv7 skips the slow IL2CPP C++ compile (minutes instead of ~half an hour on a laptop).
        /// Fine for testing on most phones; use step 3 (IL2CPP + ARM64) for the final submission.
        /// </summary>
        [MenuItem("Tiny FAST/3b. Build FAST test APK (Mono, ARMv7)", priority = 3)]
        public static void BuildAndroidFast()
        {
            var backend = PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android);
            var arch = PlayerSettings.Android.targetArchitectures;
            try
            {
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.Mono2x);
                PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARMv7;
                Build(BuildTarget.Android, Path.Combine(BuildsDir, "TinyFAST_fast_mono.apk"));
            }
            finally
            {
                PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, backend);
                PlayerSettings.Android.targetArchitectures = arch;
            }
        }

        public static void Batch_AndroidFast() => RunBatch(BuildAndroidFast);

        /// <summary>IL2CPP "Faster (smaller) builds": less C++ to compile. Next build is a full rebuild, later ones are quicker.</summary>
        [MenuItem("Tiny FAST/Optional: Faster IL2CPP builds", priority = 20)]
        public static void FasterIl2Cpp()
        {
            PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.Android, Il2CppCodeGeneration.OptimizeSize);
            Debug.Log("[BoneDash] IL2CPP code generation set to OptimizeSize (Faster (smaller) builds).");
        }

        public static void Batch_EditorPrefs() => RunBatch(UseVSCodeInsiders);

        [MenuItem("Tiny FAST/4. Build Windows (test)", priority = 4)]
        public static void BuildWindows() => Build(BuildTarget.StandaloneWindows64, Path.Combine(BuildsDir, "Windows", "TinyFAST.exe"));

        [MenuItem("Tiny FAST/5. Capture Scene Screenshots", priority = 5)]
        public static void CaptureScenes()
        {
            string dir = Path.Combine(BuildsDir, "Screenshots");
            Directory.CreateDirectory(dir);
            foreach (var s in Scenes)
            {
                EditorSceneManager.OpenScene(s);
                var cam = Camera.main;
                if (cam == null) continue;
                string name = Path.GetFileNameWithoutExtension(s);
                RenderCamera(cam, Path.Combine(dir, $"editor_{name}.png"), 1920, 1080, true);
                RenderCamera(cam, Path.Combine(dir, $"editor_{name}_noUI.png"), 1920, 1080, false);
            }
            Debug.Log("[BoneDash] Screenshots saved to " + dir);
        }

        // ------------------------------------------------------------------ batch entry points

        public static void Batch_Setup() => RunBatch(SetupProject);
        public static void Batch_Content() => RunBatch(BuildContent);
        public static void Batch_Capture() => RunBatch(CaptureScenes);
        public static void Batch_Android() => RunBatch(BuildAndroid);
        public static void Batch_Windows() => RunBatch(BuildWindows);

        static void RunBatch(Action a)
        {
            try
            {
                a();
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        // ------------------------------------------------------------------ build

        static void Build(BuildTarget target, string output)
        {
            if (target == BuildTarget.Android)
            {
                // Vulkan gives a black screen after the splash on Mali/MediaTek phones (Galaxy A32): OpenGL ES 3 only.
                PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
                PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });
            }
            var group = BuildPipeline.GetBuildTargetGroup(target);
            if (target == BuildTarget.Android)
            {
                // Vulkan shows a black screen after the splash on Mali / MediaTek phones (tested: Galaxy A32).
                PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
                PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 });
            }
            if (EditorUserBuildSettings.activeBuildTarget != target)
                EditorUserBuildSettings.SwitchActiveBuildTarget(group, target);
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var options = new BuildPlayerOptions
            {
                scenes = Scenes,
                locationPathName = output,
                target = target,
                targetGroup = group,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(options);
            var sum = report.summary;
            Debug.Log($"[BoneDash] Build {target}: {sum.result}, {sum.totalSize / (1024f * 1024f):0.0} MB, {sum.totalTime.TotalSeconds:0}s, errors={sum.totalErrors} -> {output}");
            if (sum.result != BuildResult.Succeeded) throw new Exception($"Build failed: {sum.result} ({sum.totalErrors} errors)");
        }

        // ------------------------------------------------------------------ helpers

        public static void EnsureLayers(params string[] names)
        {
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tagManager.FindProperty("layers");
            foreach (var n in names)
            {
                bool exists = false;
                for (int i = 0; i < layers.arraySize; i++)
                    if (layers.GetArrayElementAtIndex(i).stringValue == n) exists = true;
                if (exists) continue;
                for (int i = 6; i < layers.arraySize; i++)
                {
                    var el = layers.GetArrayElementAtIndex(i);
                    if (string.IsNullOrEmpty(el.stringValue)) { el.stringValue = n; break; }
                }
            }
            tagManager.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Renders a camera (plus overlay canvases, temporarily switched to camera space) to a PNG.</summary>
        public static void RenderCamera(Camera cam, string path, int w, int h, bool includeUI)
        {
            var canvases = includeUI ? UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(c => c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay).ToArray() : new Canvas[0];
            foreach (var c in canvases) { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = cam; c.planeDistance = cam.nearClipPlane + 0.5f; }
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            Canvas.ForceUpdateCanvases();
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = prev;
            UnityEngine.Object.DestroyImmediate(rt);
            UnityEngine.Object.DestroyImmediate(tex);
            foreach (var c in canvases) { c.renderMode = RenderMode.ScreenSpaceOverlay; c.worldCamera = null; }
        }

        /// <summary>Renders the knight's portrait into a 512x512 PNG and uses it as the app icon.</summary>
        static void MakeAppIcon(BoneDashPrefabs.Refs r)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var holder = new GameObject("Knight");
            holder.transform.rotation = Quaternion.Euler(0f, 160f, 0f);
            var knight = BoneDashContent.Model($"{P.Chars}/Knight/Knight.fbx", holder.transform, r.knightMat, r.knightMenuCtrl);
            BoneDashContent.Attach($"{P.Chars}/Knight/Props/sword_1handed.fbx", BoneDashContent.FindDeep(knight.transform, "handslot.r"), r.knightMat, Vector3.zero, Vector3.zero);
            // pose the knight (idle frame) instead of the default T-pose
            var idle = AssetDatabase.LoadAllAssetsAtPath($"{P.Anims}/Rig_Medium_General.fbx").OfType<AnimationClip>().FirstOrDefault(c => c.name == "Idle_B");
            if (idle != null) idle.SampleAnimation(knight, 0.4f);
            var light = new GameObject("Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.4f;
            light.transform.rotation = Quaternion.Euler(35f, 200f, 0f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.5f, 0.6f);
            var camGo = new GameObject("IconCam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.98f, 0.73f, 0.25f);
            cam.fieldOfView = 26f;
            cam.GetUniversalAdditionalCameraData().antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            camGo.transform.position = new Vector3(-0.2f, 2.3f, -3.9f);
            camGo.transform.LookAt(new Vector3(0f, 1.75f, 0f));
            BoneDashContent.EnsureFolder($"{P.Art}/Icon");
            string png = $"{P.Art}/Icon/AppIcon.png";
            RenderCamera(cam, Path.GetFullPath(png), 512, 512, false);
            AssetDatabase.ImportAsset(png);
            var ti = (TextureImporter)AssetImporter.GetAtPath(png);
            ti.textureType = TextureImporterType.Default;
            ti.alphaIsTransparency = false;
            ti.SaveAndReimport();
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(png);
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }
    }
}
