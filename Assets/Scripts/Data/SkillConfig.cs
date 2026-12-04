using UnityEngine;

namespace Campus
{
    /// <summary>技能形态 = 决定「怎么放」的行为分支</summary>
    public enum SkillShape
    {
        /// <summary>向玩家发射飞行物</summary>
        Projectile = 0,

        /// <summary>向玩家冲刺</summary>
        Dash = 1,

        /// <summary>朝向玩家的扇形近战</summary>
        Cone = 2,

        /// <summary>在玩家位置生成地刺（有前摇预警）</summary>
        GroundSpike = 3,

        /// <summary>在死亡位置留一片毒潭</summary>
        PoisonPool = 4,

        /// <summary>召唤/分裂出其它敌人</summary>
        Summon = 5,

        /// <summary>以自身为中心的范围冲击波（奶龙笑声）</summary>
        Ring = 6,

        /// <summary>给周围同伴回血/加速（郭沫若广场的辅助怪）</summary>
        AllyBuff = 7,
    }

    /// <summary>技能触发条件</summary>
    public enum SkillTrigger
    {
        /// <summary>进入攻击距离后循环释放</summary>
        InAttackRange = 0,

        /// <summary>死亡时释放一次</summary>
        OnDeath = 1,
    }

    /// <summary>
    /// 敌人技能配置。
    ///
    /// 字段与《技能.xlsx》一一对应。
    /// 伤害百分数 × 敌人攻击力 = 实际伤害基数。
    ///
    /// 【为什么要做成资产而不是 if-else 堆在 EnemyAI 里】
    ///  表里有 11 个技能位，敌人表用「技能权重」引用它们。
    ///  做成资产后，敌人配哪个技能、权重多少全在数据里，
    ///  新增技能只要加一个枚举分支 + 一个 .asset。
    /// </summary>
    [CreateAssetMenu(fileName = "SkillConfig", menuName = "Campus/技能配置", order = 3)]
    public sealed class SkillConfig : ScriptableObject
    {
        [Header("身份")]
        [Tooltip("表格编号，例如 Enemy_skill_1")]
        public string skillId = "Enemy_skill_1";

        [Tooltip("技能图标（UI 显示用）。留空 = 用程序化占位")]
        public Sprite icon;

        public SkillShape shape = SkillShape.Projectile;

        public SkillTrigger trigger = SkillTrigger.InAttackRange;

        [Header("数值")]
        [Tooltip("冷却（秒）")]
        public float cooldown = 2f;

        [Tooltip("伤害百分数：伤害 = 敌人攻击力 × 本值 / 100")]
        public float damagePercent = 100f;

        [Tooltip("距离（米）：飞行物射程 / 冲刺距离 / 扇形长度")]
        public float range = 12f;

        [Tooltip("面积（米）：地面技能的作用半径")]
        public float radius = 0f;

        [Tooltip("扇形张角（度）")]
        public float angle = 360f;

        [Tooltip("速度（米/秒）")]
        public float speed = 0f;

        [Tooltip("数量（发射物个数 / 召唤个数）")]
        public int count = 1;

        [Tooltip("持续时间（秒）：毒潭、地刺的存在时间")]
        public float duration = 0f;

        [Header("节奏")]
        [Tooltip("前摇（秒）：技能生效前的预警时间")]
        public float windup = 0f;

        [Tooltip("后摇（秒）：释放后的僵直")]
        public float recovery = 0f;

        [Tooltip("内置 CD：同一目标的重复命中间隔")]
        public float internalCooldown = 0f;

        [Header("召唤（Summon 类型用）")]
        [Tooltip("要召唤的敌人编号，例如 Enemy_A_004")]
        public string summonEnemyId = "";

        public int summonCount = 1;

        [Header("表现")]
        public Color color = new Color(1f, 0.45f, 0.35f, 1f);

        /// <summary>弹道贴图（有就用图，没有就用纯色圆点）</summary>
        public Sprite projectileSprite;

        /// <summary>弹道直径（米）</summary>
        public float projectileSize = 0.45f;

        // ── 派生 ──

        public bool IsOnDeath => trigger == SkillTrigger.OnDeath;

        public float SafeCooldown => Mathf.Max(0.05f, cooldown);

        /// <summary>实际伤害基数</summary>
        public float DamageFor(float attackerAttackPower)
        {
            return Mathf.Max(0f, attackerAttackPower) * Mathf.Max(0f, damagePercent) * 0.01f;
        }
    }
}
