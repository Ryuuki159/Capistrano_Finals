using UnityEngine;

namespace Capistrano
{
    /// <summary>
    /// Buff/debuff pickup (§7). Applies to ONLY ONE target — PLAYER or HEALTHBAR — chosen by
    /// a 50/50 roll. Aggro_Change is the exception (locked decision): no roll, all enemies
    /// simply change target to the Healthbar for 20 s.
    /// A short notification shows the buff name, duration, and the single entity it applied to.
    /// </summary>
    public class BuffPickup : MonoBehaviour
    {
        [Header("Notification UI (assigned by ProjectBootstrap)")]
        [SerializeField] private BuffNotificationUI notification;

        public void Collect()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null) return;

            if (notification == null)
                notification = Object.FindFirstObjectByType<BuffNotificationUI>();

            // Equal chance across the 6 buff/debuff types (§7) — UnityEngine.Random keeps
            // rolls uncorrelated between pickups (user report: rolls never reached the Player)
            int roll = UnityEngine.Random.Range(0, 6);
            switch (roll)
            {
                case 0: ApplyToRandomTarget(gm, StatusEffectSystem.EffectType.Speed_Amp); break;
                case 1: ApplyToRandomTarget(gm, StatusEffectSystem.EffectType.Speed_Dwn); break;
                case 2: ApplyToRandomTarget(gm, StatusEffectSystem.EffectType.Damage_Amp); break;
                case 3:
                    ApplyToRandomTarget(gm, StatusEffectSystem.EffectType.Damage_Dwn);
                    Debug.Log("[Capistrano][Runtime] buff rolled: Damage_Dwn");
                    break;
                case 4:
                    // Aggro_Change (20 s): enemies target the HEALTHBAR instead of the PLAYER.
                    gm.SetAggroChange(20f);
                    if (notification != null)
                        notification.Announce("Aggro Change", 20f, "ALL ENEMIES");
                    break;
                case 5:
                    // Invulnerable (10 s): applies to BOTH targets (user decision 2026-11-22,
                    // overriding the 50/50 roll for this buff only)
                    float invulnDuration = StatusEffectSystem.DefaultDurations[StatusEffectSystem.EffectType.Invulnerable];
                    if (gm.PlayerEffects != null)
                        gm.PlayerEffects.Apply(StatusEffectSystem.EffectType.Invulnerable, invulnDuration);
                    if (gm.HealthbarEffects != null)
                        gm.HealthbarEffects.Apply(StatusEffectSystem.EffectType.Invulnerable, invulnDuration);
                    if (notification != null)
                        notification.Announce("Invulnerable", invulnDuration, "PLAYER + HEALTHBAR");
                    break;
            }
        }

        private void ApplyToRandomTarget(GameManager gm, StatusEffectSystem.EffectType type)
        {
            // 50/50 — there is NO "BOTH" target option (§7).
            // UnityEngine.Random is used (globally advanced) — per-instance System.Random
            // instances created in the same tick shared seeds, so rolls were correlated and
            // buffs kept landing on the same target (user report).
            bool toPlayer = UnityEngine.Random.value < 0.5f;
            StatusEffectSystem effects = toPlayer ? gm.PlayerEffects : gm.HealthbarEffects;
            string targetName = toPlayer ? "PLAYER" : "HEALTHBAR";
            float duration = StatusEffectSystem.DefaultDurations[type];

            // guarantee the buff ALWAYS applies — if the chosen entity's system is missing
            // (registration failure), fall back to the other one and log it loudly
            if (effects == null)
            {
                Debug.LogError($"[Capistrano][Runtime] {(toPlayer ? "PlayerEffects" : "HealthbarEffects")} missing — buff redirected");
                effects = toPlayer ? gm.HealthbarEffects : gm.PlayerEffects;
                targetName = toPlayer ? "HEALTHBAR (fallback)" : "PLAYER (fallback)";
            }

            if (effects != null) effects.Apply(type, duration);

            Debug.Log($"[Capistrano][Runtime] buff {type} → {targetName}");
            if (notification != null)
                notification.Announce(type.ToString().Replace('_', ' '), duration, targetName);
        }
    }
}
