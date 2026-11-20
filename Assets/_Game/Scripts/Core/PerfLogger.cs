using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BoneDash
{
    /// <summary>
    /// Tiny performance probe for phones: every 3 seconds writes average FPS, the worst frame, the number of
    /// hitches (&gt;50 ms) and render counters to the log ("adb logcat -s Unity" shows lines starting with [Perf]).
    /// Costs almost nothing, so it stays in the build to help find lag on real devices.
    /// </summary>
    public class PerfLogger : MonoBehaviour
    {
        static PerfLogger instance;
        float window, worst;
        int frames, hitches;
        ProfilerRecorder batches, setPass, tris, mainThread, gcAlloc;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance != null || Application.isBatchMode) return;
            var go = new GameObject("PerfLogger");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<PerfLogger>();
        }

        void OnEnable()
        {
            batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            tris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            mainThread = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 15);
            gcAlloc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
        }

        void OnDisable()
        {
            batches.Dispose(); setPass.Dispose(); tris.Dispose(); mainThread.Dispose(); gcAlloc.Dispose();
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            frames++;
            window += dt;
            if (dt > worst) worst = dt;
            if (dt > 0.05f) hitches++;
            if (window < 3f) return;
            string R(ProfilerRecorder r) => r.Valid ? r.LastValue.ToString() : "-";
            Debug.Log($"[Perf] scene={SceneManager.GetActiveScene().name} fps={frames / window:0.0} worst={worst * 1000f:0}ms hitches={hitches} " +
                      $"batches={R(batches)} setpass={R(setPass)} tris={R(tris)} mainMs={(mainThread.Valid ? mainThread.LastValue / 1e6 : -1):0.0} gcB={R(gcAlloc)}");
            window = 0f; frames = 0; hitches = 0; worst = 0f;
        }
    }
}
