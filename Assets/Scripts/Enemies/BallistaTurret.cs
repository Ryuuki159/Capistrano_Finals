using UnityEngine;

namespace Capistrano
{
    /// <summary>
    /// Crossbow Ballista (§4 + user tweaks): stays grounded in place (no floating/spinning),
    /// SLOWLY rotates to ALWAYS point at its current target, and shoots a visible arrow at it
    /// every 6 seconds. Target switches to the Healthbar during Aggro_Change.
    /// Own HP: 60 (locked decision).
    /// </summary>
    [RequireComponent(typeof(EnemyHealth))]
    public class BallistaTurret : MonoBehaviour
    {
        [SerializeField] private float fireInterval = 6f;
        [SerializeField] private float arrowDamage = 10f;
        [SerializeField] private float arrowSpeed = 18f;
        [SerializeField] private float turnSpeed = 60f; // slow aiming rotation (deg/sec)
        [SerializeField] private GameObject arrowPrefab; // assigned by ProjectBootstrap
        [SerializeField] private Transform muzzle;

        private EnemyTargeting targeting;
        private float fireTimer;
        private bool dead;

        private void Awake()
        {
            targeting = GetComponent<EnemyTargeting>();
            fireTimer = fireInterval;
        }

        private void Update()
        {
            if (dead || arrowPrefab == null) return;
            Transform target = targeting != null ? targeting.Target : null;
            if (target == null) return;

            AimAt(target); // always keep pointing at the player/Healthbar

            fireTimer -= Time.deltaTime;
            if (fireTimer > 0f) return;

            fireTimer = fireInterval; // fires every 6 seconds
            FireArrow(target);
        }

        private void AimAt(Transform target)
        {
            Vector3 to = target.position - transform.position;
            to.y = 0f;
            if (to.sqrMagnitude < 0.0001f) return;

            Quaternion look = Quaternion.LookRotation(to.normalized);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, look, turnSpeed * Time.deltaTime);
        }

        private void FireArrow(Transform target)
        {
            Transform spawn = muzzle != null ? muzzle : transform;
            Vector3 origin = spawn.position + Vector3.up * 1.2f;
            Vector3 aim = target.position + Vector3.up * 0.8f;

            // fire along the turret's CURRENT facing, with elevation toward the target
            Vector3 flat = transform.forward;
            flat.y = 0f;
            flat.Normalize();
            Vector3 to = aim - origin;
            float flatDist = new Vector2(to.x, to.z).magnitude;
            Vector3 direction = (flat * flatDist + Vector3.up * to.y).normalized;

            GameObject arrow = Instantiate(arrowPrefab, origin, Quaternion.LookRotation(direction));
            Projectile proj = arrow.GetComponent<Projectile>();
            if (proj != null)
            {
                proj.Init(Projectile.ProjectileMode.Arrow, arrowDamage, transform);
                proj.Launch(direction * arrowSpeed);
            }
        }

        private void OnEnable()
        {
            EnemyHealth health = GetComponent<EnemyHealth>();
            if (health != null) health.OnDeath += HandleDeath;
        }

        private void OnDisable()
        {
            EnemyHealth health = GetComponent<EnemyHealth>();
            if (health != null) health.OnDeath -= HandleDeath;
        }

        private void HandleDeath(EnemyHealth _)
        {
            dead = true;
            foreach (var col in GetComponentsInChildren<Collider>()) col.enabled = false;
            // notify Enemy_Tile through EnemyHealth.OnDeath (it subscribes to the spawned instance),
            // then vanish instantly (user request)
            Destroy(gameObject);
        }
    }
}
