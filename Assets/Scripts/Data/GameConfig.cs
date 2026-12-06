using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 全局玩法数值配置。
    ///
    /// 【为什么集中在一个 SO 而不是散落成常量】
    ///  调平衡时只改一个文件，不用重新编译；
    ///  策划/美术也能直接改，不需要动代码。
    ///  所有字段都有默认值，所以即使没人创建资产，
    ///  GameBootstrap 也会用内存默认值跑起来（不会因为缺资产就黑屏）。
    /// </summary>
    [CreateAssetMenu(fileName = "GameConfig", menuName = "Campus/游戏配置", order = 0)]
    public sealed class GameConfig : ScriptableObject
    {
        [Header("玩家")]
        [Tooltip("移动速度（米/秒）")]
        public float playerMoveSpeed = 5f;

        [Tooltip("最大生命值")]
        public float playerMaxHealth = 100f;

        [Tooltip("玩家判定半径（米）")]
        public float playerRadius = 0.32f;

        [Tooltip("自动拾取经验球的半径（米）")]
        public float pickupRadius = 2.6f;

        [Tooltip("受伤后的无敌时间（秒）")]
        public float invulnerableDuration = 0.5f;

        [Header("美术（可选）")]
        [Tooltip("玩家角色贴图。留空 = 用绿色方块占位。\n" +
                 "图片会按 playerRadius 自动缩放，不需要精确对齐像素。")]
        public Sprite playerSprite;

        [Tooltip("经验球贴图。留空 = 用黄色菱形占位")]
        public Sprite xpOrbSprite;

        [Header("特效占位（可选，留空用程序化图形）")]
        [Tooltip("爆发 / 扩散环贴图。毒传播、冰爆、沉默光环、寒潮都用它")]
        public Sprite vfxRingSprite;

        [Tooltip("状态小标记贴图。中毒 / 余烬这类持续状态的跳动标记")]
        public Sprite vfxMarkSprite;

        [Tooltip("爆发环的默认颜色")]
        public Color vfxRingColor = new Color(0.85f, 0.95f, 1f, 0.85f);

        [Header("核心")]
        [Tooltip("开局是否直接装备火焰核心。\n" +
                 "关掉时火焰核心作为「新核心」出现在升级三选一里。")]
        public bool startWithFireCore = false;

        [Header("玩家战斗属性")]
        [Tooltip("基础攻击力。武器伤害 = 攻击力 × 武器伤害倍率 × 等级成长")]
        public float playerBaseAttack = 10f;

        [Tooltip("每升一级攻击力成长（占基础值的比例）。0.15 = 每级 +15%")]
        public float playerAttackPerLevel = 0.15f;

        [Tooltip("护甲：走 d/(d+100) 减伤曲线")]
        public float playerBaseDefense = 0f;

        [Tooltip("每升一级增加的基础防御（护甲）")]
        public float playerDefensePerLevel = 1f;

        [Tooltip("每升一级增加的基础最大生命值")]
        public float playerMaxHealthPerLevel = 2f;

        [Tooltip("物理抗性（百分数）")]
        public float playerPhysicalResist = 0f;

        [Tooltip("元素抗性（百分数）")]
        public float playerElementResist = 0f;

        [Tooltip("暴击率")]
        [Range(0f, 1f)]
        public float playerCritChance = 0.05f;

        [Tooltip("暴击伤害倍率")]
        public float playerCritMultiplier = 1.5f;

        [Header("武器装载")]
        [Tooltip("开局自带的武器 id（对应 Assets/Data/Weapons 下的 weaponId）")]
        public string[] defaultWeaponIds = new[] { "A_01" };

        [Tooltip("最多同时装备几把武器")]
        public int maxWeaponSlots = 4;

        [Header("经济")]

        [Header("武器 A：墨水弹")]
        public float projectileDamage = 8f;
        public float projectileSpeed = 13f;
        public float projectileInterval = 0.5f;
        public float projectileRadius = 0.16f;
        public float projectileLifeTime = 1.8f;

        [Tooltip("穿透次数：0 = 命中即消失")]
        public int projectilePierce = 0;

        [Header("武器 B：挥砍")]
        public float meleeDamage = 15f;
        public float meleeInterval = 1.0f;

        [Tooltip("挥砍半径（米）")]
        public float meleeRadius = 2.4f;

        [Tooltip("挥砍张角（度）")]
        public float meleeAngle = 130f;

        [Header("经验 / 升级")]
        [Tooltip("升到 2 级需要的经验")]
        public float baseXpToLevel = 5f;

        [Tooltip("每级所需经验的增长倍率")]
        public float xpGrowth = 1.35f;

        [Tooltip("一个经验球给多少经验")]
        public float xpPerOrb = 1f;

        [Header("刷怪")]
        [Tooltip("开局刷怪间隔（秒）")]
        public float spawnStartInterval = 1.1f;

        [Tooltip("最难时的刷怪间隔（秒）")]
        public float spawnMinInterval = 0.22f;

        [Tooltip("从开局到最难需要多少秒")]
        public float spawnRampSeconds = 240f;

        [Tooltip("开局同屏上限")]
        public int startMaxAlive = 15;

        [Tooltip("最终同屏上限")]
        public int finalMaxAlive = 80;

        [Tooltip("生成点超出屏幕边缘的距离（米）")]
        public float spawnMargin = 1.5f;

        [Tooltip("生成半径硬下限（米）。保证生成点一定在视野外，与屏幕宽高比无关")]
        public float spawnSafeRadius = 12f;

        [Header("局内商店（大纲第 5 节）")]

        [Header("相机 / 画面")]
        [Tooltip("正交相机半高（米）。数值越大视野越远")]
        public float cameraSize = 6f;

        public Color backgroundColor = new Color(0.10f, 0.12f, 0.16f, 1f);

        [Header("调试")]
        [Tooltip("每秒打印一次运行状态")]
        public bool logStatus = true;

        [Header("地图")]
        [Tooltip("开局地图 id。对应 Assets/Resources/Maps/<id>.json；留空时默认 sakura_avenue")]
        public string startMapId = "sakura_avenue";

        // ── 派生计算 ────────────────────────────────

        /// <summary>从 level 升到 level+1 需要多少经验</summary>
        public float XpToNext(int level)
        {
            if (level < 1) level = 1;

            // 前期快、后期慢：指数成长但斜率渐进（level^1.35），
            // 目标是单局 18~20 分钟落到 38~58 级。
            // 后期更吃力：指数 1.35 → 1.5（前期手感几乎不变，20 级后需求明显上升）
            float curve = baseXpToLevel * Mathf.Pow(Mathf.Max(1f, level), 1.5f);

            return Mathf.Max(1f, curve);
        }

        /// <summary>按已进行时间算当前的刷怪间隔</summary>
        public float SpawnIntervalAt(float elapsed)
        {
            if (spawnRampSeconds <= 0f) return spawnMinInterval;

            float t = Mathf.Clamp01(elapsed / spawnRampSeconds);

            return Mathf.Lerp(spawnStartInterval, spawnMinInterval, t);
        }

        /// <summary>按已进行时间算当前的同屏上限</summary>
        public int MaxAliveAt(float elapsed)
        {
            if (spawnRampSeconds <= 0f) return finalMaxAlive;

            float t = Mathf.Clamp01(elapsed / spawnRampSeconds);

            return Mathf.RoundToInt(Mathf.Lerp(startMaxAlive, finalMaxAlive, t));
        }
    }
}
