using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 一把「已装备武器」的运行时状态：本体 + 等级 + 配件。
    ///
    /// ════════════════════════════════════════════════════════════
    /// 【为什么要一个运行时的 effective 副本】
    ///  配件改的是「这把武器的参数」（冷却、数量、穿透…），
    ///  而 WeaponConfig 是共享资产 —— 直接改资产，
    ///  所有用同一把武器的地方都会被污染，重开一局也回不去。
    ///
    ///  所以这里用 Instantiate 复制一份 WeaponConfig 当「生效副本」，
    ///  每次配件变化时从原始资产重新算一遍。
    ///  【为什么不是每帧算一组数值传进去】
    ///  Projectile / MeleeSweep / GroundZone 的接口都收 WeaponConfig，
    ///  每帧传十几个分散参数要改动一大片调用点。
    ///  复制一份资产让它们完全不用改，代价只是每把武器多一个对象。
    ///  注意：这里 Instantiate 的是 ScriptableObject，不是 GameObject，
    ///  不违反「不 Instantiate 物体」的池化约束。
    /// ════════════════════════════════════════════════════════════
    /// </summary>
    public sealed class WeaponRuntime
    {
        /// <summary>配件槽上限（表/大纲：每把武器 5 个）</summary>
        public const int MaxParts = 5;

        /// <summary>武器原始资产（只读）</summary>
        public WeaponConfig Source { get; private set; }

        /// <summary>叠加配件后的生效副本</summary>
        public WeaponConfig Effective { get; private set; }

        public int Level { get; set; } = 1;

        private readonly List<WeaponPartConfig> parts = new List<WeaponPartConfig>(MaxParts);

        public IReadOnlyList<WeaponPartConfig> Parts => parts;

        public int PartCount => parts.Count;

        public bool HasFreePartSlot => parts.Count < MaxParts;

        /// <summary>配件施加后的冷却倍率（1 = 无变化，&lt;1 = 更快，供无基础 CD 的环绕武器折算频率）。</summary>
        public float CooldownModifierScale { get; private set; } = 1f;

        /// <summary>配件施加后的伤害间隔倍率（1 = 无变化，&lt;1 = 跳得更快）。</summary>
        public float DamageIntervalModifierScale { get; private set; } = 1f;

        /// <summary>单武器配件提供的额外暴击率（如 Desk Reject +0.20）。</summary>
        public float CritChanceBonus { get; private set; }

        /// <summary>对带元素异常目标的伤害修正（如 液氮瓶 +0.35）。</summary>
        public float StatusTargetDamagePct { get; private set; }

        /// <summary>对无元素异常目标的伤害修正（如 液氮瓶 -0.15）。</summary>
        public float CleanTargetDamagePct { get; private set; }

        private float executeThreshold;
        private float executeDamagePct;
        private int hitStreakMaxStacks;
        private float hitStreakDamagePct;
        private float hitStreakCooldownPct;
        private float hitStreakDuration;
        private int hitStreakStacks;
        private float hitStreakUntil;

        /// <summary>「命中多个敌人时增伤」的生效截止时间</summary>
        private float crowdBuffUntil;

        /// <summary>临时增伤倍率（0.7 = +70%）</summary>
        private float crowdBuffPct;

        public WeaponRuntime(WeaponConfig source)
        {
            Source = source;

            Rebuild();
        }

        /// <summary>销毁时释放副本，避免 ScriptableObject 泄漏</summary>
        public void Dispose()
        {
            if (Effective != null && Effective != Source)
            {
                if (Application.isPlaying) Object.Destroy(Effective);
                else Object.DestroyImmediate(Effective);
            }

            Effective = Source;
        }

        // ════════════════════════════════════════════════════
        //  配件
        // ════════════════════════════════════════════════════

        public bool HasPart(WeaponPartConfig part)
        {
            return part != null && parts.Contains(part);
        }

        /// <summary>
        /// 尝试装上一个配件。返回失败原因（成功时返回 null）。
        ///
        /// 三个拒绝条件，缺一不可：
        ///   1. 槽位已满（5 个）
        ///   2. 同类配件不可重复（表里明确「同名配件不可重复装备」）
        ///   3. 类型不匹配（通用 or 对应大类）
        /// </summary>
        public string TryAddPart(WeaponPartConfig part)
        {
            if (part == null) return "配件为空";

            if (HasPart(part)) return "同名配件不能重复装备";

            if (!HasFreePartSlot) return $"配件槽已满（{MaxParts} 个）";

            if (!part.Fits(Source)) return $"{part.displayName} 不适用于 {Source.displayName}";

            parts.Add(part);

            Rebuild();

            return null;
        }

        /// <summary>替换某个槽位（配件满了之后的选择）</summary>
        public void ReplacePart(int index, WeaponPartConfig part)
        {
            if (part == null || index < 0 || index >= parts.Count) return;

            if (!part.Fits(Source)) return;

            if (parts[index] != part && HasPart(part)) return;

            parts[index] = part;

            Rebuild();
        }

        // ════════════════════════════════════════════════════
        //  重算生效数值
        // ════════════════════════════════════════════════════

        /// <summary>
        /// 从原始资产 + 全部配件重新算出生效副本。
        /// 每次都从 Source 起算（而不是在旧副本上累加），
        /// 这样重复调用结果一致，不会越叠越高。
        /// </summary>
        private void Rebuild()
        {
            if (Source == null)
            {
                Effective = null;
                CooldownModifierScale = 1f;
                DamageIntervalModifierScale = 1f;
                CritChanceBonus = 0f;
                StatusTargetDamagePct = 0f;
                CleanTargetDamagePct = 0f;
                executeThreshold = 0f;
                executeDamagePct = 0f;
                hitStreakMaxStacks = 0;
                hitStreakDamagePct = 0f;
                hitStreakCooldownPct = 0f;
                hitStreakDuration = 0f;
                hitStreakStacks = 0;
                hitStreakUntil = 0f;
                return;
            }

            if (Effective == null || Effective == Source)
            {
                Effective = Object.Instantiate(Source);
                Effective.name = Source.name + "(运行时)";
            }
            else
            {
                // 已存在副本：把可变字段先复位成原始值
                CopyTunables(Source, Effective);
            }

            float damagePct = 0f;
            float cooldownPct = 0f;
            float rangePct = 0f;
            float durationPct = 0f;
            float intervalPct = 0f;
            int countAdd = 0;
            int pierceAdd = 0;
            float spreadAdd = 0f;
            float knockAdd = 0f;
            float armorAdd = 0f;
            float triggerAdd = 0f;
            float critAdd = 0f;
            float statusDmg = 0f;
            float cleanDmg = 0f;
            float execThresh = 0f;
            float execDmg = 0f;
            int streakMax = 0;
            float streakDmg = 0f;
            float streakCd = 0f;
            float streakDur = 0f;
            int equippedCount = parts.Count;

            for (int i = 0; i < parts.Count; i++)
            {
                var part = parts[i];

                if (part == null) continue;

                if (part.modifiers != null)
                {
                    for (int m = 0; m < part.modifiers.Length; m++)
                    {
                        var mod = part.modifiers[m];

                        if (mod == null) continue;

                        switch (mod.stat)
                        {
                            case PartStat.DamagePct: damagePct += mod.amount; break;
                            case PartStat.CooldownPct: cooldownPct += mod.amount; break;
                            case PartStat.Count: countAdd += Mathf.RoundToInt(mod.amount); break;
                            case PartStat.Pierce: pierceAdd += Mathf.RoundToInt(mod.amount); break;
                            case PartStat.RangePct: rangePct += mod.amount; break;
                            case PartStat.SpreadDeg: spreadAdd += mod.amount; break;
                            case PartStat.DurationPct: durationPct += mod.amount; break;
                            case PartStat.DamageIntervalPct: intervalPct += mod.amount; break;
                            case PartStat.KnockbackChance: knockAdd += mod.amount; break;
                            case PartStat.ArmorBreakChance: armorAdd += mod.amount; break;
                            case PartStat.CoreTrigger: triggerAdd += mod.amount; break;
                        }
                    }
                }

                damagePct += part.damagePctPerPart * equippedCount;
                rangePct += part.rangePctPerPart * equippedCount;
                critAdd += part.critChanceBonus;
                statusDmg += part.statusTargetDamagePct;
                cleanDmg += part.cleanTargetDamagePct;

                if (part.executeThreshold > 0f)
                {
                    execThresh = Mathf.Max(execThresh, part.executeThreshold);
                    execDmg += part.executeDamagePct;
                }

                if (part.hitStreakMaxStacks > 0)
                {
                    streakMax += part.hitStreakMaxStacks;
                    streakDmg += part.hitStreakDamagePct;
                    streakCd += part.hitStreakCooldownPct;
                    streakDur = Mathf.Max(streakDur, part.hitStreakDuration);
                }
            }

            CritChanceBonus = critAdd;
            StatusTargetDamagePct = statusDmg;
            CleanTargetDamagePct = cleanDmg;
            executeThreshold = execThresh;
            executeDamagePct = execDmg;
            hitStreakMaxStacks = streakMax;
            hitStreakDamagePct = streakDmg;
            hitStreakCooldownPct = streakCd;
            hitStreakDuration = streakDur;
            if (hitStreakMaxStacks <= 0)
            {
                hitStreakStacks = 0;
                hitStreakUntil = 0f;
            }
            else if (hitStreakStacks > hitStreakMaxStacks)
            {
                hitStreakStacks = hitStreakMaxStacks;
            }

            Effective.damageMultiplier = Mathf.Max(0.05f, Source.damageMultiplier * (1f + damagePct));

            Effective.cooldown = Mathf.Max(0.05f, Source.cooldown * (1f + cooldownPct));

            Effective.count = Mathf.Max(1, Source.count + countAdd);

            // 穿透 -1 表示无限，加数值没有意义，保持无限
            Effective.pierce = Source.pierce < 0 ? -1 : Mathf.Max(0, Source.pierce + pierceAdd);

            Effective.range = Mathf.Max(0.2f, Source.range * (1f + rangePct));

            Effective.angle = Mathf.Clamp(Source.angle + spreadAdd, 0f, 360f);

            Effective.duration = Mathf.Max(0.1f, Source.duration * (1f + durationPct));

            Effective.damageInterval = Mathf.Max(0.05f, Source.damageInterval * (1f + intervalPct));

            Effective.knockbackChance = Mathf.Clamp01(Source.knockbackChance + knockAdd);

            Effective.armorBreakChance = Mathf.Clamp01(Source.armorBreakChance + armorAdd);

            Effective.triggerFactor = Mathf.Max(0.05f, Source.triggerFactor + triggerAdd);

            CooldownModifierScale = Source.cooldown > 0f
                ? Mathf.Max(0.05f, Effective.cooldown / Source.cooldown)
                : Mathf.Max(0.25f, 1f + cooldownPct);

            DamageIntervalModifierScale = Source.damageInterval > 0f
                ? Mathf.Max(0.05f, Effective.damageInterval / Source.damageInterval)
                : Mathf.Max(0.25f, 1f + intervalPct);

            if (Source.type == WeaponType.Orbit)
            {
                float rangeScale = Mathf.Max(0.2f, 1f + rangePct);
                Effective.orbitRadius = Mathf.Max(0.5f, Source.orbitRadius * rangeScale);
                Effective.orbitHitRadius = Mathf.Max(0.35f, Source.orbitHitRadius * Mathf.Clamp(1f + rangePct * 0.5f, 0.5f, 2.5f));
            }

            // 特殊机制：冷却固定值优先
            for (int i = 0; i < parts.Count; i++)
            {
                var part = parts[i];

                if (part != null && part.fixedCooldown > 0f)
                {
                    Effective.cooldown = part.fixedCooldown;

                    if (Source.cooldown > 0f)
                    {
                        CooldownModifierScale = Mathf.Max(0.05f, Effective.cooldown / Source.cooldown);
                    }
                    else
                    {
                        float refInterval = Source.damageInterval > 0f ? Source.damageInterval : 1f;
                        CooldownModifierScale = Mathf.Clamp(part.fixedCooldown / refInterval, 0.25f, 4f);
                    }

                    break;
                }
            }
        }

        /// <summary>把原始资产里「配件会改」的字段复制过去</summary>
        private static void CopyTunables(WeaponConfig from, WeaponConfig to)
        {
            to.damageMultiplier = from.damageMultiplier;
            to.cooldown = from.cooldown;
            to.range = from.range;
            to.angle = from.angle;
            to.count = from.count;
            to.pierce = from.pierce;
            to.projectileSpeed = from.projectileSpeed;
            to.triggerFactor = from.triggerFactor;
            to.knockbackChance = from.knockbackChance;
            to.knockbackForce = from.knockbackForce;
            to.armorBreakChance = from.armorBreakChance;
            to.armorBreakValue = from.armorBreakValue;
            to.duration = from.duration;
            to.damageInterval = from.damageInterval;
            to.orbitRadius = from.orbitRadius;
            to.orbitSpinSpeed = from.orbitSpinSpeed;
            to.orbitHitRadius = from.orbitHitRadius;
        }

        // ════════════════════════════════════════════════════
        //  特殊机制查询
        // ════════════════════════════════════════════════════

        /// <summary>是否有任意配件带这个特殊标记</summary>
        public bool HasFlag(System.Func<WeaponPartConfig, bool> predicate)
        {
            for (int i = 0; i < parts.Count; i++)
            {
                var p = parts[i];

                if (p != null && predicate(p)) return true;
            }

            return false;
        }

        public bool ReverseShot => HasFlag(p => p.reverseShot);

        public bool ExtraStrike => HasFlag(p => p.extraStrike);

        public bool RandomDirection => HasFlag(p => p.randomDirection);

        /// <summary>命中获得的经验（取第一个非零配件）</summary>
        public float XpPerHit
        {
            get
            {
                for (int i = 0; i < parts.Count; i++)
                {
                    if (parts[i] != null && parts[i].xpPerHit > 0f) return parts[i].xpPerHit;
                }

                return 0f;
            }
        }

        /// <summary>击杀额外经验比例</summary>
        public float XpOnKillPct
        {
            get
            {
                for (int i = 0; i < parts.Count; i++)
                {
                    if (parts[i] != null && parts[i].xpOnKillPct > 0f) return parts[i].xpOnKillPct;
                }

                return 0f;
            }
        }

        /// <summary>
        /// 一次攻击命中了 N 个敌人：达到阈值就给自己挂临时增伤。
        /// </summary>
        public void ReportCrowdHit(int hitCount)
        {
            for (int i = 0; i < parts.Count; i++)
            {
                var p = parts[i];

                if (p == null || p.crowdThreshold <= 0) continue;

                if (hitCount < p.crowdThreshold) continue;

                crowdBuffPct = p.crowdDamagePct;

                crowdBuffUntil = Time.time + Mathf.Max(0.1f, p.crowdDuration);

                break;
            }
        }

        /// <summary>当前临时增伤倍率（无增益时 0）</summary>
        public float ActiveCrowdBuff => Time.time < crowdBuffUntil ? crowdBuffPct : 0f;

        /// <summary>记录一次武器命中，叠加并刷新「LUG 镜像源」缓存层数。</summary>
        public void ReportHit(float now)
        {
            if (hitStreakMaxStacks <= 0) return;

            if (now >= hitStreakUntil) hitStreakStacks = 0;

            hitStreakStacks = Mathf.Min(hitStreakMaxStacks, hitStreakStacks + 1);
            hitStreakUntil = now + Mathf.Max(0.1f, hitStreakDuration);
        }

        /// <summary>当前有效的命中缓存层数（过期自动归零）。</summary>
        public int ActiveHitStreakStacks(float now)
        {
            return hitStreakMaxStacks > 0 && now < hitStreakUntil ? hitStreakStacks : 0;
        }

        /// <summary>当前命中缓存提供的伤害倍率增量。</summary>
        public float ActiveHitStreakDamagePct(float now)
        {
            return ActiveHitStreakStacks(now) * hitStreakDamagePct;
        }

        /// <summary>当前命中缓存提供的冷却倍率（&lt;1 表示更快，下限 0.30）。</summary>
        public float ActiveHitStreakCooldownScale(float now)
        {
            int stacks = ActiveHitStreakStacks(now);
            return stacks > 0 ? Mathf.Max(0.30f, 1f + stacks * hitStreakCooldownPct) : 1f;
        }

        /// <summary>按目标实时状态计算条件伤害倍率（元素异常增减伤、低血斩杀）。</summary>
        public float ComputeTargetDamageMultiplier(EnemyAI enemy, float now)
        {
            if (enemy == null) return 1f;

            float mult = 1f;
            if (Mathf.Abs(StatusTargetDamagePct) > 0.0001f || Mathf.Abs(CleanTargetDamagePct) > 0.0001f)
            {
                bool hasStatus = enemy.Status != null && enemy.Status.HasAnyElementalStatus(now);
                mult *= Mathf.Max(0.1f, 1f + (hasStatus ? StatusTargetDamagePct : CleanTargetDamagePct));
            }

            if (executeThreshold > 0f && Mathf.Abs(executeDamagePct) > 0.0001f && enemy.MaxHealth > 0f)
            {
                if (enemy.Health <= enemy.MaxHealth * executeThreshold)
                {
                    mult *= Mathf.Max(0.1f, 1f + executeDamagePct);
                }
            }

            return mult;
        }

        /// <summary>HUD 用摘要：例如「墨水挥砍 Lv.2 [3/5]」</summary>
        public string Describe()
        {
            if (Source == null) return "";

            return $"{Source.displayName} Lv.{Level}{(parts.Count > 0 ? $" <size=22>[{parts.Count}/{MaxParts}]</size>" : "")}";
        }
    }
}
