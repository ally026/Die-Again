using System.Collections;
using UnityEngine;

namespace DieAgain
{
    /// <summary>
    /// CRC: Echo (Component).
    /// Replays the recorded life of a previous attempt (or stays still at its death position in Static
    /// mode), holds switches and pressure plates down, blocks lasers and distracts enemies, acts as a
    /// solid platform once it comes to rest (if the level allows it), and raises EchoCreated.
    /// The echo limit itself is enforced by the GameManager, which removes the oldest echo.
    ///
    /// Replay uses the position snapshots taken every FixedUpdate, so an echo follows exactly the
    /// path the player took. Discrete commands (interact) are re-executed at their recorded times.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
    public class Echo : MonoBehaviour, IPlayerActor
    {
        [SerializeField] private SpriteRenderer visual;
        [SerializeField] private Color replayColor = new Color(0.35f, 0.9f, 1f, 0.45f);
        [SerializeField] private Color restColor = new Color(0.35f, 0.9f, 1f, 0.9f);
        [SerializeField] private float interactRadius = 1.1f;

        public Rigidbody2D Body { get; private set; }
        public BoxCollider2D Collider { get; private set; }
        public Recording Recording { get; private set; }
        public EchoMode Mode { get; private set; }
        public int DeathIndex { get; private set; }
        public bool IsResting { get; private set; }
        public bool IsUsed { get; private set; }
        public bool IsSolid => Collider != null && !Collider.isTrigger;

        public Vector2 Position => Body != null ? Body.position : (Vector2)transform.position;
        public bool IsEcho => true;

        private Vector2 _deathPosition;
        private bool _solidAllowed;
        private bool _wantSolid;
        private float _t;
        private int _frame;
        private int _command;
        private bool _dissolving;

        // ------------------------------------------------------------------ construction

        /// <summary>Builds an echo at runtime that looks like a ghost of the player. Used when no prefab is set.</summary>
        public static Echo CreateFromPlayer(PlayerController player, Vector2 position)
        {
            var go = new GameObject("Echo");
            go.transform.position = position;

            var col = go.AddComponent<BoxCollider2D>();
            col.size = player.Collider.size;
            col.offset = player.Collider.offset;
            go.AddComponent<Rigidbody2D>();

            var visGo = new GameObject("Visual");
            visGo.transform.SetParent(go.transform, false);
            var sr = visGo.AddComponent<SpriteRenderer>();
            if (player.Visual != null)
            {
                visGo.transform.localPosition = player.Visual.transform.localPosition;
                visGo.transform.localScale = player.Visual.transform.localScale;
                sr.sprite = player.Visual.sprite;
                sr.sortingOrder = player.Visual.sortingOrder - 1;
            }
            else
            {
                sr.sprite = Compat.WhiteSquare;
                visGo.transform.localScale = new Vector3(col.size.x, col.size.y, 1f);
            }

            var playerAnim = player.GetComponent<CharacterAnimator>();
            if (playerAnim != null)
            {
                var anim = go.AddComponent<CharacterAnimator>();
                anim.CopyFrom(playerAnim, asGhost: true);
                anim.target = sr;
                if (anim.idle != null && anim.idle.Length > 0) sr.sprite = anim.idle[0];
            }

            var echo = go.AddComponent<Echo>();
            echo.visual = sr;
            return echo;
        }

        private void Awake()
        {
            Body = GetComponent<Rigidbody2D>();
            Collider = GetComponent<BoxCollider2D>();
            if (visual == null) visual = GetComponentInChildren<SpriteRenderer>();

            Body.bodyType = RigidbodyType2D.Kinematic;
            Body.interpolation = RigidbodyInterpolation2D.Interpolate;
            Body.freezeRotation = true;
            Collider.isTrigger = true;
        }

        public void Init(Recording recording, EchoMode mode, bool solidAllowed, Vector2 deathPosition, int deathIndex)
        {
            Recording = recording;
            Mode = mode;
            _solidAllowed = solidAllowed;
            _deathPosition = deathPosition;
            DeathIndex = deathIndex;
            name = $"Echo #{deathIndex}";

            if (Mode == EchoMode.Static) Rest(_deathPosition);
            else RestartReplay();
        }

        // ------------------------------------------------------------------ replay

