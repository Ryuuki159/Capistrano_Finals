using System;
using UnityEngine;

namespace Capistrano
{
    /// <summary>
    /// Pickup trigger (§6): routes contact with the Player to coins, held items (3-slot
    /// inventory) or buffs. Fires OnCollected so the spawning tile can start its cooldown.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class Pickup : MonoBehaviour
    {
        public enum Kind { Coin, Sword, Bow, Potion, Buff }

        [SerializeField] private Kind kind = Kind.Coin;

        public Kind PickupKind => kind;

        /// <summary>Raised when the item is actually consumed by the player.</summary>
        public event Action<Pickup> OnCollected;

        private bool consumed;

        public void SetKind(Kind value) => kind = value;

        private void OnTriggerEnter(Collider other)
        {
            if (consumed) return;
            if (!other.CompareTag("Player")) return;
            if (GameManager.Instance == null || GameManager.Instance.State != GameManager.GameState.Playing) return;

            InventorySystem inventory = other.GetComponent<InventorySystem>();
            if (inventory == null) inventory = other.GetComponentInParent<InventorySystem>();
            if (inventory == null) return;

            switch (kind)
            {
                case Kind.Coin:
                    GameManager.Instance.AddCoin(); // HUD coin counter (§2)
                    consumed = true;
                    FireCollected();
                    Destroy(gameObject);
                    break;

                case Kind.Sword:
                case Kind.Bow:
                case Kind.Potion:
                    ItemType itemType = kind == Kind.Sword ? ItemType.Sword
                                      : kind == Kind.Bow ? ItemType.Bow
                                      : ItemType.Potion;
                    if (inventory.TryAdd(itemType)) // fails when all 3 slots are full
                    {
                        consumed = true;
                        FireCollected();
                        Destroy(gameObject);
                    }
                    break;

                case Kind.Buff:
                    BuffPickup buff = GetComponent<BuffPickup>();
                    if (buff != null) buff.Collect();
                    consumed = true;
                    FireCollected();
                    Destroy(gameObject);
                    break;
            }
        }

        private void FireCollected() => OnCollected?.Invoke(this);
    }
}
