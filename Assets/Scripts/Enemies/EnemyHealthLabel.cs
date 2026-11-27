using TMPro;
using UnityEngine;

namespace Capistrano
{
    /// <summary>
    /// Shows an enemy's HP as "current / max" above its head (user request), always facing
    /// the camera. Clears itself once the enemy dies.
    /// </summary>
    public class EnemyHealthLabel : MonoBehaviour
    {
        public TMP_Text label;

        private EnemyHealth health;
        private Camera viewCamera;
        private string lastText = string.Empty;

        private void Awake() => health = GetComponentInParent<EnemyHealth>();

        private void LateUpdate()
        {
            if (health == null) health = GetComponentInParent<EnemyHealth>();
            if (viewCamera == null && Camera.main != null) viewCamera = Camera.main;

            if (label != null)
            {
                // TMP SetText forces a mesh rebuild — only assign when the value changed
                string text = health == null || health.IsDead
                    ? ""
                    : $"{Mathf.CeilToInt(health.CurrentHealth)} / {Mathf.CeilToInt(health.MaxHealth)}";
                if (text != lastText)
                {
                    lastText = text;
                    label.text = text;
                }
            }

            if (viewCamera != null)
            {
                Vector3 toCamera = transform.position - viewCamera.transform.position;
                if (toCamera.sqrMagnitude > 0.0001f)
                    transform.rotation = Quaternion.LookRotation(toCamera); // billboard
            }
        }
    }
}
