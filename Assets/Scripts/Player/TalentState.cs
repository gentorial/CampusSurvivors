using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 玩家当前的天赋进度 + 由天赋推导出的最终数值。
    ///
    /// ════════════════════════════════════════════════════════════
    /// 【职责边界】
    ///  这层只做两件事：
    ///   1. 记录每个节点点到了几级
    ///   2. 把所有「点了几级」翻译成战斗系统要用的最终数值
    ///
    ///  战斗系统（武器、状态、伤害）只读这里的属性，
    ///  不关心节点叫什么、在哪条分支 —— 这样加节点不用改战斗代码。
    ///
    /// 【等级是「当前总加成」而不是「每次累加」】
    ///  表里 1-1 写的是 1 级 +5% / 2 级 +10% / 3 级 +15%，
    ///  意思是「达到这一级时的总加成」，不是「每级 +5%」。
    ///  所以取值是 rankValues[rank-1]，不是累加。
    /// ════════════════════════════════════════════════════════════
    /// </summary>
    public sealed class TalentState
    {
        /// <summary>本地玩家的天赋状态（战斗系统直接读它）</summary>
        public static TalentState Current;

        private TalentTreeConfig fallbackTree;

        /// <summary>已装备的全部核心树（均为运行时深拷贝，永不改写磁盘上的共享 .asset）</summary>
        private readonly List<TalentTreeConfig> trees = new List<TalentTreeConfig>(3);

        /// <summary>节点 id → 等级（id 跨树唯一）</summary>
        private readonly Dictionary<string, int> ranks = new Dictionary<string, int>();

        /// <summary>节点 id → 运行时节点（便于外部传入原始资产节点时按 id 映射到已折叠副本）</summary>
        private readonly Dictionary<string, TalentNode> byId = new Dictionary<string, TalentNode>();

        /// <summary>效果种类 → 运行时节点（同一效果只会有一个节点）</summary>
        private readonly Dictionary<TalentEffect, TalentNode> byEffect = new Dictionary<TalentEffect, TalentNode>();

        public TalentState(TalentTreeConfig tree)
        {
            if (tree != null && AddTree(tree))
            {
                fallbackTree = trees[trees.Count - 1];
            }
        }

        /// <summary>释放运行时克隆的 TalentTreeConfig 副本，避免退出/重开泄漏 ScriptableObject。</summary>
        public void Dispose()
        {
            for (int i = 0; i < trees.Count; i++)
            {
                if (trees[i] == null) continue;

                if (Application.isPlaying) UnityEngine.Object.Destroy(trees[i]);
                else UnityEngine.Object.DestroyImmediate(trees[i]);
            }

            trees.Clear();
            ranks.Clear();
            byId.Clear();
            byEffect.Clear();
            fallbackTree = null;
        }

        public TalentTreeConfig Tree => GetTree(TalentCore.Frost) ?? fallbackTree;

        private TalentTreeConfig FrostTree => GetTree(TalentCore.Frost) ?? fallbackTree;

        /// <summary>所有已装备的核心树</summary>
        public IReadOnlyList<TalentTreeConfig> Trees => trees;

        /// <summary>某类核心是否已装备</summary>
        public bool HasCore(TalentCore core)
        {
            for (int i = 0; i < trees.Count; i++)
            {
                if (trees[i] != null && trees[i].coreType == core) return true;
            }

            return false;
        }

        /// <summary>取某类核心的树</summary>
        public TalentTreeConfig GetTree(TalentCore core)
        {
            for (int i = 0; i < trees.Count; i++)
            {
                if (trees[i] != null && trees[i].coreType == core) return trees[i];
            }

            return null;
        }

        /// <summary>常规模式最多同时装备几个元素核心。</summary>
        public const int MaxCores = 3;

        /// <summary>无尽模式解锁第 4 个元素核心上限。</summary>
        public const int EndlessMaxCores = 4;

        /// <summary>当前生效的元素核心上限（常规 3，无尽 4）。</summary>
        public static int EffectiveMaxCores => RunDirector.IsEndlessMode ? EndlessMaxCores : MaxCores;

        /// <summary>
        /// 把节点压成 2 级：保留 1 级与满级两档
        /// （rankValues 3 档 → [1级值, 满级值]，extraValues 同理；
        ///  FreezeExplosion 的 extraValues 按阶位索引，保留完整数组）。
        /// </summary>
        public static void CollapseRanksToTwo(TalentTreeConfig tree)
        {
            if (tree == null || tree.nodes == null) return;

            for (int i = 0; i < tree.nodes.Length; i++)
            {
                var n = tree.nodes[i];

                if (n == null) continue;

                if (n.rankValues != null && n.rankValues.Length > 2)
                {
                    float first = n.rankValues[0];
                    float top = n.rankValues[n.rankValues.Length - 1];

                    n.rankValues = new[] { first, top };
                }

                if (n.extraValues != null && n.extraValues.Length > 2 && n.effect != TalentEffect.FreezeExplosion)
                {
                    float firstE = n.extraValues[0];
                    float topE = n.extraValues[n.extraValues.Length - 1];

                    n.extraValues = new[] { firstE, topE };
                }
            }
        }

        /// <summary>
        /// 克隆一棵 TalentTreeConfig（含独立 nodes / TalentNode / rankValues / extraValues 数组）
        /// 并执行 2 级折叠，确保磁盘上的共享 .asset 永不被原地篡改。
        /// </summary>
        private static TalentTreeConfig CloneTreeForRuntime(TalentTreeConfig source)
        {
            var clone = UnityEngine.Object.Instantiate(source);
            clone.name = source.name + "(Runtime)";
            clone.hideFlags = HideFlags.HideAndDontSave;

            if (source.nodes != null)
            {
                var copied = new TalentNode[source.nodes.Length];

                for (int i = 0; i < source.nodes.Length; i++)
                {
                    var src = source.nodes[i];
                    if (src == null) continue;

                    copied[i] = new TalentNode
                    {
                        id = src.id,
                        displayName = src.displayName,
                        branchName = src.branchName,
                        branchTag = src.branchTag,
                        branchIndex = src.branchIndex,
                        tier = src.tier,
                        effect = src.effect,
                        description = src.description,
                        icon = src.icon,
                        rankValues = src.rankValues != null ? (float[])src.rankValues.Clone() : null,
                        extraValues = src.extraValues != null ? (float[])src.extraValues.Clone() : null,
                        maxRankValue = src.maxRankValue,
                        maxRankDescription = src.maxRankDescription,
                    };
                }

                clone.nodes = copied;
            }

            CollapseRanksToTwo(clone);
            return clone;
        }

        /// <summary>调试：一次性装齐四种元素核心（绕过 MaxCores 上限，只给录素材用）。</summary>
        public void DebugGrantAllCores(
            TalentTreeConfig frost, TalentTreeConfig fire, TalentTreeConfig poison, TalentTreeConfig electric)
        {
            AddTreeInternal(frost, enforceCap: false);
            AddTreeInternal(fire, enforceCap: false);
            AddTreeInternal(poison, enforceCap: false);
            AddTreeInternal(electric, enforceCap: false);
        }

        /// <summary>追加一个核心树（先克隆再折叠为 2 级，不改写原始 ScriptableObject 资产）。</summary>
        public bool AddTree(TalentTreeConfig newTree) => AddTreeInternal(newTree, enforceCap: true);

        private bool AddTreeInternal(TalentTreeConfig source, bool enforceCap)
        {
            if (source == null) return false;
            if (enforceCap && trees.Count >= EffectiveMaxCores) return false;

            for (int i = 0; i < trees.Count; i++)
            {
                if (trees[i] != null && (trees[i] == source || trees[i].coreType == source.coreType))
                {
                    return false;
                }
            }

            var runtimeTree = CloneTreeForRuntime(source);
            trees.Add(runtimeTree);

            if (runtimeTree.nodes != null)
            {
                for (int i = 0; i < runtimeTree.nodes.Length; i++)
                {
                    var node = runtimeTree.nodes[i];
                    if (node == null || string.IsNullOrEmpty(node.id)) continue;

                    byId[node.id] = node;
                    if (!byEffect.ContainsKey(node.effect)) byEffect[node.effect] = node;
                }
            }

            return true;
        }

        // ════════════════════════════════════════════════════
        //  等级 / 解锁
        // ════════════════════════════════════════════════════

        public int GetRank(TalentNode node)
        {
            if (node == null || string.IsNullOrEmpty(node.id)) return 0;

            return ranks.TryGetValue(node.id, out int r) ? r : 0;
        }

        public int GetRank(string nodeId)
        {
            if (string.IsNullOrEmpty(nodeId)) return 0;

            return ranks.TryGetValue(nodeId, out int r) ? r : 0;
        }

        public int GetRank(TalentEffect effect)
        {
            return byEffect.TryGetValue(effect, out var node) ? GetRank(node) : 0;
        }

        public TalentNode NodeOf(TalentEffect effect)
        {
            return byEffect.TryGetValue(effect, out var node) ? node : null;
        }

        public bool IsMaxed(TalentNode node)
        {
            if (node == null) return false;

            // 若外部传入未折叠的原始资产节点，按 id 映射到已折叠的运行时节点计算 MaxRank
            var resolved = !string.IsNullOrEmpty(node.id) && byId.TryGetValue(node.id, out var rt)
                ? rt
                : node;

            return GetRank(resolved) >= resolved.MaxRank;
        }

        /// <summary>
        /// 节点是否已解锁。
        ///
        /// 规则（设计文档第 2 节）：
        ///   根节点解锁所有分支的第 1 层；
        ///   同分支第 N-1 层达到 1 级 → 解锁第 N 层。
        /// </summary>
        public bool IsUnlocked(TalentNode node)
        {
            if (node == null) return false;

            if (node.tier <= 1) return true;

            // 找同分支中严格低于当前层的最高前置层（兼容 1→3 跳过第 2 层的精简树结构）
            TalentNode prev = null;
            int bestTier = int.MinValue;

            var owner = treeOf(node);

            if (owner == null || owner.nodes == null) return false;

            for (int i = 0; i < owner.nodes.Length; i++)
            {
                var n = owner.nodes[i];

                if (n == null) continue;
                if (n.branchIndex != node.branchIndex) continue;
                if (n.tier >= node.tier) continue;

                if (n.tier > bestTier)
                {
                    bestTier = n.tier;
                    prev = n;
                }
            }

            return prev == null || GetRank(prev) >= 1;
        }

        /// <summary>这个节点属于哪棵树（多核心并存时要按树找上一层）</summary>
        private TalentTreeConfig treeOf(TalentNode node)        {
            if (node == null) return null;

            for (int t = 0; t < trees.Count; t++)
            {
                var tr = trees[t];

                if (tr == null || tr.nodes == null) continue;

                for (int i = 0; i < tr.nodes.Length; i++)
                {
                    if (tr.nodes[i] != null && tr.nodes[i].id == node.id) return tr;
                }
            }

            return fallbackTree;
        }

        /// <summary>节点所属的树（公开版，UI 要读分支名和机制标签）</summary>
        public TalentTreeConfig TreeOfNode(TalentNode node) => treeOf(node);

        /// <summary>节点所属分支的机制标签，例如「沉默控制 · 对沉默增伤」。</summary>
        public string BranchTagOfNode(TalentNode node)
        {
            var ownerTree = treeOf(node);

            if (ownerTree == null || node == null) return "";

            return ownerTree.BranchTagOf(node.branchIndex);
        }

        /// <summary>能不能再点一级</summary>
        public bool CanInvest(TalentNode node)
        {
            return node != null && IsUnlocked(node) && !IsMaxed(node);
        }

        /// <summary>点一级，返回是否成功</summary>
        public bool Invest(TalentNode node)
        {
            if (!CanInvest(node)) return false;

            ranks[node.id] = GetRank(node) + 1;

            return true;
        }

        /// <summary>一次投 2 级（够到 2 级上限就只投 1 级）。</summary>
        public void InvestTwice(TalentNode node)
        {
            Invest(node);
            Invest(node);
        }

        /// <summary>所有「已解锁且未满级」的节点 —— 三选一从这里面抽（跨全部核心树）</summary>
        public List<TalentNode> PickableNodes()
        {
            var list = new List<TalentNode>();

            for (int t = 0; t < trees.Count; t++)
            {
                var tr = trees[t];

                if (tr == null || tr.nodes == null) continue;

                for (int i = 0; i < tr.nodes.Length; i++)
                {
                    var n = tr.nodes[i];

                    if (n != null && CanInvest(n)) list.Add(n);
                }
            }

            return list;
        }

        /// <summary>节点总投入等级，用于 HUD 显示</summary>
        public int TotalRanks
        {
            get
            {
                int sum = 0;

                foreach (var kv in ranks) sum += kv.Value;

                return sum;
            }
        }

        // ════════════════════════════════════════════════════
        //  取值辅助
        // ════════════════════════════════════════════════════

        /// <summary>某效果的当前数值（0 级返回 0）</summary>
        public float V(TalentEffect effect)
        {
            var node = NodeOf(effect);

            if (node == null) return 0f;

            int rank = GetRank(node);

            return rank <= 0 ? 0f : node.ValueAt(rank);
        }

        /// <summary>某效果的第二数值（复合效果：半径/层数/减速等）</summary>
        public float E(TalentEffect effect)
        {
            var node = NodeOf(effect);

            if (node == null) return 0f;

            int rank = GetRank(node);

            return rank <= 0 ? 0f : node.ExtraAt(rank);
        }

        /// <summary>某效果的满级额外数值（未满级返回 0）</summary>
        public float VMax(TalentEffect effect)
        {
            var node = NodeOf(effect);

            if (node == null) return 0f;
            if (!IsMaxed(node)) return 0f;

            return node.maxRankValue;
        }

        public bool IsEffectMaxed(TalentEffect effect)
        {
            var node = NodeOf(effect);

            return node != null && IsMaxed(node);
        }

        // ════════════════════════════════════════════════════
        //  根节点 + 派生数值
        // ════════════════════════════════════════════════════

        /// <summary>冰霜核心是否已装备</summary>
        public bool HasFrostCore => GetTree(TalentCore.Frost) != null;

        /// <summary>
        /// 冰元素附加比例。
        /// 没装冰霜核心时必须是 0 —— 否则只装了火焰核心的玩家
        /// 会莫名其妙打出冰伤，还触发不了任何冰霜天赋。
        /// </summary>
        public float FrostConvertRatio
        {
            get
            {
                var ft = GetTree(TalentCore.Frost);

                return ft != null ? Mathf.Clamp01(ft.frostConvertRatio) : 0f;
            }
        }

        /// <summary>寒冷触发率：根节点 + 分支 1-1 + 3-1 满级额外（未装冰核时必须为 0）</summary>
        public float ColdChance
        {
            get
            {
                var ft = FrostTree;
                if (ft == null) return 0f;

                // 【平衡】冰霜：触发更频繁（概率 ×1.6）
                float chance = (ft.baseColdChance + V(TalentEffect.ColdChance)) * 1.6f;

                var slowNode = NodeOf(TalentEffect.ColdSlowBoost);

                if (slowNode != null && IsMaxed(slowNode))
                {
                    // 设计文档：3-1 满级额外效果 = 触发率 +10%
                    chance += 0.10f;
                }

                return Mathf.Clamp01(chance);
            }
        }

        /// <summary>寒冷内置 CD：根节点 - 1-1 满级额外</summary>
        public float ColdInternalCooldown
        {
            get
            {
                var ft = FrostTree;
                float cd = ft != null ? ft.coldInternalCooldown : 0.3f;

                return Mathf.Max(0.05f, cd - VMax(TalentEffect.ColdChance)) * 0.7f;   // 【平衡】冰霜内置 CD -30%
            }
        }

        /// <summary>寒冷持续：根节点 + 1-3</summary>
        public float ColdDuration => (FrostTree != null ? FrostTree.coldDuration : 2f) + V(TalentEffect.ColdDuration);

        /// <summary>寒冷减速：根节点 + 3-1 + 1-3 满级</summary>
        public float ColdSlow
        {
            get
            {
                var ft = FrostTree;
                float slow = (ft != null ? ft.coldSlow : 0.2f) + V(TalentEffect.ColdSlowBoost);

                slow += VMax(TalentEffect.ColdDuration);   // 1-3 满级：寒冷减速 +10%

                return Mathf.Clamp(slow, 0f, 0.9f);
            }
        }

        public int ColdMaxStacks => FrostTree != null ? Mathf.Max(1, FrostTree.coldMaxStacks) : 4;

        /// <summary>冻结时长（受上限约束）</summary>
        public float FreezeDuration
        {
            get
            {
                var ft = FrostTree;
                float cap = ft != null ? ft.freezeDurationCap : 2.5f;

                return Mathf.Clamp(ft != null ? ft.freezeDuration : 1.2f, 0f, cap);
            }
        }

        /// <summary>冻结时附加的沉默时长（分支 1-2）。0 = 不沉默</summary>
        public float SilenceOnFreeze
        {
            get
            {
                var ft = FrostTree;
                float cap = ft != null ? ft.silenceDurationCap : 2f;

                return Mathf.Clamp(V(TalentEffect.SilenceOnFreeze), 0f, cap);
            }
        }

        /// <summary>冻结结束后对周围扩散寒冷的半径。0 = 无</summary>
        public float FreezeSpreadRadius => V(TalentEffect.FreezeSpread);

        /// <summary>扩散的寒冷层数</summary>
        public int FreezeSpreadStacks => Mathf.RoundToInt(E(TalentEffect.FreezeSpread));

        /// <summary>扩散的寒冷能否触发冻结与沉默（1-4 满级）</summary>
        public bool SpreadCanFreeze => IsEffectMaxed(TalentEffect.FreezeSpread);

        /// <summary>对冻结目标的伤害加成</summary>
        public float DamageVsFrozen => V(TalentEffect.DamageVsFrozen);

        /// <summary>对冻结目标的暴击伤害额外加成（2-1 满级）</summary>
        public float CritDamageVsFrozen => VMax(TalentEffect.DamageVsFrozen);

        /// <summary>冻结目标死亡时的经验经验加成</summary>
        public float RewardOnFrozenKill => V(TalentEffect.XpOnFrozenKill);

        /// <summary>冻结目标死亡时的固定经验/经验（2-2 满级）</summary>
        public bool FlatRewardOnFrozenKill => IsEffectMaxed(TalentEffect.XpOnFrozenKill);

        /// <summary>每层寒冷提供的冰伤加成</summary>
        public float DamagePerColdStack => V(TalentEffect.DamagePerColdStack);

        /// <summary>冻结目标的元素抗性削减（2-3 满级）</summary>
        public float FrozenElementResistReduction => VMax(TalentEffect.DamagePerColdStack);

        /// <summary>冻结结束时爆炸：占目标最大生命的比例。0 = 无</summary>
        public float FreezeExplosionRatio => V(TalentEffect.FreezeExplosion);

        /// <summary>爆炸范围是否变成敌人体积的 120%（2-4 满级）</summary>
        public bool ExplosionScalesWithSize => IsEffectMaxed(TalentEffect.FreezeExplosion);

        /// <summary>击杀冻结敌人回复的生命</summary>
        public float HealOnFrozenKill => V(TalentEffect.HealOnFrozenKill);

        /// <summary>击杀冻结敌人回血的内置 CD（满级缩短至 0.5s）</summary>
        public float HealOnFrozenKillCooldown =>
            IsEffectMaxed(TalentEffect.HealOnFrozenKill) ? 0.5f : 1f;

        /// <summary>分支 3-2：行走留下的冰霜地面持续与减速</summary>
        public float FrostTrailDuration => V(TalentEffect.FrostTrail);

        /// <summary>分支 3-2：地面的减速幅度</summary>
        public float FrostTrailSlow => E(TalentEffect.FrostTrail);

        /// <summary>分支 3-4：冻结时留下地面的半径系数。0 = 无</summary>
        public float FreezeGroundScale => V(TalentEffect.FreezeGround);

        /// <summary>分支 3-4：冻结结束后地面残留时间</summary>
        public float FreezeGroundLinger => E(TalentEffect.FreezeGround);

        /// <summary>分支 4-1：被击中时对攻击者施加的寒冷层数</summary>
        public int RetaliateColdStacks => Mathf.RoundToInt(V(TalentEffect.RetaliateCold));

        /// <summary>
        /// 分支 4-1：额外护甲。
        /// 满级额外给护甲 —— 走 d/(d+100) 减伤曲线，10 点护甲约等于 9% 减伤，
        /// 不叠加到无敌，只是让"挨打"这件事本身没那么致命。
        /// </summary>
        public float RetaliateArmor => IsEffectMaxed(TalentEffect.RetaliateCold) ? E(TalentEffect.RetaliateCold) : 0f;

        /// <summary>分支 4-2：护盾最大吸收量（0 表示没有护盾）</summary>
        public float ShieldCapacity => V(TalentEffect.IceShield);

        /// <summary>分支 4-2：护盾重新生成的间隔</summary>
        public float ShieldRechargeInterval => E(TalentEffect.IceShield);

        /// <summary>分支 4-2：护盾能否再生（满级才再生）</summary>
        public bool ShieldRecharges => IsEffectMaxed(TalentEffect.IceShield) && ShieldRechargeInterval > 0f;

        /// <summary>分支 4-3：护盾破裂时对周围的寒冷层数</summary>
        public int ShieldBurstColdStacks => Mathf.RoundToInt(V(TalentEffect.ShieldBurst));

        /// <summary>分支 4-3：护盾破裂时的范围伤害比例（相对攻击力）</summary>
        public float ShieldBurstDamageRatio => E(TalentEffect.ShieldBurst);

        /// <summary>分支 4-3：护盾破裂范围半径</summary>
        public float ShieldBurstRadius => FrostTree != null ? FrostTree.shieldBurstRadius : 2.2f;

        // ════════════════════════════════════════════════════
        //  火焰核心（文档：火焰核心天赋树设计）
        // ════════════════════════════════════════════════════

        private TalentTreeConfig FireTree => GetTree(TalentCore.Fire);

        /// <summary>火焰树的公开访问器（FireSystem 读 bossFireCap / 上限等参数）</summary>
        public TalentTreeConfig FireTreePublic => FireTree;

        // ════════════════════════════════════════════════════
        //  剧毒核心（《元素核心.xlsx》毒）
        // ════════════════════════════════════════════════════

        private TalentTreeConfig PoisonTree => GetTree(TalentCore.Poison);

        public bool HasPoisonCore => PoisonTree != null;

        public float PoisonConvertRatio => PoisonTree != null
            ? Mathf.Clamp01(PoisonTree.poisonConvertRatio)
            : 0f;

        /// <summary>中毒触发率：根 15% + 1-1</summary>
        public float PoisonChance
        {
            get
            {
                var t = PoisonTree;

                if (t == null) return 0f;

                return Mathf.Clamp01(t.basePoisonChance + V(TalentEffect.PoisonChance));
            }
        }

        /// <summary>中毒内置 CD：根 0.3s，1-1 满级 -0.05s</summary>
        public float PoisonInternalCooldown
        {
            get
            {
                var t = PoisonTree;

                if (t == null) return 0f;

                float cd = t.poisonInternalCooldown;

                if (IsEffectMaxed(TalentEffect.PoisonChance)) cd -= 0.05f;

                return Mathf.Max(0.05f, cd);
            }
        }

        /// <summary>中毒持续：根 4s + 1-2</summary>
        public float PoisonDurationSeconds
        {
            get
            {
                var t = PoisonTree;

                if (t == null) return 0f;

                return Mathf.Max(0.5f, t.poisonDuration + V(TalentEffect.PoisonDuration));
            }
        }

        /// <summary>每层中毒每秒伤害：根 1.5，1-2 满级 +20%</summary>
        public float PoisonDps
        {
            get
            {
                var t = PoisonTree;

                if (t == null) return 0f;

                float dps = t.poisonDamagePerSecond;

                if (IsEffectMaxed(TalentEffect.PoisonDuration)) dps *= 1.2f;

                // 【平衡】毒伤 ×1.3
                return Mathf.Max(0f, dps) * 1.3f;
            }
        }

        /// <summary>中毒叠层上限：根 5 + 满级加成</summary>
        public int PoisonMaxStacks
        {
            get
            {
                var t = PoisonTree;

                if (t == null) return 0;

                int max = t.poisonMaxStacks;

                if (IsEffectMaxed(TalentEffect.PoisonExtraStack)) max += 1;

                if (IsEffectMaxed(TalentEffect.PoisonSpreadRadius)) max += 1;

                if (IsEffectMaxed(TalentEffect.PoisonSpreadVuln)) max += 1;

                return Mathf.Max(1, max);
            }
        }

        /// <summary>中毒额外叠层率：1-3</summary>
        public float PoisonExtraStackChance => Mathf.Clamp01(V(TalentEffect.PoisonExtraStack));

        /// <summary>1-4：叠满时消耗层数（0 = 未点）</summary>
        public int PoisonOverflowConsume
        {
            get
            {
                int rank = GetRank(TalentEffect.PoisonOverflowSpread);

                if (rank <= 0) return 0;

                return IsEffectMaxed(TalentEffect.PoisonOverflowSpread) ? 3 : 2;
            }
        }

        /// <summary>1-4：叠满传播半径</summary>
        public float PoisonOverflowRadius => GetRank(TalentEffect.PoisonOverflowSpread) > 0
            ? V(TalentEffect.PoisonOverflowSpread)
            : 0f;

        /// <summary>2-1：死亡传播半径（0 = 未点）</summary>
        public float PoisonDeathSpreadRadiusFinal
        {
            get
            {
                if (GetRank(TalentEffect.PoisonDeathSpread) <= 0) return 0f;

                float radius = V(TalentEffect.PoisonDeathSpread);

                // 2-2 是百分比放大
                radius *= 1f + V(TalentEffect.PoisonSpreadRadius);

                return Mathf.Max(0.5f, radius);
            }
        }

        /// <summary>2-1 满级：传播层数 +1</summary>
        public int PoisonDeathSpreadBonus => IsEffectMaxed(TalentEffect.PoisonDeathSpread) ? 1 : 0;

        /// <summary>2-3：传播时降低元素抗性</summary>
        // 【平衡】传播削抗 ×1.5
        public float PoisonSpreadResistDown => V(TalentEffect.PoisonSpreadResist) * 1.5f;

        /// <summary>2-4：传播时每层毒的易伤</summary>
        public float PoisonSpreadVulnPerStack => V(TalentEffect.PoisonSpreadVuln);

        /// <summary>3-1：中毒目标降防</summary>
        public float PoisonDefenseDown
        {
            get
            {
                float v = V(TalentEffect.PoisonDefenseDown);

                if (v <= 0f) return 0f;

                // 【平衡】中毒削防 ×1.5
                return (v + (IsEffectMaxed(TalentEffect.PoisonDefenseDown) ? 2f : 0f)) * 1.5f;
            }
        }

        /// <summary>3-2：中毒目标元素抗性下降</summary>
        // 【平衡】中毒削抗 ×1.5
        public float PoisonResistDown => V(TalentEffect.PoisonResistDown) * 1.5f;

        /// <summary>3-3：中毒目标受到的状态伤害加成</summary>
        public float PoisonStatusDamageBonus
        {
            get
            {
                float v = V(TalentEffect.PoisonStatusDamage);

                return v + (IsEffectMaxed(TalentEffect.PoisonStatusDamage) ? 0.05f : 0f);
            }
        }

        /// <summary>3-4：对中毒目标的所有元素附加加成</summary>
        public float PoisonElementConvert => V(TalentEffect.PoisonElementConvert);

        /// <summary>4-1：受状态伤害时传播中毒的概率</summary>
        public float PoisonStatusSpreadChance => Mathf.Clamp01(V(TalentEffect.PoisonStatusSpread));

        /// <summary>4-1：传播内置 CD</summary>
        public float PoisonStatusSpreadCooldown
        {
            get
            {
                int rank = GetRank(TalentEffect.PoisonStatusSpread);

                if (rank <= 0) return 0f;

                return IsEffectMaxed(TalentEffect.PoisonStatusSpread) ? 0.3f : rank == 2 ? 0.4f : 0.5f;
            }
        }

        /// <summary>4-1 满级：传播层数 +1</summary>
        public int PoisonStatusSpreadStacks => IsEffectMaxed(TalentEffect.PoisonStatusSpread) ? 2 : 1;

        /// <summary>4-2：连锁传播次数（0 = 未点；2 级折叠后 1 级=1，满级=3）</summary>
        public int PoisonChainCount => Mathf.RoundToInt(V(TalentEffect.PoisonChainSpread));

        /// <summary>4-2 满级：传播半径 +0.5</summary>
        public float PoisonChainRadiusBonus => IsEffectMaxed(TalentEffect.PoisonChainSpread) ? 0.5f : 0f;

        /// <summary>4-3：被传播目标减益档位 0-3（2 级满级映射为 3 档）</summary>
        public int PoisonSpreadDebuffTier
        {
            get
            {
                int r = GetRank(TalentEffect.PoisonSpreadDebuff);
                if (r <= 0) return 0;
                return IsEffectMaxed(TalentEffect.PoisonSpreadDebuff) ? 3 : r;
            }
        }

        /// <summary>4-3 / 4-4 减益持续</summary>
        public float PoisonDebuffDuration
        {
            get
            {
                float d = 2f;

                if (IsEffectMaxed(TalentEffect.PoisonSpreadDebuff)) d += 1f;

                if (IsEffectMaxed(TalentEffect.PoisonDeathDebuffSpread)) d += 1f;

                return d;
            }
        }

        /// <summary>4-4：死亡传播减益半径（0 = 未点）</summary>
        public float PoisonDeathDebuffRadius => V(TalentEffect.PoisonDeathDebuffSpread);

        // ════════════════════════════════════════════════════
        //  冰 / 火 新表补充
        // ════════════════════════════════════════════════════

        /// <summary>冰 1-3：寒冷额外叠层率</summary>
        public float FrostExtraStackChance
        {
            get
            {
                var t = GetTree(TalentCore.Frost);

                float baseV = t != null ? t.baseExtraStackChance : 0f;

                return Mathf.Clamp01(baseV + V(TalentEffect.FrostExtraStack));
            }
        }

        /// <summary>冰 1-4：冻结敌人死亡扩散半径（0 = 未点）</summary>
        public float FrostDeathSpreadRadius
        {
            get
            {
                if (GetRank(TalentEffect.FrostDeathSpread) <= 0) return 0f;

                float r = V(TalentEffect.FrostDeathSpread);

                return r * (1f + (IsEffectMaxed(TalentEffect.FrostDeathSpread) ? 0.2f : 0f));
            }
        }

        /// <summary>冰 1-4：扩散层数</summary>
        public int FrostDeathSpreadStacks => Mathf.RoundToInt(E(TalentEffect.FrostDeathSpread));

        /// <summary>
        /// 冰 4-3 的分档额外值：
        /// extraValues = { 0, 精英比例, BOSS比例 }
        /// </summary>
        public float FreezeExplosionExtra(int index)
        {
            var node = NodeOf(TalentEffect.FreezeExplosion);

            if (node == null || node.extraValues == null) return 0f;

            if (index < 0 || index >= node.extraValues.Length) return 0f;

            return GetRank(node) > 0 ? node.extraValues[index] : 0f;
        }

        /// <summary>
        /// 冰 4-3 按敌人阶位与节点等级查询冰爆最大生命百分比：
        ///   · 普通怪：rankValues（1 级 30% / 满级 35%）
        ///   · 精英怪：extraValues（1 级 0% / 旧 2 级 15% / 满级 20%）
        ///   · BOSS：满级 maxRankValue（5%），未满级 0%
        /// </summary>
        public float FreezeExplosionRatioFor(EnemyRank rank)
        {
            var node = NodeOf(TalentEffect.FreezeExplosion);
            if (node == null) return 0f;

            int r = GetRank(node);
            if (r <= 0) return 0f;

            if (rank == EnemyRank.Boss)
            {
                return IsMaxed(node) ? (node.maxRankValue > 0f ? node.maxRankValue : 0.05f) : 0f;
            }

            if (rank == EnemyRank.Elite)
            {
                if (node.extraValues == null || node.extraValues.Length == 0) return 0f;
                if (IsMaxed(node)) return node.extraValues[node.extraValues.Length - 1];
                return node.extraValues[Mathf.Clamp(r - 1, 0, node.extraValues.Length - 1)];
            }

            return node.ValueAt(r);
        }

        /// <summary>冰 2-2（静默分析）：对沉默目标的冰元素状态固定增伤</summary>
        public float SilenceStatusDamageBonus => V(TalentEffect.SilenceStatusDamage);

        /// <summary>冰 2-2 满级：施加沉默时同时施加 1 层寒冷</summary>
        public bool SilenceAppliesCold => IsEffectMaxed(TalentEffect.SilenceStatusDamage);

        /// <summary>冰 3-4（蜜罐标记）：冰霜地面上敌人的寒冷额外叠层率</summary>
        public float FrostGroundExtraStackChance => Mathf.Clamp01(V(TalentEffect.FrostGroundExtraStack));

        /// <summary>冰 3-4 满级：冰霜地面上敌人的冻结时长加成（+0.5s）</summary>
        public float FrostGroundFreezeDurationBonus => VMax(TalentEffect.FrostGroundExtraStack);

        /// <summary>冰 2-3：对沉默目标的冰元素附加比例</summary>
        public float SilenceFrostConvert => V(TalentEffect.SilenceFrostConvert);

        /// <summary>冰 2-4：沉默光环间隔（0 = 未点）</summary>
        public float SilenceAuraInterval => V(TalentEffect.SilenceAura);

        /// <summary>冰 2-4：沉默光环半径</summary>
        public float SilenceAuraRadius => E(TalentEffect.SilenceAura);

        /// <summary>冰 2-4：沉默时长（满级 +0.5）</summary>
        public float SilenceAuraDuration => E(TalentEffect.SilenceAura) > 0f
            ? 0.5f * Mathf.Max(1, GetRank(TalentEffect.SilenceAura)) + (IsEffectMaxed(TalentEffect.SilenceAura) ? 0.5f : 0f)
            : 0f;

        /// <summary>冰 3-3：减速光环间隔（0 = 未点）</summary>
        public float SlowAuraInterval => V(TalentEffect.SlowAura);

        /// <summary>冰 3-3：减速光环半径</summary>
        public float SlowAuraRadius => E(TalentEffect.SlowAura);

        /// <summary>冰 4-2：对寒冷目标的冰元素附加比例</summary>
        public float ColdFrostConvert => V(TalentEffect.ColdFrostConvert);

        /// <summary>冰 4-4：冻结受击破冰层数（0 = 未点）</summary>
        public int FreezeBreakStacks => Mathf.RoundToInt(V(TalentEffect.FreezeBreakOnHit));

        /// <summary>火 1-3：燃烧额外叠层率</summary>
        public float FireExtraStackChance
        {
            get
            {
                var t = FireTree;

                float baseV = t != null ? t.baseExtraStackChance : 0f;

                return Mathf.Clamp01(baseV + V(TalentEffect.FireExtraStack));
            }
        }

        /// <summary>火 1-4：燃烧死亡传播半径（0 = 未点）</summary>
        public float BurnDeathSpreadRadius => V(TalentEffect.BurnDeathSpread);

        /// <summary>火 2-1：余烬每层每秒伤害（默认 1）</summary>
        public float EmberDps
        {
            get
            {
                float v = V(TalentEffect.EmberDps);

                return v > 0f ? 1f + v : 1f;
            }
        }

        /// <summary>火 2-4：对带余烬目标的火元素附加比例</summary>
        public float EmberFireConvert => V(TalentEffect.EmberFireConvert);

        /// <summary>火 3-2：爆炸伤害加成</summary>
        public float ExplosionDamageBonus => V(TalentEffect.ExplosionDamage);

        /// <summary>火 3-1 满级：引爆后保留 1 层燃烧</summary>
        public bool ExplosionKeepsOneLayer => IsEffectMaxed(TalentEffect.IgniteExplosion);

        /// <summary>火 3-2 满级：爆炸范围 +30%</summary>
        public float ExplosionRadiusScale => IsEffectMaxed(TalentEffect.ExplosionDamage) ? 1.3f : 1f;

        /// <summary>火 4-1：燃烧与余烬伤害百分比</summary>
        public float BurnEmberDamagePct => V(TalentEffect.BurnEmberDamage);

        /// <summary>火 4-2：对燃烧目标的火元素附加比例</summary>
        public float BurnTargetFireConvert => V(TalentEffect.BurnTargetFireConvert);

        /// <summary>火 4-3：燃烧易伤</summary>
        public float BurnVulnerabilityBonus => V(TalentEffect.BurnVulnerability);

        /// <summary>火 4-4：燃烧与余烬固定伤害</summary>
        public float BurnEmberFlat => V(TalentEffect.BurnEmberFlat);

        // ════════════════════════════════════════════════════
        //  雷电核心（《元素核心 (1).xlsx》电）
        // ════════════════════════════════════════════════════

        private TalentTreeConfig ElectricTree => GetTree(TalentCore.Electric);

        public TalentTreeConfig ElectricTreePublic => ElectricTree;

        public bool HasElectricCore => ElectricTree != null;

        public float ElectricConvertRatio => ElectricTree != null
            ? Mathf.Clamp01(ElectricTree.electricConvertRatio)
            : 0f;

        /// <summary>感电触发率：根 20% + 1-1</summary>
        public float ShockChance
        {
            get
            {
                var t = ElectricTree;

                if (t == null) return 0f;

                // 【平衡】感电触发概率 ×1.6
                return Mathf.Clamp01((t.baseShockChance + V(TalentEffect.ShockChance)) * 1.6f);
            }
        }

        /// <summary>感电持续：根 3s + 1-2</summary>
        public float ShockDurationSeconds
        {
            get
            {
                var t = ElectricTree;

                if (t == null) return 0f;

                return Mathf.Max(0.5f, t.shockDuration + V(TalentEffect.ShockDuration));
            }
        }

        /// <summary>感电叠层上限：根 4 + 1-3 / 2-4 满级</summary>
        public int ShockMaxStacks
        {
            get
            {
                var t = ElectricTree;

                if (t == null) return 0;

                int max = t.shockMaxStacks;

                if (IsEffectMaxed(TalentEffect.ShockExtraStack)) max += 1;

                if (IsEffectMaxed(TalentEffect.ChainDamageVsShocked)) max += 1;

                return Mathf.Max(1, max);
            }
        }

        /// <summary>感电额外叠层率：1-3</summary>
        public float ShockExtraStackChance => Mathf.Clamp01(V(TalentEffect.ShockExtraStack));

        /// <summary>
        /// 每层感电使目标受到的雷元素附加提升。
        /// 根节点 3% + 1-4（1/2/3%），1-2 满级再 +1%。
        /// </summary>
        public float ShockAmplifyPerStack
        {
            get
            {
                var t = ElectricTree;

                if (t == null) return 0f;

                float per = 0.03f + V(TalentEffect.ShockAmplifyPerStack);

                if (IsEffectMaxed(TalentEffect.ShockDuration)) per += 0.01f;

                return per;
            }
        }

        /// <summary>连锁半径：根 1.5，2-3 改为 2.0/2.5/3.0</summary>
        public float ChainRadius
        {
            get
            {
                var t = ElectricTree;

                float radius = t != null ? t.shockChainRadius : 1.5f;

                float v = V(TalentEffect.ChainRadius);

                if (v > 0f) radius = v;

                // 2-1 满级：连锁范围 +20%
                if (IsEffectMaxed(TalentEffect.ChainDamageRatio)) radius *= 1.2f;

                return Mathf.Max(0.5f, radius);
            }
        }

        /// <summary>连锁初始伤害比例：根 30% + 2-1</summary>
        public float ChainDamageRatio
        {
            get
            {
                var t = ElectricTree;

                float baseR = t != null ? t.shockChainRatio : 0.3f;

                return Mathf.Max(0f, baseR + V(TalentEffect.ChainDamageRatio));
            }
        }

        /// <summary>连锁每跳递减：20%，2-2 满级降为 15%</summary>
        public float ChainFalloff
        {
            get
            {
                var t = ElectricTree;

                float f = t != null ? t.shockChainFalloff : 0.2f;

                return IsEffectMaxed(TalentEffect.ChainExtraJumps) ? 0.15f : f;
            }
        }

        /// <summary>连锁内置 CD：根 0.3s，1-1 满级 -0.05s</summary>
        public float ChainCooldown
        {
            get
            {
                var t = ElectricTree;

                float cd = t != null ? t.shockChainCooldown : 0.3f;

                if (IsEffectMaxed(TalentEffect.ShockChance)) cd -= 0.05f;

                return Mathf.Max(0.05f, cd);
            }
        }

        /// <summary>
        /// 连锁总跳跃次数 = 1 + floor(感电层数 × 每层增量)
        ///
        /// 每层增量来自 2-2：0.5 / 0.75 / 1.0（未点为 0）。
        /// 基础 1 跳来自根节点（「跳跃 1 次」）。
        /// </summary>
        public int ChainJumps(int shockedStacks)
        {
            if (shockedStacks <= 0) return 1;

            float perStack = V(TalentEffect.ChainExtraJumps);

            if (perStack <= 0f) return 1;

            return 1 + Mathf.FloorToInt(shockedStacks * perStack);
        }

        /// <summary>对感电目标的连锁伤害加成：2-4</summary>
        public float ChainDamageVsShockedBonus => V(TalentEffect.ChainDamageVsShocked);

        // ── 电球 ──

        /// <summary>满充能所需点数：根 7，3-4 每级 -1（最低 1）</summary>
        public int OrbChargeMax
        {
            get
            {
                var t = ElectricTree;

                int max = t != null ? t.orbChargeMax : 7;

                max -= Mathf.RoundToInt(V(TalentEffect.OrbChargeReduction));

                return Mathf.Max(1, max);
            }
        }

        /// <summary>电球基础伤害比例：根 40% + 4-1，3-1 满级再 +10%</summary>
        public float OrbDamageRatio
        {
            get
            {
                var t = ElectricTree;

                float ratio = t != null ? t.orbBaseDamageRatio : 0.4f;

                ratio += V(TalentEffect.OrbDamageRatio);

                if (IsEffectMaxed(TalentEffect.OrbChargeOnKillChance)) ratio += 0.10f;

                return Mathf.Max(0f, ratio);
            }
        }

        /// <summary>电球弹射次数：根 3，4-1 满级 +1</summary>
        public int OrbBounces
        {
            get
            {
                var t = ElectricTree;

                int n = t != null ? t.orbBounces : 3;

                if (IsEffectMaxed(TalentEffect.OrbDamageRatio)) n += 1;

                return Mathf.Max(1, n);
            }
        }

        /// <summary>电球每跳递减：根 15%</summary>
        public float OrbBounceFalloff => ElectricTree != null ? ElectricTree.orbBounceFalloff : 0.15f;

        /// <summary>满充能额外发射数：4-2</summary>
        public int OrbExtraShots => Mathf.RoundToInt(V(TalentEffect.OrbExtraShots));

        /// <summary>电球对普通/精英的打断：根 0.1s + 4-3</summary>
        public float OrbInterrupt
        {
            get
            {
                var t = ElectricTree;

                float baseV = t != null ? t.orbInterrupt : 0.1f;

                return baseV + V(TalentEffect.OrbInterrupt);
            }
        }

        /// <summary>打断内置 CD：根 1.0s，4-3 满级 -0.3s</summary>
        public float OrbInterruptCooldown
        {
            get
            {
                var t = ElectricTree;

                float cd = t != null ? t.orbInterruptCooldown : 1f;

                if (IsEffectMaxed(TalentEffect.OrbInterrupt)) cd -= 0.3f;

                return Mathf.Max(0.1f, cd);
            }
        }

        /// <summary>电球释放基础 CD（表里没给，默认 1.0s；3-2 满级 -0.3s）</summary>
        public float OrbReleaseCooldown
        {
            get
            {
                var t = ElectricTree;

                float cd = t != null ? t.orbReleaseCooldown : 1f;

                if (IsEffectMaxed(TalentEffect.OrbChargeFromDeath)) cd -= 0.3f;

                return Mathf.Max(0.2f, cd);
            }
        }

        /// <summary>电球对感电目标的伤害加成：4-4</summary>
        public float OrbDamageVsShocked => V(TalentEffect.OrbDamageVsShocked);

        public float OrbChargeOnKillChance => Mathf.Clamp01(V(TalentEffect.OrbChargeOnKillChance));

        public float OrbChargeFromDeathChance => Mathf.Clamp01(V(TalentEffect.OrbChargeFromDeath));

        public float OrbChargeOnChainChance => Mathf.Clamp01(V(TalentEffect.OrbChargeOnChain));

        /// <summary>3-3 内置 CD（1.0s，满级 -0.3s）</summary>
        public float OrbChargeOnChainCooldown => IsEffectMaxed(TalentEffect.OrbChargeOnChain) ? 0.7f : 1f;

        /// <summary>4-4 满级：电球击杀感电目标时返还充能</summary>
        public bool OrbRefundOnShockedKill => IsEffectMaxed(TalentEffect.OrbDamageVsShocked);

        /// <summary>
        /// 计算对某个目标时的三段元素附加比例（含条件加成）。
        ///
        /// 【为什么集中在这里】
        ///  「对沉默目标冰附加 +24%」「对燃烧目标火附加 +24%」这类加成
        ///  取决于目标当前状态，每次命中都要重算。
        ///  如果散落在 Projectile / MeleeSweep 两处，很容易漏掉一路 ——
        ///  那就变成"近战吃得到、子弹吃不到"的隐性偏差。
        /// </summary>
        public void ComputePortions(
            EnemyAI target, out float frost, out float fire, out float poison, out float electric)
        {
            frost = FrostConvertRatio;
            fire = FireConvertRatio;
            poison = PoisonConvertRatio;
            electric = ElectricConvertRatio;

            if (target == null) return;

            var status = target.Status;

            float now = Time.time;

            // ── 冰：对沉默 / 寒冷目标 ──
            if (status.IsSilenced(now)) frost += SilenceFrostConvert;

            if (status.ColdStacks > 0 || status.IsFrozen(now)) frost += ColdFrostConvert;

            // ── 火：对燃烧 / 带余烬目标 ──
            if (status.IsBurning) fire += BurnTargetFireConvert;

            if (status.EmberStacks > 0) fire += EmberFireConvert;

            // ── 毒 3-4：对中毒目标全元素附加 ──
            float all = PoisonElementConvert;

            if (status.IsPoisoned) { frost += all; fire += all; poison += all; electric += all; }

            // ── 电：每层感电提升目标受到的雷元素附加（根 + 1-4 + 1-2 满级）──
            //  注意这是"目标受到的雷附加提高"，等价于提高我们的雷附加比例，
            //  因为它直接放大这次命中里雷元素那一段。
            if (status.ShockStacks > 0) electric += ShockAmplifyPerStack * status.ShockStacks;

            frost = Mathf.Clamp01(frost);
            fire = Mathf.Clamp01(fire);
            poison = Mathf.Clamp01(poison);
            electric = Mathf.Clamp01(electric);
        }

        /// <summary>火焰核心是否已装备</summary>
        public bool HasFireCore => FireTree != null;

        /// <summary>火元素附加比例：根节点 35%，随火焰核心等级不会自己变</summary>
        public float FireConvertRatio => FireTree != null ? FireTree.fireConvertRatio : 0f;

        /// <summary>
        /// 燃烧触发率：根节点 25% + 1-1 + 1-2 满级额外 +15%。
        /// 内置 CD 由 BurnInternalCooldown 单独控制。
        /// </summary>
        public float BurnChance
        {
            get
            {
                var ft = FireTree;

                if (ft == null) return 0f;

                float chance = ft.baseBurnChance + V(TalentEffect.BurnChance);

                // 1-2 满级额外：燃烧触发率 +15%
                if (IsEffectMaxed(TalentEffect.BurnDuration)) chance += 0.15f;

                // 【平衡】燃烧触发 +20%
                return Mathf.Clamp01(chance * 1.2f);
            }
        }

        /// <summary>燃烧内置 CD：根节点 3s，1-1 满级 -0.1s，1-3 满级 -0.3s</summary>
        public float BurnInternalCooldown
        {
            get
            {
                var ft = FireTree;

                if (ft == null) return 0f;

                float cd = ft.burnInternalCooldown;

                if (IsEffectMaxed(TalentEffect.BurnChance)) cd -= 0.1f;

                if (IsEffectMaxed(TalentEffect.BurnExtraStackChance)) cd -= 0.3f;

                return Mathf.Max(0.1f, cd);
            }
        }

        /// <summary>每层燃烧的每秒伤害：根节点 2 + 1-2 满级伤害加成（兼容旧树 extraValues）</summary>
        public float BurnDamagePerSecond
        {
            get
            {
                var ft = FireTree;

                if (ft == null) return 0f;

                float bonus = E(TalentEffect.BurnDuration) > 0f
                    ? V(TalentEffect.BurnDuration)
                    : VMax(TalentEffect.BurnDuration);

                // 【平衡】燃烧伤害翻倍
                return Mathf.Max(0f, ft.burnDamagePerSecond + bonus) * 2f;
            }
        }

        /// <summary>燃烧持续：根节点 3s + 1-2 的持续加成</summary>
        public float BurnDurationSeconds
        {
            get
            {
                var ft = FireTree;

                if (ft == null) return 0f;

                return Mathf.Max(0.5f, ft.burnDuration + BurnDurationBonus);
            }
        }

        /// <summary>
        /// 1-2「反应釜保温」持续时间加成：
        ///   新树 rankValues = 持续 +0.5/+1.0/+2.0s，maxRankValue = 伤害 +1.5；
        ///   旧树若配有 extraValues 则优先读 extraValues。
        /// </summary>
        private float BurnDurationBonus
        {
            get
            {
                float extra = E(TalentEffect.BurnDuration);
                return extra > 0f ? extra : V(TalentEffect.BurnDuration);
            }
        }

        /// <summary>
        /// 燃烧叠层上限：根节点 3 + 满级上限节点（fire_1_3 / fire_1_4 / fire_3_3 / fire_3_4 各 +1），
        /// 同时兼容旧树 BurnMaxStacks / EmberBurst。
        /// </summary>
        public int BurnMaxStacks
        {
            get
            {
                var ft = FireTree;

                if (ft == null) return 0;

                int max = ft.burnMaxStacks + Mathf.RoundToInt(V(TalentEffect.BurnMaxStacks));

                if (IsEffectMaxed(TalentEffect.FireExtraStack)) max += 1;
                if (IsEffectMaxed(TalentEffect.BurnDeathSpread)) max += 1;
                if (IsEffectMaxed(TalentEffect.ExplosionSpreadBurn)) max += 1;
                if (IsEffectMaxed(TalentEffect.ExplosionConsumeDamage)) max += 1;

                // 旧树 3-4 满级额外：燃烧层数上限 +2
                if (IsEffectMaxed(TalentEffect.EmberBurst)) max += 2;

                return Mathf.Max(1, max);
            }
        }

        /// <summary>1-3：叠燃烧时额外叠一层的概率</summary>
        public float BurnExtraStackChance => Mathf.Clamp01(V(TalentEffect.BurnExtraStackChance));

        /// <summary>每层燃烧提供的易伤：根节点 5%，1-4 满级每层额外 +4%</summary>
        public float BurnVulnerabilityPerStack
        {
            get
            {
                var ft = FireTree;

                if (ft == null) return 0f;

                float per = ft.baseBurnVulnerability;

                if (IsEffectMaxed(TalentEffect.BurnMaxStacks)) per += 0.04f;

                return per;
            }
        }

        /// <summary>
        /// 燃烧易伤总加成：层数 × 每层 + 上限裁剪。
        /// 文档第 9 节：上限建议 +15%~20%。
        /// </summary>
        public float BurnVulnerability(int stacks)
        {
            var ft = FireTree;

            if (ft == null || stacks <= 0) return 0f;

            float total = BurnVulnerabilityPerStack * stacks;

            return Mathf.Clamp(total, 0f, ft.burnVulnerabilityCap);
        }

        // ── 分支 2：爆燃 ──

        /// <summary>是否能触发爆炸（2-1 点过才开）</summary>
        public bool HasIgniteExplosion => GetRank(TalentEffect.IgniteExplosion) > 0;

        /// <summary>爆炸伤害倍率：2-1 的 100%/125%/150%</summary>
        public float ExplosionDamageRatio => V(TalentEffect.IgniteExplosion);

        /// <summary>爆炸内置 CD：默认 0.5s，2-2 每级 -0.5s</summary>
        public float ExplosionCooldown
        {
            get
            {
                var ft = FireTree;

                float baseCd = ft != null ? ft.explosionCooldown : 0.5f;

                return Mathf.Max(0.1f, baseCd - V(TalentEffect.ExplosionCooldown));
            }
        }

        /// <summary>爆炸后给敌人的燃烧易伤（2-1 满级：+5%，持续 3s）</summary>
        public float ExplosionVulnerability => IsEffectMaxed(TalentEffect.IgniteExplosion) ? 0.05f : 0f;

        /// <summary>2-3：爆炸时对范围内敌人施加的燃烧层数</summary>
        public int ExplosionSpreadBurnStacks => Mathf.RoundToInt(V(TalentEffect.ExplosionSpreadBurn));

        /// <summary>2-3：爆炸范围倍率（相对目标体积）：100%/120%/140%</summary>
        public float ExplosionSpreadScale => E(TalentEffect.ExplosionSpreadBurn);

        /// <summary>2-3 满级：爆炸施加的燃烧可触发二次爆炸</summary>
        public bool ExplosionCanChain => IsEffectMaxed(TalentEffect.ExplosionSpreadBurn);

        /// <summary>2-4：爆炸时结算被消耗燃烧的剩余伤害（受余烬加成）</summary>
        public bool ExplosionConsumesBurn => GetRank(TalentEffect.ExplosionConsumeDamage) > 0;

        /// <summary>3-4：结算比例（rankValues={1,2,3} 映射为 1/3、2/3、3/3，避免直接乘 100%~300%）</summary>
        public float ExplosionConsumeRatio
        {
            get
            {
                var node = NodeOf(TalentEffect.ExplosionConsumeDamage);
                if (node == null) return 0f;

                int rank = GetRank(node);
                if (rank <= 0) return 0f;

                float v = node.ValueAt(rank);
                if (node.rankValues != null && node.rankValues.Length > 0
                    && node.rankValues[node.rankValues.Length - 1] > 1f)
                {
                    return Mathf.Clamp01(v / 3f);
                }

                return Mathf.Clamp01(v);
            }
        }

        /// <summary>引爆所需的最少燃烧层数</summary>
        public int ExplosionStackThreshold
        {
            get
            {
                var ft = FireTree;

                return ft != null ? Mathf.Max(1, ft.explosionStackThreshold) : 3;
            }
        }

        // ── 分支 3：余烬 ──

        /// <summary>余烬是否解锁（分支 2 余烬系任意节点点过即激活）</summary>
        public bool HasEmber =>
            GetRank(TalentEffect.Ember) > 0
            || GetRank(TalentEffect.EmberDps) > 0
            || GetRank(TalentEffect.EmberOnFireHit) > 0;

        /// <summary>余烬上限：根节点 emberMaxStacks（3）+ fire_2_1 满级 +1（兼容旧树 Ember）</summary>
        public int EmberMaxStacks
        {
            get
            {
                if (!HasEmber) return 0;

                var ft = FireTree;

                int baseMax = ft != null && ft.emberMaxStacks > 0 ? ft.emberMaxStacks : 3;

                float v = V(TalentEffect.Ember);

                int max;
                if (v > 0f)
                {
                    max = Mathf.RoundToInt(v);
                    if (IsEffectMaxed(TalentEffect.EmberVulnerability)) max += 3;
                    if (IsEffectMaxed(TalentEffect.EmberOnFireHit)) max += 3;
                }
                else
                {
                    max = baseMax;
                    if (IsEffectMaxed(TalentEffect.EmberDps)) max += 1;
                }

                return Mathf.Max(1, max);
            }
        }

        /// <summary>余烬持续（基础 3 秒，fire_2_4 满级 +1 秒）</summary>
        public float EmberDuration
        {
            get
            {
                float d = FireTree != null ? FireTree.emberDuration : 3f;
                if (IsEffectMaxed(TalentEffect.EmberFireConvert)) d += 1f;
                return d;
            }
        }

        /// <summary>每层余烬的易伤：基础 3%，3-2 每级 0.5%/1%/1.5%</summary>
        public float EmberVulnerabilityPerStack
        {
            get
            {
                var ft = FireTree;

                float baseV = ft != null ? ft.emberVulnerabilityPerStack : 0.03f;

                return baseV + V(TalentEffect.EmberVulnerability);
            }
        }

        /// <summary>余烬易伤总加成（按层数）</summary>
        public float EmberVulnerability(int stacks)
        {
            if (!HasEmber || stacks <= 0) return 0f;

            var ft = FireTree;

            float cap = ft != null ? ft.totalVulnerabilityCap : 0.25f;

            return Mathf.Clamp(EmberVulnerabilityPerStack * stacks, 0f, cap);
        }

        /// <summary>火 2-2 满级：带余烬的敌人受到火伤额外 +10%（兼容旧树 3-1 满级 ≥3 层）</summary>
        public float EmberFireDamageBonus(int emberStacks)
        {
            if (emberStacks <= 0) return 0f;

            if (IsEffectMaxed(TalentEffect.EmberVulnerability)) return 0.10f;

            return emberStacks >= 3 && IsEffectMaxed(TalentEffect.Ember) ? 0.10f : 0f;
        }

        /// <summary>3-3：受到火伤时叠余烬的概率（5%/7.5%/10%）</summary>
        public float EmberOnFireHitChance => Mathf.Clamp01(V(TalentEffect.EmberOnFireHit));

        /// <summary>3-4：余烬满层后继续叠加时的伤害 = 层数×燃烧层数×该比例</summary>
        public float EmberBurstRatio => V(TalentEffect.EmberBurst);

        /// <summary>余烬满层后是否还能造成伤害（3-4 点过）</summary>
        public bool HasEmberBurst => GetRank(TalentEffect.EmberBurst) > 0;

        // ── 分支 4：凤凰 ──

        /// <summary>4-1：低血伤害加成（生命 ≤50% 时 +10%/20%/30%）</summary>
        public float LowHealthDamageBonus => V(TalentEffect.LowHealthDamage);

        /// <summary>4-1 满级：生命低于 35% 时额外防御 +10</summary>
        public float LowHealthArmor => IsEffectMaxed(TalentEffect.LowHealthDamage) ? 10f : 0f;

        /// <summary>4-2：击杀燃烧敌人回血（1/2/3 点，CD 1s）</summary>
        public float HealOnBurningKill => V(TalentEffect.HealOnBurningKill);

        /// <summary>4-2：回血内置 CD（满级 -0.5s）</summary>
        public float HealOnBurningKillCooldown =>
            IsEffectMaxed(TalentEffect.HealOnBurningKill) ? 0.5f : 1f;

        /// <summary>4-3：是否进入燃烧状态（生命 >35% 时自燃）</summary>
        public bool HasBurningState => GetRank(TalentEffect.BurningState) > 0;

        /// <summary>4-3：燃烧状态下的攻速加成（15%/25%/35%）</summary>
        public float BurningStateAttackSpeed => V(TalentEffect.BurningState);

        /// <summary>4-3 满级：燃烧状态下攻击有 35% 概率附加燃烧</summary>
        public float BurningStateBurnChance => IsEffectMaxed(TalentEffect.BurningState) ? 0.35f : 0f;

        /// <summary>5-3：自燃每秒掉血（1 点）</summary>
        public float BurningStateSelfDamage => HasBurningState ? 1f : 0f;

        /// <summary>4-4：生命上限倍率（150%/175%/200%）</summary>
        public float PhoenixHealthCap
        {
            get
            {
                float v = V(TalentEffect.PhoenixNirvana);

                return v > 0f ? v : 1f;
            }
        }

        /// <summary>4-4 点过：生命无法高于 50%，但上限提升</summary>
        public bool HasPhoenixCap => GetRank(TalentEffect.PhoenixNirvana) > 0;

        /// <summary>4-4 满级：不再受到燃烧伤害</summary>
        public bool ImmuneToBurn => IsEffectMaxed(TalentEffect.PhoenixNirvana);

        /// <summary>HUD 用的简短描述</summary>
        public string Summary
        {
            get
            {
                if (trees.Count == 0) return "无天赋树";

                if (trees.Count == 1)
                {
                    var t = trees[0];

                    return $"{t.coreName}  Lv.{TotalRanks}/{CountNodes(t) * 2}";
                }

                // 多核心：显示每个核心的投入等级
                var sb = new System.Text.StringBuilder(48);

                for (int i = 0; i < trees.Count; i++)
                {
                    if (trees[i] == null) continue;

                    if (sb.Length > 0) sb.Append("  ·  ");

                    sb.Append(trees[i].coreName).Append(" Lv.").Append(RanksOf(trees[i]));
                }

                return sb.ToString();
            }
        }

        private static int CountNodes(TalentTreeConfig t) => t != null && t.nodes != null ? t.nodes.Length : 0;

        /// <summary>某棵树里已投入的总等级</summary>
        private int RanksOf(TalentTreeConfig t)
        {
            if (t == null || t.nodes == null) return 0;

            int sum = 0;

            for (int i = 0; i < t.nodes.Length; i++)
            {
                var n = t.nodes[i];

                if (n != null) sum += GetRank(n);
            }

            return sum;
        }
    }
}
