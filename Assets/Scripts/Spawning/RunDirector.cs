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

        /// <summary>无尽模式每波持续秒数。</summary>
        public const float EndlessWaveDuration = 60f;

        /// <summary>无尽模式每隔几波刷新一次当前地图强化 BOSS（第 3、6、9… 波）。</summary>
        public const int EndlessBossEveryWaves = 3;

        /// <summary>无尽模式 BOSS 起始保底血量（百万级）。</summary>
        public const double EndlessBossMinBaseHealth = 1_000_000d;

        /// <summary>无尽模式 BOSS 血量安全上限（1000 万亿；double 在此量级下 ULP 仅 0.125，1 点伤害仍精确扣血）。</summary>
        public const double EndlessBossMaxHealthCap = 1e15d;

        /// <summary>无尽模式普通/精英血量倍率安全上限。</summary>
        public const double EndlessMaxHealthScaleCap = 1e12d;

        /// <summary>无尽模式击杀经验倍率上限（2×）。</summary>
        public const float EndlessMaxXpScale = 2.0f;

        /// <summary>无尽模式出怪数量各项指标统一触顶的波次；超过后溢出转为额外血量与攻击力。</summary>
        public const int EndlessSpawnCapWave = 8;

        /// <summary>无尽模式刷怪频率倍率硬上限。</summary>
        public const float EndlessMaxSpawnRateScale = 2.8f;

        /// <summary>无尽模式单次刷怪并发数硬上限。</summary>
        public const int EndlessMaxSpawnBatchSize = 4;

        /// <summary>无尽模式同屏额外上限增量硬上限（叠加基础 80 = 180）。</summary>
        public const int EndlessMaxAliveBonusCap = 100;

        /// <summary>无尽模式同屏存活敌人总数硬上限（不含 BOSS 强制出场）。</summary>
        public const int EndlessMaxAliveCap = 180;

        /// <summary>圣遗物全齐后，每次击杀无尽 BOSS 叠加的永久「无尽超越」加成。</summary>
        public const float TranscendAttackPct = 0.25f;
        public const float TranscendElementalPct = 0.20f;
        public const float TranscendCritDamage = 0.25f;
        public const float TranscendMaxHealthPct = 0.15f;

        /// <summary>无尽模式普通/精英波次阶段值。</summary>
        public const int PhaseEndless = 4;

        /// <summary>无尽模式强化 BOSS 战阶段值。</summary>
        public const int PhaseEndlessBoss = 5;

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
        private float totalRunElapsed;
        private float frozenTotalElapsed;
        private bool cleared;
        private bool pendingKtxEarlyKill;

        // 无尽模式运行态
        private int endlessWave;
        private float endlessElapsed;
        private float endlessWaveRemaining;
        private bool endlessBossActive;
        private int endlessBossKills;
        private int endlessTranscendenceStacks;
        private int eliteRotateIndex;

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

        /// <summary>当前是否处于击败 KTX 后的无尽模式。</summary>
        public static bool IsEndlessMode { get; private set; }

        /// <summary>当前无尽波次（未进入无尽时为 0，进入后从 1 开始递增）。</summary>
        public static int CurrentEndlessWave { get; private set; }

        /// <summary>当前无尽累计已进行秒数（供 BOSS 血量按时间连续上涨）。</summary>
        public static float CurrentEndlessElapsed { get; private set; }

        /// <summary>当前局累计获得的「无尽超越」层数（圣遗物全齐后击杀无尽 BOSS 叠加）。</summary>
        public static int CurrentEndlessTranscendence { get; private set; }

        /// <summary>当前无尽击杀经验倍率（非无尽为 1）。</summary>
        public static float EndlessXpScale => IsEndlessMode ? ComputeEndlessXpScale(CurrentEndlessWave) : 1f;

        /// <summary>当前无尽普通/精英敌人生命倍率（非无尽为 1）。</summary>
        public static double EndlessHealthScale => IsEndlessMode ? ComputeEndlessHealthScale(CurrentEndlessWave) : 1d;

        /// <summary>当前无尽敌人伤害倍率（第 1 波保持 1.0 不跳变，随后温和递增；非无尽为 1）。</summary>
        public static float EndlessDamageScale => IsEndlessMode ? ComputeEndlessDamageScale(CurrentEndlessWave) : 1f;

        /// <summary>当前无尽刷怪频率倍率（刷怪间隔除以它，非无尽为 1）。</summary>
        public static float EndlessSpawnRateScale => IsEndlessMode ? ComputeEndlessSpawnRateScale(CurrentEndlessWave) : 1f;

        /// <summary>当前无尽每次刷怪同时生成的杂兵数量（非无尽为 1）。</summary>
        public static int EndlessSpawnBatchSize => IsEndlessMode ? ComputeEndlessSpawnBatchSize(CurrentEndlessWave) : 1;

        /// <summary>当前无尽额外同屏上限（非无尽为 0）。</summary>
        public static int EndlessMaxAliveBonus => IsEndlessMode ? ComputeEndlessMaxAliveBonus(CurrentEndlessWave) : 0;

        /// <summary>当前无尽出怪数量是否已达到上限（达到后溢出波次会额外强化血量与攻击力）。</summary>
        public static bool IsEndlessSpawnCapped => IsEndlessMode && CurrentEndlessWave >= EndlessSpawnCapWave;

        /// <summary>当前无尽模式下指定 BOSS 应套用的生命倍率（开局百万级、高速随时间上涨，出怪触顶后叠加溢出强化）。</summary>
        public static double EndlessBossHealthScale(string bossId, double baseHealth)
            => IsEndlessMode ? ComputeEndlessBossHealthScale(bossId, baseHealth, CurrentEndlessElapsed, CurrentEndlessWave) : 1d;

        /// <summary>纯函数：超出出怪数量上限波次（第 8 波）的溢出波数。</summary>
        public static int ComputeEndlessSpawnOverflowWaves(int wave)
            => wave > EndlessSpawnCapWave ? wave - EndlessSpawnCapWave : 0;

        /// <summary>纯函数：出怪数量触顶后，每溢出 1 波额外叠加的血量倍率（1.25^overflow）。</summary>
        public static double ComputeEndlessOverflowHealthScale(int wave)
        {
            int overflow = ComputeEndlessSpawnOverflowWaves(wave);
            if (overflow <= 0) return 1d;
            double mul = System.Math.Pow(1.25d, overflow);
            return double.IsFinite(mul) ? System.Math.Min(EndlessMaxHealthScaleCap, mul) : EndlessMaxHealthScaleCap;
        }

        /// <summary>纯函数：出怪数量触顶后，每溢出 1 波额外叠加的攻击力倍率（+14%/波）。</summary>
        public static float ComputeEndlessOverflowDamageScale(int wave)
        {
            int overflow = ComputeEndlessSpawnOverflowWaves(wave);
            if (overflow <= 0) return 1f;
            return Mathf.Min(10f, 1f + 0.14f * overflow);
        }

        /// <summary>纯函数：按 BOSS 所属地图 Tier 取无尽起始百万级血量基线（Tier 1→4: 100万/120万/150万/200万）。</summary>
        public static double EndlessBossBaseHealthFor(string bossId)
        {
            int tier = MapCatalog.GetByBossId(bossId)?.Tier ?? 1;
            switch (tier)
            {
                case 4: return 2_000_000d;
                case 3: return 1_500_000d;
                case 2: return 1_200_000d;
                default: return EndlessBossMinBaseHealth;
            }
        }

        /// <summary>纯函数：计算无尽模式 BOSS 在指定无尽时长（秒）下的目标最大生命值（1.65^分钟 × 出怪上限溢出倍率）。</summary>
        public static double ComputeEndlessBossTargetHealth(string bossId, double baseHealth, float endlessElapsedSeconds, int wave = 0)
        {
            double safeBase = double.IsFinite(baseHealth) ? System.Math.Max(1d, baseHealth) : 1d;
            double startHp = System.Math.Max(EndlessBossBaseHealthFor(bossId), safeBase);
            double minutes = System.Math.Max(0d, endlessElapsedSeconds) / 60d;
            double growth = System.Math.Pow(1.65d, minutes);
            if (!double.IsFinite(growth)) return EndlessBossMaxHealthCap;

            double overflow = ComputeEndlessOverflowHealthScale(wave);
            double scaled = startHp * growth * overflow;
            if (!double.IsFinite(scaled)) return EndlessBossMaxHealthCap;
            return System.Math.Min(EndlessBossMaxHealthCap, scaled);
        }

        /// <summary>纯函数：将目标百万级血量换算为 EnemyAI.ApplyHealthScale 所需的倍率。</summary>
        public static double ComputeEndlessBossHealthScale(string bossId, double baseHealth, float endlessElapsedSeconds, int wave = 0)
        {
            double safeBase = double.IsFinite(baseHealth) ? System.Math.Max(1d, baseHealth) : 1d;
            return ComputeEndlessBossTargetHealth(bossId, safeBase, endlessElapsedSeconds, wave) / safeBase;
        }

        /// <summary>格式化大额生命值（支持 万 / 亿 / 万亿 / 科学计数，避免血条数字过长或溢出）。</summary>
        public static string FormatCompactHp(double hp, bool compactFromTenThousand = true)
        {
            double safe = double.IsFinite(hp) ? System.Math.Max(0d, hp) : EndlessBossMaxHealthCap;
            if (safe >= 1e16d) return $"{safe:0.00e+0}";
            if (safe >= 1e12d) return $"{safe / 1e12d:0.00}万亿";
            if (safe >= 1e8d) return $"{safe / 1e8d:0.00}亿";
            if (safe >= 1e6d || (compactFromTenThousand && safe >= 1e4d)) return $"{safe / 1e4d:0.0}万";
            return $"{(long)System.Math.Ceiling(safe)}";
        }

        /// <summary>纯函数：按无尽波次计算普通/精英敌人生命倍率（1.65^wave × 出怪触顶溢出 1.25^overflow）。</summary>
        public static double ComputeEndlessHealthScale(int wave)
        {
            if (wave <= 0) return 1d;
            double baseScale = System.Math.Pow(1.65d, wave);
            if (!double.IsFinite(baseScale)) return EndlessMaxHealthScaleCap;
            double total = baseScale * ComputeEndlessOverflowHealthScale(wave);
            return double.IsFinite(total) ? System.Math.Min(EndlessMaxHealthScaleCap, total) : EndlessMaxHealthScaleCap;
        }

        /// <summary>纯函数：按无尽波次计算敌人伤害倍率（第 1 波 1.0 不跳变，每波 +8%；第 8 波出怪触顶后叠加溢出加攻）。</summary>
        public static float ComputeEndlessDamageScale(int wave)
        {
            if (wave <= 1) return 1f;
            float baseScale = 1f + 0.08f * (wave - 1);
            float total = baseScale * ComputeEndlessOverflowDamageScale(wave);
            return Mathf.Min(50f, total);
        }

        /// <summary>纯函数：按无尽波次计算刷怪频率倍率（第 1 波 1.54×，第 8 波触顶 2.80×）。</summary>
        public static float ComputeEndlessSpawnRateScale(int wave)
        {
            if (wave <= 0) return 1f;
            return Mathf.Min(EndlessMaxSpawnRateScale, 1.36f + 0.18f * wave);
        }

        /// <summary>纯函数：按无尽波次计算单次刷怪脉冲的并发数量（第 1 波 2 只，第 8 波触顶 4 只）。</summary>
        public static int ComputeEndlessSpawnBatchSize(int wave)
        {
            if (wave <= 0) return 1;
            return Mathf.Min(EndlessMaxSpawnBatchSize, 2 + wave / 4);
        }

        /// <summary>纯函数：按无尽波次计算同屏上限增量（80 起步 → 第 1 波 119，第 8 波触顶 +100 即 180）。</summary>
        public static int ComputeEndlessMaxAliveBonus(int wave)
        {
            if (wave <= 0) return 0;
            return Mathf.Min(EndlessMaxAliveBonusCap, 30 + wave * 9);
        }

        /// <summary>纯函数：按无尽波次计算周期补精英的间隔（第 8 波触顶 4.0s）。</summary>
        public static float ComputeEndlessEliteInterval(int wave)
        {
            if (wave <= 0) return 14f;
            return Mathf.Max(4.0f, 9.6f - 0.7f * wave);
        }

        /// <summary>纯函数：按无尽波次计算精英潮数量（第 8 波触顶 36 只）。</summary>
        public static int ComputeEndlessEliteWaveCount(int wave)
        {
            if (wave <= 0) return 0;
            return Mathf.Min(36, 12 + wave * 3);
        }

        /// <summary>纯函数：按无尽波次计算击杀经验倍率（线性每波 +10%，第 10 波封顶 2×）。</summary>
        public static float ComputeEndlessXpScale(int wave)
        {
            if (wave <= 0) return 1f;
            return Mathf.Min(EndlessMaxXpScale, 1f + 0.10f * wave);
        }

        /// <summary>圣遗物全齐后为玩家施加一层「无尽超越」永久百分比强化。</summary>
        public static bool ApplyEndlessTranscendence(PlayerController player)
        {
            if (player == null) return false;

            player.ApplyTrinket(TrinketStat.AttackPct, TranscendAttackPct);
            player.ApplyTrinket(TrinketStat.ElementalDamage, TranscendElementalPct);
            player.ApplyTrinket(TrinketStat.CritDamage, TranscendCritDamage);
            player.ApplyTrinket(TrinketStat.MaxHealthPct, TranscendMaxHealthPct);
            player.HealToFull();

            CurrentEndlessTranscendence++;
            if (Instance != null) Instance.endlessTranscendenceStacks = CurrentEndlessTranscendence;
            return true;
        }

        /// <summary>当前阶段：0=准备大波，1=准备 BOSS，2=BOSS 中，3=已通关，4=无尽波次，5=无尽 BOSS 中。</summary>
        public int Phase { get; private set; }

        /// <summary>是否已通关</summary>
        public bool Cleared => cleared;

        /// <summary>BOSS 是否已经出场</summary>
        public bool BossSpawned => bossSpawned;

        /// <summary>当前无尽波次（未进入时为 0）。</summary>
        public int EndlessWave => endlessWave;

        /// <summary>进入无尽模式后的累计存活秒数。</summary>
        public float EndlessElapsed => endlessElapsed;

        /// <summary>无尽模式期间累计击败的强化 BOSS 数。</summary>
        public int EndlessBossKills => endlessBossKills;

        /// <summary>本局累计「无尽超越」层数。</summary>
        public int EndlessTranscendenceStacks => endlessTranscendenceStacks;

        /// <summary>跨图累计的本局总进行秒数。</summary>
        public float TotalElapsed => cleared ? frozenTotalElapsed : totalRunElapsed;

        /// <summary>本图已进行的秒数（全系统唯一的每图计时源）。</summary>
        public float Elapsed => cleared ? frozenElapsed : Mathf.Max(0f, Time.time - startTime);

        /// <summary>距离下一个节点还有多少秒（HUD 用）。</summary>
        public float TimeToNextNode
        {
            get
            {
                if (Phase == PhaseEndless) return Mathf.Max(0f, endlessWaveRemaining);
                if (Phase == PhaseEndlessBoss) return 0f;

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
            IsEndlessMode = false;
            CurrentEndlessWave = 0;
            CurrentEndlessElapsed = 0f;
            CurrentEndlessTranscendence = 0;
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
            if (Instance == this)
            {
                Instance = null;
                IsEndlessMode = false;
                CurrentEndlessWave = 0;
                CurrentEndlessElapsed = 0f;
                CurrentEndlessTranscendence = 0;
            }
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

            if (IsEndlessMode)
            {
                clockMapId = id;
                eliteTimer = Mathf.Min(eliteTimer, 6f);
                bossAliveSeen = false;
                BossSummonedByMechanic = false;

                if (endlessBossActive && !HasAliveBoss())
                {
                    endlessBossActive = false;
                    Phase = PhaseEndless;
                    MapManager.BossFightActive = false;
                    MapManager.Instance?.RefreshPortalLocks();
                }

                return;
            }

            if (!string.IsNullOrEmpty(clockMapId))
            {
                // 离开地图时敌人会被 ClearAll 清空；未清完的大波次视为放弃，防止切图回来白嫖 50% 回血
                bool effectiveBigWaveCleared = bigWaveCleared || bigWaveSpawned;
                mapStates[clockMapId] = new MapProgressState
                {
                    Elapsed = Elapsed,
                    Wave1Done = wave1Done,
                    BigWaveSpawned = bigWaveSpawned,
                    BigWaveCleared = effectiveBigWaveCleared,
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
        /// 由 EnemySpawner.ClearAll 在外部清怪（换图/训练场/重开）时显式调用，
        /// 避免 SuppressBossDefeatCheck 同帧复位后下一帧误判击杀 BOSS，同时防止清怪白嫖大波次 50% 回血。
        /// </summary>
        public static void NotifyBossClearedExternally()
        {
            var inst = Instance;
            if (inst == null) return;

            if (inst.bigWaveSpawned && !inst.bigWaveCleared)
            {
                inst.bigWaveCleared = true;
            }

            if (IsEndlessMode)
            {
                if (inst.endlessBossActive)
                {
                    inst.bossAliveSeen = false;
                    inst.endlessBossActive = false;
                    inst.Phase = PhaseEndless;
                    MapManager.BossFightActive = false;
                    MapManager.Instance?.RefreshPortalLocks();
                }

                return;
            }

            if (inst.bossAliveSeen || (inst.bossSpawned && !inst.mapBossDefeated))
            {
                inst.bossAliveSeen = false;
                inst.bossSpawned = inst.mapBossDefeated;
                BossSummonedByMechanic = false;
                if (!inst.mapBossDefeated && inst.Phase == 2)
                {
                    inst.Phase = inst.wave1Done ? 1 : 0;
                }

                MapManager.BossFightActive = false;
                MapManager.Instance?.RefreshPortalLocks();
            }
        }

        /// <summary>
        /// 统一地图机制提前召唤 BOSS 协议（供 VisitZonesMechanic / TrackLapMechanic / StatueMechanic / KtxLabMechanic 调用）。
        /// 负责防重复检查、播报、生成、标记 BossFightActive、刷新门锁与落点光环。
        /// </summary>
        public static bool SummonBossFromMechanic(
            string mapId, Vector2 pos, string toast, Color? ringColor = null,
            float ringRadius = 3.2f, float toastDuration = 4f, string bossIdOverride = null,
            bool isEarlyMechanic = true)
        {
            if (string.IsNullOrEmpty(mapId)) return false;
            if (IsEndlessMode || HasAnyAliveBoss() || RunProgress.IsDefeated(mapId)) return false;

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

            BossSummonedByMechanic = isEarlyMechanic;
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

            float dt = Time.deltaTime;
            totalRunElapsed += dt;

            if (IsEndlessMode)
            {
                UpdateEndless(player, dt);
                return;
            }

            var mgr = MapManager.Instance;
            string mapId = mgr != null ? mgr.CurrentMapId : null;
            float elapsed = Elapsed;

            // ── 2 分钟：大波次 ──
            if (!wave1Done && elapsed >= BigWaveTime)
            {
                wave1Done = true;
                bigWaveSpawned = true;
                // 若 BOSS 已提前出场或已击败，不得把 Phase 倒退回 1
                if (!bossSpawned && !mapBossDefeated) Phase = 1;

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
        //  无尽模式循环
        // ════════════════════════════════════════════════════

        /// <summary>通关击败 KTX 后进入无尽模式：保留构筑、补发 KTX 奖励与圣遗物、全图自由传送并开启递增波次。</summary>
        public void EnterEndlessMode()
        {
            if (!cleared || IsEndlessMode) return;

            cleared = false;
            IsEndlessMode = true;
            endlessWave = 1;
            CurrentEndlessWave = 1;
            endlessElapsed = 0f;
            CurrentEndlessElapsed = 0f;
            endlessWaveRemaining = EndlessWaveDuration;
            endlessBossActive = false;
            endlessBossKills = 0;
            endlessTranscendenceStacks = 0;
            CurrentEndlessTranscendence = 0;
            bossSpawned = false;
            bossAliveSeen = false;
            eliteTimer = 7f;
            Phase = PhaseEndless;

            // 清理 KTX 战与胜利礼花残留的临时物体，避免取消无敌瞬间被余波命中
            RunLifecycle.ClearTransients();

            var player = PlayerController.Instance;
            if (player != null)
            {
                player.Invincible = false;
                player.HealToFull();
            }

            MapManager.BossFightActive = false;
            MapManager.Instance?.RefreshPortalLocks();

            if (spawner != null) spawner.ResumeAfterClear();

            // 清空 HUD 底层「通关」字样，避免与顶部的 WaveTimerHUD 重叠
            GameEvents.RaiseRunStatusChanged("");
            GameEvents.RaiseElapsedTimeChanged(totalRunElapsed);

            // 补发 KTX 击败奖励与圣遗物（提前击杀照例给双份稀有奖励）
            bool early = pendingKtxEarlyKill;
            pendingKtxEarlyKill = false;

            RelicPanel.RequestAfterRewards();
            TalentPanel.GrantBossChoice();
            if (early) TalentPanel.GrantBossChoice();
            if (RelicPanel.HasPending && !UiModalStack.IsAnyOpen) RelicPanel.TryShowPending();

            ToastOverlay.Show("无尽模式开启 · 解锁第 4 核心与武器突破", 3.5f);

            Debug.Log("[节奏] 已进入无尽模式：第 1 波开始。");
        }

        private void UpdateEndless(PlayerController player, float dt)
        {
            endlessElapsed += dt;
            CurrentEndlessElapsed = endlessElapsed;

            if (endlessBossActive)
            {
                if (!bossAliveSeen && HasAliveBoss()) bossAliveSeen = true;

                if (bossAliveSeen && !HasAliveBoss())
                {
                    if (SuppressBossDefeatCheck)
                    {
                        bossAliveSeen = false;
                        endlessBossActive = false;
                        Phase = PhaseEndless;
                        MapManager.BossFightActive = false;
                        MapManager.Instance?.RefreshPortalLocks();
                    }
                    else
                    {
                        OnEndlessBossDefeated();
                    }
                }

                return;
            }

            eliteTimer -= dt;
            if (eliteTimer <= 0f)
            {
                eliteTimer = ComputeEndlessEliteInterval(endlessWave);
                int batch = endlessWave >= 8 ? 4 : (endlessWave >= 4 ? 3 : 2);
                SpawnEndlessElites(player.Position, batch);
            }

            endlessWaveRemaining -= dt;
            if (endlessWaveRemaining <= 0f)
            {
                AdvanceEndlessWave(player.Position);
            }
        }

        private void AdvanceEndlessWave(Vector2 aroundPlayer)
        {
            endlessWave++;
            CurrentEndlessWave = endlessWave;
            endlessWaveRemaining = EndlessWaveDuration;

            if (endlessWave % EndlessBossEveryWaves == 0)
            {
                string mapId = MapManager.Instance != null ? MapManager.Instance.CurrentMapId : null;
                if (SpawnEndlessBoss(mapId, aroundPlayer))
                {
                    endlessBossActive = true;
                    bossAliveSeen = HasAliveBoss();
                    Phase = PhaseEndlessBoss;
                    MapManager.BossFightActive = true;
                    MapManager.Instance?.RefreshPortalLocks();
                    ToastOverlay.Show($"无尽第 {endlessWave} 波 · BOSS 降临", 3.5f);
                    return;
                }
            }

            SpawnEndlessEliteWave(aroundPlayer);
        }

        private void SpawnEndlessEliteWave(Vector2 aroundPlayer)
        {
            int count = ComputeEndlessEliteWaveCount(endlessWave);
            SpawnEndlessElites(aroundPlayer, count);
            ToastOverlay.Show($"无尽第 {endlessWave} 波 · 精英潮 {count} 只", 2.5f);
        }

        private void SpawnEndlessElites(Vector2 aroundPlayer, int count)
        {
            int eliteCount = CountCurrentRegionElites();
            for (int i = 0; i < count; i++)
            {
                if (EnemyAI.Active.Count >= EndlessMaxAliveCap) break;
                int idx = eliteCount > 1 ? (eliteRotateIndex++ % eliteCount) : 0;
                SpawnAtRing(EliteId(idx), aroundPlayer);
            }
        }

        private static int CountCurrentRegionElites()
        {
            var sp = EnemySpawner.Instance;
            var all = sp != null ? sp.EnemyTypes : null;
            if (all == null || all.Length == 0) return 0;

            string prefix = "Enemy_" + CurrentRegion() + "_";
            int count = 0;

            for (int i = 0; i < all.Length; i++)
            {
                var e = all[i];
                if (e != null && e.rank == EnemyRank.Elite && e.enemyId != null && e.enemyId.StartsWith(prefix))
                {
                    count++;
                }
            }

            return count;
        }

        private bool SpawnEndlessBoss(string mapId, Vector2 aroundPlayer)
        {
            if (spawner == null || string.IsNullOrEmpty(mapId)) return false;

            if (mapId == "guo_moruo_plaza")
            {
                string bossId = MapCatalog.BossIdOf(mapId);
                Vector2? pedestal = StatueMechanic.StatuePosition;
                bool ok = pedestal.HasValue
                    ? spawner.SpawnById(bossId, pedestal.Value)
                    : SpawnAtRing(bossId, aroundPlayer);

                if (ok)
                {
                    var spawned = FindLatestAliveBoss(bossId);
                    StatueMechanic.PrepareEndlessBoss(spawned);
                }

                return ok;
            }

            return SpawnBoss(mapId, aroundPlayer);
        }

        private static EnemyAI FindLatestAliveBoss(string bossId)
        {
            var list = EnemyAI.Active;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var e = list[i];
                if (e != null && e.IsAlive && e.Rank == EnemyRank.Boss
                    && (string.IsNullOrEmpty(bossId) || (e.Config != null && e.Config.enemyId == bossId)))
                {
                    return e;
                }
            }

            return null;
        }

        private void OnEndlessBossDefeated()
        {
            if (!endlessBossActive) return;

            endlessBossActive = false;
            bossAliveSeen = false;
            endlessBossKills++;
            Phase = PhaseEndless;
            BossSummonedByMechanic = false;

            MapManager.BossFightActive = false;
            MapManager.Instance?.RefreshPortalLocks();

            var player = PlayerController.Instance;
            player?.HealToFull();

            if (RelicState.UnownedCount > 0)
            {
                RelicPanel.RequestAfterRewards();
                if (!UiModalStack.IsAnyOpen) RelicPanel.TryShowPending();

                ToastOverlay.Show($"第 {endlessWave} 波 BOSS 已击败", 3f);
            }
            else if (ApplyEndlessTranscendence(player))
            {
                ToastOverlay.Show(
                    $"无尽超越 ×{endlessTranscendenceStacks}（攻+25% 元素+20% 暴伤+25% 生命+15%）",
                    4f);
            }
            else
            {
                ToastOverlay.Show($"第 {endlessWave} 波 BOSS 已击败", 3f);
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

            if (IsEndlessMode)
            {
                if (SpawnEndlessBoss(mapId, pc != null ? pc.Position : Vector2.zero))
                {
                    endlessBossActive = true;
                    bossAliveSeen = HasAliveBoss();
                    Phase = PhaseEndlessBoss;
                    MapManager.BossFightActive = true;
                    MapManager.Instance?.RefreshPortalLocks();
                    Debug.Log("[调试] 已强制刷出无尽强化 BOSS：" + mapId);
                }
                return;
            }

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

        private bool SpawnBoss(string mapId, Vector2 aroundPlayer)
        {
            if (spawner == null) return false;

            string bossId = MapCatalog.BossIdOf(mapId);

            if (MapCatalog.BossAtCenter(mapId) && MapManager.Instance != null && MapManager.Instance.CurrentMap != null)
            {
                return spawner.SpawnById(bossId, Vector2.zero);
            }

            return SpawnAtRing(bossId, aroundPlayer);
        }

        public static bool HasAnyAliveBoss() => HasAliveBoss();

        private bool SpawnAtRing(string enemyId, Vector2 aroundPlayer)
        {
            if (spawner == null || string.IsNullOrEmpty(enemyId)) return false;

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

            return spawner.SpawnById(enemyId, at);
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
            if (cleared) return;

            if (IsEndlessMode)
            {
                if (endlessBossActive && !HasAliveBoss())
                {
                    OnEndlessBossDefeated();
                }
                return;
            }

            if (mapBossDefeated) return;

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
                pendingKtxEarlyKill = IsEarlyBossKill();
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

            // Tier 1–3 击败本区 BOSS 后推进到 Phase = 3（本区已通关），与切图恢复一致
            Phase = 3;

            ToastOverlay.Show(
                $"BOSS 已被击败！三份稀有奖励已到账（可前往更难的区域，难度 {tier + 1}）", 4f);
        }

        private void Clear()
        {
            frozenElapsed = Elapsed;
            frozenTotalElapsed = totalRunElapsed > 0.01f ? totalRunElapsed : frozenElapsed;
            cleared = true;
            Phase = 3;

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
            EndOverlay.ShowClear(frozenTotalElapsed, spawner != null ? spawner.Kills : 0, EnterEndlessMode);
            GameEvents.RaiseRunCleared();

            Debug.Log("[节奏] 通关：BOSS 已击杀，停止刷怪。");
        }
    }
}
