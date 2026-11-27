using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Capistrano
{
    /// <summary>
    /// Stamina (§2): used ONLY for sprinting. Drains while sprinting, regenerates otherwise.
    /// REFACTORED (user report: never depleted): this component now OWNS the sprint decision —
    /// it polls the Shift key directly and reads the CharacterController's actual velocity,
    /// so no other script's state can break the drain. PlayerController only READS
    /// <see cref="IsSprintingNow"/> for the speed multiplier.
    /// </summary>
    public class StaminaSystem : MonoBehaviour
    {
        [SerializeField] private float maxStamina = 100f;
        [SerializeField] private float drainPerSecond = 18f;
        [SerializeField] private float regenPerSecond = 14f;
        [SerializeField] private float regenDelayAfterDrain = 0.8f;

        private float current;
        private float regenAllowedAt;
        private CharacterController body;
        private float nextDrainLog;
        private bool lastLoggedState;

        public float MaxStamina => maxStamina;
        public float CurrentStamina => current;
        public float Ratio => maxStamina <= 0f ? 0f : Mathf.Clamp01(current / maxStamina);
        public bool CanSprint => current > 0f && Time.time >= regenAllowedAt;

        /// <summary>True while the player is actually sprinting (Shift held + moving + stamina available).</summary>
        public bool IsSprintingNow { get; private set; }

        /// <summary>(ratio 0..1)</summary>
        public event Action<float> OnStaminaChanged;

        private void Awake()
        {
            current = maxStamina;
            body = GetComponent<CharacterController>();
        }

        private void Start()
        {
            Debug.Log($"[Capistrano][Runtime] StaminaSystem ready: max={maxStamina} drain={drainPerSecond}/s regen={regenPerSecond}/s");
            OnStaminaChanged?.Invoke(Ratio);
        }

        private void Update()
        {
            bool shiftHeld = Keyboard.current != null && Keyboard.current.shiftKey.isPressed;
            bool moving = body != null && body.velocity.magnitude > 0.5f;
            bool playing = GameManager.Instance == null || GameManager.Instance.State == GameManager.GameState.Playing;

            bool previous = IsSprintingNow;
            IsSprintingNow = shiftHeld && moving && CanSprint && playing;

            if (IsSprintingNow != previous)
                Debug.Log($"[Capistrano][Runtime] sprint state → {IsSprintingNow} (shift={shiftHeld}, moving={moving}, staminaOK={CanSprint})");

            if (IsSprintingNow) ConsumeStamina();
            else Regenerate();
        }

        public void ConsumeStamina()
        {
            float before = Ratio;
            current = Mathf.Max(0f, current - drainPerSecond * Time.deltaTime);
            if (current <= 0f) regenAllowedAt = Time.time + regenDelayAfterDrain;
            if (!Mathf.Approximately(before, Ratio)) OnStaminaChanged?.Invoke(Ratio);

            if (Time.time >= nextDrainLog) // 1 Hz diagnostic
            {
                nextDrainLog = Time.time + 1f;
                Debug.Log($"[Capistrano][Runtime] sprint draining: current={current:0.0} ratio={Ratio:0.00}");
            }
        }

        public void Regenerate()
        {
            if (current >= maxStamina) return;
            if (Time.time < regenAllowedAt) return;

            float before = Ratio;
            current = Mathf.Min(maxStamina, current + regenPerSecond * Time.deltaTime);
            if (!Mathf.Approximately(before, Ratio)) OnStaminaChanged?.Invoke(Ratio);
        }
    }
}
