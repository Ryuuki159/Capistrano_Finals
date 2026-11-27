using UnityEngine;

namespace Capistrano
{
    /// <summary>
    /// Enemy targeting (§4): target is the Player by default; during Aggro_Change (§7)
    /// ALL enemies target the HEALTHBAR instead. No 50/50 roll (locked decision).
    /// </summary>
    public class EnemyTargeting : MonoBehaviour
    {
        private Transform target;

        public Transform Target
        {
            get
            {
                Transform result = GetTargetTransform();
                if (result != target)
                    target = result;
                return target;
            }
        }

        private Transform GetTargetTransform()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null) return null;

            if (gm.IsAggroChangedActive && gm.HealthbarTransform != null)
                return gm.HealthbarTransform; // enemies target the HEALTHBAR during Aggro_Change

            if (gm.PlayerTransform != null)
                return gm.PlayerTransform; // default target: the Player

            return gm.HealthbarTransform; // player gone — fall back to the Healthbar
        }
    }
}
