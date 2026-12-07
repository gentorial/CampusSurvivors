using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 一局的节奏导演与每张地图进度的唯一计时源：暖场 → 2:00 大波次 → 2:00~4:00 持续补精英 → 4:00 BOSS → 通关。
    /// 切图时响应 MapManager.MapChanged 缓存/恢复各图独立计时与 BOSS 进度。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RunDirector : MonoBehaviour
    {
        public static RunDirector Instance { get; private set; }

        private const float BigWaveTime = 120f;
        private const float BossTime = 240f;

        private EnemySpawner spawner;

        private bool wave1Done;
        private bool bossSpawned;
        private bool bossAliveSeen;
        private bool bigWaveSpawned;
        private bool bigWaveCleared;

        private float eliteTimer;
        private bool mapBossDefeated;
        private float startTime;
        private float frozenElapsed;
        private bool cleared;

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

        private readonly Dictionary<string, MapProgressState> mapStates =
            new Dictionary<string, MapProgressState>();

        private string clockMapId;

        /// <summary>训练场/换图/重开清怪时置 true，避免 ClearAll 被误判为击杀 BOSS。</summary>
        public static bool SuppressBossDefeatCheck;

        /// <summary>这只 BOSS 是不是地图机制（跑圈/餐桌/樱花树/雕像/诊断台）主动召唤的。</summary>
        public static bool BossSummonedByMechanic { get; set; }

        /// <summary>当前阶段：0=准备大波，1=准备 BOSS，2=BOSS 中，3=已通关。</summary>
        public int Phase { get; private set; }

        /// <summary>是否已通关</summary>
        public bool Cleared => cleared;

        /// <summary>BOSS 是否已经出场</summary>
        public bool BossSpawned => bossSpawned;

        /// <summary>本图已进行的秒数（全系统唯一的每图计时源）。</summary>
        public float Elapsed => cleared ? frozenElapsed : Mathf.Max(0f, Time.time - startTime);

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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetStatic()
        {
            BossSummonedByMechanic = false;
            SuppressBossDefeatCheck = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void BindLifecycle()
        {
            RunLifecycle.RegisterReset(ResetStatic);
        }

        public static RunDirector Create(EnemySpawner spawner, Transform parent)
        {
            var go = new GameObject("[RunDirector]");
            go.transform.SetParent(parent, false);

            var director = go.AddComponent<RunDirector>();
            director.spawner = spawner;
            director.SyncMapRunTimer();

            Instance = director;
            return director;
        }

        private void OnEnable()
        {
            MapManager.MapChanged += HandleMapChanged;
        }

        private void OnDisable()
        {
            MapManager.MapChanged -= HandleMapChanged;
        }

        private void OnDestroy()
        {
            MapManager.MapChanged -= HandleMapChanged;
            if (Instance == this) Instance = null;
        }

        private void HandleMapChanged(string prevMapId, string newMapId)
        {
            SyncMapRunTimer();
        }

        /// <summary>切图时调用：缓存旧图进度并恢复新图进度与计时。</summary>
        public void SyncMapRunTimer()
        {
            var mgr = MapManager.Instance;
            string id = mgr != null ? mgr.CurrentMapId : null;

            if (string.IsNullOrEmpty(id) || id == clockMapId) return;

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

        /// <summary>
        /// 统一地图机制提前召唤 BOSS 协议（供 VisitZonesMechanic / TrackLapMechanic / StatueMechanic / KtxLabMechanic 调用）。
        /// 负责防重复检查、播报、生成、标记 BossFightActive、刷新门锁与落点光环。
        /// </summary>
        public static bool SummonBossFromMechanic(
            string mapId, Vector2 pos, string toast, Color? ringColor = null,
            float ringRadius = 3.2f, float toastDuration = 4f, string bossIdOverride = null)
        {
            if (string.IsNullOrEmpty(mapId)) return false;
            if (HasAnyAliveBoss() || RunProgress.IsDefeated(mapId)) return false;

            var spawner = EnemySpawner.Instance;
            if (spawner == null) return false;

            if (!string.IsNullOrEmpty(toast))
            {
                ToastOverlay.Show(toast, toastDuration);
            }

            string bossId = !string.IsNullOrEmpty(bossIdOverride)
                ? bossIdOverride
                : MapCatalog.BossIdOf(mapId);

            if (!spawner.SpawnById(bossId, pos))
            {
                Debug.LogWarning($"[机制] {mapId} BOSS 生成失败：{bossId}");
                return false;
            }

            BossSummonedByMechanic = true;
            MapManager.BossFightActive = true;
            MapManager.Instance?.RefreshPortalLocks();

            if (Instance != null)
            {
                Instance.bossSpawned = true;
                Instance.Phase = 2;
            }

            Vector2 ringPos = MapCatalog.BossAtCenter(mapId) ? Vector2.zero : pos;
            Color outer = ringColor ?? new Color(1f, 0.45f, 0.3f);
            FxKit.Ring(ringPos, ringRadius, outer, new Color(1f, 0.9f, 0.65f), 0.85f);

            return true;
        }

        // ════════════════════════════════════════════════════
        //  每帧检查节点
        // ════════════════════════════════════════════════════

        private void Update()
        {
            SyncMapRunTimer();

            if (cleared || GameBootstrap.IsRestarting || TrainingGround.IsActive) return;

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
                ToastOverlay.Show($"大波次来袭：{count} 只", 2.5f);
            }

            // 大波次清空：回 50% 血
            if (bigWaveSpawned && !bigWaveCleared && !HasAliveElite() && !HasAliveBoss())
            {
                bigWaveCleared = true;
                player.Heal(player.MaxHealth * 0.5f);
                ToastOverlay.Show("大波清空，恢复 50% 生命", 2f);
            }

            // ── 2~4 分钟：持续补精英 ──
            if (elapsed >= BigWaveTime && elapsed < BossTime)
            {
                eliteTimer -= Time.deltaTime;
                if (eliteTimer <= 0f)
                {
                    eliteTimer = 14f;
                    SpawnAtRing(EliteId(0), player.Position);
                }
            }

            // ── 4 分钟：BOSS（也可能被地图机制提前刷出）──
            if (!bossSpawned && elapsed >= BossTime)
            {
                bossSpawned = true;
                Phase = 2;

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
        //  刷怪辅助
        // ════════════════════════════════════════════════════

        private static string CurrentRegion()
        {
            var mgr = MapManager.Instance;
            return MapCatalog.RegionOf(mgr != null ? mgr.CurrentMapId : null);
        }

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

            return found ?? MapCatalog.FallbackBossId;
        }

        private bool IsEarlyBossKill() => BossSummonedByMechanic || Elapsed < BossTime - 1f;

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
            string bossId = MapCatalog.BossIdOf(mapId);

            if (MapCatalog.BossAtCenter(mapId) && MapManager.Instance != null && MapManager.Instance.CurrentMap != null)
            {
                spawner.SpawnById(bossId, Vector2.zero);
                return;
            }

            SpawnAtRing(bossId, aroundPlayer);
        }

        public static bool HasAnyAliveBoss() => HasAliveBoss();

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

                if (MapManager.IsReachable(candidate, 0.5f))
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

        private static int BigWaveCountFor(string mapId)
        {
            switch (MapCatalog.TierOf(mapId))
            {
                case 1: return 20;
                case 2: return 28;
                default: return 36;
            }
        }

        private void SpawnBigWave(Vector2 aroundPlayer, int count)
        {
            string id = EliteId(0);
            for (int i = 0; i < count; i++) SpawnAtRing(id, aroundPlayer);
        }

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
                if (e != null && e.IsAlive && e.Rank == EnemyRank.Boss) return true;
            }

            return false;
        }

        // ════════════════════════════════════════════════════
        //  BOSS 击杀 / 通关
        // ════════════════════════════════════════════════════

        public void NotifyBossKilled()
        {
            if (cleared || mapBossDefeated) return;

            bossSpawned = true;
            bossAliveSeen = true;
            OnBossDefeated();
        }

        private void OnBossDefeated()
        {
            if (mapBossDefeated) return;

            mapBossDefeated = true;

            string mapId = MapManager.Instance != null ? MapManager.Instance.CurrentMapId : null;
            RunProgress.MarkDefeated(mapId);

            int tier = MapCatalog.TierOf(mapId);
            bool finalBoss = tier >= 4;

            if (!finalBoss)
            {
                bool early = IsEarlyBossKill();
                BossSummonedByMechanic = false;

                TalentPanel.GrantBossChoice();
                if (early) TalentPanel.GrantBossChoice();

                RelicPanel.RequestAfterRewards();
            }
            else
            {
                BossSummonedByMechanic = false;
            }

            MapManager.BossFightActive = false;
            MapManager.Instance?.RefreshPortalLocks();
            PlayerController.Instance?.HealToFull();

            if (finalBoss)
            {
                ToastOverlay.Show("最终 BOSS「KTX · 科大一环」已攻克，本局通关！", 4f);
                Clear();
                return;
            }

            ToastOverlay.Show(
                $"BOSS 已被击败！三份稀有奖励已到账（可前往更难的区域，难度 {tier + 1}）", 4f);
        }

        private void Clear()
        {
            frozenElapsed = Elapsed;
            cleared = true;

            if (spawner != null) spawner.Stop();

            var player = PlayerController.Instance;
            if (player != null) player.Invincible = true;

            var list = EnemyAI.Active;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var enemy = list[i];
                if (enemy != null && enemy.IsAlive) enemy.Recycle();
            }

            GameEvents.RaiseRunStatusChanged("通关");
            EndOverlay.ShowClear(frozenElapsed, spawner != null ? spawner.Kills : 0);
            GameEvents.RaiseRunCleared();

            Debug.Log("[节奏] 通关：BOSS 已击杀，停止刷怪。");
        }
    }
}
