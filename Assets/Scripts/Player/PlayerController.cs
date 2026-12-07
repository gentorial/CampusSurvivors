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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            ExtraMoveMultiplier = 1f;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void BindLifecycle() => RunLifecycle.RegisterReset(ResetStatic);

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
                talentArmor += phoenix.LowHealthArmor(health, maxHealth, Talents);

                float trinketArmor = Trinkets != null ? Trinkets.FlatDefense : 0f;

                return Mathf.Max(0f, baseArmor + levelArmor + bonusArmor + talentArmor + trinketArmor + RelicState.DefenseFlat);
            }
        }

        /// <summary>通用道具加成（商店购买的道具写这里）</summary>
        public PlayerTrinkets Trinkets { get; } = new PlayerTrinkets();

        /// <summary>基础暴击率（供背包面板展示差值，统一由 PlayerController 暴露）</summary>
        public float BaseCritChance => config != null ? config.playerCritChance : 0.05f;

        /// <summary>基础暴击倍率（供背包面板展示差值，统一由 PlayerController 暴露）</summary>
        public float BaseCritMultiplier => config != null ? config.playerCritMultiplier : 1.5f;

        /// <summary>暴击率：基础 + 道具 + 幸运折算（大纲 3.4）</summary>
        public float CritChance
        {
            get
            {
                float baseChance = BaseCritChance;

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

        /// <summary>当前临时移速加成比例（如水渍加速），过期自动归零</summary>
        public float ActiveMoveSpeedBoost => tempMoveSpeedBonus.Active(Time.time);

        /// <summary>施加临时移速加成（取最大值并刷新持续时间，不叠加溢出）</summary>
        public void ApplyMoveSpeedBoost(float bonusPct, float duration)
        {
            tempMoveSpeedBonus.ApplyMax(bonusPct, duration, Time.time);
        }

        /// <summary>当前实时移动速度（米/秒），与移动结算保持唯一公式来源</summary>
        public float CurrentMoveSpeed
        {
            get
            {
                float baseSpeed = config != null ? config.playerMoveSpeed : DefaultContent.PlayerBaseSpeed;
                float movePct = (Trinkets != null ? Trinkets.MoveSpeedPct : 0f)
                    + RelicState.MovePct
                    + tempMoveSpeedBonus.Active(Time.time);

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
        //  电球充能（状态机归属 ElectricSystem，此处保留 1 行转发兼容）
        // ════════════════════════════════════════════════════

        /// <summary>当前电球充能点数</summary>
        public int OrbCharge => ElectricSystem.OrbCharge;

        /// <summary>增加电球充能（转发至 ElectricSystem）</summary>
        public void AddOrbCharge(int amount, TalentState talents)
            => ElectricSystem.AddOrbCharge(amount, talents);

        private float bonusAttack;
        private float bonusArmor;
        private TimedMaxStat tempMoveSpeedBonus;

        private readonly PhoenixState phoenix = new PhoenixState();
        private PlayerAvatar cachedAvatar;
        private bool avatarResolved;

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
            tempMoveSpeedBonus.Reset();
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
            cachedAvatar = GetComponent<PlayerAvatar>();
            avatarResolved = true;
            SpawnRingFx.Play(Position, 1.2f);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (TalentState.Current == Talents) TalentState.Current = null;
            Talents?.Dispose();
        }

        // ════════════════════════════════════════════════════
        //  每帧
        // ════════════════════════════════════════════════════

        private void Update()
        {
            if (config == null || dead) return;

            HandleMovement();
            HandleBlink();
            FrostSystem.TickPlayerAuras(this);
            TickPhoenix();
        }

        // ════════════════════════════════════════════════════
        //  击杀回血与凤凰流（火焰分支 5 / 霜甲分支 5）
        // ════════════════════════════════════════════════════

        /// <summary>击杀燃烧敌人回血的冷却计时</summary>
        private float nextBurningKillHealTime;

        /// <summary>击杀冻结敌人回血的冷却计时</summary>
        private float nextFrozenKillHealTime;

        /// <summary>火 5-3 当前是否处于自燃状态</summary>
        public bool IsBurningState => phoenix.IsBurningState;

        /// <summary>击杀燃烧敌人时回血（火 5-2，由 ElementalCombat.OnEnemyDied 调用）。</summary>
        public void TryBurningKillHeal(float amount, float cooldown)
        {
            TryTimedHeal(ref nextBurningKillHealTime, amount, cooldown);
        }

        /// <summary>击杀冻结敌人时回血（霜甲分支 5-4，由 ElementalCombat.OnEnemyDied 调用）。</summary>
        public void TryFrozenKillHeal(float amount, float cooldown)
        {
            TryTimedHeal(ref nextFrozenKillHealTime, amount, cooldown);
        }

        private void TryTimedHeal(ref float nextAllowedTime, float amount, float cooldown)
        {
            if (dead || amount <= 0f) return;

            if (Time.time < nextAllowedTime) return;

            nextAllowedTime = Time.time + Mathf.Max(0.1f, cooldown);

            Heal(amount);
        }

        private void TickPhoenix()
        {
            phoenix.Tick(
                Talents, Time.deltaTime, ref health, maxHealth,
                out bool recomputeMax, out bool healthChanged);

            if (recomputeMax) RecomputeMaxHealth();

            if (Talents != null && Talents.HasPhoenixCap)
            {
                float cap = EffectiveHealthCeiling;
                if (health > cap)
                {
                    health = cap;
                    healthChanged = true;
                }
            }

            if (healthChanged) GameEvents.RaiseHealthChanged(health, maxHealth);
        }

        /// <summary>火 5-1：低血增伤倍率（生命 ≤50% 时生效）</summary>
        public float PhoenixDamageScale => phoenix.DamageScale(health, maxHealth, Talents);

        /// <summary>火 5-3：自燃状态下的攻速加成（折算成武器冷却缩短）</summary>
        public float BurningStateAttackSpeed => phoenix.BurningStateAttackSpeed(Talents);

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

            // 唯一移速公式来源：CurrentMoveSpeed
            float speed = CurrentMoveSpeed;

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
            Vector2 moved = MapManager.Instance != null
                ? MapManager.Instance.MoveWithSlide(current, delta, Radius)
                : current + delta;

            transform.position = new Vector3(moved.x, moved.y, 0f);
        }

        /// <summary>受伤后的无敌时间：让当前可见渲染器（Body 或 Visual）闪烁</summary>
        private void HandleBlink()
        {
            if (!avatarResolved)
            {
                cachedAvatar = GetComponent<PlayerAvatar>();
                avatarResolved = true;
            }

            var activeSr = (cachedAvatar != null && cachedAvatar.BodyRenderer != null)
                ? cachedAvatar.BodyRenderer
                : visualSr;

            if (activeSr == null) return;

            bool useWhite = (cachedAvatar != null && cachedAvatar.BodyRenderer != null) || hasCustomArt;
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
            float incomingAmount = info.IsEnvironment
                ? info.Amount
                : info.Amount * RunDirector.EndlessDamageScale;

            float damage = DamageCalculator.AgainstPlayer(incomingAmount, armor);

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

            // ── 霜甲分支 5-1：被击中时反击寒冷（即使本击致死也要触发）──
            FrostSystem.Retaliate(this, info.Source);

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
            var director = RunDirector.Instance;
            int kills = spawnerForDeath != null ? spawnerForDeath.Kills : 0;

            if (RunDirector.IsEndlessMode && director != null)
            {
                EndOverlay.ShowEndlessDeath(
                    LastKillerName,
                    director.EndlessWave,
                    director.TotalElapsed,
                    director.EndlessElapsed,
                    kills,
                    director.EndlessBossKills);
            }
            else
            {
                EndOverlay.ShowDeath(
                    LastKillerName,
                    spawnerForDeath != null ? spawnerForDeath.Elapsed : 0f,
                    kills);
            }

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

            float pct = maxHealthPct;

            if (Trinkets != null) pct += Trinkets.MaxHealthPct;

            // 凤凰涅槃独立乘算，避免叠高百分比生命后锁 50% 反而倒扣有效血量
            float phoenixScale = 1f + phoenix.HealthPctBonus;

            return Mathf.Max(1f, (baseMaxHealth + flat) * (1f + pct) * phoenixScale);
        }

        /// <summary>当前允许到达的生命上限（凤凰涅槃激活时锁定在 50%）</summary>
        private float EffectiveHealthCeiling => phoenix.EffectiveHealthCeiling(maxHealth, Talents);

        private void RecomputeMaxHealth(bool healDelta = true)
        {
            float before = maxHealth;

            float after = ComputeMaxHealth();

            if (Mathf.Approximately(before, after)) return;

            maxHealth = after;

            if (healDelta && after > before)
            {
                // 上限增加的部分直接补成当前血量（等同于"加了就回血"）
                health = Mathf.Min(EffectiveHealthCeiling, health + (after - before));
            }

            health = Mathf.Clamp(health, 0f, EffectiveHealthCeiling);

            GameEvents.RaiseHealthChanged(health, maxHealth);
        }

        /// <summary>加算生命上限（商店道具、升级奖励）。amount 可以是负数。</summary>
        public void AddMaxHealth(float amount, bool healToFull)
        {
            if (Mathf.Abs(amount) < 0.0001f) return;

            flatMaxHealth += amount;

            RecomputeMaxHealth();

            if (healToFull) health = EffectiveHealthCeiling;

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

            health = Mathf.Min(EffectiveHealthCeiling, health + amount);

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
