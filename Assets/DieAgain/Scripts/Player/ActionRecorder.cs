using UnityEngine;

namespace DieAgain
{
    /// <summary>
    /// CRC: ActionRecorder (Command).
    /// Records the current life as a timed list of commands plus position and state every FixedUpdate,
    /// hands the finished recording over when the player dies, and clears it when a new life starts.
    /// Runs after PlayerController in the frame so each snapshot reflects that step's movement.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public class ActionRecorder : MonoBehaviour
    {
        [Tooltip("Safety cap so a very long life does not grow the recording forever.")]
        [SerializeField] private float maxRecordSeconds = 180f;

        private PlayerController _player;
        private Recording _current;
        private float _time;
        private bool _recording;

        public float CurrentTime => _time;
        public bool IsRecording => _recording;
        public int FrameCount => _current != null ? _current.Frames.Count : 0;

        private void Awake()
        {
            _player = GetComponent<PlayerController>();
        }

        /// <summary>Starts a fresh recording. Called by PlayerController at the start of every life.</summary>
        public void BeginLife(AbilityType abilityForThisLife, float abilityDuration)
        {
            _current = new Recording { Ability = abilityForThisLife, AbilityDuration = abilityDuration };
            _time = 0f;
            _recording = true;
            Snapshot();
        }

        public void Record(PlayerCommand command)
        {
            if (!_recording || _current == null || command == null) return;
            _current.Commands.Add(command);
        }

        private void FixedUpdate()
        {
            if (!_recording || _current == null) return;
            if (_time >= maxRecordSeconds) return;
            _time += Time.fixedDeltaTime;
            Snapshot();
        }

        private void Snapshot()
        {
            _current.Frames.Add(new RecordedFrame(_time, _player.Position, _player.FacingRight, _player.IsGrounded));
        }

        /// <summary>Stops recording and returns the finished life so an echo can be built from it.</summary>
        public Recording EndLife(DeathCause cause)
        {
            if (_current == null) return null;
            Snapshot(); // exact death position
            _current.Cause = cause;
            _current.Duration = _time;
            _recording = false;
            var finished = _current;
            _current = null;
            return finished;
        }

        public void Clear()
        {
            _current = null;
            _recording = false;
            _time = 0f;
        }
    }
}
