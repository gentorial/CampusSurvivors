using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 火焰系统：燃烧叠层 / 易伤 / 爆炸引爆 / 余烬。
    ///
    /// ════════════════════════════════════════════════════════════
    /// 【和 FrostSystem 的分工】
    ///  两个系统结构对称（都是「命中 → 上状态 → 状态自己推进」），
    ///  但**互不依赖**：同一个敌人可以同时被冻住和烧起来，
    ///  这是文档第 9 节「多流派可同时存在」的要求。
    ///  所以没有任何一方去清除另一方的状态。
    ///
    /// 【本类的职责】
    ///  1. 命中时按触发率点燃烧（带内置 CD）
    ///  2. 每帧推进所有燃烧目标的跳伤、余烬衰减
    ///  3. 叠满 / 暴击时触发爆炸
    ///  4. 计算「燃烧易伤 + 余烬易伤」，供伤害管线查询
    ///
    /// 【为什么推进放在一个静态类里，而不是每个敌人自己 Tick】
    ///  每个敌人自己 Tick 也能跑，但「谁在烧」这个列表就必须维护两份。
    ///  这里用一个统一列表推进，回收/死亡只需要从一处移除，
    ///  不会出现"敌人回池了但状态还在跳伤"这种幽灵伤害。
    /// ════════════════════════════════════════════════════════════
    /// </summary>
    public static class FireSystem
    {
        /// <summary>正在燃烧或有余烬的敌人（含复用快照缓冲，每帧零分配）</summary>
        private static readonly ActiveTargetTracker burning = new ActiveTargetTracker(64);

        /// <summary>爆炸连锁按深度隔离的复用缓冲（最多连锁 1 层：depth 0 / 1），零分配</summary>
        private static readonly List<EnemyAI>[] explodeScratch =
        {
            new List<EnemyAI>(64),
            new List<EnemyAI>(64),
        };

        /// <summary>死亡扩散复用缓冲，零分配</summary>
        private static readonly List<EnemyAI> deathSpreadScratch = new List<EnemyAI>(32);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic() => Clear();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void BindLifecycle() => RunLifecycle.RegisterReset(Clear);

        // ════════════════════════════════════════════════════
        //  每帧推进
        // ════════════════════════════════════════════════════

        /// <summary>由 ElementalCombat.Tick 每帧调用一次</summary>
        public static void Tick(float dt)
        {
            if (burning.Count == 0) return;

            float now = Time.time;

            // 复用快照缓冲：防止同步连杀（电球/火焰爆炸）缩表导致下标越界，同时零 GC
            var snapshot = burning.BeginSnapshot();

            for (int i = 0; i < snapshot.Count; i++)
            {
                var enemy = snapshot[i];

                if (enemy == null || !enemy.IsAlive)
                {
                    burning.Remove(enemy);
                    continue;
                }

                TickTarget(enemy, now, dt);
            }
        }

        private static void TickTarget(EnemyAI enemy, float now, float dt)
        {
            var status = enemy.Status;
            var talents = TalentState.Current;

            // ── 余烬衰减与持续灼烧（火 2-1）──
            if (status.EmberStacks > 0)
            {
                if (now >= status.EmberExpireTime)
                {
                    status.EmberStacks = 0;
                    status.EmberExpireTime = 0f;
                }
                else if (talents != null && talents.GetRank(TalentEffect.EmberDps) > 0 && dt > 0f)
                {
                    float emberDmg = status.EmberStacks * talents.EmberDps * dt;
                    if (emberDmg > 0f) enemy.TakeElementalDamage(emberDmg, null, ElementType.Fire);
                    if (!enemy.IsAlive) return;
                }
            }

            // ── 燃烧跳伤 ──
            if (!status.Burn.IsBurning)
            {
                // 既没火也没余烬：从列表里摘掉
                if (status.EmberStacks <= 0) Remove(enemy);

                return;
            }

            float damage = status.Burn.Tick(now, dt, out int expired);

            if (damage > 0f)
            {
                // 交由 TakeElementalDamage 统一做单次元素抗性与无敌/承伤倍率结算
                enemy.TakeElementalDamage(damage, null, ElementType.Fire);
            }

            // ── 燃烧层熄灭 → 留下余烬（分支 3-1）──
            if (expired > 0 && talents != null && talents.HasEmber)
            {
                AddEmbers(enemy, expired, now);
            }

            if (!status.Burn.IsBurning && status.EmberStacks <= 0) Remove(enemy);
        }

        // ════════════════════════════════════════════════════
        //  点燃 / 余烬
        // ════════════════════════════════════════════════════

        /// <summary>
        /// 命中时尝试点火。
        /// 返回是否成功点了新的一层。
        /// </summary>
        public static bool TryIgnite(EnemyAI target, DamageInfo info, float extraChanceBonus = 0f)
        {
            if (target == null || !target.IsAlive) return false;

            var talents = TalentState.Current;

            if (talents == null || !talents.HasFireCore) return false;

            var caster = PlayerController.Instance;
            float baseChance = talents.BurnChance + extraChanceBonus;

            // 凤凰 5-3 满级：自燃状态下点燃概率提升
            if (caster != null && caster.IsBurningState)
            {
                baseChance += talents.BurningStateBurnChance;
            }

            // 分支 1-3：有概率额外叠一层（同时兼容新旧两种枚举）
            float extra = Mathf.Max(talents.BurnExtraStackChance, talents.FireExtraStackChance);
            float now = Time.time;

            if (!ElementalHelper.TryRollProc(
                    in info, baseChance, extra, now,
                    ref target.Status.NextBurnAllowedTime, talents.BurnInternalCooldown,
                    out int add))
            {
                return false;
            }

            return AddBurn(target, add, talents, now);
        }

        /// <summary>直接加燃烧层（爆炸扩散、重新点燃都走这里）</summary>
        public static bool AddBurn(EnemyAI target, int stacks, TalentState talents, float now)
        {
            if (target == null || !target.IsAlive || stacks <= 0) return false;

            if (talents == null) talents = TalentState.Current;

            if (talents == null || !talents.HasFireCore) return false;

            var status = target.Status;

            // 每层伤害在点火时固化：攻伤 × 每层基础值 × 各种增伤
            float perSecond = BuildLayerDamage(target, talents);

            float duration = talents.BurnDurationSeconds;

            int maxStacks = talents.BurnMaxStacks;

            bool added = false;

            for (int i = 0; i < stacks; i++)
            {
                if (status.Burn.Add(duration, perSecond, now, maxStacks)) added = true;
            }

            if (!Register(target)) return added;

            return added;
        }

        /// <summary>计算一层燃烧的每秒伤害（点火时固化）</summary>
        private static float BuildLayerDamage(EnemyAI target, TalentState talents)
        {
            var player = PlayerController.Instance;

            float attack = player != null ? player.AttackPower : 10f;

            // 燃烧每秒伤害 = 基础 × (1 + 燃烧/余烬百分比) + 固定加成
            float baseDot = talents.BurnDamagePerSecond;

            // 3-1：每三层余烬使燃烧伤害 +2（旧版逻辑保留，毒/火均不冲突）
            int embers = target != null ? target.Status.EmberStacks : 0;

            if (talents.HasEmber && embers >= 3)
            {
                baseDot += 2f * (embers / 3);
            }

            // 4-1 / 4-4：燃烧与余烬伤害（百分比 + 固定）
            baseDot = baseDot * (1f + talents.BurnEmberDamagePct) + talents.BurnEmberFlat;

            // 2-2：余烬易伤放大燃烧本身
            float emberAmp = 1f + talents.EmberVulnerability(embers);

            // 攻击力轻量挂钩：让伤害随玩家成长，但不至于让基础值变装饰
            float attackScale = 1f + Mathf.Max(0f, attack - 10f) * 0.02f;

            return Mathf.Max(0.5f, baseDot * emberAmp * attackScale);
        }

        /// <summary>加余烬（分支 3-1：燃烧层熄灭各留一层余烬）</summary>
        public static void AddEmbers(EnemyAI target, int count, float now)
        {
            if (target == null || !target.IsAlive || count <= 0) return;

            var talents = TalentState.Current;

            if (talents == null || !talents.HasEmber) return;

            var status = target.Status;

            int max = talents.EmberMaxStacks;

            if (max <= 0) return;

            int before = status.EmberStacks;

            status.EmberStacks = Mathf.Min(max, status.EmberStacks + count);

            status.EmberExpireTime = now + talents.EmberDuration;

            // 分支 3-4：余烬满层后，每次叠加余烬造成 层数×燃烧层数×比例 的伤害
            if (talents.HasEmberBurst && status.EmberStacks >= max && before >= max)
            {
                int burnLayers = status.Burn.Count;

                if (burnLayers > 0)
                {
                    float damage = status.EmberStacks * burnLayers * talents.EmberBurstRatio;

                    if (damage > 0f)
                    {
                        target.TakeElementalDamage(damage, null, ElementType.Fire);
                    }
                }
            }

            Register(target);
        }

        /// <summary>
        /// 受到火伤时按概率叠余烬（分支 3-3）。
        /// </summary>
        public static void OnFireHit(EnemyAI target)
        {
            if (target == null || !target.IsAlive) return;

            var talents = TalentState.Current;

            if (talents == null || !talents.HasEmber) return;

            float chance = talents.EmberOnFireHitChance;

            if (chance <= 0f || Random.value > chance) return;

            AddEmbers(target, 1, Time.time);
        }

        /// <summary>
        /// 火 2-3「重燃」：火焰伤害命中带余烬的敌人时，
        /// 按概率消耗 1 层余烬并重新点燃 1 层燃烧。
        ///
        /// 这条把「燃烧 → 余烬 → 再燃烧」串成循环，
        /// 是余烬流的核心回血机制。内置 CD 用状态里的 NextEmberRelightTime。
        /// </summary>
        public static void TryRelight(EnemyAI target)
        {
            if (target == null || !target.IsAlive) return;

            var talents = TalentState.Current;

            if (talents == null || !talents.HasFireCore) return;

            var status = target.Status;

            if (status.EmberStacks <= 0) return;

            float chance = talents.EmberOnFireHitChance;

            if (chance <= 0f) return;

            float now = Time.time;

            if (now < status.NextEmberRelightTime) return;

            if (Random.value > chance) return;

            status.NextEmberRelightTime = now + 0.5f;

            // 消耗 1 层余烬
            status.EmberStacks = Mathf.Max(0, status.EmberStacks - 1);

            // 重新点燃燃烧（满级 +1 层）
            int layers = 1 + (talents.IsEffectMaxed(TalentEffect.EmberOnFireHit) ? 1 : 0);

            AddBurn(target, layers, talents, now);

            Vfx.EmberRelight(target.Position, Mathf.Max(0.4f, target.Radius * 2f));
        }

        // ════════════════════════════════════════════════════
        //  爆炸（分支 2）
        // ════════════════════════════════════════════════════

        /// <summary>
        /// 尝试引爆：燃烧层数达标就炸。
        /// 由武器命中时调用（叠满 / 暴击触发，文档第 1 节「需节点或暴击触发」）。
        /// </summary>
        public static void TryExplode(EnemyAI target, bool forceByCrit)
        {
            if (target == null || !target.IsAlive) return;

            var talents = TalentState.Current;

            if (talents == null || !talents.HasIgniteExplosion) return;

            var status = target.Status;

            int threshold = talents.ExplosionStackThreshold;

            if (!forceByCrit && status.Burn.Count < threshold) return;
            if (status.Burn.Count <= 0) return;

            float now = Time.time;

            if (now < status.NextExplosionTime) return;

            status.NextExplosionTime = now + talents.ExplosionCooldown;

            Explode(target, talents, now, 0);
        }

        /// <summary>真正执行爆炸（depth 严格限制最多连锁 1 层，防止无限递归）</summary>
        private static void Explode(EnemyAI target, TalentState talents, float now, int depth)
        {
            var status = target.Status;

            var player = PlayerController.Instance;

            float attack = player != null ? player.AttackPower : 10f;

            // 2-4：消耗燃烧并一次性结算它们的剩余伤害
            float consumedDamage = 0f;

            if (talents.ExplosionConsumesBurn)
            {
                int consume = Mathf.Max(0, status.Burn.Count - 0);   // 2-4 时全部消耗

                if (consume > 0)
                {
                    float remaining = status.Burn.ConsumeLayers(consume, out _);

                    consumedDamage = remaining * talents.ExplosionConsumeRatio;
                }
            }
            else
            {
                // 3-1：引爆消耗（全部）燃烧；满级保留 1 层
                int consume = status.Burn.Count;

                status.Burn.ConsumeLayers(consume, out _);

                if (talents.ExplosionKeepsOneLayer)
                {
                    AddBurn(target, 1, talents, now);
                }
            }

            // 主伤害：基础物理 × 倍率（新表 3-1 是 0.5 / 0.75 / 1.0 倍武器基础物理），
            // 再叠加 3-2 的爆炸伤害加成与 3-4 结算的剩余燃烧伤害。
            float baseDamage = attack * talents.ExplosionDamageRatio
                               * (1f + talents.ExplosionDamageBonus)
                               + consumedDamage;

            if (baseDamage > 0f)
            {
                ApplyExplosionDamage(target, baseDamage, talents);
            }

            // 视觉：橙色冲击波
            // 走统一特效层，后期换美术只需拖图
            Vfx.FireBurst(target.Position, Mathf.Max(1f, target.Radius * 2f));

            // 2-3：对范围内敌人施加燃烧
            int spreadStacks = talents.ExplosionSpreadBurnStacks;

            if (spreadStacks > 0)
            {
                float scale = Mathf.Max(1f, talents.ExplosionSpreadScale) * talents.ExplosionRadiusScale;

                float radius = Mathf.Max(0.5f, target.Radius * 2f * scale);

                // 按递归深度使用独立复用缓冲，连锁二次爆炸不会覆盖外层列表
                var victims = explodeScratch[Mathf.Clamp(depth, 0, explodeScratch.Length - 1)];

                EnemyAI.CollectInRadius(target.Position, radius, victims);

                for (int i = 0; i < victims.Count; i++)
                {
                    var v = victims[i];

                    if (v == null || !v.IsAlive) continue;

                    AddBurn(v, spreadStacks, talents, now);

                    // 2-3 满级：爆炸施加的燃烧可触发二次爆炸（严格限 depth < 1）
                    if (depth < 1 && talents.ExplosionCanChain && v != target)
                    {
                        if (v.Status.Burn.Count >= talents.ExplosionStackThreshold
                            && now >= v.Status.NextExplosionTime)
                        {
                            v.Status.NextExplosionTime = now + talents.ExplosionCooldown;

                            Explode(v, talents, now, depth + 1);
                        }
                    }
                }
            }

            // 2-1 满级：爆炸后给目标 3 秒燃烧易伤
            if (talents.ExplosionVulnerability > 0f)
            {
                status.BonusVulnerability.ApplyMax(talents.ExplosionVulnerability, 3f, now);
            }
        }

        private static void ApplyExplosionDamage(EnemyAI target, float amount, TalentState talents)
        {
            if (amount > 0f)
            {
                target.TakeElementalDamage(amount, null, ElementType.Fire);

                OnFireHit(target);
            }
        }

        // ════════════════════════════════════════════════════
        //  易伤查询（伤害管线用）
        // ════════════════════════════════════════════════════

        /// <summary>
        /// 目标当前受到的总易伤倍率（1.0 = 无加成）。
        ///
        /// 文档第 9 节：燃烧易伤与余烬易伤可叠加，但总上限 +25%。
        /// 这个函数被每次伤害结算调用，所以必须是纯计算、零分配。
        /// </summary>
        public static float VulnerabilityMultiplier(EnemyAI target)
        {
            if (target == null) return 1f;

            var talents = TalentState.Current;

            if (talents == null || !talents.HasFireCore) return 1f;

            var status = target.Status;

            float total = 0f;

            // 燃烧易伤（含火 4-3 BurnVulnerabilityBonus）
            int burnStacks = status.Burn.Count;

            if (burnStacks > 0)
            {
                total += talents.BurnVulnerability(burnStacks) + talents.BurnVulnerabilityBonus;
            }

            // 余烬易伤
            int embers = status.EmberStacks;

            if (embers > 0) total += talents.EmberVulnerability(embers);

            // 2-1 满级的爆炸易伤
            total += status.BonusVulnerability.Active(Time.time);

            // 总上限
            var tree = talents.FireTreePublic;

            float cap = tree != null ? tree.totalVulnerabilityCap : 0.25f;

            return 1f + Mathf.Clamp(total, 0f, cap);
        }

        /// <summary>目标是否在燃烧（分支 3-2 回血判定用）</summary>
        public static bool IsBurning(EnemyAI target)
        {
            return target != null && target.Status.Burn.IsBurning;
        }

        // ════════════════════════════════════════════════════
        //  列表维护
        // ════════════════════════════════════════════════════

        private static bool Register(EnemyAI enemy) => burning.Add(enemy);

        private static void Remove(EnemyAI enemy) => burning.Remove(enemy);

        /// <summary>
        /// 火 1-4：燃烧敌人死亡时，把剩余层数的一半传播给周围。
        /// 表：1 级半径 2.0 → 2.5 → 3.0（半径按 rankValues 存）。
        /// </summary>
        public static void SpreadOnDeath(EnemyAI enemy, float radius)
        {
            if (enemy == null || radius <= 0f) return;

            var talents = TalentState.Current;

            if (talents == null || !talents.HasFireCore) return;

            int stacks = Mathf.FloorToInt(enemy.Status.Burn.Count * 0.5f);

            if (stacks <= 0) return;

            EnemyAI.CollectInRadius(enemy.Position, radius, deathSpreadScratch);

            float now = Time.time;

            for (int i = 0; i < deathSpreadScratch.Count; i++)
            {
                var e = deathSpreadScratch[i];

                if (e == null || !e.IsAlive || e == enemy) continue;

                AddBurn(e, stacks, talents, now);
            }

            Vfx.FireBurst(enemy.Position, radius);
        }

        /// <summary>目标被回收/死亡时清理（避免幽灵伤害）</summary>
        public static void OnTargetGone(EnemyAI enemy) => burning.Remove(enemy);

        /// <summary>重开一局时清空</summary>
        public static void Clear()
        {
            burning.Clear();
            explodeScratch[0].Clear();
            explodeScratch[1].Clear();
            deathSpreadScratch.Clear();
        }

        /// <summary>当前正在燃烧的目标数（调试用）</summary>
        public static int ActiveCount => burning.Count;
    }
}
