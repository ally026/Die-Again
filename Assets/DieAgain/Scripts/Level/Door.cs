using System.Collections.Generic;
using UnityEngine;

namespace DieAgain
{
    /// <summary>
    /// CRC: Door (Component).
    /// Listens for the switches it is linked to (by id, through the EventBus), opens when every required
    /// switch is active and closes when one is released, and blocks the player while closed.
    /// Echoes follow the exact path their life took, so they only pass a door the player passed.
    /// </summary>
    public class Door : MonoBehaviour
    {
        [SerializeField] private List<string> requiredSwitchIds = new List<string> { "A" };
        [Tooltip("The door is forced shut while any of these signals is active (for example a sensor alarm).")]
        [SerializeField] private List<string> blockedBySwitchIds = new List<string>();
        [Tooltip("Once opened, the door never closes again.")]
        [SerializeField] private bool stayOpenOnceOpened = false;

        [Header("Parts")]
        [Tooltip("Solid collider that blocks movement. Defaults to the first non-trigger Collider2D on this object.")]
        [SerializeField] private Collider2D blocker;
        [SerializeField] private SpriteRenderer visual;
        [SerializeField] private Color closedColor = new Color(0.55f, 0.6f, 0.7f, 1f);
        [SerializeField] private Color openColor = new Color(0.55f, 0.6f, 0.7f, 0.12f);

        public bool IsOpen { get; private set; }
        public IReadOnlyList<string> RequiredSwitchIds => requiredSwitchIds;

        private readonly Dictionary<Component, string> _activeSignals = new Dictionary<Component, string>();
        private bool _closePending;

        private void Awake()
        {
            if (blocker == null)
            {
                foreach (var c in GetComponents<Collider2D>())
                {
                    if (!c.isTrigger) { blocker = c; break; }
                }
            }
            if (visual == null) visual = GetComponentInChildren<SpriteRenderer>();
        }

        private void OnEnable()
        {
            EventBus.Subscribe<SwitchActivatedEvent>(OnSwitchActivated);
            EventBus.Subscribe<SwitchReleasedEvent>(OnSwitchReleased);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<SwitchActivatedEvent>(OnSwitchActivated);
            EventBus.Unsubscribe<SwitchReleasedEvent>(OnSwitchReleased);
        }

        private void Start()
        {
            foreach (var s in Switch.All)
            {
                if (s.IsActive && Watches(s.Id)) _activeSignals[s] = s.Id;
            }
            Apply(ShouldBeOpen(), silent: true);
        }

        private void OnSwitchActivated(SwitchActivatedEvent e)
        {
            if (!Watches(e.Id) || e.Source == null) return;
            _activeSignals[e.Source] = e.Id;
            Evaluate();
        }

        private void OnSwitchReleased(SwitchReleasedEvent e)
        {
            if (!Watches(e.Id) || e.Source == null) return;
            _activeSignals.Remove(e.Source);
            Evaluate();
        }

        private bool Watches(string id) => requiredSwitchIds.Contains(id) || blockedBySwitchIds.Contains(id);

        private bool SignalActive(string id)
        {
            foreach (var pair in _activeSignals)
            {
                if (pair.Key != null && pair.Value == id) return true;
            }
            return false;
        }

        private bool ShouldBeOpen()
        {
            foreach (var id in blockedBySwitchIds)
            {
                if (SignalActive(id)) return false;
            }
            foreach (var id in requiredSwitchIds)
            {
                if (!SignalActive(id)) return false;
            }
            return true;
        }

        private void Evaluate()
        {
            if (stayOpenOnceOpened && IsOpen) return;
            bool open = ShouldBeOpen();
            if (open)
            {
                _closePending = false;
                if (!IsOpen) Apply(true, silent: false);
            }
            else if (IsOpen)
            {
                _closePending = true; // close as soon as nobody is standing inside the doorway
            }
        }

        private void Update()
        {
            if (!_closePending) return;
            if (SomeoneInDoorway()) return;
            _closePending = false;
            Apply(false, silent: false);
        }

        private bool SomeoneInDoorway()
        {
            if (blocker == null) return false;
            var player = GameManager.Instance != null ? GameManager.Instance.Player : null;
            return player != null && player.Body.simulated && blocker.bounds.Intersects(player.Collider.bounds);
        }

        private void Apply(bool open, bool silent)
        {
            IsOpen = open;
            if (blocker != null) blocker.enabled = !open;
            if (visual != null) visual.color = open ? openColor : closedColor;
            if (!silent) EventBus.Raise(new DoorStateChangedEvent { Door = this, Open = open });
        }
    }
}
