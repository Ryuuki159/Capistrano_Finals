using UnityEngine;

namespace Capistrano
{
    /// <summary>
    /// Bow (§5): fires an arrow projectile, 10 damage (× buff multiplier). Durability 7.
    /// </summary>
    public class BowController : MonoBehaviour
    {
        [SerializeField] private Camera viewCamera;
        [SerializeField] private GameObject arrowPrefab; // assigned by ProjectBootstrap
        [SerializeField] private float cooldown = 0.8f;
        [SerializeField] private float arrowSpeed = 22f;
        [SerializeField] private Transform muzzle;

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
            // no shot (and no durability use) while the recoil animation is playing (user request)
            if (heldAnim != null && heldAnim.IsPlaying) return false;
            if (Time.time < nextUse || viewCamera == null || arrowPrefab == null) return false;
            nextUseTimeGuard(cooldown);
            if (heldAnim != null) heldAnim.Play("Bow");
            SpawnArrow(stats);
            return true;
        }

        private void nextUseTimeGuard(float cd) => nextUse = Time.time + cd;

        private void SpawnArrow(ItemStats stats)
        {
            Transform spawn = muzzle != null ? muzzle : viewCamera.transform;
            Vector3 pos = spawn.position + spawn.forward * 0.9f;
            // when the player is SHRUNK the spawn height drops — arrows then clip raised floor
            // tiles and vanish mid-flight (user report): keep arrows spawning above them
            if (pos.y < 1.2f) pos.y = 1.2f;
            GameObject arrow = Instantiate(arrowPrefab, pos, Quaternion.LookRotation(spawn.forward));

            float damage = stats.Damage * (effects != null ? effects.DamageMultiplier : 1f);
            Projectile proj = arrow.GetComponent<Projectile>();
            if (proj != null)
            {
                proj.Init(Projectile.ProjectileMode.Arrow, damage, transform);
                proj.Launch(spawn.forward * arrowSpeed);
            }
        }
    }
}
