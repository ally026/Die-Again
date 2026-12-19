using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace DieAgain
{
    /// <summary>
    /// CRC: HUDController (Component).
    /// Shows remaining deaths, number of active echoes and the current ability with its timer, updates
    /// itself when deaths, echoes or abilities change, and shows short terminal messages and warnings
    /// in the chamber (which CorruptionEffects distorts as corruption rises). Builds its own UI if no
    /// Text references are assigned.
    /// </summary>
    public class HUDController : MonoBehaviour
    {
        [Header("Optional references (built automatically if empty)")]
        [SerializeField] private Text deathsText;
        [SerializeField] private Text echoesText;
        [SerializeField] private Text abilityText;
        [SerializeField] private Text titleText;
        [SerializeField] private Text terminalText;
        [SerializeField] private Text hintText;
        [SerializeField] private Image overlayPanel;
        [SerializeField] private Text overlayTitle;
        [SerializeField] private Text overlayBody;

        [Header("Style")]
        [SerializeField] private Color statColor = new Color(0.85f, 0.95f, 1f);
        [SerializeField] private Color warningColor = new Color(1f, 0.35f, 0.3f);
        [SerializeField] private Color terminalColor = new Color(0.4f, 1f, 0.6f);
        [SerializeField] private string controlsHint = "A/D MOVE   SPACE JUMP   E INTERACT   P PAUSE   R RESTART   ESC MENU";

        public static HUDController Instance { get; private set; }

        private string _terminalMessage = "";
        private float _terminalTimer;
        private float _glitch;
        private float _glitchTick;
        private float _titleTimer;
        private Vector2 _statsBasePos;
        private Image _fader;
        private float _fade;
        private bool _echoHintShown;

        private const string GlitchChars = "#%&@$!?/\\|<>01";

        // ------------------------------------------------------------------ lifecycle

        private void Awake()
        {
            Instance = this;
            if (deathsText == null) BuildUI();
            _statsBasePos = deathsText.rectTransform.anchoredPosition;
            HideOverlay();
            terminalText.text = "";
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void OnEnable()
        {
            EventBus.Subscribe<LevelStartedEvent>(OnLevelStarted);
            EventBus.Subscribe<PlayerDiedEvent>(OnPlayerDied);
            EventBus.Subscribe<EchoCreatedEvent>(OnEchoCreated);
            EventBus.Subscribe<EchoRemovedEvent>(OnEchoRemoved);
            EventBus.Subscribe<AbilityChangedEvent>(OnAbilityChanged);
            EventBus.Subscribe<TerminalMessageEvent>(OnTerminalMessage);
            EventBus.Subscribe<CorruptionChangedEvent>(OnCorruptionChanged);
            EventBus.Subscribe<LevelFailedEvent>(OnLevelFailed);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<LevelStartedEvent>(OnLevelStarted);
            EventBus.Unsubscribe<PlayerDiedEvent>(OnPlayerDied);
            EventBus.Unsubscribe<EchoCreatedEvent>(OnEchoCreated);
            EventBus.Unsubscribe<EchoRemovedEvent>(OnEchoRemoved);
            EventBus.Unsubscribe<AbilityChangedEvent>(OnAbilityChanged);
            EventBus.Unsubscribe<TerminalMessageEvent>(OnTerminalMessage);
            EventBus.Unsubscribe<CorruptionChangedEvent>(OnCorruptionChanged);
            EventBus.Unsubscribe<LevelFailedEvent>(OnLevelFailed);
        }

        private void Start() => RefreshStats();

        // ------------------------------------------------------------------ event handlers

        private void OnLevelStarted(LevelStartedEvent e)
        {
            _fade = 1f;
            _echoHintShown = false;
            titleText.text = e.Config != null ? e.Config.chamberTitle.ToUpperInvariant() : "";
            _titleTimer = 4f;
            HideOverlay();
            RefreshStats();
        }

        private void OnPlayerDied(PlayerDiedEvent e)
        {
            RefreshStats();
            if (e.DeathsRemaining == 1) ShowTerminalMessage("WARNING: ONE DEATH REMAINING.", 2.5f);
            else if (e.DeathsRemaining == 0) ShowTerminalMessage("WARNING: NO DEATHS REMAINING. THE NEXT ONE IS FINAL.", 3f);
        }

        private void OnEchoCreated(EchoCreatedEvent e)
        {
            RefreshStats();
            if (_echoHintShown) return;
            _echoHintShown = true;
            var cfg = GameManager.Instance != null ? GameManager.Instance.Config : null;
            string how = cfg != null && cfg.echoMode == EchoMode.Replay
                ? "ECHO CREATED. IT WILL REPLAY YOUR LAST LIFE."
                : "ECHO CREATED. YOUR LAST LIFE STAYS WHERE IT FELL.";
            ShowTerminalMessage(how, 3.5f);
        }
        private void OnEchoRemoved(EchoRemovedEvent e) => RefreshStats();
        private void OnAbilityChanged(AbilityChangedEvent e) => RefreshStats();
        private void OnTerminalMessage(TerminalMessageEvent e) => ShowTerminalMessage(e.Text, e.Duration);
        private void OnCorruptionChanged(CorruptionChangedEvent e) => SetGlitch(e.Level);

        private void OnLevelFailed(LevelFailedEvent e)
        {
            ShowOverlay("CHAMBER FAILED", e.Reason.ToUpperInvariant() + "\n\nRESETTING CHAMBER...");
        }

        // ------------------------------------------------------------------ public API

        public void ShowTerminalMessage(string message, float duration)
        {
            if (string.IsNullOrEmpty(message)) return;
            _terminalMessage = "> " + message;
            _terminalTimer = duration;
            terminalText.text = _terminalMessage;
        }

        public void ShowOverlay(string title, string body)
        {
            overlayPanel.gameObject.SetActive(true);
            overlayTitle.text = title;
            overlayBody.text = body;
        }

        public void HideOverlay()
        {
            if (overlayPanel != null) overlayPanel.gameObject.SetActive(false);
        }

        /// <summary>Called through CorruptionChanged. 0 = clean text, 1 = heavily distorted.</summary>
        public void SetGlitch(float level) => _glitch = Mathf.Clamp01(level);

        public void RefreshStats()
        {
            var gm = GameManager.Instance;
            if (gm == null || !gm.IsInLevel) return;

            int remaining = gm.DeathsRemaining;
            deathsText.text = $"DEATHS LEFT  {remaining} / {gm.DeathBudget}";
            deathsText.color = remaining <= 1 ? warningColor : statColor;

            int echoes = 0;
            foreach (var e in gm.Echoes) if (e != null) echoes++;
            echoesText.text = $"ECHOES  {echoes} / {gm.EchoLimit}";
        }

        // ------------------------------------------------------------------ per frame

        private void Update()
        {
            if (_fader != null)
            {
                _fade = Mathf.MoveTowards(_fade, 0f, Time.unscaledDeltaTime * 1.6f);
                _fader.color = new Color(0f, 0f, 0f, _fade);
                _fader.gameObject.SetActive(_fade > 0f);
            }
            UpdateAbility();
            UpdateTerminal();
            UpdateTitle();
            JitterStats();
        }

        private void UpdateAbility()
        {
            var gm = GameManager.Instance;
            var ability = gm != null && gm.Player != null ? gm.Player.Ability : null;
            if (ability != null && ability.IsActive)
            {
                abilityText.text = $"{DeathAbility.DisplayName(ability.Active)}  {ability.TimeRemaining:0.0}s";
                abilityText.color = DeathAbility.ColorFor(ability.Active);
            }
            else if (ability != null && ability.Pending != AbilityType.None)
            {
                abilityText.text = $"NEXT LIFE: {DeathAbility.DisplayName(ability.Pending)}";
                abilityText.color = DeathAbility.ColorFor(ability.Pending);
            }
            else
            {
                abilityText.text = "";
            }
        }

        private void UpdateTerminal()
        {
            if (_terminalTimer <= 0f) return;
            _terminalTimer -= Time.deltaTime;

            var c = terminalColor;
            c.a = Mathf.Clamp01(_terminalTimer / 0.4f);
            terminalText.color = c;

            if (_glitch > 0.2f)
            {
                _glitchTick -= Time.deltaTime;
                if (_glitchTick <= 0f)
                {
                    _glitchTick = 0.08f;
                    terminalText.text = Distort(_terminalMessage, _glitch * 0.25f);
                }
            }

            if (_terminalTimer <= 0f) terminalText.text = "";
        }

        private void UpdateTitle()
        {
            if (_titleTimer <= 0f) return;
            _titleTimer -= Time.deltaTime;
            var c = titleText.color;
            c.a = Mathf.Clamp01(_titleTimer);
            titleText.color = c;
        }

        private void JitterStats()
        {
            if (_glitch < 0.5f || Random.value > _glitch * 0.08f)
            {
                deathsText.rectTransform.anchoredPosition = _statsBasePos;
                return;
            }
            deathsText.rectTransform.anchoredPosition = _statsBasePos + Random.insideUnitCircle * 6f * _glitch;
        }

        private static string Distort(string s, float chance)
        {
            var sb = new StringBuilder(s.Length);
            foreach (char ch in s)
            {
                if (ch != ' ' && Random.value < chance) sb.Append(GlitchChars[Random.Range(0, GlitchChars.Length)]);
                else sb.Append(ch);
            }
            return sb.ToString();
        }

        // ------------------------------------------------------------------ construction

        private void BuildUI()
        {
            var canvas = UIFactory.CreateCanvas("HUD", 10, transform);
            var root = canvas.transform;

            UIFactory.CreateVignette(root);
            UIFactory.CreateBox(root, "StatsBack", new Vector2(0f, 1f), new Vector2(20f, -16f),
                new Vector2(560f, 170f), new Color(0.03f, 0.05f, 0.09f, 0.55f));

            deathsText = UIFactory.CreateText(root, "Deaths", "", 34, new Vector2(0f, 1f), new Vector2(40f, -30f),
                new Vector2(700f, 50f), TextAnchor.UpperLeft, statColor);
            echoesText = UIFactory.CreateText(root, "Echoes", "", 34, new Vector2(0f, 1f), new Vector2(40f, -80f),
                new Vector2(700f, 50f), TextAnchor.UpperLeft, statColor);
            abilityText = UIFactory.CreateText(root, "Ability", "", 34, new Vector2(0f, 1f), new Vector2(40f, -130f),
                new Vector2(900f, 50f), TextAnchor.UpperLeft, statColor);

            titleText = UIFactory.CreateText(root, "Title", "", 56, new Vector2(0.5f, 1f), new Vector2(0f, -40f),
                new Vector2(1400f, 80f), TextAnchor.UpperCenter, Color.white);
            terminalText = UIFactory.CreateText(root, "Terminal", "", 36, new Vector2(0.5f, 1f), new Vector2(0f, -140f),
                new Vector2(1500f, 120f), TextAnchor.UpperCenter, terminalColor);
            hintText = UIFactory.CreateText(root, "Hint", controlsHint, 24, new Vector2(0.5f, 0f), new Vector2(0f, 24f),
                new Vector2(1800f, 40f), TextAnchor.LowerCenter, new Color(1f, 1f, 1f, 0.5f));

            overlayPanel = UIFactory.CreatePanel(root, "Overlay", new Color(0f, 0f, 0f, 0.82f));
            overlayTitle = UIFactory.CreateText(overlayPanel.transform, "OverlayTitle", "", 72, new Vector2(0.5f, 0.5f),
                new Vector2(0f, 160f), new Vector2(1600f, 100f), TextAnchor.MiddleCenter, Color.white);
            overlayBody = UIFactory.CreateText(overlayPanel.transform, "OverlayBody", "", 36, new Vector2(0.5f, 0.5f),
                new Vector2(0f, -60f), new Vector2(1200f, 420f), TextAnchor.UpperCenter, new Color(0.85f, 0.95f, 1f));

            _fader = UIFactory.CreatePanel(root, "Fader", Color.black);
            _fade = 1f;
        }
    }
}
