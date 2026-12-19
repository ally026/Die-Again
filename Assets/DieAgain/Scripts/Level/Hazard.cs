using System.Collections.Generic;
using UnityEngine;

namespace DieAgain
{
    public enum HazardShape
    {
        Area,  // trigger collider: spikes, fire, electric floor
        Laser  // beam cast from this object's position along a direction
    }

    /// <summary>
    /// CRC: Hazard (Component).
    /// Kills the player on contact and reports the type of death, turns on and off in a timed pattern
    /// (or by switch), ignores the player when they have the matching ability (Heat Resistance for fire,
    /// Charged for electric), and reacts to echoes blocking it: a laser stops at the first echo in its path.
    /// </summary>
    public class Hazard : MonoBehaviour
    {
        [SerializeField] private DeathCause cause = DeathCause.Spikes;
        [SerializeField] private HazardShape shape = HazardShape.Area;

        [Header("Timed pattern")]
        [SerializeField] private bool timed = false;
        [SerializeField] private float onDuration = 1.5f;
        [SerializeField] private float offDuration = 1.5f;
        [SerializeField] private float phaseOffset = 0f;
        [Tooltip("Seconds of flicker warning before the hazard turns on.")]
        [SerializeField] private float warningTime = 0.4f;

        [Header("Switch control")]
        [Tooltip("If set, the hazard switches off while a switch with this id is active.")]
        [SerializeField] private string disabledBySwitchId = "";

        [Header("Ability")]
        [Tooltip("Use the standard mapping: Fire ignores Heat Resistance, Electric ignores Charged.")]
        [SerializeField] private bool useDefaultIgnoreAbility = true;
        [SerializeField] private AbilityType ignoredByAbility = AbilityType.None;

        [Header("Laser")]
        [SerializeField] private Vector2 laserDirection = Vector2.right;
        [SerializeField] private float laserMaxDistance = 20f;
        [SerializeField] private float beamWidth = 0.25f;
        [SerializeField] private LineRenderer beam;

        [Header("Visual")]
        [SerializeField] private SpriteRenderer visual;
        [SerializeField] private bool useCauseColor = true;
        [SerializeField] private Color activeColor = Color.red;
        [SerializeField, Range(0f, 1f)] private float inactiveAlpha = 0.18f;

        public DeathCause Cause => cause;
        public bool IsActive { get; private set; } = true;
        public bool IsOnScreen => visual != null && visual.isVisible;

        private bool _switchDisabled;
        private float _clock;
        private ContactFilter2D _beamFilter;
        private readonly List<RaycastHit2D> _beamHits = new List<RaycastHit2D>(16);

        // ------------------------------------------------------------------ lifecycle

        private void Awake()
        {
            if (useDefaultIgnoreAbility) ignoredByAbility = DeathAbility.AbilityFor(cause);
            if (visual == null) visual = GetComponentInChildren<SpriteRenderer>();
            if (useCauseColor) activeColor = DeathAbility.ColorFor(cause);

            foreach (var c in GetComponents<Collider2D>()) c.isTrigger = true;

            _beamFilter = new ContactFilter2D();
            _beamFilter.NoFilter();
            _beamFilter.useTriggers = true;

            if (shape == HazardShape.Laser && beam == null) beam = CreateBeam();
            _clock = phaseOffset;
            ApplyVisual(IsActive, false);
        }

        private void OnEnable()
        {
            EventBus.Subscribe<SwitchActivatedEvent>(OnSwitchActivated);
            EventBus.Subscribe<SwitchReleasedEvent>(OnSwitchReleased);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<SwitchActivatedEvent>(OnSwitchActivated);
            EventBus.Unsubscribe<SwitchReleasedEvent>(OnSwitchReleased);
        }

        private void Start()
        {
            if (!string.IsNullOrEmpty(disabledBySwitchId)) _switchDisabled = Switch.IsIdActive(disabledBySwitchId);
        }

        private void OnSwitchActivated(SwitchActivatedEvent e)
        {
            if (!string.IsNullOrEmpty(disabledBySwitchId) && e.Id == disabledBySwitchId) _switchDisabled = true;
        }

