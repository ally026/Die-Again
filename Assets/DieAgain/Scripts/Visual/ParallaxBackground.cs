using UnityEngine;

namespace DieAgain
{
    /// <summary>Moves a background layer with the camera. Factor 1 = stuck to the camera (very far), 0 = fixed in the world.</summary>
    public class ParallaxBackground : MonoBehaviour
    {
        [Range(0f, 1f)] public float factorX = 0.8f;
        [Range(0f, 1f)] public float factorY = 0.9f;

        private Transform _cam;
        private Vector3 _startPos;
        private Vector3 _camStart;

        private void Start()
        {
            var cam = Camera.main;
            if (cam == null) return;
            _cam = cam.transform;
            _startPos = transform.position;
            _camStart = _cam.position;
        }

        private void LateUpdate()
        {
            if (_cam == null) return;
            Vector3 delta = _cam.position - _camStart;
            transform.position = new Vector3(_startPos.x + delta.x * factorX, _startPos.y + delta.y * factorY, _startPos.z);
        }
    }
}
