using System.Collections.Generic;
using UnityEngine;

namespace DieAgain
{
    /// <summary>
    /// Security sensor beam ("block sensors" in the proposal). When the live player breaks the beam it
    /// raises an alarm signal through the EventBus, using the same SwitchActivated event as switches, so
    /// a Door can lock down on it. An echo standing in the beam blocks it, which hides the player.
    /// By default the alarm stays on until the player respawns.
    /// </summary>
    public class SecuritySensor : MonoBehaviour
    {
        [SerializeField] private string alarmId = "ALARM";
        [SerializeField] private Vector2 direction = Vector2.up;
        [SerializeField] private float range = 7f;
        [SerializeField] private float beamWidth = 0.8f;
        [Tooltip("Keep the alarm on until the player respawns.")]
        [SerializeField] private bool latchUntilRespawn = true;

        [Header("Visual")]
        [SerializeField] private SpriteRenderer visual;
        [SerializeField] private Color idleColor = new Color(0.3f, 1f, 0.55f, 0.35f);
        [SerializeField] private Color alarmColor = new Color(1f, 0.15f, 0.15f, 0.6f);
        [SerializeField] private Color blockedColor = new Color(0.35f, 0.9f, 1f, 0.25f);

        public bool AlarmOn { get; private set; }
        public string AlarmId => alarmId;

        private LineRenderer _beam;
        private ContactFilter2D _filter;
        private readonly List<RaycastHit2D> _hits = new List<RaycastHit2D>(16);

        private void Awake()
        {
            if (visual == null) visual = GetComponentInChildren<SpriteRenderer>();
            _filter = new ContactFilter2D();
            _filter.NoFilter();
            _filter.useTriggers = true;
            _beam = CreateBeam();
        }

        private void OnEnable() => EventBus.Subscribe<PlayerRespawnedEvent>(OnRespawned);
        private void OnDisable() => EventBus.Unsubscribe<PlayerRespawnedEvent>(OnRespawned);

        private void OnRespawned(PlayerRespawnedEvent e)
        {
            if (AlarmOn) SetAlarm(false);
        }

        private void FixedUpdate()
        {
            Vector2 origin = transform.position;
            Vector2 dir = direction.sqrMagnitude > 0f ? direction.normalized : Vector2.up;
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            float end = range;
            bool sawPlayer = false;
            bool blockedByEcho = false;

            _hits.Clear();
            Physics2D.BoxCast(origin, new Vector2(0.01f, beamWidth), angle, dir, _filter, _hits, range);
            _hits.Sort((a, b) => a.distance.CompareTo(b.distance));

            foreach (var hit in _hits)
            {
                var col = hit.collider;
                if (col == null || !col.enabled || col.transform.IsChildOf(transform)) continue;

                var echo = col.GetComponentInParent<Echo>();
                if (echo != null)
                {
                    blockedByEcho = true;
                    echo.MarkUsed("sensor");
                    end = hit.distance;
                    break;
                }

                var player = col.GetComponentInParent<PlayerController>();
                if (player != null)
                {
                    sawPlayer = player.Body.simulated;
                    end = hit.distance;
                    break;
                }

                if (col.isTrigger) continue;
                end = hit.distance;
                break;
            }

            if (sawPlayer && !AlarmOn) SetAlarm(true);
            else if (!sawPlayer && AlarmOn && !latchUntilRespawn) SetAlarm(false);

            Color c = AlarmOn ? alarmColor : blockedByEcho ? blockedColor : idleColor;
            _beam.startColor = c;
            _beam.endColor = c;
            _beam.SetPosition(0, origin);
            _beam.SetPosition(1, origin + dir * end);
            if (visual != null) visual.color = new Color(c.r, c.g, c.b, 1f);
        }

        private void SetAlarm(bool on)
        {
            AlarmOn = on;
            if (on)
            {
                EventBus.Raise(new SwitchActivatedEvent { Id = alarmId, Source = this, ByEcho = false });
                EventBus.Raise(new TerminalMessageEvent { Text = "INTRUDER DETECTED. LOCKDOWN ENGAGED.", Duration = 2.5f });
            }
            else
            {
                EventBus.Raise(new SwitchReleasedEvent { Id = alarmId, Source = this });
            }
        }

        private LineRenderer CreateBeam()
        {
            var go = new GameObject("SensorBeam");
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = 2;
            lr.startWidth = beamWidth;
            lr.endWidth = beamWidth;
            lr.sortingOrder = 3;
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (shader != null) lr.material = new Material(shader);
            else if (visual != null) lr.sharedMaterial = visual.sharedMaterial;
            return lr;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = Color.green;
            Vector2 dir = direction.sqrMagnitude > 0f ? direction.normalized : Vector2.up;
            Gizmos.DrawLine(transform.position, (Vector2)transform.position + dir * range);
        }
    }
}
