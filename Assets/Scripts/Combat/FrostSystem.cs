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
        private static readonly List<EnemyAI> deathSpreadBuffer = new List<EnemyAI>(32);
        private static readonly List<EnemyAI> auraBuffer = new List<EnemyAI>(64);

        private static Vector2 lastTrailPosition;
        private static float nextSlowAuraTime;
        private static float nextSilenceAuraTime;

        private static TalentState Talents => TalentState.Current;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic() => Clear();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void BindLifecycle() => RunLifecycle.RegisterReset(Clear);

        public static void Clear()
        {
            buffer.Clear();
            deathSpreadBuffer.Clear();
            auraBuffer.Clear();
            lastTrailPosition = Vector2.zero;
            nextSlowAuraTime = 0f;
            nextSilenceAuraTime = 0f;
        }

        /// <summary>武器命中时调用：决定这次命中要不要附加寒冷</summary>
        public static void OnWeaponHit(EnemyAI target, in DamageInfo info)
        {
            if (target == null || !target.IsAlive) return;

            var talents = Talents;

            if (talents == null || !talents.HasFrostCore) return;

            var status = target.Status;
            float now = Time.time;

            if (status.IsFrozen(now) || now < status.NextColdAllowedTime) return;

            float extraStackChance = talents.FrostExtraStackChance;
            if (status.IsOnFrostGround(now))
            {
                extraStackChance = Mathf.Clamp01(extraStackChance + talents.FrostGroundExtraStackChance);
            }

            if (!ElementalHelper.TryRollProc(
                    in info, talents.ColdChance, extraStackChance, now,
                    ref status.NextColdAllowedTime, talents.ColdInternalCooldown,
                    out int stacks, checkCooldown: false))
            {
                return;
            }

            AddCold(target, stacks, true);
        }

        /// <summary>
        /// 施加寒冷。
        /// </summary>
        /// <param name="canFreeze">是否允许叠满触发冻结（分支 1-4 满级时扩散的寒冷也可以）</param>
        /// <param name="ignoreCooldown">是否忽略寒冷内置 CD（冰 4-4 主动回注用）</param>
        public static void AddCold(EnemyAI target, int stacks, bool canFreeze, bool ignoreCooldown = false)
        {
            if (target == null || !target.IsAlive || stacks <= 0) return;

            var talents = Talents;

            if (talents == null || !talents.HasFrostCore) return;

            var status = target.Status;
            float now = Time.time;

            // 已冻结的敌人不再叠寒冷（避免刚解冻就被立刻再冻）
            if (status.IsFrozen(now)) return;

            if (!ignoreCooldown && now < status.NextColdAllowedTime) return;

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

            // 冻结时长 = (基础 + 冰霜地面满级加成) × 敌人的控制抗性缩放，再受全局上限兜底
            float baseFreeze = talents.FreezeDuration
                + (status.IsOnFrostGround(now) ? talents.FrostGroundFreezeDurationBonus : 0f);
            float duration = baseFreeze * target.Config.ControlDurationScale;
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

            // 冰 2-2 满级：施加沉默时同时施加 1 层寒冷（已冻结目标在 AddCold 内部安全返回，不会递归）
            if (talents != null && talents.SilenceAppliesCold)
            {
                AddCold(target, 1, true);
            }
        }

        /// <summary>施加额外减速（兼容外部调用，实际逻辑归属 EnemyStatus）。</summary>
        public static void ApplySlow(EnemyAI target, float slow, float duration)
        {
            if (target == null || !target.IsAlive) return;

            target.Status.ApplySlow(slow, duration);
        }

        /// <summary>
        /// 冰 4-4：冻结中的敌人被攻击时，立刻结束冻结并补上一层寒冷。
        /// </summary>
        public static void TryBreakFreezeOnHit(EnemyAI target, TalentState talents)
        {
            if (target == null || !target.IsAlive || talents == null) return;

            int stacks = talents.FreezeBreakStacks;
            if (stacks <= 0) return;

            var status = target.Status;
            if (!status.IsFrozen(Time.time)) return;

            // 提前结束冻结：触发冻结结束结算（冰爆/扩散）并清空寒冷层数，避免立即二次满层重冻
            status.FreezeUntil = 0f;
            status.FreezeEndHandled = true;
            status.ColdStacks = 0;
            status.ColdExpireTime = 0f;

            OnFreezeEnd(target);

            if (!target.IsAlive) return;

            Vfx.FreezeShatter(target.Position, Mathf.Max(0.5f, target.Radius * 2f));

            AddCold(target, stacks, true, ignoreCooldown: true);
        }

        /// <summary>
        /// 玩家侧冰霜光环与地面（霜径 3-2 / 寒潮 3-3 / 静默领域 2-4）。
        /// </summary>
        public static void TickPlayerAuras(PlayerController player)
        {
            if (player == null || !player.IsAlive) return;

            var talents = player.Talents;
            if (talents == null) return;

            float now = Time.time;
            Vector2 self = player.Position;

            // ── 3-2 霜径 ──
            float trailDuration = talents.FrostTrailDuration;
            if (trailDuration > 0f)
            {
                // 每走 0.6 米留一片，避免每帧都生成把池抽干
                if ((self - lastTrailPosition).sqrMagnitude > 0.36f)
                {
                    lastTrailPosition = self;
                    SpawnFrostGroundAt(self, 0.5f, trailDuration, talents.FrostTrailSlow);
                }
            }

            // ── 3-3 寒潮（周期性减速光环）──
            float slowInterval = talents.SlowAuraInterval;
            if (slowInterval > 0f)
            {
                if (nextSlowAuraTime <= 0f) nextSlowAuraTime = now + slowInterval;
                else if (now >= nextSlowAuraTime)
                {
                    nextSlowAuraTime = now + slowInterval;
                    ApplyAura(self, talents.SlowAuraRadius, talents.ColdSlow, silence: 0f);
                }
            }

            // ── 2-4 静默领域（周期性沉默光环）──
            float silenceInterval = talents.SilenceAuraInterval;
            if (silenceInterval > 0f)
            {
                if (nextSilenceAuraTime <= 0f) nextSilenceAuraTime = now + silenceInterval;
                else if (now >= nextSilenceAuraTime)
                {
                    nextSilenceAuraTime = now + silenceInterval;
                    ApplyAura(self, talents.SilenceAuraRadius, slow: 0f, silence: talents.SilenceAuraDuration);
                }
            }
        }

        private static void ApplyAura(Vector2 center, float radius, float slow, float silence)
        {
            if (radius <= 0f) return;

            EnemyAI.CollectInRadius(center, radius, auraBuffer);
            if (auraBuffer.Count == 0) return;

            for (int i = 0; i < auraBuffer.Count; i++)
            {
                var e = auraBuffer[i];
                if (e == null || !e.IsAlive) continue;

                if (slow > 0f) e.Status.ApplySlow(slow, 0.6f);
                if (silence > 0f) ApplySilence(e, silence);
            }

            if (silence > 0f) Vfx.SilenceRing(center, radius);
            else Vfx.SlowRing(center, radius);
        }

        /// <summary>霜甲分支 5-1（RetaliateCold）：玩家被击中时对攻击者施加寒冷。</summary>
        public static void Retaliate(PlayerController player, GameObject source)
        {
            if (player == null || source == null || player.Talents == null) return;

            int stacks = player.Talents.RetaliateColdStacks;
            if (stacks <= 0) return;

            // 伤害来源可能是敌人本体、敌弹、地刺；无 EnemyAI 时退回 4 米内最近敌人
            var attacker = source.GetComponentInParent<EnemyAI>();
            if (attacker == null || !attacker.IsAlive)
            {
                attacker = EnemyAI.FindNearest(player.Position, 4f);
                if (attacker == null) return;
            }

            AddCold(attacker, stacks, true);
        }

        /// <summary>
        /// 冰 1-4：冻结敌人死亡时，向周围施加寒冷。
        /// 表：1 级半径 2.0 / 2 层；满级再 +20% 范围。
        /// </summary>
        public static void SpreadOnDeath(EnemyAI target, float radius, int stacks)
        {
            if (target == null || radius <= 0f || stacks <= 0) return;

            EnemyAI.CollectInRadius(target.Position, radius, deathSpreadBuffer);

            for (int i = 0; i < deathSpreadBuffer.Count; i++)
            {
                var e = deathSpreadBuffer[i];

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
            double maxHealth = target.MaxHealth;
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

            if (rankRatio > 0f)
            {
                double explosionDamage = maxHealth * rankRatio;

                // 冰爆不吃防御力（Element = Frost），但受元素抗性与玩家元素增伤影响
                target.TakeFrostDamage(explosionDamage, null);

                Vfx.FreezeShatter(position, Mathf.Max(0.6f, bodySize));
            }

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
                    if (otherRatio <= 0f) continue;

                    other.TakeFrostDamage(other.MaxHealth * otherRatio * 0.5d, null);
                }
            }
        }

        private static float ResolveExplosionRatio(TalentState talents, EnemyConfig cfg, float baseRatio)
        {
            if (cfg == null) return baseRatio;

            return talents.FreezeExplosionRatioFor(cfg.rank);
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
