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

    /// <summary>特效显示档位（默认常规完整、无尽自动降载为精简，用户手动切换后按选定档位生效）。</summary>
    public enum VfxQuality : byte
    {
        Full = 0,
        Reduced = 1,
        Minimal = 2,
    }

    /// <summary>
    /// 统一池化的精灵补间特效组件（缩放 / 颜色与透明度淡出 / 速度阻尼 / 自转 / 加色混合）。
    /// 取代工程内分散的十余个非池化一次性 VFX MonoBehaviour，到时自动归还 ObjectPoolManager。
    /// 使用 O(1) swap-remove 追踪活跃列表并受 FxKit 硬上限保护，避免无尽后期卡死。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SpriteTweenFx : MonoBehaviour, IPoolable
    {
        private static readonly List<SpriteTweenFx> Active = new List<SpriteTweenFx>(128);
        private static readonly System.Func<SpriteTweenFx> Factory = CreateEmpty;
        private static int activeRingCount;
        private static bool resetHooked;

        /// <summary>当前同屏活跃的池化补间特效总数。</summary>
        public static int ActiveCount => Active.Count;

        /// <summary>当前同屏活跃的圆环类特效数量。</summary>
        public static int ActiveRingCount => activeRingCount;

        /// <summary>当前特效池负载比例（0–1，用于动态削减火花与拖尾）。</summary>
        public static float LoadRatio => Mathf.Clamp01(Active.Count / (float)Mathf.Max(1, FxKit.MaxActiveTweens));

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            Active.Clear();
            activeRingCount = 0;
            resetHooked = false;
        }

        private SpriteRenderer sr;
        private Material defaultMaterial;
        private int activeIndex = -1;
        private bool isPooled;
        private bool isRing;
        private bool isCritical;

        private Vector2 startScale;
        private Vector2 endScale;
        private Color startColor;
        private Color endColor;
        private Vector2 velocity;
        private float damping;
        private float spinDeg;
        private float life;
        private float age;
        /// <summary>为 true 时本次生成的粒子使用 unscaledDeltaTime（供暂停态 EndOverlay 礼花播完且不冻结）。</summary>
        public static bool SpawnWithUnscaledTime;

        private FxEase scaleEase;
        private FxEase alphaEase;
        private bool useUnscaledTime;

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
            FxEase alphaEase = FxEase.Linear,
            bool critical = false,
            bool isRing = false)
        {
            return Spawn(
                position, sprite, startColor, endColor,
                new Vector2(startScale, startScale),
                new Vector2(endScale, endScale),
                duration, sortingOrder, additive,
                velocity, damping, initialAngleDeg, spinDeg,
                scaleEase, alphaEase, critical, isRing);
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
            FxEase alphaEase = FxEase.Linear,
            bool critical = false,
            bool isRing = false)
        {
            if (sprite == null) return null;

            int cap = FxKit.MaxActiveTweens;
            if (!critical)
            {
                if (Active.Count >= cap) return null;
                if (isRing && activeRingCount >= FxKit.MaxActiveRings) return null;
            }
            else if (Active.Count >= cap + 48)
            {
                return null;
            }

            EnsureResetHook();

            var pool = ObjectPoolManager.Instance;
            SpriteTweenFx fx;
            bool pooled;

            if (pool != null)
            {
                fx = pool.Get(Factory);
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
            fx.isRing = isRing;
            fx.isCritical = critical;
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
            fx.useUnscaledTime = SpawnWithUnscaledTime;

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
            RunLifecycle.RegisterReset(RecycleAllActive);
            RunLifecycle.RegisterTransientCleaner(RecycleAllActive);
        }

        public static void RecycleAllActive()
        {
            while (Active.Count > 0)
            {
                int last = Active.Count - 1;
                var fx = Active[last];
                if (fx != null) fx.Recycle();
                else Active.RemoveAt(last);
            }
            activeRingCount = 0;
        }

        /// <summary>切到更低特效档位时立即回收非关键装饰特效，立刻还给玩家清晰视野。</summary>
        public static void RecycleNonCriticalActive()
        {
            for (int i = Active.Count - 1; i >= 0; i--)
            {
                var fx = Active[i];
                if (fx == null)
                {
                    RemoveSlotAt(i);
                    continue;
                }

                if (!fx.isCritical) fx.Recycle();
            }
        }

        private static void RemoveSlotAt(int index)
        {
            int last = Active.Count - 1;
            if (index < 0 || index > last) return;

            if (index != last)
            {
                var moved = Active[last];
                Active[index] = moved;
                if (moved != null) moved.activeIndex = index;
            }

            Active.RemoveAt(last);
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
            if (activeIndex >= 0) return;
            activeIndex = Active.Count;
            Active.Add(this);
            if (isRing) activeRingCount++;
        }

        private void UnregisterActive()
        {
            if (activeIndex < 0) return;
            int idx = activeIndex;
            activeIndex = -1;
            if (isRing && activeRingCount > 0) activeRingCount--;
            RemoveSlotAt(idx);
        }

        public void OnSpawned()
        {
            gameObject.SetActive(true);
        }

        public void OnDespawned()
        {
            UnregisterActive();
            isRing = false;
            isCritical = false;
            useUnscaledTime = false;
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

            float dt = useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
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
            else if (Application.isPlaying)
            {
                Destroy(gameObject);
            }
            else
            {
                DestroyImmediate(gameObject);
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
        /// <summary>玩家地面爆发贴图层（在 GroundZone=120 / Shadow=125 之上，Pickup=150 / 敌弹=330 / 角色之下）。</summary>
        public const int GroundFxOrder = 136;

        /// <summary>玩家元素扩散环图层（铺在地面，绝不遮挡角色与敌方弹幕）。</summary>
        public const int GroundRingOrder = 140;

        /// <summary>敌方/BOSS 关键预警环图层。</summary>
        public const int CriticalRingOrder = 1200;

        private static VfxQuality configuredQuality = VfxQuality.Full;
        private static bool userOverrodeQuality;

        /// <summary>用户配置的特效档位（重开局保留，不随单局复位）。</summary>
        public static VfxQuality Quality => configuredQuality;

        /// <summary>当前实际生效档位：未手动切换时，无尽模式自动降载为「精简」。</summary>
        public static VfxQuality EffectiveQuality =>
            !userOverrodeQuality && RunDirector.IsEndlessMode ? VfxQuality.Reduced : configuredQuality;

        /// <summary>当前是否处于无尽自动降载状态。</summary>
        public static bool IsAutoReducedInEndless => !userOverrodeQuality && RunDirector.IsEndlessMode;

        /// <summary>当前生效档位对应的同屏补间特效硬上限。</summary>
        public static int MaxActiveTweens
        {
            get
            {
                switch (EffectiveQuality)
                {
                    case VfxQuality.Minimal: return 40;
                    case VfxQuality.Reduced: return 110;
                    default: return 260;
                }
            }
        }

        /// <summary>当前生效档位对应的非关键圆环硬上限。</summary>
        public static int MaxActiveRings
        {
            get
            {
                switch (EffectiveQuality)
                {
                    case VfxQuality.Minimal: return 4;
                    case VfxQuality.Reduced: return 12;
                    default: return 28;
                }
            }
        }

        /// <summary>当前生效档位对应的我方地面区域（水渍/冰面/毒潭）软上限。</summary>
        public static int MaxPlayerGroundZones
        {
            get
            {
                switch (EffectiveQuality)
                {
                    case VfxQuality.Minimal: return 12;
                    case VfxQuality.Reduced: return 18;
                    default: return 28;
                }
            }
        }

        /// <summary>手动设置特效档位（之后不再因进入无尽被自动覆盖）。</summary>
        public static void SetQuality(VfxQuality quality)
        {
            configuredQuality = quality;
            userOverrodeQuality = true;

            if (quality == VfxQuality.Minimal)
            {
                SpriteTweenFx.RecycleNonCriticalActive();
                BurstRing.RecycleAllActive();
            }
        }

        /// <summary>恢复默认策略（常规完整 / 无尽自动精简），主要供测试复位。</summary>
        public static void ResetQualityPreference()
        {
            configuredQuality = VfxQuality.Full;
            userOverrodeQuality = false;
        }

        /// <summary>按当前生效档位循环切换：完整 → 精简 → 极简 → 完整。</summary>
        public static VfxQuality CycleQuality()
        {
            VfxQuality cur = EffectiveQuality;
            VfxQuality next = cur == VfxQuality.Full
                ? VfxQuality.Reduced
                : cur == VfxQuality.Reduced
                    ? VfxQuality.Minimal
                    : VfxQuality.Full;
            SetQuality(next);
            return next;
        }

        /// <summary>返回档位中文标签。</summary>
        public static string QualityLabel(VfxQuality q)
        {
            switch (q)
            {
                case VfxQuality.Reduced: return "精简";
                case VfxQuality.Minimal: return "极简";
                default: return "完整";
            }
        }

        public static string EffectiveQualityLabel() => QualityLabel(EffectiveQuality);

        /// <summary>按当前圆环密度计算玩家地面环的透明度系数（越密越淡，防糊屏）。</summary>
        public static float ComputeGroundRingAlphaScale(VfxQuality quality, int activeRings, int maxRings)
        {
            if (quality == VfxQuality.Minimal) return 0f;
            float load = Mathf.Clamp01(activeRings / (float)Mathf.Max(1, maxRings));
            return quality == VfxQuality.Reduced
                ? Mathf.Lerp(0.45f, 0.16f, load)
                : Mathf.Lerp(0.68f, 0.26f, load);
        }

        /// <summary>按档位与当前负载动态缩放火花数量。</summary>
        public static int ScaleSparkCount(int requested, VfxQuality quality, float loadRatio)
        {
            if (requested <= 0 || quality == VfxQuality.Minimal || loadRatio >= 0.80f) return 0;

            float factor = quality == VfxQuality.Reduced
                ? Mathf.Lerp(0.35f, 0.12f, loadRatio)
                : Mathf.Lerp(1.0f, 0.25f, loadRatio);
            int scaled = Mathf.RoundToInt(requested * factor);
            if (quality == VfxQuality.Reduced) scaled = Mathf.Min(scaled, 4);
            return Mathf.Max(0, scaled);
        }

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
            configuredQuality = VfxQuality.Full;
            userOverrodeQuality = false;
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
            int sortingOrder = 1450, float rotationDeg = 0f, float spinDeg = 0f, bool additive = false,
            bool critical = false)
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
                spinDeg: spinDeg,
                critical: critical);
        }

        /// <summary>两点之间的发光线段特效（供连锁电弧等替代非池化 LineRenderer）。</summary>
        public static SpriteTweenFx PlaySegment(
            Vector2 from, Vector2 to, float width, Color startColor, Color endColor,
            float life, int sortingOrder = 1206, bool additive = true, bool critical = false)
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
                initialAngleDeg: angle,
                critical: critical);
        }

        /// <summary>贴图特效：Resources/Art/Fx/&lt;name&gt;，默认落在地面层不挡角色与敌弹。</summary>
        public static GameObject SpriteFx(
            string name, Vector2 position, float meters, float life, float spinDeg = 0f,
            int sortingOrder = GroundFxOrder, float alpha = 1f)
        {
            if (string.IsNullOrEmpty(name) || alpha <= 0.01f) return null;

            if (!spriteCache.TryGetValue(name, out var sprite) || sprite == null)
            {
                sprite = Resources.Load<Sprite>("Art/Fx/" + name);
                spriteCache[name] = sprite;
            }

            var col = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));
            var fx = PlaySprite(sprite, position, meters, col, life, sortingOrder: sortingOrder, spinDeg: spinDeg);
            return fx != null ? fx.gameObject : null;
        }

        /// <summary>关键光环（BOSS/敌人技能预警、召 BOSS 落点）：高图层且不受极简模式屏蔽。</summary>
        public static void Ring(Vector2 position, float radius, Color outer, Color inner, float life = 0.45f)
        {
            RingAt(position, radius, outer, life, 1.0f, CriticalRingOrder, additive: true, critical: true);
            if (EffectiveQuality != VfxQuality.Minimal)
            {
                RingAt(position, radius * 0.72f, inner, life * 0.8f, 0.55f, CriticalRingOrder + 1, additive: true, critical: true);
            }
        }

        /// <summary>玩家元素/状态地面扩散环：下沉到角色与敌弹下方，随密度动态压低透明度并受档位控制。</summary>
        public static void GroundRing(Vector2 position, float radius, Color outer, Color inner, float life = 0.36f)
        {
            VfxQuality q = EffectiveQuality;
            float alphaScale = ComputeGroundRingAlphaScale(q, SpriteTweenFx.ActiveRingCount, MaxActiveRings);
            if (alphaScale <= 0.01f) return;

            bool useAdditive = q == VfxQuality.Full && SpriteTweenFx.ActiveRingCount < 6;
            float dur = q == VfxQuality.Reduced ? life * 0.68f : life * 0.85f;

            RingAt(position, radius, outer, dur, alphaScale, GroundRingOrder, useAdditive, critical: false);
            if (q == VfxQuality.Full && SpriteTweenFx.ActiveRingCount < MaxActiveRings / 2)
            {
                RingAt(position, radius * 0.72f, inner, dur * 0.78f, alphaScale * 0.48f, GroundRingOrder + 1, useAdditive, critical: false);
            }
        }

        private static void RingAt(
            Vector2 position, float radius, Color color, float life, float alpha, int order,
            bool additive, bool critical)
        {
            float startScale = SafeScale(Mathf.Max(0.05f, radius * 1.6f));
            var startCol = new Color(color.r, color.g, color.b, color.a * alpha);
            var endCol = new Color(color.r, color.g, color.b, 0f);

            SpriteTweenFx.Spawn(
                position, SoftRing(), startCol, endCol,
                startScale, startScale * 1.6f, Mathf.Max(0.05f, life),
                order, additive: additive,
                scaleEase: FxEase.OutQuad,
                alphaEase: FxEase.InQuad,
                critical: critical,
                isRing: true);
        }

        /// <summary>中心闪白：爆炸/命中的核心高光。</summary>
        public static void Flash(Vector2 position, float radius, Color color, float life = 0.25f)
        {
            VfxQuality q = EffectiveQuality;
            if (q == VfxQuality.Minimal) return;
            if (SpriteTweenFx.LoadRatio >= 0.72f) return;

            float aMul = q == VfxQuality.Reduced ? 0.55f : 0.82f;
            float startScale = SafeScale(radius * 2f, 0.4f);
            float endScale = Mathf.Clamp(startScale * 1.5f, 0.02f, 32f);
            var startCol = new Color(color.r, color.g, color.b, color.a * aMul);
            var endCol = new Color(color.r, color.g, color.b, 0f);

            SpriteTweenFx.Spawn(
                position, Glow(), startCol, endCol,
                startScale, endScale, Mathf.Max(0.05f, life),
                GroundRingOrder + 4, additive: q == VfxQuality.Full);
        }

        /// <summary>火花：按档位与实时负载自动缩放数量，避免同屏数千小粒子卡死。</summary>
        public static void Sparks(
            Vector2 position, int count, float speed, Color hot, Color cool,
            float size = 0.16f, float life = 0.35f, Vector2? direction = null, float spreadDeg = 360f)
        {
            int actualCount = ScaleSparkCount(count, EffectiveQuality, SpriteTweenFx.LoadRatio);
            if (actualCount <= 0) return;

            var sparkSprite = Spark();
            var startCol = new Color(hot.r, hot.g, hot.b, 0.9f);
            var endCol = new Color(cool.r, cool.g, cool.b, 0f);

            for (int i = 0; i < actualCount; i++)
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

        /// <summary>命中：精简闪白 + 少量火花。</summary>
        public static void Hit(Vector2 position, Color color, float scale = 1f)
        {
            VfxQuality q = EffectiveQuality;
            if (q == VfxQuality.Minimal) return;

            if (SpriteTweenFx.LoadRatio < 0.65f)
            {
                Flash(position, 0.18f * scale, new Color(color.r, color.g, color.b, 0.38f), 0.11f);
            }

            int sparks = Mathf.Clamp(Mathf.RoundToInt(4 * scale) + 1, 2, 7);
            Sparks(position, sparks, 3.2f * scale, color,
                new Color(color.r * 0.7f, color.g * 0.7f, color.b, 0.85f), 0.12f * scale, 0.22f);
        }

        /// <summary>爆炸：地面扩散环 + 柔和闪白 + 适量火花（不再单次喷 30 个对象糊屏）。</summary>
        public static void Explosion(Vector2 position, float radius, Color hot, Color cool, bool groundLayer = true)
        {
            VfxQuality q = EffectiveQuality;
            if (q == VfxQuality.Minimal && groundLayer) return;

            if (q == VfxQuality.Full)
            {
                SpriteFx("fx_shockwave", position, radius * 2.1f, 0.34f,
                    sortingOrder: groundLayer ? GroundFxOrder + 1 : CriticalRingOrder - 2, alpha: 0.48f);
            }

            if (groundLayer)
            {
                GroundRing(position, radius, cool, hot, 0.38f);
            }
            else
            {
                Ring(position, radius, cool, hot, 0.45f);
            }

            Flash(position, radius * 0.38f, new Color(hot.r, hot.g, hot.b, 0.42f), 0.15f);
            Sparks(position, 9, radius * 3.0f, hot, cool, 0.15f, 0.36f);
        }
    }
}
