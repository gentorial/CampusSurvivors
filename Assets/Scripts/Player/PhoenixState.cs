using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 火焰分支 5「凤凰涅槃」的运行期状态与数值结算（纯逻辑类，无组件开销）。
    ///
    /// 涵盖 4 个主动/被动节点：
    ///  · 5-1 LowHealthDamage：生命 ≤50% 增伤；满级生命 &lt;35% 护甲 +10
    ///  · 5-2 HealOnBurningKill：击杀燃烧敌人回血（冷却由 PlayerController 持有）
    ///  · 5-3 BurningState：生命 &gt;35% 时每秒自损 1 血，换取攻速与满级点燃概率
    ///  · 5-4 PhoenixNirvana：生命上限按百分比提升（150%/175%/200%），
    ///        当前生命锁定不超过 50%，满级免疫自燃扣血
    /// </summary>
    public sealed class PhoenixState
    {
        private float burningStateDamageAccum;
        private float healthPctBonus;

        /// <summary>5-3 当前是否处于自燃状态（HUD 显示「自燃」标签）。</summary>
        public bool IsBurningState { get; private set; }

        /// <summary>5-4 涅槃贡献的生命上限百分比增量（0.5 / 0.75 / 1.0）。</summary>
        public float HealthPctBonus => healthPctBonus;

        /// <summary>当前允许到达的生命上限（凤凰涅槃激活时锁定在 50%）。</summary>
        public float EffectiveHealthCeiling(float maxHealth, TalentState talents)
        {
            return talents != null && talents.HasPhoenixCap ? maxHealth * 0.5f : maxHealth;
        }

        /// <summary>5-1 低血增伤倍率（生命 ≤50% 时生效）。</summary>
        public float DamageScale(float health, float maxHealth, TalentState talents)
        {
            if (talents == null || !talents.HasFireCore) return 1f;

            float ratio = maxHealth > 0f ? health / maxHealth : 1f;
            return ratio <= 0.5f ? 1f + talents.LowHealthDamageBonus : 1f;
        }

        /// <summary>5-1 满级低血护甲（生命 &lt;35% 时额外 +10 防御）。</summary>
        public float LowHealthArmor(float health, float maxHealth, TalentState talents)
        {
            if (talents == null || maxHealth <= 0f) return 0f;

            return health / maxHealth < 0.35f ? talents.LowHealthArmor : 0f;
        }

        /// <summary>5-3 自燃状态下的攻速加成。</summary>
        public float BurningStateAttackSpeed(TalentState talents)
        {
            return IsBurningState && talents != null ? talents.BurningStateAttackSpeed : 0f;
        }

        /// <summary>每帧推进自燃掉血与涅槃上限同步（零分配）。</summary>
        public void Tick(
            TalentState talents,
            float dt,
            ref float health,
            float maxHealth,
            out bool needRecomputeMaxHealth,
            out bool healthChanged)
        {
            needRecomputeMaxHealth = false;
            healthChanged = false;

            if (talents == null || !talents.HasFireCore) return;

            bool wasBurning = IsBurningState;

            // ── 5-3 自燃 ──
            if (talents.HasBurningState)
            {
                float ratio = maxHealth > 0f ? health / maxHealth : 0f;
                IsBurningState = ratio > 0.35f;

                if (IsBurningState && !talents.ImmuneToBurn && talents.BurningStateSelfDamage > 0f)
                {
                    burningStateDamageAccum += dt * talents.BurningStateSelfDamage;

                    if (burningStateDamageAccum >= 1f)
                    {
                        float tick = Mathf.Floor(burningStateDamageAccum);
                        burningStateDamageAccum -= tick;

                        // 自燃不会致死：燃烧换输出的代价保留至少 1 点生命
                        health = Mathf.Max(1f, health - tick);
                        healthChanged = true;
                    }
                }
            }
            else
            {
                IsBurningState = false;
            }

            if (IsBurningState != wasBurning)
            {
                healthChanged = true;
            }

            // ── 5-4 涅槃生命上限同步 ──
            if (talents.HasPhoenixCap)
            {
                float wantedPct = talents.PhoenixHealthCap - 1f;

                if (!Mathf.Approximately(wantedPct, healthPctBonus))
                {
                    healthPctBonus = wantedPct;
                    needRecomputeMaxHealth = true;
                }
            }
        }
    }
}
