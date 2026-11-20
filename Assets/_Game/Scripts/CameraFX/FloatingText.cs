using TMPro;
using UnityEngine;

namespace BoneDash
{
    /// <summary>World-space "+5" popup that rises, faces the camera and fades out.</summary>
    public class FloatingText : MonoBehaviour
    {
        public TextMeshPro label;
        public float lifetime = 0.9f;
        public float riseSpeed = 2.2f;

        float age;
        Color baseColor;
        Transform cam;

        public static FloatingText Spawn(FloatingText prefab, string text, Vector3 position, Color color)
        {
            var ft = Instantiate(prefab, position, Quaternion.identity);
            ft.label.text = text;
            ft.label.color = color;
            ft.baseColor = color;
            return ft;
        }

        void Start()
        {
            if (Camera.main != null) cam = Camera.main.transform;
            transform.localScale = Vector3.one * 0.6f;
        }

        void LateUpdate()
        {
            age += Time.deltaTime;
            float k = age / lifetime;
            transform.position += Vector3.up * riseSpeed * Time.deltaTime;
            // quick "pop" at the start, then shrink a little
            float scale = k < 0.15f ? Mathf.Lerp(0.6f, 1.15f, k / 0.15f) : Mathf.Lerp(1.15f, 0.9f, (k - 0.15f) / 0.85f);
            transform.localScale = Vector3.one * scale;
            if (cam != null) transform.rotation = cam.rotation; // billboard
            var c = baseColor;
            c.a = k < 0.6f ? 1f : Mathf.Lerp(1f, 0f, (k - 0.6f) / 0.4f);
            label.color = c;
            if (age >= lifetime) Destroy(gameObject);
        }
    }
}
