using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BoneDash
{
    /// <summary>
    /// Two camera views for the knight:
    /// - 2.5D (default): a 3D world seen from a fixed diagonal angle (isometric style), smooth follow, zoom.
    /// - 3D: a third-person chase camera behind the knight; drag on free screen space to look around,
    ///   pinch to zoom, and it never hides the knight behind a wall.
    /// Switch with the 3D/2.5D HUD button or the V key; the choice is saved. Supports screen shake.
    /// </summary>
    public class IsoCameraFollow : MonoBehaviour
    {
        public static IsoCameraFollow Instance { get; private set; }
        const string View3DKey = "BoneDash.View3D";

        public Transform target;
        [Range(20f, 80f)] public float pitch = 52f;   // looking down
        public float yaw = 45f;                         // diagonal view = isometric feel
        public float distance = 21f;
        public float smoothTime = 0.18f;
        [Tooltip("Keep the camera centre inside this box (x,z half extents) so it never shows the void.")]
        public Vector2 clampHalfSize = new Vector2(6f, 6f);
        public Vector3 lookOffset = new Vector3(0f, 1f, 0f);
        [Tooltip("Centre of the clamp box (x,z).")]
        public Vector2 clampCenter = Vector2.zero;
        [Tooltip("Zoom: when > 0 the camera distance eases towards this value (campus fly-in and zoom button).")]
        public float targetDistance = -1f;
        [Tooltip("Point the camera drifts to when focusBlend > 0 (the centre of the campus island for the overview).")]
        public Vector3 focusPoint = Vector3.zero;
        [Range(0f, 1f)] public float focusBlend;
        [Range(0f, 1f)] public float focusBlendTarget;
        [Tooltip("Pinch/scroll zoom limits for the 2.5D view (x = closest, y = furthest). Zero = around the start distance.")]
        public Vector2 isoZoomRange = Vector2.zero;

        [Header("3D view")]
        [Tooltip("True = third-person chase camera, false = 2.5D isometric.")]
        public bool thirdPerson;
        public float tpDistance = 7f;
        public Vector2 tpDistanceRange = new Vector2(3.5f, 14f);
        [Range(0f, 60f)] public float tpPitch = 17f;
        public float tpLookHeight = 1.5f;
        [Tooltip("Far clip in the 3D view (low camera sees far away; shorter = faster on phones).")]
        public float tpFarClip = 160f;
        [Tooltip("Layers the 3D camera cannot pass through (walls, buildings, ground).")]
        public LayerMask tpCollisionMask = ~0;

        /// <summary>Fired after a pinch/scroll zoom (the campus updates its overview state).</summary>
        public static event Action Zoomed;
        /// <summary>Fired when the view switches between 2.5D and 3D.</summary>
        public static event Action ViewChanged;

        Vector3 velocity, isoPos, tpLook, tpLookVel;
        float tpYaw, modeBlend, lastLookTime = -10f, baseFar = -1f;
        float shakeTime, shakeDuration, shakeStrength;
        Camera cam;
        readonly RaycastHit[] hits = new RaycastHit[8];

        public static bool SavedView3D => PlayerPrefs.GetInt(View3DKey, 0) == 1;

        void Awake()
        {
            Instance = this;
            cam = GetComponent<Camera>();
            if (GetComponent<CameraTouchControls>() == null) gameObject.AddComponent<CameraTouchControls>();
            int skip = LayerMask.NameToLayer("Player"), enemy = LayerMask.NameToLayer("Enemy");
            if (skip >= 0) tpCollisionMask &= ~(1 << skip);
            if (enemy >= 0) tpCollisionMask &= ~(1 << enemy);
            tpCollisionMask &= ~(1 << 2); // Ignore Raycast
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void Start()
        {
            if (cam != null) baseFar = cam.farClipPlane;
            if (isoZoomRange == Vector2.zero) isoZoomRange = new Vector2(distance * 0.7f, distance * 1.4f);
            thirdPerson = SavedView3D;
            modeBlend = thirdPerson ? 1f : 0f;
            if (target != null)
            {
                tpYaw = target.eulerAngles.y;
                tpLook = target.position + Vector3.up * tpLookHeight;
                isoPos = DesiredIsoPosition();
            }
            Apply(0f);
        }

        // ------------------------------------------------------------------ public controls

        public void ToggleView() => SetThirdPerson(!thirdPerson);

        public void SetThirdPerson(bool on)
        {
            if (on == thirdPerson) return;
            thirdPerson = on;
            if (on && target != null)
            {
                tpYaw = target.eulerAngles.y;           // start right behind the knight
                tpLook = target.position + Vector3.up * tpLookHeight;
                tpLookVel = Vector3.zero;
            }
            PlayerPrefs.SetInt(View3DKey, on ? 1 : 0);
            PlayerPrefs.Save();
            ViewChanged?.Invoke();
        }

        /// <summary>Look around in the 3D view (degrees).</summary>
        public void AddLook(float yawDeg, float pitchDeg)
        {
            if (!thirdPerson) return;
            tpYaw += yawDeg;
            tpPitch = Mathf.Clamp(tpPitch + pitchDeg, 4f, 50f);
            lastLookTime = Time.unscaledTime;
        }

        /// <summary>Pinch/scroll zoom. ratio &lt; 1 = closer, &gt; 1 = further.</summary>
        public void Zoom(float ratio)
        {
            if (thirdPerson)
            {
                tpDistance = Mathf.Clamp(tpDistance * ratio, tpDistanceRange.x, tpDistanceRange.y);
                return;
            }
            float from = targetDistance > 0f ? targetDistance : distance;
            targetDistance = Mathf.Clamp(from * ratio, isoZoomRange.x, isoZoomRange.y);
            Zoomed?.Invoke();
        }

        // ------------------------------------------------------------------ positions

        Vector3 DesiredIsoPosition()
        {
            Vector3 focus = target.position + lookOffset;
            if (focusBlend > 0f) focus = Vector3.Lerp(focus, focusPoint, Mathf.SmoothStep(0f, 1f, focusBlend));
            focus.x = Mathf.Clamp(focus.x, clampCenter.x - clampHalfSize.x, clampCenter.x + clampHalfSize.x);
            focus.z = Mathf.Clamp(focus.z, clampCenter.y - clampHalfSize.y, clampCenter.y + clampHalfSize.y);
            return focus + Quaternion.Euler(pitch, yaw, 0f) * (Vector3.back * distance);
        }

        Vector3 ThirdPersonPosition(Quaternion rot)
        {
            Vector3 dir = rot * Vector3.back;
            float d = tpDistance;
            int n = Physics.SphereCastNonAlloc(tpLook, 0.35f, dir, hits, d, tpCollisionMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (target != null && hits[i].transform.IsChildOf(target)) continue;
                if (hits[i].distance > 0f) d = Mathf.Min(d, Mathf.Max(1.2f, hits[i].distance - 0.15f));
            }
            return tpLook + dir * d;
        }

        void LateUpdate()
        {
            if (target == null) return;
            var kb = Keyboard.current;
            if (kb != null && kb.vKey.wasPressedThisFrame) ToggleView();
            Apply(Time.unscaledDeltaTime);
        }

        void Apply(float dt)
        {
            if (target == null) return;
            // 2.5D state keeps updating so switching back is smooth
            if (targetDistance > 0f) distance = Mathf.Lerp(distance, targetDistance, 1f - Mathf.Exp(-3.2f * dt));
            focusBlend = Mathf.MoveTowards(focusBlend, focusBlendTarget, dt * 0.7f);
            isoPos = dt > 0f ? Vector3.SmoothDamp(isoPos, DesiredIsoPosition(), ref velocity, smoothTime, Mathf.Infinity, dt) : DesiredIsoPosition();
            Quaternion isoRot = Quaternion.Euler(pitch, yaw, 0f);

            modeBlend = Mathf.MoveTowards(modeBlend, thirdPerson ? 1f : 0f, dt * 2.2f);
            Vector3 pos = isoPos;
            Quaternion rot = isoRot;
            if (modeBlend > 0f)
            {
                Vector3 look = target.position + Vector3.up * tpLookHeight;
                tpLook = dt > 0f ? Vector3.SmoothDamp(tpLook, look, ref tpLookVel, 0.06f, Mathf.Infinity, dt) : look;
                FollowBehind(dt);
                Quaternion tpRot = Quaternion.Euler(tpPitch, tpYaw, 0f);
                Vector3 tpPos = ThirdPersonPosition(tpRot);
                float b = Mathf.SmoothStep(0f, 1f, modeBlend);
                pos = Vector3.Lerp(isoPos, tpPos, b);
                rot = Quaternion.Slerp(isoRot, tpRot, b);
            }
            if (cam != null && baseFar > 0f)
            {
                float far = modeBlend > 0.5f ? Mathf.Min(baseFar, tpFarClip) : baseFar;
                if (!Mathf.Approximately(cam.farClipPlane, far)) cam.farClipPlane = far;
            }

            if (shakeTime > 0f && dt > 0f)
            {
                shakeTime -= dt;
                float k = shakeTime / shakeDuration;
                float t = Time.unscaledTime * 35f;
                Vector3 offset = new Vector3(Mathf.PerlinNoise(t, 0f) - 0.5f, Mathf.PerlinNoise(0f, t) - 0.5f, 0f) * 2f;
                pos += rot * offset * (shakeStrength * k * (thirdPerson ? 0.4f : 1f));
            }
            transform.SetPositionAndRotation(pos, rot);
        }

        /// <summary>
        /// While the knight runs forward, the 3D camera slowly swings in behind him. Running sideways or towards the
        /// camera does not turn it (movement is camera-relative, so that would make the knight run in circles).
        /// </summary>
        void FollowBehind(float dt)
        {
            if (dt <= 0f || Time.unscaledTime - lastLookTime < 1.2f) return;
            var pc = PlayerController.Instance;
            if (pc == null || pc.transform != target) return;
            Vector2 stick = pc.MoveInput;
            if (stick.sqrMagnitude < 0.05f) return;
            float forward = stick.normalized.y; // 1 = straight ahead
            if (forward <= 0.2f) return;
            float rate = 1.6f * forward * forward;
            tpYaw = Mathf.LerpAngle(tpYaw, target.eulerAngles.y, 1f - Mathf.Exp(-rate * dt));
        }

        /// <summary>Jump straight to the target (after teleporting the player), no smoothing.</summary>
        public void Snap()
        {
            if (target == null) return;
            velocity = Vector3.zero;
            tpLookVel = Vector3.zero;
            isoPos = DesiredIsoPosition();
            tpLook = target.position + Vector3.up * tpLookHeight;
            if (thirdPerson) tpYaw = target.eulerAngles.y;
            Apply(0f);
        }

        public void Shake(float strength, float duration)
        {
            if (strength < shakeStrength * (shakeTime / Mathf.Max(0.01f, shakeDuration))) return; // keep the stronger shake
            shakeStrength = strength;
            shakeDuration = duration;
            shakeTime = duration;
        }
    }
}
