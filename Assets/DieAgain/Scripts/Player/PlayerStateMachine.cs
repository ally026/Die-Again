using UnityEngine;

namespace DieAgain
{
    public enum PlayerStateId
    {
        Alive,
        Dead,
        Respawning,
        AbilityActive,
        Frozen // level complete; not one of the gameplay states on the CRC card
    }

    /// <summary>
    /// CRC: PlayerStateMachine (State).
    /// Holds the current state (Alive, Dead, Respawning, AbilityActive), switches states and runs
    /// each state's enter and exit logic, and tells other components what the player may do now.
    /// </summary>
    public class PlayerStateMachine : MonoBehaviour
    {
        private PlayerController _player;
        private DeathAbility _ability;

        private PlayerState _alive, _dead, _respawning, _abilityActive, _frozen;
        private PlayerState _current;

        public PlayerStateId Current => _current != null ? _current.Id : PlayerStateId.Dead;
        public bool CanMove => _current != null && _current.CanMove;
        public bool CanInteract => _current != null && _current.CanInteract;
        public bool IsVulnerable => _current != null && _current.IsVulnerable;

        internal PlayerController Player => _player;
        internal DeathAbility Ability => _ability;

        private void Awake()
        {
            _player = GetComponent<PlayerController>();
            _ability = GetComponent<DeathAbility>();

            _alive = new AliveState(this);
            _dead = new DeadState(this);
            _respawning = new RespawningState(this);
            _abilityActive = new AbilityActiveState(this);
            _frozen = new FrozenState(this);
        }

        public void ChangeState(PlayerStateId id)
        {
            var next = Resolve(id);
            if (next == _current) return;

            var previous = _current;
            previous?.Exit();
            _current = next;
            _current.Enter();

            EventBus.Raise(new PlayerStateChangedEvent
            {
                Previous = previous != null ? previous.Id : id,
                Current = id
            });
        }

        private PlayerState Resolve(PlayerStateId id)
        {
            switch (id)
            {
                case PlayerStateId.Alive: return _alive;
                case PlayerStateId.Dead: return _dead;
                case PlayerStateId.Respawning: return _respawning;
                case PlayerStateId.AbilityActive: return _abilityActive;
                default: return _frozen;
            }
        }

        private void Update()
        {
            _current?.Tick(Time.deltaTime);
        }

        /// <summary>Goes to AbilityActive if an ability is running, otherwise Alive.</summary>
        internal void ReturnToPlay()
        {
            ChangeState(_ability != null && _ability.IsActive ? PlayerStateId.AbilityActive : PlayerStateId.Alive);
        }

        // ------------------------------------------------------------------ states

        private abstract class PlayerState
        {
            protected readonly PlayerStateMachine M;
            protected PlayerState(PlayerStateMachine machine) { M = machine; }

            public abstract PlayerStateId Id { get; }
            public virtual bool CanMove => false;
            public virtual bool CanInteract => false;
            public virtual bool IsVulnerable => false;

            public virtual void Enter() { }
            public virtual void Exit() { }
            public virtual void Tick(float dt) { }
        }

        private sealed class AliveState : PlayerState
        {
            public AliveState(PlayerStateMachine m) : base(m) { }
            public override PlayerStateId Id => PlayerStateId.Alive;
            public override bool CanMove => true;
            public override bool CanInteract => true;
            public override bool IsVulnerable => true;

            public override void Enter()
            {
                M.Player.SetBodyActive(true);
                M.Player.SetTint(M.Player.BaseColor);
            }
        }

        private sealed class DeadState : PlayerState
        {
            public DeadState(PlayerStateMachine m) : base(m) { }
            public override PlayerStateId Id => PlayerStateId.Dead;

            public override void Enter()
            {
                M.Player.SetBodyActive(false);
            }
        }

        private sealed class RespawningState : PlayerState
        {
            private float _timer;
            public RespawningState(PlayerStateMachine m) : base(m) { }
            public override PlayerStateId Id => PlayerStateId.Respawning;

            public override void Enter()
            {
                _timer = 0f;
                M.Player.SetBodyActive(true);
            }

            public override void Tick(float dt)
            {
                _timer += dt;
                // Blink while invulnerable.
                M.Player.SetVisible(Mathf.FloorToInt(_timer * 20f) % 2 == 0);

                float duration = GameManager.Instance != null ? GameManager.Instance.RespawnInvulnerableTime : 0.35f;
                if (_timer >= duration) M.ReturnToPlay();
            }

            public override void Exit() => M.Player.SetVisible(true);
        }

        private sealed class AbilityActiveState : PlayerState
        {
            private float _pulse;
            public AbilityActiveState(PlayerStateMachine m) : base(m) { }
            public override PlayerStateId Id => PlayerStateId.AbilityActive;
            public override bool CanMove => true;
            public override bool CanInteract => true;
            public override bool IsVulnerable => true;

            public override void Enter()
            {
                M.Player.SetBodyActive(true);
                _pulse = 0f;
            }

            public override void Tick(float dt)
            {
                var ability = M.Ability;
                if (ability == null || !ability.IsActive)
                {
                    M.ChangeState(PlayerStateId.Alive);
                    return;
                }

                _pulse += dt * 8f;
                Color abilityColor = DeathAbility.ColorFor(ability.Active);
                float k = 0.55f + 0.45f * Mathf.Sin(_pulse);
                M.Player.SetTint(Color.Lerp(M.Player.BaseColor, abilityColor, k));
            }

            public override void Exit() => M.Player.SetTint(M.Player.BaseColor);
        }

        private sealed class FrozenState : PlayerState
        {
            public FrozenState(PlayerStateMachine m) : base(m) { }
            public override PlayerStateId Id => PlayerStateId.Frozen;
            public override void Enter() => M.Player.Halt();
        }
    }
}
