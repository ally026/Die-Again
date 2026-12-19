using System.Collections.Generic;
using UnityEngine;

namespace DieAgain
{
    /// <summary>
    /// CRC: PlayerController (Component).
    /// Reads keyboard or controller input, turns it into PlayerCommands, moves and jumps with
    /// Rigidbody2D, handles ground checks, interacts with switches and terminals in range, passes
    /// every action to the ActionRecorder, and stops accepting input while dead or respawning.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
    [RequireComponent(typeof(PlayerStateMachine), typeof(DeathHandler), typeof(ActionRecorder))]
    [RequireComponent(typeof(DeathAbility))]
    public class PlayerController : MonoBehaviour, IPlayerActor
    {
        [Header("Movement")]
        [SerializeField] private float moveSpeed = 7f;
        [SerializeField] private float groundAcceleration = 80f;
        [SerializeField] private float airAcceleration = 45f;

        [Header("Jump")]
        [SerializeField] private float jumpVelocity = 13f;
        [SerializeField] private float gravityScale = 3f;
        [SerializeField] private float fallGravityMultiplier = 1.5f;
        [SerializeField] private float jumpCutMultiplier = 0.5f;
        [SerializeField] private float coyoteTime = 0.1f;
        [SerializeField] private float jumpBufferTime = 0.12f;
        [SerializeField] private float maxFallSpeed = 22f;

        [Header("Interaction")]
        [SerializeField] private float interactRadius = 1.1f;

        [Header("Visual")]
        [Tooltip("Sprite that shows the player. Defaults to the first SpriteRenderer in children.")]
        [SerializeField] private SpriteRenderer visual;
        [SerializeField] private Color baseColor = Color.white;

        public Rigidbody2D Body { get; private set; }
        public BoxCollider2D Collider { get; private set; }
        public PlayerStateMachine StateMachine { get; private set; }
        public DeathHandler DeathHandler { get; private set; }
        public ActionRecorder Recorder { get; private set; }
        public DeathAbility Ability { get; private set; }
        public SpriteRenderer Visual => visual;
        public Color BaseColor => baseColor;

        public bool IsGrounded { get; private set; }
        public bool FacingRight { get; private set; } = true;
        public Vector2 Position => Body != null ? Body.position : (Vector2)transform.position;
        public bool IsEcho => false;

        private float _moveInput;
        private float _lastIssuedMove;
        private bool _jumpQueued;
        private float _jumpQueuedAt = -10f;
        private bool _jumpCutRequested;
        private bool _isJumping;
        private float _lastGroundedAt = -10f;
        private MovingPlatform _groundPlatform;
        private float _carriedVx;

        private ContactFilter2D _solidFilter;
        private readonly List<Collider2D> _hits = new List<Collider2D>(8);

        // ------------------------------------------------------------------ lifecycle

        private void Awake()
        {
            Body = GetComponent<Rigidbody2D>();
            Collider = GetComponent<BoxCollider2D>();
            StateMachine = GetComponent<PlayerStateMachine>();
            DeathHandler = GetComponent<DeathHandler>();
            Recorder = GetComponent<ActionRecorder>();
            Ability = GetComponent<DeathAbility>();
            if (visual == null) visual = GetComponentInChildren<SpriteRenderer>();

            Body.bodyType = RigidbodyType2D.Dynamic;
            Body.gravityScale = gravityScale;
            Body.freezeRotation = true;
            Body.interpolation = RigidbodyInterpolation2D.Interpolate;
            Body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            Body.sleepMode = RigidbodySleepMode2D.NeverSleep; // timed hazards must see a player standing still
            Collider.sharedMaterial = new PhysicsMaterial2D("PlayerNoFriction") { friction = 0f, bounciness = 0f };

            _solidFilter = new ContactFilter2D { useTriggers = false };
            _solidFilter.NoFilter();
            _solidFilter.useTriggers = false;

            if (visual != null) visual.color = baseColor;
        }

        private void Start()
        {
            GameManager.Instance?.RegisterPlayer(this);
            Recorder.BeginLife(AbilityType.None, 0f);
            StateMachine.ChangeState(PlayerStateId.Alive);
        }

        // ------------------------------------------------------------------ input -> commands

        private void Update()
        {
            if (Time.timeScale <= 0f) return; // paused

            if (!StateMachine.CanMove)
            {
                if (_lastIssuedMove != 0f) Issue(new MoveCommand(0f));
                return;
            }

            float h = InputReader.Horizontal;
            if (!Mathf.Approximately(h, _lastIssuedMove)) Issue(new MoveCommand(h));

            if (InputReader.JumpPressed) Issue(new JumpCommand());

            if (_isJumping && !InputReader.JumpHeld && Body.GetVelocity().y > 0f)
            {
                Issue(new JumpReleaseCommand());
                _isJumping = false;
            }

            if (StateMachine.CanInteract && InputReader.InteractPressed) Issue(new InteractCommand());
        }

        /// <summary>Executes a command on the player and hands it to the recorder for echo replay.</summary>
        private void Issue(PlayerCommand command)
        {
            command.Stamp(Recorder.CurrentTime);
            command.Execute(this);
            Recorder.Record(command);
        }

