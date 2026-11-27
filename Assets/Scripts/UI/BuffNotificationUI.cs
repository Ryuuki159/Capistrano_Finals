using System.Text;
using UnityEngine;
using TMPro;

namespace Capistrano
{
    /// <summary>
    /// §7 notification: on pickup, a short popup shows which buff/debuff, its duration and
    /// the single entity it applied to. While any effect is active, a small persistent
    /// countdown stays visible (buff name + time remaining only, per user request).
    /// Both live on dark backing panels that auto-size to fit their text and only show
    /// when needed; the announce popup fades quickly (user request).
    /// </summary>
    public class BuffNotificationUI : MonoBehaviour
    {
        // UI wiring is done at RUNTIME by RuntimeUIBuilder — fields are public by design.
        public TMP_Text activeEffectsText;
        public GameObject activePanel;
        public TMP_Text announceText;
        public GameObject announcePanel;
        [SerializeField] private float announceDuration = 1.5f; // disappears sooner (user request)

        private float announceUntil;
        private string lastActiveText = string.Empty;

        public void Announce(string buffName, float duration, string target)
        {
            if (announceText != null)
            {
                announceText.text = $"{buffName}  ({duration:0}s)  →  {target}";
                announceText.gameObject.SetActive(true);
            }
            if (announcePanel != null)
            {
                announcePanel.SetActive(true);
                FitPanel(announcePanel.GetComponent<RectTransform>(), announceText, 28f, 14f);
            }
            announceUntil = Time.time + announceDuration;
        }

        private void Update()
        {
            bool announceExpired = Time.time > announceUntil;
            if (announceExpired)
            {
                if (announceText != null && announceText.gameObject.activeSelf)
                    announceText.gameObject.SetActive(false);
                if (announcePanel != null && announcePanel.activeSelf)
                    announcePanel.SetActive(false);
            }

            if (activeEffectsText == null) return;

            StringBuilder sb = new StringBuilder();
            GameManager gm = GameManager.Instance;
            if (gm != null)
            {
                AppendEffects(sb, gm.PlayerEffects);
                AppendEffects(sb, gm.HealthbarEffects);
                if (gm.IsAggroChangedActive)
                    sb.AppendLine($"Aggro Change  {gm.AggroRemaining:0.0}s");
            }

            activeEffectsText.text = sb.ToString();

            if (activePanel != null)
            {
                // only re-layout when the text actually changed (TMP regen + preferred-size
                // calculation every frame was causing lag)
                bool hasContent = sb.Length > 0;
                activePanel.SetActive(hasContent);
                if (hasContent && sb.ToString() != lastActiveText)
                {
                    lastActiveText = sb.ToString();
                    FitPanel(activePanel.GetComponent<RectTransform>(), activeEffectsText, 30f, 20f);
                }
            }
        }

        /// <summary>Sizes a backing panel so it just fits its text (user request).</summary>
        private static void FitPanel(RectTransform panel, TMP_Text text, float padX, float padY)
        {
            if (panel == null || text == null) return;
            string content = text.text.Length > 0 ? text.text : " ";
            Vector2 preferred = text.GetPreferredValues(content);
            panel.sizeDelta = new Vector2(preferred.x + padX, preferred.y + padY);
        }

        private void AppendEffects(StringBuilder sb, StatusEffectSystem fx)
        {
            if (fx == null) return;
            foreach (StatusEffectSystem.EffectType type in
                     (StatusEffectSystem.EffectType[])System.Enum.GetValues(typeof(StatusEffectSystem.EffectType)))
            {
                float remaining = fx.Remaining(type);
                if (remaining > 0f)
                    sb.AppendLine($"{type.ToString().Replace('_', ' ')}  {remaining:0.0}s"); // name + time left
            }
        }
    }
}
