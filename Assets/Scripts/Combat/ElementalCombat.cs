using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 零分配活跃目标追踪器：维护当前挂有持续状态的敌人列表，
    /// 并提供复用的快照缓冲，避免每帧 Tick 时 new List&lt;EnemyAI&gt;() 产生 GC。
    /// </summary>
    public sealed class ActiveTargetTracker
    {
        private readonly List<EnemyAI> active;
        private readonly List<EnemyAI> snapshot;

        public ActiveTargetTracker(int capacity = 64)
        {
            active = new List<EnemyAI>(capacity);
            snapshot = new List<EnemyAI>(capacity);
        }

        public int Count => active.Count;

        public bool Add(EnemyAI enemy)
        {
            if (enemy == null || active.Contains(enemy)) return false;

            active.Add(enemy);
            return true;
        }

        public void Remove(EnemyAI enemy)
        {
            if (enemy != null) active.Remove(enemy);
        }

        public void Clear()
        {
            active.Clear();
            snapshot.Clear();
        }

        /// <summary>
        /// 把当前活跃列表拷入复用快照缓冲并返回，供 Tick 循环安全遍历
        /// （回调中触发击杀/连锁增删 active 不会影响当前遍历）。
        /// </summary>
        public List<EnemyAI> BeginSnapshot()
        {
            snapshot.Clear();
            snapshot.AddRange(active);
            return snapshot;
        }
    }

    /// <summary>
    /// 四大元素系统共用的命中触发判定辅助。
    /// 统一处理 DoT 屏蔽、武器触发系数、道具状态触发加成、内置冷却与额外叠层掷骰，
    /// 避免各系统各自拷贝后出现 IsDot / TriggerFactor 口径漂移。
    /// </summary>
    public static class ElementalHelper
    {
        public static bool TryRollProc(
            in DamageInfo info,
            float baseChance,
            float extraStackChance,
            float now,
            ref float nextAllowedTime,
            float internalCooldown,
            out int stacks,
            bool checkCooldown = true)
        {
            stacks = 0;

            // 持续伤害（毒潭等 DoT）不得递归触发武器命中状态，防止无限叠层/永冻
            if (info.IsDot || baseChance <= 0f) return false;

            if (checkCooldown && now < nextAllowedTime) return false;

            float factor = Mathf.Max(0f, info.TriggerFactor);

            var caster = PlayerController.Instance;
            if (caster != null) factor *= 1f + caster.StatusTriggerBonus;

            if (Random.value > baseChance * factor) return false;

            if (checkCooldown) nextAllowedTime = now + internalCooldown;

            stacks = 1;
            if (extraStackChance > 0f && Random.value < extraStackChance) stacks++;

            return true;
        }
    }

    /// <summary>
    /// 多元素战斗协调器：封装跨元素伤害修正、命中后状态触发与死亡结算的精确顺序，
    /// 让 EnemyAI / GameBootstrap 通过少量粗粒度接口与四大元素系统交互，
    /// 避免 EnemyAI 充斥 20 余处跨元素直调。
    /// </summary>
    public static class ElementalCombat
    {
        /// <summary>判断这次伤害是否属于元素/持续状态伤害通道。</summary>
        public static bool IsElementalDamage(in DamageInfo info)
        {
            return info.IsDot
                   || info.Element == ElementType.Frost
                   || info.Element == ElementType.Fire
                   || info.Element == ElementType.Poison
                   || info.Element == ElementType.Electric;
        }

        /// <summary>统一推进每帧元素状态（燃烧/余烬、剧毒跳伤、感电到期）。</summary>
        public static void Tick(float dt)
        {
            FireSystem.Tick(dt);
            PoisonSystem.Tick(dt);
            ElectricSystem.Tick(dt);
        }

        /// <summary>计算受击目标的元素抗性与额外破防（冻结减抗、剧毒减抗、剧毒降防）。</summary>
        public static void ComputeResistAndPierce(
            EnemyAI target,
            bool frozen,
            TalentState talents,
            float baseElementResist,
            out float elementResist,
            out float bonusPierce)
        {
            elementResist = baseElementResist;

            // 冻结目标的元素抗性削减（冰 2-3 满级）
            if (frozen && talents != null) elementResist -= talents.FrozenElementResistReduction;

            // 毒 3-2 / 2-3 / 4-3：中毒目标元素抗性下降
            elementResist -= PoisonSystem.ResistDownOf(target);
            if (target.Status.IsPoisoned && talents != null)
            {
                elementResist -= talents.PoisonResistDown * 100f;
            }

            // 毒 3-1：中毒目标降防（等价于额外破甲）
            bonusPierce = talents != null && target.Status.IsPoisoned ? talents.PoisonDefenseDown : 0f;
        }

        /// <summary>
        /// 结算一次受击的多元素乘区：剧毒状态增伤、剧毒易伤、冰霜天赋增伤、火焰易伤。
        /// 严格保留各乘区原有顺序与口径。
        /// </summary>
        public static float ModifyIncomingDamage(
            EnemyAI target,
            in DamageInfo info,
            float damage,
            bool frozen,
            TalentState talents)
        {
            // 冰 2-2（静默分析）：对沉默目标的冰元素状态伤害提升（固定值）
            if (info.IsDot && info.Element == ElementType.Frost && talents != null
                && target.Status.IsSilenced(Time.time) && talents.SilenceStatusDamageBonus > 0f)
            {
                damage += talents.SilenceStatusDamageBonus;
            }

            // 毒 3-3 / 4-3：中毒目标受到的状态伤害提升
            if (IsElementalDamage(in info))
            {
                damage *= 1f + PoisonSystem.StatusDamageTakenUpOf(target);

                if (target.Status.IsPoisoned && talents != null)
                {
                    damage *= 1f + talents.PoisonStatusDamageBonus;
                }
            }

            // 毒 2-4：传播施加的易伤
            damage *= 1f + PoisonSystem.VulnerabilityOf(target);

            // 冰霜天赋增伤：对冻结目标 / 每层寒冷
            damage *= FrostDamageScale(info.Element == ElementType.Frost, frozen, target.Status.ColdStacks, talents);

            // 火焰易伤：燃烧 / 余烬 / 爆炸后的敌人受到所有来源伤害提高
            damage *= FireSystem.VulnerabilityMultiplier(target);

            return damage;
        }

        /// <summary>
        /// 结算无视防御的纯元素直伤（冰爆/燃烧/余烬/毒跳/雷链/电球）的专属抗性与增伤修正。
        /// </summary>
        public static double ModifyDirectElementalDamage(
            EnemyAI target,
            ElementType element,
            double amount,
            float baseElementResist,
            float extraResistDown,
            TalentState talents,
            out float adjustedResist,
            GameObject source = null)
        {
            float now = Time.time;
            adjustedResist = baseElementResist - extraResistDown;

            // 霜冻专属：冻结目标元素抗性降低（冰 2-3 满级）
            if (element == ElementType.Frost && target.Status.IsFrozen(now) && talents != null)
            {
                adjustedResist -= talents.FrozenElementResistReduction;
            }

            // 毒 3-2 / 2-3 / 4-3：中毒目标元素抗性下降
            adjustedResist -= PoisonSystem.ResistDownOf(target);
            if (target.Status.IsPoisoned && talents != null)
            {
                adjustedResist -= talents.PoisonResistDown * 100f;
            }

            // 冰 2-2（静默分析）：对沉默目标的冰元素状态伤害提升（固定值）
            if (element == ElementType.Frost && target.Status.IsSilenced(now) && talents != null
                && talents.SilenceStatusDamageBonus > 0f)
            {
                amount += talents.SilenceStatusDamageBonus;
            }

            // 玩家元素增伤（仅放大玩家或状态来源，不放大地图环境陷阱如 KTX 漏电电缆）
            var attacker = PlayerController.Instance;
            if (attacker != null && (source == null || source == attacker.gameObject))
            {
                amount *= 1d + attacker.ElementalDamageBonus;
            }

            // 毒 3-3 / 4-3：中毒目标受到的状态伤害提升
            amount *= 1d + PoisonSystem.StatusDamageTakenUpOf(target);
            if (target.Status.IsPoisoned && talents != null)
            {
                amount *= 1d + talents.PoisonStatusDamageBonus;
            }

            // 毒 2-4：传播施加的易伤
            amount *= 1d + PoisonSystem.VulnerabilityOf(target);

            // 火焰易伤：燃烧 / 余烬 / 爆炸后的敌人受到所有来源伤害提高
            amount *= FireSystem.VulnerabilityMultiplier(target);

            // 火焰专属：带余烬的敌人受到火伤额外 +10%（火 2-2 满级 / 兼容旧火 3-1）
            if (element == ElementType.Fire && talents != null)
            {
                amount *= 1d + talents.EmberFireDamageBonus(target.Status.EmberStacks);
            }

            // 雷电专属：电球 3-4 满级施加的雷伤增幅（直接增伤而非折半负抗性）
            if (element == ElementType.Electric)
            {
                amount *= 1d + target.Status.ActiveElectricAmp(now);
            }

            return amount;
        }

        /// <summary>
        /// 扣血后结算元素命中联动：
        ///  · 雷元素附加命中连锁（即使本击致死也要传导）；
        ///  · 若目标存活，依次结算寒冷 / 燃烧 / 中毒 / 感电 / 重燃 / 破冰 / 爆燃 / 叠余烬。
        /// </summary>
        public static void OnDamageApplied(
            EnemyAI target,
            in DamageInfo info,
            float elementResist,
            bool fatal,
            TalentState talents)
        {
            // 雷元素附加命中 → 连锁（与 DamageCalculator 归一化元素段和承伤倍率保持一致；
            // 不在此重复乘 ElementalDamageBonus，避免 ChainStep.TakeElementalDamage 双乘）
            DamageCalculator.NormalizePortions(in info, out _, out _, out _, out float electricPortion, out _);

            if (electricPortion > 0.0001f)
            {
                float resistFactor = DamageCalculator.ResistMultiplier(elementResist);
                float lightningDamage = info.Amount * electricPortion * resistFactor
                    * Mathf.Max(0.01f, target.IncomingDamageScale);

                ElectricSystem.OnLightningHit(target, lightningDamage);
            }

            if (fatal || !target.IsAlive) return;

            bool wasFrozenBeforeHit = target.Status.IsFrozen(Time.time);

            FrostSystem.OnWeaponHit(target, in info);
            FireSystem.TryIgnite(target, info);
            PoisonSystem.TryPoison(target, in info);
            ElectricSystem.TryShock(target, in info);

            bool hasFireDamage = info.Element == ElementType.Fire
                || info.Type == DamageType.Fire
                || info.FirePortion > 0.0001f;

            // 火 2-3：火焰伤害命中带余烬的敌人 → 概率重燃（含武器火元素转化段）
            if (hasFireDamage)
            {
                FireSystem.TryRelight(target);
            }

            // 冰 4-4：仅对命中前已冻结的目标在非 DoT 攻击时破冰并补寒冷（避免刚冻住同击秒破）
            if (wasFrozenBeforeHit && !info.IsDot)
            {
                FrostSystem.TryBreakFreezeOnHit(target, talents);
                if (!target.IsAlive) return;
            }

            // 火 2-1：叠满燃烧后再次命中或暴击引爆
            FireSystem.TryExplode(target, info.IsCritical);

            // 旧树火 3-3：受到火伤时有概率叠余烬（仅旧 Ember 节点生效，避免与火 2-3 重燃冲突）
            if (hasFireDamage || info.Type == DamageType.Burn)
            {
                FireSystem.OnFireHit(target);
            }
        }

        /// <summary>
        /// 敌人死亡时的统一元素结算（严格保持摘表 / 扩散 / 充能 / 冰5·火5击杀回血顺序）。
        /// </summary>
        public static void OnEnemyDied(EnemyAI target, bool wasFrozen, bool wasBurning, TalentState talents)
        {
            // 1. 火焰摘表（避免回池后下一帧幽灵跳伤）
            FireSystem.OnTargetGone(target);

            // 2. 剧毒死亡传播（必须在状态清空前读层数）+ 摘表
            PoisonSystem.OnTargetDied(target);
            PoisonSystem.OnTargetGone(target);

            // 3. 冰 1-4：冻结敌人死亡时向周围扩散寒冷
            if (wasFrozen && talents != null && talents.FrostDeathSpreadRadius > 0f)
            {
                FrostSystem.SpreadOnDeath(target, talents.FrostDeathSpreadRadius, talents.FrostDeathSpreadStacks);
            }

            // 4. 火 1-4：燃烧敌人死亡时把剩余层数传播出去
            if (wasBurning && talents != null && talents.BurnDeathSpreadRadius > 0f)
            {
                FireSystem.SpreadOnDeath(target, talents.BurnDeathSpreadRadius);
            }

            // 5. 雷：击杀带感电的敌人 → 电球充能 + 摘表
            ElectricSystem.OnShockedEnemyKilled(target);
            ElectricSystem.OnTargetGone(target);

            var player = PlayerController.Instance;
            if (player == null || talents == null) return;

            // 6. 冰 5-4（霜甲防壁）：击杀冻结中的敌人回血
            if (wasFrozen && talents.HealOnFrozenKill > 0f)
            {
                player.TryFrozenKillHeal(talents.HealOnFrozenKill, talents.HealOnFrozenKillCooldown);
            }

            // 7. 火 5-2（凤凰涅槃）：击杀燃烧中的敌人回血
            if (wasBurning && talents.HealOnBurningKill > 0f)
            {
                player.TryBurningKillHeal(talents.HealOnBurningKill, talents.HealOnBurningKillCooldown);
            }
        }

        private static float FrostDamageScale(bool isFrost, bool frozen, int coldStacks, TalentState talents)
        {
            if (talents == null) return 1f;

            float scale = 1f;

            if (frozen) scale += talents.DamageVsFrozen;

            if (isFrost && talents.DamagePerColdStack > 0f)
            {
                int stacks = frozen ? talents.ColdMaxStacks : Mathf.Max(0, coldStacks);
                scale += talents.DamagePerColdStack * stacks;
            }

            return Mathf.Max(0.05f, scale);
        }
    }
}
