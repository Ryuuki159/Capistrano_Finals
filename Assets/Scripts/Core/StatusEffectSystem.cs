using System;
using System.Collections.Generic;
using UnityEngine;

namespace Capistrano
{
    /// <summary>
    /// Per-entity buff/debuff state (§7). Applied by BuffPickup with a 50/50
    /// PLAYER-or-HEALTHBAR roll (Aggro_Change is exempt — handled by GameManager).
    /// </summary>
    public class StatusEffectSystem : MonoBehaviour
    {
        public enum EffectType
        {
            Speed_Amp,
            Speed_Dwn,
            Damage_Amp,
            Damage_Dwn,
            Invulnerable
        }

        public static readonly Dictionary<EffectType, float> DefaultDurations = new Dictionary<EffectType, float>
        {
            { EffectType.Speed_Amp, 15f },
            { EffectType.Speed_Dwn, 15f },
            { EffectType.Damage_Amp, 15f },
            { EffectType.Damage_Dwn, 15f },
            { EffectType.Invulnerable, 10f }
        };

        public const float SpeedAmpFactor = 1.5f;
        public const float SpeedDwnFactor = 0.6f;
        public const float DamageAmpFactor = 1.5f;
        public const float DamageDwnFactor = 0.6f;

        private readonly Dictionary<EffectType, float> endTimes = new Dictionary<EffectType, float>();

        public bool IsInvulnerable => Remaining(EffectType.Invulnerable) > 0f;

        public float SpeedMultiplier
        {
            get
            {
                // Opposing speed effects are mutually exclusive — applying one removes the other.
                if (Remaining(EffectType.Speed_Dwn) > 0f) return SpeedDwnFactor;
                if (Remaining(EffectType.Speed_Amp) > 0f) return SpeedAmpFactor;
                return 1f;
            }
        }

        public float DamageMultiplier
        {
            get
            {
                if (Remaining(EffectType.Damage_Dwn) > 0f) return DamageDwnFactor;
                if (Remaining(EffectType.Damage_Amp) > 0f) return DamageAmpFactor;
                return 1f;
            }
        }

        public event Action OnEffectsChanged;

        private void Update()
        {
            // ALWAYS run scale handling — gating it behind the expiry loop could skip the
            // revert-to-original-size step (user report)
            UpdateScale();

            if (endTimes.Count == 0) return;

            bool changed = false;
            List<EffectType> expired = null;
            foreach (var kvp in endTimes)
            {
                if (Time.time >= kvp.Value)
                {
                    if (expired == null) expired = new List<EffectType>();
                    expired.Add(kvp.Key);
                }
            }
            if (expired != null)
            {
                foreach (var type in expired) { endTimes.Remove(type); changed = true; }
            }
            if (changed) OnEffectsChanged?.Invoke();
        }

        // ---- size buffs (user request): Damage Amp = +20% size (×2 for the PLAYER), Damage Dwn = −50%, revert after expiry ----

        public bool isPlayerEntity; // set by the bootstrap (Player = yes, Healthbar = no)

        private bool scaleInit;
        private Vector3 baseScale;
        private CharacterController cc;
        private CapsuleCollider capsule;
        private float baseCcHeight;
        private float baseCcRadius;
        private Vector3 baseCcCenter;
        private float scaleCurrent = 1f;

        private void UpdateScale()
        {
            if (!scaleInit)
            {
                baseScale = transform.localScale;
                cc = GetComponent<CharacterController>();
                capsule = GetComponent<CapsuleCollider>();
                isPlayerEntity = cc != null; // runtime-detected — no serialized flag dependency
                if (cc != null) { baseCcHeight = cc.height; baseCcRadius = cc.radius; baseCcCenter = cc.center; }
                if (capsule != null) { baseCcHeight = capsule.height; baseCcRadius = capsule.radius; baseCcCenter = capsule.center; }
                scaleInit = true;
            }

            // colliders must follow the visual size so gameplay stays fair
            // Damage Amp: PLAYER ×1.5 (user request) / HEALTHBAR ×2 — Damage Dwn: ×0.5 both
            float target = 1f;
            if (IsActive(EffectType.Damage_Amp)) target = isPlayerEntity ? 1.5f : 2f;
            else if (IsActive(EffectType.Damage_Dwn)) target = 0.5f;

            if (Mathf.Approximately(scaleCurrent, target)) return;

            // SNAP directly to the target and ALWAYS apply — the root scale and colliders
            // re-enforce every change, healing any manual-move drift (user report: stayed taller)
            scaleCurrent = target;
            transform.localScale = baseScale * scaleCurrent;

            // collider centers are anchored at the BOTTOM of the entity so the hitbox never
            // sinks underground when growing (the Healthbar capsule is centered on its root;
            // the Player's CharacterController is at half-height — this formula fits both)
            if (cc != null)
            {
                cc.height = baseCcHeight * scaleCurrent;
                cc.radius = baseCcRadius * scaleCurrent;
                cc.center = baseCcCenter + new Vector3(0f, baseCcHeight * (scaleCurrent - 1f) / 2f, 0f);
            }
            if (capsule != null)
            {
                capsule.height = baseCcHeight * scaleCurrent;
                capsule.radius = baseCcRadius * scaleCurrent;
                capsule.center = baseCcCenter + new Vector3(0f, baseCcHeight * (scaleCurrent - 1f) / 2f, 0f);
            }

            Debug.Log($"[Capistrano][Runtime] {name} size → ×{scaleCurrent:0.0#}");
        }

        /// <summary>Apply (or refresh) an effect for the given duration.</summary>
        public void Apply(EffectType type, float duration)
        {
            // Mutually exclusive opposing effects (last applied wins).
            switch (type)
            {
                case EffectType.Speed_Amp: endTimes.Remove(EffectType.Speed_Dwn); break;
                case EffectType.Speed_Dwn: endTimes.Remove(EffectType.Speed_Amp); break;
                case EffectType.Damage_Amp: endTimes.Remove(EffectType.Damage_Dwn); break;
                case EffectType.Damage_Dwn: endTimes.Remove(EffectType.Damage_Amp); break;
            }

            float newEnd = Time.time + duration;
            if (endTimes.TryGetValue(type, out float existing) && existing > newEnd) newEnd = existing; // refresh extends
            endTimes[type] = newEnd;
            OnEffectsChanged?.Invoke();
        }

        public float Remaining(EffectType type)
        {
            return endTimes.TryGetValue(type, out float end) ? Mathf.Max(0f, end - Time.time) : 0f;
        }

        public bool IsActive(EffectType type) => Remaining(type) > 0f;
    }
}
