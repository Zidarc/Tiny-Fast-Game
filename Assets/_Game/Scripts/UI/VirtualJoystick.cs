using UnityEngine;
using UnityEngine.EventSystems;

namespace BoneDash
{
    /// <summary>
    /// Floating on-screen joystick. Put this on a big invisible UI Image that covers the
    /// left part of the screen. Wherever the thumb touches down, the stick appears there.
    /// Other scripts read the result from the static VirtualJoystick.Value (-1..1 on each axis).
    /// </summary>
    public class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public static Vector2 Value { get; private set; }
        /// <summary>True while two fingers pinch-zoom: the stick ignores new touches.</summary>
        public static bool Suppressed { get; set; }
        static event System.Action CancelRequested;
        /// <summary>Lets go of the stick (a pinch started with one finger on it).</summary>
        public static void CancelAll() => CancelRequested?.Invoke();
        /// <summary>Pointer id of the finger holding a stick (int.MinValue = none).</summary>
        public static int ActivePointerId { get; private set; } = int.MinValue;

        public RectTransform background;   // the ring
        public RectTransform handle;       // the knob
        [Tooltip("How far (canvas units) the knob can move from the centre.")]
        public float radius = 120f;
        [Range(0f, 0.5f)] public float deadZone = 0.12f;
        public CanvasGroup visualGroup;
        public float idleAlpha = 0.45f;

        RectTransform area;
        Vector2 restPosition;
        int pointerId = int.MinValue;

        void Awake()
        {
            area = (RectTransform)transform;
            if (background != null) restPosition = background.anchoredPosition;
            if (visualGroup != null) visualGroup.alpha = idleAlpha;
        }

        void OnEnable() => CancelRequested += Release;
        void OnDisable() { CancelRequested -= Release; Release(); }

        public void OnPointerDown(PointerEventData e)
        {
            if (pointerId != int.MinValue || Suppressed) return; // already used by another finger, or pinching
            pointerId = e.pointerId;
            ActivePointerId = pointerId;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(area, e.position, e.pressEventCamera, out Vector2 local))
            {
                // background is anchored to the area's bottom-left corner
                background.anchoredPosition = local - area.rect.min;
            }
            if (visualGroup != null) visualGroup.alpha = 1f;
            OnDrag(e);
        }

        public void OnDrag(PointerEventData e)
        {
            if (e.pointerId != pointerId) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(background, e.position, e.pressEventCamera, out Vector2 local))
                return;
            Vector2 offset = Vector2.ClampMagnitude(local, radius);
            handle.anchoredPosition = offset;
            Vector2 v = offset / radius;
            Value = v.magnitude < deadZone ? Vector2.zero : v;
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.pointerId != pointerId) return;
            Release();
        }

        void Release()
        {
            if (ActivePointerId == pointerId) ActivePointerId = int.MinValue;
            pointerId = int.MinValue;
            Value = Vector2.zero;
            if (handle != null) handle.anchoredPosition = Vector2.zero;
            if (background != null) background.anchoredPosition = restPosition;
            if (visualGroup != null) visualGroup.alpha = idleAlpha;
        }
    }
}
