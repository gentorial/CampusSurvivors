using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 燃烧状态：每层独立计时、独立跳伤。
    ///
    /// ════════════════════════════════════════════════════════════
    /// 【为什么每层要独立，而不是「层数 × 一个 DOT」】
    ///  设计文档第 1 节明确写：
    ///    「燃烧叠层独立跳伤：每层独立计算伤害和持续时间，3层 = 3个独立DOT」
    ///
    ///  两种模型差别很大：
    ///    · 合并模型：3 层就是 1 个跳 3 倍伤害的 DOT，
    ///      刷新时只延长总时长 —— 手感上"叠层"没有存在感。
    ///    · 独立模型：每层有自己的开始时间和剩余时间，
    ///      第 1 层快烧完了、第 3 层刚点上，跳伤节奏是交错的。
    ///      这才是"火在烧"的感觉，也让「延长持续」这类天赋有明确收益。
    ///
    ///  代价是每层要存一份数据，所以用固定大小的小数组，
    ///  不分配、不 GC —— 同屏上百个敌人时这点很重要。
    /// ════════════════════════════════════════════════════════════
    /// </summary>
    public sealed class BurnStack
    {
        /// <summary>一层燃烧的运行时数据</summary>
        public struct Layer
        {
            /// <summary>这一层剩余时间</summary>
            public float Remaining;

            /// <summary>下一次跳伤的时间</summary>
            public float NextTick;

            /// <summary>这一层的每秒伤害（已含各种加成，添加时固化）</summary>
            public float DamagePerSecond;
        }

        /// <summary>引擎允许的最大层数上限（数组容量，不是实际层数）</summary>
        public const int Capacity = 16;

        private readonly Layer[] layers = new Layer[Capacity];

        private int count;

        /// <summary>当前层数</summary>
        public int Count => count;

        public bool IsBurning => count > 0;

        public void Reset()
        {
            count = 0;
        }

        /// <summary>
        /// 添加一层燃烧。
        /// 超出上限时刷新最旧的一层，而不是丢弃 ——
        /// 丢弃会让"叠满后继续叠"变成完全没有收益。
        /// </summary>
        public bool Add(float duration, float damagePerSecond, float now, int maxStacks)
        {
            if (duration <= 0f) return false;

            int cap = Mathf.Clamp(maxStacks, 1, Capacity);

            if (count < cap)
            {
                layers[count] = new Layer
                {
                    Remaining = duration,
                    NextTick = now + 1f,     // 第一跳在 1 秒后，和"每秒伤害"一致
                    DamagePerSecond = damagePerSecond,
                };

                count++;

                return true;
            }

            // 叠满：刷新剩余时间最短的那一层（最接近熄灭的）
            int oldest = 0;

            for (int i = 1; i < count; i++)
            {
                if (layers[i].Remaining < layers[oldest].Remaining) oldest = i;
            }

            layers[oldest].Remaining = duration;
            layers[oldest].NextTick = now + 1f;
            layers[oldest].DamagePerSecond = damagePerSecond;

            return false;   // 返回 false 表示"没有新增层数"，调用方可据此决定是否触发叠满效果
        }

        /// <summary>
        /// 推进一层的时间：返回这一帧应该结算的总伤害，
        /// 同时统计熄灭的层数（用于触发余烬）。
        /// </summary>
        /// <param name="now">当前时间</param>
        /// <param name="dt">帧间隔</param>
        /// <param name="expired">熄灭的层数</param>
        public float Tick(float now, float dt, out int expired)
        {
            expired = 0;

            if (count == 0) return 0f;

            float total = 0f;

            for (int i = 0; i < count; i++)
            {
                ref Layer layer = ref layers[i];

                layer.Remaining -= dt;

                // 每层独立跳：可能一帧跳好几下（长时间卡顿时）
                while (now >= layer.NextTick && layer.Remaining > -1f)
                {
                    total += layer.DamagePerSecond;

                    layer.NextTick += 1f;
                }

                if (layer.Remaining <= 0f) expired++;
            }

            // 压掉已熄灭的层：用「后面的层覆盖前面」保持紧凑
            if (expired > 0)
            {
                int write = 0;

                for (int read = 0; read < count; read++)
                {
                    if (layers[read].Remaining > 0f)
                    {
                        if (write != read) layers[write] = layers[read];

                        write++;
                    }
                }

                // 清掉尾巴，避免残留数据被下次 Add 当成有效层
                for (int i = write; i < count; i++)
                {
                    layers[i] = default;
                }

                count = write;
            }

            return total;
        }

        /// <summary>复制到外部列表（给范围引爆用），按 minStacks 过滤</summary>
        public void CollectLayers(List<Layer> into)
        {
            if (into == null) return;

            into.Clear();

            for (int i = 0; i < count; i++) into.Add(layers[i]);
        }

        /// <summary>读取第 i 层（调试 / 引爆结算用）</summary>
        public Layer GetLayer(int index)
        {
            return index >= 0 && index < count ? layers[index] : default;
        }

        /// <summary>
        /// 引爆：消耗指定层数，返回这些层的剩余伤害之和。
        ///
        /// 文档 2-4「爆炸时结算消耗的燃烧伤害」——
        /// 意思是把被消耗掉的那几层"本该慢慢烧完的伤害"一次性打出来。
        /// 不这么做的话，爆炸反而会**减少**总伤害，
        /// 玩家会觉得爆炸是个亏本选择。
        /// </summary>
        public float ConsumeLayers(int consume, out int consumed)
        {
            consumed = 0;

            if (count == 0 || consume <= 0) return 0f;

            consumed = Mathf.Min(consume, count);

            float total = 0f;

            for (int i = 0; i < consumed; i++)
            {
                ref Layer layer = ref layers[i];
                total += layer.DamagePerSecond * Mathf.Max(0f, layer.Remaining);
            }

            // 去掉前 consumed 层
            int write = 0;

            for (int read = consumed; read < count; read++)
            {
                layers[write] = layers[read];
                write++;
            }

            for (int i = write; i < count; i++) layers[i] = default;

            count = write;

            return total;
        }

        /// <summary>
        /// 重新点燃：把余烬转成燃烧层。
        /// 文档第 5 节「火焰伤害可重新点燃余烬」。
        /// </summary>
        public void IgniteFromEmbers(int stacks, float duration, float damagePerSecond, float now, int maxStacks)
        {
            for (int i = 0; i < stacks; i++)
            {
                Add(duration, damagePerSecond, now, maxStacks);
            }
        }
    }
}
