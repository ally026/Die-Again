using System.Collections;
using UnityEngine;

namespace DieAgain
{
    /// <summary>Small burst of squares when the player dies. Purely visual.</summary>
    public class DeathBurst : MonoBehaviour
    {
        public static void Spawn(Vector2 at, Color color, Sprite sprite)
        {
            var go = new GameObject("DeathBurst");
            go.transform.position = at;
            go.AddComponent<DeathBurst>().Play(color, sprite != null ? sprite : Compat.WhiteSquare);
        }

        private void Play(Color color, Sprite sprite) => StartCoroutine(Run(color, sprite));

        private IEnumerator Run(Color color, Sprite sprite)
        {
            const int count = 10;
            var parts = new Transform[count];
            var vel = new Vector2[count];
            var renderers = new SpriteRenderer[count];
            for (int i = 0; i < count; i++)
            {
                var p = new GameObject("p");
                p.transform.SetParent(transform, false);
                p.transform.localScale = Vector3.one * Random.Range(0.12f, 0.25f);
                var sr = p.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.color = color;
                sr.sortingOrder = 20;
                parts[i] = p.transform;
                renderers[i] = sr;
                vel[i] = Random.insideUnitCircle.normalized * Random.Range(3f, 7f) + Vector2.up * 2f;
            }

            float t = 0f;
            const float life = 0.6f;
            while (t < life)
            {
                t += Time.deltaTime;
                for (int i = 0; i < count; i++)
                {
                    vel[i] += Vector2.down * 18f * Time.deltaTime;
                    parts[i].localPosition += (Vector3)(vel[i] * Time.deltaTime);
                    var c = renderers[i].color;
                    c.a = 1f - t / life;
                    renderers[i].color = c;
                }
                yield return null;
            }
            Destroy(gameObject);
        }
    }
}
