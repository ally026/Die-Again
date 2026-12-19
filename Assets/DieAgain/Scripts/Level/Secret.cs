using UnityEngine;

namespace DieAgain
{
    /// <summary>Optional collectible counted by LevelStats as a secret found.</summary>
    [RequireComponent(typeof(Collider2D))]
    public class Secret : MonoBehaviour
    {
        [SerializeField] private string message = "DATA FRAGMENT RECOVERED.";
        private bool _found;
        private Vector3 _start;

        private void Awake()
        {
            GetComponent<Collider2D>().isTrigger = true;
            _start = transform.position;
        }

        private void Update()
        {
            transform.position = _start + Vector3.up * (Mathf.Sin(Time.time * 2.5f) * 0.12f);
            transform.Rotate(0f, 0f, 90f * Time.deltaTime);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (_found || other.GetComponentInParent<PlayerController>() == null) return;
            _found = true;
            EventBus.Raise(new SecretFoundEvent { Secret = this });
            EventBus.Raise(new TerminalMessageEvent { Text = message, Duration = 2f });
            gameObject.SetActive(false);
        }
    }
}
