using UnityEngine;

namespace Capistrano
{
    /// <summary>
    /// Marks an entity that can be targeted by enemies (§4/§7):
    /// the Player (default target) and the Healthbar (target during Aggro_Change).
    /// </summary>
    public class Targetable : MonoBehaviour
    {
        public enum Kind { Player, Healthbar }

        [SerializeField] private Kind kind = Kind.Player;

        public Kind TargetKind => kind;
        public StatusEffectSystem Effects { get; private set; }
        public HealthSystem Health { get; private set; }

        private void Awake()
        {
            Effects = GetComponent<StatusEffectSystem>();
            Health = GetComponent<HealthSystem>();
        }
    }
}
