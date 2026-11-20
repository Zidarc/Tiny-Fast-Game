using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace BoneDash
{
    /// <summary>
    /// A skeleton that rises from the ground, then chases the player using the NavMesh.
    /// Dash into it to smash it. Touch it without dashing and you lose a heart.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class SkeletonEnemy : MonoBehaviour
    {
        [Header("Stats")]
        public float minSpeed = 2.6f;
        public float maxSpeed = 4.6f;
        [Tooltip("Multiplies speed. Use >1 for the fast skeleton variant.")]
        public float speedMultiplier = 1f;
        public int smashScore = 3;
        [Tooltip("Seconds the rise-from-the-ground animation takes. The skeleton is harmless meanwhile.")]
        public float spawnDuration = 1.3f;
        [Tooltip("Dashes needed to smash it. 1 for normal skeletons, more for the boss.")]
        public int hitsToKill = 1;
        [Tooltip("Spawned when it dies (the boss drops a big gem).")]
        public Pickup dropOnDeath;

        [Header("References")]
        public Animator animator;
        public Collider hitTrigger;
        public GameObject spawnFxPrefab;
        public GameObject smashFxPrefab;

        static readonly int SpeedHash = Animator.StringToHash("Speed");
        static readonly int DieHash = Animator.StringToHash("Die");
        static readonly int TauntHash = Animator.StringToHash("Taunt");
        static readonly int HitHash = Animator.StringToHash("Hit");

        public bool IsActive => active && !dead;
        public bool IsDead => dead;

        NavMeshAgent agent;
        bool active, dead, staggered;
        float repathTimer;
        int hitsTaken;
        float lastHitTime = -10f;

        /// <summary>Hits still needed (shown on the boss).</summary>
        public int HitsLeft => Mathf.Max(0, hitsToKill - hitsTaken);

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
            agent.isStopped = true;
            if (hitTrigger != null) hitTrigger.enabled = false;
        }

        IEnumerator Start()
        {
            if (spawnFxPrefab != null) Instantiate(spawnFxPrefab, transform.position, Quaternion.identity);
            AudioManager.Play(Sfx.EnemySpawn);
            if (GameManager.Instance != null) GameManager.Instance.StateChanged += OnStateChanged;

            // face the player while rising
            var p = PlayerController.Instance;
            if (p != null)
            {
                Vector3 d = p.transform.position - transform.position; d.y = 0f;
                if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(d);
            }

            yield return new WaitForSeconds(spawnDuration);
            if (dead) yield break;
            active = true;
            if (hitTrigger != null) hitTrigger.enabled = true;
            if (agent.isOnNavMesh) agent.isStopped = false;
        }

        void OnDestroy()
        {
            if (GameManager.Instance != null) GameManager.Instance.StateChanged -= OnStateChanged;
        }

        void OnStateChanged(GameState s)
        {
            if (s != GameState.GameOver || dead) return;
            if (GameManager.Instance.Won)
            {
                Crumble(); // the player survived: every skeleton falls apart
            }
            else
            {
                StopMoving();
                animator.SetTrigger(TauntHash); // the player lost: skeletons celebrate
            }
        }

        void Update()
        {
            if (!active || dead || staggered) return;
            var gm = GameManager.Instance;
            var player = PlayerController.Instance;
            if (gm == null || player == null || !gm.IsPlaying)
            {
                if (agent.isOnNavMesh) agent.isStopped = true;
                animator.SetFloat(SpeedHash, 0f);
                return;
            }

            agent.speed = Mathf.Lerp(minSpeed, maxSpeed, gm.Difficulty) * speedMultiplier;
            if (agent.isOnNavMesh)
            {
                agent.isStopped = false;
                repathTimer -= Time.deltaTime;
                if (repathTimer <= 0f)
                {
                    repathTimer = 0.2f; // re-plan 5x per second, cheap and good enough
                    agent.SetDestination(player.transform.position);
                }
            }
            animator.SetFloat(SpeedHash, agent.velocity.magnitude); // metres per second drives idle/walk/run blend
        }

        void OnTriggerStay(Collider other)
        {
            if (!active || dead || staggered) return;
            var player = other.GetComponentInParent<PlayerController>();
            if (player == null || player.IsDead) return;

            if (player.SmashesOnContact) Smash(player.transform.position);
            else player.TakeHit(transform.position);
        }

        /// <summary>Hit by a dash (or a raging player).</summary>
        public void Smash(Vector3 fromPosition)
        {
            if (dead) return;
            // one hit per dash: the trigger fires every physics step while we overlap
            if (Time.time - lastHitTime < 0.5f) return;
            lastHitTime = Time.time;
            hitsTaken++;
            if (hitsTaken < hitsToKill)
            {
                AudioManager.Play(Sfx.Smash);
                if (smashFxPrefab != null) Instantiate(smashFxPrefab, transform.position + Vector3.up * 1.5f, Quaternion.identity);
                if (IsoCameraFollow.Instance != null) IsoCameraFollow.Instance.Shake(0.3f, 0.2f);
                if (GameManager.Instance != null)
                    GameManager.Instance.ShowPopup(HitsLeft == 1 ? "1 MORE!" : $"{HitsLeft} MORE!", transform.position + Vector3.up, new Color(1f, 0.55f, 0.3f));
                StartCoroutine(Stagger(fromPosition));
                return;
            }
            if (GameManager.Instance != null) GameManager.Instance.AddSmash(smashScore, transform.position);
            if (dropOnDeath != null) Instantiate(dropOnDeath, transform.position, Quaternion.identity);
            AudioManager.Play(Sfx.Smash);
            if (IsoCameraFollow.Instance != null) IsoCameraFollow.Instance.Shake(0.2f, 0.15f);
            Crumble();
        }

        /// <summary>Survived a hit: knocked back and dazed for a moment (harmless while staggered).</summary>
        IEnumerator Stagger(Vector3 from)
        {
            staggered = true;
            animator.SetTrigger(HitHash);
            Vector3 away = transform.position - from; away.y = 0f;
            away = away.sqrMagnitude > 0.01f ? away.normalized : -transform.forward;
            if (agent.isOnNavMesh) agent.isStopped = true;
            for (float t = 0f; t < 0.3f; t += Time.deltaTime)
            {
                if (agent.isOnNavMesh) agent.Move(away * 7f * Time.deltaTime);
                yield return null;
            }
            yield return new WaitForSeconds(0.5f);
            staggered = false;
            if (!dead && agent.isOnNavMesh) agent.isStopped = false;
        }

        void Crumble()
        {
            if (dead) return;
            dead = true;
            StopMoving();
            if (hitTrigger != null) hitTrigger.enabled = false;
            if (smashFxPrefab != null) Instantiate(smashFxPrefab, transform.position + Vector3.up, Quaternion.identity);
            animator.SetTrigger(DieHash);
            StartCoroutine(SinkAndDestroy());
        }

        void StopMoving()
        {
            if (agent != null && agent.enabled && agent.isOnNavMesh) agent.isStopped = true;
            if (agent != null) agent.enabled = false;
            animator.SetFloat(SpeedHash, 0f);
        }

        IEnumerator SinkAndDestroy()
        {
            yield return new WaitForSeconds(1.6f);
            float t = 0f;
            Vector3 start = transform.position;
            while (t < 1f)
            {
                t += Time.deltaTime;
                transform.position = start + Vector3.down * (t * 1.5f); // sink into the floor
                yield return null;
            }
            Destroy(gameObject);
        }
    }
}
