using UnityEngine;

namespace DieAgain
{
    /// <summary>Small helpers that hide API differences between Unity 2022 LTS and Unity 6.</summary>
    public static class Compat
    {
        public static Vector2 GetVelocity(this Rigidbody2D rb)
        {
#if UNITY_6000_0_OR_NEWER
            return rb.linearVelocity;
#else
            return rb.velocity;
#endif
        }

        public static void SetVelocity(this Rigidbody2D rb, Vector2 v)
        {
#if UNITY_6000_0_OR_NEWER
            rb.linearVelocity = v;
#else
            rb.velocity = v;
#endif
        }

        private static Sprite _square;

        /// <summary>A 1x1 world-unit white square, created at runtime if no sprite asset is given.</summary>
        public static Sprite WhiteSquare
        {
            get
            {
                if (_square != null) return _square;
                var tex = new Texture2D(4, 4) { filterMode = FilterMode.Point, name = "DieAgainWhite" };
                var px = new Color[16];
                for (int i = 0; i < px.Length; i++) px[i] = Color.white;
                tex.SetPixels(px);
                tex.Apply();
                _square = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
                return _square;
            }
        }

        private static Font _font;

        public static Font UIFont
        {
            get
            {
                if (_font != null) return _font;
                try { _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { /* older Unity */ }
                if (_font == null)
                {
                    try { _font = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch { /* newer Unity */ }
                }
                return _font;
            }
        }
    }
}
