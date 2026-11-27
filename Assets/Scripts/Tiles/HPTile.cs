using UnityEngine;

namespace Capistrano
{
    /// <summary>
    /// HP_Tile (user-added white tile): spawns a Health Potion pickup on start; after the
    /// potion is collected, a 20 s cooldown runs before a new one spawns.
    /// </summary>
    public class HPTile : MonoBehaviour
    {
        [SerializeField] private GameObject potionPrefab; // HandlePotion.024 (assigned by ProjectBootstrap)
        [SerializeField] private float spawnHeight = 1f;
        [SerializeField] private float respawnSeconds = 20f;

        private GameObject currentPotion;
        private bool onCooldown;
        private float cooldownTimer;

        private void Start()
        {
            SpawnPotion();
        }

        private void Update()
        {
            if (currentPotion != null) return;
            if (!onCooldown) return;

            cooldownTimer -= Time.deltaTime;
            if (cooldownTimer <= 0f)
            {
                onCooldown = false;
                SpawnPotion();
            }
        }

        private void SpawnPotion()
        {
            if (potionPrefab == null) return;

            currentPotion = Instantiate(potionPrefab, transform.position + Vector3.up * spawnHeight, Quaternion.identity);

            Pickup pickup = currentPotion.GetComponent<Pickup>();
            if (pickup != null)
            {
                pickup.OnCollected += _ =>
                {
                    currentPotion = null;
                    onCooldown = true;
                    cooldownTimer = respawnSeconds;
                };
            }
        }
    }
}
