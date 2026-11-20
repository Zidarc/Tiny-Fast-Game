using UnityEngine;

namespace BoneDash
{
    /// <summary>Slowly circles the camera around a point. Makes the main menu feel alive.</summary>
    public class MenuCameraOrbit : MonoBehaviour
    {
        public Vector3 center = Vector3.zero;
        public float distance = 13f;
        public float height = 7f;
        public float degreesPerSecond = 6f;
        public float startAngle = 225f;
        public Vector3 lookOffset = new Vector3(0f, 1.6f, 0f);
        [Tooltip("Turns the camera a little after aiming, so the subject sits left (+) or right (-) of the menu buttons.")]
        public float screenShiftYaw = 0f;

        float angle;

        void Start() => angle = startAngle;

        void LateUpdate()
        {
            angle += degreesPerSecond * Time.deltaTime;
            Vector3 dir = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
            transform.position = center + dir * distance + Vector3.up * height;
            transform.LookAt(center + lookOffset);
            if (screenShiftYaw != 0f) transform.Rotate(0f, screenShiftYaw, 0f, Space.World);
        }
    }
}
