using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 玩家。
    ///
    /// 结构：根节点(逻辑) + Visual 子节点(纯表现)
    /// 根节点只负责位置、血量、经验；
    /// Visual 只负责画一个绿色方块。
    /// 这样换美术时只动 Visual，逻辑一行都不用改。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerController : MonoBehaviour, IDamageable
    {
        public static PlayerController Instance { get; private set; }

        /// <summary>地图机制给的独立移速乘区（操场：最高 +50%）</summary>
        public static float ExtraMoveMultiplier = 1f;

        /// <summary>玩家配色（绿色方块）</summary>
        public static readonly Color PlayerColor = new Color(0.28f, 0.85f, 0.38f, 1f);

        /// <summary>
        /// 玩家的排序层。
        ///
        /// 必须比敌人高：幸存者类游戏里敌人会围成一圈贴脸，
        /// 如果敌人画在玩家上面，被围住时你连自己在哪都看不见。
        /// 层级：经验球 150 &lt; 敌人 200 &lt; 子弹 320 &lt; 挥砍 340 &lt; 玩家 400
        /// </summary>
        private const int SortingOrder = 400;

        private GameConfig config;
        private SpriteRenderer visualSr;
        private Transform visual;

        /// <summary>是否使用美术贴图（false = 绿色方块占位）</summary>
        private bool hasCustomArt;

        private float health;
        private float maxHealth;

        /// <summary>配置里的原始生命上限（不可变基准）</summary>
        private float baseMaxHealth;

        /// <summary>加算的生命上限（商店「最大生命+5」这类）</summary>
        private float flatMaxHealth;

        /// <summary>乘算的生命上限百分比（商店「最大生命+15%」、凤凰 4-4）</summary>
        private float maxHealthPct;
        private float invulnerableUntil;
        private float hopTimer;
        private bool dead;

        private int level = 1;
        private float intoLevel;
        /// <summary>升级节奏系数：1.25 = 每级需求经验 +25%（整体慢约 20%）。</summary>
        public const float LevelXpScale = 1.25f;

        private float xpToNext = 5f;

        // ── 对外只读 ──────────────────────────────
        public bool IsAlive => !dead && health > 0f;
        public Transform Transform => transform;
        public Vector2 Position => transform.position;
        public float Health => health;
        public float MaxHealth => maxHealth;
        public int Level => level;
        public float IntoLevel => intoLevel;
        public float XpToNext => xpToNext;
        public bool IsInvulnerable => Time.time < invulnerableUntil;

        /// <summary>通关后置 true：不再受任何伤害（残留的毒潭 / 敌弹不该继续扣血）</summary>
        public bool Invincible { get; set; }

        /// <summary>碰撞半径（米）</summary>
        public float Radius => config != null ? Mathf.Max(0.05f, config.playerRadius) : 0.32f;

        /// <summary>当前攻击力：武器伤害 = 本值 × 武器伤害倍率</summary>
        public float AttackPower
        {
            get
            {
                float baseAttack = config != null ? config.playerBaseAttack : 10f;

                // 等级成长：敌人表里 BOSS 有 2500 血、30 防御，
                // 如果攻击力只有 10 不涨，6 分钟时玩家的 DPS 是个位数，
                // 打完 BOSS 要 400 秒 —— 那局根本不可能结束。
                // 这条曲线是「等级 → 攻击力」，和武器等级（每把 +12%）叠乘，
                // 两条曲线一起才撑得起表里后期的血量。
                float growth = config != null ? Mathf.Max(0f, config.playerAttackPerLevel) : 0f;

                float levelScale = 1f + growth * Mathf.Max(0, level - 1);

                // 通用道具：按大纲 1.4 是加法（基础攻击 + 道具攻击）
                float flat = bonusAttack + (Trinkets != null ? Trinkets.FlatAttack : 0f);

                // 百分比通道：「攻击力+5%」走这里，和加算分开放
                float pct = Trinkets != null ? Trinkets.AttackPct : 0f;

                float relic = 1f + RelicState.AttackPct + RelicState.EffectiveWeaponDamagePct(this);

                return Mathf.Max(1f, (baseAttack + flat) * levelScale * (1f + pct) * relic);
            }
        }

        /// <summary>护甲（受伤结算用）：基础 + 等级成长 + 加成 + 天赋 + 道具 + 遗物</summary>
        public float Armor
        {
            get
            {
                float baseArmor = config != null ? config.playerBaseDefense : 0f;

                float defPerLevel = config != null ? Mathf.Max(0f, config.playerDefensePerLevel) : 1f;
                float levelArmor = defPerLevel * Mathf.Max(0, level - 1);

                float talentArmor = Talents != null ? Talents.RetaliateArmor : 0f;

                float trinketArmor = Trinkets != null ? Trinkets.FlatDefense : 0f;

                return Mathf.Max(0f, baseArmor + levelArmor + bonusArmor + talentArmor + trinketArmor + RelicState.DefenseFlat);
            }
        }

        /// <summary>通用道具加成（商店购买的道具写这里）</summary>
        public PlayerTrinkets Trinkets { get; } = new PlayerTrinkets();

        /// <summary>暴击率：基础 + 道具 + 幸运折算（大纲 3.4）</summary>
        public float CritChance
        {
            get
            {
                float baseChance = config != null ? config.playerCritChance : 0.05f;

                float trinket = Trinkets != null ? Trinkets.CritChanceFlat : 0f;

                float luckBonus = Trinkets != null ? Trinkets.Luck * 0.005f : 0f;

                return Mathf.Clamp01(baseChance + trinket + luckBonus + RelicState.CritChanceFlat);
            }
        }

        /// <summary>暴击伤害倍率：基础 + 道具</summary>
        public float CritMultiplier
        {
            get
            {
                float baseMul = config != null ? config.playerCritMultiplier : 1.5f;

                return baseMul + (Trinkets != null ? Trinkets.CritDamageFlat : 0f) + RelicState.CritDamageFlat;
            }
        }

        /// <summary>攻速加成（道具）</summary>
        public float TrinketAttackSpeed => Trinkets != null ? Trinkets.AttackSpeedPct : 0f;

        /// <summary>冷却缩减（道具，上限 70%）</summary>
        public float TrinketCooldownReduction => Trinkets != null
            ? Mathf.Clamp(Trinkets.CooldownReductionPct, 0f, PlayerTrinkets.MaxCooldownReduction)
            : 0f;

        /// <summary>元素增伤（道具 + 天赋树，作用在元素附加与状态伤害上）</summary>
        public float ElementalDamageBonus
        {
            get
            {
                float trinket = Trinkets != null ? Trinkets.ElementalDamagePct : 0f;

                return Mathf.Max(0f, trinket + RelicState.ElementalPct);
            }
        }

        /// <summary>当前实时移动速度（米/秒），与移动结算保持唯一公式来源</summary>
        public float CurrentMoveSpeed
        {
            get
            {
                float baseSpeed = config != null ? config.playerMoveSpeed : DefaultContent.PlayerBaseSpeed;
                float movePct = (Trinkets != null ? Trinkets.MoveSpeedPct : 0f) + RelicState.MovePct;

                return baseSpeed * (1f + movePct) * ExtraMoveMultiplier * FitnessMods.PlayerSpeedMul;
            }
        }

        /// <summary>幸运</summary>
        public float Luck => Trinkets != null ? Trinkets.Luck : 0f;

        /// <summary>经验获取加成</summary>
        public float XpGainBonus => Trinkets != null ? Trinkets.XpGainPct : 0f;

        /// <summary>霜甲护盾（分支 4-2/4-3），没点天赋时是 null 或空盾</summary>
        public IceShield Shield => shield;

        private IceShield shield;

        /// <summary>天赋状态</summary>
        public TalentState Talents { get; private set; }

        // ════════════════════════════════════════════════════
        //  电球充能（雷电核心）
        // ════════════════════════════════════════════════════

        /// <summary>当前电球充能点数</summary>
        public int OrbCharge { get; private set; }

        /// <summary>下一次允许释放电球的时间</summary>
        private float nextOrbReleaseTime;

        /// <summary>
        /// 增加电球充能，满格自动发射。
        ///
        /// 【为什么充满还要判断 CD】
        ///  中后期击杀速度能让充能几秒就满；没有释放 CD 的话
        ///  电球会变成连续炮台。表里只给了 3-2 满级「释放 CD -0.3s」，
        ///  基础值没写，所以用 `orbReleaseCooldown`（默认 1.0s）。
        /// </summary>
        public void AddOrbCharge(int amount, TalentState talents)
        {
            if (dead || amount <= 0) return;

            if (talents == null) talents = Talents;

            if (talents == null || !talents.HasElectricCore) return;

            int max = talents.OrbChargeMax;

            OrbCharge += amount;

            if (OrbCharge < max) return;

            if (Time.time < nextOrbReleaseTime) return;

            OrbCharge = 0;

            nextOrbReleaseTime = Time.time + talents.OrbReleaseCooldown;

            int shots = 1 + talents.OrbExtraShots;

            ElectricSystem.FireOrb(shots, talents);
        }

        private float bonusAttack;
        private float bonusArmor;

        private Vector2 lastTrailPosition;
        private float nextNovaTime;

        // ════════════════════════════════════════════════════
        //  构建
        // ════════════════════════════════════════════════════

        /// <summary>
        /// 纯代码创建一个玩家。
        /// Bootstrap 调用，不需要场景里预先摆任何东西。
        /// </summary>
        public static PlayerController Create(GameConfig config, Transform parent, TalentTreeConfig talentTree = null)
        {
            var root = new GameObject("Player");
            root.transform.SetParent(parent, false);

            var player = root.AddComponent<PlayerController>();
            player.Build(config, talentTree);

            return player;
        }

        private void Build(GameConfig cfg, TalentTreeConfig talentTree)
        {
            config = cfg;

            // ══ 开局不带任何元素核心 ══
            //
            // 原先是直接把 talentTree（冰霜）塞给玩家，结果第一次升级
            // 只能强化已有核心，"选流派"这件事被跳过了。
            // 现在开局是空的：第一次升级必定弹出 3 个核心让玩家自己挑
            // （见 TalentPanel.BuildCandidates 的「起始核心」分支）。
            //
            // talentTree 参数保留但不再使用 —— 删掉会让所有调用点都要改，
            // 而它在"想恢复默认核心"时还有用（传进来就会装上）。
            Talents = new TalentState(null);
            TalentState.Current = Talents;

            // 特殊调试开关：明确要求开局带火焰核心时才装
            if (cfg != null && cfg.startWithFireCore)
            {
                var fire = GameBootstrap.Instance != null ? GameBootstrap.Instance.FireTalentTree : null;

                if (fire != null) Talents.AddTree(fire);
            }

            // 霜甲护盾：挂在玩家身上，跟着玩家走。
            // 没点 4-2 之前 Capacity 是 0，它自己不会显示任何东西。
            shield = IceShield.Create(this, transform);

            // ── 逻辑根节点：负责位置判定 ──
            // 本工程不用 Collider / Rigidbody，命中判定全部走距离计算。
            // 这样就完全绕开了「触发器要不要勾、层要不要配、Transform 同步没同步」
            // 这一整类静默失效的问题。

            // ── 表现子节点 ──
            // 有美术贴图就用贴图（保留原色），没有就用绿色方块占位。
            // 尺寸按玩家半径反算，美工不需要管 PPU。
            visualSr = SpriteFactory.CreateVisual(
                "Visual", transform, SpriteFactory.Square, PlayerColor, SortingOrder);

            hasCustomArt = cfg.playerSprite != null;

            ArtResolver.Apply(
                visualSr, cfg.playerSprite, SpriteFactory.Square, PlayerColor, SortingOrder);

            visual = visualSr.transform;

            if (hasCustomArt)
            {
                // 美术图：按「代表多少米」缩放，直径 = 半径 × 2
                ArtResolver.FitToSize(visualSr, Radius * 2f);
            }
            else
            {
                // 占位方块：原来的 0.85 倍，视觉上不至于顶满碰撞半径
                visual.localScale = Vector3.one * 0.85f;
            }

            // ── 生命上限：统一模型 ──
            //   maxHealth = (配置基础值 + 加算) × (1 + 百分比)
            // 所有来源（商店道具、升级奖励、天赋）都只往
            // flatMaxHealth / maxHealthPct 这两个变量里写，
            // 再统一重算，避免"谁先谁后"导致结果不同。
            baseMaxHealth = Mathf.Max(1f, cfg != null ? cfg.playerMaxHealth : 100f);
            flatMaxHealth = 0f;
            maxHealthPct = 0f;

            maxHealth = ComputeMaxHealth();
            health = maxHealth;

            level = 1;
            intoLevel = 0f;
            xpToNext = cfg.XpToNext(1) * LevelXpScale;
            dead = false;
        }

        private void Awake()
        {
            // Create() 里已经 Build 过了；这里是给「手动挂到场景」的用法兜底
            if (config == null)
            {
                config = GameBootstrap.Instance != null ? GameBootstrap.Instance.Config : null;
            }

            Instance = this;
        }

        private void Start()
        {
            SpawnRingFx.Play(Position, 1.2f);
        }

        private void StartLegacy()
        {
            // 在 Start 里广播初值：这时 HUD 的 Awake 已经订阅完了，
            // 否则「刚进游戏血量显示 0/0」要等第一次受伤才恢复。
            BroadcastAll();
        }

        private float phoenixHealthPct;

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (TalentState.Current == Talents) TalentState.Current = null;
        }

        // ════════════════════════════════════════════════════
        //  每帧
        // ════════════════════════════════════════════════════

        private void Update()
        {
            if (config == null || dead) return;

            HandleMovement();
            HandleBlink();
            TickTalentGround();
            TickPhoenix();
        }

        // ════════════════════════════════════════════════════
        //  凤凰流（火焰核心分支 4）
        // ════════════════════════════════════════════════════

        /// <summary>击杀燃烧敌人回血的冷却计时</summary>
        private float nextBurningKillHealTime;

        /// <summary>4-3 自燃的每秒结算累计</summary>
        private float burningStateDamageAccum;

        /// <summary>4-3 当前是否处于自燃状态</summary>
        public bool IsBurningState { get; private set; }

        /// <summary>
        /// 分支 4-2：击杀燃烧敌人时回血（由 EnemyAI.Die 调用）。
        /// 冷却由玩家侧持有，敌人不需要知道"我这次死能不能给他回血"。
        /// </summary>
        public void TryBurningKillHeal(float amount, float cooldown)
        {
            if (dead || amount <= 0f) return;

            if (Time.time < nextBurningKillHealTime) return;

            nextBurningKillHealTime = Time.time + Mathf.Max(0.1f, cooldown);

            Heal(amount);
        }

        /// <summary>
        /// 凤凰流每帧结算：
        ///   4-3 自燃：生命 >35% 时每秒掉 2 点，换攻速加成
        ///   4-4 生命上限：上限变为 150%/175%/200%，但当前生命不得超过 50%
        /// </summary>
        private void TickPhoenix()
        {
            var talents = Talents;

            if (talents == null || !talents.HasFireCore) return;

            // ── 4-3 自燃 ──
            if (talents.HasBurningState)
            {
                float ratio = maxHealth > 0f ? health / maxHealth : 0f;

                IsBurningState = ratio > 0.35f;

                if (IsBurningState && !talents.ImmuneToBurn && talents.BurningStateSelfDamage > 0f)
                {
                    burningStateDamageAccum += Time.deltaTime * talents.BurningStateSelfDamage;

                    if (burningStateDamageAccum >= 1f)
                    {
                        float tick = Mathf.Floor(burningStateDamageAccum);

                        burningStateDamageAccum -= tick;

                        // 自燃不会致死：这是"燃烧换输出"的代价，
                        // 如果能把玩家烧死，那这条天赋就成了自杀选项。
                        health = Mathf.Max(1f, health - tick);

                        GameEvents.RaiseHealthChanged(health, maxHealth);
                    }
                }
            }
            else
            {
                IsBurningState = false;
            }

            // ── 4-4 生命上限约束 ──
            if (talents.HasPhoenixCap)
            {
                // 涅槃把上限提升 50%/75%/100%，走百分比通道。
                // 以前是直接 maxHealth = config.playerMaxHealth × 倍率，
                // 会把这个数值以下所有加算加成（比如商店买的「最大生命+20」）全部抹掉，
                // 而且下一帧又会把加算拉回去，等于"买了加血道具再点涅槃就白买"。
                float wantedPct = talents.PhoenixHealthCap - 1f;

                if (!Mathf.Approximately(wantedPct, phoenixHealthPct))
                {
                    phoenixHealthPct = wantedPct;

                    RecomputeMaxHealth();
                }

                // 当前生命不得超过上限的 50%
                float cap = maxHealth * 0.5f;

                if (health > cap)
                {
                    health = cap;

                    GameEvents.RaiseHealthChanged(health, maxHealth);
                }
            }
        }

        /// <summary>4-1 / 4-3：当前攻击力倍率（低血增伤 + 自燃攻速折算）</summary>
        public float PhoenixDamageScale
        {
            get
            {
                var talents = Talents;

                if (talents == null || !talents.HasFireCore) return 1f;

                float scale = 1f;

                // 4-1：生命 ≤50% 时伤害 +10%/20%/30%
                float ratio = maxHealth > 0f ? health / maxHealth : 1f;

                if (ratio <= 0.5f) scale += talents.LowHealthDamageBonus;

                return scale;
            }
        }

        /// <summary>4-3：自燃状态下的攻速加成（折算成武器冷却缩短）</summary>
        public float BurningStateAttackSpeed =>
            IsBurningState && Talents != null ? Talents.BurningStateAttackSpeed : 0f;

        /// <summary>
        /// 分支 3 的两个「地面」效果：
        ///   3-2 霜径   —— 走一段距离就在脚下留一片冰霜地面
        ///   3-3 寒潮   —— 每 N 秒在角色周围降一片大范围冰霜地面
        ///
        /// 【为什么放在玩家身上而不是 GroundZone】
        ///  这两个效果的产生条件是「玩家在哪 / 走了多远」，
        ///  地面自己不知道玩家走过路过。让玩家负责"什么时候生成"，
        ///  GroundZone 只负责"生成之后怎么结算"，职责才不混。
        /// </summary>
        private void TickTalentGround()
        {
            var talents = Talents;

            if (talents == null) return;

            float now = Time.time;

            // ── 3-2 霜径 ──
            float trailDuration = talents.FrostTrailDuration;

            if (trailDuration > 0f)
            {
                Vector2 self = Position;

                // 每走 0.6 米留一片，避免每帧都生成把池抽干
                if ((self - lastTrailPosition).sqrMagnitude > 0.36f)
                {
                    lastTrailPosition = self;

                    FrostSystem.SpawnFrostGroundAt(self, 0.5f, trailDuration, talents.FrostTrailSlow);
                }
            }

            // ── 3-3 寒潮（新表：周期性减速光环）──
            float slowInterval = talents.SlowAuraInterval;

            if (slowInterval > 0f)
            {
                if (nextSlowAuraTime <= 0f) nextSlowAuraTime = now + slowInterval;
                else if (now >= nextSlowAuraTime)
                {
                    nextSlowAuraTime = now + slowInterval;

                    ApplyAura(
                        talents.SlowAuraRadius, talents.ColdSlow,
                        frost: true, silence: 0f, coldStacks: false);
                }
            }

            // ── 2-4 静默领域（新表：周期性沉默光环）──
            float silenceInterval = talents.SilenceAuraInterval;

            if (silenceInterval > 0f)
            {
                if (nextSilenceAuraTime <= 0f) nextSilenceAuraTime = now + silenceInterval;
                else if (now >= nextSilenceAuraTime)
                {
                    nextSilenceAuraTime = now + silenceInterval;

                    ApplyAura(
                        talents.SilenceAuraRadius, 0f,
                        frost: false, silence: talents.SilenceAuraDuration, coldStacks: false);
                }
            }
        }

        private float nextSlowAuraTime;
        private float nextSilenceAuraTime;

        /// <summary>
        /// 范围光环：对周围敌人施加减速 / 沉默 / 寒冷。
        /// 复用同一个遍历，避免三处各写一遍。
        /// </summary>
        private void ApplyAura(float radius, float slow, bool frost, float silence, bool coldStacks)
        {
            if (radius <= 0f) return;

            var buffer = auraBuffer;

            EnemyAI.CollectInRadius(Position, radius, buffer);

            if (buffer.Count == 0) return;

            for (int i = 0; i < buffer.Count; i++)
            {
                var e = buffer[i];

                if (e == null || !e.IsAlive) continue;

                if (slow > 0f) FrostSystem.ApplySlow(e, slow, 0.6f);

                if (silence > 0f) FrostSystem.ApplySilence(e, silence);

                if (coldStacks) FrostSystem.AddCold(e, 1, true);
            }

            // 视觉占位：一圈淡色环，玩家能看出光环在跳
            if (silence > 0f) Vfx.SilenceRing(Position, radius);
            else Vfx.SlowRing(Position, radius);
        }

        private readonly System.Collections.Generic.List<EnemyAI> auraBuffer =
            new System.Collections.Generic.List<EnemyAI>(64);

        private void HandleMovement()
        {
            float x = 0f;
            float y = 0f;

            // 用 KeyCode 而不是 Input.GetAxis("Horizontal")：
            // 不依赖 InputManager 里有没有配好轴，新工程开箱就能跑。
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) x -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) x += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) y -= 1f;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) y += 1f;

            Vector2 dir;
            float moveScale = 1f;

            if (x != 0f || y != 0f)
            {
                dir = new Vector2(x, y).normalized;
            }
            else
            {
                Vector2 joy = VirtualJoystick.MoveVector;
                float mag = joy.magnitude;
                if (mag <= 0.001f) return;

                dir = joy / mag;
                moveScale = Mathf.Clamp01(mag);
            }

            // 大纲 1.4：实际移速 = 基础移速 × (1 + 移速加成) × 跑道移速 × 体测移速
            float speed = config.playerMoveSpeed * (1f + (Trinkets != null ? Trinkets.MoveSpeedPct : 0f) + RelicState.MovePct)
                * ExtraMoveMultiplier * FitnessMods.PlayerSpeedMul;

            Vector2 current = transform.position;

            // 体测：立定跳远 —— 不连续走，按固定节奏朝输入方向跳一段
            if (FitnessMods.Teleport)
            {
                hopTimer -= Time.deltaTime;

                if (hopTimer > 0f) return;

                hopTimer = 0.28f;

                Vector2 hopTo = current + dir * (speed * 0.28f);

                if (MapManager.IsWalkable(hopTo, Radius)) transform.position = hopTo;

                return;
            }

            Vector2 delta = dir * (speed * moveScale) * Time.deltaTime;
            Vector2 next = current + delta;

            float radius = Radius;

            // 地图碰撞：只用数学判定，不经过物理系统。
            // 全通过就正常走；否则拆成单轴滑动（先 X 后 Y），
            // 这样贴着墙斜走时不会被整块粘住，而是顺着墙滑过去。
            if (MapManager.IsWalkable(next, radius))
            {
                transform.position = next;
                return;
            }

            Vector2 slideX = new Vector2(next.x, current.y);

            if (MapManager.IsWalkable(slideX, radius))
            {
                transform.position = slideX;
                return;
            }

            Vector2 slideY = new Vector2(current.x, next.y);

            if (MapManager.IsWalkable(slideY, radius))
            {
                transform.position = slideY;
            }

            // 两个单轴方向都不行：留在原地（挤在墙角）
        }

        /// <summary>受伤后的无敌时间：让当前可见渲染器（Body 或 Visual）闪烁</summary>
        private void HandleBlink()
        {
            var avatar = GetComponent<PlayerAvatar>();
            var activeSr = (avatar != null && avatar.BodyRenderer != null) ? avatar.BodyRenderer : visualSr;

            if (activeSr == null) return;

            bool useWhite = (avatar != null && avatar.BodyRenderer != null) || hasCustomArt;
            Color baseTint = useWhite ? Color.white : PlayerColor;

            if (Time.time < invulnerableUntil)
            {
                float a = Mathf.PingPong(Time.time * 12f, 1f) * 0.55f + 0.45f;
                var c = baseTint;
                c.a = a;
                activeSr.color = c;
            }
            else if (activeSr.color.a < 1f || activeSr.color != baseTint)
            {
                activeSr.color = baseTint;
            }
        }

        // ════════════════════════════════════════════════════
        //  受伤
        // ════════════════════════════════════════════════════

        /// <summary>最近一次致命伤来自谁（用于结束界面显示）。</summary>
        public string LastKillerName { get; private set; } = "未知的敌人";

        public void TakeDamage(in DamageInfo info)
        {
            if (dead) return;

            // 通关后彻底免伤。理由：胜利那一刻地上可能还留着毒潭、
            // 空中还有敌弹，如果继续结算，玩家会在"通关"横幅底下被扣血打死，
            // 然后胜利横幅被死亡横幅顶掉 —— 赢了却显示你死了。
            if (Invincible) return;

            if (Time.time < invulnerableUntil) return;

            // 玩家只有护甲，没有抗性表：走同一条防御力曲线
            // 分支 4-1 满级额外给护甲
            float armor = Armor;

            float damage = DamageCalculator.AgainstPlayer(info.Amount, armor);

            if (damage <= 0f) return;

            Sfx.Play(Sfx.Hurt, 0.7f, 0.08f);

            invulnerableUntil = Time.time + (config != null ? config.invulnerableDuration : 0.5f);

            // ── 分支 4-2 / 4-3：护盾先吃伤害 ──
            // 护盾只吸「已经过护甲减免」的最终伤害，而不是原始伤害。
            // 否则护甲和护盾会互相放大，一件 10 护甲 + 30 护盾就能挡住几百点。
            if (shield != null)
            {
                float absorbed = shield.Absorb(damage);

                damage -= absorbed;
            }

            // ── 分支 4-1：被击中时反击寒冷的来源 ──
            // 放在扣血之前做：即使这一下把玩家打死了也该触发（观感一致）
            Retaliate(info.Source);

            // 护盾全吃掉了就不掉血，也不触发无敌帧之外的逻辑
            if (damage <= 0f)
            {
                GameEvents.RaiseHealthChanged(Mathf.Max(0f, health), maxHealth);

                return;
            }

            health -= damage;

            GameEvents.RaiseHealthChanged(Mathf.Max(0f, health), maxHealth);

            if (info.Source != null)
            {
                var who = info.Source.GetComponentInParent<EnemyAI>();

                if (who != null && !string.IsNullOrEmpty(who.DisplayName)) LastKillerName = who.DisplayName;
            }

            if (health <= 0f)
            {
                health = 0f;
                Die();
            }
        }

        /// <summary>分支 4-1：被击中时给攻击者上寒冷</summary>
        private void Retaliate(GameObject source)
        {
            if (source == null || Talents == null) return;

            int stacks = Talents.RetaliateColdStacks;

            if (stacks <= 0) return;

            // 伤害来源可能是敌人本体、敌弹、地刺。敌弹/地刺身上没有 EnemyAI，
            // 这时退回「找最近的敌人」—— 总比完全不触发强。
            var attacker = source.GetComponentInParent<EnemyAI>();

            if (attacker == null || !attacker.IsAlive)
            {
                attacker = FindNearestEnemy();

                if (attacker == null) return;
            }

            FrostSystem.AddCold(attacker, stacks, true);
        }

        private EnemyAI FindNearestEnemy()
        {
            var list = EnemyAI.Active;

            EnemyAI best = null;

            float bestSqr = float.MaxValue;

            Vector2 self = Position;

            // 只反击贴近的：范围给 4 米，远处放冷枪的不该被冻
            const float RetaliateRange = 4f;

            float limit = RetaliateRange * RetaliateRange;

            for (int i = 0; i < list.Count; i++)
            {
                var enemy = list[i];

                if (enemy == null || !enemy.IsAlive) continue;

                float sqr = (enemy.Position - self).sqrMagnitude;

                if (sqr >= limit || sqr >= bestSqr) continue;

                bestSqr = sqr;
                best = enemy;
            }

            return best;
        }

        private void Die()
        {
            if (dead) return;

            dead = true;

            if (visualSr != null)
            {
                var c = PlayerColor;
                c.a = 0.25f;
                visualSr.color = c;
            }

            var spawnerForDeath = EnemySpawner.Instance;

            EndOverlay.ShowDeath(
                LastKillerName,
                spawnerForDeath != null ? spawnerForDeath.Elapsed : 0f,
                spawnerForDeath != null ? spawnerForDeath.Kills : 0);

            GameEvents.RaisePlayerDied();
        }

        // ════════════════════════════════════════════════════
        //  经验 / 升级
        // ════════════════════════════════════════════════════

        /// <summary>每次升级回复的最大生命比例</summary>
        public const float LevelUpHealRatio = 0.10f;

        /// <summary>调试用：直接改等级（不触发升级面板，也不会卡死）。</summary>
        public void DebugSetLevel(int target)
        {
            level = Mathf.Max(1, target);

            xpToNext = (config != null ? config.XpToNext(level) : 10f * level) * LevelXpScale;

            // 顺便把最大生命 / 攻击力 / 防御成长带来的变化刷新一下（血量也回满，方便截图）
            RecomputeMaxHealth();
            HealToFull();
        }

        public void AddExperience(float amount)
        {
            if (dead || amount <= 0f) return;

            intoLevel += amount * (1f + XpGainBonus);

            // 用 while：一次吃到大量经验时可以连升多级
            while (intoLevel >= xpToNext)
            {
                intoLevel -= xpToNext;

                level++;
                xpToNext = (config != null ? config.XpToNext(level) : xpToNext * 1.35f) * LevelXpScale;

                // 先刷新等级带来的最大生命成长（增量会同步补到当前血量），再按新上限回 10% 血
                RecomputeMaxHealth();

                // 升级回复 10% 最大生命。
                // 放在 RaiseLevelUp 之前：三选一会把 timeScale 设成 0，
                // 之后再有回血就显得像"面板关掉才生效"，观感不对。
                Heal(maxHealth * LevelUpHealRatio);

                GameEvents.RaiseLevelUp(level, intoLevel, xpToNext);
            }

            GameEvents.RaiseExperienceChanged(intoLevel, level, xpToNext);
        }

        /// <summary>
        /// 生命上限的统一公式。
        ///
        ///   maxHealth = (基础值 + 加算) × (1 + 百分比)
        ///
        /// 【为什么加法在乘法里面】
        ///  商店表里有「最大生命+25，最大生命−10%」这种同一件道具里
        ///  一正一负的组合。先加算再乘百分比，
        ///  结果就是 (100+25)×0.9 = 112.5，两行都生效、可解释。
        ///  如果反过来先乘后加，就是 100×0.9+25 = 115，
        ///  玩家算不出来，也没法预测买下一件会是多少。
        /// </summary>
        private float ComputeMaxHealth()
        {
            float hpPerLevel = config != null ? Mathf.Max(0f, config.playerMaxHealthPerLevel) : 2f;
            float levelHealth = hpPerLevel * Mathf.Max(0, level - 1);

            float flat = flatMaxHealth + levelHealth;

            // 道具的加算与百分比也参与（Trinkets 是道具累计值）
            if (Trinkets != null) flat += Trinkets.FlatMaxHealth;

            float pct = maxHealthPct + phoenixHealthPct;

            if (Trinkets != null) pct += Trinkets.MaxHealthPct;

            return Mathf.Max(1f, (baseMaxHealth + flat) * (1f + pct));
        }

        /// <summary>
        /// 重算生命上限。变化时按比例保留当前血量百分比 ——
        /// 否则买了「最大生命+15%」，血条上限涨了但当前血不动，
        /// 玩家会觉得"加了血反而更容易死"。
        /// </summary>
        private void RecomputeMaxHealth(bool healDelta = true)
        {
            float before = maxHealth;

            float after = ComputeMaxHealth();

            if (Mathf.Approximately(before, after)) return;

            maxHealth = after;

            if (healDelta && after > before)
            {
                // 上限增加的部分直接补成当前血量（等同于"加了就回血"）
                health = Mathf.Min(after, health + (after - before));
            }

            health = Mathf.Clamp(health, 0f, maxHealth);

            GameEvents.RaiseHealthChanged(health, maxHealth);
        }

        /// <summary>加算生命上限（商店道具、升级奖励）。amount 可以是负数。</summary>
        public void AddMaxHealth(float amount, bool healToFull)
        {
            if (Mathf.Abs(amount) < 0.0001f) return;

            flatMaxHealth += amount;

            RecomputeMaxHealth();

            if (healToFull) health = maxHealth;

            GameEvents.RaiseHealthChanged(health, maxHealth);
        }

        /// <summary>
        /// 百分比生命上限（0.15 = +15%）。amount 可以是负数。
        ///
        /// 凤凰 4-4「涅槃」用的是这个入口，
        /// 而不是直接覆盖 maxHealth —— 覆盖会把之前所有加算加成抹掉。
        /// </summary>
        public void AddMaxHealthPct(float amount)
        {
            if (Mathf.Abs(amount) < 0.0001f) return;

            maxHealthPct += amount;

            RecomputeMaxHealth();
        }

        /// <summary>回血（天赋 4-4 击杀冻结敌人回复生命用）</summary>
        public void HealToFull()
        {
            Heal(maxHealth);
        }

        public void Heal(float amount)
        {
            if (amount <= 0f || dead) return;

            float before = health;

            health = Mathf.Min(maxHealth, health + amount);

            if (health > before) GameEvents.RaiseHealthChanged(health, maxHealth);
        }

        /// <summary>永久攻击力加成（天赋用）</summary>
        public void AddAttackPower(float amount)
        {
            if (amount <= 0f) return;

            bonusAttack += amount;
        }

        /// <summary>永久护甲加成（天赋用）</summary>
        public void AddArmor(float amount)
        {
            if (amount <= 0f) return;

            bonusArmor += amount;
        }

        /// <summary>
        /// 应用一件通用道具（商店购买后调用）。
        ///
        /// 返回 false 表示这件道具的数值还没填 ——
        /// 这种「占位道具」不应该悄悄算作已生效，
        /// 否则玩家花了钱却什么都没变，还查不出原因。
        /// </summary>
        public bool ApplyTrinket(TrinketStat stat, float amount)
        {
            if (Trinkets == null) return false;

            bool applied = Trinkets.Apply(stat, amount);

            if (!applied) return false;

            // 生命上限走统一重算（加算/百分比都可能变）
            if (stat == TrinketStat.MaxHealth || stat == TrinketStat.MaxHealthPct)
            {
                RecomputeMaxHealth();
            }

            GameEvents.RaiseHealthChanged(health, maxHealth);

            return true;
        }

        /// <summary>
        /// 应用一整件道具（可能含多条属性：一正一负的组合很常见）。
        ///
        /// 返回「实际生效的条数」；0 表示这件道具的数值还没填，
        /// 商店据此拒绝购买且不扣钱。
        /// </summary>


        /// <summary>
        /// 攻击命中时的道具触发（B_002「攻击敌人时 33% 概率回复 1 点生命」）。
        /// 由 EnemyAI.TakeDamage 在「玩家造成、且不是持续伤害」时调用。
        /// </summary>
        public void OnPlayerHitEnemy()
        {
            if (dead || Trinkets == null) return;

            float chance = Trinkets.HealChanceOnHit;

            if (chance <= 0f) return;

            if (Random.value > chance) return;

            Heal(1f);
        }

        /// <summary>击杀敌人时额外获得的经验（B_006「击杀敌人额外获得 2 经验」）</summary>
        public int BonusXpPerKill => Trinkets != null
            ? Mathf.Max(0, Mathf.RoundToInt(Trinkets.BonusXpPerKill))
            : 0;

        /// <summary>物理增伤（道具）</summary>
        public float PhysicalDamageBonus => Trinkets != null ? Trinkets.PhysicalDamagePct : 0f;

        /// <summary>状态触发加成（道具）</summary>
        public float StatusTriggerBonus => Trinkets != null ? Trinkets.StatusTriggerPct : 0f;

        /// <summary>拾取范围倍率</summary>
        public float PickupRadiusScale => 1f + (Trinkets != null ? Trinkets.PickupRadiusPct : 0f);

        /// <summary>把当前状态整体广播一次（HUD 初始化用）</summary>
        public void BroadcastAll()
        {
            GameEvents.RaiseHealthChanged(health, maxHealth);
            GameEvents.RaiseExperienceChanged(intoLevel, level, xpToNext);
        }
    }
}
