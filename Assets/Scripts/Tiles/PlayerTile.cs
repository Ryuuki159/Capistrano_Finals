using UnityEngine;

namespace Capistrano
{
    /// <summary>
    /// Player_Tile (user-added white tile): the player spawns on this tile.
    /// Positions the player here as soon as the game starts.
    /// </summary>
    public class PlayerTile : MonoBehaviour
    {
        [SerializeField] private float spawnHeight = 0.05f;

        private void Start()
        {
            GameManager gm = GameManager.Instance;
            if (gm == null || gm.PlayerTransform == null)
            {
                // player not registered yet — retry next frame
                StartCoroutine(PlaceWhenReady());
                return;
            }
            PlacePlayer(gm);
        }

        private System.Collections.IEnumerator PlaceWhenReady()
        {
            while (GameManager.Instance == null || GameManager.Instance.PlayerTransform == null)
                yield return null;
            PlacePlayer(GameManager.Instance);
        }

        private void PlacePlayer(GameManager gm)
        {
            gm.PlayerTransform.position = transform.position + Vector3.up * spawnHeight;
            Debug.Log($"[Capistrano][Runtime] player spawned at Player_Tile ({transform.position})");
        }
    }
}
