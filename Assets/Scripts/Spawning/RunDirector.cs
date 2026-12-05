using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 一局的节奏导演：暖场 → 两波精英 → BOSS → 通关。
    ///
    /// ════════════════════════════════════════════════════════════
    /// 【为什么要专门有这个类】
    ///  之前是「按时间给精英/BOSS 解锁，然后混进随机池」。
    ///  结果是同一句代码，每局的体验完全不同：
    ///     · 运气差：2 分 10 秒连出两只 350 血的查课老师 → 当场打不过
    ///     · 运气好：6 分钟一只精英没见着，纯刷小怪刷到烦
    ///  随机刷怪适合「密度」，不适合「节点」。节点必须可预期，
    ///  玩家才能规划（攒经验、留升级、看到 BOSS 前把血补满）。
    ///
    /// 【节奏表】
    ///   0:00 – 2:00  暖场，只有普通怪，密度随计时爬升
    ///   2:00         精英 1：查课老师 ×1（350 血，蓄力冲刺）
    ///   4:00         精英 2：拖堂讲师 + 教务主任（死亡分裂 / 追踪地刺）
    ///   6:00         BOSS：期末考卷（2500 血，6 连散射 + 地刺）
    ///   BOSS 死亡     通关：停刷 + 清场 + 横幅
    ///
    ///  清场的理由：BOSS 一死就该有"结束"的感觉。
    ///  留一地杂兵继续啃玩家，赢了还会掉血，观感非常糟。
    ///
    /// 【为什么用 elapsed 而不是 Time.time】
    ///  Time.time 会把升级暂停的时间也算进去（timeScale=0 时它不动，
    ///  但用 Time.unscaledTime 就会算进去）。spawner.Elapsed 只累加
    ///  Time.deltaTime，和刷怪密度用的是同一个时钟，
    ///  两个时钟不一致会导致"提示还有 10 秒，实际却提前/延后出现"。
    /// ════════════════════════════════════════════════════════════
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RunDirector : MonoBehaviour
    {
        public static RunDirector Instance { get; private set; }

        /// <summary>
        /// 第一波精英的最早时间（暖场 2 分钟）。
        /// 之后的波次**不再看时钟**，只看「上一波是否清空」。
        /// </summary>
        private const float BigWaveTime = 120f;   // 2 分钟：大波次

        /// <summary>2 分钟前也有小概率出精英（越接近 2 分钟概率越高）。</summary>
        private const float EarlyEliteChance = 0.06f;

        /// <summary>4 分钟：BOSS 降临。</summary>
        private const float BossTime = 240f;

        /// <summary>大波次一次刷多少只。</summary>
        private const int BigWaveCount = 28;

        /// <summary>
        /// 一波清空后，隔多久开始下一波（秒）。
        ///
        /// 【为什么要有间隔而不是立刻刷】
        ///  清空时会弹商店（timeScale=0），玩家关掉商店的瞬间如果立刻刷下一波，
        ///  会出现「刚看完界面就贴脸」的体验。
        ///  留 2 秒让玩家重新看清场上情况。
        /// </summary>
        private const float WaveGapSeconds = 2f;

        private const string FallbackBossId = "Enemy_A_BOSS_001";

        private EnemySpawner spawner;

        private bool wave1Done;
        private bool wave2Done;
        private bool bossSpawned;
        private bool bossAliveSeen;

        private bool bigWaveSpawned;
        private bool bigWaveCleared;

        /// <summary>2~5 分钟之间的持续精英刷新计时。</summary>
        private float eliteTimer;

        /// <summary>本图 BOSS 是否已被击败（避免重复结算）。</summary>
        private bool mapBossDefeated;

        /// <summary>本图开始计时的时间点（换图会重新记）。</summary>
        private float startTime;

        private struct MapProgressState
        {
            public float Elapsed;
            public bool Wave1Done;
            public bool BigWaveSpawned;
            public bool BigWaveCleared;
            public bool BossSpawned;
            public bool MapBossDefeated;
            public int Phase;
        }

        /// <summary>每张地图各自的本局进度与计时：切图回来恢复，防止清空计时或无限刷 BOSS。</summary>
        private readonly System.Collections.Generic.Dictionary<string, MapProgressState> mapStates =
            new System.Collections.Generic.Dictionary<string, MapProgressState>();

        private string clockMapId;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetStatic()
        {
            BossSummonedByMechanic = false;
            SuppressBossDefeatCheck = false;
        }

        /// <summary>训练场/换图/重开清怪时置 true，避免 ClearAll 被误判为击杀 BOSS。</summary>
        public static bool SuppressBossDefeatCheck;

        /// <summary>当前阶段：0=准备大波，1=准备 BOSS，2=BOSS 中，3=已通关。</summary>
        public int Phase { get; private set; }

        /// <summary>距离下一个节点还有多少秒（HUD 用）。</summary>
        public float TimeToNextNode
        {
            get
            {
                float elapsed = Elapsed;

                if (Phase == 0) return Mathf.Max(0f, BigWaveTime - elapsed);
                if (Phase == 1) return Mathf.Max(0f, BossTime - elapsed);

                return 0f;
            }
        }

        /// <summary>本图已进行的秒数。</summary>
        public float Elapsed => Mathf.Max(0f, Time.time - startTime);

        /// <summary>切图时调用：缓存旧图进度并恢复新图进度与计时。</summary>
        public void SyncMapRunTimer()
        {
            var mgr = MapManager.Instance;
            string id = mgr != null ? mgr.CurrentMapId : null;

            if (string.IsNullOrEmpty(id)) return;
            if (id == clockMapId) return;

            if (!string.IsNullOrEmpty(clockMapId))
            {
                mapStates[clockMapId] = new MapProgressState
                {
                    Elapsed = Elapsed,
                    Wave1Done = wave1Done,
                    BigWaveSpawned = bigWaveSpawned,
                    BigWaveCleared = bigWaveCleared,
                    BossSpawned = bossSpawned,
                    MapBossDefeated = mapBossDefeated || RunProgress.IsDefeated(clockMapId),
                    Phase = Phase,
                };
            }

            if (mapStates.TryGetValue(id, out var saved))
            {
                startTime = Time.time - saved.Elapsed;
                wave1Done = saved.Wave1Done;
                bigWaveSpawned = saved.BigWaveSpawned;
                bigWaveCleared = saved.BigWaveCleared;
                mapBossDefeated = saved.MapBossDefeated || RunProgress.IsDefeated(id);
                bossSpawned = saved.BossSpawned || mapBossDefeated;
                Phase = mapBossDefeated ? 3 : saved.Phase;
            }
            else
            {
                startTime = Time.time;
                wave1Done = false;
                bigWaveSpawned = false;
                bigWaveCleared = false;
                mapBossDefeated = RunProgress.IsDefeated(id);
                bossSpawned = mapBossDefeated;
                Phase = mapBossDefeated ? 3 : 0;
            }

            eliteTimer = 6f;
            bossAliveSeen = false;
            BossSummonedByMechanic = false;
            clockMapId = id;
        }
        private bool cleared;

        private string lastStatus = "";

        /// <summary>有一波精英还没清空（清空后开商店）</summary>
        private bool wavePending;

        /// <summary>判定清空的时间点（0 = 还没开始计时）</summary>
        private float waveClearedAt;

        /// <summary>下一波最早开始的时间（清空后 = 当前 + 间隔）</summary>
        private float nextWaveAt;

        /// <summary>正在等商店关闭（这期间刷怪是暂停的）</summary>
        private bool awaitingShopClose;

        /// <summary>停刷的时间点（用 unscaledTime：timeScale 被商店设成 0）</summary>
        private float shopOpenedAtUnscaled;

        /// <summary>是否已通关</summary>
        public bool Cleared => cleared;

        /// <summary>BOSS 是否已经出场</summary>
        public bool BossSpawned => bossSpawned;

        /// <summary>到下一阶段还有多久（BOSS 已出场返回 0）</summary>
        public float TimeToBoss
        {
            get
            {
                if (spawner == null || bossSpawned) return 0f;

                // 波次现在是串行的，没有固定时间点，
                // 只能报告「距离下一波开始」的剩余时间。
                return Mathf.Max(0f, nextWaveAt - spawner.Elapsed);
            }
        }

        public static RunDirector Create(EnemySpawner spawner, Transform parent)
        {
            var go = new GameObject("[RunDirector]");
            go.transform.SetParent(parent, false);

            var director = go.AddComponent<RunDirector>();
            director.spawner = spawner;

            Instance = director;

            return director;
        }

        private void OnDestroy()
        {

            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            // 商店关闭 → 恢复刷怪
        }

        // ════════════════════════════════════════════════════
        //  每帧检查节点
        // ════════════════════════════════════════════════════

        private void Update()
        {
            SyncMapRunTimer();

            if (cleared) return;

            if (GameBootstrap.IsRestarting) return;

            if (TrainingGround.IsActive) return;

            var player = PlayerController.Instance;

            if (player == null || !player.IsAlive) return;

            var mgr = MapManager.Instance;
            string mapId = mgr != null ? mgr.CurrentMapId : null;

            float elapsed = Elapsed;

            // ── 2 分钟：大波次 ──
            if (!wave1Done && elapsed >= BigWaveTime)
            {
                wave1Done = true;
                bigWaveSpawned = true;
                Phase = 1;

                int count = BigWaveCountFor(mapId);

                SpawnBigWave(player.Position, count);

                if (mgr != null) mgr.ShowToast($"大波次来袭：{count} 只", 2.5f);
            }

            // 大波次清空：回 50% 血
            if (bigWaveSpawned && !bigWaveCleared)
            {
                if (!HasAliveElite() && !HasAliveBoss())
                {
                    bigWaveCleared = true;

                    var p2 = PlayerController.Instance;

                    if (p2 != null) p2.Heal(p2.MaxHealth * 0.5f);

                    MapManager.Instance?.ShowToast("大波清空，恢复 50% 生命", 2f);
                }
            }

            // ── 2~5 分钟：持续补精英 ──
            if (elapsed >= BigWaveTime && elapsed < BossTime)
            {
                eliteTimer -= Time.deltaTime;

                if (eliteTimer <= 0f)
                {
                    eliteTimer = 14f;

                    SpawnAtRing(EliteId(0), player.Position);
                }
            }

            // ── 5 分钟：BOSS（也可能被地图机制提前刷出）──
            if (!bossSpawned && elapsed >= BossTime)
            {
                bossSpawned = true;
                Phase = 2;

                // 郭沫若广场：4 分钟的 BOSS 就是地图上那座雕像本身，直接激活它
                if (mapId == "guo_moruo_plaza" && StatueMechanic.ForceSummon())
                {
                    MapManager.BossFightActive = true;
                    MapManager.Instance?.RefreshPortalLocks();

                    return;
                }

                SpawnBoss(mapId, player.Position);

                MapManager.BossFightActive = true;
                MapManager.Instance?.RefreshPortalLocks();

                Sfx.Play(Sfx.BossSpawn, 0.9f, 0.03f);

                // 台词统一由 EnemySpawner.AnnounceBoss 播报（计时 / 机制召唤同一套）

            }

            // BOSS 提前被机制刷出来也要盯住并锁定传送门
            if (!bossSpawned && HasAliveBoss())
            {
                bossSpawned = true;
                bossAliveSeen = true;
                Phase = 2;
                MapManager.BossFightActive = true;
                MapManager.Instance?.RefreshPortalLocks();
            }

            if (bossSpawned && !bossAliveSeen && HasAliveBoss()) bossAliveSeen = true;

            if (bossAliveSeen && !HasAliveBoss())
            {
                if (SuppressBossDefeatCheck)
                {
                    bossAliveSeen = false;
                    bossSpawned = mapBossDefeated;
                    MapManager.BossFightActive = false;
                    MapManager.Instance?.RefreshPortalLocks();
                }
                else
                {
                    OnBossDefeated();
                }
            }
        }


        // ════════════════════════════════════════════════════
        //  地图 → 区域 / 敌人 id
        // ════════════════════════════════════════════════════

        /// <summary>地图 id → 敌人 id 前缀（A/B/C/D/E/F）。</summary>
        private static string RegionOf(string mapId)
        {
            switch (mapId)
            {
                case "sakura_avenue": return "A";
                case "water_hall": return "B";
                case "guo_moruo_plaza": return "C";
                case "canteen": return "D";
                case "sports_field": return "E";
                case "ktx_lab": return "F";
                default: return "A";
            }
        }

        private static string CurrentRegion()
        {
            var mgr = MapManager.Instance;

            return RegionOf(mgr != null ? mgr.CurrentMapId : null);
        }

        /// <summary>取本图的精英敌人 id（index = 0 是第一个可用的，复用已加载配置不泄漏 SO）。</summary>
        private static string EliteId(int index)
        {
            string prefix = "Enemy_" + CurrentRegion() + "_";

            var sp = EnemySpawner.Instance;
            var all = sp != null ? sp.EnemyTypes : null;
            bool createdTemp = false;
            if (all == null || all.Length == 0)
            {
                all = DefaultContent.CreateEnemies();
                createdTemp = true;
            }

            string found = null;
            int seen = 0;

            for (int i = 0; i < all.Length; i++)
            {
                var e = all[i];

                if (e == null || e.rank != EnemyRank.Elite) continue;
                if (e.enemyId == null || !e.enemyId.StartsWith(prefix)) continue;

                if (seen == index) { found = e.enemyId; break; }

                seen++;
            }

            if (found == null)
            {
                // 没有精英就退回普通怪
                for (int i = 0; i < all.Length; i++)
                {
                    var e = all[i];

                    if (e == null || e.rank != EnemyRank.Normal) continue;
                    if (e.enemyId == null || !e.enemyId.StartsWith(prefix)) continue;

                    found = e.enemyId;
                    break;
                }
            }

            if (createdTemp)
            {
                for (int i = 0; i < all.Length; i++) if (all[i] != null) Destroy(all[i]);
            }

            return found ?? FallbackBossId;
        }

        /// <summary>这只 BOSS 是不是"提前刷出"的（在计时点之前被打死）。</summary>
        /// <summary>这只 BOSS 是不是地图机制（跑圈/餐桌/樱花树/雕像）主动召唤的。</summary>
        public static bool BossSummonedByMechanic { get; set; }

        private bool IsEarlyBossKill()
        {
            // 机制召唤的一律给圣遗物（哪怕已经过了 4 分钟计时点）
            if (BossSummonedByMechanic) return true;

            return Elapsed < BossTime - 1f;
        }

        private static string BossForMap(string mapId)
        {
            switch (mapId)
            {
                case "sakura_avenue": return "Enemy_A_BOSS_001";
                case "water_hall": return "Enemy_B_BOSS_001";
                case "guo_moruo_plaza": return "Enemy_C_BOSS_001";
                case "canteen": return "Enemy_D_BOSS_001";
                case "sports_field": return "Enemy_E_BOSS_001";
                case "ktx_lab": return "Enemy_F_BOSS_001";
                default: return BossId();
            }
        }

        /// <summary>区域通用 BOSS。</summary>
        private static string BossId()
        {
            var all = DefaultContent.CreateEnemies();

            for (int i = 0; i < all.Length; i++)
            {
                var e = all[i];

                if (e == null || e.rank != EnemyRank.Boss) continue;
                if (e.enemyId != null && e.enemyId.StartsWith("Enemy_" + CurrentRegion() + "_BOSS")) return e.enemyId;
            }

            return FallbackBossId;
        }

        /// <summary>BOSS 出生：A 图（复习）固定在地图上方正中，其它图绕玩家一圈。</summary>
        /// <summary>调试：立刻按当前地图刷 BOSS（录素材用）。</summary>
        public void DebugSpawnBossNow()
        {
            var pc = PlayerController.Instance;

            string mapId = MapManager.Instance != null ? MapManager.Instance.CurrentMapId : null;

            if (string.IsNullOrEmpty(mapId)) return;

            bossSpawned = true;
            Phase = 2;

            if (mapId == "guo_moruo_plaza" && StatueMechanic.ForceSummon())
            {
                MapManager.BossFightActive = true;
                MapManager.Instance?.RefreshPortalLocks();
                return;
            }

            SpawnBoss(mapId, pc != null ? pc.Position : Vector2.zero);

            MapManager.BossFightActive = true;
            MapManager.Instance?.RefreshPortalLocks();

            Debug.Log("[调试] 已强制刷出 BOSS：" + mapId);
        }


        private void SpawnBoss(string mapId, Vector2 aroundPlayer)
        {
            string bossId = BossForMap(mapId);

            var mgr = MapManager.Instance;

            if ((mapId == "sakura_avenue" || mapId == "ktx_lab") && mgr != null && mgr.CurrentMap != null)
            {
                // 地图以原点为中心：正中间
                Vector2 at = new Vector2(0f, 0f);

                spawner.SpawnById(bossId, at);
                return;
            }

            SpawnAtRing(bossId, aroundPlayer);
        }

        public static bool HasAnyAliveBoss() => HasAliveBoss();

        /// <summary>在玩家周围可行走位置撒一只敌人（失败时兜底到最近可行走点，绝不卡墙）。</summary>
        private void SpawnAtRing(string enemyId, Vector2 aroundPlayer)
        {
            if (spawner == null || string.IsNullOrEmpty(enemyId)) return;

            Vector2 at = aroundPlayer;
            bool found = false;
            float lastAngle = 0f;

            for (int tries = 0; tries < 16; tries++)
            {
                float angle = Random.Range(0f, Mathf.PI * 2f);
                lastAngle = angle;
                float dist = Random.Range(7f, 10f);
                Vector2 candidate = aroundPlayer + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * dist;
                if (MapManager.IsWalkable(candidate, 0.5f))
                {
                    at = candidate;
                    found = true;
                    break;
                }
                at = candidate;
            }

            if (!found)
            {
                at = MapManager.FindNearestWalkable(at, 0.5f, aroundPlayer, lastAngle);
            }

            spawner.SpawnById(enemyId, at);
        }

        /// <summary>大波按地图难度递增：A=20、B/C=28、D/E=36。</summary>
        private static int BigWaveCountFor(string mapId)
        {
            switch (RunProgress.TierOf(mapId))
            {
                case 1: return 20;
                case 2: return 28;
                default: return 36;
            }
        }

        /// <summary>一次撒一圈小怪。</summary>
        private void SpawnBigWave(Vector2 aroundPlayer, int count)
        {
            string id = EliteId(0);

            for (int i = 0; i < count; i++)
            {
                SpawnAtRing(id, aroundPlayer);
            }
        }

        /// <summary>场上是否还有精英。</summary>
        private static bool HasAliveElite()
        {
            var list = EnemyAI.Active;

            for (int i = 0; i < list.Count; i++)
            {
                var e = list[i];

                if (e != null && e.IsAlive && e.Rank == EnemyRank.Elite) return true;
            }

            return false;
        }

        private static bool HasAliveBoss()
        {
            var list = EnemyAI.Active;

            for (int i = 0; i < list.Count; i++)
            {
                var e = list[i];

                if (e == null || !e.IsAlive) continue;

                if (e.Rank == EnemyRank.Boss) return true;
            }

            return false;
        }

        /// <summary>BOSS 倒下：解锁下一难度 + 掉 3 组稀有三选一。</summary>
        private void OnBossDefeated()
        {
            if (mapBossDefeated) return;

            mapBossDefeated = true;

            string mapId = MapManager.Instance != null ? MapManager.Instance.CurrentMapId : null;

            RunProgress.MarkDefeated(mapId);

            MapManager.Instance?.RefreshPortalLocks();

            int tier = RunProgress.TierOf(mapId);

            // 最终 BOSS（tier>=4，即 KTX · 科大一环）打死后直接结算通关，不再弹三选一
            bool finalBoss = tier >= 4;

            if (!finalBoss)
            {
                bool early = IsEarlyBossKill();
                BossSummonedByMechanic = false;

                // 提前召唤的 BOSS：两组三选一 + 一组圣遗物
                // 正常 4 分钟刷出的 BOSS：一组三选一 + 一组圣遗物
                TalentPanel.GrantBossChoice();

                if (early) TalentPanel.GrantBossChoice();

                RelicPanel.RequestAfterRewards();
            }
            else
            {
                BossSummonedByMechanic = false;
            }

            // BOSS 死 → 解锁传送门
            MapManager.BossFightActive = false;
            MapManager.Instance?.RefreshPortalLocks();

            // 击败 BOSS：血量回满
            PlayerController.Instance?.HealToFull();

            if (tier >= 4)
            {
                // 最高难度：这一局才算通关
                cleared = true;

                MapManager.Instance?.ShowToast("最终 BOSS「KTX · 科大一环」已攻克，本局通关！", 4f);

                Clear();
                return;
            }

            // 普通难度：解锁下一张图，本局继续
            MapManager.Instance?.ShowToast(
                $"BOSS 已被击败！三份稀有奖励已到账（可前往更难的区域，难度 {tier + 1}）", 4f);
        }

        /// <summary>
        /// 停刷兜底：如果商店因为任何原因没弹出来（面板缺失、异常等），
        /// 3 秒内没等到关闭就自己恢复，避免整局永久停刷。
        /// 用 unscaledTime 判定 —— 商店会把 timeScale 设成 0。
        /// </summary>
        private void UpdateStatus(float elapsed)
        {
            string status;

            if (cleared)
            {
                status = "通关";
            }
            else if (bossSpawned)
            {
                status = "BOSS「期末考卷」· 击杀即通关";
            }
            else if (wavePending)
            {
                // 波次进行中：明确告诉玩家「清空才会进下一波」，
                // 否则他会一直等一个表上的时间，结果什么都没发生。
                string which = wave2Done ? "第 2 波" : "第 1 波";

                status = $"{which}精英 · 清空后进入下一阶段";
            }
            else if (!wave1Done)
            {
                status = $"第 1 波精英  {Clock(BigWaveTime - elapsed)}";
            }
            else if (!wave2Done)
            {
                float remain = nextWaveAt - elapsed;

                status = remain > 0.2f
                    ? $"第 2 波精英  {Clock(remain)}"
                    : "第 2 波精英 · 即将出现";
            }
            else
            {
                float remain = nextWaveAt - elapsed;

                status = remain > 0.2f
                    ? $"BOSS 降临  {Clock(remain)}"
                    : "BOSS · 即将降临";
            }

            // 只有文案变化时才发事件：HUD 每帧拼字符串会产生垃圾
            if (status == lastStatus) return;

            lastStatus = status;

            GameEvents.RaiseRunStatusChanged(status);
        }

        private static string Clock(float seconds)
        {
            if (seconds < 0f) seconds = 0f;

            int m = Mathf.FloorToInt(seconds / 60f);
            int s = Mathf.FloorToInt(seconds % 60f);

            return $"{m:00}:{s:00}";
        }

        // ════════════════════════════════════════════════════
        //  通关
        // ════════════════════════════════════════════════════

        /// <summary>BOSS 被打死（由 EnemySpawner 在结算时调用）</summary>
        public void NotifyBossKilled()
        {
            if (cleared || mapBossDefeated) return;

            bossSpawned = true;
            bossAliveSeen = true;

            OnBossDefeated();
        }

        private void Clear()
        {
            cleared = true;

            if (spawner != null) spawner.Stop();

            // 通关后免伤：地上的毒潭、空中的敌弹还在飞，
            // 不挡住的话胜利横幅可能被死亡横幅顶掉。
            var player = PlayerController.Instance;

            if (player != null) player.Invincible = true;

            // 清场：倒序遍历 + Recycle 会把自己从 Active 里移除
            var list = EnemyAI.Active;

            for (int i = list.Count - 1; i >= 0; i--)
            {
                var enemy = list[i];

                if (enemy != null && enemy.IsAlive) enemy.Recycle();
            }

            lastStatus = "通关";

            GameEvents.RaiseRunStatusChanged(lastStatus);
            EndOverlay.ShowClear(
                spawner != null ? spawner.Elapsed : Time.timeSinceLevelLoad,
                spawner != null ? spawner.Kills : 0);

            GameEvents.RaiseRunCleared();

            Debug.Log("[节奏] 通关：BOSS 已击杀，停止刷怪。");
        }
    }
}
