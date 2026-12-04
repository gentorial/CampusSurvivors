using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 通用道具给角色的加成。
    ///
    /// ════════════════════════════════════════════════════════════
    /// 【加算 / 乘算的分界（大纲第 1.4 节）】
    ///   攻击力 = 基础攻击 + 道具攻击 + 临时增益   → 加算
    ///   实际移速 = 基础移速 × (1 + 移速加成)       → 乘算百分比
    ///  商店表里两种都出现了（「攻击力+5」和「攻击力+5%」），
    ///  所以这里必须同时保留两套字段，不能合并。
    ///
    /// 【负数怎么处理】
    ///  商店表有「攻击力+15，暴击率−3%」「最大生命+25，最大生命−10%」这种
    ///  一正一负的组合。所以 Apply 一律接受负数，
    ///  在最终读数的地方再 Clamp —— 在这里夹会让两条修正互相影响。
    /// ════════════════════════════════════════════════════════════
    /// </summary>
    public sealed class PlayerTrinkets
    {
        // ── 加算 ──
        public float FlatAttack;
        public float FlatDefense;
        public float FlatMaxHealth;
        public float Luck;
        public float BonusXpPerKill;

        // ── 乘算（0.15 = +15%）──
        public float AttackPct;
        public float MaxHealthPct;
        public float MoveSpeedPct;
        public float PickupRadiusPct;
        public float AttackSpeedPct;
        public float CooldownReductionPct;
        public float PhysicalDamagePct;
        public float ElementalDamagePct;
        public float StatusTriggerPct;
        public float XpGainPct;
        public float CritChanceFlat;
        public float CritDamageFlat;

        // ── 特殊机制 ──
        /// <summary>攻击命中时回复 1 点生命的概率（0.33 = 33%）</summary>
        public float HealChanceOnHit;

        public void Clear()
        {
            FlatAttack = 0f;
            FlatDefense = 0f;
            FlatMaxHealth = 0f;
            Luck = 0f;
            BonusXpPerKill = 0f;

            AttackPct = 0f;
            MaxHealthPct = 0f;
            MoveSpeedPct = 0f;
            PickupRadiusPct = 0f;
            AttackSpeedPct = 0f;
            CooldownReductionPct = 0f;
            PhysicalDamagePct = 0f;
            ElementalDamagePct = 0f;
            StatusTriggerPct = 0f;
            XpGainPct = 0f;
            CritChanceFlat = 0f;
            CritDamageFlat = 0f;

            HealChanceOnHit = 0f;
        }

        /// <summary>
        /// 应用一条修正。返回是否真的加上了
        /// （数值为 0 的"占位道具"不应该被当成已实现的加成）。
        /// </summary>
        public bool Apply(TrinketStat stat, float amount)
        {
            if (Mathf.Abs(amount) < 0.0001f) return false;

            switch (stat)
            {
                case TrinketStat.MaxHealth: FlatMaxHealth += amount; break;
                case TrinketStat.MaxHealthPct: MaxHealthPct += amount; break;
                case TrinketStat.Attack: FlatAttack += amount; break;
                case TrinketStat.AttackPct: AttackPct += amount; break;
                case TrinketStat.Defense: FlatDefense += amount; break;
                case TrinketStat.MoveSpeed: MoveSpeedPct += amount; break;
                case TrinketStat.PickupRadius: PickupRadiusPct += amount; break;
                case TrinketStat.CritChance: CritChanceFlat += amount; break;
                case TrinketStat.CritDamage: CritDamageFlat += amount; break;
                case TrinketStat.AttackSpeed: AttackSpeedPct += amount; break;
                case TrinketStat.CooldownReduction: CooldownReductionPct += amount; break;
                case TrinketStat.PhysicalDamage: PhysicalDamagePct += amount; break;
                case TrinketStat.ElementalDamage: ElementalDamagePct += amount; break;
                case TrinketStat.StatusTrigger: StatusTriggerPct += amount; break;
                case TrinketStat.XpGain: XpGainPct += amount; break;
                case TrinketStat.Luck: Luck += amount; break;
                case TrinketStat.BonusXpPerKill: BonusXpPerKill += amount; break;
                case TrinketStat.HealOnHit: HealChanceOnHit += amount; break;
                default: return false;
            }

            return true;
        }

        /// <summary>冷却缩减上限（大纲 3.4：70%）</summary>
        public const float MaxCooldownReduction = 0.70f;

        /// <summary>幸运折扣上限（大纲第 5 节：30%）</summary>
        public const float MaxLuckDiscount = 0.30f;

        /// <summary>幸运带来的商店折扣</summary>
        public float LuckDiscount => Mathf.Min(MaxLuckDiscount, Luck * 0.01f);
    }
}
