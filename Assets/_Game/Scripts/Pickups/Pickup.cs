using UnityEngine;

namespace BoneDash
{
    public enum PickupType { Gem, BigGem, Heart, Star }

    /// <summary>
    /// Something the knight collects by walking into it (trigger collider).
    /// Spins and bobs so it is easy to spot on a small phone screen.
    /// </summary>
    public class Pickup : MonoBehaviour
    {
        public PickupType type = PickupType.Gem;
        public int value = 1;
        [Tooltip("Seconds before it disappears. 0 = never.")]
        public float lifetime = 0f;
        public Transform visual;
        public float spinSpeed = 120f;
        public float bobHeight = 0.25f;
        public float bobSpeed = 2.5f;
        public GameObject collectFxPrefab;
        [Tooltip("Star only: how long the rage power-up lasts.")]
        public float rageSeconds = 4f;

        float age;
        Vector3 visualBase;
        bool collected;

        void Start()
        {
            if (visual == null) visual = transform;
            visualBase = visual.localPosition;
            visual.localScale = Vector3.zero; // pop-in animation
        }

        void Update()
        {
            age += Time.deltaTime;
            float pop = Mathf.Clamp01(age / 0.25f);
            float scale = pop < 1f ? Mathf.Sin(pop * Mathf.PI * 0.5f) * 1.15f : 1f;
            visual.localScale = Vector3.one * scale;
            visual.localPosition = visualBase + Vector3.up * (Mathf.Sin(age * bobSpeed) * bobHeight);
            visual.Rotate(0f, spinSpeed * Time.deltaTime, 0f, Space.World);

            if (lifetime > 0f)
            {
                float left = lifetime - age;
                if (left < 3f) visual.gameObject.SetActive(Mathf.Repeat(left * 6f, 1f) > 0.3f); // blink before vanishing
                if (left <= 0f) Destroy(gameObject);
            }
        }

        public void Collect(PlayerController player)
        {
            if (collected) return;
            var gm = GameManager.Instance;
            if (gm == null) return;

            switch (type)
            {
                case PickupType.Gem:
                    gm.AddGem(value, transform.position);
                    AudioManager.Play(Sfx.Gem);
                    break;
                case PickupType.BigGem:
                    gm.AddGem(value, transform.position);
                    AudioManager.Play(Sfx.BigGem);
                    break;
                case PickupType.Heart:
                    if (!gm.Heal(value)) return; // already full: leave it on the floor
                    gm.ShowPopup("+1 HEART", transform.position, new Color(1f, 0.4f, 0.45f));
                    AudioManager.Play(Sfx.Heart);
                    break;
                case PickupType.Star:
                    player.StartRage(rageSeconds);
                    gm.ShowPopup("RAGE!", transform.position, new Color(1f, 0.85f, 0.2f));
                    gm.SendAnnouncement("RAGE! Smash everything!");
                    AudioManager.Play(Sfx.PowerUp);
                    break;
            }

            collected = true;
            if (collectFxPrefab != null) Instantiate(collectFxPrefab, transform.position + Vector3.up * 0.8f, Quaternion.identity);
            Destroy(gameObject);
        }
    }
}
