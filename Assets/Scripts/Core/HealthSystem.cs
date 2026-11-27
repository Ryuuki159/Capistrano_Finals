using System;
using UnityEngine;

namespace Capistrano
{
    /// <summary>
    /// THE shared health pool (§3): Player and Healthbar entity share the SAME pool.
    /// Default/max 100 HP (locked decision 2026-11-22).
    /// Every damage source (Player weapon hit on Healthbar, Skeleton contact, Ballista arrow)
    /// drains this pool. Potion on the Healthbar heals it (+30, no side damage).
    /// Invulnerability is checked per damaged entity (Player or Healthbar).
    /// Game Over when the pool reaches 0.
    /// </summary>
    public class HealthSystem : MonoBehaviour
    {
        [SerializeField] private float maxHealth = 100f;
        [SerializeField] private float currentHealth = 100f;

        [Header("Wiring (assigned by ProjectBootstrap)")]
        [SerializeField] private Targetable playerTarget;
        [SerializeField] private Targetable healthbarTarget;

        public float MaxHealth => maxHealth;
        public float CurrentHealth => currentHealth;
        public float Fraction => maxHealth <= 0f ? 0f : Mathf.Clamp01(currentHealth / maxHealth);

        /// <summary>(current, max)</summary>
        public event Action<float, float> OnHealthChanged;
        public event Action OnDepleted;

        private void Awake()
        {
            currentHealth = maxHealth;
        }

        public void SetTargets(Targetable player, Targetable healthbar)
        {
            playerTarget = player;
            healthbarTarget = healthbar;
        }

        /// <summary>
        /// Damage the shared pool. <paramref name="victim"/> is the entity that took the hit
        /// (Player or Healthbar) — used for the per-entity Invulnerable check.
        /// </summary>
        public void Damage(float amount, Targetable victim)
        {
            if (amount <= 0f || currentHealth <= 0f) return;
            if (GameManager.Instance != null && GameManager.Instance.State != GameManager.GameState.Playing) return;

            if (victim != null && victim.Effects != null && victim.Effects.IsInvulnerable)
                return; // chosen target is immune to all damage for the buff duration

            currentHealth = Mathf.Max(0f, currentHealth - amount);
            OnHealthChanged?.Invoke(currentHealth, maxHealth);
            if (currentHealth <= 0f)
            {
                OnDepleted?.Invoke();
                if (GameManager.Instance != null) GameManager.Instance.Lose(); // Healthbar 0 HP => GAME OVER
            }
        }

        /// <summary>Heal the shared pool (Health Potion on the Healthbar, +30 by default).</summary>
        public void Heal(float amount)
        {
            if (amount <= 0f || currentHealth <= 0f) return;
            if (currentHealth >= maxHealth) return;

            currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
            Debug.Log($"[Capistrano][Runtime] HEALED +{amount:0} → {currentHealth:0}/{maxHealth:0}");
            OnHealthChanged?.Invoke(currentHealth, maxHealth);
        }
    }
}
