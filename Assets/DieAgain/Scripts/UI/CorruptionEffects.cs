using System.Collections.Generic;
using UnityEngine;

namespace DieAgain
{
    /// <summary>
    /// CRC: CorruptionEffects (Component).
    /// Raises the corruption level each time the player dies (deaths used / death budget), flickers the
    /// chamber, darkens the background, swaps in damaged sprites past set thresholds, distorts HUD text
    /// (through CorruptionChanged), asks the AudioManager to distort sound, and resets on a new level.
    /// </summary>
    public class CorruptionEffects : MonoBehaviour
    {
        [System.Serializable]
        public class SpriteSwap
        {
            public SpriteRenderer target;
            public Sprite damagedSprite;
            [Range(0f, 1f)] public float threshold = 0.5f;
            [System.NonSerialized] public Sprite original;
        }

        [SerializeField, Range(0f, 2f)] private float intensity = 1f;
        [SerializeField] private Color corruptedBackground = new Color(0.22f, 0.02f, 0.06f);
        [SerializeField] private float flickerInterval = 0.08f;
        [SerializeField] private List<SpriteSwap> spriteSwaps = new List<SpriteSwap>();
        [Tooltip("Dark scorch and crack marks added to walls and floors as corruption rises.")]
        [SerializeField] private int maxDamageMarks = 40;
        [SerializeField] private Color damageColor = new Color(0.05f, 0.02f, 0.03f, 0.55f);
        [Tooltip("Renderers that flicker. If empty, static level geometry is collected automatically.")]
        [SerializeField] private List<SpriteRenderer> flickerTargets = new List<SpriteRenderer>();

        public float Level { get; private set; }

        private readonly List<Color> _baseColors = new List<Color>();
        private readonly HashSet<int> _dimmed = new HashSet<int>();
        private Camera _camera;
        private Color _baseBackground;
        private float _flickerTimer;
        private bool _enabled = true;
        private readonly List<GameObject> _damageMarks = new List<GameObject>();

        private void OnEnable()
        {
            EventBus.Subscribe<LevelStartedEvent>(OnLevelStarted);
            EventBus.Subscribe<PlayerDiedEvent>(OnPlayerDied);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<LevelStartedEvent>(OnLevelStarted);
            EventBus.Unsubscribe<PlayerDiedEvent>(OnPlayerDied);
        }

        private void OnLevelStarted(LevelStartedEvent e)
        {
            _enabled = e.Config == null || e.Config.corruptionEnabled;
            _camera = Camera.main;
            if (_camera != null) _baseBackground = _camera.backgroundColor;

            if (flickerTargets.Count == 0) CollectStaticGeometry();
            _baseColors.Clear();
            foreach (var r in flickerTargets) _baseColors.Add(r != null ? r.color : Color.white);
            foreach (var swap in spriteSwaps)
            {
                if (swap.target != null) swap.original = swap.target.sprite;
            }

            foreach (var m in _damageMarks) if (m != null) Destroy(m);
            _damageMarks.Clear();

            SetLevel(0f);
        }

        private void OnPlayerDied(PlayerDiedEvent e)
        {
            if (!_enabled) return;
            var gm = GameManager.Instance;
            float budget = gm != null && gm.DeathBudget > 0 ? gm.DeathBudget : 10f;
            SetLevel(Mathf.Clamp01(e.DeathCount / budget * intensity));
        }

        private void SetLevel(float level)
        {
            Level = level;

            foreach (var swap in spriteSwaps)
            {
                if (swap.target == null) continue;
                bool damaged = level >= swap.threshold && swap.damagedSprite != null;
                swap.target.sprite = damaged ? swap.damagedSprite : swap.original;
            }

            if (level <= 0f) RestoreAll();
            AddDamageMarks(Mathf.RoundToInt(maxDamageMarks * level) - _damageMarks.Count);

            AudioManager.Instance?.SetDistortion(level);
            EventBus.Raise(new CorruptionChangedEvent { Level = level });
        }

        private void Update()
        {
            if (_camera != null)
            {
                Color bg = Color.Lerp(_baseBackground, corruptedBackground, Level * 0.85f);
                if (Level > 0.3f && Random.value < Level * 0.04f) bg = Color.Lerp(bg, Color.black, 0.6f);
                _camera.backgroundColor = bg;
            }

            if (Level <= 0f || flickerTargets.Count == 0) return;

            _flickerTimer -= Time.deltaTime;
            if (_flickerTimer > 0f) return;
            _flickerTimer = flickerInterval;

            RestoreAll();
            int count = Mathf.RoundToInt(flickerTargets.Count * Level * 0.12f);
            for (int i = 0; i < count; i++)
            {
                int index = Random.Range(0, flickerTargets.Count);
                var r = flickerTargets[index];
                if (r == null) continue;
                var c = _baseColors[index];
                r.color = new Color(c.r * 0.35f, c.g * 0.35f, c.b * 0.35f, c.a);
                _dimmed.Add(index);
            }

            if (Level > 0.6f && Random.value < 0.02f) CameraFollow.Main?.Shake(0.06f * Level, 0.12f);
        }

        /// <summary>Scatters small dark marks over static geometry so the chamber looks more damaged.</summary>
        private void AddDamageMarks(int count)
        {
            if (count <= 0 || flickerTargets.Count == 0) return;
            for (int i = 0; i < count; i++)
            {
                var target = flickerTargets[Random.Range(0, flickerTargets.Count)];
                if (target == null) continue;
                Bounds b = target.bounds;
                // Prefer the top surface, where the player looks.
                float x = Random.Range(b.min.x, b.max.x);
                float y = Random.value < 0.7f ? b.max.y - Random.Range(0f, 0.4f) : Random.Range(b.min.y, b.max.y);

                var go = new GameObject("DamageMark");
                go.transform.position = new Vector3(x, y, 0f);
                go.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 90f));
                go.transform.localScale = new Vector3(Random.Range(0.1f, 0.5f), Random.Range(0.06f, 0.2f), 1f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = Compat.WhiteSquare;
                sr.color = Random.value < 0.25f ? new Color(0.5f, 0.05f, 0.08f, 0.5f) : damageColor;
                sr.sortingOrder = target.sortingOrder + 1;
                _damageMarks.Add(go);
            }
        }

        private void RestoreAll()
        {
            foreach (int i in _dimmed)
            {
                if (i < flickerTargets.Count && flickerTargets[i] != null) flickerTargets[i].color = _baseColors[i];
            }
            _dimmed.Clear();
        }

        /// <summary>Static walls and floors only: anything that sets its own colour (hazards, switches...) is skipped.</summary>
        private void CollectStaticGeometry()
        {
            var all = FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            foreach (var r in all)
            {
                if (r.GetComponentInParent<PlayerController>() || r.GetComponentInParent<Echo>() ||
                    r.GetComponentInParent<Hazard>() || r.GetComponentInParent<Switch>() ||
                    r.GetComponentInParent<Door>() || r.GetComponentInParent<Checkpoint>() ||
                    r.GetComponentInParent<LevelExit>() || r.GetComponentInParent<SecurityEnemy>() ||
                    r.GetComponentInParent<Secret>() || r.GetComponentInParent<ParallaxBackground>() ||
                    r.GetComponentInParent<MovingPlatform>() || r.GetComponentInParent<SecuritySensor>() ||
                    r.GetComponentInParent<SpriteAnimator>()) continue;
                flickerTargets.Add(r);
            }
        }
    }
}
