using System;
using UnityEngine;

namespace Capistrano
{
    /// <summary>
    /// Separate enemy HP (locked decision 2026-11-22): Skeleton 40, Ballista 60.
    /// Dying notifies the spawning Enemy_Tile so it can start its 20 s cooldown (§6).
    /// </summary>
    public class EnemyHealth : MonoBehaviour
    {
        [SerializeField] private float maxHealth = 40f;
        [SerializeField] private float currentHealth;

        public float MaxHealth => maxHealth;
        public float CurrentHealth => currentHealth;
        public bool IsDead { get; private set; }

        public event Action<EnemyHealth> OnDeath;
        public event Action<EnemyHealth> OnDamaged;

        private void Awake() => currentHealth = maxHealth;

        public void SetMaxHealth(float value)
        {
            maxHealth = value;
            currentHealth = maxHealth;
        }

        public void TakeDamage(float amount)
        {
            if (IsDead || amount <= 0f) return;
            currentHealth -= amount;
            OnDamaged?.Invoke(this); // e.g., skeletons stagger for 0.5 s when hit (user request)
            if (currentHealth <= 0f)
            {
                currentHealth = 0f;
                IsDead = true;
                OnDeath?.Invoke(this);
            }
        }
    }
}
