using UnityEngine;
using UnityEngine.UI;

namespace Campus
{
    /// <summary>
    /// 空间撕裂的闪电缝：运行时生成一张锯齿状发光线，从左上拉到右下，
    /// 出现后 0.6 秒内闪两下再消失。
    /// </summary>
    public sealed class LightningCrack : MonoBehaviour
    {
        private RawImage img;
        private Texture2D tex;
        private float life;
        private float age;

        public static void Spawn(Transform parent, Vector2 from01, Vector2 to01)
        {
            var go = new GameObject("LightningCrack");
            go.transform.SetParent(parent, false);

            var crack = go.AddComponent<LightningCrack>();
            crack.Build(from01, to01);
        }

        private void Build(Vector2 from01, Vector2 to01)
        {
            tex = BuildTexture(from01, to01, 1024, 1024);

            img = gameObject.AddComponent<RawImage>();
            img.texture = tex;
            img.raycastTarget = false;
            img.color = new Color(1f, 1f, 1f, 1f);

            var t = img.rectTransform;
            t.anchorMin = Vector2.zero;
            t.anchorMax = Vector2.one;
            t.offsetMin = Vector2.zero;
            t.offsetMax = Vector2.zero;

            // 拉到全屏：Canvas 排序放在最上层
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 320;

            life = 1.05f;
        }

        private static Texture2D BuildTexture(Vector2 from, Vector2 to, int w, int h)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            var px = new Color32[w * h];

            for (int i = 0; i < px.Length; i++) px[i] = new Color32(0, 0, 0, 0);

            Vector2 a = new Vector2(from.x * w, from.y * h);
            Vector2 b = new Vector2(to.x * w, to.y * h);

            // 主裂缝：锯齿折线
            int steps = 26;
            Vector2 prev = a;
            var rng = new System.Random(20240517);

            for (int i = 1; i <= steps; i++)
            {
                float t = i / (float)steps;

                Vector2 p = Vector2.Lerp(a, b, t);

                // 垂直于裂缝方向的抖动
                Vector2 dir = (b - a).normalized;
                Vector2 perp = new Vector2(-dir.y, dir.x);

                float jitter = ((float)rng.NextDouble() - 0.5f) * (i == steps ? 0f : 46f);

                p += perp * jitter;

                DrawSegment(px, w, h, prev, p, 4, new Color32(255, 255, 255, 255));
                DrawSegment(px, w, h, prev, p, 16, new Color32(150, 205, 255, 95));
                DrawSegment(px, w, h, prev, p, 9, new Color32(200, 235, 255, 120));

                // 分支
                if (i % 6 == 0 && i < steps)
                {
                    Vector2 bp = p + perp * ((float)rng.NextDouble() - 0.5f) * 260f
                                   + dir * ((float)rng.NextDouble() * 60f);

                    DrawSegment(px, w, h, p, bp, 1, new Color32(210, 235, 255, 160));
                    DrawSegment(px, w, h, p, bp, 5, new Color32(140, 195, 255, 45));
                }

                prev = p;
            }

            tex.SetPixels32(px);
            tex.Apply();

            return tex;
        }

        private static void DrawSegment(Color32[] px, int w, int h, Vector2 a, Vector2 b, int width, Color32 color)
        {
            int steps = Mathf.CeilToInt(Vector2.Distance(a, b));

            for (int i = 0; i <= steps; i++)
            {
                Vector2 p = Vector2.Lerp(a, b, steps == 0 ? 0f : i / (float)steps);

                for (int dx = -width; dx <= width; dx++)
                {
                    for (int dy = -width; dy <= width; dy++)
                    {
                        if (dx * dx + dy * dy > width * width) continue;

                        int x = Mathf.RoundToInt(p.x) + dx;
                        int y = Mathf.RoundToInt(p.y) + dy;

                        if (x < 0 || y < 0 || x >= w || y >= h) continue;

                        int idx = y * w + x;

                        // 叠加（近似加色）
                        var c = px[idx];
                        c.r = (byte)Mathf.Min(255, c.r + color.r * color.a / 255);
                        c.g = (byte)Mathf.Min(255, c.g + color.g * color.a / 255);
                        c.b = (byte)Mathf.Min(255, c.b + color.b * color.a / 255);
                        c.a = (byte)Mathf.Max(c.a, color.a);
                        px[idx] = c;
                    }
                }
            }
        }

        private void Update()
        {
            age += Time.unscaledDeltaTime;

            float t = Mathf.Clamp01(age / life);

            if (img != null)
            {
                // 前 40% 亮，随后闪两下再消失
                float flicker = 1f;

                if (t > 0.5f) flicker = (Mathf.Repeat(age * 18f, 1f) > 0.45f) ? 0.85f : 0.25f;

                img.color = new Color(1f, 1f, 1f, Mathf.Clamp01(1f - t) * flicker);
            }

            if (age >= life)
            {
                Destroy(gameObject);
            }
        }

        private void OnDestroy()
        {
            if (tex != null)
            {
                Destroy(tex);
                tex = null;
            }
        }
    }
}
