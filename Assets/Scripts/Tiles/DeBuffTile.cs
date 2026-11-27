using UnityEngine;

namespace Capistrano
{
    /// <summary>
    /// De_Buff_Tile (§6): spawns a random buff/debuff pickup, and occasionally spawns a
    /// Health Potion. Only 1 item at a time, with a 20-second cooldown before spawning again.
    /// </summary>
    public class DeBuffTile : TileSpawner
    {
        [Header("De_Buff_Tile settings")]
        [SerializeField] private GameObject buffPrefab; // Question_Up (assigned by ProjectBootstrap)
        [SerializeField] private GameObject potionPrefab; // HandlePotion.024 (assigned by ProjectBootstrap)
        [SerializeField, Range(0f, 1f)] private float potionChance = 0.2f;

        private GameObject currentItem;

        protected override void InitialSpawn() => SpawnItem();

        protected override void SpawnNow() => SpawnItem();

        private void SpawnItem()
        {
            if (currentItem != null) return; // only 1 item at a time
            GameObject prefab = Random.value < potionChance ? potionPrefab : buffPrefab;
            Pickup pickup = SpawnWithPickup<Pickup>(prefab);
            currentItem = pickup != null ? pickup.gameObject : null;

            if (pickup != null)
                pickup.OnCollected += HandleCollected;
        }

        private void HandleCollected(Pickup _)
        {
            currentItem = null;
            StartCooldown(); // 20 s, then spawn again
        }
    }
}
