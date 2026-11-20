using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace BoneDash
{
    /// <summary>
    /// Finger camera controls, like Clash of Clans:
    /// - two fingers pinch = zoom in / out (both views),
    /// - one finger dragging on free screen space = look around (3D view only).
    /// Touches that start on a button never move the camera; the joystick finger keeps steering the knight.
    /// Desktop: mouse wheel = zoom, right mouse drag = look (3D).
    /// Added automatically by <see cref="IsoCameraFollow"/>.
    /// </summary>
    public class CameraTouchControls : MonoBehaviour
    {
        enum Kind { Free, Stick, Blocked }

        [Tooltip("Degrees the 3D camera turns for a drag across the whole screen width.")]
        public float lookSensitivity = 240f;

        readonly Dictionary<int, (Kind kind, double start)> fingers = new Dictionary<int, (Kind, double)>();
        readonly List<int> stale = new List<int>();
        readonly List<RaycastResult> uiHits = new List<RaycastResult>();
        PointerEventData ped;
        EventSystem pedOwner;
        IsoCameraFollow cam;
        bool pinching, afterPinch;
        float lastSpread;

        void Awake() => cam = GetComponent<IsoCameraFollow>();
        void OnEnable() => EnhancedTouchSupport.Enable();

        void OnDisable()
        {
            EnhancedTouchSupport.Disable();
            VirtualJoystick.Suppressed = false;
        }

        Kind Classify(Vector2 pos)
        {
            var es = EventSystem.current;
            if (es == null) return Kind.Free;
            if (ped == null || pedOwner != es) { ped = new PointerEventData(es); pedOwner = es; }
            ped.position = pos;
            uiHits.Clear();
            es.RaycastAll(ped, uiHits);
            if (uiHits.Count == 0) return Kind.Free;
            return uiHits[0].gameObject.GetComponentInParent<VirtualJoystick>() != null ? Kind.Stick : Kind.Blocked;
        }

        void Update()
        {
            if (cam == null) return;
            Mouse();

            var touches = Touch.activeTouches;
            // remember how each finger started (button / joystick / free screen)
            stale.Clear();
            foreach (var id in fingers.Keys) stale.Add(id);
            for (int i = 0; i < touches.Count; i++)
            {
                var t = touches[i];
                stale.Remove(t.touchId);
                if (!fingers.ContainsKey(t.touchId)) fingers[t.touchId] = (Classify(t.startScreenPosition), t.startTime);
            }
            foreach (var id in stale) fingers.Remove(id);

            if (touches.Count == 0)
            {
                pinching = false;
                afterPinch = false;
                VirtualJoystick.Suppressed = false;
                return;
            }

            // two usable fingers: pinch (both on free screen, or put down together even if one is on the stick zone)
            int a = -1, b = -1;
            for (int i = 0; i < touches.Count; i++)
            {
                if (fingers[touches[i].touchId].kind == Kind.Blocked) continue;
                if (a < 0) a = i; else if (b < 0) { b = i; break; }
            }
            if (a >= 0 && b >= 0)
            {
                var fa = fingers[touches[a].touchId];
                var fb = fingers[touches[b].touchId];
                bool together = fa.kind == Kind.Free && fb.kind == Kind.Free || System.Math.Abs(fa.start - fb.start) < 0.3;
                if (pinching || together)
                {
                    float spread = Vector2.Distance(touches[a].screenPosition, touches[b].screenPosition);
                    if (!pinching)
                    {
                        pinching = true;
                        afterPinch = true;
                        VirtualJoystick.CancelAll();
                        VirtualJoystick.Suppressed = true;
                    }
                    else if (spread > 20f && lastSpread > 20f)
                    {
                        cam.Zoom(lastSpread / spread); // fingers apart = closer
                    }
                    lastSpread = spread;
                    return;
                }
            }
            pinching = false;

            // one finger on free screen: look around in the 3D view
            if (!cam.thirdPerson || afterPinch) return;
            for (int i = 0; i < touches.Count; i++)
            {
                var t = touches[i];
                if (fingers[t.touchId].kind != Kind.Free || t.phase == TouchPhase.Began) continue;
                Vector2 d = t.delta;
                if (d.sqrMagnitude < 0.01f) continue;
                float w = Mathf.Max(1, Screen.width), h = Mathf.Max(1, Screen.height);
                cam.AddLook(d.x / w * lookSensitivity, -d.y / h * lookSensitivity * 0.35f);
                break;
            }
        }

        void Mouse()
        {
            var m = UnityEngine.InputSystem.Mouse.current;
            if (m == null) return;
            float scroll = m.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f) cam.Zoom(scroll > 0f ? 0.88f : 1.14f);
            if (cam.thirdPerson && m.rightButton.isPressed)
            {
                Vector2 d = m.delta.ReadValue();
                cam.AddLook(d.x * 0.25f, -d.y * 0.12f);
            }
        }
    }
}
