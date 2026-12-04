using UnityEngine;

namespace Campus
{
    /// <summary>敌人档位</summary>
    public enum EnemyRank
    {
        Normal = 0,
        Elite = 1,
        Boss = 2,
    }

    /// <summary>移动方式（对应敌人表的「移动方式」列）</summary>
    public enum MoveMode
    {
        Chase = 0,   // 追踪
        Orbit = 1,   // 围绕
        Wander = 2,  // 游荡
    }

    /// <summary>
    /// 单种敌人的配置。
    ///
    /// 字段与《敌人信息.xlsx》一一对应。
    /// 单位换算约定（来自表格表头）：
    ///   · 移速：表里以「玩家初始速度 = 100」为基准
    ///     玩家初始 5 m/s，所以表里 75 → 3.75 m/s（换算在 ProjectGenerator 里做）
    ///   · 体积：表里以「玩家初始大小 = 100」为基准，玩家 1 米 → 表里 100 → 1.0 米
    ///   · 攻击距离：表里以「玩家初始长宽 = 1」为基准 → 直接用米
    ///   · 各类抗性：百分数，负值 = 弱点
    ///
    /// 一个 EnemyConfig 资产 = 一种敌人。
    /// 刷怪器随机挑一个资产，然后按它构建敌人 —— 敌人本身不存数值，
    /// 数值永远只有一份，改资产就全生效。
    /// </summary>
    [CreateAssetMenu(fileName = "EnemyConfig", menuName = "Campus/敌人配置", order = 1)]
    public sealed class EnemyConfig : ScriptableObject
    {
        [Header("身份")]
        [Tooltip("表格编号，例如 Enemy_A_001")]
        public string enemyId = "Enemy_A_001";

        public string displayName = "迟到同学";

        public EnemyRank rank = EnemyRank.Normal;

        [Tooltip("纯色占位图的颜色")]
        public Color color = new Color(0.90f, 0.28f, 0.28f, 1f);

        [Header("美术（可选）")]
        [Tooltip("角色贴图。留空 = 用纯色圆形占位。\n" +
                 "换美术只需把图片拖进来，不用改代码。\n" +
                 "图片会被自动缩放成 sizeMeters 大小，所以不需要精确对齐像素。")]
        public Sprite sprite;

        [Tooltip("贴图渲染层级偏移。默认敌人 200；留 0 表示用默认值")]
        public int sortingOrderOffset = 0;

        [Header("基础属性")]
        [Tooltip("体积（米）。表里 100 = 玩家大小 = 1 米")]
        /// <summary>飞行单位：无视地面障碍，视觉上抬高并有独立影子</summary>
    public bool flying;

    /// <summary>贴图底部对齐到脚点（梗怪这类需要“站住”的敌人）</summary>
    public bool bottomAligned;

    /// <summary>只能在水面移动（天鹅、大白鹅这类水鸟）</summary>
    public bool waterOnly;

    public float sizeMeters = 1f;

        public float maxHealth = 80f;

        [Tooltip("攻击力：技能伤害的基数")]
        public float attackPower = 0f;

        [Tooltip("防御力：走 d/(d+100) 减伤曲线")]
        public float defense = 0f;

        [Tooltip("移动速度（米/秒）")]
        public float moveSpeed = 3.75f;

        [Header("碰撞攻击")]
        public float contactDamage = 10f;

        [Tooltip("两次碰撞伤害之间的间隔（秒）")]
        public float contactInterval = 1f;

        [Header("抗性（百分数，负值 = 弱点）")]
        public float physicalResist = 0f;

        [Tooltip("元素抗性：冰/毒等属性伤害走这一项")]
        public float elementResist = 0f;

        [Tooltip("状态抗性：影响寒冷/冻结/沉默的持续时间")]
        public float statusResist = 0f;

        [Tooltip("击退抗性：0 = 全额吃击退，100 = 完全免疫")]
        public float knockbackResistance = 0f;

        [Tooltip("控制抗性：影响冻结时间")]
        public float controlResist = 0f;

        [Header("行为（AI 用）")]
        [Tooltip("索敌距离（米）")]
        public float aggroRange = 10f;

        [Tooltip("攻击距离（米）。0 = 只靠碰撞伤害")]
        public float attackRange = 0f;

        [Tooltip("撤退触发距离（米）。0 = 不撤退")]
        public float retreatTriggerRange = 0f;

        [Tooltip("撤退距离（米）")]
        public float retreatDistance = 0f;

        public MoveMode moveMode = MoveMode.Chase;

        [Header("技能")]
        [Tooltip("技能 id 列表，对应 Assets/Data/Skills 下的 SkillConfig.skillId")]
        public string[] skillIds = new string[0];

        [Tooltip("技能权重，长度可与 skillIds 不同（不足按 1 补齐）")]
        public float[] skillWeights = new float[0];

        [Header("奖励")]
        public float xpReward = 10f;

        public float bonusXp = 5f;   // 额外经验（原金币奖励）

        [Header("刷怪")]
        [Tooltip("同类敌人之间的随机权重")]
        public float spawnWeight = 10f;

        // ── 安全取值（资产被人填成 0 或负数时兜底）──

        public float SafeSize => Mathf.Max(0.2f, sizeMeters);

        public float SafeMoveSpeed => Mathf.Max(0.1f, moveSpeed);

        public float SafeWeight => Mathf.Max(0.01f, spawnWeight);

        public float SafeHealth => Mathf.Max(1f, maxHealth);

        public bool HasSkill(int index)
        {
            return skillIds != null && index >= 0 && index < skillIds.Length
                && !string.IsNullOrEmpty(skillIds[index]);
        }

        public float WeightOf(int index)
        {
            if (skillWeights == null || index < 0 || index >= skillWeights.Length) return 1f;

            return Mathf.Max(0f, skillWeights[index]);
        }

        /// <summary>状态持续时间受状态抗性削减</summary>
        public float StatusDurationScale => Mathf.Clamp(1f - statusResist / 100f, 0.05f, 3f);

        /// <summary>控制（冻结）持续时间受控制抗性削减</summary>
        public float ControlDurationScale => Mathf.Clamp(1f - controlResist / 100f, 0.05f, 3f);
    }
}
