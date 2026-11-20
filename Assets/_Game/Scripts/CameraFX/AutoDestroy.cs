using UnityEngine;

namespace BoneDash
{
    /// <summary>Destroys this object after a delay. Put it on one-shot particle effects.</summary>
    public class AutoDestroy : MonoBehaviour
    {
        public float delay = 2f;
        void Start() => Destroy(gameObject, delay);
    }
}
