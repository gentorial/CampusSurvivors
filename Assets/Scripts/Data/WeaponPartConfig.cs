using UnityEngine;
using UnityEngine.Serialization;

namespace Campus
{
    /// <summary>配件能改武器的哪些参数</summary>
    public enum PartStat
    {
        /// <summary>伤害倍率 +N%（0.1 = +10%）</summary>
        DamagePct = 0,

        /// <summary>冷却 +N%（负数 = 更快的攻击）</summary>
        CooldownPct = 1,

        /// <summary>数量 +N（子弹数 / 地面块数）</summary>
        Count = 2,

        /// <summary>穿透 +N</summary>
        Pierce = 3,

        /// <summary>射程 / 半径 +N%</summary>
        RangePct = 4,

        /// <summary>散射角度 +N 度</summary>
        SpreadDeg = 5,

        /// <summary>持续时间 +N%</summary>
        DurationPct = 6,

        /// <summary>伤害间隔 +N%（负数 = 跳得更快）</summary>
        DamageIntervalPct = 7,

        /// <summary>击退概率 +N（绝对值，0.2 = +20%）</summary>
        KnockbackChance = 8,

        /// <summary>破甲概率 +N（绝对值）</summary>
        ArmorBreakChance = 9,

        /// <summary>核心触发率 +N（加在武器触发系数上）</summary>
        CoreTrigger = 10,
    }

    /// <summary>一条配件修正</summary>
    [System.Serializable]
    public sealed class PartModifier
    {
        public PartStat stat = PartStat.DamagePct;

        [Tooltip("百分比类填小数（0.1 = 10%）；绝对值类直接填数值。可为负")]
        public float amount = 0f;
    }

    /// <summary>
    /// 一个武器配件。
    ///
    /// ════════════════════════════════════════════════════════════
    /// 【适用类型】
    ///  表里「适用类型」一列有 通用 / 挥砍 / 弹幕 / 穿透 / 地面。
    ///  通用配件任何武器都能装，专属配件只能装到对应大类上。
    ///  这个限制必须做 —— 否则「散射+20%、子弹数+3」装到近战武器上
    ///  完全没效果，玩家会觉得买了假货。
    ///
    /// 【为什么特殊机制用独立字段而不是塞进 modifiers】
    ///  「攻击两次」「向反方向发射一颗子弹」「冷却固定 0.15s」
    ///  不是简单的数值加减，而是要改开火流程本身，
    ///  用枚举 + 数值硬表达会变成一堆 if，不如各自一个显式字段。
    /// ════════════════════════════════════════════════════════════
    /// </summary>
    [CreateAssetMenu(fileName = "WeaponPart", menuName = "Campus/武器配件", order = 6)]
    public sealed class WeaponPartConfig : ScriptableObject
    {
        [Header("身份")]
        [Tooltip("唯一编号，例如 parts_C_0_001")]
        public string partId = "";

        public string displayName = "配件";

        [Tooltip("配件图标。留空则用程序化菱形占位（按稀有度着色）")]
        public Sprite icon;

        public ShopRarity rarity = ShopRarity.Common;

        [Tooltip("基础价格（商店出售用）")]
        public float basePrice = 150f;

        [Header("适用类型")]
        [Tooltip("勾上 = 通用配件，任何武器都能装")]
        public bool anyWeapon = true;

        [Tooltip("不勾通用时，只能装到这个大类上")]
        public WeaponType weaponType = WeaponType.Melee;

        [Header("数值修正")]
        public PartModifier[] modifiers = new PartModifier[0];

        [Header("特殊机制")]
        [Tooltip("攻击时额外向反方向发射一颗子弹（只有弹幕类有意义）")]
        public bool reverseShot = false;

        [Tooltip("一次攻击打两轮（挥砍类）")]
        public bool extraStrike = false;

        [Tooltip("攻击方向随机（穿透类）")]
        public bool randomDirection = false;

        [Tooltip("冷却固定为这个值（0 = 不覆盖）")]
        public float fixedCooldown = 0f;

        [FormerlySerializedAs("goldPerHit")]
        [Tooltip("敌人每次受到该武器的物理伤害时获得的经验（数值转经验）")]
        public float xpPerHit = 0f;

