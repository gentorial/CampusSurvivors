using System;
using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 刷怪器：在屏幕外环形生成敌人，带同屏上限和难度爬升。
    ///
    /// 【生成半径为什么按相机算，而不是写死】
    ///  写死半径会出现两种情况，都很糟：
    ///    · 太小 → 敌人当着玩家的面凭空冒出来
    ///    · 太大 → 敌人要走很久才出现，玩家以为没刷怪
    ///  按「相机可见范围的对角线 + 边距」算，并且验证生成点确实在视口外。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnemySpawner : MonoBehaviour
    {
        private GameConfig config;
        private EnemyConfig[] enemyTypes;
        private Camera cam;

        public EnemyConfig[] EnemyTypes => enemyTypes;

        private float elapsed;
        private float nextSpawnTime;

        /// <summary>每张地图各自的"已进行时间"（切图后回来接着算，不用重新等）。</summary>
        private readonly System.Collections.Generic.Dictionary<string, float> mapTimers =
            new System.Collections.Generic.Dictionary<string, float>();

        private string lastMapId;

        /// <summary>切图时：把当前地图的进度存起来。</summary>
        private void StashMapTimer()
        {
            string id = MapManager.Instance != null ? MapManager.Instance.CurrentMapId : null;

            if (!string.IsNullOrEmpty(id)) mapTimers[id] = elapsed;
        }

        /// <summary>切图回来时：恢复该地图的进度。</summary>
        private void RestoreMapTimer()
        {
            string id = MapManager.Instance != null ? MapManager.Instance.CurrentMapId : null;

            if (string.IsNullOrEmpty(id)) return;
            if (id == lastMapId) return;

            if (lastMapId != null) mapTimers[lastMapId] = elapsed;

            elapsed = mapTimers.TryGetValue(id, out var saved) ? saved : 0f;
            nextSpawnTime = 0f;
            lastMapId = id;
        }
        private float nextTickTime;

        private int kills;
        private int totalSpawned;

        private Func<EnemyAI> enemyFactory;
        private Func<PickupItem> orbFactory;

        /// <summary>本局已进行时间</summary>
        public float Elapsed => elapsed;

        /// <summary>击杀数</summary>
        public int Kills => kills;

        /// <summary>累计生成数</summary>
        public int TotalSpawned => totalSpawned;

        /// <summary>当前存活数</summary>
        public int AliveCount => EnemyAI.Active.Count;

        /// <summary>通关后停刷（计时继续走）</summary>
        public void Stop()
        {
            stopped = true;
        }

        private bool stopped;

        /// <summary>
        /// 波次间歇暂停：不刷怪，但计时照常走。
        ///
        /// 【和 Stop 的区别】
        ///  Stop 是「这局结束了」，秒表也停；
        ///  Pause 是「这一波打完了，先歇一下」——
        ///  商店期间不该继续往场上堆怪，否则玩家关掉商店就要面对一屏新杂兵。
        /// </summary>
        public void Pause()
        {
            paused = true;
        }

        public void Resume()
        {
            paused = false;
        }

        public bool IsPaused => paused;

        private bool paused;

        // ════════════════════════════════════════════════════
        //  构建
        // ════════════════════════════════════════════════════

        public static EnemySpawner Create(GameConfig config, EnemyConfig[] types, Camera cam, Transform parent)
        {
            var go = new GameObject("[EnemySpawner]");
            go.transform.SetParent(parent, false);

            var spawner = go.AddComponent<EnemySpawner>();
            spawner.Init(config, types, cam);

            Instance = spawner;

            return spawner;
        }

        /// <summary>当前刷怪器（召唤/分裂要用）</summary>
        public static EnemySpawner Instance { get; private set; }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Init(GameConfig cfg, EnemyConfig[] types, Camera camera)
        {
            config = cfg;
            enemyTypes = types;
            cam = camera;

            enemyFactory = () => EnemyAI.CreateEmpty(transform);
            orbFactory = () => PickupItem.CreateEmpty(transform);

            elapsed = 0f;
            nextSpawnTime = 0f;

            // 记录初始化时读到的刷怪半径参数。
            // 如果这里是 0 或异常值，说明配置没正确加载，
            // 后面算出来的生成点自然全挤在一个圈上。
            Debug.Log(
                $"[刷怪] 初始化：相机={(cam != null ? "有" : "无")} " +
                $"spawnSafeRadius={cfg?.spawnSafeRadius:0.0} spawnMargin={cfg?.spawnMargin:0.0} " +
                $"cameraSize={cfg?.cameraSize:0.0}");

            // 预热：避免开局第一波集中 new 出来卡一下
            if (ObjectPoolManager.Instance != null)
            {
                ObjectPoolManager.Instance.Prewarm(enemyFactory, 24);
                ObjectPoolManager.Instance.Prewarm(orbFactory, 32);
            }

            if (enemyTypes == null || enemyTypes.Length == 0)
            {
                Debug.LogWarning(
                    "[刷怪] 没有配置任何 EnemyConfig。\n" +
                    "  菜单 Campus / 生成默认数据资产 可以自动创建。", this);
            }
        }

        // ════════════════════════════════════════════════════
        //  每帧
        // ════════════════════════════════════════════════════

        private void Update()
        {
            if (config == null) return;

            // 正在重开：这一帧整个世界正在被拆掉，不要再往里面刷东西
            if (GameBootstrap.IsRestarting) return;

            var player = PlayerController.Instance;

            if (player == null || !player.IsAlive) return;

            // 通关后停刷，秒表也一起停 —— 胜利画面上的用时不该继续往上爬。
            if (stopped) return;

            float dt = Time.deltaTime;

            RestoreMapTimer();

            elapsed += dt;

            // 每秒广播一次计时，给 HUD 用
            if (Time.time >= nextTickTime)
            {
                nextTickTime = Time.time + 1f;
                GameEvents.RaiseElapsedTimeChanged(elapsed);
            }

            // 波次间歇：计时照走，但不刷怪。
            // 商店期间场上不该继续堆杂兵 —— 玩家关掉商店会直接面对一屏新怪。
            if (paused) return;

            if (Time.time < nextSpawnTime) return;

            // 整体刷怪频率降 20%：间隔 ×1.25
            /// <summary>tier 1（樱花大道）保持原来的节奏。</summary>
        const float SpawnRateScale = 1.25f;

        /// <summary>tier 2/3 更密（挑战图节奏加快）。</summary>
        const float SpawnRateScaleHard = 1.10f;

            string curMap = MapManager.Instance != null ? MapManager.Instance.CurrentMapId : null;

            bool hard = RunProgress.TierOf(curMap) >= 2;

            // 操场：怪物出现频率再 +25%（间隔 ÷1.25）
            const float SportsSpawnScale = 1.25f;

            bool sports = curMap == "sports_field";

            float interval = config.SpawnIntervalAt(elapsed)
                             * (hard ? SpawnRateScaleHard : SpawnRateScale)
                             / TierSpawnScale();

            if (sports) interval /= SportsSpawnScale;

            // 复习 BOSS 在场：刷怪效率中幅度提升（间隔 ×0.75）
            if (ReviewBoss.Alive) interval *= 0.75f;

            // 圣遗物「学长的焚决」：刷怪间隔 ×0.75
            interval *= RelicState.SpawnIntervalScale;

            nextSpawnTime = Time.time + Mathf.Max(0.05f, interval);

            int maxAlive = config.MaxAliveAt(elapsed);

            // 复习 BOSS 靠击杀小怪扣血：即使早期穿 8 棵樱花树提前召唤，也保底至少 35 只同屏名额
            if (ReviewBoss.Alive) maxAlive = Mathf.Max(maxAlive, 35);

            if (AliveCount >= maxAlive) return;

            SpawnOne(player.Position);
        }

        private void SpawnOne(Vector2 aroundPlayer)
        {
            if (enemyTypes == null || enemyTypes.Length == 0) return;

            EnemyConfig type = PickType();

            if (type == null) return;

            Vector2 position = type.waterOnly
                ? ComputeWaterSpawnPosition(aroundPlayer)
                : ComputeSpawnPosition(aroundPlayer);

            // ══ 关键：位置必须在「取出并激活之前」定好 ══
            //
            // 原来的写法是 Get() 之后再 enemy.Spawn(type, position)：
            //   Get() 内部 SetActive(true) → 对象在 poolRoot 下被激活，
            //   此刻它的位置还是上次回收时的 localPosition（≈原点的偏移），
            //   而 EnemyAI.Update 一旦在本帧先于 Spawn 执行，
            //   它就会以那个陈旧位置跑一帧 Move()。
            //   结果是敌人从「池根附近的固定坐标」开始移动 ——
            //   这就是玩家看到的「固定点刷新」。
            //
            // 所以改成把目标位置先塞进待定位字段，
            // 由 OnSpawned() 在激活的第一时间就把位置摆正。
            EnemyAI.PendingSpawnPosition = position;
            EnemyAI.HasPendingPosition = true;

            var enemy = ObjectPoolManager.Instance != null
                ? ObjectPoolManager.Instance.Get(enemyFactory)
                : EnemyAI.CreateEmpty(transform);

            if (enemy == null) return;

            enemy.Spawn(type, position, this);

            DeathSummon.Attach(enemy);
            CanteenMob.Attach(enemy);

            totalSpawned++;

            // ── 生成位置诊断 ──
            // 每 5 次打一条，输出"传进去的玩家位置 / 实际算出的点 / 敌人真正落地的位置"。
            // 三者不一致就说明问题不在公式，而在别的地方（比如位置被覆盖）。
            if (config != null && config.logStatus && totalSpawned % 5 == 1)
            {
                var p = PlayerController.Instance;

                Debug.Log(
                    $"[刷怪] #{totalSpawned} 传入玩家位置={aroundPlayer.x:0.0},{aroundPlayer.y:0.0} " +
                    $"玩家实际={p?.Position.x:0.0},{p?.Position.y:0.0} " +
                    $"算出={position.x:0.0},{position.y:0.0} " +
                    $"落地={enemy.Position.x:0.0},{enemy.Position.y:0.0} " +
                    $"距玩家={(position - aroundPlayer).magnitude:0.0}m");
            }
        }

        /// <summary>
        /// 按权重抽一种敌人。
        ///
        /// 【为什么要按时间解锁档位】
        ///  敌人表里 BOSS 只有 2500 血、90 经验，权重再低，
        ///  开局 30 秒抽到就是直接判死。所以：
        ///    普通 → 0 秒起
        ///    精英 → 60 秒起
        ///    BOSS → 180 秒起
        ///  这样第一分钟是基础怪，中期开始出现精英，三分种才可能遇到 BOSS。
        /// </summary>
        private EnemyConfig PickType()
        {
            float total = 0f;

            for (int i = 0; i < enemyTypes.Length; i++)
            {
                var t = enemyTypes[i];

                if (t == null || !IsUnlocked(t)) continue;

                total += t.SafeWeight;
            }

            // 权重全 0 就退化成等概率，而不是「一只都不刷」
            if (total <= 0.0001f)
            {
                for (int i = 0; i < enemyTypes.Length; i++)
                {
                    if (enemyTypes[i] != null && IsUnlocked(enemyTypes[i])) return enemyTypes[i];
                }

                return enemyTypes[0];
            }

            float roll = UnityEngine.Random.Range(0f, total);
            float acc = 0f;

            EnemyConfig last = null;

            for (int i = 0; i < enemyTypes.Length; i++)
            {
                var t = enemyTypes[i];

                if (t == null || !IsUnlocked(t)) continue;

                last = t;

                acc += t.SafeWeight;

                if (roll <= acc) return t;
            }

            return last != null ? last : enemyTypes[0];
        }

        /// <summary>
        /// 普通刷怪池只出普通怪。
        ///
        /// 精英和 BOSS 改成由 RunDirector 定点召唤 —— 
        /// 让它们随机刷的话，「第 2 分钟来一波精英」这种节奏根本没法保证，
        /// 可能一口气来三只把玩家按死，也可能十分钟不来一只。
        /// 节奏要能设计，就不能交给随机数。
        /// </summary>
        private bool IsUnlocked(EnemyConfig type)
        {
            if (type == null || type.rank != EnemyRank.Normal) return false;

            // 只刷当前地图的杂兵：编号形如 Enemy_<地区>_<档位>_<序号>
            string region = CurrentRegion();

            return type.enemyId != null &&
                   type.enemyId.StartsWith("Enemy_" + region + "_");
        }

        /// <summary>地图 id → 敌人编号里的地区字母</summary>
        private static string CurrentRegion()
        {
            var map = MapManager.Instance != null ? MapManager.Instance.CurrentMap : null;

            string id = map != null ? map.id : "sakura_avenue";

            switch (id)
            {
                case "water_hall": return "B";
                case "guo_moruo_plaza": return "C";
                case "canteen": return "D";
                case "sports_field": return "E";
                case "ktx_lab": return "F";
                default: return "A";
            }
        }

        /// <summary>
        /// 算一个生成点：以玩家为圆心、屏幕对角线之外的一圈里取点。
        ///
        /// ════════════════════════════════════════════════════════════
        /// 【排错记录：为什么敌人总是从"固定的地方"冒出来】
        ///
        ///  第一版用 cam.WorldToViewportPoint 判断屏幕外，失败 ——
        ///  Update 里相机还没跟上玩家（LateUpdate 才跟随），
        ///  算出来的圈是以地图原点为圆心的。
        ///
        ///  第二版改成纯数学，仍然出问题。真正的原因有两层：
        ///
        ///  ① 视野半径用 orthographicSize × aspect 算。
        ///     Game 视图如果不点 Play 最大化，画面是很窄的竖条，
        ///     aspect 可能只有 0.5 —— 半径算出来 6.7 米，
        ///     而实际横向能看见的范围只有几米。
        ///     生成点就落进了可见区域，玩家看着就是凭空出现。
        ///
        ///  ② 更关键：只要生成点偶尔落进屏幕内，
        ///     加上初始几秒玩家和相机都不动，
        ///     视觉上就会变成"围着某一点往外冒"，体感就是固定刷新点。
        ///
        ///  所以这版：
        ///    · 半径取「对角线半径」和「spawnSafeRadius 硬下限」的较大者，
        ///      配置里默认 12 米 —— 视野 6 米时 12 米必然在屏幕外，
        ///      哪怕 aspect 算错了也不怕；
        ///    · 角度用黄金角递推而不是纯随机。
        ///      纯随机会扎堆，递推出的连续点均匀铺满四周，
        ///      体感才是"从四面八方涌来"。
        /// ════════════════════════════════════════════════════════════
        /// </summary>
        private Vector2 ComputeWaterSpawnPosition(Vector2 aroundPlayer)
        {
            var map = MapManager.Instance != null ? MapManager.Instance.CurrentMap : null;

            if (map != null && map.water != null && map.water.Length > 0)
            {
                for (int attempt = 0; attempt < 16; attempt++)
                {
                    var w = map.water[UnityEngine.Random.Range(0, map.water.Length)];
                    if (w == null || w.w <= 0.2f || w.h <= 0.2f) continue;

                    Vector2 candidate = new Vector2(
                        UnityEngine.Random.Range(w.x + 0.3f, w.x + w.w - 0.3f),
                        UnityEngine.Random.Range(w.y + 0.3f, w.y + w.h - 0.3f));

                    if ((candidate - aroundPlayer).sqrMagnitude >= 9f || attempt >= 12) return candidate;
                }
            }

            return ComputeSpawnPosition(aroundPlayer);
        }

        public Vector2 ComputeSpawnPosition(Vector2 aroundPlayer)
        {
            // 以玩家实时位置为准，而不是完全信任调用方传进来的参数。
            var player = PlayerController.Instance;

            Vector2 center = player != null && player.IsAlive ? player.Position : aroundPlayer;

            float margin = Mathf.Max(0.2f, config != null ? config.spawnMargin : 1.5f);
            float safeRadius = config != null ? Mathf.Max(1f, config.spawnSafeRadius) : 12f;

            // 取相机实时半宽 / 半高，沿射线精确算出「刚好出矩形视口外 + margin」的距离：
            // 这样在樱花大道这类南北长、东西窄的地图上，东西方向超出图界时，
            // 南北方向只需 halfH + margin（约 8~10m）就能在视野外且稳稳落在图内，不再硬刷到墙外/图外。
            if (cam == null) cam = Camera.main;
            float halfH = cam != null && cam.orthographic
                ? cam.orthographicSize
                : (config != null ? config.cameraSize : 6f);
            float aspect = cam != null && cam.orthographic ? Mathf.Max(0.5f, cam.aspect) : (16f / 9f);
            float halfW = halfH * aspect;

            float offW = halfW + margin;
            float offH = halfH + margin;
            float maxRing = Mathf.Max(VisibleRadius() + margin, safeRadius);
            float minOffDist = Mathf.Max(offH, 7.5f);

            const float spawnCheckRadius = 0.45f;

            // 第 1 轮：优先在矩形视口外一圈用黄金角递推找可行走点（16 次，覆盖全方向）
            for (int tries = 0; tries < 16; tries++)
            {
                spawnAngle += GoldenAngle;
                if (spawnAngle > Mathf.PI * 2f) spawnAngle -= Mathf.PI * 2f;

                float angle = spawnAngle + UnityEngine.Random.Range(-0.18f, 0.18f);
                float cos = Mathf.Cos(angle);
                float sin = Mathf.Sin(angle);

                float distToX = Mathf.Abs(cos) > 0.001f ? offW / Mathf.Abs(cos) : 999f;
                float distToY = Mathf.Abs(sin) > 0.001f ? offH / Mathf.Abs(sin) : 999f;
                float rectDist = Mathf.Clamp(Mathf.Min(distToX, distToY), minOffDist, maxRing);

                float r = rectDist * UnityEngine.Random.Range(1f, 1.15f);
                Vector2 candidate = center + new Vector2(cos, sin) * r;

                if (MapManager.IsWalkable(candidate, spawnCheckRadius)) return candidate;
            }

            // 第 2 轮：如果视口外圆环全被窄图/建筑挡住，在地图内部多半径搜索离玩家较远的可行走点
            var map = MapManager.Instance != null ? MapManager.Instance.CurrentMap : null;
            if (map != null)
            {
                float halfMapW = Mathf.Max(2f, map.WidthMeters * 0.5f - 1f);
                float halfMapH = Mathf.Max(2f, map.HeightMeters * 0.5f - 1f);
                float minDistSqr = 6.5f * 6.5f;

                for (int tries = 0; tries < 24; tries++)
                {
                    Vector2 candidate = new Vector2(
                        UnityEngine.Random.Range(-halfMapW, halfMapW),
                        UnityEngine.Random.Range(-halfMapH, halfMapH));

                    if ((candidate - center).sqrMagnitude < minDistSqr && tries < 18) continue;

                    if (MapManager.IsWalkable(candidate, spawnCheckRadius)) return candidate;
                }
            }

            // 第 3 轮兜底：调用地图统一安全落点搜索，保证 100% 落在可行走区，绝不卡死在墙外
            Vector2 fallbackTarget = center + new Vector2(Mathf.Cos(spawnAngle), Mathf.Sin(spawnAngle)) * minOffDist;
            return MapManager.FindNearestWalkable(fallbackTarget, spawnCheckRadius, center, spawnAngle);
        }

        /// <summary>连续生成用的角度递推值</summary>
        private float spawnAngle;

        private const float GoldenAngle = 2.39996323f;

        /// <summary>供刷怪器与敌人剔除共用的实时相机对角线视野半径（含 CameraZoomByLevel 与屏幕比例）。</summary>
        public static float CurrentVisibleRadius(Camera camera, GameConfig cfg)
        {
            if (camera == null) camera = Camera.main;

            if (camera == null || !camera.orthographic)
            {
                return cfg != null ? cfg.cameraSize * 2.2f : 12f;
            }

            float halfHeight = camera.orthographicSize;
            float halfWidth = halfHeight * Mathf.Max(0.1f, camera.aspect);

            return Mathf.Sqrt(halfWidth * halfWidth + halfHeight * halfHeight) + 1f;
        }

        /// <summary>相机可见区域的对角线半径 + 1 米余量</summary>
        private float VisibleRadius()
        {
            if (cam == null) cam = Camera.main;
            return CurrentVisibleRadius(cam, config);
        }

        // ════════════════════════════════════════════════════
        //  敌人死亡回调
        // ════════════════════════════════════════════════════

        /// <summary>
        /// 敌人死亡时由 EnemyAI 调用：计数、掉经验球、给经验、回收。
        /// </summary>
        /// <param name="wasFrozen">死亡时是否处于冻结状态（碎冰流 2-2 的经验经验加成）</param>
        public void HandleEnemyKilled(EnemyAI enemy, bool wasFrozen)
        {
            if (enemy == null) return;

            kills++;

            var type = enemy.Config;

            float xp = type != null ? type.xpReward : 0f;
            float bonusXp = type != null ? type.bonusXp : 0f;

            var player = PlayerController.Instance;
            var talents = player != null ? player.Talents : null;

            // 分支 2-2：冻结目标死亡额外获得经验（含固定加成）
            if (wasFrozen && talents != null && talents.RewardOnFrozenKill > 0f)
            {
                xp *= 1f + talents.RewardOnFrozenKill;
                bonusXp *= 1f + talents.RewardOnFrozenKill;

                // 满级：冻结目标固定额外 2 点经验 1 点经验
                if (talents.FlatRewardOnFrozenKill)
                {
                    xp += 2f;
                    bonusXp += 1f;
                }
            }

            // 配件「击杀额外经验」：按比例放大经验，并合入 bonusXp 与玩家 Trinket 固定加成
            float totalXp = xp + bonusXp + (player != null ? player.BonusXpPerKill : 0f);
            var weaponCtl = WeaponController.Instance;

            if (weaponCtl != null && weaponCtl.TotalXpOnKillPct > 0f)
            {
                totalXp *= 1f + weaponCtl.TotalXpOnKillPct;
            }

            // 掉经验球
            if (totalXp > 0f)
            {
                var orb = ObjectPoolManager.Instance != null
                    ? ObjectPoolManager.Instance.Get(orbFactory)
                    : null;

                if (orb != null) orb.Drop(enemy.Position, totalXp);
            }

            // 复习 BOSS：每击杀一只怪掉 1% 血
            ReviewBoss.RegisterKill();

            // 圣遗物「学长的焚决」：每击杀回 1 血
            if (RelicState.HealPerKill > 0f)
            {
                var hp = PlayerController.Instance;

                if (hp != null) hp.Heal(RelicState.HealPerKill);
            }

            // 回收：之前清理经验逻辑时误删了这一句，
            // 结果死亡敌人不回池 —— 贴图一直留在场上，武器也不再锁它（alive=false）。
            enemy.Recycle();

            GameEvents.RaiseKillCountChanged(kills, EnemyAI.Active.Count);

            // BOSS 死了就是通关。
            // 放在回收之后调用：清场要遍历 Active，先让 BOSS 自己离开列表，
            // 免得清场时又去回收一个已经回池的对象（重复 Release 已经被池挡住了，
            // 但少一次无意义的调用总归更干净）。
            if (type != null && type.rank == EnemyRank.Boss && RunDirector.Instance != null)
            {
                RunDirector.Instance.NotifyBossKilled();
            }
        }

        /// <summary>
        /// 清空场上所有敌人：全部还回对象池，不销毁。
        /// 换地图时由 MapManager 调用 —— 把上一张图的怪带过去会显得很假，
        /// 而且它们的坐标是旧地图的，可能直接卡在新地图的墙里。
        ///
        /// 【为什么先复制一份】
        ///  Recycle → OnDespawned 会从 EnemyAI.Active 里移除自己，
        ///  直接 for 遍历 Active 会边遍历边删，后半段敌人被跳过。
        /// </summary>
        public void ClearAll()
        {
            RunDirector.SuppressBossDefeatCheck = true;

            try
            {
                var snapshot = new List<EnemyAI>(EnemyAI.Active);

                for (int i = 0; i < snapshot.Count; i++)
                {
                    var enemy = snapshot[i];

                    if (enemy == null) continue;

                    enemy.Recycle();
                }

                // 场上人数归零，HUD 的「场上 N」不用等下一次击杀才刷新
                GameEvents.RaiseKillCountChanged(kills, EnemyAI.Active.Count);
            }
            finally
            {
                RunDirector.SuppressBossDefeatCheck = false;
            }
        }

        /// <summary>
        /// 按编号生成指定敌人（召唤/分裂用）。
        /// 找不到编号时安静返回 —— 缺一个召唤物不该让整个死亡流程炸掉。
        /// </summary>
        /// <summary>难度越高刷得越密：tier1 = 1.0，tier2 = 1.15，tier3 = 1.3（间隔除以它）。</summary>
        private static float TierSpawnScale()
        {
            var mgr = MapManager.Instance;
            string id = mgr != null ? mgr.CurrentMapId : null;

            switch (RunProgress.TierOf(id))
            {
                case 4: return 1.40f;
                case 3: return 1.30f;
                case 2: return 1.15f;
                default: return 1.0f;
            }
        }

        /// <summary>BOSS 出场统一播报：不管是计时刷新还是机制提前召唤，都走这里。</summary>
        private static void AnnounceBoss(EnemyConfig type)
        {
            string line = null;

            switch (type.enemyId)
            {
                case "Enemy_A_BOSS_001": line = "时光匆匆，转眼到了期中时节"; break;
                case "Enemy_B_BOSS_001": line = "鸽王来袭！"; break;
                case "Enemy_C_BOSS_001": line = "小心复活的雕像！"; break;
                case "Enemy_D_BOSS_001": line = "你惊扰了食堂阿姨！"; break;
                case "Enemy_E_BOSS_001": line = "校园跑时，谨防飞来横球！"; break;
                case "Enemy_F_BOSS_001": line = "反场箍缩启动——准备迎接六百万度等离子体！"; break;
            }

            if (line == null) return;

            Sfx.Play(Sfx.BossSpawn, 0.75f, 0.02f);

            MapManager.Instance?.ShowToast(line, 4f, 46f);
        }

        /// <summary>个别 BOSS 需要固定出生点。</summary>
        private static Vector2 ForceBossCenter(string enemyId, Vector2 fallback)
        {
            if (enemyId == "Enemy_A_BOSS_001" || enemyId == "Enemy_F_BOSS_001") return Vector2.zero;   // 地图中心

            return fallback;
        }

        /// <summary>
        /// 食堂小怪只能出现在食堂地图。
        /// 套娃召唤 / 残留的死亡回调可能在切图之后触发，
        /// 一旦放开就会把食堂的敌人带进樱花大道或操场。
        /// </summary>
        private static bool BannedByMap(string enemyId)
        {
            if (string.IsNullOrEmpty(enemyId)) return false;

            var mgr = MapManager.Instance;
            if (mgr == null) return false;

            if (enemyId.StartsWith("Enemy_D_")) return mgr.CurrentMapId != "canteen";
            if (enemyId.StartsWith("Enemy_F_")) return mgr.CurrentMapId != "ktx_lab";

            return false;
        }

        /// <summary>切图期间禁止刷怪（避免旧图的刷怪循环在加载过程中插一脚）。</summary>
        public static bool WarpBlocked;

        public bool SpawnById(string enemyId, Vector2 position)
        {
            if (WarpBlocked) return false;

            if (string.IsNullOrEmpty(enemyId) || enemyTypes == null) return false;

            if (BannedByMap(enemyId)) return false;

            for (int i = 0; i < enemyTypes.Length; i++)
            {
                var type = enemyTypes[i];

                if (type == null || type.enemyId != enemyId) continue;

                // A 图（第一章）BOSS 固定在地图正中心，
                // 不管是谁召唤的（计时 / 8 棵樱花树 / 调试），位置都统一在这里兜底。
                position = ForceBossCenter(type.enemyId, position);

                // 和 SpawnOne 一样：位置必须在 Get() 激活之前准备好
                EnemyAI.PendingSpawnPosition = position;
                EnemyAI.HasPendingPosition = true;

                var enemy = ObjectPoolManager.Instance != null
                    ? ObjectPoolManager.Instance.Get(enemyFactory)
                    : EnemyAI.CreateEmpty(transform);

                if (enemy == null) return false;

                enemy.Spawn(type, position, this);

                DeathSummon.Attach(enemy);
                CanteenMob.Attach(enemy);

                AnnounceBoss(type);

                if (type.enemyId == "Enemy_E_BOSS_001") SoccerBoss.Attach(enemy);
                if (type.enemyId == "Enemy_A_BOSS_001") ReviewBoss.Attach(enemy);
                if (type.enemyId == "Enemy_D_BOSS_001") CanteenBoss.Attach(enemy);
                if (type.enemyId == "Enemy_B_BOSS_001") PigeonBoss.Attach(enemy);
                if (type.enemyId == "Enemy_C_BOSS_001") StatueBoss.Attach(enemy);
                if (type.enemyId == "Enemy_F_BOSS_001") KtxBoss.Attach(enemy);

                totalSpawned++;

                return true;
            }

            return false;
        }
    }
}
