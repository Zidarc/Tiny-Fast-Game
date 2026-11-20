using UnityEngine;

namespace BoneDash
{
    /// <summary>
    /// Shrinks this RectTransform to the phone's "safe area" so buttons are never hidden
    /// behind a notch, camera hole or rounded corner. Put all HUD elements inside it.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class SafeAreaFitter : MonoBehaviour
    {
        Rect lastSafe;
        Vector2Int lastSize;

        void Start() => Apply();

        void Update()
        {
            if (Screen.safeArea != lastSafe || lastSize.x != Screen.width || lastSize.y != Screen.height) Apply();
        }

        void Apply()
        {
            lastSafe = Screen.safeArea;
            lastSize = new Vector2Int(Screen.width, Screen.height);
            if (Screen.width <= 0 || Screen.height <= 0) return;
            var rt = (RectTransform)transform;
            Vector2 min = lastSafe.position, max = lastSafe.position + lastSafe.size;
            min.x /= Screen.width; min.y /= Screen.height;
            max.x /= Screen.width; max.y /= Screen.height;
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }
}
