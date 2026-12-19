using System.Collections.Generic;
using UnityEngine;

namespace DieAgain
{
    /// <summary>
    /// CRC: LevelStats (Component).
    /// Tracks completion time, total deaths, deaths that created an echo the player actually used
    /// (held a switch, blocked a laser, distracted an enemy or was stood on), and secrets found.
    /// Shows the summary screen when the level is completed and passes the results to the GameManager
    /// before the next level loads.
    /// </summary>
    public class LevelStats : MonoBehaviour
    {
        [SerializeField] private float confirmDelay = 0.8f;

        public float ElapsedTime => _completed ? _completionTime : Time.time - _startTime;
        public int Deaths { get; private set; }
        public int UsedEchoDeaths => _usedEchoDeaths.Count;
        public int SecretsFound { get; private set; }
        public int SecretsTotal { get; private set; }

        private float _startTime;
        private float _completionTime;
        private bool _completed;
        private float _confirmTimer;
        private string _chamberTitle = "";
        private readonly HashSet<int> _usedEchoDeaths = new HashSet<int>();

        private void OnEnable()
        {
            EventBus.Subscribe<LevelStartedEvent>(OnLevelStarted);
            EventBus.Subscribe<PlayerDiedEvent>(OnPlayerDied);
            EventBus.Subscribe<EchoUsedEvent>(OnEchoUsed);
            EventBus.Subscribe<SecretFoundEvent>(OnSecretFound);
            EventBus.Subscribe<LevelCompletedEvent>(OnLevelCompleted);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<LevelStartedEvent>(OnLevelStarted);
            EventBus.Unsubscribe<PlayerDiedEvent>(OnPlayerDied);
            EventBus.Unsubscribe<EchoUsedEvent>(OnEchoUsed);
            EventBus.Unsubscribe<SecretFoundEvent>(OnSecretFound);
            EventBus.Unsubscribe<LevelCompletedEvent>(OnLevelCompleted);
        }

        private void OnLevelStarted(LevelStartedEvent e)
        {
            _startTime = Time.time;
            _completed = false;
            Deaths = 0;
            SecretsFound = 0;
            _usedEchoDeaths.Clear();
            _chamberTitle = e.Config != null ? e.Config.chamberTitle : "";
            SecretsTotal = FindObjectsByType<Secret>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Length;
        }

        private void OnPlayerDied(PlayerDiedEvent e) => Deaths++;

        private void OnEchoUsed(EchoUsedEvent e)
        {
            if (e.Echo != null) _usedEchoDeaths.Add(e.Echo.DeathIndex);
        }

        private void OnSecretFound(SecretFoundEvent e) => SecretsFound++;

        private void OnLevelCompleted(LevelCompletedEvent e)
        {
            _completed = true;
            _completionTime = Time.time - _startTime;
            _confirmTimer = confirmDelay;

            var hud = HUDController.Instance;
            if (hud != null) hud.ShowOverlay("CHAMBER COMPLETE", BuildSummary() + "\n\nPRESS ENTER TO CONTINUE");
        }

        public LevelResult BuildResult() => new LevelResult
        {
            chamberTitle = _chamberTitle,
            completionTime = ElapsedTime,
            totalDeaths = Deaths,
            usedEchoDeaths = UsedEchoDeaths,
            secretsFound = SecretsFound,
            secretsTotal = SecretsTotal
        };

        private string BuildSummary()
        {
            float t = ElapsedTime;
            int minutes = Mathf.FloorToInt(t / 60f);
            float seconds = t - minutes * 60f;
            string secrets = SecretsTotal > 0 ? $"\nSECRETS FOUND      {SecretsFound} / {SecretsTotal}" : "";
            return $"TIME               {minutes:00}:{seconds:00.0}" +
                   $"\nDEATHS             {Deaths}" +
                   $"\nINTENTIONAL DEATHS {UsedEchoDeaths}  (deaths whose echo was used)" +
                   secrets;
        }

        private void Update()
        {
            if (!_completed) return;
            _confirmTimer -= Time.unscaledDeltaTime;
            if (_confirmTimer > 0f || !InputReader.ConfirmPressed) return;

            _completed = false; // only once
            var gm = GameManager.Instance;
            if (gm == null) return;
            gm.ReportResults(BuildResult());
            gm.LoadNextLevel();
        }
    }
}
