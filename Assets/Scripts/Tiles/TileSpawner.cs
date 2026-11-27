using System;
using UnityEngine;

namespace Capistrano
{
    /// <summary>
    /// Base for all spawning floor tiles (§6). Spawns pickup/enemy prefabs above the tile,
    /// hooks collection/death, and handles cooldowns.
    /// </summary>
    public abstract class TileSpawner : MonoBehaviour
    {
        [Header("Common")]
        [SerializeField] protected float spawnHeight = 1f;
        [SerializeField] protected float cooldownSeconds = 20f;

        protected float cooldownTimer;
        protected bool onCooldown;

        protected virtual void Start()
        {
            InitialSpawn();
        }

        protected virtual void Update()
        {
            if (!onCooldown) return;
            cooldownTimer -= Time.deltaTime;
            if (cooldownTimer <= 0f)
            {
                onCooldown = false;
                SpawnNow(); // cooldown finished → spawn again
            }
        }

        /// <summary>First spawn when the tile activates.</summary>
        protected virtual void InitialSpawn() { }

        /// <summary>Immediate spawn — called on activation and after each cooldown.</summary>
        protected virtual void SpawnNow() { }

        protected void StartCooldown()
        {
            onCooldown = true;
            cooldownTimer = cooldownSeconds;
        }

        protected GameObject Spawn(GameObject prefab)
        {
            if (prefab == null) return null;
            Vector3 pos = transform.position + Vector3.up * spawnHeight;
            GameObject go = Instantiate(prefab, pos, Quaternion.identity);
            if (go.GetComponent<PickupFloatSpin>() == null) go.AddComponent<PickupFloatSpin>();
            return go;
        }

        protected T SpawnWithPickup<T>(GameObject prefab) where T : Pickup
        {
            GameObject go = Spawn(prefab);
            T pickup = go != null ? go.GetComponent<T>() : null;
            return pickup;
        }

        protected GameObject RandomFrom(GameObject[] options)
        {
            if (options == null || options.Length == 0) return null;
            return options[UnityEngine.Random.Range(0, options.Length)];
        }
    }
}
