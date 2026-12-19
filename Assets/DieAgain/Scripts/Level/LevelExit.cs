using System.Collections.Generic;
using UnityEngine;

namespace DieAgain
{
    /// <summary>
    /// CRC: LevelExit (Component).
    /// Checks that the player reached the exit after all required puzzle conditions are met (required
    /// doors open, required switches active), raises LevelCompleted through the GameManager, which then
    /// lets LevelStats show the summary and load the next chamber.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class LevelExit : MonoBehaviour
    {
        [SerializeField] private List<Door> requiredDoors = new List<Door>();
        [SerializeField] private List<string> requiredSwitchIds = new List<string>();
        [SerializeField] private string lockedMessage = "EXIT SEALED. THE CHAMBER IS NOT SOLVED.";

        [Header("Visual")]
        [SerializeField] private SpriteRenderer visual;
        [SerializeField] private Color lockedColor = new Color(0.7f, 0.2f, 0.3f);
        [SerializeField] private Color readyColor = new Color(0.3f, 1f, 0.5f);

        private float _messageCooldown;

        public bool ConditionsMet
        {
            get
            {
                foreach (var d in requiredDoors)
                {
                    if (d != null && !d.IsOpen) return false;
                }
                foreach (var id in requiredSwitchIds)
                {
                    if (!Switch.IsIdActive(id)) return false;
                }
                return true;
            }
        }

        private void Awake()
        {
            GetComponent<Collider2D>().isTrigger = true;
            if (visual == null) visual = GetComponentInChildren<SpriteRenderer>();
        }

        private void Update()
        {
            _messageCooldown -= Time.deltaTime;
            if (visual != null)
            {
                Color c = ConditionsMet ? readyColor : lockedColor;
                c.a = 0.65f + 0.35f * Mathf.Sin(Time.time * 3f);
                visual.color = c;
            }
        }

        private void OnTriggerEnter2D(Collider2D other) => TryExit(other);
        private void OnTriggerStay2D(Collider2D other) => TryExit(other);

        private void TryExit(Collider2D other)
        {
            var player = other.GetComponentInParent<PlayerController>();
            if (player == null || !player.StateMachine.CanMove) return;

            var gm = GameManager.Instance;
            if (gm == null || gm.LevelEnded) return;

            if (ConditionsMet)
            {
                gm.CompleteLevel();
            }
            else if (_messageCooldown <= 0f)
            {
                _messageCooldown = 2.5f;
                EventBus.Raise(new TerminalMessageEvent { Text = lockedMessage, Duration = 2f });
            }
        }
    }
}
