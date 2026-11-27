using UnityEngine;

namespace Capistrano
{
    /// <summary>
    /// Health Potion (§3, §5): Durability 1, Damage 0. Using/throwing it ON the Healthbar
    /// heals the shared pool (+50, locked decision 2026-11-22, user tweak). It does NOT
    /// damage the Player or Healthbar. If it misses the Healthbar and hits anything else,
    /// it shatters with no effect.
    /// </summary>
    public class PotionController : MonoBehaviour
    {
        public const float HealAmount = 50f;

        [SerializeField] private Camera viewCamera;
        [SerializeField] private GameObject potionPrefab; // assigned by ProjectBootstrap
        [SerializeField] private float cooldown = 0.9f;
        [SerializeField] private float throwSpeed = 8f;
        [SerializeField] private float upArc = 3.5f;

        private HeldItemAnimator heldAnim;
        private float nextUse;

        private void Awake() => heldAnim = GetComponent<HeldItemAnimator>();

        public bool Execute(ItemStats stats)
        {
            // no new throw (and no durability use) while the throw animation is playing
            if (heldAnim != null && heldAnim.IsPlaying) return false;
            if (Time.time < nextUse || viewCamera == null || potionPrefab == null) return false;
            nextUse = Time.time + cooldown;
            if (heldAnim != null) heldAnim.Play("Throw");

            Transform spawn = viewCamera.transform;
            // spawn OUTSIDE the player capsule (radius 0.45) — spawning inside made the
            // potion collide with its owner forever and never reach the Healthbar
            Vector3 pos = spawn.position + spawn.forward * 1.2f;
            GameObject go = Instantiate(potionPrefab, pos, Quaternion.identity);

            Projectile proj = go.GetComponent<Projectile>();
            if (proj != null)
            {
                proj.Init(Projectile.ProjectileMode.Potion, 0f, transform);
                // LOBBED arc with gravity (user request): the potion visibly flies and lands
                // near the Healthbar, where the impact heal radius catches it
                proj.Launch(spawn.forward * throwSpeed + Vector3.up * upArc);
                Projectile.LastPotionEvent = "thrown — lobbed (gravity)";
                Debug.Log($"[Capistrano][Runtime] potion thrown from {pos} vel={spawn.forward * throwSpeed + Vector3.up * upArc}");
            }
            return true;
        }
    }
}