        [FormerlySerializedAs("goldOnKillPct")]
        [Tooltip("击杀时额外获得的经验比例（0.2 = +20%）")]
        public float xpOnKillPct = 0f;

        [Tooltip("一次攻击命中达到该数量时，临时提升伤害倍率（0 = 不启用）")]
        public int crowdThreshold = 0;

        [Tooltip("触发阈值时提升的伤害倍率（0.7 = +70%）")]
        public float crowdDamagePct = 0.7f;

        [Tooltip("增益持续时间（秒）")]
        public float crowdDuration = 2f;

        [Tooltip("对已带任意元素异常的敌人额外伤害倍率（0.35 = +35%）")]
        public float statusTargetDamagePct = 0f;

        [Tooltip("对无元素异常的敌人伤害倍率修正（-0.15 = -15%）")]
        public float cleanTargetDamagePct = 0f;

        [Tooltip("该武器每装备 1 件配件（含自身）提供的伤害倍率（0.12 = +12%）")]
        public float damagePctPerPart = 0f;

        [Tooltip("该武器每装备 1 件配件（含自身）提供的范围倍率（0.06 = +6%）")]
        public float rangePctPerPart = 0f;

        [Tooltip("命中连击缓存最大层数（0 = 不启用）")]
        public int hitStreakMaxStacks = 0;

        [Tooltip("每层命中缓存提供的伤害倍率（0.05 = +5%）")]
        public float hitStreakDamagePct = 0f;

        [Tooltip("每层命中缓存提供的冷却修正（-0.035 = -3.5%，负数更快）")]
        public float hitStreakCooldownPct = 0f;

        [Tooltip("命中缓存未刷新时的持续时间（秒）")]
        public float hitStreakDuration = 2.5f;

        [Tooltip("该武器额外暴击率（0.2 = +20%）")]
        public float critChanceBonus = 0f;

        [Tooltip("斩杀阈值：目标当前生命比例 <= 该值时触发额外伤害（0 = 不启用）")]
        public float executeThreshold = 0f;

        [Tooltip("触发斩杀时的额外伤害倍率（0.4 = +40%）")]
        public float executeDamagePct = 0f;

        [Header("说明")]
        public string description = "";

        /// <summary>该配件能否装到这把武器上</summary>
        public bool Fits(WeaponConfig weapon)
        {
            if (weapon == null) return false;

            return anyWeapon || weapon.type == weaponType;
        }

        /// <summary>稀有度价格系数（和商店道具同一套）</summary>
        public float RarityPriceFactor
        {
            get
            {
                switch (rarity)
                {
                    case ShopRarity.Rare: return 1.6f;
                    case ShopRarity.Epic: return 2.4f;
                    case ShopRarity.Legendary: return 3.2f;
                    default: return 1f;
                }
            }
        }

