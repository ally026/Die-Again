using UnityEngine;

namespace DieAgain
{
    /// <summary>
    /// CRC: Checkpoint (Component).
    /// Marks the respawn position for the current chamber, becomes the active checkpoint when the player
    /// touches it, and raises CheckpointReached.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class Checkpoint : MonoBehaviour
    {
        [SerializeField] private Vector2 respawnOffset = new Vector2(0f, 0.5f);
        [SerializeField] private SpriteRenderer visual;
        [SerializeField] private Color inactiveColor = new Color(0.4f, 0.4f, 0.45f);
        [SerializeField] private Color activeColor = new Color(0.3f, 1f, 0.8f);

        public bool IsActive { get; private set; }
        public Vector2 RespawnPosition => (Vector2)transform.position + respawnOffset;

        private void Awake()
        {
            GetComponent<Collider2D>().isTrigger = true;
            if (visual == null) visual = GetComponentInChildren<SpriteRenderer>();
            SetVisual(false);
        }

        private void OnEnable() => EventBus.Subscribe<CheckpointReachedEvent>(OnCheckpointReached);
        private void OnDisable() => EventBus.Unsubscribe<CheckpointReachedEvent>(OnCheckpointReached);

        private void OnTriggerEnter2D(Collider2D other)
        {
            var player = other.GetComponentInParent<PlayerController>();
            if (player == null || !player.StateMachine.CanMove) return;

            var gm = GameManager.Instance;
            if (gm == null || gm.ActiveCheckpoint == this) return;

            gm.SetCheckpoint(this, RespawnPosition);
            EventBus.Raise(new CheckpointReachedEvent { Checkpoint = this, RespawnPosition = RespawnPosition });
            EventBus.Raise(new TerminalMessageEvent { Text = "CHECKPOINT SAVED.", Duration = 1.5f });
        }

        private void OnCheckpointReached(CheckpointReachedEvent e) => SetVisual(e.Checkpoint == this);

        private void SetVisual(bool active)
        {
            IsActive = active;
            if (visual != null) visual.color = active ? activeColor : inactiveColor;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere((Vector2)transform.position + respawnOffset, 0.25f);
        }
    }
}
