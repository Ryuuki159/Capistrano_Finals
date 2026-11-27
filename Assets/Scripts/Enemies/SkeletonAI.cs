using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace Capistrano
{
    /// <summary>
    /// Skeleton (§4): moves toward its current target (Player by default, Healthbar during
    /// Aggro_Change) and deals contact damage.
    /// Distance-based speed: 1/3 of normal speed while far from the player, normal speed near.
    /// Own HP: 40 (locked decision).
    ///
    /// ANIMATION (rework after the T-pose report): states are driven DIRECTLY by name via
    /// Animator.Play — no reliance on controller transitions, triggers or float conditions.
    /// The same state is never restarted, so Idle/Walk/Run play through uninterrupted.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    [RequireComponent(typeof(EnemyHealth))]
    public class SkeletonAI : MonoBehaviour
    {
        [Header("Movement")]
        [SerializeField] private float normalSpeed = 3.7f; // 3.2 + 0.5 (user tweak)
        [SerializeField] private float nearDistance = 8f; // closer than this → normal speed

        [Header("Combat")]
        [SerializeField] private float attackRange = 1.9f;
        [SerializeField] private float attackCooldown = 1.2f;
        [SerializeField] private float attackDamage = 10f;
        [SerializeField] private float attackAnimDuration = 0.9f;

        [Header("Animation")]
        [SerializeField] private Animator animator;

        private NavMeshAgent agent;
        private EnemyHealth health;
        private EnemyTargeting targeting;
        private float attackTimer;
        private float attackAnimUntil;
        private bool dying;
        private Coroutine staggerRoutine;
        private string currentState;

        // manual off-mesh link traversal (user report: link crossing dashed/teleported)
        private bool traversing;
        private Vector3 traverseFrom;
        private Vector3 traverseTo;
        private float traverseT;

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            health = GetComponent<EnemyHealth>();
            targeting = GetComponent<EnemyTargeting>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
            agent.autoTraverseOffMeshLink = false; // links are walked manually at normal speed

            if (health != null)
            {
                health.OnDeath += HandleDeath;
                health.OnDamaged += HandleDamaged;
            }
        }

        private void OnDestroy()
        {
            if (health != null)
            {
                health.OnDeath -= HandleDeath;
                health.OnDamaged -= HandleDamaged;
            }
        }

        private void Update()
        {
            if (dying || agent == null || !agent.enabled) return;

            // manual off-mesh link traversal — walk the link at NORMAL speed (no dash/teleport)
            if (HandleLinkTraversal()) return;

            Transform target = targeting != null ? targeting.Target : null;
            bool staggered = staggerRoutine != null;

            // movement + contact damage pause while staggered
            if (!staggered && target != null)
            {
                float distance = Vector3.Distance(transform.position, target.position);

                // Distance-based speed (§4): 1/3 speed far, normal speed near.
                agent.speed = distance > nearDistance ? normalSpeed / 3f : normalSpeed;
                agent.SetDestination(target.position);

                attackTimer -= Time.deltaTime;
                if (distance <= attackRange && attackTimer <= 0f)
                {
                    attackTimer = attackCooldown;
                    attackAnimUntil = Time.time + attackAnimDuration;

                    Targetable targetable = target.GetComponent<Targetable>();
                    if (targetable != null)
                    {
                        HealthSystem shared = targetable.Health != null ? targetable.Health : FindFirstObjectByType<HealthSystem>();
                        shared?.Damage(attackDamage, targetable); // damages the SHARED pool

                        // enemy hit shoves the Healthbar back by 9 (user request)
                        if (targetable.TargetKind == Targetable.Kind.Healthbar)
                        {
                            HealthbarEntity bar = targetable.GetComponent<HealthbarEntity>();
                            if (bar != null)
                            {
                                Vector3 shove = target.position - transform.position;
                                shove.y = 0f;
                                bar.ApplyKnockback(shove.normalized, 9f);
                            }
                        }
                    }
                }
            }

            // stagger interrupts traversal (being hit mid-climb — drop off the link)
            if (traversing && staggerRoutine != null)
            {
                traversing = false;
                agent.CompleteOffMeshLink();
            }

            UpdateAnimation(staggered);
        }

        /// <summary>Manually walks an off-mesh link at the agent's NORMAL walking speed —
        /// Unity's automatic traversal dashes/teleports across links (user report).</summary>
        private bool HandleLinkTraversal()
        {
            if (dying) { traversing = false; return false; }

            if (!traversing && agent.isOnOffMeshLink)
            {
                traversing = true;
                traverseFrom = agent.currentOffMeshLinkData.startPos;
                traverseTo = agent.currentOffMeshLinkData.endPos;
                traverseT = 0f;
            }

            if (!traversing) return false;

            traverseT += Time.deltaTime * agent.speed / Mathf.Max(0.5f, Vector3.Distance(traverseFrom, traverseTo));
            transform.position = Vector3.Lerp(traverseFrom, traverseTo, traverseT);
            PlayState("Walk"); // walk animation during the climb/descent

            if (traverseT >= 1f)
            {
                traversing = false;
                agent.CompleteOffMeshLink();
            }
            return true; // normal pathing pauses while on the link
        }

        private void UpdateAnimation(bool staggered)
        {
            if (animator == null) return;

            if (Time.time < attackAnimUntil) { PlayState("Attack"); return; }
            if (staggered) { PlayState("Hurt"); return; }

            float velocity = agent != null ? agent.velocity.magnitude : 0f;
            PlayState(velocity < 0.15f ? "Idle" : (velocity < 2f ? "Walk" : "Run"));
        }

        /// <summary>Plays a state by name, but never restarts the state already playing.</summary>
        private void PlayState(string stateName)
        {
            if (currentState == stateName) return;
            currentState = stateName;
            animator.Play(stateName, 0, 0f);
        }

        private void HandleDeath(EnemyHealth _)
        {
            dying = true;
            if (agent != null) agent.enabled = false;
            foreach (var col in GetComponentsInChildren<Collider>()) col.enabled = false;
            PlayState("Die"); // force the death state directly
            Destroy(gameObject, 4f); // death animation then despawn; Enemy_Tile gets notified via OnDeath
        }

        /// <summary>Stagger for 1.5 s when the skeleton takes damage (user request), with a small knockback shove (force 2).</summary>
        private void HandleDamaged(EnemyHealth _)
        {
            if (dying) return;
            if (staggerRoutine != null) StopCoroutine(staggerRoutine);
            staggerRoutine = StartCoroutine(StaggerRoutine());
        }

        private IEnumerator StaggerRoutine()
        {
            if (agent != null && agent.enabled) agent.isStopped = true;

            // small knockback away from the player (force 2, user request) during the first 0.3 s
            Vector3 dir = Vector3.zero;
            if (GameManager.Instance != null && GameManager.Instance.PlayerTransform != null)
            {
                dir = transform.position - GameManager.Instance.PlayerTransform.position;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.0001f) dir.Normalize();
            }
            float knockTime = 0.3f;
            float elapsed = 0f;
            while (elapsed < knockTime)
            {
                transform.position += dir * (2f / knockTime) * Time.deltaTime;
                elapsed += Time.deltaTime;
                yield return null;
            }

            yield return new WaitForSeconds(1.2f); // remaining stagger (total 1.5 s)
            if (!dying && agent != null && agent.enabled) agent.isStopped = false;
            staggerRoutine = null;
        }
    }
}