        /// <summary>自动生成效果文字</summary>
        public string BuildEffectText()
        {
            if (!string.IsNullOrEmpty(description)) return description;

            var sb = new System.Text.StringBuilder(48);

            if (modifiers != null)
            {
                for (int i = 0; i < modifiers.Length; i++)
                {
                    var m = modifiers[i];

                    if (m == null || Mathf.Abs(m.amount) < 0.0001f) continue;

                    if (sb.Length > 0) sb.Append("，");

                    sb.Append(EffectText(m.stat, m.amount));
                }
            }

            if (reverseShot)
            {
                if (sb.Length > 0) sb.Append("，");
                sb.Append("攻击时向反方向发射一颗子弹");
            }

            if (extraStrike)
            {
                if (sb.Length > 0) sb.Append("，");
                sb.Append("攻击两次");
            }

            if (randomDirection)
            {
                if (sb.Length > 0) sb.Append("，");
                sb.Append("攻击方向随机");
            }

            if (fixedCooldown > 0f)
            {
                if (sb.Length > 0) sb.Append("，");
                sb.Append($"冷却固定为{fixedCooldown:0.##}s");
            }

            if (xpPerHit > 0f)
            {
                if (sb.Length > 0) sb.Append("，");
                sb.Append($"每次命中获得{xpPerHit:0.#}经验");
            }

            if (xpOnKillPct > 0f)
            {
                if (sb.Length > 0) sb.Append("，");
                sb.Append($"击杀额外获得{xpOnKillPct * 100f:0}%经验");
            }

            if (crowdThreshold > 0)
            {
                if (sb.Length > 0) sb.Append("，");
                sb.Append($"命中{crowdThreshold}个以上敌人时伤害+{crowdDamagePct * 100f:0}%（{crowdDuration:0.#}s）");
            }

            if (Mathf.Abs(statusTargetDamagePct) > 0.0001f)
            {
                if (sb.Length > 0) sb.Append("，");
                string sign = statusTargetDamagePct >= 0f ? "+" : "−";
                sb.Append($"对带元素异常敌人伤害{sign}{Mathf.Abs(statusTargetDamagePct) * 100f:0.#}%");
            }

            if (Mathf.Abs(cleanTargetDamagePct) > 0.0001f)
            {
                if (sb.Length > 0) sb.Append("，");
                string sign = cleanTargetDamagePct >= 0f ? "+" : "−";
                sb.Append($"对无状态敌人伤害{sign}{Mathf.Abs(cleanTargetDamagePct) * 100f:0.#}%");
            }

            if (Mathf.Abs(damagePctPerPart) > 0.0001f || Mathf.Abs(rangePctPerPart) > 0.0001f)
            {
                if (sb.Length > 0) sb.Append("，");
                sb.Append($"每装1件配件伤害+{damagePctPerPart * 100f:0.#}%、范围+{rangePctPerPart * 100f:0.#}%");
            }

            if (hitStreakMaxStacks > 0)
            {
                if (sb.Length > 0) sb.Append("，");
                sb.Append($"每次命中叠1层缓存（上限{hitStreakMaxStacks}层，{hitStreakDuration:0.#}s清空），每层伤害+{hitStreakDamagePct * 100f:0.#}%、冷却{hitStreakCooldownPct * 100f:+0.#;−0.#}%");
            }

            if (Mathf.Abs(critChanceBonus) > 0.0001f)
            {
                if (sb.Length > 0) sb.Append("，");
                string sign = critChanceBonus >= 0f ? "+" : "−";
                sb.Append($"暴击率{sign}{Mathf.Abs(critChanceBonus) * 100f:0.#}%");
            }

            if (executeThreshold > 0f && Mathf.Abs(executeDamagePct) > 0.0001f)
            {
                if (sb.Length > 0) sb.Append("，");
                sb.Append($"对生命≤{executeThreshold * 100f:0.#}%敌人额外伤害+{executeDamagePct * 100f:0.#}%");
            }

            return sb.ToString();
        }

        private static string EffectText(PartStat stat, float amount)
        {
            bool pct = IsPercent(stat);

            float shown = pct ? amount * 100f : amount;

            string sign = shown >= 0f ? "+" : "−";

            string value = pct ? $"{Mathf.Abs(shown):0.#}%" : $"{Mathf.Abs(shown):0.##}";

            switch (stat)
            {
                case PartStat.DamagePct: return $"伤害倍率{sign}{value}";
                case PartStat.CooldownPct: return $"冷却{sign}{value}";
                case PartStat.Count: return $"数量{sign}{value}";
                case PartStat.Pierce: return $"穿透{sign}{value}";
                case PartStat.RangePct: return $"攻击距离{sign}{value}";
                case PartStat.SpreadDeg: return $"散射{sign}{value}";
                case PartStat.DurationPct: return $"持续时间{sign}{value}";
                case PartStat.DamageIntervalPct: return $"伤害间隔{sign}{value}";
                case PartStat.KnockbackChance: return $"击退概率{sign}{value}";
                case PartStat.ArmorBreakChance: return $"破甲概率{sign}{value}";
                case PartStat.CoreTrigger: return $"武器核心触发率{sign}{value}";
                default: return "";
            }
        }

        private static bool IsPercent(PartStat stat)
        {
            switch (stat)
            {
                case PartStat.DamagePct:
                case PartStat.CooldownPct:
                case PartStat.RangePct:
                case PartStat.DurationPct:
                case PartStat.DamageIntervalPct:
                    return true;

                default:
                    return false;
            }
        }
    }
}
