using UnityEngine;

namespace BoneDash
{
    /// <summary>
    /// Runs once when the app starts, before the first scene loads.
    /// Mobile phones default to 30 FPS and may dim the screen; we fix both here.
    /// </summary>
    public static class MobileBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;              // smooth gameplay on phones
            Screen.sleepTimeout = SleepTimeout.NeverSleep; // don't dim while playing
            // Multi-touch (joystick + dash button together) works out of the box with the
            // Input System package + EventSystem, so no extra setup is needed here.
        }
    }
}
