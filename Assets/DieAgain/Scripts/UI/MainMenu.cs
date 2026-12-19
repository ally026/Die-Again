using UnityEngine;
using UnityEngine.UI;

namespace DieAgain
{
    /// <summary>Title screen. Enter starts the first chamber, Esc quits. Shows totals from the last run.</summary>
    public class MainMenu : MonoBehaviour
    {
        [SerializeField] private string title = "DIE AGAIN";
        [SerializeField] private string tagline = "Every death leaves an echo. Use them.";
        [SerializeField] private string credits = "EC-334 Game Design and Development\nSamama Zaid  ·  Syed Ali Ahmed Bukhari  ·  Rana Abdurehman";

        private Text _prompt;

        private void Start()
        {
            var canvas = UIFactory.CreateCanvas("MenuCanvas", 0, transform);
            var root = canvas.transform;
            UIFactory.CreatePanel(root, "Background", new Color(0.02f, 0.03f, 0.06f, 0.55f));
            UIFactory.CreateVignette(root);

            UIFactory.CreateText(root, "Title", title, 140, new Vector2(0.5f, 0.5f), new Vector2(0f, 250f),
                new Vector2(1600f, 180f), TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.35f));
            UIFactory.CreateText(root, "Tagline", tagline, 40, new Vector2(0.5f, 0.5f), new Vector2(0f, 130f),
                new Vector2(1600f, 60f), TextAnchor.MiddleCenter, new Color(0.45f, 0.9f, 1f));
            _prompt = UIFactory.CreateText(root, "Prompt", "PRESS ENTER TO BEGIN", 48, new Vector2(0.5f, 0.5f),
                new Vector2(0f, -40f), new Vector2(1200f, 70f), TextAnchor.MiddleCenter, Color.white);
            UIFactory.CreateText(root, "Controls",
                "A/D MOVE   SPACE JUMP   E INTERACT   P PAUSE   R RESTART   ESC MENU", 28,
                new Vector2(0.5f, 0.5f), new Vector2(0f, -140f), new Vector2(1600f, 50f), TextAnchor.MiddleCenter,
                new Color(1f, 1f, 1f, 0.6f));
            UIFactory.CreateText(root, "LastRun", LastRunText(), 30, new Vector2(0.5f, 0.5f), new Vector2(0f, -230f),
                new Vector2(1600f, 100f), TextAnchor.MiddleCenter, new Color(0.4f, 1f, 0.6f));
            UIFactory.CreateText(root, "Credits", credits, 26, new Vector2(0.5f, 0f), new Vector2(0f, 40f),
                new Vector2(1600f, 90f), TextAnchor.LowerCenter, new Color(1f, 1f, 1f, 0.45f));
        }

        private static string LastRunText()
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.Results.Count == 0) return "";
            int deaths = 0, helped = 0;
            float time = 0f;
            foreach (var r in gm.Results)
            {
                deaths += r.totalDeaths;
                helped += r.usedEchoDeaths;
                time += r.completionTime;
            }
            return $"LAST RUN: {gm.Results.Count} CHAMBERS   {deaths} DEATHS   {helped} INTENTIONAL DEATHS   {time:0}s";
        }

        private void Update()
        {
            if (_prompt != null)
            {
                var c = _prompt.color;
                c.a = 0.55f + 0.45f * Mathf.Sin(Time.time * 3f);
                _prompt.color = c;
            }

            if (InputReader.ConfirmPressed) GameManager.Instance?.StartGame();
            else if (InputReader.BackPressed)
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }
        }
    }
}
