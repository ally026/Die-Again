using UnityEngine;

namespace DieAgain
{
    /// <summary>
    /// Frame animation for characters (player, echoes, security robot). Picks idle, run, jump or fall frames
    /// from how the object is actually moving, so it works the same for physics-driven players and for echoes
    /// that replay recorded positions.
    /// </summary>
    public class CharacterAnimator : MonoBehaviour
    {
        public SpriteRenderer target;
        public Sprite[] idle;
        public Sprite[] run;
        public Sprite[] jump;
        public Sprite[] fall;
        [Header("Optional pale frames used when this character is copied onto an echo")]
        public Sprite[] ghostIdle;
        public Sprite[] ghostRun;
        public Sprite[] ghostJump;
        public Sprite[] ghostFall;
        public float idleFps = 2.5f;
        public float runFps = 11f;
        public float runThreshold = 0.6f;
        public float airThreshold = 1.2f;

        private Vector2 _last;
        private Vector2 _velocity;
        private float _clock;

        private void Awake()
        {
            if (target == null) target = GetComponentInChildren<SpriteRenderer>();
            _last = transform.position;
        }

        public void CopyFrom(CharacterAnimator other, bool asGhost = false)
        {
            bool ghost = asGhost && Has(other.ghostIdle);
            idle = ghost ? other.ghostIdle : other.idle;
            run = ghost && Has(other.ghostRun) ? other.ghostRun : other.run;
            jump = ghost && Has(other.ghostJump) ? other.ghostJump : other.jump;
            fall = ghost && Has(other.ghostFall) ? other.ghostFall : other.fall;
            idleFps = other.idleFps;
            runFps = other.runFps;
            runThreshold = other.runThreshold;
            airThreshold = other.airThreshold;
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || target == null) return;

            Vector2 p = transform.position;
            Vector2 raw = (p - _last) / dt;
            _last = p;
            if (raw.sqrMagnitude > 2500f) raw = Vector2.zero; // teleport (respawn)
            _velocity = Vector2.Lerp(_velocity, raw, 0.5f);
            _clock += dt;

            Sprite[] set;
            float fps;
            if (Mathf.Abs(_velocity.y) > airThreshold && Has(jump))
            {
                set = _velocity.y > 0f || !Has(fall) ? jump : fall;
                fps = 8f;
            }
            else if (Mathf.Abs(_velocity.x) > runThreshold && Has(run))
            {
                set = run;
                fps = runFps;
            }
            else
            {
                set = idle;
                fps = idleFps;
            }

            if (!Has(set)) return;
            target.sprite = set[Mathf.FloorToInt(_clock * fps) % set.Length];
        }

        private static bool Has(Sprite[] s) => s != null && s.Length > 0;
    }
}
