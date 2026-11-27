using UnityEngine;

namespace Capistrano
{
    /// <summary>
    /// Weapon_Tile (§6): spawns a random weapon (Sword or Bow) that floats and rotates.
    /// Does not spawn a new weapon while its current one is uncollected; after pickup,
    /// waits 20 seconds before spawning a new one.
    /// </summary>
    public class WeaponTile : TileSpawner
    {
        [Header("Weapon_Tile settings")]
        [SerializeField] private GameObject swordPrefab; // SwordPickup (assigned by ProjectBootstrap)
        [SerializeField] private GameObject bowPrefab;   // BowPickup (assigned by ProjectBootstrap)

        private GameObject currentWeapon;

        protected override void InitialSpawn() => SpawnRandomWeapon();

        protected override void SpawnNow() => SpawnRandomWeapon();

        private void SpawnRandomWeapon()
        {
            if (currentWeapon != null) return; // still uncollected → no new spawn
            GameObject prefab = RandomFrom(new[] { swordPrefab, bowPrefab });
            Pickup pickup = SpawnWithPickup<Pickup>(prefab);
            currentWeapon = pickup != null ? pickup.gameObject : null;

            if (pickup != null)
                pickup.OnCollected += HandleCollected;
        }

        private void HandleCollected(Pickup _)
        {
            currentWeapon = null;
            StartCooldown(); // 20 s, then base Update calls SpawnNow()
        }
    }
}
