using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 程序化特效工具箱：光环 / 火花 / 冲击波。
    ///
    /// 全部用运行时生成的贴图 + 加色混合（Additive），不占美术资源：
    ///   · SoftRing   —— 径向渐变的细环，放大时边缘是柔的，不会像纯色圆环那样生硬
    ///   · Glow       —— 径向光斑，用来做中心闪白、爆炸核心
    ///   · Spark      —— 4×4 小方块（像素风），靠加色和拖尾颜色表现火花
    ///
    /// 配色按元素走「冷端→热端」的双色渐变，
    /// 比之前单一颜色更"华丽"：外圈偏冷、内圈偏暖，肉眼看起来有层次。
    /// </summary>
    public static class FxKit
    {
        private static Sprite softRing;
        private static Sprite glow;
        private static Sprite spark;
        private static Material additive;

        public static Color FrostA = new Color(0.62f, 0.90f, 1f, 1f);
        public static Color FrostB = new Color(0.35f, 0.62f, 1f, 1f);
        public static Color FireA = new Color(1f, 0.92f, 0.62f, 1f);
        public static Color FireB = new Color(1f, 0.42f, 0.16f, 1f);
        public static Color PoisonA = new Color(0.86f, 1f, 0.55f, 1f);
        public static Color PoisonB = new Color(0.36f, 0.80f, 0.32f, 1f);
        public static Color ShockA = new Color(1f, 0.96f, 0.70f, 1f);
        public static Color ShockB = new Color(0.68f, 0.46f, 1f, 1f);
        public static Color GoldA = new Color(1f, 0.93f, 0.66f, 1f);
        public static Color GoldB = new Color(1f, 0.72f, 0.24f, 1f);

        // ── 贴图 ──────────────────────────────────────────────

        public static Sprite SoftRing()
        {
            if (softRing != null) return softRing;

            const int S = 128;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            var px = new Color[S * S];

            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float dx = (x - (S - 1) * 0.5f) / (S * 0.5f);
                    float dy = (y - (S - 1) * 0.5f) / (S * 0.5f);
                    float d = Mathf.Sqrt(dx * dx + dy * dy);

                    // 环心在 0.86，向内外各衰减
                    float a = Mathf.Clamp01(1f - Mathf.Abs(d - 0.86f) / 0.16f);
                    a = a * a * (3f - 2f * a);

                    px[y * S + x] = new Color(1f, 1f, 1f, a);
                }
            }

            tex.SetPixels(px);
            tex.Apply();

            softRing = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f);

            return softRing;
        }

        public static Sprite Glow()
        {
            if (glow != null) return glow;

            const int S = 64;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;

            var px = new Color[S * S];

            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float dx = (x - (S - 1) * 0.5f) / (S * 0.5f);
                    float dy = (y - (S - 1) * 0.5f) / (S * 0.5f);
                    float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));

                    float a = Mathf.Pow(1f - d, 2.2f);

                    px[y * S + x] = new Color(1f, 1f, 1f, a);
                }
            }

            tex.SetPixels(px);
            tex.Apply();

            glow = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f);

            return glow;
        }

        public static Sprite Spark()
        {
            if (spark != null) return spark;

            const int S = 8;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;

            var px = new Color[S * S];

            for (int y = 0; y < S; y++)
            {
                for (int x = 0; x < S; x++)
                {
                    float dx = Mathf.Abs(x - 3.5f);
                    float dy = Mathf.Abs(y - 3.5f);

                    float a = Mathf.Clamp01(1f - (dx + dy) / 4.2f);

                    px[y * S + x] = new Color(1f, 1f, 1f, a);
                }
            }

            tex.SetPixels(px);
            tex.Apply();

            spark = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 12f);

            return spark;
        }

        public static Material Additive()
        {
            if (additive != null) return additive;

            var shader = Shader.Find("Legacy Shaders/Particles/Additive");

            if (shader == null) shader = Shader.Find("Particles/Additive");

            if (shader == null) return null;

            additive = new Material(shader);

            return additive;
        }

        private static SpriteRenderer MakeRenderer(GameObject go, Sprite sprite, Color color, int order)
        {
            var sr = go.AddComponent<SpriteRenderer>();

            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = order;

            var mat = Additive();

            if (mat != null) sr.sharedMaterial = mat;

            return sr;
        }

        // ── 对外接口 ──────────────────────────────────────────

        /// <summary>光环：外圈冷色、内圈暖色，两圈错开扩散。</summary>
        /// <summary>贴图特效：Resources/Art/Fx/<name>，按米数缩放，指定寿命后淡出自毁。</summary>
        /// <summary>把任意输入夹成合法缩放值（NaN / 0 / Infinity → 兜底）。</summary>
        private static float SafeScale(float value, float fallback = 0.5f)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value <= 0.0001f) return fallback;

            return Mathf.Clamp(value, 0.02f, 200f);
        }

        public static GameObject SpriteFx(string name, Vector2 position, float meters, float life, float spinDeg = 0f)
        {
            var sprite = Resources.Load<Sprite>("Art/Fx/" + name);

            if (sprite == null) return null;

            var go = new GameObject("FxSprite_" + name);
            RunLifecycle.AttachTransient(go, false);
            go.transform.position = position;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = 1195;

            float size = Mathf.Max(0.01f, Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y));

            float scale = SafeScale(meters / size);

            go.transform.localScale = new Vector3(scale, scale, 1f);

            go.AddComponent<SpriteFxFade>().Init(sr, life, spinDeg);

            return go;
        }

        public static void Ring(Vector2 position, float radius, Color outer, Color inner, float life = 0.45f)
        {
            RingAt(position, radius, outer, life, 1.0f, 1200);
            RingAt(position, radius * 0.72f, inner, life * 0.8f, 0.55f, 1201);
        }

        private static void RingAt(Vector2 position, float radius, Color color, float life, float alpha, int order)
        {
            var go = new GameObject("FxRing");
            RunLifecycle.AttachTransient(go, false);
            go.transform.position = position;

            var sr = MakeRenderer(go, SoftRing(), new Color(color.r, color.g, color.b, color.a * alpha), order);

            float startScale = Mathf.Max(0.05f, radius * 1.6f);

            go.transform.localScale = Vector3.one * SafeScale(startScale);

            go.AddComponent<FxRing>().Init(sr, startScale, startScale * 1.6f, life);
        }

        /// <summary>中心闪白：爆炸/命中的核心高光。</summary>
        public static void Flash(Vector2 position, float radius, Color color, float life = 0.25f)
        {
            var go = new GameObject("FxFlash");
            RunLifecycle.AttachTransient(go, false);
            go.transform.position = position;

            var sr = MakeRenderer(go, Glow(), color, 1205);

            go.transform.localScale = Vector3.one * SafeScale(radius * 2f, 0.4f);

            go.AddComponent<FxFlash>().Init(sr, life);
        }

        /// <summary>火花：按锥形或圆形散开，颜色从热端渐变到冷端。</summary>
        public static void Sparks(
            Vector2 position, int count, float speed, Color hot, Color cool,
            float size = 0.16f, float life = 0.35f, Vector2? direction = null, float spreadDeg = 360f)
        {
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("FxSpark");
                RunLifecycle.AttachTransient(go, false);
                go.transform.position = position;

                var sr = MakeRenderer(go, Spark(), hot, 1202);

                go.transform.localScale = Vector3.one * SafeScale(size * Random.Range(0.7f, 1.3f), 0.15f);

                float ang;

                if (direction.HasValue)
                {
                    float baseAng = Mathf.Atan2(direction.Value.y, direction.Value.x) * Mathf.Rad2Deg;
                    ang = (baseAng + Random.Range(-spreadDeg, spreadDeg)) * Mathf.Deg2Rad;
                }
                else
                {
                    ang = Random.Range(0f, Mathf.PI * 2f);
                }

                var vel = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * speed * Random.Range(0.6f, 1.2f);

                go.AddComponent<FxSpark>().Init(sr, vel, hot, cool, life * Random.Range(0.8f, 1.2f));
            }
        }

        /// <summary>命中：闪白 + 火花 + 细环，一次到位。</summary>
        public static void Hit(Vector2 position, Color color, float scale = 1f)
        {
            Flash(position, 0.20f * scale, new Color(color.r, color.g, color.b, 0.45f), 0.13f);
            Sparks(position, Mathf.RoundToInt(11 * scale) + 5, 3.6f * scale, color,
                new Color(color.r * 0.7f, color.g * 0.7f, color.b, 0.9f), 0.13f * scale, 0.28f);
        }

        /// <summary>爆炸：大环 + 闪白 + 大量火花。</summary>
        public static void Explosion(Vector2 position, float radius, Color hot, Color cool)
        {
            SpriteFx("fx_shockwave", position, radius * 2.4f, 0.5f);

            Ring(position, radius, cool, hot, 0.5f);
            Flash(position, radius * 0.45f, new Color(hot.r, hot.g, hot.b, 0.55f), 0.18f);
            Sparks(position, 30, radius * 3.6f, hot, cool, 0.18f, 0.55f);
        }
    }

    /// <summary>扩散光环：从小到大、从亮到透明。</summary>
    public sealed class FxRing : MonoBehaviour
    {
        private SpriteRenderer sr;
        private float from;
        private float to;
        private float startAlpha = 1f;
        private float life;
        private float t;

        public void Init(SpriteRenderer renderer, float start, float end, float duration)
        {
            sr = renderer;
            from = start;
            to = end;
            startAlpha = sr != null ? sr.color.a : 1f;
            life = Mathf.Max(0.05f, duration);
        }

        private void Update()
        {
            t += Time.deltaTime;

            float k = Mathf.Clamp01(t / life);

            transform.localScale = Vector3.one * Mathf.Lerp(from, to, 1f - (1f - k) * (1f - k));

            if (sr != null)
            {
                var c = sr.color;
                c.a = startAlpha * (1f - k * k);
                sr.color = c;
            }

            if (k >= 1f) Destroy(gameObject);
        }
    }

    /// <summary>中心闪光：迅速消失。</summary>
    public sealed class FxFlash : MonoBehaviour
    {
        private SpriteRenderer sr;
        private float startScale = 0.4f;
        private float startAlpha = 1f;
        private float life;
        private float t;

        public void Init(SpriteRenderer renderer, float duration)
        {
            sr = renderer;
            float cur = transform.localScale.x;
            startScale = (float.IsNaN(cur) || float.IsInfinity(cur) || cur <= 0.0001f) ? 0.4f : cur;
            startAlpha = sr != null ? sr.color.a : 1f;
            life = Mathf.Max(0.05f, duration);
        }

        private void Update()
        {
            t += Time.deltaTime;

            float k = Mathf.Clamp01(t / life);

            float next = Mathf.Clamp(Mathf.Lerp(startScale, startScale * 1.6f, k), 0.02f, 40f);

            transform.localScale = new Vector3(next, next, 1f);

            if (sr != null)
            {
                var c = sr.color;
                c.a = startAlpha * Mathf.Max(0f, 1f - k);
                sr.color = c;
            }

            if (k >= 1f) Destroy(gameObject);
        }
    }

    /// <summary>火花粒子：初速 + 阻尼 + 颜色从热到冷。</summary>
    public sealed class FxSpark : MonoBehaviour
    {
        private SpriteRenderer sr;
        private Vector2 vel;
        private Color hot;
        private Color cool;
        private float startScale = 0.15f;
        private float life;
        private float t;

        public void Init(SpriteRenderer renderer, Vector2 velocity, Color hotColor, Color coolColor, float duration)
        {
            sr = renderer;
            vel = velocity;
            hot = hotColor;
            cool = coolColor;
            float cur = transform.localScale.x;
            startScale = (float.IsNaN(cur) || float.IsInfinity(cur) || cur <= 0.0001f) ? 0.15f : cur;
            life = Mathf.Max(0.05f, duration);
        }

        private void Update()
        {
            t += Time.deltaTime;

            float k = Mathf.Clamp01(t / life);

            transform.position += (Vector3)(vel * Time.deltaTime);

            vel *= Mathf.Exp(-4.5f * Time.deltaTime);

            transform.localScale = Vector3.one * Mathf.Lerp(startScale, 0.02f, k);

            if (sr != null)
            {
                var c = Color.Lerp(hot, cool, k);
                c.a = 1f - k * k;
                sr.color = c;
            }

            if (k >= 1f) Destroy(gameObject);
        }
    }

    /// <summary>贴图特效淡出：可选自转，寿命结束销毁。</summary>
    public sealed class SpriteFxFade : MonoBehaviour
    {
        private SpriteRenderer sr;
        private float life;
        private float age;
        private float spin;
        private Color baseColor;

        public void Init(SpriteRenderer renderer, float lifetime, float spinDeg)
        {
            sr = renderer;
            life = Mathf.Max(0.05f, lifetime);
            spin = spinDeg;

            if (sr != null) baseColor = sr.color;
        }

        private void Update()
        {
            age += Time.deltaTime;

            float t = Mathf.Clamp01(age / life);

            if (spin != 0f) transform.Rotate(0f, 0f, spin * Time.deltaTime);

            if (sr != null)
            {
                var c = baseColor;
                c.a = baseColor.a * (1f - t);
                sr.color = c;
            }

            if (t >= 1f) Destroy(gameObject);
        }
    }
}
