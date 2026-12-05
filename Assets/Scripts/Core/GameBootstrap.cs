using System.Collections;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 游戏总装配器。
    ///
    /// ════════════════════════════════════════════════════════════
    /// 【全自动装配的三个层次】
    ///
    ///  1. 场景里没有 GameBootstrap？
    ///     → [RuntimeInitializeOnLoadMethod] 自动造一个。
    ///       所以在任意空场景里按 Play 都能直接开玩，不需要摆任何物体。
    ///
    ///  2. 没有配置资产？
    ///     → 运行时用内存默认值创建一份，绝不因为"资产没建"就黑屏。
    ///
    ///  3. 没有预制体、没有图、没有材质？
    ///     → 全部由 SpriteFactory / PlayerController.Create / EnemyAI.CreateEmpty
    ///       在代码里造出来。
    ///
    ///  换句话说：**这个工程里没有任何一项需要你在 Inspector 里拖。**
    /// ════════════════════════════════════════════════════════════
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-1000)]
    public sealed class GameBootstrap : MonoBehaviour
    {
        public static GameBootstrap Instance { get; private set; }

        /// <summary>正在重开。其他系统看到它为 true 就跳过本帧逻辑。</summary>
        public static bool IsRestarting { get; private set; }

        [Header("配置（留空则运行时自动生成默认值）")]
        [SerializeField] private GameConfig config;

        [Header("敌人种类（留空则自动加载 / 生成 10 种）")]
        [SerializeField] private EnemyConfig[] enemyTypes;

        [Header("武器（留空则自动加载 / 生成 5 把）")]
        [SerializeField] private WeaponConfig[] weaponTypes;

        [Header("技能（留空则自动加载 / 生成 8 个）")]
        [SerializeField] private SkillConfig[] skillTypes;

        [Header("天赋树（留空则自动加载 / 生成）")]
        [SerializeField] private TalentTreeConfig talentTree;

        [Tooltip("火焰核心天赋树。留空则运行时加载 / 生成")]
        [SerializeField] private TalentTreeConfig fireTalentTree;

        [Tooltip("剧毒核心天赋树。留空则运行时加载 / 生成")]
        [SerializeField] private TalentTreeConfig poisonTalentTree;

        [Tooltip("雷电核心天赋树。留空则运行时加载 / 生成")]
        [SerializeField] private TalentTreeConfig electricTalentTree;

        [Header("商店商品池（留空则自动加载 / 生成）")]

        [Header("武器配件池（留空则自动加载 / 生成）")]
        [SerializeField] private WeaponPartConfig[] weaponParts;

        /// <summary>本局实际装备的武器（由 config.defaultWeaponIds 解析而来）</summary>
        private WeaponConfig[] equippedWeapons;

        private Camera cam;
        private PlayerController player;
        private EnemySpawner spawner;

        /// <summary>全局配置，其他组件会来读</summary>
        public GameConfig Config => config;

        /// <summary>天赋树</summary>
        public TalentTreeConfig TalentTree => talentTree;

        /// <summary>火焰核心天赋树（三选一里作为「新核心」出现）</summary>
        public TalentTreeConfig FireTalentTree => fireTalentTree;

        /// <summary>剧毒核心天赋树</summary>
        public TalentTreeConfig PoisonTalentTree => poisonTalentTree;

        /// <summary>雷电核心天赋树</summary>
        public TalentTreeConfig ElectricTalentTree => electricTalentTree;

        /// <summary>商店商品池</summary>

        /// <summary>武器配件池</summary>
        public WeaponPartConfig[] WeaponParts => weaponParts;

        /// <summary>可用武器池</summary>
        public WeaponConfig[] WeaponTypes => weaponTypes;

        /// <summary>可用敌人池</summary>
        public EnemyConfig[] EnemyTypes => enemyTypes;

        /// <summary>主相机</summary>
        public Camera MainCamera => cam;

        // ════════════════════════════════════════════════════
        //  自动启动
        // ════════════════════════════════════════════════════

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBoot()
        {
            // 场景里已经手动放了 GameBootstrap 就用它，不重复造
            if (FindAnyObjectByType<GameBootstrap>() != null) return;

            // 防止上一局残留（关掉 Domain Reload 时 Instance 可能是旧值）
            Instance = null;

            var go = new GameObject("[GameBootstrap]");
            go.AddComponent<GameBootstrap>();

            Debug.Log("[启动] 场景里没有 GameBootstrap，已自动创建并装配整局游戏。");
        }

        // ════════════════════════════════════════════════════
        //  生命周期
        // ════════════════════════════════════════════════════

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;

            // 兜底：保证新建的 bootstrap 一定不在"重开中"状态
            IsRestarting = false;

            EnsureConfig();

            BuildWorld();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>
        /// 原始配置（只读）。升级系统绝不碰它。
        ///
        /// config   = 本局运行副本，会被升级改写
        /// sourceConfig = 干净的原始值，重开时从它重新克隆
        /// </summary>
        private GameConfig sourceConfig;

        /// <summary>准备配置来源（不克隆）</summary>
        private void EnsureConfig()
        {
            if (sourceConfig == null)
            {
                // 序列化字段里可能已经绑了资产（编辑器工具建的场景就是这样）
                sourceConfig = config;

                // 没绑就试着从 Resources 找
                if (sourceConfig == null) sourceConfig = Resources.Load<GameConfig>("Data/GameConfig");

                // 还找不到就用内存默认值，保证一定能跑
                if (sourceConfig == null)
                {
                    sourceConfig = DefaultContent.CreateGameConfig();
                    sourceConfig.name = "GameConfig(运行时默认)";
                }
            }

            CloneConfig();

            // ── 旧场景兜底 ──
            // v1 建的场景只有 config + enemyTypes（3 种基础怪），没有武器/技能/天赋。
            // 如果照单全收，就会变成"新系统 + 3 种旧怪"的怪胎：
            // 没有精英没有 BOSS，天赋树也是空的。所以整体切回默认内容。
            bool legacyScene = (weaponTypes == null || weaponTypes.Length == 0)
                               && (skillTypes == null || skillTypes.Length == 0)
                               && talentTree == null;

            if (legacyScene && enemyTypes != null && enemyTypes.Length > 0)
            {
                Debug.Log("[启动] 检测到旧版场景数据（没有武器/技能/天赋引用），已整体切换到默认内容。" +
                          "\n  想用资产版：Campus/1. 生成默认数据资产 → Campus/2. 自动搭建场景");

                enemyTypes = null;
            }

            // ── 敌人 ──
            if (CountNonNull(enemyTypes) == 0)
            {
                if (enemyTypes != null && enemyTypes.Length > 0)
                {
                    Debug.LogWarning($"[启动] enemyTypes 有 {enemyTypes.Length} 个空槽位，已回退到默认敌人表。");
                }

                var fromResources = Resources.LoadAll<EnemyConfig>("Data/Enemies");

                if (CountNonNull(fromResources) > 0)
                {
                    enemyTypes = fromResources;
                }
                else
                {
                    enemyTypes = DefaultContent.CreateEnemies();
                    Debug.Log($"[启动] 没有敌人配置资产，已用内存默认值生成 {enemyTypes.Length} 种敌人。");
                }
            }

            // ── 武器 ──
            if (CountNonNull(weaponTypes) == 0)
            {
                if (weaponTypes != null && weaponTypes.Length > 0)
                {
                    Debug.LogWarning($"[启动] weaponTypes 有 {weaponTypes.Length} 个空槽位，已回退到默认武器表。");
                }

                var fromResources = Resources.LoadAll<WeaponConfig>("Data/Weapons");

                weaponTypes = CountNonNull(fromResources) > 0
                    ? fromResources
                    : DefaultContent.CreateWeapons();
            }

            // ── 技能 ──
            if (CountNonNull(skillTypes) == 0)
            {
                if (skillTypes != null && skillTypes.Length > 0)
                {
                    Debug.LogWarning($"[启动] skillTypes 有 {skillTypes.Length} 个空槽位，已回退到默认技能表。");
                }

                var fromResources = Resources.LoadAll<SkillConfig>("Data/Skills");

                skillTypes = CountNonNull(fromResources) > 0
                    ? fromResources
                    : DefaultContent.CreateSkills();
            }

            SkillLibrary.Clear();
            SkillLibrary.RegisterAll(skillTypes);

            // ── 天赋树 ──
            if (talentTree == null)
            {
                talentTree = Resources.Load<TalentTreeConfig>("Data/TalentTree_Frost");

                if (talentTree == null) talentTree = DefaultContent.CreateTalentTree();
            }

            // ── 火焰核心 ──
            // 没绑定资产时用内存默认值兜底，保证「只有火焰核心」也能开局。
            // 是否真的装备由 config.startWithFireCore 决定（见 BuildWorld）。
            if (fireTalentTree == null)
            {
                fireTalentTree = Resources.Load<TalentTreeConfig>("Data/TalentTree_Fire");

                if (fireTalentTree == null) fireTalentTree = DefaultContent.CreateFireTalentTree();
            }

            // ── 剧毒核心 ──
            if (poisonTalentTree == null)
            {
                poisonTalentTree = Resources.Load<TalentTreeConfig>("Data/TalentTree_Poison");

                if (poisonTalentTree == null) poisonTalentTree = DefaultContent.CreatePoisonTalentTree();
            }

            // ── 雷电核心 ──
            if (electricTalentTree == null)
            {
                electricTalentTree = Resources.Load<TalentTreeConfig>("Data/TalentTree_Electric");

                if (electricTalentTree == null) electricTalentTree = DefaultContent.CreateElectricTalentTree();
            }

            equippedWeapons = ResolveWeapons(config != null ? config.defaultWeaponIds : null);

            // ── 武器配件池 ──
            if (CountNonNull(weaponParts) == 0)
            {
                // 场景里数组可能有 23 个槽位但**全是空引用**
                // （生成器重建资产换了 GUID，场景还指向旧资产）。
                // 这种情况只看 Length 是发现不了的，必须数非空项。
                if (weaponParts != null && weaponParts.Length > 0)
                {
                    Debug.LogWarning(
                        $"[启动] weaponParts 有 {weaponParts.Length} 个槽位但全是空引用 —— " +
                        "场景引用已失效（多半是生成器删了重建资产，换了 GUID）。" +
                        "已自动回退到默认配件表。\n" +
                        "  修复：Campus/2. 自动搭建场景");
                }

                weaponParts = Resources.LoadAll<WeaponPartConfig>("Data/Parts");

                if (CountNonNull(weaponParts) == 0)
                {
                    weaponParts = DefaultContent.CreateWeaponParts();
                }
            }

            // 美术自检：数据里贴图为空时按 id 兜底重载，并统计缺图数量
            ArtAudit.Run(enemyTypes, weaponTypes, weaponParts);
        }

        /// <summary>把配置里的武器编号解析成资产</summary>
        /// <summary>
        /// 数组里有多少个非空元素。
        ///
        /// 【为什么不直接用 Length】
        ///  场景序列化的数组可能是「长度 23、全是 null」——
        ///  Unity 序列化会保留槽位数量，但引用目标没了就是空。
        ///  只看 Length 会以为数据都在，实际一项都用不了。
        ///  这是生成器删了重建资产（换 GUID）之后的典型症状。
        /// </summary>
        private static int CountNonNull<T>(T[] array) where T : Object
        {
            if (array == null) return 0;

            int n = 0;

            for (int i = 0; i < array.Length; i++)
            {
                if (array[i] != null) n++;
            }

            return n;
        }

        private WeaponConfig[] ResolveWeapons(string[] ids)
        {
            if (ids == null || ids.Length == 0 || weaponTypes == null) return new WeaponConfig[0];

            var result = new System.Collections.Generic.List<WeaponConfig>(ids.Length);

            for (int i = 0; i < ids.Length; i++)
            {
                if (string.IsNullOrEmpty(ids[i])) continue;

                for (int j = 0; j < weaponTypes.Length; j++)
                {
                    var w = weaponTypes[j];

                    if (w == null || w.weaponId != ids[i]) continue;

                    result.Add(w);
                    break;
                }
            }

            return result.ToArray();
        }

        /// <summary>
        /// 从原始配置克隆出本局的运行副本。
        ///
        /// 【为什么必须克隆】
        ///  升级系统会直接改 config（加伤害、加范围……）。
        ///  如果 config 指向磁盘上的 .asset，改的就是工程文件本身 ——
        ///  退出播放后数值被永久改掉，下一局还继承这个强度。
        ///  克隆之后改的只是内存，退出即还原。
        ///
        /// 【为什么重开时还要再克隆一次】
        ///  否则上一局选的所有强化会带进新一局，
        ///  "重开"就变成了"继续变强"，数值很快失控。
        /// </summary>
        private void CloneConfig()
        {
            if (config != null && config != sourceConfig) Destroy(config);

            config = Instantiate(sourceConfig);
            config.name = sourceConfig.name + "(运行时副本)";
        }

        /// <summary>内存版默认敌人（迟到同学 / 抢座学长 / 背书人群）</summary>
        private static EnemyConfig[] BuildDefaultEnemies()
        {
            var basic = ScriptableObject.CreateInstance<EnemyConfig>();
            basic.name = "EnemyConfig_Basic(运行时)";
            basic.displayName = "迟到同学";
            basic.color = new Color(0.90f, 0.28f, 0.28f, 1f);
            basic.sizeMeters = 0.85f;
            basic.maxHealth = 10f;
            basic.moveSpeed = 2.3f;
            basic.contactDamage = 5f;
            basic.contactInterval = 0.7f;
            basic.xpReward = 1f;
            basic.spawnWeight = 10f;

            var fast = ScriptableObject.CreateInstance<EnemyConfig>();
            fast.name = "EnemyConfig_Fast(运行时)";
            fast.displayName = "外卖骑手";
            fast.color = new Color(0.98f, 0.80f, 0.24f, 1f);
            fast.sizeMeters = 0.7f;
            fast.maxHealth = 6f;
            fast.moveSpeed = 4.2f;
            fast.contactDamage = 4f;
            fast.contactInterval = 0.6f;
            fast.xpReward = 2f;
            fast.spawnWeight = 4f;

            var tank = ScriptableObject.CreateInstance<EnemyConfig>();
            tank.name = "EnemyConfig_Tank(运行时)";
            tank.displayName = "背书人群";
            tank.color = new Color(0.48f, 0.52f, 0.64f, 1f);
            tank.sizeMeters = 1.25f;
            tank.maxHealth = 32f;
            tank.moveSpeed = 1.5f;
            tank.contactDamage = 9f;
            tank.contactInterval = 1f;
            tank.xpReward = 3f;
            tank.spawnWeight = 3f;

            return new[] { basic, fast, tank };
        }

        // ════════════════════════════════════════════════════
        //  搭世界
        // ════════════════════════════════════════════════════

        private void BuildWorld()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            // Unity 官方建议 WebGL 保持默认 -1，严格跟随浏览器 requestAnimationFrame 避免帧步进抖动
            Application.targetFrameRate = -1;
#else
            Application.targetFrameRate = 60;
#endif

            MobilePlatform.EnsureBridge();

            cam = CreateCamera();

        // 方案 B：世界渲到 640×360，再整数倍放大；UI 仍然按屏幕分辨率画
        PixelPerfectView.Create(cam, transform);

            var cover = StartupCover.Show(transform);

        // 世界还没准备好之前先把相机藏起来，避免"先闪一眼地图"
        // 关掉场景里所有相机，主页出现之前屏幕上什么都别画
        var cams = FindObjectsByType<Camera>();

        for (int i = 0; i < cams.Length; i++)
        {
            if (cams[i] != null) cams[i].enabled = false;
        }

        ObjectPoolManager.Ensure(transform);

            player = PlayerController.Create(config, transform, talentTree);

            // 多地图：玩家建好之后立刻加载地图（背景 / 碰撞 / 传送门 / 出生点）。
            // 放在刷怪器和 HUD 之前，保证第一波怪出现时玩家已经站在合法坐标上。
            MapManager.Create(transform);

        MapMechanics.Create(transform);

            // 主角像素形象（Q 版白双马尾），替换程序化占位方块
            PlayerAvatar.Attach(player);

            WeaponController.Create(config, player, transform, equippedWeapons);

        WeaponOrbitVisual.Create(player);

            spawner = EnemySpawner.Create(config, enemyTypes, cam, transform);

            // 一局的节奏导演：精英波 / BOSS / 通关判定
            RunDirector.Create(spawner, transform);

            HUDController.Create(transform);

            VirtualJoystick.Create(transform);

            BossHpBar.Create(transform);

            ScreenFlash.Create(transform);
            RelicPanel.Create(transform);
            BackpackPanel.Create(transform);
            HudButtons.Create(transform);
            MinimapHud.Create(transform);

            // 波次 / BOSS 倒计时提示
            WaveTimerHUD.Create(transform);

        Sfx.Init(transform);

        var orbSpawnerGo = new GameObject("[SakuraOrbSpawner]");
        orbSpawnerGo.transform.SetParent(transform, false);
        orbSpawnerGo.AddComponent<SakuraOrbSpawner>();

        MapBgm.Create(transform);

        GameMenu.Create(transform);

        var cams2 = FindObjectsByType<Camera>();

        for (int i = 0; i < cams2.Length; i++)
        {
            if (cams2[i] != null) cams2[i].enabled = true;
        }

        if (cover != null) cover.FadeOut(0.5f);

        // 调试训练场：F2 开关，复用已加载武器数组避免每局泄漏 SO
        TrainingGround.Create(transform, enemyTypes, weaponTypes);

        WeaponSwapPanel.Create(transform);

        // 操场体测机制 + 触发播报
        FitnessSystem.Create(transform);

        // 水上报告厅的两个喷泉（动态版）
        FountainDecor.Create(transform);

            // 局内商店：逻辑 + 面板。
            // 面板 sortingOrder 低于升级面板，所以升级弹窗会盖住商店。
            // 商店系统已按需求停用（保留脚本，不再创建实例）

            // 天赋三选一面板要最后创建：它的 Canvas sortingOrder 更高，盖在 HUD 上面
            TalentPanel.Create(transform, player);

            // 配件安装选择：三选一 / 商店里「这件配件装到哪把武器」的二级弹窗。
            // sortingOrder 最高（120），盖在商店和升级面板之上。
            PartAssignPanel.Create(transform);

            Debug.Log(
                "════════ 妮可幸存者 启动完成 ════════\n" +
                $"  玩家移速 {config.playerMoveSpeed}  最大生命 {config.playerMaxHealth}\n" +
                $"  子弹伤害 {config.projectileDamage} / 间隔 {config.projectileInterval}s\n" +
                $"  挥砍伤害 {config.meleeDamage} / 半径 {config.meleeRadius}m\n" +
                $"  敌人种类 {enemyTypes.Length}\n" +
                "  操作：WASD 或 方向键移动\n" +
                "  武器会自动索敌并开火，不用按键\n" +
                "  升级时按 1 / 2 / 3 选强化", this);
        }

        private Camera CreateCamera()
        {
            // 场景里已有主相机就复用，避免出现两台相机互相覆盖
            var existing = Camera.main;

            if (existing != null)
            {
                existing.orthographic = true;
                existing.orthographicSize = config.cameraSize;
            CameraZoomByLevel.Attach(existing, config.cameraSize);
                existing.backgroundColor = config.backgroundColor;
                existing.clearFlags = CameraClearFlags.SolidColor;
                return existing;
            }

            var camGo = new GameObject("Main Camera");

            // MainCamera 是 Unity 内置标签，一定存在，不会抛异常
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(0f, 0f, -10f);

            var camera = camGo.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = config.cameraSize;
        CameraZoomByLevel.Attach(camera, config.cameraSize);
            camera.backgroundColor = config.backgroundColor;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.transform.position = new Vector3(0f, 0f, -10f);

            return camera;
        }

        // ════════════════════════════════════════════════════
        //  相机跟随
        // ════════════════════════════════════════════════════

        private void LateUpdate()
        {
            if (cam == null || player == null) return;

            Vector3 target = new Vector3(player.Position.x, player.Position.y, -10f);

            // 平滑跟随：直接吸附会让画面很晃
            Vector3 pos = Vector3.Lerp(
                cam.transform.position, target, 1f - Mathf.Exp(-12f * Time.deltaTime));

            // 夹在地图边界内，别让玩家走到边缘就看到黑边
            pos = ClampCameraToMap(pos);

            cam.transform.position = pos;
        }

        /// <summary>
        /// 相机夹边：把镜头中心限制在地图范围减去半个视口内，
        /// 地图比视口还小的方向就居中。
        /// </summary>
        private Vector3 ClampCameraToMap(Vector3 pos)
        {
            var map = MapManager.Instance != null ? MapManager.Instance.CurrentMap : null;

            if (map == null) return pos;

            float halfH = cam.orthographicSize;
            float halfW = halfH * cam.aspect;

            float mapHalfW = map.WidthMeters * 0.5f;
            float mapHalfH = map.HeightMeters * 0.5f;

            float minX = -mapHalfW + halfW;
            float maxX = mapHalfW - halfW;
            float minY = -mapHalfH + halfH;
            float maxY = mapHalfH - halfH;

            pos.x = minX <= maxX ? Mathf.Clamp(pos.x, minX, maxX) : 0f;
            pos.y = minY <= maxY ? Mathf.Clamp(pos.y, minY, maxY) : 0f;

            return pos;
        }

        // ════════════════════════════════════════════════════
        //  调试
        // ════════════════════════════════════════════════════

        private float nextStatusTime;

        private void Update()
        {
            UnstuckWatchdog();

            // 死亡后按 R 开新一局
            if (playerDead && Input.GetKeyDown(KeyCode.R))
            {
                Restart();
                return;
            }

            // 火焰状态推进（燃烧跳伤 / 余烬衰减）。
            // 放在这里而不是每个敌人自己 Update：
            // 燃烧列表只有一份，回池/死亡只需从一处摘除，
            // 不会出现「敌人已经回池，但它身上的火还在原坐标烧」。
            if (!GameBootstrap.IsRestarting) FireSystem.Tick(Time.deltaTime);

            // 中毒跳伤 / 传播推进（同理由：列表只有一份，回池从一处摘除）
            if (!GameBootstrap.IsRestarting) PoisonSystem.Tick(Time.deltaTime);

            // 感电到期清理（电没有 DOT，tick 很轻）
            if (!GameBootstrap.IsRestarting) ElectricSystem.Tick(Time.deltaTime);

            if (config == null || !config.logStatus) return;

            if (Time.time < nextStatusTime) return;

            nextStatusTime = Time.time + 1f;

            var poolStatus = ObjectPoolManager.Instance != null
                ? ObjectPoolManager.Instance.GetStatus()
                : "无池";

            Debug.Log(
                $"[状态] t={spawner?.Elapsed ?? 0f:0}s  " +
                $"存活敌人={spawner?.AliveCount ?? 0}  击杀={spawner?.Kills ?? 0}  " +
                $"玩家血={player?.Health ?? 0f:0}/{player?.MaxHealth ?? 0f:0}  " +
                $"等级={player?.Level ?? 0}\n        {poolStatus}");
        }

        // ════════════════════════════════════════════════════
        //  重开
        // ════════════════════════════════════════════════════

        private bool playerDead;

        private void OnEnable()
        {
            GameEvents.PlayerDied += HandlePlayerDied;
        }

        private void OnDisable()
        {
            GameEvents.PlayerDied -= HandlePlayerDied;
        }

        private void HandlePlayerDied()
        {
            playerDead = true;
        }

        /// <summary>
        /// 原地重开：销毁本次自动建出来的所有物体，然后重新装配一遍。
        ///
        /// 【为什么不用 SceneManager.LoadScene】
        ///  「空场景里按 Play 也能玩」靠的是 AfterSceneLoad 的自动装配，
        ///  而它只在应用启动时触发一次。重载场景后不会再触发，
        ///  结果就是重开后是一片空白。
        ///  另外未保存的场景没有 buildIndex，LoadScene 也调不动。
        ///  所以这里走「销毁 + 重建」，和启动路径完全一致。
        /// </summary>
        /// <summary>
        /// 卡死兜底：如果 timeScale 被冻住、但没有任何面板声称在暂停，
        /// 说明某个面板抛异常没来得及恢复 —— 这里强制恢复，并继续发奖励。
        /// </summary>
        private float stuckTimer;

        private void UnstuckWatchdog()
        {
            if (Time.timeScale > 0.001f)
            {
                stuckTimer = 0f;
                return;
            }

            if (GamePause.IsPaused)
            {
                stuckTimer = 0f;
                return;
            }

            stuckTimer += Time.unscaledDeltaTime;

            // 连续 0.5 秒"冻结但没人暂停"→ 判定为卡死
            if (stuckTimer < 0.5f) return;

            stuckTimer = 0f;

            Debug.LogWarning("[兜底] 检测到时间被冻结但没有面板在暂停，强制恢复。");

            Time.timeScale = 1f;

            TalentPanel.ForceContinueAfterStuck();
        }

        /// <summary>
        /// 统一复位本局所有临时物体、UI 模态栈与静态运行期缓存。
        /// 局内机制单例均已通过 RunLifecycle.AttachRunScoped 挂在本 Bootstrap 子节点下，
        /// 随 RestartRoutine 销毁子节点自动清理，不再依赖全场景 Transform 字符串扫描。
        /// </summary>
        private static void PurgeMechanics()
        {
            RunLifecycle.ResetRun();

            // 静态进度与全局状态一起归零
            TrackLapMechanic.ResetAll();
            KtxLabMechanic.ResetAll();
            FitnessMods.Reset();
            FitnessSystem.ResetStatic();
            RunProgress.Reset();
            RunDirector.ResetStatic();
            TrainingGround.ResetStatic();
            EndOverlay.Hide();
            RelicPanel.ResetStatic();
            TalentPanel.ResetStatic();
            MenuBackdrop.ResetStatic();
            OrbitWeapon.ReleaseAll();
            BoomerangShot.ClearAll();
            C4Charge.ClearAll();
            Projectile.Active.Clear();
            EnemyProjectile.Active.Clear();
            EnemyAI.HasPendingPosition = false;
            EnemySpawner.WarpBlocked = false;
            MapManager.BossFightActive = false;
            PlayerController.ExtraMoveMultiplier = 1f;
        }

        public void Restart()
        {
            if (IsRestarting) return;

            IsRestarting = true;
            PurgeMechanics();
            RelicState.Reset();

            StartCoroutine(RestartRoutine());
        }

        private IEnumerator RestartRoutine()
        {
            playerDead = false;

            // 这一帧之内，其他组件的 Update 还会跑（Destroy 要到帧末才生效）。
            // 用这个标记把它们挡住，避免往一个正在拆掉的世界里继续刷怪。
            IsRestarting = true;

            // 升级面板 / 商店 / 选武器窗口可能把时间停住了，先恢复。
            // 用 GamePause.Clear() 而不是直接写 timeScale=1：
            // 它会同时清掉残留的暂停登记，避免新一局被旧面板的 owner 卡住。
            GamePause.Clear();

            // 本 bootstrap 名下的东西全部销毁（玩家/武器/刷怪器/HUD/池…）
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                Destroy(transform.GetChild(i).gameObject);
            }

            // 静态状态必须手动清：
            //  · 两个 Active 列表存着马上要被销毁的引用
            //  · 事件总线还挂着旧 HUD / 旧面板的委托
            EnemyAI.Active.Clear();
            PickupItem.Active.Clear();
            GameEvents.ClearAll();

            // 火焰系统的燃烧列表也存着旧敌人的引用，一起清
            FireSystem.Clear();
            PoisonSystem.Clear();
            ElectricSystem.Clear();

            // ClearAll 把本对象自己的订阅也清掉了，必须补回来，
            // 否则重开之后第二次死亡就不会再有反应（R 键失效）。
            GameEvents.PlayerDied += HandlePlayerDied;

            // 等一帧让 Destroy 真正生效，否则会和新对象重名/重叠
            yield return null;

            // 再清一次：Destroy 之后对象才真正变成 null
            EnemyAI.Active.Clear();
            PickupItem.Active.Clear();

            player = null;
            spawner = null;

            // 关键：重新克隆配置，把上一局的强化清掉
            CloneConfig();

            BuildWorld();

            IsRestarting = false;

            Debug.Log("[重开] 新的一局开始。");
        }
    }
}


