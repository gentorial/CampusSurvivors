using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 默认内容工厂 —— 全部默认数值的唯一来源。
    ///
    /// ════════════════════════════════════════════════════════════
    /// 【为什么运行时要能凭空造出这些东西】
    ///  工程里一个 .asset 都没有时（刚 clone、或者用户没跑过生成菜单），
    ///  按 Play 也必须能玩。所以默认值必须存在于代码里。
    ///
    /// 【为什么编辑器的资产生成也调这里】
    ///  如果运行时一份、编辑器再写一份，两边一定会漂移：
    ///  改了代码没改生成器，结果"编辑器建的资产"和"运行时兜底"数值不一样，
    ///  排查起来极其恶心。所以两边共用这一个类。
    ///
    /// 数据来自《敌人信息.xlsx》《武器参数.xlsx》《技能.xlsx》
    /// 与《冰霜核心天赋树设计.pdf》。换算说明见各方法注释。
    /// ════════════════════════════════════════════════════════════
    /// </summary>
    public static class DefaultContent
    {
        /// <summary>玩家初始移速。表格里移速 100 = 本值。</summary>
        public const float PlayerBaseSpeed = 5f;

        // ════════════════════════════════════════════════════
        //  游戏配置
        // ════════════════════════════════════════════════════

        public static GameConfig CreateGameConfig()
        {
            var c = ScriptableObject.CreateInstance<GameConfig>();
            c.name = "GameConfig";

            // 开局只给一把近战（设计文档第 11 节的实现顺序：
            // 武器先做近战和弹幕，其余类型等这两把手感稳定再加）。
            //
            // 只给一把是刻意的：空槽 = 升级空间。
            // 第 2 把武器由升级三选一保底给出（见 TalentPanel），
            // 玩家在最迟第 2 次升级就能拿到弹幕，而不是开局全塞满。
            c.defaultWeaponIds = new[] { "A_01" };

            return c;
        }

        // ════════════════════════════════════════════════════
        //  敌人（《敌人信息.xlsx》10 种）
        // ════════════════════════════════════════════════════

        public static EnemyConfig[] CreateEnemies()
        {
            return new[]
            {
                // Enemy_A_A_001  数学分析
                Enemy("Enemy_A_A_001", "数学分析", EnemyRank.Normal, new Color(0.93f, 0.52f, 0.62f),
                    110, 220, 0, 15, 45, 16, 1, 14, 20,
                        physRes: 20, kbRes: 30, aggro: 10, atkRange: 0),

                // Enemy_A_A_002  线性代数
                Enemy("Enemy_A_A_002", "线性代数", EnemyRank.Normal, new Color(0.93f, 0.52f, 0.62f),
                    95, 160, 10, 8, 60, 12, 1, 13, 19,
                        physRes: 10, kbRes: 10, aggro: 15, atkRange: 6,
                        skills: new[] { "Enemy_skill_scatter3" }, weights: new[] { 100f }),

                // Enemy_A_A_003  程序设计
                Enemy("Enemy_A_A_003", "程序设计", EnemyRank.Normal, new Color(0.93f, 0.52f, 0.62f),
                    90, 90, 12, 0, 65, 5, 1, 12, 18,
                        aggro: 16, atkRange: 8, skills: new[] { "Enemy_skill_shot_heavy" },
                        weights: new[] { 100f }),

                // Enemy_A_A_004  习概
                Enemy("Enemy_A_A_004", "习概", EnemyRank.Normal, new Color(0.93f, 0.52f, 0.62f),
                    55, 55, 5, 0, 110, 5, 1, 8, 10,
                        elemRes: -20, aggro: 12, atkRange: 0),

                // Enemy_A_B_001  期中考试
                Enemy("Enemy_A_B_001", "普通化学原理", EnemyRank.Elite, new Color(0.93f, 0.52f, 0.62f),
                    130, 520, 14, 12, 45, 15, 1, 42, 70,
                        physRes: 10, elemRes: 10, statusRes: 10,
                        kbRes: 25, aggro: 12, atkRange: 3,
                        skills: new[] { "Enemy_skill_cone_wide" }, weights: new[] { 100f }),

// Enemy_B_A_001  白鹭
                Enemy("Enemy_B_A_001", "白鹭", EnemyRank.Normal, new Color(0.42f, 0.70f, 0.90f),
                    80, 130, 14, 5, 60, 8, 1, 15, 24,
                        aggro: 20, atkRange: 6, skills: new[] { "Enemy_skill_shot_heavy" },
                        weights: new[] { 100f }, waterOnly: true),

                // Enemy_B_A_002  湖鸥
                Enemy("Enemy_B_A_002", "湖鸥", EnemyRank.Normal, new Color(0.42f, 0.70f, 0.90f),
                    85, 150, 10, 6, 75, 8, 1, 16, 30,
                        aggro: 14, atkRange: 6, mode: MoveMode.Orbit,
                        skills: new[] { "Enemy_skill_scatter3" }, weights: new[] { 100f }, flying: true),

                // Enemy_B_A_003  麻雀
                Enemy("Enemy_B_A_003", "麻雀", EnemyRank.Normal, new Color(0.42f, 0.70f, 0.90f),
                    70, 110, 9, 3, 95, 7, 1, 14, 26,
                        aggro: 15, atkRange: 5, skills: new[] { "Enemy_skill_shot_fast" },
                        weights: new[] { 100f }, flying: true),

                // Enemy_B_A_004  黑天鹅
                Enemy("Enemy_B_A_004", "黑天鹅", EnemyRank.Normal, new Color(0.42f, 0.70f, 0.90f),
                    85, 260, 12, 6, 75, 12, 1, 17, 30,
                        kbRes: 10, aggro: 14, atkRange: 4,
                        skills: new[] { "Enemy_skill_charge_short" }, weights: new[] { 100f }, waterOnly: true),

                // Enemy_B_B_001  大白鹅
                Enemy("Enemy_B_B_001", "大白鹅", EnemyRank.Elite, new Color(0.42f, 0.70f, 0.90f),
                    95, 340, 16, 14, 50, 12, 1, 24, 37,
                        physRes: 15, elemRes: 10, statusRes: 10,
                        kbRes: 30, aggro: 18, atkRange: 3.4f,
                        skills: new[] { "Enemy_skill_spike_fast" }, weights: new[] { 100f }, waterOnly: true),

// Enemy_C_A_001  早八广播（群体回血）
                Enemy("Enemy_C_A_001", "早八广播", EnemyRank.Normal, new Color(0.72f, 0.60f, 0.95f),
                    95, 260, 6, 12, 26.25f, 8, 1, 18, 28,
                        physRes: 10, kbRes: 30, aggro: 11, atkRange: 3.5f,
                        skills: new[] { "Enemy_skill_ally_heal" }, weights: new[] { 100f }),

                // Enemy_C_A_002  应援花坛（无技能，纯肉挡路）
                Enemy("Enemy_C_A_002", "应援花坛", EnemyRank.Normal, new Color(0.72f, 0.60f, 0.95f),
                    100, 360, 4, 20, 22.5f, 9, 1, 16, 26,
                        physRes: 25, kbRes: 55, aggro: 9, atkRange: 0),

                // Enemy_C_A_003  补光灯柱（群体加速）
                Enemy("Enemy_C_A_003", "补光灯柱", EnemyRank.Normal, new Color(0.72f, 0.60f, 0.95f),
                    85, 210, 5, 10, 30f, 8, 1, 16, 25,
                        physRes: 10, kbRes: 25, aggro: 12, atkRange: 4,
                        skills: new[] { "Enemy_skill_ally_haste" }, weights: new[] { 100f }),

                // Enemy_C_A_004  守门石狮（无技能，靠撞击）
                Enemy("Enemy_C_A_004", "守门石狮", EnemyRank.Normal, new Color(0.72f, 0.60f, 0.95f),
                    105, 400, 10, 22, 33.75f, 15, 1, 17, 27,
                        physRes: 20, kbRes: 45, aggro: 13, atkRange: 0),

                // Enemy_C_B_001  校庆铜像（群体回血 + 加攻）
                Enemy("Enemy_C_B_001", "校庆铜像", EnemyRank.Elite, new Color(0.72f, 0.60f, 0.95f),
                    130, 1400, 12, 28, 22.5f, 18, 1, 60, 105,
                        physRes: 20, elemRes: 10, kbRes: 60,
                        aggro: 10, atkRange: 4,
                        skills: new[] { "Enemy_skill_ally_rally" }, weights: new[] { 100f }),

// Enemy_D_A_001  油条
                Enemy("Enemy_D_A_001", "饺子", EnemyRank.Normal, new Color(0.95f, 0.62f, 0.26f),
                    90, 150, 12, 6, 60, 10, 1, 14, 22,
                        aggro: 16, atkRange: 3.4f,
                        skills: new[] { "Enemy_skill_charge_short" }, weights: new[] { 100f }),

                // Enemy_D_A_002  半根油条
                Enemy("Enemy_D_A_002", "烧卖", EnemyRank.Normal, new Color(0.95f, 0.62f, 0.26f),
                    70, 90, 8, 4, 75, 8, 1, 11, 17,
                        aggro: 16, atkRange: 3.2f,
                        skills: new[] { "Enemy_skill_cone_wide" }, weights: new[] { 100f }),

                // Enemy_D_A_003  面条
                Enemy("Enemy_D_A_003", "淮南牛肉汤", EnemyRank.Normal, new Color(0.95f, 0.62f, 0.26f),
                    95, 170, 10, 8, 50, 10, 1, 15, 23,
                        kbRes: 10, aggro: 12, atkRange: 3,
                        skills: new[] { "Enemy_skill_cone_wide" }, weights: new[] { 100f }),

                // Enemy_D_A_004  打饭阿姨
                Enemy("Enemy_D_A_004", "瓦香鸡米饭", EnemyRank.Normal, new Color(0.95f, 0.62f, 0.26f),
                    100, 240, 14, 10, 45, 12, 1, 18, 28,
                        aggro: 12, atkRange: 3,
                        skills: new[] { "Enemy_skill_cone_wide" }, weights: new[] { 100f }),

                // Enemy_D_B_001  热汤锅
                Enemy("Enemy_D_B_001", "泔水桶", EnemyRank.Elite, new Color(0.95f, 0.62f, 0.26f),
                    120, 700, 22, 18, 40, 18, 1, 52, 90,
                        physRes: 20, elemRes: 10, kbRes: 40,
                        aggro: 16, atkRange: 5,
                        skills: new[] { "Enemy_skill_charge_long", "Enemy_skill_cone_wide" },
                        weights: new[] { 50f, 50f }),

// Enemy_E_A_001  篮球少年
                Enemy("Enemy_E_A_001", "篮球少年", EnemyRank.Normal, new Color(0.45f, 0.80f, 0.55f),
                    108, 260, 16, 4, 78.75f, 12, 1, 20, 30,
                        aggro: 16, atkRange: 7,
                        skills: new[] { "Enemy_skill_basketball" },
                        weights: new[] { 100f }, bottomAligned: true),

                // Enemy_E_A_002  帅气大叔
                Enemy("Enemy_E_A_002", "帅气大叔", EnemyRank.Normal, new Color(0.45f, 0.80f, 0.55f),
                    114, 520, 30, 20, 45, 20, 1, 34, 48,
                        physRes: 10, kbRes: 20, aggro: 12, atkRange: 0, bottomAligned: true),

                // Enemy_E_A_003  奶龙
                Enemy("Enemy_E_A_003", "奶龙", EnemyRank.Normal, new Color(0.45f, 0.80f, 0.55f),
                    114, 340, 18, 10, 41.25f, 14, 1, 24, 36,
                        kbRes: 20, aggro: 12, atkRange: 3.2f,
                        skills: new[] { "Enemy_skill_sonic_ring" }, weights: new[] { 100f }, bottomAligned: true),

                // Enemy_E_A_004  凑企鹅
                Enemy("Enemy_E_A_004", "凑企鹅", EnemyRank.Normal, new Color(0.45f, 0.80f, 0.55f),
                    96, 300, 16, 8, 52.5f, 12, 1, 22, 34,
                        aggro: 14, atkRange: 6,
                        skills: new[] { "Enemy_skill_penguin_kick" }, weights: new[] { 100f }, bottomAligned: true),

                // Enemy_E_B_001  体测裁判
                Enemy("Enemy_E_B_001", "体测裁判", EnemyRank.Elite, new Color(0.45f, 0.80f, 0.55f),
                    120, 850, 28, 20, 48.75f, 20, 0.8f, 70, 130,
                        elemRes: 20, statusRes: 20, kbRes: 60,
                        ctrlRes: 20, aggro: 16, atkRange: 3.2f,
                        mode: MoveMode.Chase, skills: new[] { "Enemy_skill_charge_short" }, weights: new[] { 100f }),

// Enemy_B_BOSS_001  鸽王（水上报告厅 BOSS）
                Enemy("Enemy_B_BOSS_001", "鸽王", EnemyRank.Boss, new Color(0.85f, 0.9f, 0.95f),
                    230, 4200, 24, 20, 60, 24, 1, 230, 460,
                        physRes: 10, elemRes: 10, kbRes: 70, ctrlRes: 50,
                        aggro: 16, atkRange: 6,
                        skills: new[] { "Enemy_skill_summon_bird", "Enemy_skill_scatter3" },
                        weights: new[] { 50f, 50f }),

                // Enemy_C_BOSS_001  郭沫若雕像（广场 BOSS）
                Enemy("Enemy_C_BOSS_001", "郭沫若雕像", EnemyRank.Boss, new Color(0.65f, 0.72f, 0.9f),
                    260f, 4800, 28, 26, 30f, 32, 1, 240, 480,
                        physRes: 25, elemRes: 15, kbRes: 100, ctrlRes: 90,
                        aggro: 14, atkRange: 5,
                        skills: new[] { "Enemy_skill_cone_wide", "Enemy_skill_shot_heavy" },
                        weights: new[] { 60f, 40f }),

                // Enemy_A_BOSS_001  期中考试（樱花大道 BOSS）
                Enemy("Enemy_A_BOSS_001", "期中考试", EnemyRank.Boss, new Color(0.95f, 0.45f, 0.45f),
                    330, 3600, 22, 18, 30, 26, 1, 220, 420,
                        physRes: 10, elemRes: 10, kbRes: 60, ctrlRes: 40,
                        aggro: 16, atkRange: 5,
                        skills: new[] { "Enemy_skill_cone_wide", "Enemy_skill_shot_heavy" },
                        weights: new[] { 60f, 40f }),

                // Enemy_D_BOSS_001  食堂阿姨（食堂 BOSS）
                Enemy("Enemy_D_BOSS_001", "食堂阿姨", EnemyRank.Boss, new Color(0.95f, 0.62f, 0.26f),
                    165, 21000, 26, 22, 32, 28, 1, 240, 480,
                        physRes: 20, elemRes: 10, kbRes: 70, ctrlRes: 40,
                        aggro: 15, atkRange: 4.5f,
                        skills: new[] { "Enemy_skill_summon_noodle", "Enemy_skill_cone_wide" },
                        weights: new[] { 50f, 50f }),

                // Enemy_E_BOSS_001  狂野足球（操场 BOSS）
                Enemy("Enemy_E_BOSS_001", "狂野足球", EnemyRank.Boss, new Color(0.95f, 0.95f, 0.98f),
                    250f, 26000, 30, 24, 100f, 30, 1, 260, 520,
                        physRes: 15, elemRes: 15, kbRes: 90, ctrlRes: 80,
                        aggro: 18, atkRange: 6,
                        skills: new[] { "Enemy_skill_cone_wide" },
                        weights: new[] { 100f }),

                // ── F 图：KTX 实验大厅（难度 Ⅳ · 聚变终局） ──
                // Enemy_F_A_001  真空法兰轮
                Enemy("Enemy_F_A_001", "真空法兰轮", EnemyRank.Normal, new Color(0.68f, 0.78f, 0.88f),
                    105f, 110, 14, 8, 95f, 14, 1, 28, 44,
                        kbRes: 20, aggro: 14, atkRange: 0),

                // Enemy_F_A_002  失控等离子团
                Enemy("Enemy_F_A_002", "失控等离子团", EnemyRank.Normal, new Color(0.74f, 0.44f, 1f),
                    100f, 85, 18, 4, 105f, 18, 0.9f, 30, 46,
                        elemRes: 15, aggro: 14, atkRange: 3.4f,
                        skills: new[] { "Enemy_skill_sonic_ring" }, weights: new[] { 100f }),

                // Enemy_F_A_003  激光诊断仪
                Enemy("Enemy_F_A_003", "激光诊断仪", EnemyRank.Normal, new Color(0.35f, 0.92f, 0.96f),
                    108f, 95, 15, 6, 75f, 12, 1, 30, 46,
                        aggro: 15, atkRange: 7.5f,
                        skills: new[] { "Enemy_skill_shot_fast" }, weights: new[] { 100f }),

                // Enemy_F_A_004  储能电容块
                Enemy("Enemy_F_A_004", "储能电容块", EnemyRank.Normal, new Color(0.32f, 0.56f, 0.88f),
                    125f, 210, 16, 18, 65f, 22, 1, 36, 54,
                        physRes: 15, kbRes: 50, aggro: 13, atkRange: 6f,
                        skills: new[] { "Enemy_skill_shot_heavy" }, weights: new[] { 100f }),

                // Enemy_F_B_001  FPGA 反馈哨兵（KTX 精英）
                Enemy("Enemy_F_B_001", "FPGA 反馈哨兵", EnemyRank.Elite, new Color(0.66f, 0.42f, 0.98f),
                    145f, 1150, 24, 20, 85f, 24, 0.85f, 95, 170,
                        physRes: 15, elemRes: 20, statusRes: 25, kbRes: 70, ctrlRes: 40,
                        aggro: 16, atkRange: 6f,
                        skills: new[] { "Enemy_skill_ally_rally", "Enemy_skill_scatter3" },
                        weights: new[] { 45f, 55f }),

                // Enemy_F_BOSS_001  KTX · 科大一环（终极 BOSS）
                Enemy("Enemy_F_BOSS_001", "KTX · 科大一环", EnemyRank.Boss, new Color(0.76f, 0.48f, 1f),
                    360f, 140000, 30, 28, 40f, 34, 1f, 420, 840,
                        physRes: 20, elemRes: 20, statusRes: 30, kbRes: 100, ctrlRes: 90,
                        aggro: 22, atkRange: 8f),

};
        }

        /// <summary>按地图编号前缀取难度系数（A = 第一张图，降到 80%）</summary>
        private static float RegionDifficulty(string id)
        {
            if (string.IsNullOrEmpty(id)) return 1f;

            if (id.StartsWith("Enemy_A_")) return 0.6f;   // 第一张图：基础 80% 再降 25%

            return 1f;
        }

        private static EnemyConfig Enemy(
            string id, string name, EnemyRank rank, Color color,
            float sizePercent, float hp, float attack, float defense, float speedPercent,
            float contactDamage, float contactInterval, float xp, float bonusXp,
            float physRes = 0f, float elemRes = 0f, float statusRes = 0f,
            float kbRes = 0f, float ctrlRes = 0f,
            float aggro = 10f, float atkRange = 0f,
            float retreatTrig = 0f, float retreatDist = 0f,
            MoveMode mode = MoveMode.Chase,
            string[] skills = null, float[] weights = null,
            bool flying = false, bool waterOnly = false, bool bottomAligned = false)
        {
            var e = ScriptableObject.CreateInstance<EnemyConfig>();

            e.name = "EnemyConfig_" + id;
            e.enemyId = id;
            e.displayName = name;
            e.rank = rank;
            e.color = color;

            // 敌人贴图：Resources/Art/Enemies/<enemyId>.png，没有图就退回纯色圆形占位
            e.sprite = Resources.Load<Sprite>("Art/Enemies/" + id)
                ?? Resources.Load<Sprite>("Art/Enemies/" + id + "_0");
            e.flying = flying;
            e.waterOnly = waterOnly;
            e.bottomAligned = bottomAligned;

            // 体积：表里 100 = 玩家长宽 1 米
            // 体积：表里 100 = 玩家 1 米；再乘 1.45 让杂兵看起来接近主角的 80%
            e.sizeMeters = sizePercent / 100f * 1.45f;

            // waterSizeBuff：水上报告厅的非 BOSS 怪体积 +25%
            if (id.StartsWith("Enemy_B_") && rank != EnemyRank.Boss) e.sizeMeters *= 1.25f;

            // 分区难度系数：A 樱花大道是第一张图，整体降到 60%
            float diff = RegionDifficulty(id);

            e.maxHealth = hp * diff;
            e.attackPower = attack * diff;
            e.defense = defense * diff;

            // tierBCBuff：第二/第三张地图（B 水上报告厅、C 郭沫若广场）难度上调
            // 放在基础值赋值之后，避免被覆盖。
            if (id.StartsWith("Enemy_B_") && rank != EnemyRank.Boss)
            {
                e.maxHealth *= 1.25f;
                e.attackPower *= 1.15f;
            }

            // sportsBuff：操场（E 图）的小怪与精英，血量与体积各 +25%（BOSS 不动）
            if (id.StartsWith("Enemy_E_") && rank != EnemyRank.Boss)
            {
                e.maxHealth *= 1.25f;
                e.sizeMeters *= 1.25f;
            }

            if (id.StartsWith("Enemy_C_") && rank != EnemyRank.Boss)
            {
                e.maxHealth *= 1.35f;
                e.attackPower *= 1.25f;
            }

            // ktxBuff：KTX 实验大厅（F 图）非 BOSS 敌人终局高压倍率：血量 ×8.0 / 攻击 ×2.5 / 防御 ×1.5 / 体积 ×1.10
            if (id.StartsWith("Enemy_F_") && rank != EnemyRank.Boss)
            {
                e.maxHealth *= 8.0f;
                e.attackPower *= 2.5f;
                e.defense *= 1.5f;
                e.sizeMeters *= 1.10f;
            }

            if (rank == EnemyRank.Boss)
            {
                if (id.StartsWith("Enemy_B_")) e.maxHealth *= 1.2f;
                if (id.StartsWith("Enemy_C_")) e.maxHealth *= 1.3f;
            }

            // 移速：表里 100 = 玩家初始 5 m/s
            e.moveSpeed = speedPercent / 100f * PlayerBaseSpeed;

            e.contactDamage = contactDamage * diff;
            if (id.StartsWith("Enemy_F_") && rank != EnemyRank.Boss) e.contactDamage *= 2.0f;
            e.contactInterval = contactInterval;

            e.xpReward = xp;
            e.bonusXp = bonusXp;

            e.physicalResist = physRes;
            e.elementResist = elemRes;
            e.statusResist = statusRes;
            e.knockbackResistance = kbRes;
            e.controlResist = ctrlRes;

            e.aggroRange = aggro;
            e.attackRange = atkRange;
            e.retreatTriggerRange = retreatTrig;
            e.retreatDistance = retreatDist;
            e.moveMode = mode;

            e.skillIds = skills ?? new string[0];
            e.skillWeights = weights ?? new float[0];

            // 普通敌人按稀有度给权重：越强越少见
            e.spawnWeight = rank == EnemyRank.Boss ? 0.2f
                : rank == EnemyRank.Elite ? 3f
                : 10f;

            return e;
        }

        // ════════════════════════════════════════════════════
        //  武器（《武器参数.xlsx》5 种）
        // ════════════════════════════════════════════════════

        public static WeaponConfig[] CreateWeapons()
        {
            var weapons = new[]
            {
                // A_01 挥砍：倍率 1.2 / CD 1 / 半径2.5 120度 / 无限穿透
                Weapon("A_01", "超重书包", WeaponType.Melee,
                    damageMultiplier: 1.2f, cooldown: 1f, range: 2.5f, angle: 120f,
                    count: 1, pierce: -1, speed: 0f, trigger: 1f,
                    kbChance: 0.3f, kbForce: 1.5f, armorChance: 0.2f, armorValue: 2f,
                    color: new Color(1f, 0.72f, 0.30f, 1f), tier: CardTier.Core),

                // B_01 弹幕：倍率 0.4 / CD 1.2 / 射程10 60度 / 5发 / 0穿透 / 5 m/s
                Weapon("B_01", "粉笔弹幕", WeaponType.Barrage,
                    damageMultiplier: 0.4f, cooldown: 1.2f, range: 10f, angle: 60f,
                    count: 5, pierce: 0, speed: 5f, trigger: 0.6f,
                    kbChance: 0.2f, kbForce: 0.4f, armorChance: 0.1f, armorValue: 1f,
                    color: new Color(0.45f, 0.75f, 1f, 1f), tier: CardTier.Core),

                // B_03 弹幕：倍率 2.5 / CD 1.5 / 射程30 / 1发 / 1穿透 / 25 m/s
                Weapon("B_03", "点名粉笔头", WeaponType.Barrage,
                    damageMultiplier: 2.5f, cooldown: 1.5f, range: 30f, angle: 0f,
                    count: 1, pierce: 1, speed: 25f, trigger: 1f,
                    kbChance: 0.6f, kbForce: 0.5f, armorChance: 0.5f, armorValue: 3f,
                    color: new Color(0.95f, 0.95f, 1f, 1f), tier: CardTier.Epic),

                // C_01 穿刺：倍率 1.7 / CD 1.2 / 射程4 / 无限穿透 / 8 m/s
                Weapon("C_01", "钢笔直刺", WeaponType.Pierce,
                    damageMultiplier: 1.7f, cooldown: 1.2f, range: 4f, angle: 0f,
                    count: 1, pierce: -1, speed: 8f, trigger: 1f,
                    kbChance: 0.4f, kbForce: 1.5f, armorChance: 0.2f, armorValue: 2f,
                    color: new Color(0.35f, 0.90f, 0.85f, 1f), tier: CardTier.Rare),

                // D_01 地面：倍率 0.7 / CD 2 / 半径1.25 散射75 / 3块 / 持续2 / 间隔0.5
                Weapon("D_01", "也西湖墨渍", WeaponType.Ground,
                    damageMultiplier: 0.7f, cooldown: 2f, range: 1.25f, angle: 75f,
                    count: 3, pierce: -1, speed: 0f, trigger: 0.4f,
                    kbChance: 0f, kbForce: 0f, armorChance: 0.1f, armorValue: 1f,
                    duration: 2f, damageInterval: 0.5f,
                    color: new Color(0.55f, 0.35f, 0.85f, 0.45f), tier: CardTier.Rare),

                // D_02 水杯投手：地面（金色稀有度）—— 抛投大水杯砸地直伤，留下减速烧血且加速自身的大滩滚烫水渍
                Weapon("D_02", "水杯投手", WeaponType.Ground,
                    damageMultiplier: 2.2f, cooldown: 3.2f, range: 2.8f, angle: 50f,
                    count: 1, pierce: -1, speed: 9f, trigger: 0.6f,
                    kbChance: 0.35f, kbForce: 1.2f, armorChance: 0.2f, armorValue: 2f,
                    duration: 4f, damageInterval: 0.5f,
                    color: new Color(0.42f, 0.86f, 1f, 0.85f), tier: CardTier.Legendary),

                // C4_01 爆炸：扔到敌人脚下，倒计时 3 秒后范围爆炸（蓝色稀有度）
                Weapon("C4_01", "民用C4", WeaponType.C4,
                    damageMultiplier: 2.6f, cooldown: 5f, range: 4.5f, angle: 0f,
                    count: 1, pierce: 0, speed: 0f, trigger: 1f,
                    kbChance: 0.6f, kbForce: 2.5f, armorChance: 0.2f, armorValue: 2f,
                    color: new Color(0.45f, 0.78f, 1f, 1f), tier: CardTier.Rare),

                // F_01 回旋：飞到射程尽头再折返，往返各命中一次（紫色稀有度）
                Weapon("F_01", "绿色圆圈", WeaponType.Boomerang,
                    damageMultiplier: 1.6f, cooldown: 2.6f, range: 6.5f, angle: 0f,
                    count: 1, pierce: -1, speed: 9f, trigger: 1f,
                    kbChance: 0.25f, kbForce: 1.2f, armorChance: 0.1f, armorValue: 1f,
                    color: new Color(0.62f, 0.95f, 0.55f, 1f), tier: CardTier.Epic),

                // G_01 院士发射器：大范围弹幕群攻（橙色稀有度）
                Weapon("G_01", "院士发射器", WeaponType.Barrage,
                    damageMultiplier: 5.25f, cooldown: 3f, range: 12.5f, angle: 0f,
                    count: 1, pierce: 0, speed: 14f, trigger: 1f,
                    kbChance: 0.6f, kbForce: 2.4f, armorChance: 0.5f, armorValue: 4f,
                    color: new Color(1f, 0.55f, 0.2f, 1f), tier: CardTier.Legendary),

                // ── 新增具名武器（稀有度 D < C < B < A）──

                // A_03 物理学圣剑（撬棍）：倍率 1 / CD 0.5 / 半径1.0 120度 / 快速小挥砍
                Weapon("A_03", "物理学圣剑", WeaponType.Melee,
                    damageMultiplier: 1f, cooldown: 0.5f, range: 1f, angle: 120f,
                    count: 1, pierce: -1, speed: 0f, trigger: 1f,
                    kbChance: 0.3f, kbForce: 0.75f, armorChance: 0.35f, armorValue: 1f,
                    color: new Color(0.78f, 0.84f, 0.95f, 1f), tier: CardTier.Rare),

                // A_02《新华词典》：倍率 2.5 / CD 1.2 / 半径2.5 120度 / 重书砸
                Weapon("A_02", "新华词典", WeaponType.Melee,
                    damageMultiplier: 2.5f, cooldown: 1.2f, range: 2.5f, angle: 120f,
                    count: 1, pierce: -1, speed: 0f, trigger: 1f,
                    kbChance: 0.35f, kbForce: 1.5f, armorChance: 0.2f, armorValue: 3f,
                    color: new Color(0.35f, 0.62f, 0.95f, 1f), tier: CardTier.Rare),

// C_02 激光翻页笔：倍率 2.7 / CD 1.2 / 射程5 / 无限穿透 / 8 m/s
                Weapon("C_02", "激光翻页笔", WeaponType.Pierce,
                    damageMultiplier: 2.7f, cooldown: 1.2f, range: 5f, angle: 0f,
                    count: 1, pierce: -1, speed: 8f, trigger: 1f,
                    kbChance: 0.4f, kbForce: 1.5f, armorChance: 0.2f, armorValue: 2f,
                    color: new Color(1f, 0.35f, 0.4f, 1f), tier: CardTier.Rare),

                // E_01 旋转无人机：环绕，倍率 0.5 / 半径2 圆 / 接触间隔 0.5
                Weapon("E_01", "旋转无人机", WeaponType.Orbit,
                    damageMultiplier: 0.5f, cooldown: 0f, range: 2f, angle: 360f,
                    count: 1, pierce: -1, speed: 0f, trigger: 0.4f,
                    kbChance: 0.4f, kbForce: 0.5f, armorChance: 0.2f, armorValue: 1f,
                    damageInterval: 0.5f,
                    color: new Color(0.62f, 0.86f, 1f, 1f), tier: CardTier.Core),

                // E_02 旋转蜗壳：环绕，倍率 1.6 / 半径1.6 圆 / 接触间隔 1 / 挡子弹
                // B_04 某科学的超计算机：随机符号弹（伤害各不相同，由 altProjectiles 覆盖）
                Weapon("B_04", "某科学的超计算机", WeaponType.Barrage,
                    damageMultiplier: 1f, cooldown: 0.2f, range: 15f, angle: 60f,
                    count: 1, pierce: 0, speed: 18f, trigger: 1f,
                    kbChance: 0f, kbForce: 0f, armorChance: 0f, armorValue: 0f,
                    color: new Color(0.78f, 0.55f, 1f, 1f), tier: CardTier.Legendary),

                Weapon("E_02", "旋转蜗壳", WeaponType.Orbit,
                    damageMultiplier: 1.6f, cooldown: 0f, range: 1.6f, angle: 360f,
                    count: 1, pierce: -1, speed: 0f, trigger: 0.4f,
                    kbChance: 0f, kbForce: 0f, armorChance: 0.2f, armorValue: 3f,
                    damageInterval: 1f,
                    color: new Color(0.24f, 0.42f, 0.85f, 1f), tier: CardTier.Rare),
            };

            // 旋转蜗壳的环绕体：换成校徽
            var logo = Resources.Load<Sprite>("Art/Weapons/ustc_logo");

            for (int i = 0; i < weapons.Length; i++)
            {
                var w = weapons[i];

                if (w == null) continue;

                if (w.weaponId == "E_02") w.orbitSprite = logo;

                if (w.weaponId == "C4_01")
                {
                    // C4 扔出去的本体 = 充电宝贴图
                    var c4Art = Resources.Load<Sprite>("Art/Weapons/C4_01");

                    if (c4Art != null) w.projectileSprite = c4Art;
                }

                if (w.weaponId == "C_02")
                {
                    var beam = Resources.Load<Sprite>("Art/Bullets/laser_beam");

                    if (beam != null) w.projectileSprite = beam;
                }

                if (w.weaponId == "D_02")
                {
                    if (w.icon != null) w.projectileSprite = w.icon;

                    var puddle = Resources.Load<Sprite>("Art/Weapons/D_02_puddle");

                    if (puddle != null) w.groundSprite = puddle;
                }
            }


            // 三选一卡片上的"一句话特点"：让玩家一眼知道这把武器干什么
            var hints = new System.Collections.Generic.Dictionary<string, string>
            {
                { "A_01", "近战扇形攻击，可击退" },
                { "A_02", "近战攻击，穿透多个目标" },
                { "A_03", "近战范围更大" },
                { "B_01", "扇形发射多颗子弹" },
                { "B_03", "高频单发子弹" },
                { "B_04", "随机符号子弹，伤害不同" },
                { "C_01", "直线穿刺" },
                { "C_02", "直线激光，可穿透" },
                { "C4_01", "投掷后延迟爆炸" },
                { "D_01", "地面留下持续伤害区域" },
                { "D_02", "抛投水杯砸地直伤，水渍减速烧血并加速自身" },
                { "E_01", "环绕伤害并自动索敌" },
                { "E_02", "环绕伤害并格挡子弹" },
                { "F_01", "地面范围持续伤害" },
                { "G_01", "高倍率爆炸伤害" },
            };

            for (int i = 0; i < weapons.Length; i++)
            {
                var w = weapons[i];

                if (w == null) continue;

                if (hints.TryGetValue(w.weaponId, out var hint)) w.cardHint = hint;
            }

            return weapons;
        }

        private static WeaponConfig Weapon(
            string id, string name, WeaponType type,
            float damageMultiplier, float cooldown, float range, float angle,
            int count, int pierce, float speed, float trigger,
            float kbChance, float kbForce, float armorChance, float armorValue,
            float duration = 0f, float damageInterval = 0f, Color color = default,
            CardTier tier = CardTier.Rare)
        {
            var w = ScriptableObject.CreateInstance<WeaponConfig>();

            w.name = "WeaponConfig_" + id;
            w.weaponId = id;
            w.displayName = name;
            w.type = type;
            w.cardTier = tier;
            w.damageMultiplier = damageMultiplier;
            w.cooldown = cooldown;
            w.range = range;
            w.angle = angle;
            w.count = count;
            w.pierce = pierce;
            w.projectileSpeed = speed;
            w.triggerFactor = trigger;
            w.knockbackChance = kbChance;
            w.knockbackForce = kbForce;
            w.armorBreakChance = armorChance;
            w.armorBreakValue = armorValue;
            w.duration = duration;
            w.damageInterval = damageInterval;
            w.color = color == default ? new Color(0.45f, 0.75f, 1f, 1f) : color;

            // 弹道贴图：先按武器 id 找专属图，找不到就用通用粉笔
            w.projectileSprite = Resources.Load<Sprite>("Art/Bullets/" + id)
                ?? Resources.Load<Sprite>("Art/Bullets/chalk");

            // 武器贴图：Resources/Art/Weapons/<id>.png（悬浮球 + 卡面图标都用它）
            var art = Resources.Load<Sprite>("Art/Weapons/" + id);

            if (art != null)
            {
                // 图标只用于卡面/悬浮球，不能覆盖弹道贴图
                w.icon = art;

                // 例外：绿色圆圈的“子弹”本来就是那圈花环，直接用它自己的贴图
                if (id == "F_01") w.projectileSprite = art;
            }

            // ── B_04 某科学的超计算机：数字与编程符号弹，每种子弹伤害不同 ──
            if (id == "B_04")
            {
                // 名字与伤害倍率一一对应（同一种符号永远同一个倍率，玩家能记）
                var names = new[]
                {
                    "cg0", "cg1", "cg2", "cg3", "cg4", "cg5", "cg6", "cg7", "cg8", "cg9",
                    "sg_plus", "sg_minus", "sg_mul", "sg_div", "sg_pct", "sg_eq",
                    "sg_brace", "sg_bracket", "sg_angle", "sg_and", "sg_or",
                    "sg_not", "sg_semi", "sg_hash", "sg_at",
                };

                var mults = new[]
                {
                    0.6f, 0.8f, 1.0f, 1.2f, 1.4f, 1.6f, 1.8f, 2.0f, 2.4f, 2.8f,   // 0-9 递增
                    3.0f, 0.5f, 4.0f, 0.25f, 5.0f, 2.0f,                          // + - * / % =
                    3.6f, 3.2f, 2.6f, 4.5f, 1.0f, 6.0f, 1.5f, 3.8f, 5.5f,         // { [ < & | ! ; # @
                };

                w.altProjectiles = new Sprite[names.Length];

                for (int i = 0; i < names.Length; i++)
                {
                    w.altProjectiles[i] = Resources.Load<Sprite>("Art/Bullets/" + names[i]);
                }

                w.altDamageMultipliers = mults;
            }

            // ── 环绕武器参数 ──
            if (type == WeaponType.Orbit)
            {
                w.orbitSprite = art;

                // 环绕半径 +50%：原来贴太近，视觉上像挂在身上
                w.orbitRadius = range * 1.5f;

                if (id == "E_02")
                {
                    w.orbitSpinSpeed = -210f;
                    w.orbitHitRadius = 1.05f;
                    w.orbitBlocksBullets = true;
                }
                else
                {
                    w.orbitSpinSpeed = 300f;
                    w.orbitHitRadius = 0.95f;
                }
            }

            return w;
        }

        // ════════════════════════════════════════════════════
        //  技能（《敌人信息 (2).xlsx》技能表）
        // ════════════════════════════════════════════════════

        /// <summary>
        /// 技能表里「速度」列的单位是「以玩家初始速度为 100」，
        /// 所以 30 = 玩家的 30%，160 = 玩家的 160%。
        ///
        /// 【结算方式】
        ///   表值 ÷ 100 × 玩家基础移速(5 m/s)
        ///   例：冲刺 160 → 8 m/s；弹幕 30 → 1.5 m/s
        /// </summary>
        private static float SkillSpeed(float tableValue) => tableValue / 100f * PlayerBaseSpeed;

        /// <summary>
        /// 弹道速度下限（米/秒）。
        ///
        /// 【为什么需要一个下限】
        ///  skill_1 表值 30% = 1.5 m/s，射程 12 米要飞 8 秒。
        ///  纯按表算的结果是「子弹飘过来时玩家已经绕场一圈了」，
        ///  这不是数值平衡问题，是根本看不见威胁。
        ///  定 6 m/s：12 米飞 2 秒，玩家能横移 10 米躲开 —— 够慢、可躲，也不至于形同虚设。
        ///  想让子弹更快，改这个常量或直接改资产里的 speed 字段。
        /// </summary>
        private const float ProjectileSpeedFloor = 6f;

        public static SkillConfig[] CreateSkills()
        {
            // 8 个实装 + skill_8~11 在表里是空占位，暂不生成
            var list = new SkillConfig[25];

            // Enemy_skill_1：向玩家发射一颗子弹
            //   CD 2 / 伤害 100% / 距离 12 / 速度 30% / 数量 1 / 前摇 0.5 / 后摇 0.25
            list[0] = Skill("Enemy_skill_1", SkillShape.Projectile, SkillTrigger.InAttackRange,
                cooldown: 2f, damagePercent: 100f, range: 12f,
                speed: Mathf.Max(ProjectileSpeedFloor, SkillSpeed(30f)), count: 1,
                windup: 0.5f, recovery: 0.25f, color: new Color(0.95f, 0.55f, 0.20f));

            // Enemy_skill_2：死亡后生成一个 Enemy_D_A_002（半根油条）
            list[1] = Skill("Enemy_skill_2", SkillShape.Summon, SkillTrigger.OnDeath,
                summonId: "Enemy_D_A_002", summonCount: 1,
                color: new Color(0.80f, 0.20f, 0.45f));

            // Enemy_skill_3：停顿后向玩家冲刺
            //   CD 0.25 / 距离 5 / 速度 160% / 前摇 1 / 后摇 0.25
            //   注意：敌人表里描述写「停顿 0.5 秒」，技能表写前摇 1。
            //   以技能表为准（它是参数表），差异已在 README 记下。
            list[2] = Skill("Enemy_skill_3", SkillShape.Dash, SkillTrigger.InAttackRange,
                cooldown: 0.25f, damagePercent: 0f, range: 5f, speed: SkillSpeed(160f),
                windup: 1f, recovery: 0.25f, color: new Color(0.98f, 0.80f, 0.20f));

            // Enemy_skill_4：死亡生成毒潭（玩家触碰时每秒受伤）
            //   伤害 50% / 面积 1.5 / 持续 3
            list[3] = Skill("Enemy_skill_4", SkillShape.PoisonPool, SkillTrigger.OnDeath,
                damagePercent: 50f, radius: 1.5f, duration: 3f, internalCooldown: 1f,
                color: new Color(0.55f, 0.80f, 0.30f));

            // Enemy_skill_5：死亡后生成两个 Enemy_D_A_003（面条）
            list[4] = Skill("Enemy_skill_5", SkillShape.Summon, SkillTrigger.OnDeath,
                summonId: "Enemy_D_A_003", summonCount: 2,
                color: new Color(0.60f, 0.30f, 0.75f));

            // Enemy_skill_6：在玩家位置生成地刺
            //   CD 2 / 伤害 100% / 面积 0.8 / 数量 1 / 持续 1 / 前摇 1 / 后摇 0
            list[5] = Skill("Enemy_skill_6", SkillShape.GroundSpike, SkillTrigger.InAttackRange,
                cooldown: 2f, damagePercent: 100f, radius: 0.8f, duration: 1f,
                windup: 1f, recovery: 0f, internalCooldown: 2f,
                color: new Color(1f, 0.40f, 0.30f));

            // Enemy_skill_7：扇形近战
            //   CD 1.5 / 伤害 150% / 距离 3 / 120 度 / 数量 1 / 前摇 0.75 / 后摇 0.25
            //   表里没有敌人装备它，先生成好留给后续精英
            list[6] = Skill("Enemy_skill_7", SkillShape.Cone, SkillTrigger.InAttackRange,
                cooldown: 1.5f, damagePercent: 150f, range: 3f, angle: 120f, count: 1,
                windup: 0.75f, recovery: 0.25f, color: new Color(1f, 0.45f, 0.35f));

            // BOSS 的「释放 6 次 Enemy_skill_1（120 度散射）」
            // 同一个技能在不同怪身上数量/角度不同，单独做一个变体资产（不污染原技能）
            list[7] = Skill("Enemy_skill_1_boss", SkillShape.Projectile, SkillTrigger.InAttackRange,
                cooldown: 2f, damagePercent: 100f, range: 12f,
                speed: Mathf.Max(ProjectileSpeedFloor, SkillSpeed(30f)),
                count: 6, angle: 120f,
                windup: 0.5f, recovery: 0.25f, color: new Color(0.95f, 0.95f, 0.98f));


            // ── 各地图敌人的差异化技能 ──

            // 快速单发（扔粉笔 / 麻雀）
            list[8] = Skill("Enemy_skill_shot_fast", SkillShape.Projectile, SkillTrigger.InAttackRange,
                cooldown: 1.4f, damagePercent: 80f, range: 10f,
                speed: Mathf.Max(ProjectileSpeedFloor, SkillSpeed(48f)), count: 1,
                windup: 0.3f, recovery: 0.15f, color: new Color(1f, 0.85f, 0.55f));

            // 重型慢弹（白鹭 / 铅球 / 旗杆守卫）
            list[9] = Skill("Enemy_skill_shot_heavy", SkillShape.Projectile, SkillTrigger.InAttackRange,
                cooldown: 2.6f, damagePercent: 140f, range: 12f,
                speed: Mathf.Max(ProjectileSpeedFloor, SkillSpeed(28f)), count: 1,
                windup: 0.6f, recovery: 0.3f, color: new Color(0.75f, 0.9f, 1f));

            // 三连散射（湖鸥 / 鸽王）
            list[10] = Skill("Enemy_skill_scatter3", SkillShape.Projectile, SkillTrigger.InAttackRange,
                cooldown: 2.2f, damagePercent: 70f, range: 8f,
                speed: Mathf.Max(ProjectileSpeedFloor, SkillSpeed(36f)), count: 3, angle: 60f,
                windup: 0.5f, recovery: 0.2f, color: new Color(0.95f, 0.95f, 0.75f));

            // 闪光（拍照游客）：快而小
            list[11] = Skill("Enemy_skill_flash", SkillShape.Projectile, SkillTrigger.InAttackRange,
                cooldown: 3f, damagePercent: 60f, range: 9f,
                speed: Mathf.Max(ProjectileSpeedFloor, SkillSpeed(72f)), count: 1,
                windup: 0.35f, recovery: 0.2f, color: new Color(1f, 1f, 0.9f));

            // 长距离突进（大白鹅 / 体测裁判）
            list[12] = Skill("Enemy_skill_charge_long", SkillShape.Dash, SkillTrigger.InAttackRange,
                cooldown: 3f, damagePercent: 30f, range: 7f, speed: SkillSpeed(200f),
                windup: 0.7f, recovery: 0.35f, color: new Color(0.95f, 0.75f, 0.4f));

            // 短距离突进（抢课学长 / 铜像影子）
            list[13] = Skill("Enemy_skill_charge_short", SkillShape.Dash, SkillTrigger.InAttackRange,
                cooldown: 2f, damagePercent: 20f, range: 3.5f, speed: SkillSpeed(170f),
                windup: 0.45f, recovery: 0.25f, color: new Color(0.85f, 0.8f, 1f));

            // 宽扇形近战（早八睡神 / 广场舞领队 / 打饭阿姨）
            list[14] = Skill("Enemy_skill_cone_wide", SkillShape.Cone, SkillTrigger.InAttackRange,
                cooldown: 1.8f, damagePercent: 130f, range: 2.6f, angle: 140f, count: 1,
                windup: 0.5f, recovery: 0.25f, color: new Color(1f, 0.55f, 0.45f));

            // 快速地刺（沙坑 / 热汤锅）
            list[15] = Skill("Enemy_skill_spike_fast", SkillShape.GroundSpike, SkillTrigger.InAttackRange,
                cooldown: 2.2f, damagePercent: 110f, radius: 0.9f, duration: 1f,
                windup: 0.55f, recovery: 0f, internalCooldown: 2.2f, color: new Color(0.9f, 0.5f, 0.35f));

            // 召唤：鸽王叫麻雀
            list[16] = Skill("Enemy_skill_summon_bird", SkillShape.Summon, SkillTrigger.InAttackRange,
                cooldown: 6f, summonId: "Enemy_B_A_003", summonCount: 1,
                color: new Color(0.6f, 0.8f, 1f));

            // 召唤：泔水桶叫面条
            list[17] = Skill("Enemy_skill_summon_noodle", SkillShape.Summon, SkillTrigger.InAttackRange,
                cooldown: 6f, summonId: "Enemy_D_A_003", summonCount: 1,
                color: new Color(0.95f, 0.8f, 0.4f));

            // 召唤：看台鼓手叫体育生
            list[18] = Skill("Enemy_skill_summon_runner", SkillShape.Summon, SkillTrigger.InAttackRange,
                cooldown: 6f, summonId: "Enemy_E_A_002", summonCount: 1,
                color: new Color(0.55f, 0.9f, 0.6f));

            // 召唤：帅气大叔喊水友（篮球少年）
            list[19] = Skill("Enemy_skill_basketball", SkillShape.Projectile, SkillTrigger.InAttackRange,
                cooldown: 2.2f, damagePercent: 110f, range: 10f,
                speed: 7f, count: 1, windup: 0.35f, recovery: 0.2f,
                color: new Color(0.85f, 0.5f, 0.25f),
                projectileSprite: Resources.Load<Sprite>("Art/Enemies/ball_basketball"),
                projectileSize: 0.63f);

            // 奶龙：笑声冲击波（以自身为中心的范围伤害）
            list[20] = Skill("Enemy_skill_sonic_ring", SkillShape.Ring, SkillTrigger.InAttackRange,
                cooldown: 1.6f, damagePercent: 95f, radius: 2.1f,
                windup: 0.35f, recovery: 0.2f, color: new Color(1f, 0.86f, 0.18f));

            // 凑企鹅：飞踢突进（通过 SkillSpeed 换算为 9 m/s）
            list[21] = Skill("Enemy_skill_penguin_kick", SkillShape.Dash, SkillTrigger.InAttackRange,
                cooldown: 2.4f, damagePercent: 170f, range: 7f,
                speed: SkillSpeed(180f), windup: 0.18f, recovery: 0.25f,
                color: new Color(0.75f, 0.9f, 1f));

            // 广场辅助：广播喇叭 → 群体回血
            list[22] = Skill("Enemy_skill_ally_heal", SkillShape.AllyBuff, SkillTrigger.InAttackRange,
                cooldown: 5f, damagePercent: 8f, radius: 4.5f,
                windup: 0.6f, recovery: 0.3f, color: new Color(0.6f, 1f, 0.65f));

            // 广场辅助：领操台 → 群体加速
            list[23] = Skill("Enemy_skill_ally_haste", SkillShape.AllyBuff, SkillTrigger.InAttackRange,
                cooldown: 7f, radius: 5.5f, angle: 30f, duration: 4f,
                windup: 0.7f, recovery: 0.3f, color: new Color(0.55f, 0.95f, 1f));

            // 广场精英：校庆铜像 → 群体回血 + 加攻（借用 projectileSize 承载攻击加成百分比 30 = +30%）
            list[24] = Skill("Enemy_skill_ally_rally", SkillShape.AllyBuff, SkillTrigger.InAttackRange,
                cooldown: 6f, damagePercent: 10f, radius: 5f, duration: 5f,
                windup: 0.8f, recovery: 0.35f, color: new Color(1f, 0.85f, 0.45f),
                projectileSize: 30f);

            return list;
        }

        private static SkillConfig Skill(
            string id, SkillShape shape, SkillTrigger trigger,
            float cooldown = 0f, float damagePercent = 0f, float range = 0f, float radius = 0f,
            float angle = 0f, float speed = 0f, int count = 1, float duration = 0f,
            float windup = 0f, float recovery = 0f, float internalCooldown = 0f,
            string summonId = "", int summonCount = 1, Color color = default,
            Sprite projectileSprite = null, float projectileSize = 0f)
        {
            var s = ScriptableObject.CreateInstance<SkillConfig>();

            s.name = "SkillConfig_" + id;
            s.skillId = id;
            s.shape = shape;
            s.trigger = trigger;
            s.cooldown = cooldown;
            s.damagePercent = damagePercent;
            s.range = range;
            s.radius = radius;
            s.angle = angle;
            s.speed = speed;
            s.count = count;
            s.duration = duration;
            s.windup = windup;
            s.recovery = recovery;
            s.internalCooldown = internalCooldown;
            s.summonEnemyId = summonId;
            s.summonCount = summonCount;
            s.color = color == default ? new Color(1f, 0.45f, 0.35f, 1f) : color;
            if (projectileSprite != null) s.projectileSprite = projectileSprite;
            if (projectileSize > 0f) s.projectileSize = projectileSize;

            return s;
        }

        // ════════════════════════════════════════════════════
        //  元素核心天赋树（《元素核心.xlsx》）
        //  冰 / 火 / 毒 各 4 分支 × 4 节点
        // ════════════════════════════════════════════════════

        /// <summary>
        /// 冰霜核心（根节点按新表：附加 25%、寒冷 20%、持续 3s、
        /// 伤害 0 + 减速 20%、4 层、叠满冻结 1.2s、内置 CD 0.3s）
        /// </summary>
        public static TalentTreeConfig CreateTalentTree()
        {
            var tree = ScriptableObject.CreateInstance<TalentTreeConfig>();

            tree.name = "TalentTree_Frost";
            tree.faculty = "网安";
            tree.coreName = "零信任核心";
            tree.coreType = TalentCore.Frost;

            // 根节点
            tree.frostConvertRatio = 0.25f;
            tree.baseColdChance = 0.20f;
            tree.coldSlow = 0.20f;
            tree.coldDuration = 3f;
            tree.coldMaxStacks = 4;
            tree.freezeDuration = 1.2f;
            tree.coldInternalCooldown = 0.3f;
            tree.baseExtraStackChance = 0f;

            // 平衡边界
            tree.freezeDurationCap = 2.5f;
            tree.silenceDurationCap = 2f;
            tree.bossSilenceScale = 0.5f;

            // 霜甲
            tree.shieldBurstRadius = 2.2f;
            tree.shieldVisualScale = 1.9f;

            // 无关参数置 0
            tree.baseBurnChance = 0f;
            tree.basePoisonChance = 0f;

            tree.nodes = new[]
            {
                // ══ 分支1 霜冻 ══
                Node("frost_1_1", "探测校准", "协议铺设", 0, 1, TalentEffect.ColdChance,
                    "武器命中时附加寒冷的概率提升",
                    new[] { 0.05f, 0.10f, 0.15f }, null,
                    0.05f, "满级：寒冷内置 CD -0.05s",
                    "基础施加 · 叠层 · 冻结广播"),

                Node("frost_1_2", "迟滞延长", "协议铺设", 0, 2, TalentEffect.ColdDuration,
                    "寒冷持续时间延长",
                    new[] { 0.5f, 1.0f, 1.5f }, null,
                    0.10f, "满级：寒冷减速 +10%"),

                Node("frost_1_3", "标记增殖", "协议铺设", 0, 3, TalentEffect.FrostExtraStack,
                    "施加寒冷时有概率额外叠一层",
                    new[] { 0.10f, 0.20f, 0.30f }, null,
                    0.3f, "满级：冻结时长 +0.3s"),

                Node("frost_1_4", "冻结广播", "协议铺设", 0, 4, TalentEffect.FrostDeathSpread,
                    "冻结敌人死亡时，对周围施加寒冷",
                    new[] { 2.0f, 2.5f, 3.0f }, new[] { 2f, 3f, 4f },
                    0.20f, "满级：施加范围 +20%"),

                // ══ 分支2 沉默 ══
                Node("frost_2_1", "冻结静默", "静默封锁", 1, 1, TalentEffect.SilenceOnFreeze,
                    "冻结时附加沉默，敌人无法使用技能",
                    new[] { 0.5f, 1.0f, 1.5f }, null,
                    0.10f, "满级：沉默期间敌人受到冰伤 +10%",
                    "沉默控制 · 对沉默增伤"),

                Node("frost_2_2", "静默分析", "静默封锁", 1, 2, TalentEffect.SilenceStatusDamage,
                    "对沉默目标的冰元素状态伤害提升",
                    new[] { 1f, 2f, 3f }, null,
                    1f, "满级：施加沉默时同时施加 1 层寒冷"),

                Node("frost_2_3", "链路注入", "静默封锁", 1, 3, TalentEffect.SilenceFrostConvert,
                    "对沉默目标的冰元素附加比例提升",
                    new[] { 0.08f, 0.16f, 0.24f }, null,
                    0.10f, "满级：对沉默目标状态触发率 +10%"),

                Node("frost_2_4", "全网脉冲", "静默封锁", 1, 4, TalentEffect.SilenceAura,
                    "周期性对周围敌人施加沉默",
                    new[] { 8f, 7f, 6f }, new[] { 3.0f, 3.5f, 4.0f },
                    0.5f, "满级：沉默时间 +0.5s"),

                // ══ 分支3 冰缓 ══
                Node("frost_3_1", "限速增强", "蜜罐减速", 2, 1, TalentEffect.ColdSlowBoost,
                    "寒冷减速效果提升",
                    new[] { 0.05f, 0.10f, 0.15f }, null,
                    0.15f, "满级：减速敌人受到冰伤 +15%",
                    "减速地面 · 周期扫描"),

                Node("frost_3_2", "蜜罐部署", "蜜罐减速", 2, 2, TalentEffect.FrostTrail,
                    "施加寒冷时在敌人脚下留下冰霜地面",
                    new[] { 1.0f, 1.2f, 1.4f }, new[] { 0.15f, 0.20f, 0.25f },
                    0.20f, "满级：冰霜地面范围 +20%"),

                Node("frost_3_3", "周期扫描", "蜜罐减速", 2, 3, TalentEffect.SlowAura,
                    "周期性对周围敌人施加减速",
                    new[] { 8f, 6.5f, 5f }, new[] { 3.0f, 3.5f, 4.0f },
                    1f, "满级：同时施加 1 层寒冷"),

                Node("frost_3_4", "蜜罐标记", "蜜罐减速", 2, 4, TalentEffect.FrostGroundExtraStack,
                    "冰霜地面上的敌人更容易叠寒冷",
                    new[] { 0.10f, 0.20f, 0.30f }, null,
                    0.5f, "满级：冰霜地面上的敌人冻结时间 +0.5s"),

                // ══ 分支4 碎冰 ══
                Node("frost_4_1", "深度分析", "破冰反制", 3, 1, TalentEffect.DamageVsFrozen,
                    "对冻结目标造成额外伤害",
                    new[] { 0.10f, 0.20f, 0.30f }, null,
                    0.10f, "满级：对目标冰元素伤害 +10%",
                    "冻结增伤 · 解冻爆发 · 死亡回注"),

                Node("frost_4_2", "迟滞注入", "破冰反制", 3, 2, TalentEffect.ColdFrostConvert,
                    "对寒冷目标的冰元素附加比例提升",
                    new[] { 0.08f, 0.16f, 0.24f }, null,
                    0.10f, "满级：对寒冷目标状态触发率 +10%"),

                Node("frost_4_3", "沙箱反制", "破冰反制", 3, 3, TalentEffect.FreezeExplosion,
                    "冻结结束时，按目标最大生命造成冰伤",
                    new[] { 0.30f, 0.35f, 0.35f }, new[] { 0f, 0.15f, 0.20f },
                    0.05f, "满级：冻结结束后 3s 敌人状态触发率 +15%"),

                Node("frost_4_4", "主动回注", "破冰反制", 3, 4, TalentEffect.FreezeBreakOnHit,
                    "冻结敌人受到攻击时立刻破冰并补寒冷",
                    new[] { 1f, 1f, 2f }, null,
                    0.5f, "满级：冻结目标死亡时对周围 1.5 范围施加 2 层寒冷与 0.5s 沉默"),

                // ══ 分支5 霜甲 ══
                Node("frost_5_1", "寒霜反制", "霜甲防壁", 4, 1, TalentEffect.RetaliateCold,
                    "受击时对攻击者施加寒冷层数",
                    new[] { 1f, 2f, 3f }, new[] { 0f, 0f, 10f },
                    10f, "满级：额外获得 +10 防御",
                    "受击反寒 · 霜甲护盾 · 破盾爆发"),

                Node("frost_5_2", "零信任冰盾", "霜甲防壁", 4, 2, TalentEffect.IceShield,
                    "获得可吸收伤害的霜甲护盾",
                    new[] { 30f, 50f, 75f }, new[] { 0f, 0f, 10f },
                    10f, "满级：脱战 10s 后自动再生满额护盾"),

                Node("frost_5_3", "破盾霜爆", "霜甲防壁", 4, 3, TalentEffect.ShieldBurst,
                    "霜甲破裂时对周围敌人施加寒冷并造成冰霜伤害",
                    new[] { 2f, 3f, 4f }, new[] { 1.0f, 1.5f, 2.0f },
                    2f, "满级：破盾冰伤提升至 200% 攻击力"),

                Node("frost_5_4", "霜凝回收", "霜甲防壁", 4, 4, TalentEffect.HealOnFrozenKill,
                    "击杀冻结中的敌人时回复生命值",
                    new[] { 2f, 3f, 5f }, null,
                    0.5f, "满级：回血内置 CD 缩短至 0.5s"),
            };

            return tree;
        }

        /// <summary>
        /// 火焰核心（根节点：附加 30%、燃烧 20%、持续 3s、每层每秒 2 点、
        /// 3 层、燃烧易伤 +5%、余烬 3s 上限 3 层每层每秒 1 点、内置 CD 0.3s）
        /// </summary>
        public static TalentTreeConfig CreateFireTalentTree()
        {
            var tree = ScriptableObject.CreateInstance<TalentTreeConfig>();

            tree.name = "TalentTree_Fire";
            tree.faculty = "化材";
            tree.coreName = "放热反应核心";
            tree.coreType = TalentCore.Fire;

            tree.fireConvertRatio = 0.30f;
            tree.baseBurnChance = 0.20f;
            tree.burnDamagePerSecond = 2f;
            tree.burnDuration = 3f;
            tree.burnMaxStacks = 3;
            tree.baseBurnVulnerability = 0.05f;
            tree.burnInternalCooldown = 0.3f;

            // 余烬：持续 3s，上限 3 层，每层每秒 1 点
            tree.emberDuration = 3f;
            tree.emberMaxStacks = 3;
            tree.emberVulnerabilityPerStack = 0f;

            // 爆燃
            tree.explosionStackThreshold = 3;
            tree.explosionDamageRatio = 0.5f;
            tree.explosionCooldown = 0.5f;

            tree.burnVulnerabilityCap = 0.20f;
            tree.totalVulnerabilityCap = 0.25f;
            tree.baseExtraStackChance = 0f;

            tree.frostConvertRatio = 0f;
            tree.baseColdChance = 0f;
            tree.basePoisonChance = 0f;

            tree.nodes = new[]
            {
                // ══ 分支1 燎原 ══
                Node("fire_1_1", "活化调节", "持续放热", 0, 1, TalentEffect.BurnChance,
                    "武器命中时点燃的概率提升",
                    new[] { 0.05f, 0.10f, 0.15f }, null,
                    0.05f, "满级：燃烧内置 CD -0.05s",
                    "燃烧维持 · 死亡传火"),

                Node("fire_1_2", "反应釜保温", "持续放热", 0, 2, TalentEffect.BurnDuration,
                    "燃烧持续时间延长",
                    new[] { 0.5f, 1.0f, 2.0f }, null,
                    1.5f, "满级：燃烧伤害 +1.5"),

                Node("fire_1_3", "位点增殖", "持续放热", 0, 3, TalentEffect.FireExtraStack,
                    "点燃时有概率额外叠一层",
                    new[] { 0.10f, 0.20f, 0.30f }, null,
                    1f, "满级：燃烧叠层上限 +1"),

                Node("fire_1_4", "链式传热", "持续放热", 0, 4, TalentEffect.BurnDeathSpread,
                    "燃烧敌人死亡时，把剩余层数的一半传播给周围",
                    new[] { 2.0f, 2.5f, 3.0f }, null,
                    1f, "满级：燃烧叠层上限 +1"),

                // ══ 分支2 余烬 ══
                Node("fire_2_1", "余热利用", "余烬催化", 1, 1, TalentEffect.EmberDps,
                    "每层余烬的每秒伤害提升",
                    new[] { 0.5f, 1.0f, 1.5f }, null,
                    1f, "满级：余烬叠层上限 +1",
                    "余烬增伤 · 消耗重燃"),

                Node("fire_2_2", "催化敏化", "余烬催化", 1, 2, TalentEffect.EmberVulnerability,
                    "每层余烬使敌人受到的所有伤害提升",
                    new[] { 0.01f, 0.02f, 0.03f }, null,
                    0.10f, "满级：带余烬的敌人受到火伤额外 +10%"),

                Node("fire_2_3", "中间体再引发", "余烬催化", 1, 3, TalentEffect.EmberOnFireHit,
                    "火焰伤害命中带余烬的敌人时，概率消耗余烬并重新点燃燃烧",
                    new[] { 0.30f, 0.40f, 0.50f }, null,
                    1f, "满级：重燃施加的燃烧层数 +1"),

                Node("fire_2_4", "亲和注入", "余烬催化", 1, 4, TalentEffect.EmberFireConvert,
                    "对带余烬目标的火元素附加比例提升",
                    new[] { 0.10f, 0.20f, 0.30f }, null,
                    1f, "满级：余烬持续时间 +1s"),

                // ══ 分支3 爆燃 ══
                Node("fire_3_1", "自动引爆", "链式爆燃", 2, 1, TalentEffect.IgniteExplosion,
                    "燃烧叠满时自动引爆，消耗所有燃烧",
                    new[] { 0.5f, 0.75f, 1.0f }, null,
                    1f, "满级：引爆后保留 1 层燃烧",
                    "叠满引爆 · 爆炸回填"),

                Node("fire_3_2", "爆热增益", "链式爆燃", 2, 2, TalentEffect.ExplosionDamage,
                    "爆炸伤害提升",
                    new[] { 0.10f, 0.20f, 0.30f }, null,
                    0.30f, "满级：爆炸范围 +30%"),

                Node("fire_3_3", "火星回填", "链式爆燃", 2, 3, TalentEffect.ExplosionSpreadBurn,
                    "爆炸时对敌人施加燃烧",
                    new[] { 1f, 2f, 3f }, null,
                    1f, "满级：燃烧层数上限 +1"),

                Node("fire_3_4", "余热清算", "链式爆燃", 2, 4, TalentEffect.ExplosionConsumeDamage,
                    "引爆时结算剩余燃烧伤害",
                    new[] { 1f, 2f, 3f }, null,
                    1f, "满级：燃烧层数上限 +1"),

                // ══ 分支4 焚尽 ══
                Node("fire_4_1", "反应热增效", "热敏增伤", 3, 1, TalentEffect.BurnEmberDamage,
                    "燃烧与余烬伤害提升",
                    new[] { 0.10f, 0.20f, 0.30f }, null,
                    0.05f, "满级：燃烧内置 CD -0.05s",
                    "燃烧易伤 · 火伤叠乘"),

                Node("fire_4_2", "燃烧亲和", "热敏增伤", 3, 2, TalentEffect.BurnTargetFireConvert,
                    "对燃烧目标的火元素附加比例提升",
                    new[] { 0.08f, 0.16f, 0.24f }, null,
                    0.10f, "满级：对燃烧目标状态触发率 +10%"),

                Node("fire_4_3", "热敏标记", "热敏增伤", 3, 3, TalentEffect.BurnVulnerability,
                    "燃烧易伤提升",
                    new[] { 0.03f, 0.06f, 0.09f }, null,
                    0.10f, "满级：燃烧额外叠层率 +10%"),

                Node("fire_4_4", "正反馈", "热敏增伤", 3, 4, TalentEffect.BurnEmberFlat,
                    "燃烧与余烬的基础伤害提升",
                    new[] { 0.5f, 1.0f, 1.5f }, null,
                    0.5f, "满级：每 2% 燃烧易伤使燃烧伤害 +0.5"),

                // ══ 分支5 凤凰 ══
                Node("fire_5_1", "背水放热", "凤凰涅槃", 4, 1, TalentEffect.LowHealthDamage,
                    "生命值不高于 50% 时，造成的所有伤害提升",
                    new[] { 0.10f, 0.20f, 0.30f }, null,
                    10f, "满级：生命低于 35% 时额外获得 +10 防御",
                    "低血增伤 · 焚杀回复 · 浴火自燃"),

                Node("fire_5_2", "余温回流", "凤凰涅槃", 4, 2, TalentEffect.HealOnBurningKill,
                    "击杀燃烧中的敌人时回复生命值",
                    new[] { 1f, 2f, 3f }, null,
                    0.5f, "满级：回血内置 CD 缩短至 0.5s"),

                Node("fire_5_3", "热失控自燃", "凤凰涅槃", 4, 3, TalentEffect.BurningState,
                    "生命高于 35% 时进入自燃状态，每秒掉 1 点血并大幅提升攻速",
                    new[] { 0.15f, 0.25f, 0.35f }, null,
                    0.35f, "满级：自燃状态下点燃概率 +35%"),

                Node("fire_5_4", "凤凰涅槃", "凤凰涅槃", 4, 4, TalentEffect.PhoenixNirvana,
                    "最大生命上限大幅提升，但当前生命值不得超过上限的 50%",
                    new[] { 1.50f, 1.75f, 2.00f }, null,
                    1f, "满级：免疫自燃掉血"),
            };

            return tree;
        }

        /// <summary>
        /// 剧毒核心（根节点：附加 25%、中毒 15%、持续 4s、
        /// 每层每秒 1.5 点、5 层、死亡传播一半半径 1.5、内置 CD 0.3s）
        /// </summary>
        public static TalentTreeConfig CreatePoisonTalentTree()
        {
            var tree = ScriptableObject.CreateInstance<TalentTreeConfig>();

            tree.name = "TalentTree_Poison";
            tree.faculty = "生命";
            tree.coreName = "病理扩散核心";
            tree.coreType = TalentCore.Poison;

            tree.poisonConvertRatio = 0.25f;
            tree.basePoisonChance = 0.15f;
            tree.poisonDamagePerSecond = 1.5f;
            tree.poisonDuration = 4f;
            tree.poisonMaxStacks = 5;
            tree.poisonInternalCooldown = 0.3f;
            tree.poisonDeathSpreadRadius = 1.5f;
            tree.baseExtraStackChance = 0f;

            tree.frostConvertRatio = 0f;
            tree.fireConvertRatio = 0f;
            tree.baseColdChance = 0f;
            tree.baseBurnChance = 0f;

            tree.nodes = new[]
            {
                // ══ 分支1 中毒 ══
                Node("poison_1_1", "感染校准", "病程累积", 0, 1, TalentEffect.PoisonChance,
                    "武器命中时施加中毒的概率提升",
                    new[] { 0.05f, 0.10f, 0.15f }, null,
                    0.05f, "满级：中毒内置 CD -0.05s",
                    "感染维持 · 叠满扩散"),

                Node("poison_1_2", "病程延长", "病程累积", 0, 2, TalentEffect.PoisonDuration,
                    "中毒持续时间延长",
                    new[] { 0.6f, 1.3f, 2.0f }, null,
                    0.20f, "满级：中毒伤害 +20%"),

                Node("poison_1_3", "负荷累积", "病程累积", 0, 3, TalentEffect.PoisonExtraStack,
                    "施加中毒时有概率额外叠一层",
                    new[] { 0.10f, 0.20f, 0.30f }, null,
                    1f, "满级：中毒叠层上限 +1"),

                Node("poison_1_4", "病灶扩散", "病程累积", 0, 4, TalentEffect.PoisonOverflowSpread,
                    "中毒叠满时消耗层数并向周围传播",
                    new[] { 1.0f, 1.5f, 2.0f }, null,
                    1f, "满级：消耗与传播层数 +1"),

                // ══ 分支2 扩散 ══
                Node("poison_2_1", "死亡扩散", "凋亡扩散", 1, 1, TalentEffect.PoisonDeathSpread,
                    "中毒敌人死亡时，把剩余层数的一半传播给周围",
                    new[] { 2.0f, 2.5f, 3.0f }, null,
                    1f, "满级：传播层数 +1",
                    "死亡传播 · 降抗易伤"),

                Node("poison_2_2", "半径扩容", "凋亡扩散", 1, 2, TalentEffect.PoisonSpreadRadius,
                    "死亡传播的半径提升",
                    new[] { 0.20f, 0.30f, 0.40f }, null,
                    1f, "满级：中毒叠层上限 +1"),

                Node("poison_2_3", "免疫抑制", "凋亡扩散", 1, 3, TalentEffect.PoisonSpreadResist,
                    "传播时降低目标的元素抗性",
                    new[] { 0.05f, 0.10f, 0.15f }, null,
                    1f, "满级：减益持续时间 +1s"),

                Node("poison_2_4", "易感标记", "凋亡扩散", 1, 4, TalentEffect.PoisonSpreadVuln,
                    "传播时按传播层数施加易伤",
                    new[] { 0.005f, 0.01f, 0.015f }, null,
                    1f, "满级：中毒叠层上限 +1"),

                // ══ 分支3 腐蚀 ══
                Node("poison_3_1", "细胞壁弱化", "抑制破防", 2, 1, TalentEffect.PoisonDefenseDown,
                    "中毒目标的防御力降低",
                    new[] { 1f, 2f, 3f }, null,
                    2f, "满级：额外 -2 防御",
                    "降防降抗 · 状态增伤"),

                Node("poison_3_2", "耐药削弱", "抑制破防", 2, 2, TalentEffect.PoisonResistDown,
                    "中毒目标的元素抗性降低",
                    new[] { 0.05f, 0.10f, 0.15f }, null,
                    0.10f, "满级：毒元素附加 +10%"),

                Node("poison_3_3", "病理增幅", "抑制破防", 2, 3, TalentEffect.PoisonStatusDamage,
                    "中毒目标受到的状态伤害提升",
                    new[] { 0.03f, 0.06f, 0.09f }, null,
                    0.05f, "满级：额外 +5%"),

                Node("poison_3_4", "多组学标记", "抑制破防", 2, 4, TalentEffect.PoisonElementConvert,
                    "对中毒目标的所有元素附加提升",
                    new[] { 0.04f, 0.08f, 0.12f }, null,
                    0.03f, "满级：中毒目标易伤 +3%"),

                // ══ 分支4 蔓延 ══
                Node("poison_4_1", "应激传播", "级联传染", 3, 1, TalentEffect.PoisonStatusSpread,
                    "带中毒的敌人受到状态伤害时，概率把中毒传播出去",
                    new[] { 0.30f, 0.40f, 0.50f }, null,
                    1f, "满级：传播层数 +1",
                    "应激传播 · 减益遗传递"),

                Node("poison_4_2", "级联扩散", "级联传染", 3, 2, TalentEffect.PoisonChainSpread,
                    "传播中毒时概率立即再触发一次传播",
                    new[] { 1f, 2f, 3f }, null,
                    0.5f, "满级：传播半径 +0.5"),

                Node("poison_4_3", "感染抑制", "级联传染", 3, 3, TalentEffect.PoisonSpreadDebuff,
                    "受到传播中毒的敌人获得额外减益",
                    new[] { 1f, 2f, 3f }, null,
                    1f, "满级：减益持续时间 +1s"),

                Node("poison_4_4", "病理遗传", "级联传染", 3, 4, TalentEffect.PoisonDeathDebuffSpread,
                    "中毒目标死亡时把减益传播给周围",
                    new[] { 2.0f, 2.5f, 3.0f }, null,
                    1f, "满级：持续时间 +1s"),
            };

            return tree;
        }
        /// <summary>
        /// 雷电核心（根节点：附加 28%、感电 20%、持续 3s 叠层刷新、4 层、
        /// 无状态伤害；连锁半径 1.5 / 初始 30% / 每跳 -20% / CD 0.3s；
        /// 电球 7 点充能、40% 伤害、3 次弹射、每跳 -15%、打断 0.1s）
        /// </summary>
        public static TalentTreeConfig CreateElectricTalentTree()
        {
            var tree = ScriptableObject.CreateInstance<TalentTreeConfig>();

            tree.name = "TalentTree_Electric";
            tree.faculty = "物理";
            tree.coreName = "电离链式核心";
            tree.coreType = TalentCore.Electric;

            // 根节点（表 R6）
            tree.electricConvertRatio = 0.28f;
            tree.baseShockChance = 0.20f;
            tree.shockDuration = 3f;
            tree.shockMaxStacks = 4;
            tree.shockInternalCooldown = 0.3f;

            // 连锁
            tree.shockChainRadius = 1.5f;
            tree.shockChainRatio = 0.30f;
            tree.shockChainFalloff = 0.20f;
            tree.shockChainCooldown = 0.3f;

            // 电球
            tree.orbChargeMax = 7;
            tree.orbBaseDamageRatio = 0.40f;
            tree.orbBounces = 3;
            tree.orbBounceFalloff = 0.15f;
            tree.orbInterrupt = 0.1f;
            tree.orbInterruptCooldown = 1f;

            // 表里没给释放 CD，按 1.0s 定
            tree.orbReleaseCooldown = 1f;

            tree.orbElectricAmp = 0.15f;

            tree.baseExtraStackChance = 0f;

            // 其他核心根参数置 0，避免误用
            tree.frostConvertRatio = 0f;
            tree.fireConvertRatio = 0f;
            tree.poisonConvertRatio = 0f;
            tree.baseColdChance = 0f;
            tree.baseBurnChance = 0f;
            tree.basePoisonChance = 0f;

            tree.nodes = new[]
            {
                // ══ 分支1 感电 ══
                Node("electric_1_1", "截面校准", "电荷积累", 0, 1, TalentEffect.ShockChance,
                    "武器命中时施加感电的概率提升",
                    new[] { 0.05f, 0.10f, 0.15f }, null,
                    0.05f, "满级：感电（连锁）内置 CD -0.05s",
                    "感电维持 · 电荷传播"),

                Node("electric_1_2", "寿命延长", "电荷积累", 0, 2, TalentEffect.ShockDuration,
                    "感电持续时间延长",
                    new[] { 0.5f, 1.0f, 1.5f }, null,
                    0.01f, "满级：每层感电雷伤增幅 +1%"),

                Node("electric_1_3", "电荷堆积", "电荷积累", 0, 3, TalentEffect.ShockExtraStack,
                    "施加感电时有概率额外叠一层",
                    new[] { 0.10f, 0.20f, 0.30f }, null,
                    1f, "满级：感电叠层上限 +1"),

                Node("electric_1_4", "电荷转移", "电荷积累", 0, 4, TalentEffect.ShockAmplifyPerStack,
                    "每层感电使目标受到的雷元素附加提升",
                    new[] { 0.01f, 0.02f, 0.03f }, null,
                    0.5f, "满级：感电目标受雷附加时 50% 概率传播 1 层感电（CD 0.5s）"),

                // ══ 分支2 连锁 ══
                Node("electric_2_1", "初级增益", "链式电离", 1, 1, TalentEffect.ChainDamageRatio,
                    "连锁的初始伤害比例提升",
                    new[] { 0.10f, 0.20f, 0.30f }, null,
                    0.20f, "满级：连锁范围 +20%",
                    "连锁跳跃 · 范围增幅"),

                Node("electric_2_2", "级联倍增", "链式电离", 1, 2, TalentEffect.ChainExtraJumps,
                    "每层感电使连锁最大跳跃次数 +0.5（向下取整）",
                    new[] { 0.5f, 0.75f, 1.0f }, null,
                    1f, "满级：连锁每跳递减从 20% 降至 15%"),

                Node("electric_2_3", "场扩容", "链式电离", 1, 3, TalentEffect.ChainRadius,
                    "连锁的跳跃半径增大",
                    new[] { 2.0f, 2.5f, 3.0f }, null,
                    0.10f, "满级：雷元素附加比例 +10%"),

                Node("electric_2_4", "共振增益", "链式电离", 1, 4, TalentEffect.ChainDamageVsShocked,
                    "对感电目标的连锁伤害提升",
                    new[] { 0.10f, 0.20f, 0.30f }, null,
                    1f, "满级：感电叠层上限 +1"),

                // ══ 分支3 充能 ══
                Node("electric_3_1", "感应充能", "充能回收", 2, 1, TalentEffect.OrbChargeOnKillChance,
                    "击杀带感电的敌人时，额外获得 1 点充能的概率提升",
                    new[] { 0.20f, 0.30f, 0.40f }, null,
                    0.10f, "满级：电球初始伤害比例 +10%",
                    "击杀 · 死亡 · 连锁充能"),

                Node("electric_3_2", "余能回收", "充能回收", 2, 2, TalentEffect.OrbChargeFromDeath,
                    "感电目标死亡时，每层剩余感电有概率转化为 1 点充能",
                    new[] { 0.20f, 0.30f, 0.40f }, null,
                    0.3f, "满级：电球释放内置 CD -0.3s"),

                Node("electric_3_3", "链式感应", "充能回收", 2, 3, TalentEffect.OrbChargeOnChain,
                    "连锁命中感电目标时，有概率获得 1 点充能",
                    new[] { 0.10f, 0.20f, 0.30f }, null,
                    0.3f, "满级：3-3 内置 CD -0.3s"),

                Node("electric_3_4", "阈值降低", "充能回收", 2, 4, TalentEffect.OrbChargeReduction,
                    "电球满充能所需的点数降低",
                    new[] { 1f, 2f, 3f }, null,
                    1f, "满级：电球击中目标时使其受到电伤 +15%"),

                // ══ 分支4 电球 ══
                Node("electric_4_1", "能量增益", "弹射压制", 3, 1, TalentEffect.OrbDamageRatio,
                    "电球的初始伤害比例提升",
                    new[] { 0.15f, 0.25f, 0.35f }, null,
                    1f, "满级：电球弹射次数 +1",
                    "电球增伤 · 额外发射 · 打断"),

                Node("electric_4_2", "多束发射", "弹射压制", 3, 2, TalentEffect.OrbExtraShots,
                    "满充能发射时额外发射电球",
                    new[] { 1f, 2f, 3f }, null,
                    0.20f, "满级：电球弹射范围 +20%"),

                Node("electric_4_3", "冲击中断", "弹射压制", 3, 3, TalentEffect.OrbInterrupt,
                    "电球对普通/精英的打断时间延长",
                    new[] { 0.10f, 0.15f, 0.20f }, null,
                    0.3f, "满级：打断内置 CD -0.3s"),

                Node("electric_4_4", "靶向激发", "弹射压制", 3, 4, TalentEffect.OrbDamageVsShocked,
                    "电球对感电目标的伤害提升",
                    new[] { 0.15f, 0.30f, 0.45f }, null,
                    1f, "满级：电球击杀感电目标时对半径 1.5 施加 1 层感电并返还 1 点充能"),
            };

            return tree;
        }



        // ════════════════════════════════════════════════════
        //  商店商品（《商店.xlsx》+《大纲》第 5 节）
        // ════════════════════════════════════════════════════

        /// <summary>
        /// 默认商品池。
        ///
        /// 【数据来源】《商店.xlsx》通用道具表：12 件普通 + 10 件稀有。
        ///  表里第 2 列（名称）是空的，名称由我按校园主题补的，
        ///  效果文字与价格完全按表，没有改动。
        ///
        /// 【为什么很多道具是两条属性】
        ///  表里大量「一正一负」的组合，比如
        ///    goods_C_012  最大生命+15，速度−4%
        ///    goods_B_009  最大生命+25，最大生命−10%
        ///  所以数据结构用 modifiers 数组，一条一件。
        /// </summary>


        // ════════════════════════════════════════════════════
        //  武器配件（27 个：23 基础 + 4 通用高品质）
        // ════════════════════════════════════════════════════

        /// <summary>
        /// 27 个武器配件。
        ///
        /// 【代号规则】parts_&lt;稀有度&gt;_&lt;类型&gt;_&lt;编号&gt;
        ///   稀有度：C 普通 / B 稀有 / A 史诗 / S 传奇
        ///   类型：0 通用 / A 挥砍 / B 弹幕 / C 穿透 / D 地面
        ///
        /// 【以「适用类型」列为准】
        ///  parts_B_C_023 代号里是 C（穿透）但适用类型写「通用」，
        ///  代号只是编号，不是规则。
        /// </summary>
        public static WeaponPartConfig[] CreateWeaponParts()
        {
            return new[]
            {
                // ══ 通用 ══
                Part("parts_C_0_001", "松动的螺丝", ShopRarity.Common, 150f, true,
                    mods: new[] { PMod(PartStat.CooldownPct, -0.10f) }, desc: "冷却−10%"),

                Part("parts_C_0_002", "削笔刀", ShopRarity.Common, 170f, true,
                    mods: new[] { PMod(PartStat.DamagePct, 0.10f) }, desc: "伤害倍率+10%"),

                Part("parts_C_0_006", "生锈的弹簧", ShopRarity.Common, 230f, true,
                    mods: new[] { PMod(PartStat.CooldownPct, 0.10f), PMod(PartStat.DamagePct, 0.20f) }, desc: "冷却+10%，伤害倍率+20%"),

                Part("parts_B_0_013", "兼职账本", ShopRarity.Rare, 320f, true,
                    mods: new[] { PMod(PartStat.DamagePct, -0.15f) },
                    desc: "击杀敌人时额外获得20%经验，伤害倍率−15%",
                    xpOnKillPct: 0.20f),

                Part("parts_B_0_020", "大物砝码", ShopRarity.Rare, 350f, true,
                    mods: new[] { PMod(PartStat.DamagePct, 0.30f) }, desc: "伤害倍率+30%"),

                Part("parts_B_0_021", "轻量化外壳", ShopRarity.Rare, 330f, true,
                    mods: new[] { PMod(PartStat.CooldownPct, -0.25f) }, desc: "冷却−25%"),

                Part("parts_C_0_022", "跳线帽", ShopRarity.Common, 200f, true,
                    mods: new[] { PMod(PartStat.CoreTrigger, 0.05f) }, desc: "武器核心触发率+5%"),

                Part("parts_B_C_023", "瓶起子", ShopRarity.Rare, 338f, true,
                    mods: new[] { PMod(PartStat.ArmorBreakChance, 0.15f) }, desc: "破甲概率+0.15"),

                Part("parts_A_0_024", "液氮瓶", ShopRarity.Epic, 680f, true,
                    mods: new[] { PMod(PartStat.CoreTrigger, 0.35f) },
                    desc: "武器核心触发率+35%，对带元素异常敌人伤害+35%，对无状态敌人伤害−15%",
                    statusTargetDamagePct: 0.35f, cleanTargetDamagePct: -0.15f),

                Part("parts_A_0_025", "大抄", ShopRarity.Epic, 700f, true,
                    mods: null,
                    desc: "该武器每装1件配件（含自身），伤害倍率+12%、范围+6%",
                    damagePctPerPart: 0.12f, rangePctPerPart: 0.06f),

                Part("parts_A_0_026", "LUG 镜像源", ShopRarity.Epic, 720f, true,
                    mods: null,
                    desc: "每次命中叠1层缓存（上限8层，2.5s未命中清空），每层伤害+5%、冷却−3.5%",
                    hitStreakMaxStacks: 8, hitStreakDamagePct: 0.05f, hitStreakCooldownPct: -0.035f, hitStreakDuration: 2.5f),

                Part("parts_S_0_027", "Desk Reject", ShopRarity.Legendary, 1150f, true,
                    mods: new[]
                    {
                        PMod(PartStat.DamagePct, 0.85f),
                        PMod(PartStat.CooldownPct, 0.35f),
                    },
                    desc: "伤害倍率+85%，暴击率+20%，冷却+35%，对生命≤35%的敌人额外造成+40%伤害",
                    critChanceBonus: 0.20f, executeThreshold: 0.35f, executeDamagePct: 0.40f),

                // ══ 弹幕 ══
                Part("parts_B_B_003", "加长粉笔盒", ShopRarity.Rare, 360f, false, WeaponType.Barrage,
                    mods: new[] { PMod(PartStat.Pierce, 2f) }, desc: "穿透+2"),

                Part("parts_C_B_004", "后坐力弹簧", ShopRarity.Common, 160f, false, WeaponType.Barrage,
                    mods: null, desc: "攻击时向反方向发射一颗子弹", reverseShot: true),

                Part("parts_B_B_005", "黑板擦喷口", ShopRarity.Rare, 300f, false, WeaponType.Barrage,
                    mods: new[]
                    {
                        PMod(PartStat.DamagePct, -0.15f),
                        PMod(PartStat.SpreadDeg, 20f),
                        PMod(PartStat.Count, 3f),
                    }, desc: "伤害倍率−15%，散射+20%，子弹数+3"),

                // ══ 地面 ══
                Part("parts_C_D_007", "双头墨水瓶", ShopRarity.Common, 170f, false, WeaponType.Ground,
                    mods: new[] { PMod(PartStat.Count, 1f) }, desc: "数量+1"),

                Part("parts_C_D_008", "慢干墨水", ShopRarity.Common, 170f, false, WeaponType.Ground,
                    mods: new[] { PMod(PartStat.DurationPct, 0.50f) }, desc: "持续时间+50%"),

                Part("parts_B_D_009", "速干配方", ShopRarity.Rare, 360f, false, WeaponType.Ground,
                    mods: new[]
                    {
                        PMod(PartStat.DamageIntervalPct, -0.20f),
                        PMod(PartStat.DurationPct, 0.20f),
                    }, desc: "伤害间隔−20%，持续时间+20%"),

                Part("parts_A_D_014", "报销单", ShopRarity.Epic, 780f, false, WeaponType.Ground,
                    mods: new[]
                    {
                        PMod(PartStat.DurationPct, 0.20f),
                        PMod(PartStat.RangePct, 0.10f),
                    }, desc: "敌人每次受到该武器物理伤害时获得1经验，持续时间+20%，范围+10%",
                    xpPerHit: 1f),

                // ══ 挥砍 ══
                Part("parts_C_A_010", "加长笔杆", ShopRarity.Common, 270f, false, WeaponType.Melee,
                    mods: new[]
                    {
                        PMod(PartStat.CooldownPct, 0.20f),
                        PMod(PartStat.RangePct, 0.30f),
                    }, desc: "冷却+20%，范围+30%"),

                Part("parts_C_A_011", "加重笔帽", ShopRarity.Common, 220f, false, WeaponType.Melee,
                    mods: new[] { PMod(PartStat.KnockbackChance, 0.2f) }, desc: "击退概率+0.2"),

                Part("parts_B_A_012", "双持钢笔", ShopRarity.Rare, 420f, false, WeaponType.Melee,
                    mods: null, desc: "攻击两次", extraStrike: true),

                // ══ 穿透 ══
                Part("parts_C_C_015", "光学瞄准镜", ShopRarity.Common, 210f, false, WeaponType.Pierce,
                    mods: new[]
                    {
                        PMod(PartStat.RangePct, 0.25f),
                        PMod(PartStat.CooldownPct, 0.10f),
                    }, desc: "攻击距离+25%，冷却+10%"),

                Part("parts_A_C_016", "穿甲笔尖", ShopRarity.Epic, 660f, false, WeaponType.Pierce,
                    mods: new[] { PMod(PartStat.RangePct, 0.20f) },
                    desc: "攻击距离+20%，一次造成伤害≥3个敌人时获得2s伤害倍率+70%",
                    crowdThreshold: 3, crowdDamagePct: 0.70f, crowdDuration: 2f),

                Part("parts_B_C_017", "散弹改装", ShopRarity.Rare, 500f, false, WeaponType.Pierce,
                    mods: new[]
                    {
                        PMod(PartStat.DamagePct, -0.50f),
                        PMod(PartStat.SpreadDeg, 40f),
                        PMod(PartStat.Count, 2f),
                    }, desc: "伤害倍率−50%，散射+40%，数量+2"),

                Part("parts_S_C_018", "欧米伽", ShopRarity.Legendary, 1120f, false, WeaponType.Pierce,
                    mods: null, desc: "攻击方向变为随机，冷却固定变为0.15s", randomDirection: true, fixedCooldown: 0.15f),

                Part("parts_C_C_019", "截短笔杆", ShopRarity.Common, 165f, false, WeaponType.Pierce,
                    mods: new[]
                    {
                        PMod(PartStat.DamagePct, 0.25f),
                        PMod(PartStat.RangePct, -0.20f),
                    }, desc: "伤害倍率+25%，攻击距离−20%"),
            };
        }

        private static PartModifier PMod(PartStat stat, float amount)
        {
            return new PartModifier { stat = stat, amount = amount };
        }

        private static WeaponPartConfig Part(
            string id, string name, ShopRarity rarity, float price, bool anyWeapon,
            WeaponType type = WeaponType.Melee, PartModifier[] mods = null, string desc = "",
            bool reverseShot = false, bool extraStrike = false, bool randomDirection = false,
            float fixedCooldown = 0f, float xpPerHit = 0f, float xpOnKillPct = 0f,
            int crowdThreshold = 0, float crowdDamagePct = 0.7f, float crowdDuration = 2f,
            float statusTargetDamagePct = 0f, float cleanTargetDamagePct = 0f,
            float damagePctPerPart = 0f, float rangePctPerPart = 0f,
            int hitStreakMaxStacks = 0, float hitStreakDamagePct = 0f,
            float hitStreakCooldownPct = 0f, float hitStreakDuration = 2.5f,
            float critChanceBonus = 0f, float executeThreshold = 0f, float executeDamagePct = 0f)
        {
            var part = ScriptableObject.CreateInstance<WeaponPartConfig>();

            part.name = "WeaponPart_" + id;
            part.partId = id;
            part.displayName = name;
            part.rarity = rarity;
            part.basePrice = price;
            part.anyWeapon = anyWeapon;
            part.weaponType = type;
            part.description = desc;

            // 配件图标：Resources/Art/Parts/<partId>.png（没有就退回占位菱形）
            var partIcon = Resources.Load<Sprite>("Art/Parts/" + id);

            if (partIcon != null) part.icon = partIcon;
            part.modifiers = mods ?? new PartModifier[0];

            part.reverseShot = reverseShot;
            part.extraStrike = extraStrike;
            part.randomDirection = randomDirection;
            part.fixedCooldown = fixedCooldown;
            part.xpPerHit = xpPerHit;
            part.xpOnKillPct = xpOnKillPct;
            part.crowdThreshold = crowdThreshold;
            part.crowdDamagePct = crowdDamagePct;
            part.crowdDuration = crowdDuration;
            part.statusTargetDamagePct = statusTargetDamagePct;
            part.cleanTargetDamagePct = cleanTargetDamagePct;
            part.damagePctPerPart = damagePctPerPart;
            part.rangePctPerPart = rangePctPerPart;
            part.hitStreakMaxStacks = hitStreakMaxStacks;
            part.hitStreakDamagePct = hitStreakDamagePct;
            part.hitStreakCooldownPct = hitStreakCooldownPct;
            part.hitStreakDuration = hitStreakDuration;
            part.critChanceBonus = critChanceBonus;
            part.executeThreshold = executeThreshold;
            part.executeDamagePct = executeDamagePct;

            return part;
        }

        private static TalentNode Node(
            string id, string name, string branch, int branchIndex, int tier,
            TalentEffect effect, string description,
            float[] ranks, float[] extras, float maxValue = 0f, string maxDesc = "",
            string branchTag = "")
        {
            return new TalentNode
            {
                id = id,
                displayName = name,
                branchName = branch,
                branchTag = branchTag,
                branchIndex = branchIndex,
                tier = tier,
                effect = effect,
                description = description,
                rankValues = ranks ?? new float[0],
                extraValues = extras ?? new float[0],
                maxRankValue = maxValue,
                maxRankDescription = maxDesc
            };
        }
    }
}
