using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BoneDash
{
    /// <summary>
    /// Big round DASH button for the right thumb. Fires on finger DOWN (not up) so it feels instant.
    /// A radial Image (fill method Radial360) shows the cooldown.
    /// </summary>
    public class DashButton : MonoBehaviour, IPointerDownHandler
    {
        public Image cooldownFill;
        public Image icon;
        public RectTransform punchTarget;

        float punch;

        public void OnPointerDown(PointerEventData e)
        {
            var p = PlayerController.Instance;
            if (p == null) return;
            p.TryDash();
            punch = 1f;
        }

        void Update()
        {
            var p = PlayerController.Instance;
            float ready = p != null ? p.DashReady01 : 1f;
            if (cooldownFill != null) cooldownFill.fillAmount = 1f - ready;
            if (icon != null)
            {
                var c = icon.color;
                c.a = ready >= 1f ? 1f : 0.45f;
                icon.color = c;
            }
            if (punchTarget != null)
            {
                punch = Mathf.MoveTowards(punch, 0f, Time.unscaledDeltaTime * 6f);
                punchTarget.localScale = Vector3.one * (1f - 0.12f * Mathf.Sin(punch * Mathf.PI));
            }
        }
    }
}
