using UnityEngine;

namespace DieAgain
{
    /// <summary>Loops a list of sprites on a SpriteRenderer. Used for sparks, flames and other animated props.</summary>
    public class SpriteAnimator : MonoBehaviour
    {
        public SpriteRenderer target;
        public Sprite[] frames;
        public float fps = 10f;
        public bool randomStart = true;

        private float _clock;

        private void Awake()
        {
            if (target == null) target = GetComponentInChildren<SpriteRenderer>();
            if (randomStart) _clock = Random.value * 10f;
        }

        private void Update()
        {
            if (target == null || frames == null || frames.Length == 0) return;
            _clock += Time.deltaTime;
            target.sprite = frames[Mathf.FloorToInt(_clock * fps) % frames.Length];
        }
    }
}
