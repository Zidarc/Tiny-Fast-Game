using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace BoneDash
{
    /// <summary>
    /// Keeps the arena busy: tops up gems, spawns skeletons faster as the round goes on,
    /// and drops the occasional heart (heal) or star (rage power-up).
    /// Difficulty comes from GameManager.Difficulty (0 at start -> 1 at the end).
    /// </summary>
    public class Spawner : MonoBehaviour
    {
        [Header("Arena (world space, centred on this object)")]
        public Vector2 halfSize = new Vector2(10.5f, 10.5f);
        public LayerMask blockingMask;          // obstacles: no spawning inside pillars/barrels
        public float minDistanceFromPlayer = 6f;

        [Header("Pickups")]
        public Pickup gemPrefab;
        public Pickup bigGemPrefab;
        public Pickup heartPrefab;
        public Pickup starPrefab;
        public int gemsOnField = 4;
        [Range(0f, 1f)] public float bigGemChance = 0.15f;
        public float heartInterval = 22f;
        public float starInterval = 28f;

        [Header("Skeletons")]
        public SkeletonEnemy normalSkeleton;
        public SkeletonEnemy fastSkeleton;
        [Tooltip("Big skeleton that needs several dashes. Spawns once at each difficulty mark.")]
        public SkeletonEnemy bossSkeleton;
        public float[] bossAtDifficulty = { 0.33f, 0.66f };
        public float spawnIntervalStart = 2.6f;
        public float spawnIntervalEnd = 0.85f;
        public int maxAliveStart = 3;
        public int maxAliveEnd = 12;
        [Range(0f, 1f)] public float fastChanceEnd = 0.35f;

        readonly List<Pickup> gems = new List<Pickup>();
        readonly List<SkeletonEnemy> skeletons = new List<SkeletonEnemy>();
        float enemyTimer = 1f, heartTimer, starTimer;
        int bossIndex;

        public int AliveSkeletons { get { skeletons.RemoveAll(s => s == null || s.IsDead); return skeletons.Count; } }

        void Start()
        {
            heartTimer = heartInterval;
            starTimer = starInterval * 0.6f;
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || !gm.IsPlaying) return;
            float d = gm.Difficulty;

            // 1) keep N gems on the field
            gems.RemoveAll(g => g == null);
            while (gems.Count < gemsOnField)
            {
                var prefab = (bigGemPrefab != null && Random.value < bigGemChance) ? bigGemPrefab : gemPrefab;
                var g = SpawnPickup(prefab, 3f);
                if (g == null) break;
                gems.Add(g);
            }

            // 2) skeletons: faster and more of them as difficulty rises
            enemyTimer -= Time.deltaTime;
            int maxAlive = Mathf.RoundToInt(Mathf.Lerp(maxAliveStart, maxAliveEnd, d));
            if (enemyTimer <= 0f && AliveSkeletons < maxAlive)
            {
                enemyTimer = Mathf.Lerp(spawnIntervalStart, spawnIntervalEnd, d);
                bool fast = fastSkeleton != null && Random.value < fastChanceEnd * d;
                SpawnSkeleton(fast ? fastSkeleton : normalSkeleton);
            }

            // 2b) boss moments
            if (bossSkeleton != null && bossIndex < bossAtDifficulty.Length && d >= bossAtDifficulty[bossIndex])
            {
                bossIndex++;
                if (SpawnSkeleton(bossSkeleton) != null) gm.SendAnnouncement("A BIG ONE! Dash it 3 times!");
            }

            // 3) rare pickups
            heartTimer -= Time.deltaTime;
            if (heartTimer <= 0f)
            {
                heartTimer = heartInterval;
                if (gm.Hearts < gm.maxHearts) SpawnPickup(heartPrefab, 4f);
            }
            starTimer -= Time.deltaTime;
            if (starTimer <= 0f)
            {
                starTimer = starInterval;
                SpawnPickup(starPrefab, 5f);
            }
        }

        Pickup SpawnPickup(Pickup prefab, float minPlayerDist)
        {
            if (prefab == null) return null;
            if (!TryFindPoint(minPlayerDist, out Vector3 p)) return null;
            return Instantiate(prefab, p, Quaternion.identity);
        }

        public SkeletonEnemy SpawnSkeleton(SkeletonEnemy prefab)
        {
            if (prefab == null) return null;
            if (!TryFindPoint(minDistanceFromPlayer, out Vector3 p)) return null;
            var s = Instantiate(prefab, p, Quaternion.identity);
            skeletons.Add(s);
            return s;
        }

        /// <summary>Random walkable point inside the arena, away from obstacles and the player.</summary>
        public bool TryFindPoint(float minPlayerDist, out Vector3 point)
        {
            Vector3 c = transform.position;
            var player = PlayerController.Instance;
            for (int i = 0; i < 40; i++)
            {
                Vector3 p = c + new Vector3(Random.Range(-halfSize.x, halfSize.x), 0f, Random.Range(-halfSize.y, halfSize.y));
                if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 1.5f, NavMesh.AllAreas)) continue;
                p = hit.position;
                if (p.y > 0.3f) continue; // skip NavMesh on top of crates/barrels
                if (Physics.CheckSphere(p + Vector3.up, 0.9f, blockingMask, QueryTriggerInteraction.Ignore)) continue;
                if (player != null && Vector3.Distance(p, player.transform.position) < minPlayerDist) continue;
                point = p;
                return true;
            }
            point = c;
            return false;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(transform.position, new Vector3(halfSize.x * 2f, 0.1f, halfSize.y * 2f));
        }
    }
}
