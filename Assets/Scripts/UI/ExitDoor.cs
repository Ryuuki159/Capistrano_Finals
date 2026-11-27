using UnityEngine;
using TMPro;

namespace Capistrano
{
    /// <summary>
    /// Exit door (§8): locked until all 20 coins are collected; entering it then wins the game.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class ExitDoor : MonoBehaviour
    {
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private Renderer doorRenderer;
        [SerializeField] private Material lockedMaterial;   // red (assigned by ProjectBootstrap)
        [SerializeField] private Material unlockedMaterial; // green

        private BoxCollider solidBlock;

        private void Start()
        {
            // the solid (non-trigger) collider physically blocks the doorway while locked
            foreach (BoxCollider col in GetComponents<BoxCollider>())
            {
                if (!col.isTrigger) { solidBlock = col; break; }
            }

            if (doorRenderer != null && lockedMaterial != null) doorRenderer.sharedMaterial = lockedMaterial;
            if (GameManager.Instance != null)
                GameManager.Instance.OnCoinsChanged += HandleCoinsChanged;
            Refresh(GameManager.Instance != null ? GameManager.Instance.CoinsCollected : 0);
        }

        private void HandleCoinsChanged(int coins) => Refresh(coins);

        private void Refresh(int coins)
        {
            bool unlocked = GameManager.Instance != null && GameManager.Instance.AllCoinsCollected;
            if (doorRenderer != null && unlockedMaterial != null && unlocked)
                doorRenderer.sharedMaterial = unlockedMaterial;
            if (solidBlock != null)
                solidBlock.enabled = !unlocked; // blocked while locked, passable once all 20 coins are in
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!other.CompareTag("Player")) return;
            if (GameManager.Instance == null) return;
            if (GameManager.Instance.AllCoinsCollected) // win only after all 20 coins (§8)
                GameManager.Instance.Win();
        }
    }
}