        private void OnSwitchReleased(SwitchReleasedEvent e)
        {
            if (!string.IsNullOrEmpty(disabledBySwitchId) && e.Id == disabledBySwitchId)
                _switchDisabled = Switch.IsIdActive(disabledBySwitchId);
        }

        // ------------------------------------------------------------------ timing

        private void Update()
        {
            bool warning = false;
            bool active;

            if (_switchDisabled)
            {
                active = false;
            }
            else if (timed)
            {
                float period = Mathf.Max(0.01f, onDuration + offDuration);
                _clock += Time.deltaTime;
                float t = Mathf.Repeat(_clock, period);
                active = t < onDuration;
                warning = !active && t > period - warningTime;
            }
            else
            {
                active = true;
            }

            if (active != IsActive)
            {
                IsActive = active;
                EventBus.Raise(new HazardStateChangedEvent { Hazard = this, Active = active });
            }

            ApplyVisual(IsActive, warning);
        }

        private void ApplyVisual(bool active, bool warning)
        {
            Color c = activeColor;
            if (!active) c.a = warning && Mathf.FloorToInt(Time.time * 16f) % 2 == 0 ? 0.6f : inactiveAlpha;
            if (visual != null) visual.color = c;
            if (beam != null)
            {
                beam.startColor = c;
                beam.endColor = c;
            }
        }

        // ------------------------------------------------------------------ area hazards

        private void OnTriggerEnter2D(Collider2D other) => TryKill(other);
        private void OnTriggerStay2D(Collider2D other) => TryKill(other);

        private void TryKill(Collider2D other)
        {
            if (shape != HazardShape.Area || !IsActive) return;
            var player = other.GetComponentInParent<PlayerController>();
            if (player == null || player.HasAbility(ignoredByAbility)) return;
            player.DeathHandler.Kill(cause);
        }

        // ------------------------------------------------------------------ lasers

        private void FixedUpdate()
        {
            if (shape != HazardShape.Laser) return;
            if (!IsActive)
            {
                if (beam != null) beam.enabled = false;
                return;
            }

            Vector2 origin = transform.position;
            Vector2 dir = laserDirection.sqrMagnitude > 0f ? laserDirection.normalized : Vector2.right;
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            float end = laserMaxDistance;

            _beamHits.Clear();
            Physics2D.BoxCast(origin, new Vector2(0.01f, beamWidth), angle, dir, _beamFilter, _beamHits, laserMaxDistance);
            _beamHits.Sort((a, b) => a.distance.CompareTo(b.distance));

            foreach (var hit in _beamHits)
            {
                var col = hit.collider;
                if (col == null || !col.enabled || col.transform.IsChildOf(transform)) continue;

                var echo = col.GetComponentInParent<Echo>();
                if (echo != null)
                {
                    end = hit.distance;
                    echo.MarkUsed("laser");
                    break;
                }

                var player = col.GetComponentInParent<PlayerController>();
                if (player != null)
                {
                    if (player.HasAbility(ignoredByAbility)) continue;
                    player.DeathHandler.Kill(cause);
                    end = hit.distance;
                    break;
                }

                if (col.isTrigger) continue;
                if (hit.distance <= 0.01f) continue; // emitter mounted inside a wall
                end = hit.distance;
                break;
            }

            if (beam != null)
            {
                beam.enabled = true;
                beam.SetPosition(0, origin);
                beam.SetPosition(1, origin + dir * end);
            }
        }

        private LineRenderer CreateBeam()
        {
            var go = new GameObject("Beam");
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = 2;
            lr.startWidth = beamWidth * 0.6f;
            lr.endWidth = beamWidth * 0.6f;
            lr.sortingOrder = 5;
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (shader != null) lr.material = new Material(shader);
            else if (visual != null) lr.sharedMaterial = visual.sharedMaterial;
            return lr;
        }

        private void OnDrawGizmos()
        {
            if (shape != HazardShape.Laser) return;
            Gizmos.color = Color.red;
            Vector2 dir = laserDirection.sqrMagnitude > 0f ? laserDirection.normalized : Vector2.right;
            Gizmos.DrawLine(transform.position, (Vector2)transform.position + dir * laserMaxDistance);
        }
    }
}
