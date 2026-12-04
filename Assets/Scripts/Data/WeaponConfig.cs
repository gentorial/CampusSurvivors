using UnityEngine;

namespace Campus
{
    /// <summary>武器类型 = 决定「怎么打」的行为分支</summary>
    public enum WeaponType
    {
        /// <summary>挥砍：以玩家为中心的扇形，瞬时判定</summary>
        Melee = 0,

        /// <summary>弹幕：扇形散射多发飞行物</summary>
        Barrage = 1,

        /// <summary>穿刺：单向高速多发，穿透力强</summary>
        Pierce = 2,

        /// <summary>地面：在目标附近生成持续区域</summary>
        Ground = 3,

        /// <summary>放置爆炸：扔到敌人脚下，倒计时后范围爆炸（民用C4）</summary>
        C4 = 4,

        /// <summary>回旋：飞出射程后折返（绿色圆圈）</summary>
        Boomerang = 5,

        /// <summary>环绕：绕玩家公转的本体，持续接触伤害</summary>
        Orbit = 6,
    }

    /// <summary>
    /// 一件武器的数值。
    ///
    /// 字段与《武器参数.xlsx》一一对应。
    /// 「伤害倍率」是相对玩家攻击力的倍率：
    ///   实际伤害 = 玩家攻击力 × damageMultiplier
    /// 这样武器表可以脱离玩家成长单独平衡。
    ///
    /// 【为什么武器是资产而不是代码】
    ///  表里 5 行武器只有 4 种行为（B_01/B_02 都是弹幕，只是数值不同）。
    ///  做成资产后，加一把新武器 = 新建一个 .asset，不改一行代码。
    /// </summary>
    [CreateAssetMenu(fileName = "WeaponConfig", menuName = "Campus/武器配置", order = 2)]
    public sealed class WeaponConfig : ScriptableObject
    {
        [Header("身份")]
        [Tooltip("表格编号，例如 A_01")]
        public string weaponId = "A_01";

        public string displayName = "挥砍";

        public WeaponType type = WeaponType.Melee;

        /// <summary>武器稀有度（决定卡面档位与掉落权重）：Core=白 Rare=蓝 Epic=紫 Legendary=橙</summary>
        public CardTier cardTier = CardTier.Rare;

        [Header("美术（可选）")]
        [Tooltip("武器图标（商店/UI 显示用）。留空 = 用程序化占位")]
        public Sprite icon;

        [Tooltip("弹道贴图。留空 = 用纯色圆形占位")]
        public Sprite projectileSprite;

        [Tooltip("近战挥砍特效贴图（Ring 替代品）。留空 = 用程序生成的圆环")]
        public Sprite sweepSprite;

        [Tooltip("地面区域贴图。留空 = 用纯色圆形占位")]
        public Sprite groundSprite;

        [Header("数值")]
        [Tooltip("伤害倍率：实际伤害 = 玩家攻击力 × 本值")]
        public float damageMultiplier = 1.2f;

        [Tooltip("冷却（秒）")]
        public float cooldown = 1f;

        [Tooltip("射程/半径（米）")]
        public float range = 2.5f;

        [Tooltip("扇形张角（度）。360 = 全向")]
        public float angle = 120f;

        [Tooltip("同一次攻击的投射物/区域数量")]
        public int count = 1;

        [Tooltip("穿透次数。-1 = 无限穿透")]
        public int pierce = -1;

        [Tooltip("投射物速度（米/秒）。0 = 瞬发")]
        public float projectileSpeed = 0f;

        [Tooltip("触发系数：影响寒冷/击退等附加效果的触发概率倍率")]
        public float triggerFactor = 1f;

        [Header("击退")]
        [Tooltip("击退触发概率（0~1）")]
        public float knockbackChance = 0.3f;

        [Tooltip("击退强度（米）")]
        public float knockbackForce = 1.5f;

        [Header("破甲")]
        [Tooltip("破甲触发概率（0~1）")]
        public float armorBreakChance = 0.2f;

        [Tooltip("破甲数值：临时降低目标防御力")]
        public float armorBreakValue = 2f;

        [Header("持续区域（Ground 类型用）")]
        [Tooltip("区域持续时间（秒）")]
        public float duration = 0f;

        [Tooltip("区域内的伤害间隔（秒）")]
        public float damageInterval = 0f;

        [Header("表现")]
        public Color color = new Color(1f, 0.72f, 0.30f, 1f);

        // ── 派生 ──

        [Tooltip("随机弹种：填了就从里面随机挑一个当这一发的贴图（超计算机的符号弹）")]
        public Sprite[] altProjectiles;

        [Tooltip("与 altProjectiles 一一对应的伤害倍率（每发伤害不同）")]
        public float[] altDamageMultipliers;

        [Tooltip("环绕武器：公转半径（米）")]
        public float orbitRadius = 2f;

        [Tooltip("环绕武器：每秒转动角度")]
        public float orbitSpinSpeed = 240f;

        [Tooltip("环绕武器本体贴图（留空用图标）")]
        public Sprite orbitSprite;

        [Tooltip("环绕武器是否挡住敌人子弹")]
        public bool orbitBlocksBullets = false;

        /// <summary>三选一卡片上的一句特点描述（例如：环绕伤害并格挡子弹）。</summary>
        public string cardHint;

        [Tooltip("环绕武器接触伤害的半径（米）")]
        public float orbitHitRadius = 0.55f;

        public bool IsUnlimitedPierce => pierce < 0;

        public float SafeRange => Mathf.Max(0.2f, range);

        public float SafeCooldown => Mathf.Max(0.05f, cooldown);

        /// <summary>扇形半角，用 cos 比较省一次 acos</summary>
        public float HalfAngleCos
        {
            get
            {
                float half = Mathf.Clamp(angle, 0f, 360f) * 0.5f;

                if (half >= 179f) return -1f;   // 全向

                return Mathf.Cos(half * Mathf.Deg2Rad);
            }
        }
    }
}
