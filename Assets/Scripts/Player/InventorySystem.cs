using System;
using UnityEngine;

namespace Capistrano
{
    public enum ItemType { Sword, Bow, Potion }

    /// <summary>
    /// Item stats (§5), format [Name] | Durability | Damage.
    /// Each USE reduces durability by 1. Locked decisions: Bow durability 7, potion heals 30.
    /// </summary>
    [Serializable]
    public struct ItemStats
    {
        public ItemType Type;
        public string Name;
        public int Durability;
        public int Damage;

        public static ItemStats Get(ItemType type)
        {
            switch (type)
            {
                case ItemType.Sword: return new ItemStats { Type = type, Name = "Sword", Durability = 10, Damage = 15 };
                case ItemType.Bow: return new ItemStats { Type = type, Name = "Bow", Durability = 8, Damage = 10 };
                case ItemType.Potion: return new ItemStats { Type = type, Name = "Potion", Durability = 1, Damage = 0 };
                default: return default;
            }
        }
    }

    /// <summary>
    /// Strictly 3 slots for held items (§2). Add/swap/use; durability decrements per use;
    /// the item is removed from the slot at 0 durability.
    /// </summary>
    public class InventorySystem : MonoBehaviour
    {
        public const int SlotCount = 3;

        [Serializable]
        public class HeldItem
        {
            public ItemStats Stats;
            public int DurabilityRemaining;
        }

        [Header("Held item visuals (assigned by ProjectBootstrap)")]
        [SerializeField] private GameObject swordVisual;
        [SerializeField] private GameObject bowVisual;
        [SerializeField] private GameObject potionVisual;

        [Header("Weapon behaviour (same GameObject)")]
        [SerializeField] private SwordController sword;
        [SerializeField] private BowController bow;
        [SerializeField] private PotionController potion;

        private readonly HeldItem[] slots = new HeldItem[SlotCount];
        private int heldIndex;

        public HeldItem[] Slots => slots;
        public int HeldIndex => heldIndex;
        public HeldItem Held => slots[heldIndex];

        public event Action OnInventoryChanged;

        private void Awake()
        {
            if (sword == null) sword = GetComponent<SwordController>();
            if (bow == null) bow = GetComponent<BowController>();
            if (potion == null) potion = GetComponent<PotionController>();
        }

        private void Start() => OnInventoryChanged?.Invoke();

        /// <summary>Try to add an item to the first empty slot. Returns false when all 3 slots are full.</summary>
        public bool TryAdd(ItemType type)
        {
            for (int i = 0; i < SlotCount; i++)
            {
                if (slots[i] != null) continue;
                slots[i] = new HeldItem
                {
                    Stats = ItemStats.Get(type),
                    DurabilityRemaining = ItemStats.Get(type).Durability
                };
                SelectSlot(i);
                OnInventoryChanged?.Invoke();
                return true;
            }
            return false; // strictly 3 slots — item stays on its tile
        }

        public void SelectSlot(int index)
        {
            index = Mathf.Clamp(index, 0, SlotCount - 1);
            if (heldIndex == index) { UpdateVisuals(); return; }
            heldIndex = index;
            UpdateVisuals();
            OnInventoryChanged?.Invoke();
        }

        public void CycleSlot(int direction)
        {
            heldIndex = (heldIndex + direction + SlotCount) % SlotCount;
            UpdateVisuals();
            OnInventoryChanged?.Invoke();
        }

        /// <summary>Attack/Use button: executes the held item's behaviour; durability is consumed
        /// ONLY when the weapon actually performed its attack (gated clicks cost nothing — user request).</summary>
        public void UseHeld()
        {
            HeldItem held = slots[heldIndex];
            if (held == null) return;
            if (GameManager.Instance != null && GameManager.Instance.State != GameManager.GameState.Playing) return;

            bool used = false;
            switch (held.Stats.Type)
            {
                case ItemType.Sword: used = sword.Execute(held.Stats); break;
                case ItemType.Bow: used = bow.Execute(held.Stats); break;
                case ItemType.Potion: used = potion.Execute(held.Stats); break;
            }

            if (!used) return; // attack was gated (animation/cooldown) — no durability loss

            held.DurabilityRemaining--; // each use reduces durability by 1
            if (held.DurabilityRemaining <= 0)
                slots[heldIndex] = null; // item is gone at 0 durability

            UpdateVisuals();
            OnInventoryChanged?.Invoke();
        }

        /// <summary>Drops the currently held item — it is removed from the inventory and lost (user request, "G").</summary>
        public void DropHeld()
        {
            HeldItem held = slots[heldIndex];
            if (held == null) return;

            Debug.Log($"[Capistrano][Runtime] dropped {held.Stats.Name} ({held.DurabilityRemaining} durability left)");
            slots[heldIndex] = null;

            UpdateVisuals();
            OnInventoryChanged?.Invoke();
        }

        private void UpdateVisuals()
        {
            HeldItem held = slots[heldIndex];
            ItemType type = held != null ? held.Stats.Type : (ItemType)(-1);
            if (swordVisual != null) swordVisual.SetActive(type == ItemType.Sword);
            if (bowVisual != null) bowVisual.SetActive(type == ItemType.Bow);
            if (potionVisual != null) potionVisual.SetActive(type == ItemType.Potion);
        }
    }
}
