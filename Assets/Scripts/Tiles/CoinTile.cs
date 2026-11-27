using UnityEngine;

namespace Capistrano
{
    /// <summary>
    /// Coin_Tile (§6): spawns exactly 1 coin and NEVER respawns. 20 coins total in the stage
    /// (enforced by placing 20 tiles in the scene).
    /// </summary>
    [DisallowMultipleComponent]
    public class CoinTile : MonoBehaviour
    {
        [SerializeField] private GameObject coinPrefab; // Coin_Gold_Base (assigned by ProjectBootstrap)
        [SerializeField] private float spawnHeight = 1f;

        private bool spawned;

        private void Start()
        {
            if (spawned || coinPrefab == null) return;
            spawned = true; // never respawn
            Vector3 pos = transform.position + Vector3.up * spawnHeight;
            Instantiate(coinPrefab, pos, Quaternion.identity);
        }
    }
}
