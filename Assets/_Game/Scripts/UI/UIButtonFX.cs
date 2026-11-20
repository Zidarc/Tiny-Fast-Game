using UnityEngine;
using UnityEngine.EventSystems;

namespace BoneDash
{
    /// <summary>Makes any button squish when pressed and play a click. Juice for free.</summary>
    public class UIButtonFX : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public float pressedScale = 0.92f;
        Vector3 baseScale;
        bool pressed;

        void Awake() => baseScale = transform.localScale;
        void OnDisable() { pressed = false; transform.localScale = baseScale; }

        public void OnPointerDown(PointerEventData e) { pressed = true; AudioManager.Play(Sfx.Click); }
        public void OnPointerUp(PointerEventData e) => pressed = false;
        public void OnPointerExit(PointerEventData e) => pressed = false;

        void Update()
        {
            Vector3 target = pressed ? baseScale * pressedScale : baseScale;
            transform.localScale = Vector3.Lerp(transform.localScale, target, Time.unscaledDeltaTime * 20f);
        }
    }
}
