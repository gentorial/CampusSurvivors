using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 雷电系统：感电叠层 / 连锁跳跃 / 电球充能与弹射。
    ///
    /// ════════════════════════════════════════════════════════════
    /// 【电和冰/火/毒最根本的区别：它没有持续伤害】
    ///  根节点的「状态伤害」是 0 —— 感电本身不跳伤。
    ///  全部输出压在两条机制上：
    ///    · 连锁：雷伤命中感电目标时，向附近**感电**目标跳过去
    ///    · 电球：击杀带感电的敌人攒充能，满了自动打一发弹射球
    ///  所以感电更像「标记」而不是 DOT：它标记谁可以被连锁、谁值得去打。
    ///
    /// 【连锁的两个硬约束】
    ///  1. 只跳「感电目标」—— 周围没有别的感电敌人时立刻停下，
    ///     所以想打高伤害必须先铺感电。
    ///  2. 一次连锁事件最多跳 N 次，**跳出去的那次不再触发新连锁**。
    ///     否则每跳都能再触发，4 层以上会指数爆炸，一秒清屏。
    ///
    /// 【电球为什么要单独做充能】
    ///  直接按 CD 自动开火会变成"白送的额外武器"；
    ///  做成击杀积攒 → 满格释放，玩家的行为（先铺感电再补刀）
    ///  才真正决定收益，这才是这条机制的乐趣所在。
    /// ════════════════════════════════════════════════════════════
    /// </summary>
    public static class ElectricSystem
    {
        /// <summary>连锁递归深度保险（正常由 jumps 限制，这里是兜底）</summary>
        private const int MaxChainDepth = 8;

        private static readonly List<EnemyAI> shocked = new List<EnemyAI>(64);

        private static readonly List<EnemyAI> scratch = new List<EnemyAI>(64);

        // ════════════════════════════════════════════════════
        //  每帧：只处理感电到期（没有 DOT，所以很轻）
        // ════════════════════════════════════════════════════

        public static void Tick(float dt)
        {
            if (shocked.Count == 0) return;

            float now = Time.time;

            for (int i = shocked.Count - 1; i >= 0; i--)
            {
                var enemy = shocked[i];

                if (enemy == null || !enemy.IsAlive)
                {
                    shocked.RemoveAt(i);
                    continue;
                }

                if (enemy.Status.ShockStacks <= 0 || now >= enemy.Status.ShockExpireTime)
                {
                    enemy.Status.ShockStacks = 0;

                    shocked.RemoveAt(i);
                }
            }
        }

        // ════════════════════════════════════════════════════
        //  感电
        // ════════════════════════════════════════════════════

        /// <summary>命中时尝试施加感电</summary>
        public static bool TryShock(EnemyAI target, in DamageInfo info)
        {
            if (target == null || !target.IsAlive) return false;

            var talents = TalentState.Current;

            if (talents == null || !talents.HasElectricCore) return false;

            var status = target.Status;

            float now = Time.time;

            if (now < status.NextShockAllowedTime) return false;

            float chance = talents.ShockChance * Mathf.Max(0.1f, info.TriggerFactor);

            var caster = PlayerController.Instance;

            if (caster != null) chance *= 1f + caster.StatusTriggerBonus;

            if (Random.value > chance) return false;

            status.NextShockAllowedTime = now + (talents.ElectricTreePublic != null
                ? talents.ElectricTreePublic.shockInternalCooldown
                : 0.3f);

            int stacks = 1;

            if (Random.value < talents.ShockExtraStackChance) stacks++;

            return AddShock(target, stacks, talents, now);
        }

        /// <summary>
        /// 加感电层数。感电是「叠层刷新持续」，不像燃烧/毒每层独立计时 ——
        /// 表里写的是「感电 3s，叠层刷新」。
        /// </summary>
        public static bool AddShock(EnemyAI target, int stacks, TalentState talents, float now)
        {
            if (target == null || !target.IsAlive || stacks <= 0) return false;

            if (talents == null) talents = TalentState.Current;

            if (talents == null || !talents.HasElectricCore) return false;

            var status = target.Status;

            status.ShockStacks = Mathf.Min(talents.ShockMaxStacks, status.ShockStacks + stacks);

            status.ShockExpireTime = now + talents.ShockDurationSeconds;

            if (!shocked.Contains(target)) shocked.Add(target);

            return true;
        }

        // ════════════════════════════════════════════════════
        //  连锁
        // ════════════════════════════════════════════════════

        /// <summary>
        /// 雷元素附加命中感电目标时的连锁。
        /// </summary>
        /// <param name="target">被命中的目标</param>
        /// <param name="lightningDamage">本次雷元素附加造成的最终伤害</param>
        public static void OnLightningHit(EnemyAI target, float lightningDamage)
        {
            if (target == null || !target.IsAlive) return;

            var talents = TalentState.Current;

            if (talents == null || !talents.HasElectricCore) return;

            if (lightningDamage <= 0f) return;

            var status = target.Status;

            // 只对感电目标生效
            if (!status.IsShocked) return;

            float now = Time.time;

            if (now < status.NextChainTime) return;

            status.NextChainTime = now + talents.ChainCooldown;

            int jumps = talents.ChainJumps(status.ShockStacks);

            Chain(target, lightningDamage, jumps, talents, now, 0);
        }

        private static void Chain(
            EnemyAI from, float sourceDamage, int jumpsLeft, TalentState talents, float now, int depth)
        {
            if (from == null || jumpsLeft <= 0 || depth >= MaxChainDepth) return;

            var visited = new HashSet<EnemyAI> { from };
            ChainStep(from.Position, sourceDamage, jumpsLeft, talents, now, depth, visited);
        }

        private static void ChainStep(
            Vector2 fromPos, float sourceDamage, int jumpsLeft, TalentState talents,
            float now, int depth, HashSet<EnemyAI> visited)
        {
            if (jumpsLeft <= 0 || depth >= MaxChainDepth) return;

            float radius = talents.ChainRadius;

            EnemyAI.CollectInRadius(fromPos, radius, scratch);

            if (scratch.Count == 0) return;

            // 只跳未访问过的「感电目标」，避免在两人间乒乓
            EnemyAI next = null;

            float bestSqr = float.MaxValue;

            for (int i = 0; i < scratch.Count; i++)
            {
                var e = scratch[i];

                if (e == null || !e.IsAlive || visited.Contains(e)) continue;

                if (!e.Status.IsShocked) continue;

                float sqr = (e.Position - fromPos).sqrMagnitude;

                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    next = e;
                }
            }

            if (next == null) return;

            visited.Add(next);
            Vector2 nextPos = next.Position;

            // 伤害：首次取「本次雷伤 × 连锁比例」，之后每跳递减
            float ratio = talents.ChainDamageRatio;

            float falloff = talents.ChainFalloff;

            // 第 k 跳的伤害 = 基础 × (1-falloff)^(深度)
            float damage = sourceDamage * ratio * Mathf.Pow(1f - falloff, depth);

            // 2-4：对感电目标的连锁伤害加成
            damage *= 1f + talents.ChainDamageVsShockedBonus;

            if (damage > 0f)
            {
                float extraResistDown = next.Status.ActiveElectricAmp(now) * 100f;
                next.TakeElementalDamage(damage, null, ElementType.Electric, extraResistDown);

                // 3-3：连锁命中感电目标时概率获得充能
                TryChargeOnChain(next, talents, now);
            }

            // 视觉：一条电弧
            Vfx.ElectricChain(fromPos, nextPos);

            // 即使 next 在本跳死亡，仍从其位置继续传导剩余跳数
            ChainStep(nextPos, sourceDamage, jumpsLeft - 1, talents, now, depth + 1, visited);
        }

        // ════════════════════════════════════════════════════
        //  电球
        // ════════════════════════════════════════════════════

        /// <summary>击杀带感电的敌人 → 获得充能</summary>
        public static void OnShockedEnemyKilled(EnemyAI enemy)
        {
            if (enemy == null) return;

            var talents = TalentState.Current;

            var player = PlayerController.Instance;

            if (talents == null || player == null) return;

            shocked.Remove(enemy);

            if (!talents.HasElectricCore) return;

            var status = enemy.Status;

            if (status.ShockStacks <= 0) return;

            float now = Time.time;

            int charge = 1;

            // 3-1：概率额外 +1
            if (talents.OrbChargeOnKillChance > 0f && Random.value < talents.OrbChargeOnKillChance)
            {
                charge++;
            }

            // 3-2：每层剩余感电有概率转化为 1 点
            if (talents.OrbChargeFromDeathChance > 0f)
            {
                for (int i = 0; i < status.ShockStacks; i++)
                {
                    if (Random.value < talents.OrbChargeFromDeathChance) charge++;
                }
            }

            player.AddOrbCharge(charge, talents);
        }

        /// <summary>3-3：连锁命中感电目标时概率获得充能</summary>
        private static void TryChargeOnChain(EnemyAI target, TalentState talents, float now)
        {
            float chance = talents.OrbChargeOnChainChance;

            if (chance <= 0f) return;

            if (now < target.Status.NextChargeOnChainTime) return;

            if (Random.value > chance) return;

            target.Status.NextChargeOnChainTime = now + talents.OrbChargeOnChainCooldown;

            var player = PlayerController.Instance;

            if (player != null) player.AddOrbCharge(1, talents);
        }

        /// <summary>
        /// 发射电球：从玩家位置弹向最近的敌人，逐跳递减，最多弹 N 次。
        ///
        /// 【为什么不是真的飞一颗球】
        ///  弹射是「选定目标 → 结算 → 换下一个」的离散过程，
        ///  做成飞行物还要处理"目标死了/跑了"等一堆情况。
        ///  先用「瞬间结算 + 每一跳画一圈电弧」的占位实现，
        ///  后期换成真弹道时只要改这一段，规则不用动。
        /// </summary>
        public static void FireOrb(int shots, TalentState talents)
        {
            var player = PlayerController.Instance;

            if (player == null || talents == null) return;

            // 电球伤害基准：按当前攻击力折算（用户确认的方案）
            float lightningPortion = player.AttackPower * talents.ElectricConvertRatio;

            float baseDamage = lightningPortion * talents.OrbDamageRatio;

            if (baseDamage <= 0f) return;

            for (int s = 0; s < Mathf.Max(1, shots); s++)
            {
                var start = FindNearestEnemy(player.Position, 999f, null);

                if (start == null) return;

                BounceOrb(start, baseDamage, talents);
            }
        }

        private static void BounceOrb(EnemyAI target, float damage, TalentState talents)
        {
            if (target == null || !target.IsAlive) return;

            var player = PlayerController.Instance;

            float now = Time.time;

            // 视觉：从玩家到目标的电弧 + 命中爆点
            if (player != null) Vfx.ElectricChain(player.Position, target.Position);

            Vfx.ElectricBurst(target.Position, Mathf.Max(0.4f, target.Radius * 2f));

            EnemyAI current = target;

            float currentDamage = damage;

            int bounces = talents.OrbBounces;

            float falloff = talents.OrbBounceFalloff;

            var visited = new HashSet<EnemyAI>();

            for (int i = 0; i < bounces && current != null; i++)
            {
                if (!current.IsAlive) break;

                visited.Add(current);
                Vector2 curPos = current.Position;
                bool shocked = current.Status.IsShocked;

                float dmg = currentDamage;

                // 4-4：电球对感电目标伤害加成
                if (shocked) dmg *= 1f + talents.OrbDamageVsShocked;

                if (dmg > 0f)
                {
                    float extraResistDown = current.Status.ActiveElectricAmp(now) * 100f;
                    current.TakeElementalDamage(dmg, null, ElementType.Electric, extraResistDown);

                    // 4-4 满级：电球击中目标时使其受到电伤提升
                    if (current.IsAlive && talents.IsEffectMaxed(TalentEffect.OrbDamageVsShocked))
                    {
                        current.Status.ElectricAmp.ApplyMax(0.15f, 3f, now);
                    }
                }

                // 打断（普通/精英，Boss 免疫）
                ApplyInterrupt(current, talents, now);

                // 4-4 满级：击杀感电目标返还 1 点充能
                if (!current.IsAlive && shocked && talents.OrbRefundOnShockedKill && player != null)
                {
                    player.AddOrbCharge(1, talents);
                }

                // 找下一个未弹射过的目标
                EnemyAI next = FindNearestEnemy(curPos, 4f, current, visited);

                if (next == null) break;

                Vfx.ElectricChain(curPos, next.Position);

                current = next;

                currentDamage *= 1f - falloff;
            }
        }

        private static void ApplyInterrupt(EnemyAI target, TalentState talents, float now)
        {
            if (target == null || !target.IsAlive) return;

            // 表里明确：Boss 不打断
            if (target.Config != null && target.Config.rank == EnemyRank.Boss) return;

            float duration = talents.OrbInterrupt;

            if (duration <= 0f) return;

            if (now < target.Status.NextOrbInterruptTime) return;

            target.Status.NextOrbInterruptTime = now + talents.OrbInterruptCooldown;

            target.ApplyInterrupt(duration);
        }

        private static EnemyAI FindNearestEnemy(
            Vector2 from, float maxRange, EnemyAI exclude, HashSet<EnemyAI> visited = null)
        {
            var list = EnemyAI.Active;

            EnemyAI best = null;

            float bestSqr = maxRange * maxRange;

            for (int i = 0; i < list.Count; i++)
            {
                var e = list[i];

                if (e == null || !e.IsAlive || e == exclude) continue;
                if (visited != null && visited.Contains(e)) continue;

                float sqr = (e.Position - from).sqrMagnitude;

                if (sqr >= bestSqr) continue;

                bestSqr = sqr;
                best = e;
            }

            return best;
        }

        // ════════════════════════════════════════════════════
        //  维护
        // ════════════════════════════════════════════════════

        public static void OnTargetGone(EnemyAI enemy)
        {
            if (enemy == null) return;

            shocked.Remove(enemy);
        }

        public static void Clear()
        {
            shocked.Clear();
            scratch.Clear();
        }

        public static int ActiveCount => shocked.Count;
    }
}
