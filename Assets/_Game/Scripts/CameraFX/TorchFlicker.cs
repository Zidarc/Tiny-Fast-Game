using UnityEngine;

namespace BoneDash
{
    /// <summary>Makes a point light flicker like a flame (Perlin noise on intensity).</summary>
    [RequireComponent(typeof(Light))]
    public class TorchFlicker : MonoBehaviour
    {
        public float amount = 0.35f;
        public float speed = 7f;

        Light lightSource;
        float baseIntensity, seed;

        void Awake()
        {
            lightSource = GetComponent<Light>();
            baseIntensity = lightSource.intensity;
            seed = Random.value * 100f;
        }

        void Update()
        {
            float n = Mathf.PerlinNoise(seed, Time.time * speed);
            lightSource.intensity = baseIntensity * (1f - amount * 0.5f + n * amount);
        }
    }
}
