using UnityEngine;
using UnityEngine.InputSystem;

namespace Capistrano
{
    /// <summary>
    /// First-person player controller (§2): WASD move, Space jump, Shift sprint
    /// (sprint consumes ONLY stamina). Uses the project's InputSystem_Actions asset.
    /// Movement speed is scaled by the StatusEffectSystem (Speed buffs/debuffs).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(StaminaSystem))]
    [RequireComponent(typeof(InventorySystem))]
    [RequireComponent(typeof(StatusEffectSystem))]
    [RequireComponent(typeof(Targetable))]
    public class PlayerController : MonoBehaviour
    {
        [Header("Input (assigned by ProjectBootstrap)")]
        [SerializeField] private InputActionAsset inputActions;

        [Header("Movement Settings")]
        [SerializeField] private float walkSpeed = 4.5f;
        [SerializeField] private float sprintMultiplier = 1.6f;
        [SerializeField] private float jumpForce = 5.5f;
        [SerializeField] private float gravity = 16f;
        [SerializeField] private float lookSensitivity = 0.09f;
        [SerializeField] private float maxPitch = 80f;

        [Header("References (assigned by ProjectBootstrap)")]
        [SerializeField] private Transform cameraHolder;
        [SerializeField] private Transform bodyTransform;

        private CharacterController characterController;
        private StaminaSystem stamina;
        private StatusEffectSystem effects;
        private InventorySystem inventory;

        private InputAction moveAction;
        private InputAction lookAction;
        private InputAction jumpAction;
        private InputAction sprintAction;
        private InputAction attackAction;

        private float pitch;
        private float verticalVelocity;
        private bool grounded;
        private Vector3 knockbackVelocity;
        private float nextScrollTime;
        private Vector3 bodyBaseLocalPos = Vector3.zero;
        private float lastBodyScale = -1f;

        public bool IsSprinting { get; private set; }

