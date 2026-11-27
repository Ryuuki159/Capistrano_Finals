using UnityEngine;

namespace Capistrano
{
    /// <summary>
    /// Shared projectile for Ballista arrows and thrown Health Potions.
    /// Arrow: damages EnemyHealth or the shared pool (via Targetable) on impact.
    /// Potion: heals the shared pool (+30) ONLY when it hits the Healthbar; harmless otherwise.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class Projectile : MonoBehaviour
    {
        public enum ProjectileMode { Arrow, Potion }

        /// <summary>Last potion event for the on-screen debug overlay (temporary, dev phase).</summary>
        public static string LastPotionEvent = "none yet";

        [SerializeField] private float lifetime = 6f;
        [SerializeField] private float gravityScale = 1f;
        [Header("Potion (user request: small heal radius around impact)")]
        [SerializeField] private float potionHealRadius = 2f;

        private ProjectileMode mode;
        private float damage;
        private Transform owner;
        private Rigidbody rb;
        private bool launched;

        private void Awake()
        {
            rb = GetComponent<Rigidbody>();
        }

        private void Start()
        {
            Destroy(gameObject, lifetime);
        }

        public void Init(ProjectileMode projectileMode, float damageAmount, Transform ownerTransform)
        {
            mode = projectileMode;
            damage = damageAmount;
            owner = ownerTransform;
        }

        public void Launch(Vector3 velocity)
        {
            rb.linearVelocity = velocity;
            // arrows fly straight; the potion is LOBBED with gravity (user request) so it
            // visibly arcs and lands near the Healthbar (heal radius catches the impact)
            rb.useGravity = mode == ProjectileMode.Potion;
            launched = true;
        }

        private void FixedUpdate()
        {
            if (!launched) return;
            if (rb.useGravity)
            {
                Vector3 v = rb.linearVelocity;
                v += Physics.gravity * gravityScale * Time.fixedDeltaTime;
                rb.linearVelocity = v;
            }
            // keep the arrow visually aligned with its flight path
            if (mode == ProjectileMode.Arrow && rb.linearVelocity.sqrMagnitude > 0.1f)
                transform.rotation = Quaternion.LookRotation(rb.linearVelocity);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!launched) return;

            if (owner != null && collision.transform.IsChildOf(owner.root)) return;

            EnemyHealth enemy = collision.collider.GetComponentInParent<EnemyHealth>();
            Targetable targetable = collision.collider.GetComponentInParent<Targetable>();

            switch (mode)
            {
                case ProjectileMode.Arrow:
                    if (enemy != null && enemy.transform.root != transform.root)
                    {
                        enemy.TakeDamage(damage);
                        Destroy(gameObject);
                        return;
                    }
                    if (targetable != null)
                    {
                        HealthSystem health = targetable.Health != null ? targetable.Health : FindFirstObjectByType<HealthSystem>();
                        health?.Damage(damage, targetable);

                        // enemy arrow shoves the Healthbar back by 9 (user request)
                        if (targetable.TargetKind == Targetable.Kind.Healthbar)
                        {
                            HealthbarEntity bar = targetable.GetComponent<HealthbarEntity>();
                            if (bar != null)
                            {
                                Vector3 shove = rb.linearVelocity;
                                shove.y = 0f;
                                if (shove.sqrMagnitude > 0.001f) bar.ApplyKnockback(shove.normalized, 9f);
                            }
                        }
                        Destroy(gameObject);
                        return;
                    }
                    Destroy(gameObject); // hit floor/wall — arrow is gone
                    break;

                case ProjectileMode.Potion:
                    // small heal radius: if the impact lands near the HEALTHBAR, heal the shared pool
                    Vector3 impact = collision.GetContact(0).point;
                    Collider[] nearby = Physics.OverlapSphere(impact, potionHealRadius, ~0, QueryTriggerInteraction.Ignore);
                    bool healed = false;
                    foreach (Collider nearbyCol in nearby)
                    {
                        Targetable nearbyTarget = nearbyCol.GetComponentInParent<Targetable>();
                        if (nearbyTarget != null && nearbyTarget.TargetKind == Targetable.Kind.Healthbar)
                        {
                            HealthSystem health = nearbyTarget.Health != null ? nearbyTarget.Health : FindFirstObjectByType<HealthSystem>();
                            health?.Heal(PotionController.HealAmount); // heals shared pool, no damage
                            healed = true;
                            break;
                        }
                    }
                    Debug.Log($"[Capistrano][Runtime] potion impact at {impact} — Healthbar in radius: {healed}");
                    LastPotionEvent = healed ? "impact → HEALED +50" : "impact → missed the Healthbar";
                    Destroy(gameObject); // shatters (wasted if it missed the Healthbar entirely)
                    break;
            }
        }
    }
}
