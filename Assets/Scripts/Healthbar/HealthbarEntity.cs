using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace Capistrano
{
    /// <summary>
    /// Healthbar entity (§3): a 3D cylinder that continuously follows and collides with the
    /// Player. Colliding with the Player damages the SHARED health. It shares the same pool
    /// as the Player, so Skeleton contact and Ballista arrow hits also drain it, and it can
    /// be knocked back when the Player hits it. A thrown potion heals the shared pool instead.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    [RequireComponent(typeof(Targetable))]
    public class HealthbarEntity : MonoBehaviour
    {
        [Header("Movement")]
        [SerializeField] private float followSpeed = 2.6f;
        [SerializeField] private float repathInterval = 0.25f;

        [Header("Contact damage to Player")]
        [SerializeField] private float contactRange = 1.6f;
        [SerializeField] private float contactCooldown = 1f;
        [SerializeField] private float contactDamage = 10f;

        private NavMeshAgent agent;
        private Targetable selfTarget;
        private StatusEffectSystem selfEffects;
        private float repathTimer;
        private float contactTimer;
        private Coroutine knockbackRoutine;

        // manual off-mesh link traversal (user report: link crossing dashed/teleported)
        private bool traversing;
        private Vector3 traverseFrom;
        private Vector3 traverseTo;
        private float traverseT;

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            selfTarget = GetComponent<Targetable>();
            selfEffects = GetComponent<StatusEffectSystem>();
            agent.speed = followSpeed;
            agent.autoTraverseOffMeshLink = false; // links walked manually at normal speed
            agent.autoBraking = false;

            if (GameManager.Instance != null)
                GameManager.Instance.RegisterHealthbar(transform, selfEffects);
        }

        private void Update()
        {
            if (GameManager.Instance == null || GameManager.Instance.State != GameManager.GameState.Playing)
            {
                if (agent != null && agent.enabled) agent.isStopped = true;
                return;
            }

            Transform player = GameManager.Instance.PlayerTransform;
            if (player == null || agent == null || !agent.enabled) return;

            // manual off-mesh link traversal — walk the link at NORMAL speed (no dash/teleport)
            if (HandleLinkTraversal()) return;

            repathTimer -= Time.deltaTime;
            if (repathTimer <= 0f)
            {
                repathTimer = repathInterval;
                agent.SetDestination(player.position); // continuously tries to follow the Player
            }

            // Colliding with the Player damages the shared health (with a cooldown).
            // DMG-buffed Healthbar deals 20 on contact (user request).
            contactTimer -= Time.deltaTime;
            if (contactTimer <= 0f && Vector3.Distance(transform.position, player.position) <= contactRange)
            {
                contactTimer = contactCooldown;
                float damage = contactDamage;
                if (selfEffects != null && selfEffects.IsActive(StatusEffectSystem.EffectType.Damage_Amp))
                    damage = 20f; // DMG-buffed Healthbar deals 20 on contact (user request)
                else if (selfEffects != null && selfEffects.IsActive(StatusEffectSystem.EffectType.Damage_Dwn))
                    damage = 5f; // DMG-debuffed Healthbar deals only 5 on contact (user request)

                Targetable playerTargetable = player.GetComponent<Targetable>();
                if (playerTargetable != null)
                {
                    HealthSystem shared = playerTargetable.Health != null ? playerTargetable.Health : FindFirstObjectByType<HealthSystem>();
                    shared?.Damage(damage, playerTargetable);

                    // the collision also knocks the PLAYER back (heavier knockback per user request)
                    PlayerController pc = player.GetComponent<PlayerController>();
                    if (pc != null)
                    {
                        Vector3 dir = player.position - transform.position;
                        dir.y = 0f;
                        pc.ApplyKnockback(dir.normalized, 12f);
                    }
                }
            }
        }

        /// <summary>Manually walks an off-mesh link at the bar's NORMAL speed — Unity's
        /// automatic traversal dashes/teleports across links (user report).</summary>
        private bool HandleLinkTraversal()
        {
            if (!traversing && agent.isOnOffMeshLink)
            {
                traversing = true;
                traverseFrom = agent.currentOffMeshLinkData.startPos;
                traverseTo = agent.currentOffMeshLinkData.endPos;
                traverseT = 0f;
                agent.isStopped = true;
            }

            if (!traversing) return false;

            traverseT += Time.deltaTime * followSpeed / Mathf.Max(0.5f, Vector3.Distance(traverseFrom, traverseTo));
            transform.position = Vector3.Lerp(traverseFrom, traverseTo, traverseT);

            if (traverseT >= 1f)
            {
                traversing = false;
                agent.isStopped = false;
                agent.CompleteOffMeshLink();
            }
            return true; // normal chase pauses while on the link
        }

        /// <summary>Knock the Healthbar back when the Player hits it (§3).</summary>
        public void ApplyKnockback(Vector3 direction, float force)
        {
            if (agent == null || !agent.enabled) return;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.001f) return;
            direction.Normalize();

            if (knockbackRoutine != null) StopCoroutine(knockbackRoutine);
            knockbackRoutine = StartCoroutine(KnockbackRoutine(direction, force));
        }

        private IEnumerator KnockbackRoutine(Vector3 direction, float force)
        {
            agent.isStopped = true;
            float duration = 0.35f;
            float distance = force;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                float step = (distance / duration) * Time.deltaTime;
                transform.position += direction * step;
                elapsed += Time.deltaTime;
                yield return null;
            }
            agent.isStopped = false;
            knockbackRoutine = null;
        }
    }
}
