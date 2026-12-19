using System.Collections;
using UnityEngine;

namespace DieAgain
{
    /// <summary>
    /// CRC: DeathHandler (Component).
    /// Detects a death and records its cause, raises PlayerDied with cause and position, asks for an
    /// echo to be built from the life that just ended, gives the next life an ability when the cause
    /// allows it, and asks the GameManager to respawn the player or fail the level.
    /// </summary>
    public class DeathHandler : MonoBehaviour
    {
        [SerializeField] private bool spawnDeathBurst = true;

        private PlayerController _player;
        public DeathCause LastCause { get; private set; } = DeathCause.None;

        private void Awake()
        {
            _player = GetComponent<PlayerController>();
        }

        /// <summary>Hazards, enemies and the fall check call this. Ignored unless the player is vulnerable.</summary>
        public void Kill(DeathCause cause)
        {
            var gm = GameManager.Instance;
            if (!_player.StateMachine.IsVulnerable) return;
            if (gm != null && gm.LevelEnded) return;

            Vector2 position = _player.Position;
            LastCause = cause;

            _player.StateMachine.ChangeState(PlayerStateId.Dead);
            Recording life = _player.Recorder.EndLife(cause);

            int remaining = gm != null ? gm.RegisterDeath() : int.MaxValue;
            EventBus.Raise(new PlayerDiedEvent
            {
                Cause = cause,
                Position = position,
                DeathCount = gm != null ? gm.DeathCount : 0,
                DeathsRemaining = Mathf.Max(0, remaining)
            });

            if (spawnDeathBurst) DeathBurst.Spawn(position, DeathAbility.ColorFor(cause), null);
            CameraFollow.Main?.Shake(0.25f, 0.25f);

            if (gm == null) return;

            if (life != null && !life.IsEmpty && cause != DeathCause.Fall) gm.SpawnEcho(life, position);

            bool abilities = gm.Config == null || gm.Config.deathAbilitiesEnabled;
            if (abilities) _player.Ability.SetPendingFromCause(cause);

            if (remaining < 0) gm.FailLevel("Death budget exhausted");
            else gm.RequestRespawn();
        }
    }
}
