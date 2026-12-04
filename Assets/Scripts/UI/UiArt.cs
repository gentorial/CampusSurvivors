using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 运行时生成的 UI 小图：圆角矩形、柔和光环。
    /// 用程序画是为了不依赖外部美术，同时保持圆润的观感。
    /// </summary>
    public static class UiArt
    {
        private static readonly Dictionary<int, Sprite> rounded = new Dictionary<int, Sprite>();
        private static Sprite glow;
        private static Sprite ring;

        /// <summary>圆角矩形（9 宫格）。radius 以像素计。</summary>
        public static Sprite Rounded(int radius = 24, int size = 96)
        {
            int key = radius * 1000 + size;

            if (rounded.TryGetValue(key, out var cached) && cached != null) return cached;

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };

            var px = new Color32[size * size];

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0, Mathf.Max(radius - x, x - (size - 1 - radius)));
                    float dy = Mathf.Max(0, Mathf.Max(radius - y, y - (size - 1 - radius)));

                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(radius - d + 0.5f);

                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            }

            tex.SetPixels32(px);
            tex.Apply();

            var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));

            rounded[key] = sprite;

            return sprite;
        }

        /// <summary>径向柔光。</summary>
        public static Sprite Glow()
        {
            if (glow != null) return glow;

            const int s = 256;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);

            var px = new Color32[s * s];

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float dx = (x - s * 0.5f) / (s * 0.5f);
                    float dy = (y - s * 0.5f) / (s * 0.5f);

                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - d);

                    a = a * a;

                    px[y * s + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            }

            tex.SetPixels32(px);
            tex.Apply();

            glow = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);

            return glow;
        }

        /// <summary>细光环（出场特效）。</summary>
        public static Sprite Ring()
        {
            if (ring != null) return ring;

            const int s = 256;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);

            var px = new Color32[s * s];

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float dx = (x - s * 0.5f) / (s * 0.5f);
                    float dy = (y - s * 0.5f) / (s * 0.5f);

                    float d = Mathf.Sqrt(dx * dx + dy * dy);

                    float a = Mathf.Clamp01(1f - Mathf.Abs(d - 0.82f) * 9f);

                    px[y * s + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            }

            tex.SetPixels32(px);
            tex.Apply();

            ring = Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);

            return ring;
        }
    }
}
