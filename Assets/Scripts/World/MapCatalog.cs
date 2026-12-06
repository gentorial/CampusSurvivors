namespace Campus
{
    /// <summary>
    /// 单张地图的权威静态元数据（ID / 名称 / 区域前缀 / 难度 / BOSS / 缩放 / 图鉴文案 / BGM）。
    /// 所有跨系统地图查询统一从 MapCatalog 读取，消除散落各处的 6 图 switch。
    /// </summary>
    public sealed class MapSpec
    {
        public string Id;
        public string Name;
        public string Region;
        public int Tier;
        public string BossId;
        public bool BossAtCenter;
        public string BossToast;
        public float EnemySkillRateScale;
        public float EnemyMoveSpeedScale;
        public string CodexMechanic;
        public string CodexBossTrigger;
        public string BgmPath;
    }

    /// <summary>6 张校园地图的唯一元数据目录。</summary>
    public static class MapCatalog
    {
        public const string DefaultMapId = "sakura_avenue";
        public const string FallbackBossId = "Enemy_A_BOSS_001";

        public static readonly MapSpec[] All =
        {
            new MapSpec
            {
                Id = "sakura_avenue",
                Name = "樱花大道",
                Region = "A",
                Tier = 1,
                BossId = "Enemy_A_BOSS_001",
                BossAtCenter = true,
                BossToast = "时光匆匆，转眼到了期中时节",
                EnemySkillRateScale = 1.25f,
                EnemyMoveSpeedScale = 0.75f,
                CodexMechanic = "电瓶车沿大道上下穿行（撞飞敌我）；从樱花树下经过会掉落回血 5% 的花瓣。",
                CodexBossTrigger = "提前召 BOSS：穿过全部 8 棵樱花树 → 「岁月如流，转眼到了期中」",
                BgmPath = "Audio/map_sakura",
            },
            new MapSpec
            {
                Id = "water_hall",
                Name = "水上报告厅",
                Region = "B",
                Tier = 2,
                BossId = "Enemy_B_BOSS_001",
                BossAtCenter = false,
                BossToast = "鸽王来袭！",
                EnemySkillRateScale = 1.25f,
                EnemyMoveSpeedScale = 1f,
                CodexMechanic = "大片水域地形（水禽只游水路，飞鸟无视地形）；两座喷泉每 8 秒喷发，清弹并震浮空 2 秒。",
                CodexBossTrigger = "清理水域守卫并推进波次后迎战「鸽王」",
                BgmPath = "Audio/map_water_hall",
            },
            new MapSpec
            {
                Id = "guo_moruo_plaza",
                Name = "郭沫若广场",
                Region = "C",
                Tier = 2,
                BossId = "Enemy_C_BOSS_001",
                BossAtCenter = false,
                BossToast = "小心复活的雕像！",
                EnemySkillRateScale = 1.25f,
                EnemyMoveSpeedScale = 1f,
                CodexMechanic = "广场敌群以群体回血、加速、加攻光环见长，需优先集火辅助单位。",
                CodexBossTrigger = "提前召 BOSS：撞击中央郭沫若雕像 3 次（每次 10s 冷却），雕像本体苏醒参战",
                BgmPath = "Audio/map_plaza",
            },
            new MapSpec
            {
                Id = "canteen",
                Name = "食堂",
                Region = "D",
                Tier = 3,
                BossId = "Enemy_D_BOSS_001",
                BossAtCenter = false,
                BossToast = "你惊扰了食堂阿姨！",
                EnemySkillRateScale = 1.25f,
                EnemyMoveSpeedScale = 1f,
                CodexMechanic = "紧凑室内餐桌阵，近战爆发怪密度高，适合绕桌卡位与控场。",
                CodexBossTrigger = "提前召 BOSS：踩遍全部 8 张餐桌 → 「BOSS 已被激怒，提前刷出」",
                BgmPath = "Audio/map_canteen",
            },
            new MapSpec
            {
                Id = "sports_field",
                Name = "操场",
                Region = "E",
                Tier = 3,
                BossId = "Enemy_E_BOSS_001",
                BossAtCenter = false,
                BossToast = "校园跑时，谨防飞来横球！",
                EnemySkillRateScale = 1f,
                EnemyMoveSpeedScale = 1f,
                CodexMechanic = "持续移动每秒 +5% 移速（上限 +50%）；每 10s 随机体测 15s（1000米 / 仰卧起坐 / 立定跳远）。",
                CodexBossTrigger = "提前召 BOSS：沿跑道环带跑满 3 圈校园跑；引诱 BOSS 进球门触发 7 秒超长眩晕",
                BgmPath = "Audio/map_field",
            },
            new MapSpec
            {
                Id = "ktx_lab",
                Name = "KTX 实验大厅",
                Region = "F",
                Tier = 4,
                BossId = "Enemy_F_BOSS_001",
                BossAtCenter = true,
                BossToast = "反场箍缩启动——准备迎接六百万度等离子体！",
                EnemySkillRateScale = 1f,
                EnemyMoveSpeedScale = 1f,
                CodexMechanic = "左右 25MJ 脉冲电容柜每 22s 向中央发射高压电缆槽电弧（敌我皆伤，可借刀清怪）。",
                CodexBossTrigger = "提前召 BOSS：在四角 4 座激光/微波诊断台各站立读条 2s 完成校准 → 唤醒「KTX · 科大一环」",
                BgmPath = "Audio/map_ktx",
            },
        };

        public static MapSpec Get(string mapId)
        {
            if (string.IsNullOrEmpty(mapId)) return null;

            for (int i = 0; i < All.Length; i++)
            {
                if (All[i].Id == mapId) return All[i];
            }

            return null;
        }

        public static MapSpec GetByBossId(string bossId)
        {
            if (string.IsNullOrEmpty(bossId)) return null;

            for (int i = 0; i < All.Length; i++)
            {
                if (All[i].BossId == bossId) return All[i];
            }

            return null;
        }

        public static string RegionOf(string mapId) => Get(mapId)?.Region ?? "A";

        public static int TierOf(string mapId) => Get(mapId)?.Tier ?? 1;

        public static string BossIdOf(string mapId) => Get(mapId)?.BossId ?? FallbackBossId;

        public static bool BossAtCenter(string mapId) => Get(mapId)?.BossAtCenter ?? false;

        public static string BossToastOf(string mapId) => Get(mapId)?.BossToast;

        public static float EnemySkillRateScaleOf(string mapId) => Get(mapId)?.EnemySkillRateScale ?? 1f;

        public static float EnemyMoveSpeedScaleOf(string mapId) => Get(mapId)?.EnemyMoveSpeedScale ?? 1f;

        public static string BgmPathOf(string mapId) => Get(mapId)?.BgmPath;
    }
}
