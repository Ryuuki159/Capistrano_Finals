using UnityEngine;

namespace Capistrano
{
    /// <summary>
    /// Healthbar appearance (§3): full HP = completely red cylinder, half HP = half red,
    /// 0 HP = uncolored. The red fill is scaled from the bottom.
    /// GEOMETRY GUARD (user report: half white/half red + taller after moving the bar):
    /// the outer/fill alignment and the root scale are ENFORCED every frame, so the visual
    /// can never stay broken after the user repositions the healthbar.
    /// </summary>
    public class HealthbarCylinderVisual : MonoBehaviour
    {
        [SerializeField] private Transform redFill;   // the red child cylinder
        [SerializeField] private Transform outerFill; // the empty outer cylinder

        private HealthSystem health;
        private float fraction = 1f;

        private void Awake()
        {
            health = FindFirstObjectByType<HealthSystem>();
            if (health != null)
            {
                health.OnHealthChanged += HandleHealthChanged;
                fraction = health.Fraction;
            }

            // SELF-REPAIR wiring (user report: the bar broke after the healthbar was moved) —
            // if the serialized references are lost, find the cylinders by name
            if (redFill == null)
            {
                Transform t = transform.Find("FillRed");
                if (t == null) foreach (Transform c in transform) if (c.name.ToLower().Contains("red")) { t = c; break; }
                if (t != null) redFill = t;
            }
            if (outerFill == null)
            {
                Transform t = transform.Find("Outer");
                if (t == null) foreach (Transform c in transform) if (c.name.ToLower().Contains("outer")) { t = c; break; }
                if (t != null) outerFill = t;
            }
        }

        private void HandleHealthChanged(float current, float max)
        {
            fraction = max <= 0f ? 0f : Mathf.Clamp01(current / max);
        }

        private void LateUpdate()
        {
            // POLL the live value every frame — no event reliance. The previous version read
            // the health value once at Awake (before HealthSystem.Awake initialized it),
            // leaving the fill stuck near zero: all-white bar (user report, ImageRef/11+12)
            if (health == null) health = FindFirstObjectByType<HealthSystem>();
            if (health != null) fraction = health.Fraction;

            // enforce the fill geometry — fixes half-white/half-red after manual moves
            if (redFill != null)
            {
                redFill.localScale = new Vector3(1f, Mathf.Max(0.001f, fraction), 1f);
                redFill.localPosition = new Vector3(0f, -(1f - fraction), 0f);
            }

            // enforce the outer core geometry
            if (outerFill != null)
            {
                outerFill.localScale = new Vector3(0.92f, 1f, 0.92f);
                outerFill.localPosition = Vector3.zero;
            }
        }
    }
}
