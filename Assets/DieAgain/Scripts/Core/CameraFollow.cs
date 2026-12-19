using UnityEngine;

namespace DieAgain
{
    /// <summary>Smoothly follows the player, clamped to the chamber's camera bounds. Supports screen shake.</summary>
    public class CameraFollow : MonoBehaviour
    {
        public Transform target;
        public Vector2 offset = new Vector2(2f, 1.5f);
        public float smoothTime = 0.15f;

        private Vector3 _velocity;
        private float _shakeTime;
        private float _shakeStrength;

        public static CameraFollow Main { get; private set; }

        private void Awake() => Main = this;

        public void Shake(float strength, float duration)
        {
            _shakeStrength = Mathf.Max(_shakeStrength, strength);
            _shakeTime = Mathf.Max(_shakeTime, duration);
        }

        private void LateUpdate()
        {
            if (target == null)
            {
                var gm = GameManager.Instance;
                if (gm != null && gm.Player != null) target = gm.Player.transform;
                if (target == null) return;
            }

            Vector3 goal = new Vector3(target.position.x + offset.x, target.position.y + offset.y, transform.position.z);
            var cfg = GameManager.Instance != null ? GameManager.Instance.Config : null;
            if (cfg != null)
            {
                var cam = GetComponent<Camera>();
                float halfW = cam != null && cam.orthographic ? cam.orthographicSize * cam.aspect : 0f;
                float minX = cfg.cameraMinX + halfW;
                float maxX = cfg.cameraMaxX - halfW;
                goal.x = minX <= maxX ? Mathf.Clamp(goal.x, minX, maxX) : (cfg.cameraMinX + cfg.cameraMaxX) * 0.5f;
            }

            Vector3 pos = Vector3.SmoothDamp(transform.position, goal, ref _velocity, smoothTime);

            if (_shakeTime > 0f)
            {
                _shakeTime -= Time.unscaledDeltaTime;
                pos += (Vector3)(Random.insideUnitCircle * _shakeStrength);
                if (_shakeTime <= 0f) _shakeStrength = 0f;
            }

            transform.position = pos;
        }
    }
}
