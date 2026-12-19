using System.Collections.Generic;
using UnityEngine;

namespace DieAgain
{
    /// <summary>
    /// CRC: SecurityEnemy (State).
    /// Runs its states (Patrol, Alert, Chase, Reset), detects the player or an echo inside its sight
    /// range, gets distracted by an echo and chases it instead of the player, kills the player on
    /// contact (enemy death), and goes back to its patrol start when the player respawns.
    /// Designed for flat floors: it moves horizontally between its patrol and chase limits.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
    public class SecurityEnemy : MonoBehaviour
    {
        [Header("Patrol")]
        [SerializeField] private float patrolDistance = 3f;
        [SerializeField] private float patrolSpeed = 2f;
        [SerializeField] private float waitAtEnds = 0.5f;
        [SerializeField] private bool startFacingRight = true;

        [Header("Detection")]
        [SerializeField] private float sightRange = 6f;
        [SerializeField] private float sightHeight = 1.5f;
        [SerializeField] private float alertTime = 0.5f;
        [SerializeField] private float loseTargetTime = 1.5f;

        [Header("Chase")]
        [SerializeField] private float chaseSpeed = 4.5f;
        [Tooltip("How far from its start it will chase before giving up.")]
        [SerializeField] private float chaseLimit = 7f;
        [SerializeField] private float inspectDistance = 0.8f;

        [Header("Visual")]
        [SerializeField] private SpriteRenderer visual;
        [SerializeField] private Color patrolColor = new Color(0.85f, 0.3f, 0.3f);
        [SerializeField] private Color alertColor = new Color(1f, 0.85f, 0.2f);
        [SerializeField] private Color chaseColor = new Color(1f, 0.1f, 0.1f);
        [SerializeField] private Color distractedColor = new Color(0.6f, 0.4f, 1f);

        public string CurrentStateName => _state != null ? _state.Name : "None";

        private Rigidbody2D _body;
        private BoxCollider2D _collider;
        private Vector2 _home;
        private bool _facingRight;
        private float _velocityX;

        private EnemyState _state;
        private PatrolState _patrol;
        private AlertState _alert;
        private ChaseState _chase;
        private ResetState _reset;

        private Component _target; // PlayerController or Echo
        private ContactFilter2D _solidFilter;
        private readonly List<RaycastHit2D> _losHits = new List<RaycastHit2D>(8);

        // ------------------------------------------------------------------ lifecycle

        private void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            _collider = GetComponent<BoxCollider2D>();
            _body.bodyType = RigidbodyType2D.Kinematic;
            _body.interpolation = RigidbodyInterpolation2D.Interpolate;
            _collider.isTrigger = true;
            if (visual == null) visual = GetComponentInChildren<SpriteRenderer>();

            _solidFilter = new ContactFilter2D();
            _solidFilter.NoFilter();
            _solidFilter.useTriggers = false;

            _home = transform.position;
            _facingRight = startFacingRight;

            _patrol = new PatrolState(this);
            _alert = new AlertState(this);
            _chase = new ChaseState(this);
            _reset = new ResetState(this);
            ChangeState(_patrol);
        }

        private void OnEnable() => EventBus.Subscribe<PlayerRespawnedEvent>(OnPlayerRespawned);
        private void OnDisable() => EventBus.Unsubscribe<PlayerRespawnedEvent>(OnPlayerRespawned);

        private void OnPlayerRespawned(PlayerRespawnedEvent e)
        {
            _body.position = _home;
            transform.position = _home;
            _facingRight = startFacingRight;
            _target = null;
            ChangeState(_patrol);
        }

        private void ChangeState(EnemyState next)
        {
            _state?.Exit();
            _state = next;
            _state.Enter();
        }

        private void FixedUpdate()
        {
            _velocityX = 0f;
            _state.Tick(Time.fixedDeltaTime);

            Vector2 pos = _body.position + Vector2.right * (_velocityX * Time.fixedDeltaTime);
            pos.x = Mathf.Clamp(pos.x, _home.x - chaseLimit, _home.x + chaseLimit);
            _body.MovePosition(pos);

            if (Mathf.Abs(_velocityX) > 0.01f) _facingRight = _velocityX > 0f;
            if (visual != null) visual.flipX = !_facingRight;
        }

        // ------------------------------------------------------------------ contact

        private void OnTriggerEnter2D(Collider2D other) => TouchPlayer(other);
        private void OnTriggerStay2D(Collider2D other) => TouchPlayer(other);

        private void TouchPlayer(Collider2D other)
        {
            var player = other.GetComponentInParent<PlayerController>();
            if (player != null) player.DeathHandler.Kill(DeathCause.Enemy);
        }

        // ------------------------------------------------------------------ sensing

        /// <summary>Returns the best visible target. Echoes win over the player: they distract it.</summary>
        private Component LookForTarget()
        {
            Component best = null;
            float bestDistance = float.MaxValue;

            var gm = GameManager.Instance;
            if (gm != null)
            {
                foreach (var echo in gm.Echoes)
                {
                    if (echo == null || !echo.Collider.enabled) continue;
                    if (!CanSee(echo.Position, echo.Collider)) continue;
                    float d = Vector2.Distance(_body.position, echo.Position);
                    if (d < bestDistance) { bestDistance = d; best = echo; }
                }
                if (best != null) return best;

                var player = gm.Player;
                if (player != null && player.Body.simulated && player.StateMachine.IsVulnerable &&
                    CanSee(player.Position, player.Collider))
                    return player;
            }
            return null;
        }

