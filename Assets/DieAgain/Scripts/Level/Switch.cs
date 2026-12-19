using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DieAgain
{
    public enum SwitchType
    {
        Button,          // press E in range
        PressurePlate,   // active while the player or an echo stands on it
        PoweredTerminal  // press E in range while Charged
    }

    /// <summary>
    /// CRC: Switch (Component).
    /// Activates when pressed by the player or held down by an echo. Supports buttons, pressure plates
    /// and powered terminals that need the Charged ability. Raises SwitchActivated and SwitchReleased
    /// with its id so doors, hazards and exits can react without a direct reference.
    /// </summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public class Switch : MonoBehaviour
    {
        [SerializeField] private string switchId = "A";
        [SerializeField] private SwitchType type = SwitchType.Button;

        [Header("Button")]
        [Tooltip("Stays on after one press. If off, each press toggles it.")]
        [SerializeField] private bool latching = true;
        [Tooltip("Seconds before a pressed button pops back up. 0 = never.")]
        [SerializeField] private float autoReleaseAfter = 0f;

        [Header("Visual")]
        [SerializeField] private SpriteRenderer visual;
        [SerializeField] private Color offColor = new Color(0.8f, 0.25f, 0.25f);
        [SerializeField] private Color onColor = new Color(0.3f, 1f, 0.45f);

        private static readonly List<Switch> AllSwitches = new List<Switch>();
        public static IReadOnlyList<Switch> All => AllSwitches;

        public string Id => switchId;
        public SwitchType Type => type;
        public bool IsActive { get; private set; }

        private BoxCollider2D _area;
        private ContactFilter2D _plateFilter;
        private readonly List<Collider2D> _hits = new List<Collider2D>(8);
        private Coroutine _autoRelease;

        // ------------------------------------------------------------------ lifecycle

        private void Awake()
        {
            _area = GetComponent<BoxCollider2D>();
            _area.isTrigger = true;
            if (visual == null) visual = GetComponentInChildren<SpriteRenderer>();

            _plateFilter = new ContactFilter2D();
            _plateFilter.NoFilter();
            _plateFilter.useTriggers = true;

            if (type == SwitchType.PoweredTerminal)
            {
                offColor = new Color(0.25f, 0.3f, 0.45f);
                onColor = new Color(0.45f, 0.8f, 1f);
            }
            UpdateVisual();
        }

        private void OnEnable() => AllSwitches.Add(this);
        private void OnDisable() => AllSwitches.Remove(this);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => AllSwitches.Clear();

        // ------------------------------------------------------------------ queries used by others

        public static bool IsIdActive(string id)
        {
            foreach (var s in AllSwitches)
            {
                if (s.IsActive && s.switchId == id) return true;
            }
            return false;
        }

        /// <summary>Finds the nearest button or terminal within reach and presses it. Pressure plates are ignored.</summary>
        public static bool TryInteractNear(IPlayerActor actor, Vector2 position, float radius)
        {
            Switch best = null;
            float bestDistance = radius;
            foreach (var s in AllSwitches)
            {
                if (s.type == SwitchType.PressurePlate) continue;
                Vector2 closest = s._area != null ? (Vector2)s._area.bounds.ClosestPoint(position) : (Vector2)s.transform.position;
                float d = Vector2.Distance(position, closest);
                if (d <= bestDistance)
                {
                    bestDistance = d;
                    best = s;
                }
            }
            return best != null && best.Interact(actor);
        }

        // ------------------------------------------------------------------ interaction

        public bool Interact(IPlayerActor actor)
        {
            switch (type)
            {
                case SwitchType.Button:
                    if (!IsActive) Activate(actor);
                    else if (!latching) Release();
                    return true;

                case SwitchType.PoweredTerminal:
                    if (IsActive) return false;
                    if (actor != null && actor.HasAbility(AbilityType.Charged))
                    {
                        Activate(actor);
                        Say("TERMINAL POWERED.");
                        return true;
                    }
                    if (actor == null || !actor.IsEcho) Say("TERMINAL OFFLINE. NO POWER SOURCE.");
                    return false;

                default:
                    return false;
            }
        }

        private void FixedUpdate()
        {
            if (type != SwitchType.PressurePlate) return;

            IPlayerActor presser = FindPresser();
            if (presser != null && !IsActive) Activate(presser);
            else if (presser == null && IsActive) Release();
        }

        private IPlayerActor FindPresser()
        {
            Bounds b = _area.bounds;
            Vector2 center = new Vector2(b.center.x, b.center.y + 0.25f);
            Vector2 size = new Vector2(b.size.x * 0.9f, b.size.y + 0.5f);

            _hits.Clear();
            Physics2D.OverlapBox(center, size, 0f, _plateFilter, _hits);

            IPlayerActor found = null;
            foreach (var hit in _hits)
            {
                if (hit == null || hit == _area || !hit.enabled) continue;
                var echo = hit.GetComponentInParent<Echo>();
                if (echo != null) return echo; // prefer crediting an echo
                var player = hit.GetComponentInParent<PlayerController>();
                if (player != null && player.Body.simulated) found = player;
            }
            return found;
        }

        private void Activate(IPlayerActor by)
        {
            IsActive = true;
            UpdateVisual();

            bool byEcho = by != null && by.IsEcho;
            if (by is Echo echo) echo.MarkUsed("switch");

            EventBus.Raise(new SwitchActivatedEvent { Id = switchId, Source = this, ByEcho = byEcho });

            if (type == SwitchType.Button && autoReleaseAfter > 0f)
            {
                if (_autoRelease != null) StopCoroutine(_autoRelease);
                _autoRelease = StartCoroutine(ReleaseLater(autoReleaseAfter));
            }
        }

        private IEnumerator ReleaseLater(float seconds)
        {
            yield return new WaitForSeconds(seconds);
            _autoRelease = null;
            if (IsActive) Release();
        }

        private void Release()
        {
            IsActive = false;
            UpdateVisual();
            EventBus.Raise(new SwitchReleasedEvent { Id = switchId, Source = this });
        }

        private void UpdateVisual()
        {
            if (visual != null) visual.color = IsActive ? onColor : offColor;
        }

        private static void Say(string text) => EventBus.Raise(new TerminalMessageEvent { Text = text, Duration = 2f });

        private void OnDrawGizmos()
        {
            Gizmos.color = type == SwitchType.PressurePlate ? Color.green : Color.yellow;
            var col = GetComponent<BoxCollider2D>();
            if (col != null) Gizmos.DrawWireCube(col.bounds.center, col.bounds.size);
        }
    }
}
