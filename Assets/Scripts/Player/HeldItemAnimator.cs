using UnityEngine;

namespace Capistrano
{
    /// <summary>
    /// Small procedural animations for the held first-person item (user request):
    /// sword swing arc, bow recoil kick, potion throw wind-up.
    /// </summary>
    public class HeldItemAnimator : MonoBehaviour
    {
        [SerializeField] private Transform heldAnchor;
        [SerializeField] private float swingDuration = 0.35f;
        [SerializeField] private float bowDuration = 0.25f;
        [SerializeField] private float throwDuration = 0.3f;

        private Quaternion baseRotation;
        private Vector3 basePosition;
        private string current;
        private float timer;

        /// <summary>True while an attack animation is still playing (blocks new attacks).</summary>
        public bool IsPlaying => current != null;

        private void Awake()
        {
            if (heldAnchor == null) heldAnchor = transform;
            baseRotation = heldAnchor.localRotation;
            basePosition = heldAnchor.localPosition;
        }

        public void Play(string animName)
        {
            current = animName;
            timer = 0f;
        }

        private void LateUpdate()
        {
            if (current == null) return;

            timer += Time.deltaTime;
            float duration = current == "Bow" ? bowDuration : current == "Throw" ? throwDuration : swingDuration;
            float progress = Mathf.Clamp01(timer / duration);
            float wave = Mathf.Sin(progress * Mathf.PI); // out and back

            heldAnchor.localRotation = baseRotation;
            heldAnchor.localPosition = basePosition;

            switch (current)
            {
                case "Bow": // recoil kick towards the player
                    heldAnchor.localPosition = basePosition + new Vector3(0f, 0f, -0.12f * wave);
                    heldAnchor.localRotation = baseRotation * Quaternion.Euler(14f * wave, 0f, 0f);
                    break;

                case "Throw": // wind-up and release
                    heldAnchor.localRotation = baseRotation * Quaternion.Euler(-75f * wave, 0f, 0f);
                    heldAnchor.localPosition = basePosition + new Vector3(0f, -0.06f * wave, -0.08f * wave);
                    break;

                default: // "Swing" — diagonal slash arc, sweeping FORWARD (user report: it went backward)
                    heldAnchor.localRotation = baseRotation * Quaternion.Euler(85f * wave, 0f, 60f * wave);
                    break;
            }

            if (progress >= 1f) current = null;
        }
    }
}
