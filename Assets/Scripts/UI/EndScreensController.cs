using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace Capistrano
{
    /// <summary>
    /// Game Over (shared health reaches 0) and Win (all 20 coins then reach the Exit) screens.
    /// Buttons are wired at runtime (§3, §8).
    /// </summary>
    public class EndScreensController : MonoBehaviour
    {
        // UI wiring is done at RUNTIME by RuntimeUIBuilder — fields are public by design.
        public GameObject gameOverPanel;
        public GameObject winPanel;
        public Button gameOverRestart;
        public Button gameOverQuit;
        public Button winRestart;
        public Button winQuit;

        private void Start()
        {
            // wire buttons here (Start, not Awake) so RuntimeUIBuilder can assign them in Awake first
            if (gameOverRestart != null) gameOverRestart.onClick.AddListener(() => GameManager.Instance.Restart());
            if (gameOverQuit != null) gameOverQuit.onClick.AddListener(() => GameManager.Instance.QuitGame());
            if (winRestart != null) winRestart.onClick.AddListener(() => GameManager.Instance.Restart());
            if (winQuit != null) winQuit.onClick.AddListener(() => GameManager.Instance.QuitGame());

            if (gameOverPanel != null) gameOverPanel.SetActive(false);
            if (winPanel != null) winPanel.SetActive(false);

            GameManager gm = GameManager.Instance;
            if (gm != null)
            {
                gm.OnGameLost += () =>
                {
                    if (gameOverPanel != null) gameOverPanel.SetActive(true);
                };
                gm.OnGameWon += () =>
                {
                    if (winPanel != null) winPanel.SetActive(true);
                };
            }
        }
    }
}