        /// <summary>External impulse (e.g., Healthbar collision pushes the player back).</summary>
        public void ApplyKnockback(Vector3 direction, float force)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.001f) return;
            knockbackVelocity += direction.normalized * force;
        }

        private void Awake()
        {
            characterController = GetComponent<CharacterController>();
            characterController.stepOffset = 0.65f; // 0.5 m stairs walkable WITHOUT jumping (user report)
            stamina = GetComponent<StaminaSystem>();
            effects = GetComponent<StatusEffectSystem>();
            inventory = GetComponent<InventorySystem>();

            if (GameManager.Instance != null)
                GameManager.Instance.RegisterPlayer(transform, effects);
        }

        private void OnEnable()
        {
            if (inputActions == null) return;
            moveAction = inputActions.FindAction("Player/Move", true);
            lookAction = inputActions.FindAction("Player/Look", true);
            jumpAction = inputActions.FindAction("Player/Jump", true);
            sprintAction = inputActions.FindAction("Player/Sprint", true);
            attackAction = inputActions.FindAction("Player/Attack", true);

            moveAction.Enable(); lookAction.Enable(); jumpAction.Enable();
            sprintAction.Enable(); attackAction.Enable();

            jumpAction.performed += OnJump;
            attackAction.performed += OnAttack;
        }

        private void OnDisable()
        {
            if (moveAction == null) return;
            jumpAction.performed -= OnJump;
            attackAction.performed -= OnAttack;
        }

        private void Start()
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            if (bodyTransform != null) bodyBaseLocalPos = bodyTransform.localPosition;
        }

        private void Update()
        {
            HandleLook();
            HandleMovement();
            HandleScroll();
            HandleSlotKeys();
            HandleDrop();
            HandleBodyScale();
        }

        /// <summary>1/2/3 select slots DIRECTLY (device polling — the SlotSelect action proved unreliable).</summary>
        private void HandleSlotKeys()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null) return;
            if (kb.digit1Key.wasPressedThisFrame) inventory.SelectSlot(0);
            else if (kb.digit2Key.wasPressedThisFrame) inventory.SelectSlot(1);
            else if (kb.digit3Key.wasPressedThisFrame) inventory.SelectSlot(2);
        }

        /// <summary>Keeps the body anchored to the feet at every scale + logs the effective size
        /// (user report: the model didn't shrink while the camera holder did).</summary>
        private void HandleBodyScale()
        {
            if (bodyTransform == null) return;
            float s = transform.localScale.x;
            if (Mathf.Approximately(s, lastBodyScale)) return;
            lastBodyScale = s;
            bodyTransform.localPosition = bodyBaseLocalPos * s;
            Debug.Log($"[Capistrano][Runtime] player scale ×{s:0.0#} — body lossyScale {bodyTransform.lossyScale}");
        }

        /// <summary>Pressing "G" drops the held item — it is removed from the inventory (user request).</summary>
        private void HandleDrop()
        {
            if (GameManager.Instance == null || GameManager.Instance.State != GameManager.GameState.Playing) return;
            if (UnityEngine.InputSystem.Keyboard.current != null &&
                UnityEngine.InputSystem.Keyboard.current.gKey.wasPressedThisFrame)
                inventory.DropHeld();
        }

        /// <summary>Scroll wheel cycles the 3 inventory slots (down = next, up = previous — user request).
        /// Trigger is SIGN-based with a short cooldown, so it works regardless of how many
        /// scroll units the platform reports per notch.</summary>
        private void HandleScroll()
        {
            if (GameManager.Instance == null || GameManager.Instance.State != GameManager.GameState.Playing) return;
            if (Time.time < nextScrollTime) return;

            float scrollY = UnityEngine.InputSystem.Mouse.current != null
                ? UnityEngine.InputSystem.Mouse.current.scroll.ReadValue().y
                : 0f;

            if (scrollY > 0.01f)
            {
                inventory.CycleSlot(-1); // up → previous slot
                nextScrollTime = Time.time + 0.12f;
            }
            else if (scrollY < -0.01f)
            {
                inventory.CycleSlot(1); // down → next slot
                nextScrollTime = Time.time + 0.12f;
            }
        }

        private void HandleLook()
        {
            if (cameraHolder == null || GameManager.Instance == null ||
                GameManager.Instance.State != GameManager.GameState.Playing) return;
            Vector2 delta = lookAction.ReadValue<Vector2>() * lookSensitivity;
            transform.Rotate(0f, delta.x, 0f);
            pitch = Mathf.Clamp(pitch - delta.y, -maxPitch, maxPitch);
            cameraHolder.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        private void HandleMovement()
        {
            grounded = characterController.isGrounded;
            if (grounded && verticalVelocity < 0f) verticalVelocity = -2f;

            Vector2 input = moveAction.ReadValue<Vector2>();
            Vector3 move = transform.right * input.x + transform.forward * input.y;

            // sprint state is OWNED by StaminaSystem (Shift + actual movement) — single source
            // of truth; PlayerController only uses it for the speed multiplier
            bool playing = GameManager.Instance != null && GameManager.Instance.State == GameManager.GameState.Playing;
            IsSprinting = stamina.IsSprintingNow && playing;

            float speed = walkSpeed * effects.SpeedMultiplier * (IsSprinting ? sprintMultiplier : 1f);
            Vector3 velocity = move * speed;
            verticalVelocity -= gravity * Time.deltaTime;
            velocity.y = verticalVelocity;

            // knockback impulse decays over time and is added to the movement
            knockbackVelocity = Vector3.MoveTowards(knockbackVelocity, Vector3.zero, 25f * Time.deltaTime);
            velocity += new Vector3(knockbackVelocity.x, 0f, knockbackVelocity.z);

            if (!playing) velocity = Vector3.zero;

            // camera holder COUNTER-SCALES: the camera/held items render at normal size,
            // while the holder stays ON THE FACE (y follows the body) and KEEPS its z position
            if (cameraHolder != null)
            {
                float s = transform.localScale.x;
                if (s > 0.001f)
                {
                    cameraHolder.localScale = new Vector3(1f / s, 1f / s, 1f / s);
                    // user request: at ×1.5 size the camera holder Y sits at exactly 1.5
                    float holderY = Mathf.Approximately(s, 1.5f) ? 1.5f : 1.62f * s;
                    cameraHolder.localPosition = new Vector3(0f, holderY, 0.1f);
                }
            }

            characterController.Move(velocity * Time.deltaTime);
        }

        private void OnJump(InputAction.CallbackContext _)
        {
            if (grounded && GameManager.Instance != null && GameManager.Instance.State == GameManager.GameState.Playing)
                verticalVelocity = jumpForce;
        }

        private void OnAttack(InputAction.CallbackContext _)
        {
            if (GameManager.Instance == null || GameManager.Instance.State != GameManager.GameState.Playing) return;
            inventory.UseHeld();
        }
    }
}
