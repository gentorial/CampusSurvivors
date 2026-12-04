using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 冰霜核心的状态引擎：寒冷 → 冻结 → 沉默，以及冻结结束时的连锁效果。
    ///
    /// ════════════════════════════════════════════════════════════
    /// 【流程（设计文档根节点）】
    ///
    ///   武器命中
    ///     → 掷「寒冷触发率」（根节点 20%，分支 1-1 可加）
    ///     → 通过则 +1 层寒冷（内置 CD 0.3s，分支 1-1 满级 -0.05s）
    ///     → 寒冷让敌人减速 20%，持续 2 秒（分支 1-3 可加）
    ///     → 叠满 4 层 → 冻结 1.2 秒（分支 1-2 可让冻结附加沉默）
    ///     → 冻结结束时 → 分支 1-4 扩散寒冷 / 分支 2-4 冰爆
    ///
    /// 【为什么冻结时长要乘两次缩放】
    ///  一次是敌人自己的「控制抗性」，一次是全局上限（2.5 秒）。
    ///  设计文档明确要求避免无限控，所以上限放在最后兜底。
    /// ════════════════════════════════════════════════════════════
    /// </summary>
    public static class FrostSystem
    {
        private static readonly List<EnemyAI> buffer = new List<EnemyAI>(64);

        private static TalentState Talents => TalentState.Current;

        /// <summary>武器命中时调用：决定这次命中要不要附加寒冷</summary>
        public static void OnWeaponHit(EnemyAI target, in DamageInfo info)
        {
            if (target == null || !target.IsAlive) return;

            var talents = Talents;

            if (talents == null || !talents.HasFrostCore) return;

            // 持续伤害不触发寒冷，否则毒潭会变成永冻机
            if (info.IsDot) return;

            // 触发系数：武器表里的「触发系数」放大/缩小寒冷概率
            float factor = Mathf.Max(0f, info.TriggerFactor);

            // 道具「状态触发 +N%」：大纲 4.6 写明它参与实际触发率
            var player = PlayerController.Instance;

            if (player != null) factor *= 1f + player.StatusTriggerBonus;

            if (Random.value > talents.ColdChance * factor) return;

            int stacks = 1;

            if (talents.FrostExtraStackChance > 0f && Random.value < talents.FrostExtraStackChance)
            {
                stacks += 1;
            }

            AddCold(target, stacks, true);
        }

        /// <summary>
        /// 施加寒冷。
        /// </summary>
        /// <param name="canFreeze">是否允许叠满触发冻结（分支 1-4 满级时扩散的寒冷也可以）</param>
        public static void AddCold(EnemyAI target, int stacks, bool canFreeze)
        {
            if (target == null || !target.IsAlive || stacks <= 0) return;

            var talents = Talents;

            if (talents == null || !talents.HasFrostCore) return;

            var status = target.Status;
            float now = Time.time;

            // 已冻结的敌人不再叠寒冷（避免刚解冻就被立刻再冻）
            if (status.IsFrozen(now)) return;

            if (now < status.NextColdAllowedTime) return;

            status.NextColdAllowedTime = now + talents.ColdInternalCooldown;

            status.ColdStacks = Mathf.Min(talents.ColdMaxStacks, status.ColdStacks + stacks);

            // 每次叠层都刷新持续时间
            status.ColdExpireTime = now + talents.ColdDuration;

            if (canFreeze && status.ColdStacks >= talents.ColdMaxStacks) Freeze(target);
        }

        /// <summary>冻结目标</summary>
        public static void Freeze(EnemyAI target)
        {
            if (target == null || !target.IsAlive) return;

            var talents = Talents;

            if (talents == null || !talents.HasFrostCore) return;

            var status = target.Status;
            float now = Time.time;

            if (status.IsFrozen(now)) return;

            // 冻结时长 = 基础 × 敌人的控制抗性缩放，再受全局上限兜底
            float duration = talents.FreezeDuration * target.Config.ControlDurationScale;
            float cap = talents.Tree != null ? talents.Tree.freezeDurationCap : 2.5f;

            duration = Mathf.Clamp(duration, 0f, cap);

            if (duration <= 0.01f) return;

            status.FreezeStartTime = now;
            status.FreezeUntil = now + duration;
            status.FreezeEndHandled = false;

            // 冻结期间寒冷层数保留（碎冰流按层数增伤，冻结视为四层）
            status.ColdStacks = talents.ColdMaxStacks;
            status.ColdExpireTime = status.FreezeUntil;

            // 分支 1-2：冻结时附加沉默
            float silence = talents.SilenceOnFreeze;

            if (silence > 0f) ApplySilence(target, silence);

            // 分支 3-4：冻结时在敌人脚下留冰霜地面
            if (talents.FreezeGroundScale > 0f)
            {
                SpawnFrostGroundAt(target.Position, target.Config.SafeSize * talents.FreezeGroundScale,
                    talents.FreezeGroundLinger, talents.ColdSlow);
            }

            target.OnFrozen();
        }

        /// <summary>
        /// 沉默。被沉默的敌人无法释放新技能（已释放的不打断）。
        /// Boss 的沉默时间减半，并且还要再乘一次状态抗性。
        /// </summary>
        public static void ApplySilence(EnemyAI target, float seconds)
        {
            if (target == null || !target.IsAlive || seconds <= 0f) return;

            var talents = Talents;

            float cap = talents != null && talents.Tree != null ? talents.Tree.silenceDurationCap : 2f;

            // 状态抗性削减
            float duration = seconds * target.Config.StatusDurationScale;

            // Boss 额外减半（设计文档第 7 节）
            if (target.Config.rank == EnemyRank.Boss && talents != null && talents.Tree != null)
            {
                duration *= talents.Tree.bossSilenceScale;
            }

            duration = Mathf.Clamp(duration, 0f, cap);

            if (duration <= 0.01f) return;

            float until = Time.time + duration;

            if (until > target.Status.SilenceUntil) target.Status.SilenceUntil = until;
        }

        /// <summary>施加额外减速（冰霜地面等），与寒冷减速叠加</summary>
        public static void ApplySlow(EnemyAI target, float slow, float duration)
        {
            if (target == null || !target.IsAlive || slow <= 0f || duration <= 0f) return;

            target.Status.ExtraSlow.ApplySlow(slow, duration, Time.time);
        }

        /// <summary>破甲：临时削防</summary>
        public static void ApplyArmorPierce(EnemyAI target, float value, float duration)
        {
            if (target == null || !target.IsAlive || value <= 0f) return;

            target.Status.ArmorPierce.ApplyMax(value, Mathf.Max(0.2f, duration), Time.time);
        }

        /// <summary>
        /// 冻结结束结算。由 EnemyAI 在 Update 里检测到解冻时调用一次。
        ///
        /// 三件事：
        ///   1. 分支 1-4：对周围扩散寒冷
        ///   2. 分支 2-4：冰爆
        ///   3. 清空寒冷层数
        /// </summary>
        /// <summary>
        /// 冰 1-4：冻结敌人死亡时，向周围施加寒冷。
        /// 表：1 级半径 2.0 / 2 层；满级再 +20% 范围。
        /// </summary>
        public static void SpreadOnDeath(EnemyAI target, float radius, int stacks)
        {
            if (target == null || radius <= 0f || stacks <= 0) return;

            var buffer = new System.Collections.Generic.List<EnemyAI>(32);

            EnemyAI.CollectInRadius(target.Position, radius, buffer);

            for (int i = 0; i < buffer.Count; i++)
            {
                var e = buffer[i];

                if (e == null || !e.IsAlive || e == target) continue;

                AddCold(e, stacks, true);
            }

            Vfx.FrostBurst(target.Position, radius);
        }

        public static void OnFreezeEnd(EnemyAI target)
        {
            if (target == null) return;

            var talents = Talents;

            var status = target.Status;

            // 先把位置和最大生命抄下来。
            // 冰爆可能直接把目标炸死 → 对象立刻被还回池里、父节点变成池根，
            // 之后再读 target.Position 就变成池根的坐标（通常是原点），
            // 范围伤害会莫名其妙跑到地图中央去。
            Vector2 position = target.Position;
            float maxHealth = target.Config.SafeHealth;
            float bodySize = target.Config.SafeSize;

            status.ColdStacks = 0;
            status.ColdExpireTime = 0f;

            if (talents == null) return;

            // ── 分支 1-4：冻结结束扩散寒冷 ──
            float spreadRadius = talents.FreezeSpreadRadius;
            int spreadStacks = talents.FreezeSpreadStacks;

            if (spreadRadius > 0f && spreadStacks > 0)
            {
                EnemyAI.CollectInRadius(position, spreadRadius, buffer);

                for (int i = 0; i < buffer.Count; i++)
                {
                    var other = buffer[i];

                    if (other == null || other == target || !other.IsAlive) continue;

                    AddCold(other, spreadStacks, talents.SpreadCanFreeze);
                }
            }

            // ── 分支 4-3：冰爆 ──
            // 新表口径：按目标最大生命的百分比，且普通/精英/BOSS 分档
            //   1级 普通30%
            //   2级 普通35% / 精英15%
            //   3级 普通35% / 精英20% / BOSS 5%
            float ratio = talents.FreezeExplosionRatio;

            if (ratio <= 0f || !target.IsAlive) return;

            float rankRatio = ResolveExplosionRatio(talents, target.Config, ratio);

            float explosionDamage = maxHealth * rankRatio;

            // 冰爆不吃防御力（Element = Frost），但受元素抗性影响
            target.TakeFrostDamage(explosionDamage, null);

            Vfx.FreezeShatter(position, Mathf.Max(0.6f, bodySize));

            // 满级：爆炸变成范围伤害（按每个溅射目标各自的阶位查表，防止小怪炸掉 BOSS 17.5% 最大生命）
            if (talents.ExplosionScalesWithSize)
            {
                float radius = bodySize * 1.2f;

                EnemyAI.CollectInRadius(position, radius, buffer);

                for (int i = 0; i < buffer.Count; i++)
                {
                    var other = buffer[i];

                    if (other == null || other == target || !other.IsAlive) continue;

                    float otherRatio = ResolveExplosionRatio(talents, other.Config, ratio);

                    other.TakeFrostDamage(other.Config.SafeHealth * otherRatio * 0.5f, null);
                }
            }
        }

        private static float ResolveExplosionRatio(TalentState talents, EnemyConfig cfg, float baseRatio)
        {
            if (cfg == null) return baseRatio;

            if (cfg.rank == EnemyRank.Boss)
            {
                float bossRatio = talents.FreezeExplosionExtra(2);

                return bossRatio > 0f ? bossRatio : 0.05f;
            }

            if (cfg.rank == EnemyRank.Elite)
            {
                float eliteRatio = talents.FreezeExplosionExtra(1);

                return eliteRatio > 0f ? eliteRatio : baseRatio;
            }

            return baseRatio;
        }

        /// <summary>
        /// 在指定位置生成一片冰霜地面（视觉 + 减速 + 可选寒冷）。
        /// 由分支 3-2 / 3-3 / 3-4 调用。
        /// </summary>
        public static void SpawnFrostGroundAt(Vector2 position, float radius, float duration, float slow)
        {
            if (duration <= 0f || radius <= 0f) return;

            GroundZone.SpawnFrost(position, radius, duration, slow);
        }
    }
}
