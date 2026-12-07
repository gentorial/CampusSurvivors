using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 简易特效入口：所有元素/状态的一次性视觉反馈都集中在这里，底层统一走 FxKit / BurstRing 对象池。
    /// </summary>
    public static class Vfx
    {
        public enum ThrottleChannel : byte
        {
            FireBurst = 0,
            FrostBurst = 1,
            PoisonBurst = 2,
            SpreadPulse = 3,
            PoisonStatus = 4,
            ShockSpark = 5,
            ElectricBurst = 6,
            Count = 7,
        }

        private struct RecentCell
        {
            public float Time;
            public int CellX;
            public int CellY;
            public byte Channel;
        }

        private const float CellSize = 1.5f;
        private const int RecentRingSize = 24;

        private static readonly float[] lastChannelTime = new float[(int)ThrottleChannel.Count];
        private static readonly RecentCell[] recentCells = new RecentCell[RecentRingSize];
        private static int recentCursor;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetThrottle()
        {
            for (int i = 0; i < lastChannelTime.Length; i++) lastChannelTime[i] = -999f;
            for (int i = 0; i < recentCells.Length; i++) recentCells[i] = new RecentCell { Time = -999f };
            recentCursor = 0;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void BindLifecycle()
        {
            RunLifecycle.RegisterReset(ResetThrottle);
        }

        /// <summary>
        /// 零分配时空节流：同通道全局最短间隔 + 同 1.5m 空间格合并，避免连锁反应同时叠几十个圈。
        /// </summary>
        public static bool TryClaimSlot(
            ThrottleChannel channel, Vector2 position, float now,
            float minIntervalFull, float minIntervalReduced)
        {
            VfxQuality q = FxKit.EffectiveQuality;
            if (q == VfxQuality.Minimal) return false;

            int ch = (int)channel;
            float minGap = q == VfxQuality.Reduced ? minIntervalReduced : minIntervalFull;
            if (now - lastChannelTime[ch] < minGap) return false;

            float cellWindow = q == VfxQuality.Reduced ? 0.26f : 0.14f;
            int cx = Mathf.FloorToInt(position.x / CellSize);
            int cy = Mathf.FloorToInt(position.y / CellSize);

            for (int i = 0; i < RecentRingSize; i++)
            {
                var entry = recentCells[i];
                if (entry.Channel != (byte)ch) continue;
                if (now - entry.Time > cellWindow) continue;
                if (Mathf.Abs(entry.CellX - cx) <= 0 && Mathf.Abs(entry.CellY - cy) <= 0) return false;
            }

            lastChannelTime[ch] = now;
            recentCells[recentCursor] = new RecentCell
            {
                Time = now,
                CellX = cx,
                CellY = cy,
                Channel = (byte)ch,
            };
            recentCursor = (recentCursor + 1) % RecentRingSize;
            return true;
        }

        // ── 各元素的占位颜色（改这里就能整体换色调）──
        public static readonly Color FrostColor = new Color(0.55f, 0.88f, 1f, 0.85f);
        public static readonly Color FireColor = new Color(1f, 0.55f, 0.15f, 0.90f);
        public static readonly Color PoisonColor = new Color(0.50f, 0.88f, 0.30f, 0.85f);
        public static readonly Color EmberColor = new Color(1f, 0.42f, 0.20f, 0.85f);
        public static readonly Color SilenceColor = new Color(0.72f, 0.55f, 1f, 0.75f);
        public static readonly Color ShockColor = new Color(0.85f, 0.85f, 0.95f, 0.80f);
        public static readonly Color ElectricColor = new Color(0.95f, 0.92f, 0.45f, 0.90f);

        /// <summary>圆形扩散：毒传播、冰爆、光环触发（落在地面层并做时空节流）。</summary>
        public static void SpreadPulse(Vector2 position, float radius, Color color)
        {
            if (!TryClaimSlot(ThrottleChannel.SpreadPulse, position, Time.time, 0.05f, 0.12f)) return;

            radius = Mathf.Max(0.3f, radius);

            var hot = new Color(
                Mathf.Min(1f, color.r * 1.25f + 0.15f),
                Mathf.Min(1f, color.g * 1.25f + 0.15f),
                Mathf.Min(1f, color.b * 1.25f + 0.15f),
                0.85f);

            FxKit.GroundRing(position, radius, color, hot, 0.34f);
            if (FxKit.EffectiveQuality == VfxQuality.Full)
            {
                FxKit.Sparks(position, 4, radius * 1.9f, hot, color, 0.12f, 0.26f);
            }
        }

        /// <summary>冰系爆发。</summary>
        public static void FrostBurst(Vector2 position, float radius)
        {
            if (!TryClaimSlot(ThrottleChannel.FrostBurst, position, Time.time, 0.045f, 0.10f)) return;

            VfxQuality q = FxKit.EffectiveQuality;
            if (q == VfxQuality.Full)
            {
                FxKit.SpriteFx("fx_frost_shell", position, radius * 2.0f, 0.38f, -30f, FxKit.GroundFxOrder + 2, 0.55f);
                FxKit.SpriteFx("fx_frost_floor", position, radius * 1.7f, 0.50f, 0f, FxKit.GroundFxOrder, 0.52f);
            }
            else
            {
                FxKit.SpriteFx("fx_frost_floor", position, radius * 1.6f, 0.35f, 0f, FxKit.GroundFxOrder, 0.32f);
            }

            FxKit.Explosion(position, radius, FxKit.FrostA, FxKit.FrostB, groundLayer: true);
        }

        /// <summary>火焰爆炸。</summary>
        public static void FireBurst(Vector2 position, float radius)
        {
            if (!TryClaimSlot(ThrottleChannel.FireBurst, position, Time.time, 0.045f, 0.10f)) return;

            VfxQuality q = FxKit.EffectiveQuality;
            if (q == VfxQuality.Full)
            {
                FxKit.SpriteFx("fx_fire_body", position, radius * 2.0f, 0.36f, 40f, FxKit.GroundFxOrder + 2, 0.55f);
                FxKit.SpriteFx("fx_fire_ground", position, radius * 1.7f, 0.50f, 0f, FxKit.GroundFxOrder, 0.52f);
            }
            else
            {
                FxKit.SpriteFx("fx_fire_ground", position, radius * 1.6f, 0.35f, 0f, FxKit.GroundFxOrder, 0.32f);
            }

            FxKit.Explosion(position, radius, FxKit.FireA, FxKit.FireB, groundLayer: true);
        }

        /// <summary>毒扩散。</summary>
        public static void PoisonBurst(Vector2 position, float radius)
        {
            if (!TryClaimSlot(ThrottleChannel.PoisonBurst, position, Time.time, 0.05f, 0.11f)) return;
            FxKit.Explosion(position, radius, FxKit.PoisonA, FxKit.PoisonB, groundLayer: true);
        }

        /// <summary>余烬被重新点燃（与火焰爆炸同视觉）。</summary>
        public static void EmberRelight(Vector2 position, float radius)
            => FireBurst(position, radius);

        /// <summary>沉默光环（周期性）。</summary>
        public static void SilenceRing(Vector2 position, float radius)
            => SpreadPulse(position, radius, SilenceColor);

        /// <summary>减速光环（周期性）。</summary>
        public static void SlowRing(Vector2 position, float radius)
            => SpreadPulse(position, radius, new Color(0.60f, 0.80f, 1f, 0.45f));

        /// <summary>冻结碎裂。</summary>
        public static void FreezeShatter(Vector2 position, float radius)
            => SpreadPulse(position, radius, new Color(0.80f, 0.95f, 1f, 0.72f));

        /// <summary>状态层数的小标记（中毒/余烬这类持续跳动的状态）。</summary>
        public static void StatusMark(Vector2 position, Color color, float size)
            => FxKit.Hit(position, color, Mathf.Max(0.45f, size * 1.5f));

        /// <summary>中毒状态：低透明地面绿环 + 毒雾（精简模式省去毒雾，极简模式屏蔽）。</summary>
        public static void PoisonStatus(Vector2 position, float radius)
        {
            if (!TryClaimSlot(ThrottleChannel.PoisonStatus, position, Time.time, 0.055f, 0.13f)) return;

            var green = new Color(0.45f, 0.95f, 0.45f, 0.52f);
            BurstRing.Spawn(position, Mathf.Max(0.45f, radius), green, 0.32f);

            if (FxKit.EffectiveQuality == VfxQuality.Full)
            {
                FxKit.SpriteFx("fx_poison_mist", position, Mathf.Max(0.6f, radius * 1.45f), 0.38f, 25f, FxKit.GroundFxOrder, 0.42f);
            }
        }

        /// <summary>连锁电弧：仅绘制干净折线电弧（移除原先每跳额外炸出的大黄圈，大幅减少糊屏）。</summary>
        public static void ElectricChain(Vector2 from, Vector2 to)
        {
            Vector2 delta = to - from;
            float distance = delta.magnitude;

            if (distance < 0.01f) return;

            VfxQuality q = FxKit.EffectiveQuality;
            var startCol = new Color(1f, 0.95f, 0.35f, q == VfxQuality.Minimal ? 0.65f : 0.85f);
            var endCol = new Color(1f, 0.85f, 0.25f, 0.65f);

            if (q == VfxQuality.Minimal || SpriteTweenFx.LoadRatio >= 0.72f)
            {
                FxKit.PlaySegment(from, to, 0.08f, startCol, endCol, 0.12f, sortingOrder: FxKit.GroundRingOrder + 6, additive: true, critical: q == VfxQuality.Minimal);
                return;
            }

            Vector2 perp = new Vector2(-delta.y, delta.x) * 0.08f;
            Vector2 p1 = Vector2.Lerp(from, to, 0.33f) + perp * Random.Range(-1f, 1f);
            Vector2 p2 = Vector2.Lerp(from, to, 0.66f) + perp * Random.Range(-1f, 1f);

            FxKit.PlaySegment(from, p1, 0.10f, startCol, endCol, 0.15f);
            FxKit.PlaySegment(p1, p2, 0.09f, startCol, endCol, 0.15f);
            FxKit.PlaySegment(p2, to, 0.07f, startCol, endCol, 0.15f);
        }

        /// <summary>电球命中 / 释放的爆点。</summary>
        public static void ElectricBurst(Vector2 position, float radius)
        {
            if (!TryClaimSlot(ThrottleChannel.ElectricBurst, position, Time.time, 0.05f, 0.12f)) return;
            FxKit.GroundRing(position, Mathf.Max(0.35f, radius), ElectricColor, Color.white, 0.28f);
        }

        /// <summary>感电施加时的短促闪烁。</summary>
        public static void ShockSpark(Vector2 position, float size)
        {
            if (!TryClaimSlot(ThrottleChannel.ShockSpark, position, Time.time, 0.045f, 0.11f)) return;
            BurstRing.Spawn(position, Mathf.Max(0.2f, size), new Color(ElectricColor.r, ElectricColor.g, ElectricColor.b, 0.55f), 0.14f);
        }
    }
}
