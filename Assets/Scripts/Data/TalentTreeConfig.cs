using System;
using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 天赋节点的效果种类。
    ///
    /// 每个枚举值对应《冰霜核心天赋树设计》里的一个节点，
    /// 具体数值放在 TalentNode.rankValues 里 ——
    /// 这样改平衡不用改代码，加节点只要加枚举 + 数据。
    /// </summary>
    public enum TalentEffect
    {
        // ── 分支 1：霜冻 ──
        ColdChance = 0,
        SilenceOnFreeze = 1,
        ColdDuration = 2,
        FreezeSpread = 3,

        // ── 分支 2：碎冰 ──
        DamageVsFrozen = 4,
        XpOnFrozenKill = 5,
        DamagePerColdStack = 6,
        FreezeExplosion = 7,

        // ── 分支 3：冰缓 ──
        ColdSlowBoost = 8,
        FrostTrail = 9,
        FrostNova = 10,
        FreezeGround = 11,

        // ── 分支 4：霜甲 ──
        RetaliateCold = 12,
        IceShield = 13,
        ShieldBurst = 14,
        HealOnFrozenKill = 15,

        // ── 火焰核心 · 分支 1：灼烧 ──
        BurnChance = 16,
        BurnDuration = 17,
        BurnExtraStackChance = 18,
        BurnMaxStacks = 19,

        // ── 火焰核心 · 分支 2：爆燃 ──
        IgniteExplosion = 20,
        ExplosionCooldown = 21,
        ExplosionSpreadBurn = 22,
        ExplosionConsumeDamage = 23,

        // ── 火焰核心 · 分支 3：余烬 ──
        Ember = 24,
        EmberVulnerability = 25,
        EmberOnFireHit = 26,
        EmberBurst = 27,

        // ── 火焰核心 · 分支 4：凤凰（旧版，新表已不用，保留供以后复用）──
        LowHealthDamage = 28,
        HealOnBurningKill = 29,
        BurningState = 30,
        PhoenixNirvana = 31,

        // ══════════════════════════════════════════════════
        //  以下按《元素核心.xlsx》新增
        // ══════════════════════════════════════════════════

        // ── 冰 · 分支1 霜冻 ──
        /// <summary>1-3 额外叠层率（施加状态时额外加层的概率）</summary>
        FrostExtraStack = 32,
        /// <summary>1-4 冻结敌人死亡时向周围扩散寒冷</summary>
        FrostDeathSpread = 33,

        // ── 冰 · 分支2 沉默 ──
        /// <summary>2-2 对沉默目标的冰元素状态伤害加成</summary>
        SilenceStatusDamage = 34,
        /// <summary>2-3 对沉默目标的冰元素附加比例</summary>
        SilenceFrostConvert = 35,
        /// <summary>2-4 周期性沉默光环</summary>
        SilenceAura = 36,

        // ── 冰 · 分支3 冰缓 ──
        /// <summary>3-3 周期性减速光环</summary>
        SlowAura = 37,
        /// <summary>3-4 冰霜地面上的敌人额外叠层率</summary>
        FrostGroundExtraStack = 38,

        // ── 冰 · 分支4 碎冰 ──
        /// <summary>4-2 对寒冷目标的冰元素附加比例</summary>
        ColdFrostConvert = 39,
        /// <summary>4-4 冻结敌人受击立刻破冰并补寒冷</summary>
        FreezeBreakOnHit = 40,

        // ── 火 · 分支1 燎原 ──
        /// <summary>1-3 额外叠层率</summary>
        FireExtraStack = 41,
        /// <summary>1-4 燃烧敌人死亡时传播燃烧</summary>
        BurnDeathSpread = 42,

        // ── 火 · 分支2 余烬 ──
        /// <summary>2-1 余烬每层每秒伤害</summary>
        EmberDps = 43,
        /// <summary>2-4 对带余烬目标的火元素附加比例</summary>
        EmberFireConvert = 44,

        // ── 火 · 分支3 爆燃 ──
        /// <summary>3-2 爆炸伤害加成</summary>
        ExplosionDamage = 45,

        // ── 火 · 分支4 焚尽 ──
        /// <summary>4-1 燃烧与余烬伤害加成（百分比）</summary>
        BurnEmberDamage = 46,
        /// <summary>4-2 对燃烧目标的火元素附加比例</summary>
        BurnTargetFireConvert = 47,
        /// <summary>4-3 燃烧易伤</summary>
        BurnVulnerability = 48,
        /// <summary>4-4 燃烧与余烬固定伤害加成</summary>
        BurnEmberFlat = 49,

        // ── 毒 · 分支1 中毒 ──
        PoisonChance = 50,
        PoisonDuration = 51,
        PoisonExtraStack = 52,
        /// <summary>1-4 叠满时消耗层数并向外传播</summary>
        PoisonOverflowSpread = 53,

        // ── 毒 · 分支2 扩散 ──
        /// <summary>2-1 中毒敌人死亡时传播剩余层数</summary>
        PoisonDeathSpread = 54,
        /// <summary>2-2 传播半径与上限加成</summary>
        PoisonSpreadRadius = 55,
        /// <summary>2-3 传播时降低目标元素抗性</summary>
        PoisonSpreadResist = 56,
        /// <summary>2-4 传播时施加按层数的易伤</summary>
        PoisonSpreadVuln = 57,

        // ── 毒 · 分支3 腐蚀 ──
        PoisonDefenseDown = 58,
        PoisonResistDown = 59,
        PoisonStatusDamage = 60,
        PoisonElementConvert = 61,

        // ── 毒 · 分支4 蔓延 ──
        /// <summary>4-1 受到状态伤害时概率传播中毒</summary>
        PoisonStatusSpread = 62,
        /// <summary>4-2 连锁传播</summary>
        PoisonChainSpread = 63,
        /// <summary>4-3 被传播目标获得额外减益</summary>
        PoisonSpreadDebuff = 64,
        /// <summary>4-4 中毒目标死亡时传播减益</summary>
        PoisonDeathDebuffSpread = 65,

        // ── 电 · 分支1 感电 ──
        ShockChance = 66,
        ShockDuration = 67,
        ShockExtraStack = 68,
        /// <summary>1-4 每层感电提升目标受到的雷元素附加</summary>
        ShockAmplifyPerStack = 69,

        // ── 电 · 分支2 连锁 ──
        /// <summary>2-1 连锁初始伤害比例</summary>
        ChainDamageRatio = 70,
        /// <summary>2-2 每层感电增加连锁跳跃次数</summary>
        ChainExtraJumps = 71,
        /// <summary>2-3 连锁半径</summary>
        ChainRadius = 72,
        /// <summary>2-4 对感电目标的连锁伤害</summary>
        ChainDamageVsShocked = 73,

        // ── 电 · 分支3 充能 ──
        /// <summary>3-1 击杀带感电敌人额外获得充能的概率</summary>
        OrbChargeOnKillChance = 74,
        /// <summary>3-2 感电目标死亡时按层数转化充能的概率</summary>
        OrbChargeFromDeath = 75,
        /// <summary>3-3 连锁命中感电目标时获得充能的概率</summary>
        OrbChargeOnChain = 76,
        /// <summary>3-4 电球充能需求降低</summary>
        OrbChargeReduction = 77,

        // ── 电 · 分支4 电球 ──
        /// <summary>4-1 电球初始伤害比例</summary>
        OrbDamageRatio = 78,
        /// <summary>4-2 满充能时额外发射的电球数</summary>
        OrbExtraShots = 79,
        /// <summary>4-3 电球对普通/精英的打断时间</summary>
        OrbInterrupt = 80,
        /// <summary>4-4 电球对感电目标的伤害</summary>
        OrbDamageVsShocked = 81,
    }

    /// <summary>天赋树上的一个节点</summary>
    [Serializable]
    public sealed class TalentNode
    {
        [Tooltip("唯一 id，例如 frost_1_1")]
        public string id = "";

        [Tooltip("显示名（节点短名），例如「冻结静默」。UI 里显示为「分支名｜节点名」")]
        public string displayName = "";

        [Tooltip("所属分支名（机制标签化），例如「静默封锁」")]
        public string branchName = "";

        [Tooltip("分支的机制标签，例如「沉默控制 · 对沉默增伤」。UI 里用小字显示在分支名下方")]
        public string branchTag = "";

        [Tooltip("流派序号 0-3")]
        public int branchIndex = 0;

        [Tooltip("层数 1-4（1-1 就是 tier 1）")]
        public int tier = 1;

        public TalentEffect effect = TalentEffect.ColdChance;

        [Tooltip("一句效果说明，面板上显示")]
        public string description = "";

        [Tooltip("节点图标（天赋面板显示用）。留空 = 用程序化菱形占位")]
        public Sprite icon;

        [Tooltip("1/2/3 级各自的数值")]
        public float[] rankValues = new float[3];

        [Tooltip("1/2/3 级各自的第二数值（半径、层数、减速等复合效果用）")]
        public float[] extraValues = new float[3];

        [Tooltip("满级（3 级）额外效果的数值")]
        public float maxRankValue = 0f;

        [Tooltip("满级额外效果的说明")]
        public string maxRankDescription = "";

        /// <summary>取某一级的数值（rank 从 1 开始）</summary>
        public float ValueAt(int rank)
        {
            if (rankValues == null || rankValues.Length == 0) return 0f;

            int index = Mathf.Clamp(rank, 1, rankValues.Length) - 1;

            return rankValues[index];
        }

        /// <summary>该节点的最高等级</summary>
        public int MaxRank => rankValues != null && rankValues.Length > 0 ? rankValues.Length : 3;

        /// <summary>取某一级的第二数值</summary>
        public float ExtraAt(int rank)
        {
            if (extraValues == null || extraValues.Length == 0) return 0f;

            int index = Mathf.Clamp(rank, 1, extraValues.Length) - 1;

            return extraValues[index];
        }
    }

    /// <summary>
    /// 一棵核心天赋树。
    ///
    /// 根节点自动生效（不占三选一奖励位），
    /// 4 条流派分支 × 4 层节点，共 16 个可点节点。
    /// 节点达到 1 级即解锁同分支的下一层。
    /// </summary>
    /// <summary>核心流派标识（三选一要知道"这是哪个核心"）</summary>
    public enum TalentCore
    {
        Frost = 0,
        Fire = 1,
        Poison = 2,
        Electric = 3,
    }

    [CreateAssetMenu(fileName = "TalentTree_Frost", menuName = "Campus/天赋树配置", order = 4)]
    public sealed class TalentTreeConfig : ScriptableObject
    {
        [Header("核心")]
        [Tooltip("核心名，例如「零信任核心」。UI 里和 faculty 拼成「网安 · 零信任核心」")]
        public string coreName = "零信任核心";

        [Tooltip("对应的院系简称，例如「网安」「化材」「生命」「物理」")]
        public string faculty = "";

        [Tooltip("核心图标。留空则用程序化菱形占位（按核心配色）")]
        public Sprite icon;

        /// <summary>
        /// 取某个分支的机制标签。
        /// 标签只在每个分支的 1 级节点上写一份，这里按 branchIndex 找，
        /// 避免 64 个节点重复存同一个字符串。
        /// </summary>
        public string BranchTagOf(int branchIndex)
        {
            if (nodes == null) return "";

            for (int i = 0; i < nodes.Length; i++)
            {
                var n = nodes[i];

                if (n == null || n.branchIndex != branchIndex) continue;

                if (!string.IsNullOrEmpty(n.branchTag)) return n.branchTag;
            }

            return "";
        }

        /// <summary>「院系 · 核心名」，例如「网安 · 零信任核心」</summary>
        public string FullCoreName => string.IsNullOrEmpty(faculty)
            ? coreName
            : $"{faculty} · {coreName}";

        [Tooltip("核心类型：决定三选一里出现的「新核心」是什么，以及易伤/状态怎么结算")]
        public TalentCore coreType = TalentCore.Frost;

        [Header("根节点（自动生效）")]
        [Tooltip("冰元素附加：武器物理伤害的这个比例转为冰元素")]
        [Range(0f, 1f)]
        public float frostConvertRatio = 0.25f;

        [Tooltip("寒冷基础触发率")]
        [Range(0f, 1f)]
        public float baseColdChance = 0.20f;

        [Tooltip("寒冷减速幅度")]
        [Range(0f, 1f)]
        public float coldSlow = 0.20f;

        [Tooltip("寒冷基础持续（秒）")]
        public float coldDuration = 2f;

        [Tooltip("寒冷叠层上限，叠满触发冻结")]
        public int coldMaxStacks = 4;

        [Tooltip("冻结基础时长（秒）")]
        public float freezeDuration = 1.2f;

        [Tooltip("寒冷内置触发 CD（秒）")]
        public float coldInternalCooldown = 0.3f;

        [Header("平衡边界（设计文档第 10 节）")]
        [Tooltip("冻结时间上限，避免无限控")]
        public float freezeDurationCap = 2.5f;

        [Tooltip("沉默时间上限")]
        public float silenceDurationCap = 2f;

        [Tooltip("Boss 的沉默时间减半")]
        [Range(0f, 1f)]
        public float bossSilenceScale = 0.5f;


        [Header("霜甲（分支 4）")]
        [Tooltip("护盾破裂范围半径（米）")]
        public float shieldBurstRadius = 2.2f;

        [Tooltip("护盾生成/破裂的视觉半径倍率（相对玩家半径）")]
        public float shieldVisualScale = 1.9f;

        [Header("火焰核心根节点（仅 coreType = Fire 时使用）")]
        [Tooltip("火元素附加：武器物理伤害的这个比例转为火元素（文档：35%）")]
        [Range(0f, 1f)]
        public float fireConvertRatio = 0.35f;

        [Tooltip("燃烧触发率（文档：25%）")]
        [Range(0f, 1f)]
        public float baseBurnChance = 0.25f;

        [Tooltip("每层燃烧的每秒基础伤害（文档：2 点）")]
        public float burnDamagePerSecond = 2f;

        [Tooltip("燃烧基础持续（秒）。文档：3 秒")]
        public float burnDuration = 3f;

        [Tooltip("燃烧叠层上限（文档：3 层）")]
        public int burnMaxStacks = 3;

        [Tooltip("燃烧易伤：燃烧中的敌人受到所有伤害的加成（文档：+5%）")]
        [Range(0f, 1f)]
        public float baseBurnVulnerability = 0.05f;

        [Tooltip("燃烧内置触发 CD（秒）。文档：3 秒")]
        public float burnInternalCooldown = 3f;

        [Header("余烬（分支 3）")]
        [Tooltip("余烬持续时间（秒）。文档：余烬持续 3 秒，可被重新点燃")]
        public float emberDuration = 3f;

        [Tooltip("余烬叠层上限（文档 3-1：无限，用有限值兜住）")]
        public int emberMaxStacks = 9;

        [Tooltip("每层余烬提供的基础易伤（文档 10 节：基础 +3%）")]
        [Range(0f, 1f)]
        public float emberVulnerabilityPerStack = 0.03f;

        [Header("爆燃（分支 2）")]
        [Tooltip("触发爆炸所需的最少燃烧层数（文档 2-1：3 层）")]
        public int explosionStackThreshold = 3;

        [Tooltip("爆炸基础伤害倍率（相对玩家攻击力，文档 2-1：100%）")]
        public float explosionDamageRatio = 1f;

        [Tooltip("爆炸内置 CD（秒）。文档第 10 节：建议 0.5 秒")]
        public float explosionCooldown = 0.5f;

        [Header("平衡边界（火焰，文档第 9 节）")]
        [Tooltip("燃烧易伤总上限（文档：+15%~20%）")]
        [Range(0f, 1f)]
        public float burnVulnerabilityCap = 0.20f;

        [Tooltip("余烬易伤 + 燃烧易伤的叠加总上限（文档：+25%）")]
        [Range(0f, 1f)]
        public float totalVulnerabilityCap = 0.25f;


        [Header("剧毒核心根节点（仅 coreType = Poison 时使用）")]
        [Tooltip("毒元素附加比例（表：0.25）")]
        [Range(0f, 1f)]
        public float poisonConvertRatio = 0.25f;

        [Tooltip("中毒触发率（表：15%）")]
        [Range(0f, 1f)]
        public float basePoisonChance = 0.15f;

        [Tooltip("每层中毒每秒伤害（表：1.5）")]
        public float poisonDamagePerSecond = 1.5f;

        [Tooltip("中毒基础持续（秒，表：4s）")]
        public float poisonDuration = 4f;

        [Tooltip("中毒叠层上限（表：5 层）")]
        public int poisonMaxStacks = 5;

        [Tooltip("中毒内置触发 CD（表：0.3s）")]
        public float poisonInternalCooldown = 0.3f;

        [Tooltip("中毒敌人死亡时，剩余层数的一半传播的初始半径（表：1.5）")]
        public float poisonDeathSpreadRadius = 1.5f;

        [Header("冰 / 火 / 毒 共用")]
        [Tooltip("额外叠层率基础值（每核心根节点都是 0，由 1-3 节点提供）")]
        [Range(0f, 1f)]
        public float baseExtraStackChance = 0f;

        [Header("雷电核心根节点（仅 coreType = Electric 时使用）")]
        [Tooltip("雷元素附加比例（表：0.28）")]
        [Range(0f, 1f)]
        public float electricConvertRatio = 0.28f;

        [Tooltip("感电触发率（表：20%）")]
        [Range(0f, 1f)]
        public float baseShockChance = 0.20f;

        [Tooltip("感电基础持续（秒，表：3s，叠层刷新）")]
        public float shockDuration = 3f;

        [Tooltip("感电叠层上限（表：4 层）")]
        public int shockMaxStacks = 4;

        [Tooltip("感电内置触发 CD（表：0.3s）")]
        public float shockInternalCooldown = 0.3f;

        [Tooltip("连锁基础半径（表：1.5）")]
        public float shockChainRadius = 1.5f;

        [Tooltip("连锁初始伤害占本次雷元素附加的比例（表：30%）")]
        [Range(0f, 1f)]
        public float shockChainRatio = 0.30f;

        [Tooltip("连锁每跳递减（表：20%，2-2 满级降为 15%）")]
        [Range(0f, 0.9f)]
        public float shockChainFalloff = 0.20f;

        [Tooltip("连锁内置 CD（表：0.3s）")]
        public float shockChainCooldown = 0.3f;

        [Tooltip("电球满充能需要的点数（表：7）")]
        public int orbChargeMax = 7;

        [Tooltip("电球基础伤害占本次雷元素附加的比例（表：40%）")]
        [Range(0f, 1f)]
        public float orbBaseDamageRatio = 0.40f;

        [Tooltip("电球最多弹射次数（表：3）")]
        public int orbBounces = 3;

        [Tooltip("电球每跳递减（表：15%）")]
        [Range(0f, 0.9f)]
        public float orbBounceFalloff = 0.15f;

        [Tooltip("电球对普通/精英的打断时间（表：0.1s）")]
        public float orbInterrupt = 0.1f;

        [Tooltip("电球打断内置 CD（表：1.0s）")]
        public float orbInterruptCooldown = 1f;

        [Tooltip("电球释放基础 CD（表里没给，按 1.0s 定）")]
        public float orbReleaseCooldown = 1f;

        [Tooltip("电球命中时给目标施加的「受到电伤提升」上限（4-4 满级 15%）")]
        [Range(0f, 1f)]
        public float orbElectricAmp = 0.15f;

        [Header("节点")]
        public TalentNode[] nodes = new TalentNode[0];

        // ── 查询 ──

        public TalentNode FindById(string id)
        {
            if (nodes == null || string.IsNullOrEmpty(id)) return null;

            for (int i = 0; i < nodes.Length; i++)
            {
                if (nodes[i] != null && nodes[i].id == id) return nodes[i];
            }

            return null;
        }

        /// <summary>某个流派的全部节点，按层数排序</summary>
        public List<TalentNode> NodesOfBranch(int branchIndex)
        {
            var list = new List<TalentNode>();

            if (nodes == null) return list;

            for (int i = 0; i < nodes.Length; i++)
            {
                if (nodes[i] != null && nodes[i].branchIndex == branchIndex) list.Add(nodes[i]);
            }

            list.Sort((a, b) => a.tier.CompareTo(b.tier));

            return list;
        }

        /// <summary>流派总数</summary>
        public int BranchCount
        {
            get
            {
                int max = -1;

                if (nodes != null)
                {
                    for (int i = 0; i < nodes.Length; i++)
                    {
                        if (nodes[i] != null && nodes[i].branchIndex > max) max = nodes[i].branchIndex;
                    }
                }

                return max + 1;
            }
        }
    }
}
