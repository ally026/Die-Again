using UnityEngine;

namespace DieAgain
{
    /// <summary>Trigger zone that shows a short terminal message in the HUD when the player walks in.</summary>
    [RequireComponent(typeof(Collider2D))]
    public class TerminalSign : MonoBehaviour
    {
        [TextArea] [SerializeField] private string message = "SUBJECT DETECTED.";
        [SerializeField] private float duration = 3f;
        [SerializeField] private bool onlyOnce = true;

        private bool _shown;

        private void Awake() => GetComponent<Collider2D>().isTrigger = true;

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (onlyOnce && _shown) return;
            var player = other.GetComponentInParent<PlayerController>();
            if (player == null || !player.Body.simulated) return;
            _shown = true;
            EventBus.Raise(new TerminalMessageEvent { Text = message, Duration = duration });
        }
    }
}