        private bool CanSee(Vector2 target, Collider2D targetCollider)
        {
            Vector2 eye = _body.position;
            Vector2 delta = target - eye;
            if (Mathf.Abs(delta.y) > sightHeight) return false;
            if (Mathf.Abs(delta.x) > sightRange) return false;
            bool inFront = _facingRight ? delta.x > -0.3f : delta.x < 0.3f;
            if (!inFront) return false;

            _losHits.Clear();
            Physics2D.Linecast(eye, target, _solidFilter, _losHits);
            foreach (var hit in _losHits)
            {
                if (hit.collider == null || hit.collider == _collider || hit.collider == targetCollider) continue;
                if (hit.collider.GetComponentInParent<PlayerController>() != null) continue;
                if (hit.collider.GetComponentInParent<Echo>() != null) continue;
                return false; // a wall or door is in the way
            }
            return true;
        }

        private Vector2 TargetPosition
        {
            get
            {
                if (_target is Echo e && e != null) return e.Position;
                if (_target is PlayerController p && p != null) return p.Position;
                return _home;
            }
        }

        private bool TargetStillValid()
        {
            if (_target == null) return false;
            if (_target is Echo e) return e != null && e.Collider.enabled;
            if (_target is PlayerController p) return p.Body.simulated && p.StateMachine.IsVulnerable;
            return false;
        }

        private void SetColor(Color c)
        {
            if (visual != null) visual.color = c;
        }

        // ------------------------------------------------------------------ states

        private abstract class EnemyState
        {
            protected readonly SecurityEnemy E;
            protected EnemyState(SecurityEnemy enemy) { E = enemy; }
            public abstract string Name { get; }
            public virtual void Enter() { }
            public virtual void Exit() { }
            public abstract void Tick(float dt);
        }

        private sealed class PatrolState : EnemyState
        {
            private float _wait;
            public PatrolState(SecurityEnemy e) : base(e) { }
            public override string Name => "Patrol";

            public override void Enter()
            {
                _wait = 0f;
                E.SetColor(E.patrolColor);
            }

            public override void Tick(float dt)
            {
                var seen = E.LookForTarget();
                if (seen != null)
                {
                    E._target = seen;
                    E.ChangeState(E._alert);
                    return;
                }

                if (_wait > 0f)
                {
                    _wait -= dt;
                    if (_wait <= 0f) E._facingRight = !E._facingRight;
                    return;
                }

                float edge = E._home.x + (E._facingRight ? E.patrolDistance : -E.patrolDistance);
                float x = E._body.position.x;
                bool reached = E._facingRight ? x >= edge : x <= edge;
                if (reached) _wait = E.waitAtEnds;
                else E._velocityX = E._facingRight ? E.patrolSpeed : -E.patrolSpeed;
            }
        }

        private sealed class AlertState : EnemyState
        {
            private float _timer;
            public AlertState(SecurityEnemy e) : base(e) { }
            public override string Name => "Alert";

            public override void Enter()
            {
                _timer = 0f;
                E.SetColor(E.alertColor);
            }

            public override void Tick(float dt)
            {
                if (!E.TargetStillValid())
                {
                    E.ChangeState(E._reset);
                    return;
                }
                E._facingRight = E.TargetPosition.x >= E._body.position.x;
                _timer += dt;
                if (_timer >= E.alertTime) E.ChangeState(E._chase);
            }
        }

        private sealed class ChaseState : EnemyState
        {
            private float _unseen;
            public ChaseState(SecurityEnemy e) : base(e) { }
            public override string Name => "Chase";

            public override void Enter()
            {
                _unseen = 0f;
                E.SetColor(E._target is Echo ? E.distractedColor : E.chaseColor);
                if (E._target is Echo echo) echo.MarkUsed("distraction");
            }

            public override void Tick(float dt)
            {
                // An echo coming into view pulls attention away from the player.
                var seen = E.LookForTarget();
                if (seen != null && seen != E._target && seen is Echo newEcho)
                {
                    E._target = newEcho;
                    E.SetColor(E.distractedColor);
                    newEcho.MarkUsed("distraction");
                }

                if (!E.TargetStillValid())
                {
                    E.ChangeState(E._reset);
                    return;
                }

                _unseen = seen == E._target ? 0f : _unseen + dt;
                if (_unseen >= E.loseTargetTime)
                {
                    E.ChangeState(E._reset);
                    return;
                }

                float dx = E.TargetPosition.x - E._body.position.x;
                bool inspecting = E._target is Echo && Mathf.Abs(dx) <= E.inspectDistance;
                if (!inspecting && Mathf.Abs(dx) > 0.05f) E._velocityX = Mathf.Sign(dx) * E.chaseSpeed;
                else E._facingRight = dx >= 0f;
            }
        }

        private sealed class ResetState : EnemyState
        {
            public ResetState(SecurityEnemy e) : base(e) { }
            public override string Name => "Reset";

            public override void Enter()
            {
                E._target = null;
                E.SetColor(E.patrolColor);
            }

            public override void Tick(float dt)
            {
                var seen = E.LookForTarget();
                if (seen != null)
                {
                    E._target = seen;
                    E.ChangeState(E._alert);
                    return;
                }

                float dx = E._home.x - E._body.position.x;
                if (Mathf.Abs(dx) < 0.1f) E.ChangeState(E._patrol);
                else E._velocityX = Mathf.Sign(dx) * E.patrolSpeed;
            }
        }

        private void OnDrawGizmosSelected()
        {
            Vector3 home = Application.isPlaying ? (Vector3)_home : transform.position;
            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(home + Vector3.left * patrolDistance, home + Vector3.right * patrolDistance);
            Gizmos.color = new Color(1f, 0f, 0f, 0.4f);
            Gizmos.DrawWireCube(home, new Vector3(chaseLimit * 2f, sightHeight * 2f, 0f));
        }
    }
}
