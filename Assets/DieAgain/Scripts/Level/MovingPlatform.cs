using UnityEngine;

namespace DieAgain
{
    /// <summary>
    /// Moving platform from the proposal's chamber list. Either moves back and forth on its own, or
    /// travels to its end point while a switch is active and returns when it is released.
    /// The player standing on it is carried along (see PlayerController).
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public class MovingPlatform : MonoBehaviour
    {
        public enum Mode
        {
            PingPong,
            WhileSwitchActive
        }

        [SerializeField] private Mode mode = Mode.PingPong;
        [Tooltip("World-space offset from the start position to the end position.")]
        [SerializeField] private Vector2 travel = new Vector2(6f, 0f);
        [SerializeField] private float speed = 3f;
        [SerializeField] private float waitAtEnds = 0.6f;
        [SerializeField] private string switchId = "M";

        public Vector2 Velocity { get; private set; }

        private Rigidbody2D _body;
        private Vector2 _a;
        private Vector2 _b;
        private bool _towardB = true;
        private float _wait;
        private bool _switchOn;

        private void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            _body.bodyType = RigidbodyType2D.Kinematic;
            _body.interpolation = RigidbodyInterpolation2D.Interpolate;
            _body.freezeRotation = true;
            _a = _body.position;
            _b = _a + travel;
        }

        private void OnEnable()
        {
            EventBus.Subscribe<SwitchActivatedEvent>(OnSwitchOn);
            EventBus.Subscribe<SwitchReleasedEvent>(OnSwitchOff);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<SwitchActivatedEvent>(OnSwitchOn);
            EventBus.Unsubscribe<SwitchReleasedEvent>(OnSwitchOff);
        }

        private void Start() => _switchOn = Switch.IsIdActive(switchId);

        private void OnSwitchOn(SwitchActivatedEvent e)
        {
            if (e.Id == switchId) _switchOn = true;
        }

        private void OnSwitchOff(SwitchReleasedEvent e)
        {
            if (e.Id == switchId) _switchOn = Switch.IsIdActive(switchId);
        }

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            Vector2 target;

            if (mode == Mode.PingPong)
            {
                if (_wait > 0f)
                {
                    _wait -= dt;
                    Velocity = Vector2.zero;
                    return;
                }
                target = _towardB ? _b : _a;
            }
            else
            {
                target = _switchOn ? _b : _a;
            }

            Vector2 pos = _body.position;
            Vector2 next = Vector2.MoveTowards(pos, target, speed * dt);
            Velocity = (next - pos) / dt;
            _body.MovePosition(next);

            if (mode == Mode.PingPong && (next - target).sqrMagnitude < 0.0001f)
            {
                _towardB = !_towardB;
                _wait = waitAtEnds;
            }
        }

        private void OnDrawGizmos()
        {
            Vector3 start = Application.isPlaying ? (Vector3)_a : transform.position;
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(start, start + (Vector3)travel);
            Gizmos.DrawWireCube(start + (Vector3)travel, transform.lossyScale);
        }
    }
}
