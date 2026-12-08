using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityObject = UnityEngine.Object;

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
        private TalentTreeConfig[] talentTrees;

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

        /// <summary>所有已加载的非空元素核心天赋树，按 [Frost, Fire, Poison, Electric] 顺序返回。</summary>
        public TalentTreeConfig[] TalentTrees => talentTrees ?? BuildTalentTreeArray();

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
                sourceConfig = LoadAssetOrFallback(
                    config,
                    "Data/GameConfig",
                    () =>
                    {
                        var fallback = DefaultContent.CreateGameConfig();
                        fallback.name = "GameConfig(运行时默认)";
                        return fallback;
                    });
            }

            CloneConfig();

            bool legacyScene = (weaponTypes == null || weaponTypes.Length == 0)
                               && (skillTypes == null || skillTypes.Length == 0)
                               && talentTree == null;

            if (legacyScene && enemyTypes != null && enemyTypes.Length > 0)
            {
                Debug.Log("[启动] 检测到旧版场景数据（没有武器/技能/天赋引用），已整体切换到默认内容。" +
                          "\n  想用资产版：Campus/1. 生成默认数据资产 → Campus/2. 自动搭建场景");

                enemyTypes = null;
            }

            enemyTypes = LoadArrayOrFallback(enemyTypes, "enemyTypes", "Data/Enemies", DefaultContent.CreateEnemies);
            weaponTypes = LoadArrayOrFallback(weaponTypes, "weaponTypes", "Data/Weapons", DefaultContent.CreateWeapons);
            skillTypes = LoadArrayOrFallback(skillTypes, "skillTypes", "Data/Skills", DefaultContent.CreateSkills);

            SkillLibrary.Clear();
            SkillLibrary.RegisterAll(skillTypes);

            talentTree = LoadAssetOrFallback(talentTree, "Data/TalentTree_Frost", DefaultContent.CreateTalentTree);
            fireTalentTree = LoadAssetOrFallback(fireTalentTree, "Data/TalentTree_Fire", DefaultContent.CreateFireTalentTree);
            poisonTalentTree = LoadAssetOrFallback(poisonTalentTree, "Data/TalentTree_Poison", DefaultContent.CreatePoisonTalentTree);
            electricTalentTree = LoadAssetOrFallback(electricTalentTree, "Data/TalentTree_Electric", DefaultContent.CreateElectricTalentTree);
            talentTrees = BuildTalentTreeArray();

            equippedWeapons = ResolveWeapons(config != null ? config.defaultWeaponIds : null);

            weaponParts = LoadArrayOrFallback(
                weaponParts,
                "weaponParts",
                "Data/Parts",
                DefaultContent.CreateWeaponParts,
                weaponParts != null && weaponParts.Length > 0
                    ? $"[启动] weaponParts 有 {weaponParts.Length} 个槽位但全是空引用 —— 场景引用已失效，已自动回退到默认配件表。\n  修复：Campus/2. 自动搭建场景"
                    : null);

            // 美术自检：数据里贴图为空时按 id 兜底重载，并统计缺图数量
            ArtAudit.Run(enemyTypes, weaponTypes, weaponParts);
        }

        private TalentTreeConfig[] BuildTalentTreeArray()
        {
            var list = new List<TalentTreeConfig>(4);
            if (talentTree != null) list.Add(talentTree);
            if (fireTalentTree != null) list.Add(fireTalentTree);
            if (poisonTalentTree != null) list.Add(poisonTalentTree);
            if (electricTalentTree != null) list.Add(electricTalentTree);
            return list.ToArray();
        }

        private static T LoadAssetOrFallback<T>(T current, string resourcePath, Func<T> fallback) where T : UnityObject
        {
            if (current != null) return current;
            var loaded = Resources.Load<T>(resourcePath);
            return loaded != null ? loaded : fallback();
        }

        private static T[] LoadArrayOrFallback<T>(
            T[] current, string fieldName, string resourcePath, Func<T[]> fallback,
            string emptySlotsWarning = null) where T : UnityObject
        {
            if (CountNonNull(current) > 0) return current;

            if (current != null && current.Length > 0)
            {
                Debug.LogWarning(emptySlotsWarning ?? $"[启动] {fieldName} 有 {current.Length} 个空槽位，已回退到默认表。");
            }

            var fromResources = Resources.LoadAll<T>(resourcePath);
            return CountNonNull(fromResources) > 0 ? fromResources : fallback();
        }

        private static int CountNonNull<T>(T[] array) where T : UnityObject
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
                $"  开局武器 {equippedWeapons.Length}  敌人种类 {enemyTypes.Length}\n" +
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
                EnsureAudioListener(existing);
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
            EnsureAudioListener(camera);

            return camera;
        }

        private static void EnsureAudioListener(Camera target)
        {
            if (target == null) return;

            var listeners = FindObjectsByType<AudioListener>();
            if (listeners.Length > 0)
            {
                for (int i = 0; i < listeners.Length; i++)
                {
                    if (listeners[i] != null && listeners[i].enabled && listeners[i].gameObject.activeInHierarchy)
                        return;
                }

                if (listeners[0] != null) listeners[0].enabled = true;
                return;
            }

            target.gameObject.AddComponent<AudioListener>();
        }

        // ════════════════════════════════════════════════════
        //  相机跟随
        // ════════════════════════════════════════════════════

        private void LateUpdate()
        {
            if (cam == null || player == null) return;

            Vector3 target = new Vector3(player.Position.x, player.Position.y, -10f);

            // 平滑跟随：边界夹边统一由 MapManager.LateUpdate（DefaultExecutionOrder 1000）执行
            cam.transform.position = Vector3.Lerp(
                cam.transform.position, target, 1f - Mathf.Exp(-12f * Time.deltaTime));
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

            // 统一推进多元素状态（燃烧/余烬、剧毒跳伤、感电到期）
            if (!GameBootstrap.IsRestarting) ElementalCombat.Tick(Time.deltaTime);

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
            // World / Spawning / Relic / Elemental / EnemyAI / Player / Weapon 均已登记到 RunLifecycle.OnRunReset
            RunLifecycle.ResetRun();

            // 尚未迁移至 RunLifecycle.OnRunReset 的 UI / 投射物 / 训练场清理
            TrainingGround.ResetStatic();
            EndOverlay.Hide();
            RelicPanel.ResetStatic();
            TalentPanel.ResetStatic();
            MenuBackdrop.ResetStatic();
            OrbitWeapon.ReleaseAll();
            BoomerangShot.ClearAll();
            C4Charge.ClearAll();
            WaterCupLob.ClearAll();
            Projectile.Active.Clear();
            EnemyProjectile.Active.Clear();
        }

        public void Restart()
        {
            if (IsRestarting) return;

            IsRestarting = true;
            PurgeMechanics();

            StartCoroutine(RestartRoutine());
        }

        private IEnumerator RestartRoutine()
        {
            playerDead = false;

            // 这一帧之内，其他组件的 Update 还会跑（Destroy 要到帧末才生效）。
            // 用这个标记把它们挡住，避免往一个正在拆掉的世界里继续刷怪。
            IsRestarting = true;

            // 本 bootstrap 名下的东西先停用再销毁（玩家/武器/刷怪器/HUD/池…），
            // 防止 Destroy 延迟到帧末前同帧残留弹幕/地刺击杀玩家并把 [EndOverlay] 带入新局。
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                var child = transform.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }

            // 全部旧战斗节点停用后再解除暂停，避免解冻同帧漏伤。
            // 用 GamePause.Clear() 而不是直接写 timeScale=1：
            // 它会同时清掉残留的暂停登记，避免新一局被旧面板的 owner 卡住。
            GamePause.Clear();

            // 静态状态必须手动清：
            //  · 两个 Active 列表存着马上要被销毁的引用
            //  · 事件总线还挂着旧 HUD / 旧面板的委托
            EnemyAI.Active.Clear();
            PickupItem.Active.Clear();
            GameEvents.ClearAll();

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


