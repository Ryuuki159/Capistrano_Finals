using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Capistrano
{
    /// <summary>
    /// Central game state: coin tracking, win/lose, Aggro_Change broadcast.
    /// Phase 1 of plans.md.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        public enum GameState { Playing, Won, Lost }

        public const int TotalCoins = 20;

        [Header("State")]
        [SerializeField] private GameState state = GameState.Playing;
        [SerializeField] private int coinsCollected;

        // Registry populated by the entities themselves on Awake.
        public StatusEffectSystem PlayerEffects { get; private set; }
        public StatusEffectSystem HealthbarEffects { get; private set; }
        public Transform PlayerTransform { get; private set; }
        public Transform HealthbarTransform { get; private set; }

        // Aggro_Change: enemies target the HEALTHBAR instead of the PLAYER.
        private float aggroEndTime = float.NegativeInfinity;
        public bool IsAggroChangedActive => Time.time < aggroEndTime && state == GameState.Playing;
        public float AggroRemaining => Mathf.Max(0f, aggroEndTime - Time.time);

        public GameState State => state;
        public int CoinsCollected => coinsCollected;
        public bool AllCoinsCollected => coinsCollected >= TotalCoins;

        public event Action<int> OnCoinsChanged;
        public event Action<float> OnAggroChangeStarted; // duration seconds
        public event Action OnGameWon;
        public event Action OnGameLost;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;

            // vary the roll seed every session — the editor reuses the same seed per session,
            // which produced identical buff streaks (user report: only Damage_Dwn ever rolled)
            UnityEngine.Random.InitState((int)System.DateTime.Now.Ticks);
        }

        private void Start()
        {
            OnCoinsChanged?.Invoke(coinsCollected);
        }

        public void RegisterPlayer(Transform player, StatusEffectSystem effects)
        {
            PlayerTransform = player;
            PlayerEffects = effects;
        }

        public void RegisterHealthbar(Transform healthbar, StatusEffectSystem effects)
        {
            HealthbarTransform = healthbar;
            HealthbarEffects = effects;
        }

        public void AddCoin()
        {
            if (state != GameState.Playing) return;
            coinsCollected = Mathf.Clamp(coinsCollected + 1, 0, TotalCoins);
            OnCoinsChanged?.Invoke(coinsCollected);
        }

        /// <summary>Aggro_Change (20 s): all enemies switch target to the Healthbar. No target roll (locked decision).</summary>
        public void SetAggroChange(float duration)
        {
            if (state != GameState.Playing) return;
            aggroEndTime = Time.time + duration;
            OnAggroChangeStarted?.Invoke(duration);
        }

        public void Win()
        {
            if (state != GameState.Playing) return;
            state = GameState.Won;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            OnGameWon?.Invoke();
        }

        public void Lose()
        {
            if (state != GameState.Playing) return;
            state = GameState.Lost;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            OnGameLost?.Invoke();
        }

        public void Restart()
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        public void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