        // ------------------------------------------------------------------ IPlayerActor

        public void SetMoveInput(float x)
        {
            _moveInput = Mathf.Clamp(x, -1f, 1f);
            _lastIssuedMove = _moveInput;
            if (_moveInput > 0.01f) FacingRight = true;
            else if (_moveInput < -0.01f) FacingRight = false;
        }

        public void Jump()
        {
            _jumpQueued = true;
            _jumpQueuedAt = Time.time;
        }

        public void ReleaseJump() => _jumpCutRequested = true;

        public void Interact()
        {
            Switch.TryInteractNear(this, Position, interactRadius);
        }

        public bool HasAbility(AbilityType ability) => Ability != null && Ability.Has(ability);

        // ------------------------------------------------------------------ physics

        private void FixedUpdate()
        {
            if (!Body.simulated) return;

            CheckGround();

            var v = Body.GetVelocity();

            if (StateMachine.CanMove)
            {
                float target = _moveInput * moveSpeed;
                float accel = IsGrounded ? groundAcceleration : airAcceleration;

                // Moving platforms: steer relative to the platform, then add its velocity.
                float platformVx = _groundPlatform != null ? _groundPlatform.Velocity.x : 0f;
                float relative = _groundPlatform != null ? v.x - _carriedVx : v.x;
                relative = Mathf.MoveTowards(relative, target, accel * Time.fixedDeltaTime);
                v.x = relative + platformVx;
                _carriedVx = platformVx;

                bool buffered = _jumpQueued && Time.time - _jumpQueuedAt <= jumpBufferTime;
                bool coyote = Time.time - _lastGroundedAt <= coyoteTime;
                if (buffered && coyote)
                {
                    v.y = jumpVelocity;
                    _jumpQueued = false;
                    _lastGroundedAt = -10f;
                    _isJumping = true;
                }
                else if (_jumpQueued && !buffered)
                {
                    _jumpQueued = false;
                }

                if (_jumpCutRequested)
                {
                    if (v.y > 0f) v.y *= jumpCutMultiplier;
                    _jumpCutRequested = false;
                }
            }
            else
            {
                v.x = Mathf.MoveTowards(v.x, 0f, groundAcceleration * Time.fixedDeltaTime);
            }

            Body.gravityScale = v.y < 0f ? gravityScale * fallGravityMultiplier : gravityScale;
            v.y = Mathf.Max(v.y, -maxFallSpeed);
            Body.SetVelocity(v);

            if (visual != null) visual.flipX = !FacingRight;

            var cfg = GameManager.Instance != null ? GameManager.Instance.Config : null;
            if (cfg != null && Body.position.y < cfg.killY) DeathHandler.Kill(DeathCause.Fall);
        }

        private void CheckGround()
        {
            Bounds b = Collider.bounds;
            Vector2 center = new Vector2(b.center.x, b.min.y - 0.04f);
            Vector2 size = new Vector2(b.size.x * 0.9f, 0.08f);

            _hits.Clear();
            Physics2D.OverlapBox(center, size, 0f, _solidFilter, _hits);

            bool grounded = false;
            _groundPlatform = null;
            foreach (var hit in _hits)
            {
                if (hit == null || hit == Collider || hit.attachedRigidbody == Body) continue;
                grounded = true;
                var platform = hit.GetComponentInParent<MovingPlatform>();
                if (platform != null) _groundPlatform = platform;
            }

            IsGrounded = grounded && Body.GetVelocity().y <= 0.1f;
            if (IsGrounded)
            {
                _lastGroundedAt = Time.time;
                _isJumping = false;
            }
        }

        // ------------------------------------------------------------------ life cycle helpers

        /// <summary>Called by GameManager after a death. Starts a new life at the respawn point.</summary>
        public void Respawn(Vector2 position)
        {
            Body.position = position;
            transform.position = position;
            Body.SetVelocity(Vector2.zero);
            _moveInput = 0f;
            _lastIssuedMove = 0f;
            _jumpQueued = false;
            _jumpCutRequested = false;
            _isJumping = false;
            _groundPlatform = null;
            _carriedVx = 0f;
            FacingRight = true;

            AbilityType granted = Ability != null ? Ability.ActivatePending() : AbilityType.None;
            Recorder.BeginLife(granted, Ability != null ? Ability.Duration : 0f);
            StateMachine.ChangeState(PlayerStateId.Respawning);
        }

        public void OnLevelComplete() => StateMachine.ChangeState(PlayerStateId.Frozen);

        public void SetBodyActive(bool active)
        {
            Body.simulated = active;
            if (!active) Body.SetVelocity(Vector2.zero);
            SetVisible(active);
        }

        public void SetVisible(bool visible)
        {
            if (visual != null) visual.enabled = visible;
        }

        public void SetTint(Color c)
        {
            if (visual != null) visual.color = c;
        }

        public void Halt()
        {
            _moveInput = 0f;
            Body.SetVelocity(new Vector2(0f, Mathf.Min(0f, Body.GetVelocity().y)));
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(transform.position, interactRadius);
        }
    }
}
