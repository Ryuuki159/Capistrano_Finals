using UnityEngine;

namespace Capistrano
{
    /// <summary>
    /// Enemy_Tile (§6 + user tweak): Spawn_Limit = 1 active enemy per tile.
    /// Spawns a random enemy (Skeleton or Crossbow Ballista) immediately on game start.
    /// Deactivates while its spawned enemy is alive; once the enemy is killed, a 20 second
    /// cooldown runs before the tile reactivates and spawns again.
    /// </summary>
    public class EnemyTile : TileSpawner
    {
        [Header("Enemy_Tile settings")]
        [SerializeField] private GameObject skeletonPrefab; // Skeleton_110 (assigned by ProjectBootstrap)
        [SerializeField] private GameObject ballistaPrefab; // Generated Ballista (assigned by ProjectBootstrap)

        private const int SpawnLimit = 1;
        private int activeEnemies;
        private EnemyHealth spawnedEnemyHealth;

        protected override void Start()
        {
            SpawnRandomEnemy(); // spawn an enemy as soon as the game starts
        }

        protected override void Update()
        {
            if (spawnedEnemyHealth != null) return; // tile is deactivated while its enemy is alive

            if (onCooldown)
            {
                cooldownTimer -= Time.deltaTime;
                if (cooldownTimer <= 0f)
                {
                    onCooldown = false;
                    SpawnRandomEnemy(); // reactivated → spawn again
                }
            }
        }

        private void SpawnRandomEnemy()
        {
            if (activeEnemies >= SpawnLimit) return;

            GameObject[] options = { skeletonPrefab, ballistaPrefab };
            GameObject prefab = RandomFrom(options);
            if (prefab == null) return;

            // grounded spawn — enemies do not float or rotate
            GameObject enemy = Instantiate(prefab, transform.position + Vector3.up * 0.05f, Quaternion.identity);
            activeEnemies++;

            spawnedEnemyHealth = enemy.GetComponent<EnemyHealth>();
            if (spawnedEnemyHealth != null)
            {
                spawnedEnemyHealth.OnDeath += HandleEnemyDeath;
            }
            else
            {
                // safety: treat as alive until destroyed
                StartCoroutine(TrackLifetime(enemy));
            }
        }

        private System.Collections.IEnumerator TrackLifetime(GameObject enemy)
        {
            while (enemy != null) yield return null;
            HandleEnemyDeath(null);
        }

        private void HandleEnemyDeath(EnemyHealth _)
        {
            activeEnemies = Mathf.Max(0, activeEnemies - 1);
            spawnedEnemyHealth = null;
            onCooldown = true;               // enter 20-second cooldown...
            cooldownTimer = cooldownSeconds; // ...before reactivating and spawning again
        }
    }
}
