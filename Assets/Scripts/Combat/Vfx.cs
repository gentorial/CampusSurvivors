using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 简易特效入口：所有元素/状态的一次性视觉反馈都集中在这里，底层统一走 FxKit / BurstRing 对象池。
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
        public static readonly Color ElectricColor = new Color(0.95f, 0.92f, 0.45f, 0.90f);

        /// <summary>圆形扩散：毒传播、冰爆、光环触发。</summary>
        public static void SpreadPulse(Vector2 position, float radius, Color color)
        {
            radius = Mathf.Max(0.3f, radius);

            // 外冷内暖双圈 + 火花，比单色圆环更有层次
            var hot = new Color(
                Mathf.Min(1f, color.r * 1.25f + 0.15f),
                Mathf.Min(1f, color.g * 1.25f + 0.15f),
                Mathf.Min(1f, color.b * 1.25f + 0.15f),
                1f);

            FxKit.Ring(position, radius, color, hot, 0.42f);
            FxKit.Sparks(position, 8, radius * 2.2f, hot, color, 0.14f, 0.34f);
        }

        /// <summary>冰系爆发。</summary>
        public static void FrostBurst(Vector2 position, float radius)
        {
            FxKit.SpriteFx("fx_frost_shell", position, radius * 2.2f, 0.6f, -30f);
            FxKit.SpriteFx("fx_frost_floor", position, radius * 1.8f, 0.9f);
            FxKit.Explosion(position, radius, FxKit.FrostA, FxKit.FrostB);
        }

        /// <summary>火焰爆炸。</summary>
        public static void FireBurst(Vector2 position, float radius)
        {
            FxKit.SpriteFx("fx_fire_body", position, radius * 2.2f, 0.55f, 40f);
            FxKit.SpriteFx("fx_fire_ground", position, radius * 1.8f, 0.9f);
            FxKit.Explosion(position, radius, FxKit.FireA, FxKit.FireB);
        }

        /// <summary>毒扩散。</summary>
        public static void PoisonBurst(Vector2 position, float radius)
            => FxKit.Explosion(position, radius, FxKit.PoisonA, FxKit.PoisonB);

        /// <summary>余烬被重新点燃（与火焰爆炸同视觉）。</summary>
        public static void EmberRelight(Vector2 position, float radius)
            => FireBurst(position, radius);

        /// <summary>沉默光环（周期性）。</summary>
        public static void SilenceRing(Vector2 position, float radius)
            => SpreadPulse(position, radius, SilenceColor);

        /// <summary>减速光环（周期性）。</summary>
        public static void SlowRing(Vector2 position, float radius)
            => SpreadPulse(position, radius, new Color(0.60f, 0.80f, 1f, 0.55f));

        /// <summary>冻结碎裂。</summary>
        public static void FreezeShatter(Vector2 position, float radius)
            => SpreadPulse(position, radius, new Color(0.80f, 0.95f, 1f, 0.95f));

        /// <summary>状态层数的小标记（中毒/余烬这类持续跳动的状态）。</summary>
        public static void StatusMark(Vector2 position, Color color, float size)
            => FxKit.Hit(position, color, Mathf.Max(0.5f, size * 2f));

        /// <summary>中毒状态：绿环 + 毒雾表现。</summary>
        public static void PoisonStatus(Vector2 position, float radius)
        {
            var green = new Color(0.45f, 0.95f, 0.45f, 0.9f);

            BurstRing.Spawn(position, Mathf.Max(0.45f, radius), green, 0.45f);
            FxKit.SpriteFx("fx_poison_mist", position, Mathf.Max(0.6f, radius * 1.6f), 0.6f, 25f);
        }

        /// <summary>连锁电弧：3 段带抖动的高亮池化折线 + 中点电波扩散。</summary>
        public static void ElectricChain(Vector2 from, Vector2 to)
        {
            Vector2 delta = to - from;
            float distance = delta.magnitude;

            if (distance < 0.01f) return;

            Vector2 perp = new Vector2(-delta.y, delta.x) * (0.08f);
            Vector2 p1 = Vector2.Lerp(from, to, 0.33f) + perp * Random.Range(-1f, 1f);
            Vector2 p2 = Vector2.Lerp(from, to, 0.66f) + perp * Random.Range(-1f, 1f);

            var startCol = new Color(1f, 0.95f, 0.35f, 1f);
            var endCol = new Color(1f, 0.85f, 0.25f, 0.9f);

            FxKit.PlaySegment(from, p1, 0.12f, startCol, endCol, 0.18f);
            FxKit.PlaySegment(p1, p2, 0.10f, startCol, endCol, 0.18f);
            FxKit.PlaySegment(p2, to, 0.08f, startCol, endCol, 0.18f);

            SpreadPulse((from + to) * 0.5f, Mathf.Max(0.25f, distance * 0.5f), ElectricColor);
        }

        /// <summary>电球命中 / 释放的爆点。</summary>
        public static void ElectricBurst(Vector2 position, float radius)
            => SpreadPulse(position, Mathf.Max(0.35f, radius), ElectricColor);

        /// <summary>感电施加时的短促闪烁。</summary>
        public static void ShockSpark(Vector2 position, float size)
            => BurstRing.Spawn(position, Mathf.Max(0.2f, size), ElectricColor, 0.15f);
    }
}
