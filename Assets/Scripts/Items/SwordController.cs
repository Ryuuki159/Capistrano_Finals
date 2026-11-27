using UnityEngine;

namespace Capistrano
{
    /// <summary>
    /// Sword (§3, §5): melee hit in front of the camera, 15 damage (× buff multiplier).
    /// Hitting the Healthbar damages the SHARED health and knocks the Healthbar back.
    /// Hitting an enemy damages the enemy's own HP (Skeleton 40 / Ballista 60).
    /// </summary>
    public class SwordController : MonoBehaviour
    {
        [SerializeField] private Camera viewCamera;
        [SerializeField] private float reach = 2.6f;
        [SerializeField] private float swingRadius = 0.65f;
        [SerializeField] private float cooldown = 0.55f;
        [SerializeField] private float knockbackForce = 4f;

        private StatusEffectSystem effects;
        private HeldItemAnimator heldAnim;
        private float nextUse;

        private void Awake()
        {
            effects = GetComponent<StatusEffectSystem>();
            heldAnim = GetComponent<HeldItemAnimator>();
        }

        public bool Execute(ItemStats stats)
        {
            // no swing (and no durability use) while the swing animation is playing (user request)
            if (heldAnim != null && heldAnim.IsPlaying) return false;
            if (Time.time < nextUse || viewCamera == null) return false;
            nextUse = Time.time + cooldown;
            if (heldAnim != null) heldAnim.Play("Swing");

            float damage = stats.Damage * (effects != null ? effects.DamageMultiplier : 1f);
            Vector3 origin = viewCamera.transform.position;
            Vector3 direction = viewCamera.transform.forward;

            RaycastHit[] hits = Physics.SphereCastAll(origin, swingRadius, direction, reach, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            foreach (RaycastHit hit in hits)
            {
                if (hit.collider.transform.IsChildOf(transform)) continue; // skip self

                EnemyHealth enemy = hit.collider.GetComponentInParent<EnemyHealth>();
                if (enemy != null) { enemy.TakeDamage(damage); return true; }

                Targetable targetable = hit.collider.GetComponentInParent<Targetable>();
                if (targetable != null && targetable.TargetKind == Targetable.Kind.Healthbar)
                {
                    HealthSystem health = targetable.Health != null ? targetable.Health : FindFirstObjectByType<HealthSystem>();
                    health?.Damage(damage, targetable); // shared pool
                    HealthbarEntity bar = targetable.GetComponent<HealthbarEntity>();
                    bar?.ApplyKnockback(direction, knockbackForce); // knock the Healthbar back
                    return true;
                }
            }

            return true; // the swing itself happened — durability is still consumed
        }
    }
}
