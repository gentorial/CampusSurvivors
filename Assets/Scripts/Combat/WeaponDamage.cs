using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 玩家武器伤害计算与受击管线的唯一实现。
    ///
    /// 【根因消除】
    ///  旧代码中 Projectile.ApplyHit / Projectile.Splash / MeleeSweep / GroundZone /
    ///  OrbitWeapon / BoomerangShot / C4Charge 各自复制了一遍 45 行的 DamageInfo 构造逻辑，
    ///  导致新武器或次级伤害源反复遗漏暴击、圣遗物 r09、元素附加、破甲、击退、触发系数与命中经验。
    ///  所有武器现在统一走本类，任何新增全局伤害规则只需改这一处。
    /// </summary>
    public static class WeaponDamage
    {
        /// <summary>全局元素/效果触发基础倍率（设计统一 +40%）。</summary>
        public const float BaseTriggerBonus = 1.4f;

        /// <summary>当前玩家实时暴击率（唯一读取入口）。</summary>
        public static float CurrentCritChance
        {
            get
            {
                var player = PlayerController.Instance;
                if (player != null) return player.CritChance;

                var cfg = GameBootstrap.Instance != null ? GameBootstrap.Instance.Config : null;
                return cfg != null ? cfg.playerCritChance : 0f;
            }
        }

        /// <summary>当前玩家实时暴击倍率（唯一读取入口）。</summary>
        public static float CurrentCritMultiplier
        {
            get
            {
                var player = PlayerController.Instance;
                if (player != null) return player.CritMultiplier;

                var cfg = GameBootstrap.Instance != null ? GameBootstrap.Instance.Config : null;
                return cfg != null ? cfg.playerCritMultiplier : 1.5f;
            }
        }

        /// <summary>计算单次触发系数（武器基础 × 1.4 × 圣遗物元素附加倍率）。</summary>
        public static float ComputeTriggerFactor(WeaponConfig weapon)
        {
            return (weapon != null ? weapon.triggerFactor : 1f)
                * BaseTriggerBonus
                * (1f + RelicState.ElementalApplyPct);
        }

        /// <summary>
        /// 统一武器基础伤害公式：
        /// 玩家攻击力 × 武器倍率 × 武器等级倍率 × 多敌配件增伤 × 凤凰增伤 × 额外倍率。
        /// 供 WeaponController 与 OrbitWeapon 共用。
        /// </summary>
        public static float ComputeBaseDamage(
            PlayerController player, WeaponRuntime runtime, WeaponConfig weapon, float extraMultiplier = 1f)
        {
            if (player == null || weapon == null) return 0f;

            float levelScale = runtime != null ? WeaponController.DamageScaleOf(runtime.Level) : 1f;
            float crowdScale = runtime != null ? 1f + runtime.ActiveCrowdBuff : 1f;
            float streakScale = runtime != null ? Mathf.Max(0.1f, 1f + runtime.ActiveHitStreakDamagePct(Time.time)) : 1f;
            float phoenixScale = player.PhoenixDamageScale;

            return player.AttackPower
                * Mathf.Max(0f, weapon.damageMultiplier)
                * levelScale
                * crowdScale
                * streakScale
                * phoenixScale
                * extraMultiplier;
        }

        /// <summary>
        /// 结算一次直接武器命中：元素附加拆分、触发系数、击退、破甲、暴击、TakeDamage 与命中经验。
        /// </summary>
        public static bool ApplyDirectHit(
            EnemyAI enemy,
            float rawDamage,
            GameObject source,
            Vector2 hitPoint,
            WeaponConfig weapon,
            WeaponRuntime runtime,
            Vector2 knockbackDir,
            float knockbackScale = 1f,
            bool forceKnockbackWhenZeroChance = false)
        {
            if (enemy == null || !enemy.IsAlive) return false;

            var player = PlayerController.Instance;
            var talents = TalentState.Current;
            float triggerFactor = ComputeTriggerFactor(weapon);
            float now = Time.time;
            float finalDamage = runtime != null
                ? rawDamage * runtime.ComputeTargetDamageMultiplier(enemy, now)
                : rawDamage;

            var info = DamageInfo.Create(finalDamage, source, hitPoint);

            if (talents != null)
            {
                talents.ComputePortions(enemy, out float fp, out float fip, out float pp, out float ep);

                info.FrostPortion = fp;
                info.FirePortion = fip;
                info.PoisonPortion = pp;
                info.ElectricPortion = ep;
            }

            info.TriggerFactor = triggerFactor;

            if (weapon != null && weapon.knockbackForce > 0f)
            {
                bool shouldKnock = (forceKnockbackWhenZeroChance && weapon.knockbackChance <= 0f)
                    || (weapon.knockbackChance > 0f && Random.value < weapon.knockbackChance * triggerFactor);

                if (shouldKnock)
                {
                    info.KnockbackDirection = knockbackDir.sqrMagnitude > 0.0001f
                        ? knockbackDir.normalized
                        : Vector2.right;
                    info.KnockbackForce = weapon.knockbackForce * knockbackScale;
                }
            }

            TryApplyArmorBreak(ref info, weapon, triggerFactor);

            float critChance = Mathf.Clamp01(CurrentCritChance + (runtime != null ? runtime.CritChanceBonus : 0f));
            if (critChance > 0f && Random.value < critChance)
            {
                info.IsCritical = true;
            }

            enemy.TakeDamage(info);
            runtime?.ReportHit(now);
            GrantHitXp(runtime, player);

            return true;
        }

        /// <summary>
        /// 结算一次武器持续伤害（毒潭等 DoT）：不吃暴击/击退，但保留触发系数、破甲与命中经验。
        /// </summary>
        public static bool ApplyDotHit(
            EnemyAI enemy,
            float rawDamage,
            GameObject source,
            Vector2 hitPoint,
            ElementType element,
            WeaponRuntime runtime)
        {
            if (enemy == null || !enemy.IsAlive) return false;

            var player = PlayerController.Instance;
            var weapon = runtime != null ? runtime.Effective : null;
            float triggerFactor = ComputeTriggerFactor(weapon);
            float now = Time.time;
            float finalDamage = runtime != null
                ? rawDamage * runtime.ComputeTargetDamageMultiplier(enemy, now)
                : rawDamage;

            var info = DamageInfo.Create(finalDamage, source, hitPoint);
            info.IsDot = true;
            info.Element = element;
            info.TriggerFactor = triggerFactor;

            TryApplyArmorBreak(ref info, weapon, triggerFactor);

            enemy.TakeDamage(info);
            runtime?.ReportHit(now);
            GrantHitXp(runtime, player);

            return true;
        }

        private static void TryApplyArmorBreak(ref DamageInfo info, WeaponConfig weapon, float triggerFactor)
        {
            if (weapon == null || weapon.armorBreakChance <= 0f) return;

            if (Random.value < weapon.armorBreakChance * triggerFactor)
            {
                info.ArmorPierce = weapon.armorBreakValue;
                info.ArmorPierceDuration = 3f;
            }
        }

        private static void GrantHitXp(WeaponRuntime runtime, PlayerController player)
        {
            if (runtime == null || player == null) return;

            float xp = runtime.XpPerHit;
            if (xp > 0f) player.AddExperience(xp);
        }
    }
}
