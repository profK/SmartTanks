using UnityEngine;

namespace SmartTanks
{
    /// <summary>Builds the few sprites the game needs in code, so it runs without any imported art.</summary>
    public static class SpriteFactory
    {
        private static Sprite _square, _circle, _tank;

        public static Sprite Square => _square != null ? _square : (_square = Make(4, 4, 4, (x, y) => Color.white));

        public static Sprite Circle => _circle != null ? _circle : (_circle = Make(16, 16, 16, (x, y) =>
        {
            float dx = x - 7.5f, dy = y - 7.5f;
            return dx * dx + dy * dy <= 7.6f * 7.6f ? Color.white : Color.clear;
        }));

        /// <summary>Top-down tank, barrel towards +Y, drawn grey so a tint colours it.</summary>
        public static Sprite Tank => _tank != null ? _tank : (_tank = Make(32, 32, 32, (x, y) =>
        {
            bool tread = (x >= 3 && x < 9 || x >= 23 && x < 29) && y >= 3 && y < 29;
            if (tread) return y % 4 < 2 ? new Color(0.62f, 0.62f, 0.62f) : new Color(0.42f, 0.42f, 0.42f);
            if (x >= 15 && x < 17 && y >= 21 && y < 32) return new Color(0.9f, 0.9f, 0.9f);
            if (x >= 12 && x < 20 && y >= 11 && y < 21) return new Color(0.85f, 0.85f, 0.85f);
            if (x >= 9 && x < 23 && y >= 5 && y < 27) return Color.white;
            return Color.clear;
        }));

        private static Sprite Make(int w, int h, float pixelsPerUnit, System.Func<int, int, Color> paint)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    pixels[y * w + x] = paint(x, y);
            tex.SetPixels32(pixels);
            tex.Apply();
            var sprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), pixelsPerUnit);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }
    }
}
