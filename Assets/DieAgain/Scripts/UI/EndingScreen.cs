using UnityEngine;
using UnityEngine.UI;

namespace DieAgain
{
    /// <summary>The ending: the subject escapes the facility. Shows totals for the run, Enter returns to the menu.</summary>
    public class EndingScreen : MonoBehaviour
    {
        [TextArea]
        [SerializeField] private string story =
            "The last door opens onto daylight.\n" +
            "Behind you, the facility keeps rebuilding a subject that is no longer there.\n" +
            "Every echo you left is still inside, holding a door open.";

        private Text _prompt;
        private float _inputDelay = 1.5f;

        private void Start()
        {
            var canvas = UIFactory.CreateCanvas("EndingCanvas", 0, transform);
            var root = canvas.transform;
            UIFactory.CreatePanel(root, "Background", new Color(0.02f, 0.03f, 0.05f, 0.7f));
            UIFactory.CreateVignette(root);

            UIFactory.CreateText(root, "Title", "YOU ESCAPED", 120, new Vector2(0.5f, 0.5f), new Vector2(0f, 300f),
                new Vector2(1600f, 160f), TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.35f));
            UIFactory.CreateText(root, "Story", story, 36, new Vector2(0.5f, 0.5f), new Vector2(0f, 140f),
                new Vector2(1500f, 180f), TextAnchor.MiddleCenter, new Color(0.45f, 0.9f, 1f));
            UIFactory.CreateText(root, "Totals", Totals(), 34, new Vector2(0.5f, 0.5f), new Vector2(0f, -90f),
                new Vector2(1200f, 260f), TextAnchor.UpperCenter, Color.white);
            _prompt = UIFactory.CreateText(root, "Prompt", "PRESS ENTER TO RETURN TO THE MENU", 40, new Vector2(0.5f, 0f),
                new Vector2(0f, 80f), new Vector2(1400f, 60f), TextAnchor.MiddleCenter, Color.white);
        }

        private static string Totals()
        {
            var gm = GameManager.Instance;
            if (gm == null || gm.Results.Count == 0) return "";
            int deaths = 0, intentional = 0, secrets = 0, secretsTotal = 0;
            float time = 0f;
            foreach (var r in gm.Results)
            {
                deaths += r.totalDeaths;
                intentional += r.usedEchoDeaths;
                secrets += r.secretsFound;
                secretsTotal += r.secretsTotal;
                time += r.completionTime;
            }
            int m = Mathf.FloorToInt(time / 60f);
            float s = time - m * 60f;
            return $"CHAMBERS CLEARED     {gm.Results.Count}\n" +
                   $"TOTAL TIME           {m:00}:{s:00.0}\n" +
                   $"TOTAL DEATHS         {deaths}\n" +
                   $"INTENTIONAL DEATHS   {intentional}\n" +
                   $"SECRETS FOUND        {secrets} / {secretsTotal}";
        }

        private void Update()
        {
            if (_prompt != null)
            {
                var c = _prompt.color;
                c.a = 0.55f + 0.45f * Mathf.Sin(Time.time * 3f);
                _prompt.color = c;
            }

            _inputDelay -= Time.deltaTime;
            if (_inputDelay <= 0f && InputReader.ConfirmPressed) GameManager.Instance?.LoadMainMenu();
        }
    }
}
