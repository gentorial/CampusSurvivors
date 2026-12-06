using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>SpriteTweenFx 使用的插值曲线。</summary>
    public enum FxEase : byte
    {
        Linear = 0,
        OutQuad = 1,
        InQuad = 2,
    }

    /// <summary>
    /// 统一池化的精灵补间特效组件（缩放 / 颜色与透明度淡出 / 速度阻尼 / 自转 / 加色混合）。
    /// 取代工程内分散的十余个非池化一次性 VFX MonoBehaviour，到时自动归还 ObjectPoolManager。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SpriteTweenFx : MonoBehaviour, IPoolable
    {
        private static readonly List<SpriteTweenFx> Active = new List<SpriteTweenFx>(64);
        private static bool resetHooked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            Active.Clear();
            resetHooked = false;
        }

        private SpriteRenderer sr;
        private Material defaultMaterial;
        private bool inActiveList;
        private bool isPooled;

        private Vector2 startScale;
        private Vector2 endScale;
        private Color startColor;
        private Color endColor;
        private Vector2 velocity;
        private float damping;
        private float spinDeg;
        private float life;
        private float age;
        private FxEase scaleEase;
        private FxEase alphaEase;

        /// <summary>生成一枚均匀缩放的池化精灵特效。</summary>
        public static SpriteTweenFx Spawn(
            Vector2 position,
            Sprite sprite,
            Color startColor,
            Color endColor,
            float startScale,
            float endScale,
            float duration,
            int sortingOrder = 1200,
            bool additive = false,
            Vector2 velocity = default,
            float damping = 0f,
            float initialAngleDeg = 0f,
            float spinDeg = 0f,
            FxEase scaleEase = FxEase.Linear,
            FxEase alphaEase = FxEase.Linear)
        {
            return Spawn(
                position, sprite, startColor, endColor,
                new Vector2(startScale, startScale),
                new Vector2(endScale, endScale),
                duration, sortingOrder, additive,
                velocity, damping, initialAngleDeg, spinDeg,
                scaleEase, alphaEase);
        }

        /// <summary>生成一枚支持非均匀缩放的池化精灵特效。</summary>
        public static SpriteTweenFx Spawn(
            Vector2 position,
            Sprite sprite,
            Color startColor,
            Color endColor,
            Vector2 startScale,
            Vector2 endScale,
            float duration,
            int sortingOrder = 1200,
            bool additive = false,
            Vector2 velocity = default,
            float damping = 0f,
            float initialAngleDeg = 0f,
            float spinDeg = 0f,
            FxEase scaleEase = FxEase.Linear,
            FxEase alphaEase = FxEase.Linear)
        {
            if (sprite == null) return null;

            EnsureResetHook();

            var pool = ObjectPoolManager.Instance;
            SpriteTweenFx fx;
            bool pooled;

            if (pool != null)
            {
                fx = pool.Get(CreateEmpty);
                pooled = true;
            }
            else
            {
                fx = CreateEmpty();
                RunLifecycle.AttachTransient(fx.gameObject, false);
                pooled = false;
            }

            if (fx == null) return null;

            fx.isPooled = pooled;
            fx.transform.position = new Vector3(position.x, position.y, 0f);
            fx.transform.rotation = initialAngleDeg != 0f
                ? Quaternion.Euler(0f, 0f, initialAngleDeg)
                : Quaternion.identity;

            fx.startScale = new Vector2(SanitizeScale(startScale.x), SanitizeScale(startScale.y));
            fx.endScale = new Vector2(SanitizeScale(endScale.x), SanitizeScale(endScale.y));
            fx.transform.localScale = new Vector3(fx.startScale.x, fx.startScale.y, 1f);

            fx.startColor = startColor;
            fx.endColor = endColor;
            fx.velocity = velocity;
            fx.damping = Mathf.Max(0f, damping);
            fx.spinDeg = spinDeg;
            fx.life = Mathf.Max(0.02f, duration);
            fx.age = 0f;
            fx.scaleEase = scaleEase;
            fx.alphaEase = alphaEase;

            if (fx.sr != null)
            {
                fx.sr.sprite = sprite;
                fx.sr.color = startColor;
                fx.sr.sortingOrder = sortingOrder;

                Material mat = additive ? FxKit.Additive() : null;
                fx.sr.sharedMaterial = mat != null ? mat : fx.defaultMaterial;
            }

            fx.gameObject.SetActive(true);
            fx.RegisterActive();

            return fx;
        }

        private static SpriteTweenFx CreateEmpty()
        {
            var go = new GameObject("SpriteTweenFx");
            var fx = go.AddComponent<SpriteTweenFx>();
            fx.sr = go.AddComponent<SpriteRenderer>();
            fx.defaultMaterial = fx.sr.sharedMaterial;
            return fx;
        }

        private static void EnsureResetHook()
        {
            if (resetHooked) return;
            resetHooked = true;
            RunLifecycle.OnRunReset += RecycleAllActive;
        }

        public static void RecycleAllActive()
        {
            for (int i = Active.Count - 1; i >= 0; i--)
            {
                var fx = Active[i];
                if (fx != null) fx.Recycle();
                else Active.RemoveAt(i);
            }
        }

        private static float SanitizeScale(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value <= 0.0001f) return 0.02f;
            return Mathf.Clamp(value, 0.01f, 200f);
        }

        private static float EvalEase(float t, FxEase ease)
        {
            switch (ease)
            {
                case FxEase.OutQuad: return 1f - (1f - t) * (1f - t);
                case FxEase.InQuad: return t * t;
                default: return t;
            }
        }

        private void RegisterActive()
        {
            if (inActiveList) return;
            inActiveList = true;
            Active.Add(this);
        }

        private void UnregisterActive()
        {
            if (!inActiveList) return;
            inActiveList = false;
            Active.Remove(this);
        }

        public void OnSpawned()
        {
            gameObject.SetActive(true);
        }

        public void OnDespawned()
        {
            UnregisterActive();
            life = 0f;
            age = 0f;
            velocity = Vector2.zero;
            damping = 0f;
            spinDeg = 0f;
            transform.rotation = Quaternion.identity;
            transform.localScale = Vector3.one;

            if (sr != null)
            {
                sr.sprite = null;
                if (defaultMaterial != null) sr.sharedMaterial = defaultMaterial;
            }
        }

        private void OnDestroy()
        {
            UnregisterActive();
        }

        private void Update()
        {
            if (life <= 0f) return;

            float dt = Time.deltaTime;
            age += dt;

            if (velocity.sqrMagnitude > 0.000001f)
            {
                transform.position += new Vector3(velocity.x * dt, velocity.y * dt, 0f);
                if (damping > 0f) velocity *= Mathf.Exp(-damping * dt);
            }

            if (spinDeg != 0f)
            {
                transform.Rotate(0f, 0f, spinDeg * dt);
            }

            float k = Mathf.Clamp01(age / life);

            float sk = EvalEase(k, scaleEase);
            float sx = Mathf.Lerp(startScale.x, endScale.x, sk);
            float sy = Mathf.Lerp(startScale.y, endScale.y, sk);
            transform.localScale = new Vector3(sx, sy, 1f);

            if (sr != null)
            {
                float ak = EvalEase(k, alphaEase);
                sr.color = new Color(
                    Mathf.Lerp(startColor.r, endColor.r, k),
                    Mathf.Lerp(startColor.g, endColor.g, k),
                    Mathf.Lerp(startColor.b, endColor.b, k),
                    Mathf.Lerp(startColor.a, endColor.a, ak));
            }

            if (k >= 1f) Recycle();
        }

        public void Recycle()
        {
            UnregisterActive();
            life = 0f;

            if (isPooled && ObjectPoolManager.Instance != null)
            {
                ObjectPoolManager.Instance.Release(this);
            }
            else
            {
                Destroy(gameObject);
            }
        }
    }

    /// <summary>
    /// 程序化特效工具箱：光环 / 火花 / 冲击波 / 贴图淡出（全部走 SpriteTweenFx 对象池）。
    ///
    /// 运行时生成的贴图 + 加色混合（Additive），不占美术资源：
    ///   · SoftRing —— 径向渐变的细环，放大时边缘柔和
    ///   · Glow     —— 径向光斑，用来做中心闪白、爆炸核心
    ///   · Spark    —— 8×8 像素火花
    ///
    /// 配色按元素走「冷端→热端」的双色渐变，外圈偏冷、内圈偏暖，更有层次感。
    /// </summary>
    public static class FxKit
    {
        private static Sprite softRing;
        private static Sprite glow;
        private static Sprite spark;
        private static Material additive;
        private static readonly Dictionary<string, Sprite> spriteCache = new Dictionary<string, Sprite>(16);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            softRing = null;
            glow = null;
            spark = null;
            additive = null;
            spriteCache.Clear();
        }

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

        /// <summary>把任意输入夹成合法缩放值（NaN / 0 / Infinity → 兜底）。</summary>
        private static float SafeScale(float value, float fallback = 0.5f)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value <= 0.0001f) return fallback;

            return Mathf.Clamp(value, 0.02f, 200f);
        }

        // ── 对外接口 ──────────────────────────────────────────

        /// <summary>直接播放一张已加载好的贴图特效（按米数缩放，支持初始朝向、自转与淡出）。</summary>
        public static SpriteTweenFx PlaySprite(
            Sprite sprite, Vector2 position, float meters, Color color, float life,
            int sortingOrder = 1450, float rotationDeg = 0f, float spinDeg = 0f, bool additive = false)
        {
            if (sprite == null) return null;

            float spriteSize = Mathf.Max(0.01f, Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y));
            float scale = SafeScale(meters / spriteSize);
            var endColor = new Color(color.r, color.g, color.b, 0f);

            return SpriteTweenFx.Spawn(
                position, sprite, color, endColor,
                scale, scale, Mathf.Max(0.05f, life),
                sortingOrder, additive,
                initialAngleDeg: rotationDeg,
                spinDeg: spinDeg);
        }

        /// <summary>两点之间的发光线段特效（供连锁电弧等替代非池化 LineRenderer）。</summary>
        public static SpriteTweenFx PlaySegment(
            Vector2 from, Vector2 to, float width, Color startColor, Color endColor,
            float life, int sortingOrder = 1206, bool additive = true)
        {
            Vector2 delta = to - from;
            float len = delta.magnitude;
            if (len < 0.001f) return null;

            float angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
            var scale = new Vector2(len, Mathf.Max(0.02f, width));

            return SpriteTweenFx.Spawn(
                (from + to) * 0.5f, SpriteFactory.Square,
                startColor, new Color(endColor.r, endColor.g, endColor.b, 0f),
                scale, scale, Mathf.Max(0.02f, life),
                sortingOrder, additive,
                initialAngleDeg: angle);
        }

        /// <summary>贴图特效：Resources/Art/Fx/&lt;name&gt;，按米数缩放，指定寿命后淡出回池。</summary>
        public static GameObject SpriteFx(string name, Vector2 position, float meters, float life, float spinDeg = 0f)
        {
            if (string.IsNullOrEmpty(name)) return null;

            if (!spriteCache.TryGetValue(name, out var sprite) || sprite == null)
            {
                sprite = Resources.Load<Sprite>("Art/Fx/" + name);
                spriteCache[name] = sprite;
            }

            var fx = PlaySprite(sprite, position, meters, Color.white, life, sortingOrder: 1195, spinDeg: spinDeg);
            return fx != null ? fx.gameObject : null;
        }

        /// <summary>光环：外圈冷色、内圈暖色，两圈错开扩散。</summary>
        public static void Ring(Vector2 position, float radius, Color outer, Color inner, float life = 0.45f)
        {
            RingAt(position, radius, outer, life, 1.0f, 1200);
            RingAt(position, radius * 0.72f, inner, life * 0.8f, 0.55f, 1201);
        }

        private static void RingAt(Vector2 position, float radius, Color color, float life, float alpha, int order)
        {
            float startScale = SafeScale(Mathf.Max(0.05f, radius * 1.6f));
            var startCol = new Color(color.r, color.g, color.b, color.a * alpha);
            var endCol = new Color(color.r, color.g, color.b, 0f);

            SpriteTweenFx.Spawn(
                position, SoftRing(), startCol, endCol,
                startScale, startScale * 1.6f, Mathf.Max(0.05f, life),
                order, additive: true,
                scaleEase: FxEase.OutQuad,
                alphaEase: FxEase.InQuad);
        }

        /// <summary>中心闪白：爆炸/命中的核心高光。</summary>
        public static void Flash(Vector2 position, float radius, Color color, float life = 0.25f)
        {
            float startScale = SafeScale(radius * 2f, 0.4f);
            float endScale = Mathf.Clamp(startScale * 1.6f, 0.02f, 40f);
            var endCol = new Color(color.r, color.g, color.b, 0f);

            SpriteTweenFx.Spawn(
                position, Glow(), color, endCol,
                startScale, endScale, Mathf.Max(0.05f, life),
                1205, additive: true);
        }

        /// <summary>火花：按锥形或圆形散开，颜色从热端渐变到冷端。</summary>
        public static void Sparks(
            Vector2 position, int count, float speed, Color hot, Color cool,
            float size = 0.16f, float life = 0.35f, Vector2? direction = null, float spreadDeg = 360f)
        {
            var sparkSprite = Spark();
            var startCol = new Color(hot.r, hot.g, hot.b, 1f);
            var endCol = new Color(cool.r, cool.g, cool.b, 0f);

            for (int i = 0; i < count; i++)
            {
                float startScale = SafeScale(size * Random.Range(0.7f, 1.3f), 0.15f);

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
                float dur = Mathf.Max(0.05f, life * Random.Range(0.8f, 1.2f));

                SpriteTweenFx.Spawn(
                    position, sparkSprite, startCol, endCol,
                    startScale, 0.02f, dur,
                    1202, additive: true,
                    velocity: vel, damping: 4.5f,
                    scaleEase: FxEase.Linear,
                    alphaEase: FxEase.InQuad);
            }
        }

        /// <summary>命中：闪白 + 火花，一次到位。</summary>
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
}
