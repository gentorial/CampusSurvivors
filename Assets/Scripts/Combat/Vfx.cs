using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 简易特效占位：所有「一次性视觉反馈」都从这里出。
    ///
    /// ════════════════════════════════════════════════════════════
    /// 【为什么单独一层，而不是到处 SpriteFactory.CreateVisual】
    ///  特效是最需要换美术的部分。如果每处状态系统各自 new 一个 sprite，
    ///  后期换图要改十几个文件，而且容易漏。
    ///  集中到 Vfx 之后，换美术只有两种方式：
    ///    · 改这里的颜色/形状常量（程序化占位）
    ///    · 给对应的 Sprite 字段赋值（真美术）
    ///
    /// 【当前全部是占位】
    ///  用 SpriteFactory 的程序化图形 + 颜色表示，形状语义化：
    ///    · Ring   → 爆发 / 扩散（毒传播、冰爆、沉默光环）
    ///    · Diamond→ 单点状态标记（中毒、余烬）
    ///    · Square → 范围预警（气泡、地面）
    ///
    /// 【为什么不直接换图就能用】
    ///  BurstRing 已经支持自定义 Sprite（见 EffectSprite 系列属性）。
    ///  美术接入时把 sprite 拖到 GameConfig.vfx* 字段即可，代码不用改。
    /// ════════════════════════════════════════════════════════════
    /// </summary>
    public static class Vfx
    {
        // ── 各元素的占位颜色（改这里就能整体换色调）──
        public static readonly Color FrostColor = new Color(0.55f, 0.88f, 1f, 0.85f);
        public static readonly Color FireColor = new Color(1f, 0.55f, 0.15f, 0.90f);
        public static readonly Color PoisonColor = new Color(0.50f, 0.88f, 0.30f, 0.85f);
        public static readonly Color EmberColor = new Color(1f, 0.42f, 0.20f, 0.85f);
        public static readonly Color SilenceColor = new Color(0.72f, 0.55f, 1f, 0.75f);
        public static readonly Color ShockColor = new Color(0.85f, 0.85f, 0.95f, 0.80f);

        /// <summary>圆形扩散：毒传播、冰爆、光环触发</summary>
        public static void SpreadPulse(Vector2 position, float radius, Color color)
        {
            radius = Mathf.Max(0.3f, radius);

            // 外冷内暖双圈 + 火花，比原来的单色圆环更有层次
            var hot = new Color(
                Mathf.Min(1f, color.r * 1.25f + 0.15f),
                Mathf.Min(1f, color.g * 1.25f + 0.15f),
                Mathf.Min(1f, color.b * 1.25f + 0.15f),
                1f);

            FxKit.Ring(position, radius, color, hot, 0.42f);
            FxKit.Sparks(position, 8, radius * 2.2f, hot, color, 0.14f, 0.34f);
        }

        /// <summary>冰系爆发</summary>
        public static void FrostBurst(Vector2 position, float radius)
        {
            FxKit.SpriteFx("fx_frost_shell", position, radius * 2.2f, 0.6f, -30f);
            FxKit.SpriteFx("fx_frost_floor", position, radius * 1.8f, 0.9f);

            FxKit.Explosion(position, radius, FxKit.FrostA, FxKit.FrostB);
        }

        /// <summary>火焰爆炸</summary>
        public static void FireBurst(Vector2 position, float radius)
        {
            FxKit.SpriteFx("fx_fire_body", position, radius * 2.2f, 0.55f, 40f);
            FxKit.SpriteFx("fx_fire_ground", position, radius * 1.8f, 0.9f);

            FxKit.Explosion(position, radius, FxKit.FireA, FxKit.FireB);
        }

        /// <summary>毒扩散</summary>
        public static void PoisonBurst(Vector2 position, float radius)
        {
            FxKit.Explosion(position, radius, FxKit.PoisonA, FxKit.PoisonB);
        }

        /// <summary>余烬被重新点燃</summary>
        public static void EmberRelight(Vector2 position, float radius)
        {
            FxKit.SpriteFx("fx_fire_body", position, radius * 2.2f, 0.55f, 40f);
            FxKit.SpriteFx("fx_fire_ground", position, radius * 1.8f, 0.9f);

            FxKit.Explosion(position, radius, FxKit.FireA, FxKit.FireB);
        }

        /// <summary>沉默光环（周期性）</summary>
        public static void SilenceRing(Vector2 position, float radius)
        {
            SpreadPulse(position, radius, SilenceColor);
        }

        /// <summary>减速光环（周期性）</summary>
        public static void SlowRing(Vector2 position, float radius)
        {
            SpreadPulse(position, radius, new Color(0.60f, 0.80f, 1f, 0.55f));
        }

        /// <summary>冻结碎裂</summary>
        public static void FreezeShatter(Vector2 position, float radius)
        {
            SpreadPulse(position, radius, new Color(0.80f, 0.95f, 1f, 0.95f));
        }

        /// <summary>状态层数的小标记（中毒/余烬这类"持续在跳"的状态）</summary>
        public static void StatusMark(Vector2 position, Color color, float size)
        {
            FxKit.Hit(position, color, Mathf.Max(0.5f, size * 2f));
        }

        // ════════════════════════════════════════════════════
        //  电（占位）
        // ════════════════════════════════════════════════════

        /// <summary>雷元素主色（黄白）</summary>
        public static readonly Color ElectricColor = new Color(0.95f, 0.92f, 0.45f, 0.90f);

        private static Material arcMaterial;

        private static Material SharedArcMaterial
        {
            get
            {
                if (arcMaterial == null)
                {
                    var shader = Shader.Find("Sprites/Default");
                    if (shader != null) arcMaterial = new Material(shader);
                }

                return arcMaterial;
            }
        }

        /// <summary>
        /// 连锁电弧：从 A 到 B 的一条「电」。
        ///
        /// 【当前占位做法】
        ///  在两点中点放一个环，半径取两点距离的一半，看起来像连起来了。
        ///  换美术的接入点：把 `GameConfig.vfxRingSprite` 换成「电弧/闪电」贴图，
        ///  再调整这里的半径系数即可 —— 调用方不用动。
        /// </summary>
        /// <summary>中毒状态：和回血相反，用"绿环 + 上升的小点"表现，玩家一眼能认。</summary>
        public static void PoisonStatus(Vector2 position, float radius)
        {
            var green = new Color(0.45f, 0.95f, 0.45f, 0.9f);

            BurstRing.Spawn(position, Mathf.Max(0.45f, radius), green, 0.45f);

            FxKit.SpriteFx("fx_poison_mist", position, Mathf.Max(0.6f, radius * 1.6f), 0.6f, 25f);
        }

        public static void ElectricChain(Vector2 from, Vector2 to)
        {
            Vector2 mid = (from + to) * 0.5f;

            float distance = (to - from).magnitude;

            if (distance < 0.01f) return;

            // 两点之间的高亮黄色折线（带 2 段抖动，像电弧）
            var arcGo = new GameObject("ElectricArc");
            RunLifecycle.AttachTransient(arcGo, false);

            var lr = arcGo.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = 4;
            lr.startWidth = 0.12f;
            lr.endWidth = 0.08f;
            lr.numCapVertices = 2;
            if (SharedArcMaterial != null) lr.sharedMaterial = SharedArcMaterial;

            var yellow = new Color(1f, 0.95f, 0.35f, 1f);
            lr.startColor = yellow;
            lr.endColor = new Color(1f, 0.85f, 0.25f, 0.9f);

            Vector2 perp = new Vector2(-(to - from).y, (to - from).x).normalized * (distance * 0.08f);

            lr.SetPosition(0, from);
            lr.SetPosition(1, Vector3.Lerp(from, to, 0.33f) + (Vector3)(perp * Random.Range(-1f, 1f)));
            lr.SetPosition(2, Vector3.Lerp(from, to, 0.66f) + (Vector3)(perp * Random.Range(-1f, 1f)));
            lr.SetPosition(3, to);

            var killer = arcGo.AddComponent<FxLifetime>();
            killer.Init(0.18f);

            SpreadPulse(mid, Mathf.Max(0.25f, distance * 0.5f), ElectricColor);
        }

        /// <summary>电球命中 / 释放的爆点</summary>
        public static void ElectricBurst(Vector2 position, float radius)
        {
            SpreadPulse(position, Mathf.Max(0.35f, radius), ElectricColor);
        }

        /// <summary>感电施加时的短促闪烁</summary>
        public static void ShockSpark(Vector2 position, float size)
        {
            BurstRing.Spawn(position, Mathf.Max(0.2f, size), ElectricColor, 0.15f);
        }
    }

    /// <summary>纯计时销毁（给 LineRenderer 这类没有 SpriteRenderer 的特效用）。</summary>
    public sealed class FxLifetime : MonoBehaviour
    {
        private float life;
        private float age;

        public void Init(float seconds) { life = Mathf.Max(0.02f, seconds); }

        private void Update()
        {
            age += Time.deltaTime;
            if (age >= life) Destroy(gameObject);
        }
    }
}
