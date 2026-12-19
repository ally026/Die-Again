using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DieAgain
{
    [System.Serializable]
    public class LevelResult
    {
        public string chamberTitle;
        public float completionTime;
        public int totalDeaths;
        public int usedEchoDeaths;
        public int secretsFound;
        public int secretsTotal;
    }

    /// <summary>
    /// CRC: GameManager (Singleton).
    /// Keeps one shared instance alive for the whole session, tracks the current level,
    /// stores the active checkpoint, tracks deaths against the death budget, fails or restarts
    /// the chamber, keeps the echo list within the level's echo limit, and loads the next scene.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("Timing")]
        [SerializeField] private float respawnDelay = 0.6f;
        [SerializeField] private float respawnInvulnerableTime = 0.35f;
        [SerializeField] private float failRestartDelay = 2.5f;

        [Header("Scenes")]
        [SerializeField] private string mainMenuScene = "MainMenu";

        [Header("Demo")]
        [Tooltip("F2 skips the current chamber. Turn off for a final build if you want.")]
        [SerializeField] private bool allowSkipKey = true;

        [Header("Echo")]
        [Tooltip("Optional. If empty, echoes are built at runtime from the player's sprite.")]
        [SerializeField] private Echo echoPrefab;

        public LevelConfig Config { get; private set; }
        public PlayerController Player { get; private set; }
        public int DeathCount { get; private set; }
        public int DeathBudget => Config != null ? Config.deathBudget : 0;
        public int DeathsRemaining => Config != null ? Mathf.Max(0, Config.deathBudget - DeathCount) : int.MaxValue;
        public Vector2 RespawnPoint { get; private set; }
        public Checkpoint ActiveCheckpoint { get; private set; }
        public bool LevelEnded { get; private set; }
        public bool IsInLevel => Config != null;
        public float RespawnInvulnerableTime => respawnInvulnerableTime;
        public bool IsPaused { get; private set; }

        private readonly List<Echo> _echoes = new List<Echo>();
        public IReadOnlyList<Echo> Echoes => _echoes;
        public int EchoLimit => Config != null ? Config.echoLimit : 0;

        private readonly List<LevelResult> _results = new List<LevelResult>();
        public IReadOnlyList<LevelResult> Results => _results;
        public LevelResult LastResult { get; private set; }

        // ------------------------------------------------------------------ lifecycle

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance == null)
            {
                var prefab = Resources.Load<GameManager>("DieAgain/GameManager");
                if (prefab != null) Instantiate(prefab).name = "GameManager";
                else new GameObject("GameManager").AddComponent<GameManager>();
            }
            AudioManager.EnsureExists();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDestroy()
        {
            if (Instance != this) return;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Instance = null;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            StopAllCoroutines();
            SetPaused(false);
            LevelEnded = false;
            DeathCount = 0;
            _echoes.Clear();
            ActiveCheckpoint = null;

            Config = FindFirstObjectByType<LevelConfig>();
            Player = FindFirstObjectByType<PlayerController>();

            if (Config == null)
            {
                // Menu or non-gameplay scene.
                AudioManager.Instance?.PlayMenuMusic();
                return;
            }

            RespawnPoint = Config.SpawnPosition;
            if (Player != null) Player.transform.position = RespawnPoint;

            EnsureLevelSystems();
            AudioManager.Instance?.PlayLevelMusic(Config.music);
            EventBus.Raise(new LevelStartedEvent { SceneName = scene.name, Config = Config });
        }

        /// <summary>Adds HUD, stats and corruption components if the chamber scene does not have them.</summary>
        private void EnsureLevelSystems()
        {
            GameObject host = null;
            GameObject Host() => host != null ? host : (host = new GameObject("LevelSystems"));

            if (FindFirstObjectByType<HUDController>() == null) Host().AddComponent<HUDController>();
            if (FindFirstObjectByType<LevelStats>() == null) Host().AddComponent<LevelStats>();
            if (FindFirstObjectByType<CorruptionEffects>() == null) Host().AddComponent<CorruptionEffects>();
        }

        private void Update()
        {
            if (!IsInLevel) return;

            if (!LevelEnded && InputReader.PausePressed) SetPaused(!IsPaused);

            if (!LevelEnded && InputReader.RestartPressed)
            {
                RestartChamber();
                return;
            }

            if (InputReader.BackPressed) LoadMainMenu();

            // Demo safety: skip a chamber if a puzzle is too hard to show live.
            if (allowSkipKey && InputReader.SkipPressed)
            {
                StopAllCoroutines();
                LevelEnded = true;
                LoadNextLevel();
            }
        }

        public void SetPaused(bool paused)
        {
            IsPaused = paused;
            Time.timeScale = paused ? 0f : 1f;
            var hud = HUDController.Instance;
            if (hud == null) return;
            if (paused) hud.ShowOverlay("PAUSED", "P  RESUME\nR  RESTART CHAMBER\nESC  MAIN MENU");
            else if (!LevelEnded) hud.HideOverlay();
        }

        // ------------------------------------------------------------------ player registration

        public void RegisterPlayer(PlayerController player)
        {
            Player = player;
        }

        // ------------------------------------------------------------------ checkpoints

        public void SetCheckpoint(Checkpoint checkpoint, Vector2 respawnPosition)
        {
            ActiveCheckpoint = checkpoint;
            RespawnPoint = respawnPosition;
        }

        // ------------------------------------------------------------------ deaths

        /// <summary>Counts a death against the budget. Returns how many deaths are left.</summary>
        public int RegisterDeath()
        {
            DeathCount++;
            return Config != null ? Config.deathBudget - DeathCount : int.MaxValue;
        }

        public void RequestRespawn()
        {
            if (LevelEnded) return;
            StartCoroutine(RespawnRoutine());
        }

        private IEnumerator RespawnRoutine()
        {
            yield return new WaitForSeconds(respawnDelay);
            if (LevelEnded || Player == null) yield break;

            Player.Respawn(RespawnPoint);

            foreach (var echo in _echoes)
            {
                if (echo != null) echo.RestartReplay();
            }

            EventBus.Raise(new PlayerRespawnedEvent { Position = RespawnPoint });
        }

        // ------------------------------------------------------------------ echoes

        public Echo SpawnEcho(Recording recording, Vector2 deathPosition)
        {
            if (Config == null || Config.echoLimit <= 0 || Player == null) return null;

            while (_echoes.Count >= Config.echoLimit)
            {
                var oldest = _echoes[0];
                _echoes.RemoveAt(0);
                if (oldest != null)
                {
                    EventBus.Raise(new EchoRemovedEvent { Echo = oldest, ActiveEchoes = _echoes.Count });
                    oldest.Dissolve();
                }
            }

            Echo echo = echoPrefab != null
                ? Instantiate(echoPrefab, deathPosition, Quaternion.identity)
                : Echo.CreateFromPlayer(Player, deathPosition);

            echo.Init(recording, Config.echoMode, Config.echoesAreSolid, deathPosition, DeathCount);
            _echoes.Add(echo);
            EventBus.Raise(new EchoCreatedEvent { Echo = echo, ActiveEchoes = _echoes.Count });
            return echo;
        }

        // ------------------------------------------------------------------ level flow

        public void FailLevel(string reason)
        {
            if (LevelEnded) return;
            LevelEnded = true;
            EventBus.Raise(new LevelFailedEvent { Reason = reason });
            StartCoroutine(ReloadAfter(failRestartDelay));
        }

        private IEnumerator ReloadAfter(float delay)
        {
            yield return new WaitForSeconds(delay);
            ReloadScene();
        }

        /// <summary>Player chose to restart: resets deaths, echoes, switches, enemies by reloading the chamber.</summary>
        public void RestartChamber()
        {
            if (!IsInLevel) return;
            foreach (var echo in _echoes)
            {
                if (echo != null) echo.Dissolve();
            }
            _echoes.Clear();
            ReloadScene();
        }

        private void ReloadScene()
        {
            StopAllCoroutines();
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        public void CompleteLevel()
        {
            if (LevelEnded) return;
            LevelEnded = true;
            if (Player != null) Player.OnLevelComplete();
            EventBus.Raise(new LevelCompletedEvent { SceneName = SceneManager.GetActiveScene().name });
        }

        public void ReportResults(LevelResult result)
        {
            LastResult = result;
            _results.Add(result);
        }

        public void LoadNextLevel()
        {
            if (Config != null && !string.IsNullOrEmpty(Config.nextSceneName))
            {
                SceneManager.LoadScene(Config.nextSceneName);
                return;
            }

            int next = SceneManager.GetActiveScene().buildIndex + 1;
            if (next < SceneManager.sceneCountInBuildSettings) SceneManager.LoadScene(next);
            else LoadMainMenu();
        }

        public void StartGame()
        {
            _results.Clear();
            int first = SceneManager.GetActiveScene().buildIndex + 1;
            if (first < SceneManager.sceneCountInBuildSettings) SceneManager.LoadScene(first);
            else Debug.LogWarning("Die Again: no chamber scene after the menu in Build Settings.");
        }

        public void LoadMainMenu()
        {
            Time.timeScale = 1f;
            if (Application.CanStreamedLevelBeLoaded(mainMenuScene)) SceneManager.LoadScene(mainMenuScene);
            else SceneManager.LoadScene(0);
        }
    }
}