        /// <summary>Called by the GameManager on every respawn so all echoes replay in sync with the new life.</summary>
        public void RestartReplay()
        {
            if (_dissolving) return;

            if (Mode == EchoMode.Static || Recording == null || Recording.IsEmpty)
            {
                Rest(_deathPosition);
                return;
            }

            _t = 0f;
            _frame = 0;
            _command = 0;
            IsResting = false;
            _wantSolid = false;
            Collider.isTrigger = true;

            Vector2 start = Recording.Frames[0].Position;
            Body.position = start;
            transform.position = start;
            SetColor(replayColor);
        }

        private void FixedUpdate()
        {
            if (_dissolving) return;

            if (IsResting)
            {
                TryBecomeSolid();
                CheckStoodOn();
                return;
            }

            var frames = Recording.Frames;
            _t += Time.fixedDeltaTime;

            while (_frame < frames.Count - 1 && frames[_frame + 1].Time <= _t) _frame++;

            var commands = Recording.Commands;
            while (_command < commands.Count && commands[_command].Time <= _t)
            {
                commands[_command].Execute(this);
                _command++;
            }

            if (_frame >= frames.Count - 1)
            {
                Rest(frames[frames.Count - 1].Position);
                return;
            }

            var a = frames[_frame];
            var b = frames[_frame + 1];
            float k = Mathf.InverseLerp(a.Time, b.Time, _t);
            Body.MovePosition(Vector2.Lerp(a.Position, b.Position, k));
            if (visual != null) visual.flipX = !a.FacingRight;
        }

        private void Rest(Vector2 position)
        {
            IsResting = true;
            Body.position = position;
            transform.position = position;
            SetColor(restColor);
            _wantSolid = _solidAllowed;
            TryBecomeSolid();
        }

        /// <summary>Becomes solid only when the live player is not overlapping it, so nobody gets stuck inside.</summary>
        private void TryBecomeSolid()
        {
            if (!_wantSolid || !Collider.isTrigger) return;
            var player = GameManager.Instance != null ? GameManager.Instance.Player : null;
            if (player != null && player.Collider.enabled && player.Body.simulated &&
                Collider.bounds.Intersects(player.Collider.bounds)) return;
            Collider.isTrigger = false;
        }

        private void CheckStoodOn()
        {
            if (IsUsed || !IsSolid) return;
            var player = GameManager.Instance != null ? GameManager.Instance.Player : null;
            if (player == null || !player.IsGrounded) return;

            Bounds e = Collider.bounds;
            Bounds p = player.Collider.bounds;
            bool above = Mathf.Abs(p.min.y - e.max.y) < 0.1f;
            bool overlapX = p.max.x > e.min.x && p.min.x < e.max.x;
            if (above && overlapX) MarkUsed("platform");
        }

        // ------------------------------------------------------------------ IPlayerActor

        public void SetMoveInput(float x)
        {
            // Movement comes from position snapshots; the command only updates facing.
            if (visual != null && Mathf.Abs(x) > 0.01f) visual.flipX = x < 0f;
        }

        public void Jump() { }
        public void ReleaseJump() { }

        public void Interact()
        {
            Switch.TryInteractNear(this, Position, interactRadius);
        }

        /// <summary>An echo carries the ability its life had, for the same length of time.</summary>
        public bool HasAbility(AbilityType ability)
        {
            if (Recording == null || ability == AbilityType.None || Recording.Ability != ability) return false;
            return IsResting ? false : _t <= Recording.AbilityDuration;
        }

        // ------------------------------------------------------------------ usage and removal

        /// <summary>Marks this echo as having helped solve something. Counted by LevelStats.</summary>
        public void MarkUsed(string how)
        {
            if (IsUsed) return;
            IsUsed = true;
            EventBus.Raise(new EchoUsedEvent { Echo = this, How = how });
        }

        public void Dissolve()
        {
            if (_dissolving || this == null) return;
            _dissolving = true;
            if (Collider != null) Collider.enabled = false;
            if (isActiveAndEnabled) StartCoroutine(FadeOut());
            else Destroy(gameObject);
        }

        private IEnumerator FadeOut()
        {
            float t = 0f;
            Color c = visual != null ? visual.color : Color.white;
            while (t < 0.35f)
            {
                t += Time.deltaTime;
                if (visual != null)
                {
                    var faded = c;
                    faded.a = Mathf.Lerp(c.a, 0f, t / 0.35f);
                    visual.color = faded;
                }
                yield return null;
            }
            Destroy(gameObject);
        }

        private void SetColor(Color c)
        {
            if (visual != null) visual.color = c;
        }
    }
}
