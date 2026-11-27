using UnityEngine;
using TMPro;
using UnityEngine.UI;

namespace Capistrano
{
    /// <summary>
    /// HUD (§2): displays ONLY three elements — Stamina, 3-slot held-item inventory,
    /// and the coin counter (X/20). Bound by ProjectBootstrap.
    /// </summary>
    public class HUDController : MonoBehaviour
    {
        [Header("Stamina (element 1)")]
        // UI wiring is done at RUNTIME by RuntimeUIBuilder — fields are public by design.
        public Image staminaFill;

        [Header("Inventory (element 2)")]
        public Image[] slotBackgrounds = new Image[3];   // highlighted for held slot
        public TMP_Text[] slotLabels = new TMP_Text[3]; // "Sword 7" etc.
        public Image[] slotIcons = new Image[3];        // item icons (rendered from the models)
        public Sprite swordIcon;
        public Sprite bowIcon;
        public Sprite potionIcon;
        public TMP_Text hpText;                         // shared HP readout, red (user request)

        [Header("Coins (element 3)")]
        public TMP_Text coinText;

        [SerializeField] private Color heldSlotColor = new Color(0.95f, 0.8f, 0.3f, 0.9f);
        [SerializeField] private Color emptySlotColor = new Color(0f, 0f, 0f, 0.55f);
        [SerializeField] private Color filledSlotColor = new Color(0.15f, 0.15f, 0.15f, 0.75f);

        private StaminaSystem staminaSource;
        private HealthSystem healthSource;

        private void Start()
        {
            InventorySystem inventory = FindFirstObjectByType<InventorySystem>();
            if (inventory != null)
            {
                inventory.OnInventoryChanged += RefreshInventory;
                RefreshInventory();
            }

            staminaSource = FindFirstObjectByType<StaminaSystem>();
            if (staminaSource != null)
            {
                staminaSource.OnStaminaChanged += ratio =>
                {
                    if (staminaFill != null) staminaFill.fillAmount = ratio;
                };
                if (staminaFill != null) staminaFill.fillAmount = staminaSource.Ratio;
            }

            healthSource = FindFirstObjectByType<HealthSystem>();

            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnCoinsChanged += coins =>
                {
                    if (coinText != null) coinText.text = $"{coins} / {GameManager.TotalCoins}";
                };
                if (coinText != null) coinText.text = $"{GameManager.Instance.CoinsCollected} / {GameManager.TotalCoins}";
            }

            int boundSlots = 0;
            if (slotBackgrounds != null) foreach (var s in slotBackgrounds) if (s != null) boundSlots++;
            Debug.Log($"[Capistrano][Runtime] HUD bound: staminaFill={(staminaFill != null)} staminaSource={(staminaSource != null)} slots={boundSlots}/3 coinText={(coinText != null)} hpText={(hpText != null)}");
        }

        // poll the stamina and shared-HP values — the TMP text is only reassigned when the
        // value actually changes (per-frame SetText forces a mesh rebuild and caused lag)
        private int lastHpShown = -1;

        private void Update()
        {
            if (staminaSource != null && staminaFill != null)
            {
                float ratio = staminaSource.Ratio;
                staminaFill.fillAmount = ratio;
                // belt & suspenders: ALSO drive the fill's width by anchors, so the bar
                // visually reflects the value even if Filled-image rendering misbehaves
                staminaFill.rectTransform.anchorMax = new Vector2(ratio, 1f);
                staminaFill.rectTransform.offsetMax = new Vector2(-3f, -3f);
            }

            if (healthSource != null && hpText != null)
            {
                int hp = Mathf.CeilToInt(healthSource.CurrentHealth);
                if (hp != lastHpShown)
                {
                    lastHpShown = hp;
                    hpText.text = $"{hp} / {Mathf.CeilToInt(healthSource.MaxHealth)}";
                }
            }
        }

        private void RefreshInventory()
        {
            InventorySystem inventory = FindFirstObjectByType<InventorySystem>();
            if (inventory == null) return;

            for (int i = 0; i < InventorySystem.SlotCount; i++)
            {
                InventorySystem.HeldItem item = inventory.Slots[i];

                if (slotLabels != null && i < slotLabels.Length && slotLabels[i] != null)
                    slotLabels[i].text = item != null ? $"{item.Stats.Name} {item.DurabilityRemaining}" : "";

                if (slotBackgrounds != null && i < slotBackgrounds.Length && slotBackgrounds[i] != null)
                {
                    slotBackgrounds[i].color = i == inventory.HeldIndex
                        ? heldSlotColor
                        : (item != null ? filledSlotColor : emptySlotColor);
                }

                if (slotIcons != null && i < slotIcons.Length && slotIcons[i] != null)
                {
                    if (item == null)
                    {
                        slotIcons[i].enabled = false;
                    }
                    else
                    {
                        slotIcons[i].enabled = true;
                        slotIcons[i].sprite = SpriteFor(item.Stats.Type);
                    }
                }
            }
        }

        private Sprite SpriteFor(ItemType type)
        {
            switch (type)
            {
                case ItemType.Sword: return swordIcon;
                case ItemType.Bow: return bowIcon;
                case ItemType.Potion: return potionIcon;
                default: return null;
            }
        }
    }
}
