using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 剧毒系统：中毒叠层 / 跳伤 / 死亡传播 / 状态伤害传播 / 减益。
    ///
    /// ════════════════════════════════════════════════════════════
    /// 【和冰 / 火的分工】
    ///  三者结构对称（命中 → 上状态 → 自己推进），互不依赖，
    ///  同一个敌人可以同时被冻住、烧起来、还中毒。
    ///
    /// 【毒和它们最大的不同：传播】
    ///  冰是「控住一个」，火是「一个烧起来爆炸波及周围」，
    ///  毒的核心玩法是**链式扩散**：
    ///    · 叠满 → 溢出传染（1-4）
    ///    · 死亡 → 剩余层数传播（2-1）
    ///    · 受到状态伤害 → 概率再传（4-1）+ 连锁（4-2）
    ///  所以这里到处是「找附近敌人」的调用，
    ///  必须限制连锁深度，否则一次命中能引发雪崩式递归。
    /// ════════════════════════════════════════════════════════════
    /// </summary>
    public static class PoisonSystem
    {
        private static readonly List<EnemyAI> poisoning = new List<EnemyAI>(64);

        private static readonly List<EnemyAI> scratch = new List<EnemyAI>(32);

        /// <summary>连锁传播的最大深度（防止一次命中引发无限递归）</summary>
        private const int MaxChainDepth = 3;

        // ════════════════════════════════════════════════════
        //  每帧推进
        // ════════════════════════════════════════════════════

        public static void Tick(float dt)
        {
            if (poisoning.Count == 0) return;

            float now = Time.time;

            for (int i = poisoning.Count - 1; i >= 0; i--)
            {
                var enemy = poisoning[i];

                if (enemy == null || !enemy.IsAlive)
                {
                    poisoning.RemoveAt(i);
                    continue;
                }

                TickTarget(enemy, now, dt);
            }
        }

        private static void TickTarget(EnemyAI enemy, float now, float dt)
        {
            var status = enemy.Status;
            var talents = TalentState.Current;

            if (!status.IsPoisoned)
            {
                Remove(enemy);
                return;
            }

            // 到期清空
            if (now >= status.PoisonExpireTime)
            {
                status.PoisonStacks = 0;
                Remove(enemy);
                return;
            }

            // 每跳伤害
            if (now >= status.NextPoisonTick)
            {
                status.NextPoisonTick = now + 1f;

                float dps = talents != null ? talents.PoisonDps : 0f;

                float amount = dps * status.PoisonStacks;

                if (amount > 0f)
                {
                    // 3-3：中毒目标受到的状态伤害加成
                    if (talents != null) amount *= 1f + talents.PoisonStatusDamageBonus;

                    float resist = enemy.Config != null ? enemy.Config.elementResist : 0f;

                    // 3-2：中毒目标元素抗性下降
                    if (talents != null) resist -= talents.PoisonResistDown;

                    float dealt = DamageCalculator.Elemental(amount, resist);

                    if (dealt > 0f) enemy.TakeElementalDamage(dealt, null, ElementType.Poison);

                    // 4-1：受到状态伤害时概率传播中毒
                    TrySpreadOnStatusDamage(enemy, talents);
                }
            }
        }

        // ════════════════════════════════════════════════════
        //  施加
        // ════════════════════════════════════════════════════

        /// <summary>命中时尝试中毒</summary>
        public static bool TryPoison(EnemyAI target, in DamageInfo info)
        {
            if (target == null || !target.IsAlive) return false;

            var talents = TalentState.Current;

            if (talents == null || !talents.HasPoisonCore) return false;

            var status = target.Status;

            float now = Time.time;

            if (now < status.NextPoisonAllowedTime) return false;

            float chance = talents.PoisonChance * Mathf.Max(0.1f, info.TriggerFactor);

            var caster = PlayerController.Instance;

            if (caster != null) chance *= 1f + caster.StatusTriggerBonus;

            if (Random.value > chance) return false;

            status.NextPoisonAllowedTime = now + talents.PoisonInternalCooldown;

            int stacks = 1;

            // 1-3：额外叠层率
            if (Random.value < talents.PoisonExtraStackChance) stacks++;

            return AddPoison(target, stacks, talents, now, 0);
        }

        /// <summary>
        /// 加中毒层数。
        /// depth 用于限制连锁传播深度（0 = 玩家直接施加）。
        /// </summary>
        public static bool AddPoison(
            EnemyAI target, int stacks, TalentState talents, float now, int depth)
        {
            if (target == null || !target.IsAlive || stacks <= 0) return false;

            if (talents == null) talents = TalentState.Current;

            if (talents == null || !talents.HasPoisonCore) return false;

            var status = target.Status;

            int max = talents.PoisonMaxStacks;

            int before = status.PoisonStacks;

            status.PoisonStacks = Mathf.Min(max, status.PoisonStacks + stacks);

            status.PoisonExpireTime = now + talents.PoisonDurationSeconds;

            if (status.NextPoisonTick <= 0f) status.NextPoisonTick = now + 1f;

            // 3-1：中毒目标降防（施加时刷新）
            if (talents.PoisonDefenseDown > 0f)
            {
                FrostSystem.ApplyArmorPierce(target, talents.PoisonDefenseDown, talents.PoisonDebuffDuration);
            }

            Register(target);

            // 1-4：叠满时溢出传播
            if (before < max && status.PoisonStacks >= max && talents.PoisonOverflowConsume > 0)
            {
                status.PoisonStacks = Mathf.Max(0, status.PoisonStacks - talents.PoisonOverflowConsume);

                SpreadToNearby(
                    target, 1, talents.PoisonOverflowRadius, talents.PoisonStatusSpreadStacks,
                    talents, now, depth + 1);

                // 内置 CD 用 NextPoisonAllowedTime 表示
                status.NextPoisonAllowedTime = now + 1f;
            }

            return true;
        }

        // ════════════════════════════════════════════════════
        //  传播
        // ════════════════════════════════════════════════════

        /// <summary>
        /// 向周围随机敌人传播中毒。
        /// chainTimes 是「连锁再触发」的次数（4-2）。
        /// </summary>
        private static void SpreadToNearby(
            EnemyAI source, int stacks, float radius, int chainTimes,
            TalentState talents, float now, int depth)
        {
            if (source == null || radius <= 0f || depth > MaxChainDepth) return;

            EnemyAI.CollectInRadius(source.Position, radius, scratch);

            if (scratch.Count == 0) return;

            // 随机挑一个（毒是"传染"，不是瞬间全场）
            EnemyAI victim = null;

            for (int attempt = 0; attempt < 8 && victim == null; attempt++)
            {
                var candidate = scratch[Random.Range(0, scratch.Count)];

                if (candidate != null && candidate.IsAlive && candidate != source) victim = candidate;
            }

            if (victim == null) return;

            // 减去源自身
            AddPoison(victim, stacks, talents, now, depth);

            // 2-3：传播时降低元素抗性
            if (talents.PoisonSpreadResistDown > 0f)
            {
                AddResistDebuff(victim, talents.PoisonSpreadResistDown, talents.PoisonDebuffDuration);
            }

            // 2-4：按层数的易伤
            if (talents.PoisonSpreadVulnPerStack > 0f)
            {
                float vuln = talents.PoisonSpreadVulnPerStack * victim.Status.PoisonStacks;

                AddVulnerabilityDebuff(victim, vuln, talents.PoisonDebuffDuration);
            }

            // 4-3：被传播中毒的目标获得额外减益
            if (talents.PoisonSpreadDebuffTier > 0)
            {
                // 档位 1：降防；2：再降抗；3：再加状态伤害
                FrostSystem.ApplyArmorPierce(victim, 1f, talents.PoisonDebuffDuration);

                if (talents.PoisonSpreadDebuffTier >= 2)
                {
                    AddResistDebuff(victim, 0.05f, talents.PoisonDebuffDuration);
                }

                if (talents.PoisonSpreadDebuffTier >= 3)
                {
                    AddStatusDamageDebuff(victim, 0.03f, talents.PoisonDebuffDuration);
                }
            }

            // 视觉：绿色扩散环
            Vfx.SpreadPulse(victim.Position, Mathf.Max(0.6f, radius * 0.5f), new Color(0.55f, 0.85f, 0.30f));
            Vfx.PoisonStatus(victim.Position, Mathf.Max(0.6f, radius * 0.5f));

            // 4-2：连锁传播
            for (int i = 0; i < chainTimes; i++)
            {
                if (depth + i + 1 > MaxChainDepth) break;

                float chainRadius = radius + talents.PoisonChainRadiusBonus;

                SpreadToNearby(victim, stacks, chainRadius, 0, talents, now, depth + i + 1);
            }
        }

        /// <summary>4-1：受到状态伤害时概率传播中毒</summary>
        public static void TrySpreadOnStatusDamage(EnemyAI source, TalentState talents)
        {
            if (source == null || !source.IsAlive || talents == null) return;

            float chance = talents.PoisonStatusSpreadChance;

            if (chance <= 0f) return;

            float now = Time.time;

            if (now < source.Status.NextPoisonSpreadTime) return;

            if (Random.value > chance) return;

            source.Status.NextPoisonSpreadTime = now + talents.PoisonStatusSpreadCooldown;

            float radius = 1.5f + talents.PoisonChainRadiusBonus;

            SpreadToNearby(source, talents.PoisonStatusSpreadStacks, radius,
                talents.PoisonChainCount, talents, now, 1);
        }

        /// <summary>2-1：中毒敌人死亡时传播剩余层数的一半</summary>
        public static void OnTargetDied(EnemyAI enemy)
        {
            if (enemy == null) return;

            var talents = TalentState.Current;

            Remove(enemy);

            if (talents == null || !talents.HasPoisonCore) return;

            var status = enemy.Status;

            if (status.PoisonStacks <= 0) return;

            float radius = talents.PoisonDeathSpreadRadiusFinal;

            if (radius <= 0f) return;

            int half = Mathf.FloorToInt(status.PoisonStacks * 0.5f);

            if (half <= 0) return;

            half += talents.PoisonDeathSpreadBonus;

            float now = Time.time;

            // 死亡传播：范围内所有敌人（这是"扩散"，不是随机一个）
            EnemyAI.CollectInRadius(enemy.Position, radius, scratch);

            var list = new List<EnemyAI>(scratch);

            for (int i = 0; i < list.Count; i++)
            {
                var v = list[i];

                if (v == null || !v.IsAlive || v == enemy) continue;

                AddPoison(v, half, talents, now, 1);

                if (talents.PoisonSpreadResistDown > 0f)
                {
                    AddResistDebuff(v, talents.PoisonSpreadResistDown, talents.PoisonDebuffDuration);
                }

                if (talents.PoisonSpreadVulnPerStack > 0f)
                {
                    AddVulnerabilityDebuff(v, talents.PoisonSpreadVulnPerStack * half, talents.PoisonDebuffDuration);
                }

                // 4-4：死亡时把减益再传播出去
                if (talents.PoisonDeathDebuffRadius > 0f)
                {
                    SpreadDebuffs(v, talents.PoisonDeathDebuffRadius, talents.PoisonDebuffDuration);
                }
            }

            Vfx.SpreadPulse(enemy.Position, radius, new Color(0.45f, 0.90f, 0.35f));
            Vfx.PoisonStatus(enemy.Position, radius);
        }

        /// <summary>4-4：把减益传播给周围</summary>
        private static void SpreadDebuffs(EnemyAI source, float radius, float duration)
        {
            EnemyAI.CollectInRadius(source.Position, radius, scratch);

            var list = new List<EnemyAI>(scratch);

            for (int i = 0; i < list.Count; i++)
            {
                var v = list[i];

                if (v == null || !v.IsAlive) continue;

                AddResistDebuff(v, 0.05f, duration);
                AddStatusDamageDebuff(v, 0.03f, duration);
            }
        }

        // ════════════════════════════════════════════════════
        //  减益挂载
        // ════════════════════════════════════════════════════

        private static void AddResistDebuff(EnemyAI target, float amount, float duration)
        {
            if (target == null || amount <= 0f) return;

            target.Status.ResistDown = Mathf.Max(target.Status.ResistDown, amount);

            target.Status.ResistDownUntil = Time.time + duration;
        }

        private static void AddVulnerabilityDebuff(EnemyAI target, float amount, float duration)
        {
            if (target == null || amount <= 0f) return;

            // 取最大值并刷新时间（表里明确「效果取最大，不叠加」）
            target.Status.PoisonVuln = Mathf.Max(target.Status.PoisonVuln, amount);

            target.Status.PoisonVulnUntil = Time.time + duration;
        }

        private static void AddStatusDamageDebuff(EnemyAI target, float amount, float duration)
        {
            if (target == null || amount <= 0f) return;

            target.Status.StatusDamageTakenUp = Mathf.Max(target.Status.StatusDamageTakenUp, amount);

            target.Status.StatusDamageTakenUpUntil = Time.time + duration;
        }

        /// <summary>目标身上的中毒易伤（已过期则 0）</summary>
        public static float VulnerabilityOf(EnemyAI target)
        {
            if (target == null) return 0f;

            return Time.time < target.Status.PoisonVulnUntil ? target.Status.PoisonVuln : 0f;
        }

        /// <summary>目标身上的元素抗性削减</summary>
        public static float ResistDownOf(EnemyAI target)
        {
            if (target == null) return 0f;

            return Time.time < target.Status.ResistDownUntil ? target.Status.ResistDown * 100f : 0f;
        }

        /// <summary>目标受到的状态伤害加成</summary>
        public static float StatusDamageTakenUpOf(EnemyAI target)
        {
            if (target == null) return 0f;

            return Time.time < target.Status.StatusDamageTakenUpUntil
                ? target.Status.StatusDamageTakenUp
                : 0f;
        }

        // ════════════════════════════════════════════════════
        //  列表维护
        // ════════════════════════════════════════════════════

        private static void Register(EnemyAI enemy)
        {
            if (enemy == null) return;

            if (!poisoning.Contains(enemy)) poisoning.Add(enemy);
        }

        private static void Remove(EnemyAI enemy)
        {
            if (enemy == null) return;

            poisoning.Remove(enemy);
        }

        public static void OnTargetGone(EnemyAI enemy) => Remove(enemy);

        public static void Clear()
        {
            poisoning.Clear();
            scratch.Clear();
        }

        public static int ActiveCount => poisoning.Count;
    }
}
