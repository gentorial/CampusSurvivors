using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 敌人：追击 / 围绕 / 游荡，带状态效果与数据驱动技能。
    ///
    /// ════════════════════════════════════════════════════════════
    /// 【为什么用静态 Active 列表而不是物理查询】
    ///  武器索敌、拾取判定、接触伤害、范围技能全部靠这个列表遍历。
    ///  · 不需要 Collider / Rigidbody / Layer / Tag —— 这些配置一旦漏了
    ///    就是静默失效（上一版项目就是死在 Tag 没定义上）
    ///  · 不会因为 Transform 没同步到物理世界而"贴脸打不中"
    ///  · 数量级只有几十到一百，遍历完全够用
    ///
    /// 【为什么状态和技能都留在这一个类里】
    ///  技能要读状态（被沉默就不能放技能、被冻结就僵直），
    ///  状态又要触发技能（冻结结束 → 冰爆/扩散）。
    ///  拆成两个组件会变成互相 GetComponent 的意大利面。
    ///  用一个类 + region 划边界，反而更清楚。
    /// ════════════════════════════════════════════════════════════
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnemyAI : MonoBehaviour, IDamageable, IPoolable
    {
        /// <summary>当前场上所有活着的敌人。武器/拾取器只读它。</summary>
        public static readonly List<EnemyAI> Active = new List<EnemyAI>(128);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            Active.Clear();
            HasPendingPosition = false;
            PendingSpawnPosition = Vector2.zero;
        }

        /// <summary>将当前活跃敌人安全快照到目标列表，供伤害/范围循环遍历时避免集合修改异常。</summary>
        public static void SnapshotActive(List<EnemyAI> dst)
        {
            if (dst == null) return;

            dst.Clear();
            dst.AddRange(Active);
        }

        public bool IsFrozen => Status.IsFrozen(Time.time);
        public bool IsSilenced => Status.IsSilenced(Time.time);

        private const int SortingOrder = 200;

        // ── 配置 ──
        private EnemyConfig config;

        public EnemyConfig Config => config;

        /// <summary>状态：寒冷/冻结/沉默/破甲/减速</summary>
        public EnemyStatus Status { get; } = new EnemyStatus();

        // ── 运行时 ──
        private SpriteRenderer visualSr;
        private Vector3 visualBaseScale = Vector3.one;

        // 水鸟脚下的水波纹 / 飞行单位的抬升
        private SpriteRenderer ripple;
        private float ripplePhase;

        // 序列帧（有 Enemy_<id>_0..3.png 才启用）
        private Sprite[] animFrames;
        private float animTimer;
        private int animIndex;
        private Transform visual;

        private float health;
        private bool alive;

        /// <summary>
        /// 正在执行死亡流程。
        ///
        /// 【为什么还需要它】
        ///  为了跑通死亡技能，`alive` 必须保持 true 直到技能执行完，
        ///  于是 `if (!alive) return;` 这道防重入就失效了。
        ///  如果死亡技能（比如毒潭）反过来又对本体造成伤害，
        ///  Die 会被再调一次 → 重复召唤、重复掉经验。
        ///  所以用独立的 dying 标记挡住重入。
        /// </summary>
        private bool dying;

        private EnemySpawner owner;

        private float contactCooldownUntil;
        private float flashTimer;
        private Color baseColor;

        /// <summary>本实例用的是美术贴图（false = 纯色占位）</summary>
        private bool hasCustomArt;

        /// <summary>前摇预警：颜色 / 起止时间</summary>
        private Color telegraphColor;

        private float telegraphStart;

        private float telegraphEnd;

        /// <summary>技能日志计数（让日志不重复，避免 Console 折叠）</summary>
        private int skillLogCount;

        private Vector2 knockVelocity;
        private float hopTimer;
        private float buffSpeed = 1f;
        private float buffPower = 1f;
        private float buffUntil;
        private float maxHealthScale = 1f;
        private bool hasShadowDefaults;
        private Vector3 shadowDefaultScale;
        private Vector3 shadowDefaultPos;
        private Color shadowDefaultColor;
        private Vector2 wanderDir;
        private float wanderTimer;

        /// <summary>
        /// 取出后激活时要立刻应用的位置。
        /// 由 EnemySpawner 在 Get() **之前**设定 —— 因为 Get 内部会 SetActive(true)，
        /// 对象在那一刻就已经"活"了，位置必须提前准备好，不能等 Get 之后再设。
        /// </summary>
        public static Vector2 PendingSpawnPosition;

        /// <summary>是否有待应用的位置</summary>
        public static bool HasPendingPosition;

        private float stunUntil;

        /// <summary>
        /// 打断（电球用）：让敌人短暂僵直。
        ///
        /// 【和 stunUntil 的关系】
        ///  stunUntil 是技能前摇/后摇用的内部僵直；
        ///  打断是外部施加的控制，两者共用同一个字段但来源不同。
        ///  取 max 保证不会因为一次短打断把长时间前摇缩短。
        /// </summary>
        public void ApplyInterrupt(float duration)
        {
            if (!alive || dying || duration <= 0f) return;

            pendingSkill = null;
            telegraphEnd = 0f;
            dashUntil = 0f;

            float until = Time.time + duration;

            if (until > stunUntil) stunUntil = until;
        }
        private float skillCooldownUntil;

        private SkillConfig pendingSkill;
        private float pendingExecuteTime;

        private Vector2 dashDir;
        private float dashUntil;
        private float dashSpeed;

        private float nextCullCheck;
        private int stuckUnwalkableTicks;

        private static readonly List<EnemyAI> radiusBuffer = new List<EnemyAI>(64);

        // ════════════════════════════════════════════════════
        //  对外属性
        // ════════════════════════════════════════════════════

        public bool IsAlive => alive;

        /// <summary>受到伤害的倍率（狂野足球「常态」0.3、「进球」1.5）。</summary>
        public float IncomingDamageScale = 1f;

        /// <summary>眩晕：不移动、不放技能。</summary>
        public bool Stunned;

        /// <summary>这只敌人的档位（普通/精英/BOSS）。</summary>
        public EnemyRank Rank => config != null ? config.rank : EnemyRank.Normal;

        public Transform Transform => transform;

        public Vector2 Position => transform.position;

        public float Health => health;

        public float MaxHealth => (config != null ? config.SafeHealth : 1f) * maxHealthScale;

        public float HealthRatio => Mathf.Clamp01(health / Mathf.Max(1f, MaxHealth));

        /// <summary>按比例缩放最大生命与当前生命（套娃召唤衰减用）。</summary>
        public void ApplyHealthScale(float scale)
        {
            maxHealthScale = Mathf.Max(0.1f, scale);
            health = MaxHealth;
        }

        /// <summary>复活：把血量拉回指定比例并重新活过来（食堂小怪用）。</summary>
        public void ReviveWithPercent(float percent)
        {
            health = Mathf.Max(1f, MaxHealth * Mathf.Clamp01(percent));

            alive = true;
            dying = false;

            if (!Active.Contains(this)) Active.Add(this);

            // 恢复可视：把贴图透明度拉回来（死亡时可能被淡过）
            if (visualSr != null)
            {
                var c = visualSr.color;
                c.a = 1f;
                visualSr.color = c;
            }
        }

        public string DisplayName => config != null ? config.displayName : name;

        /// <summary>无敌（第一章"复习"BOSS 用）。</summary>
        public bool Invulnerable;

        /// <summary>锁血下限（>0 时单次伤害不会将血量压穿该阈值，用于多阶段 BOSS 防秒杀）。</summary>
        public float MinHealthFloor;

        /// <summary>是不是第一章的复习 BOSS。</summary>
        public bool IsReviewBoss;

        /// <summary>按百分比扣血，无视护甲/抗性（复习 BOSS 靠击杀计数掉血）。</summary>
        public void ApplyPercentDamage(float percent)
        {
            if (!alive || dying || percent <= 0f) return;

            health -= MaxHealth * (percent / 100f);

            FxKit.Hit(Position, Color.white, 0.9f);

            if (health <= 0f)
            {
                health = 0f;

                Die();
            }
        }

        /// <summary>碰撞半径（米）</summary>
        public float Radius => config != null ? config.SafeSize * 0.5f : 0.5f;

        // ════════════════════════════════════════════════════
        //  创建 / 池
        // ════════════════════════════════════════════════════

        public static EnemyAI CreateEmpty(Transform parent)
        {
            var go = new GameObject("Enemy");
            go.transform.SetParent(parent, false);

            var enemy = go.AddComponent<EnemyAI>();

            enemy.visualSr = SpriteFactory.CreateVisual(
                "Visual", go.transform, SpriteFactory.Circle,
                new Color(0.9f, 0.3f, 0.3f, 1f), SortingOrder);

            enemy.visual = enemy.visualSr != null ? enemy.visualSr.transform : go.transform;

            // 2.5D：敌人也按 Y 排序 + 贴地阴影，斜俯视下重叠才分得清前后
            YSort2D.Ensure(go, 0, 0.4f, true);

            return enemy;
        }

        /// <summary>把半径内的敌人收进列表（复用外部 List，零分配）</summary>
        public static void CollectInRadius(Vector2 center, float radius, List<EnemyAI> into)
        {
            if (into == null) return;

            into.Clear();

            float sqr = radius * radius;

            for (int i = 0; i < Active.Count; i++)
            {
                var e = Active[i];

                if (e == null || !e.alive) continue;

                if ((e.Position - center).sqrMagnitude <= sqr) into.Add(e);
            }
        }

        public void Spawn(EnemyConfig cfg, Vector2 position, EnemySpawner spawner)
        {
            config = cfg;
            owner = spawner;

            transform.position = new Vector3(position.x, position.y, 0f);
            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one;

            maxHealthScale = 1f;
            health = MaxHealth;
            alive = true;
            dying = false;

            Status.Reset();

            knockVelocity = Vector2.zero;
            stuckUnwalkableTicks = 0;
            hopTimer = 0f;
            buffSpeed = 1f;
            buffPower = 1f;
            buffUntil = 0f;
            wanderDir = Vector2.zero;
            wanderTimer = 0f;
            stunUntil = 0f;
            dashUntil = 0f;
            dashSpeed = 0f;
            pendingSkill = null;
            pendingExecuteTime = 0f;
            telegraphEnd = 0f;
            flashTimer = 0f;
            contactCooldownUntil = Time.time + 0.2f;
            nextCullCheck = 0f;

            // 开局技能冷却错开，免得同批敌人同时开火形成弹幕墙
            skillCooldownUntil = Time.time + Random.Range(0.3f, 1.2f);

            if (visual != null)
            {
                visual.localPosition = Vector3.zero;
                visual.localRotation = Quaternion.identity;
            }

            baseColor = cfg.color;

            hasCustomArt = cfg.sprite != null;

            if (visualSr != null)
            {
                // 精英/BOSS 画在普通敌人上面，免得被淹没
                int order = cfg.rank == EnemyRank.Boss ? SortingOrder + 30
                    : cfg.rank == EnemyRank.Elite ? SortingOrder + 20
                    : SortingOrder;

                order += cfg.sortingOrderOffset;

                // 有美术贴图就用贴图（保留原色），没有就用纯色圆形占位。
                // 缩放按「这张图代表多少米」反算，美工不需要管 PPU 对不对。
                ArtResolver.Apply(visualSr, cfg.sprite, SpriteFactory.Circle, baseColor, order);

                ArtResolver.FitToSize(visualSr, cfg.SafeSize);

                if (visual != null) visualBaseScale = visual.localScale;

                // 下对齐：贴图底部贴住脚点，放大后才不会“陷进地里”
                if (cfg.bottomAligned && cfg.sprite != null && visual != null)
                {
                    var b = cfg.sprite.bounds.size;
                    float biggest = Mathf.Max(b.x, b.y);
                    float worldH = biggest > 0.0001f ? cfg.SafeSize * (b.y / biggest) : cfg.SafeSize;

                    visual.localPosition = new Vector3(0f, worldH * 0.5f, 0f);
                }

                // 有美术图的敌人轻微左右摇——书本怪站着不动时的"活着"感
                if (cfg.sprite != null && visual != null && !cfg.flying)
                {
                    float amp = cfg.rank == EnemyRank.Elite ? 3.5f : 5f;

                    EnemySway.Attach(visual, amp, Random.Range(1.3f, 1.9f));
                }

                // ── 飞行：整体抬高 + 影子缩小变淡；非飞行时恢复默认影子 ──
                if (visual != null)
                {
                    var shadow = transform.Find("Shadow");

                    if (shadow != null && !hasShadowDefaults)
                    {
                        hasShadowDefaults = true;
                        shadowDefaultScale = shadow.localScale;
                        shadowDefaultPos = shadow.localPosition;
                        var defSr = shadow.GetComponent<SpriteRenderer>();
                        shadowDefaultColor = defSr != null ? defSr.color : new Color(0f, 0f, 0f, 0.35f);
                    }

                    if (cfg.flying)
                    {
                        visual.localPosition = new Vector3(0f, cfg.SafeSize * 0.55f, 0f);

                        if (shadow != null)
                        {
                            shadow.localScale = new Vector3(cfg.SafeSize * 1.5f, cfg.SafeSize * 0.55f, 1f);
                            shadow.localPosition = new Vector3(0f, -cfg.SafeSize * 0.30f, 0f);

                            var ssr = shadow.GetComponent<SpriteRenderer>();

                            if (ssr != null) ssr.color = new Color(0f, 0f, 0f, 0.16f);
                        }
                    }
                    else if (shadow != null && hasShadowDefaults)
                    {
                        shadow.localScale = shadowDefaultScale;
                        shadow.localPosition = shadowDefaultPos;

                        var ssr = shadow.GetComponent<SpriteRenderer>();

                        if (ssr != null) ssr.color = shadowDefaultColor;
                    }
                }

                // 序列帧：Enemy_B_A_001_0..3.png
                animFrames = null;

                // 序列帧：Enemy_<id>_0.._N，帧数自动探测
                animFrames = null;

                {
                    var list = new System.Collections.Generic.List<Sprite>();

                    for (int f = 0; f < 16; f++)
                    {
                        var spr = SpriteLoader.Load("Art/Enemies/" + cfg.enemyId + "_" + f, 200f);

                        if (spr == null) break;

                        list.Add(spr);
                    }

                    if (list.Count >= 2)
                    {
                        animFrames = list.ToArray();
                        animIndex = 0;
                        animTimer = 0f;
                    }
                }
            }

            if (!Active.Contains(this)) Active.Add(this);

            // 位置已经由 OnSpawned() 应用过；这里再设一次是兜底
            // （CreateEmpty 那条不经过池的路径不会触发 OnSpawned）
            transform.position = new Vector3(position.x, position.y, 0f);

            HasPendingPosition = false;

            gameObject.SetActive(true);
        }

        public void OnSpawned()
        {
            // 池取出后 SetActive(true) 会立刻触发这里。
            // 此刻位置还是上次回收时的旧坐标（挂在 poolRoot 下），
            // 而 Update 可能在同一帧就跑了 —— 必须第一时间摆正，
            // 否则它会先用旧位置跑一帧 Move()，看起来就是从固定角度冒出来。
            if (HasPendingPosition)
            {
                transform.position = new Vector3(
                    PendingSpawnPosition.x, PendingSpawnPosition.y, 0f);

                HasPendingPosition = false;
            }
        }

        /// <summary>回池前清掉挂上去的 BOSS 行为组件，避免下一只复用怪继承技能。</summary>
        /// <summary>清掉贴地涟漪等临时视觉，避免换图/复用时残留一个蓝圈。</summary>
        private void ClearTransientVisuals()
        {
            var rippleChild = transform.Find("Ripple");

            if (rippleChild != null) Destroy(rippleChild.gameObject);

            ripple = null;
        }

        private void ClearBossComponents()
        {
            // 统一同步卸载所有实现 IEnemyAttachment 的动态挂件（含 Visual 子节点），
            // 彻底消灭硬编码类型清单，新增任何 Boss/小怪扩展都不会在池复用时串台
            var attachments = GetComponentsInChildren<IEnemyAttachment>(true);

            for (int i = 0; i < attachments.Length; i++)
            {
                var att = attachments[i];
                if (att == null) continue;

                att.OnEnemyDespawn();

                if (att is Component comp && comp != null && comp != this)
                {
                    DestroyImmediate(comp);
                }
            }

            Invulnerable = false;
            MinHealthFloor = 0f;
            IsReviewBoss = false;
            Stunned = false;
            IncomingDamageScale = 1f;
        }

        private void OnDestroy()
        {
            Active.Remove(this);
        }

        public void OnDespawned()
        {
            ClearTransientVisuals();
            ClearBossComponents();

            alive = false;
            dying = false;
            maxHealthScale = 1f;

            Active.Remove(this);

            pendingSkill = null;
            knockVelocity = Vector2.zero;
            stuckUnwalkableTicks = 0;
            hopTimer = 0f;
            buffSpeed = 1f;
            buffPower = 1f;
            buffUntil = 0f;
            dashUntil = 0f;
            stunUntil = 0f;
            telegraphEnd = 0f;
            Status.Reset();

            transform.localRotation = Quaternion.identity;
            transform.localScale = Vector3.one;

            if (visual != null && visual != transform)
            {
                visual.localPosition = Vector3.zero;
                visual.localRotation = Quaternion.identity;
            }
        }

        // ════════════════════════════════════════════════════
        //  每帧
        // ════════════════════════════════════════════════════

        private void Update()
        {
            float now = Time.time;
            float dt = Time.deltaTime;

            TickStatus(now);

            if (!alive) return;

            if (flashTimer > 0f) flashTimer -= dt;

            // 冻结：完全僵直，只吃击退
            if (Status.IsFrozen(now))
            {
                ApplyKnockback(dt);
                return;
            }

            // 眩晕：不移动、不放技能、不触发接触伤害
            if (Stunned)
            {
                ApplyKnockback(dt);
                return;
            }

            TickSkills(now);

            if (!alive) return;

            // 前摇 / 后摇僵直期间不主动移动（但正在冲刺时允许 Move 推进冲刺位移）
            if (now < stunUntil && now >= dashUntil)
            {
                ApplyKnockback(dt);
                return;
            }

            Move(dt, now);

            ApplyKnockback(dt);

            ContactDamage(now);

            CullCheck(now);
        }

        private Vector3 lastAnimPos;

        /// <summary>这一帧是否在移动（决定序列帧播放速度）</summary>
        private bool IsMovingNow
        {
            get
            {
                bool moving = (transform.position - lastAnimPos).sqrMagnitude > 0.00002f;
                lastAnimPos = transform.position;

                return moving;
            }
        }

        private void LateUpdate()
        {
            if (visualSr == null) return;

            // 序列帧推进（有帧图时才跑）
            if (animFrames != null)
            {
                // 冲刺中定格在最后一帧：企鹅的飞踢姿势要保持住
                if (Time.time < dashUntil)
                {
                    // 飞踢：锁定“踢出去前一两帧”，别定格在最后一帧（那帧已经转过去了）
                    int kick = Mathf.Max(0, animFrames.Length - 3);
                    visualSr.sprite = animFrames[kick];
                    return;
                }

                animTimer += Time.deltaTime;

                float interval = IsMovingNow ? 0.14f : 0.26f;

                if (animTimer >= interval)
                {
                    animTimer = 0f;
                    animIndex = (animIndex + 1) % animFrames.Length;
                    visualSr.sprite = animFrames[animIndex];
                }
            }

            // 体测：仰卧起坐 —— 所有敌人按同一节拍上下弹（只动 visual，不影响碰撞）
            if (visual != null)
            {
                bool squashOn = FitnessMods.Squash
                    && MapManager.Instance != null
                    && MapManager.Instance.CurrentMapId == "sports_field";

                if (squashOn)
                {
                    float k = Mathf.Sin(Time.time / 0.95f * Mathf.PI * 2f);
                    visual.localScale = new Vector3(visualBaseScale.x,
                        visualBaseScale.y * (1f + k * 0.30f), visualBaseScale.z);
                }
                else if (visual.localScale != visualBaseScale)
                {
                    visual.localScale = visualBaseScale;
                }
            }

            if (ripple != null)
            {
                float t = Time.time * 1.6f + ripplePhase;
                float k = 0.85f + Mathf.Sin(t) * 0.18f;

                ripple.transform.localScale = Vector3.one * (config.SafeSize * 1.15f * k);

                var rc = ripple.color;
                rc.a = 0.28f + Mathf.Abs(Mathf.Sin(t)) * 0.22f;
                ripple.color = rc;
            }

            if (flashTimer > 0f)
            {
                // 美术图本身是白/浅色，"闪白"看不出变化 —— 改成往暖色偏 + 提亮
                visualSr.color = hasCustomArt
                    ? new Color(1f, 0.86f, 0.66f)      // 更暗的暖调，避免过曝
                    : new Color(1f, 0.9f, 0.8f);

                return;
            }

            float now = Time.time;

            // 状态染色的「基准色」：
            //   占位图 = 配置里的纯色（染色本来就是这个颜色）
            //   美术图 = 白色（叠加状态色时只做偏移，不改变原图基色）
            // 用错基准的话，美术图会被整片染成配置里的占位红。
            Color baseTint = hasCustomArt ? Color.white : baseColor;

            Color target = baseTint;

            // 前摇预警优先于状态染色：这是玩家躲技能的唯一线索，
            // 不能被"被冻住变蓝"这种氛围色盖掉。
            if (now < telegraphEnd)
            {
                float t = Mathf.Clamp01(1f - (telegraphEnd - now) / Mathf.Max(0.01f, telegraphEnd - telegraphStart));

                // 越接近释放越亮，并且高频闪烁 —— 闪烁比渐变更容易被注意到
                float pulse = 0.6f + 0.4f * Mathf.Abs(Mathf.Sin(t * Mathf.PI * 6f));

                visualSr.color = Color.Lerp(baseTint, telegraphColor, t * pulse);

                return;
            }

            // 状态染色：冻结 → 冰蓝，寒冷 → 偏蓝，沉默 → 偏紫
            if (Status.IsFrozen(now))
            {
                target = Color.Lerp(baseTint, new Color(0.55f, 0.90f, 1f), 0.75f);
            }
            else if (Status.ColdStacks > 0)
            {
                float t = Mathf.Clamp01(Status.ColdStacks / 4f) * 0.5f;
                target = Color.Lerp(baseTint, new Color(0.55f, 0.90f, 1f), t);
            }
            else if (Status.IsSilenced(now))
            {
                target = Color.Lerp(baseTint, new Color(0.75f, 0.55f, 1f), 0.4f);
            }

            visualSr.color = target;
        }

        // ════════════════════════════════════════════════════
        //  状态
        // ════════════════════════════════════════════════════

        private void TickStatus(float now)
        {
            if (Status.ColdExpired(now) && !Status.IsFrozen(now)) Status.ColdStacks = 0;

            // 冻结刚结束 → 结算一次连锁效果（扩散寒冷 / 冰爆）
            if (!Status.IsFrozen(now) && !Status.FreezeEndHandled && Status.FreezeUntil > 0f)
            {
                Status.FreezeEndHandled = true;

                Status.FreezeUntil = 0f;

                FrostSystem.OnFreezeEnd(this);
            }
        }

        /// <summary>冻结开始时的钩子</summary>
        public void OnFrozen()
        {
            pendingSkill = null;
            telegraphEnd = 0f;
            dashUntil = 0f;
            knockVelocity = Vector2.zero;
            stunUntil = 0f;
        }

        // ════════════════════════════════════════════════════
        //  移动
        // ════════════════════════════════════════════════════

        private float CurrentSlowFactor(float now)
        {
            var talents = TalentState.Current;

            float slow = 0f;

            if (Status.ColdStacks > 0 && talents != null) slow += talents.ColdSlow;

            slow += Status.ActiveExtraSlow(now);

            return Mathf.Clamp(1f - Mathf.Clamp01(slow), 0.1f, 1f);
        }

        /// <summary>
        /// 水鸟的移动过滤：只能待在水面里。
        /// 想去的方向如果会离开水面，就换一个贴边方向，免得卡死在岸上。
        /// </summary>
        private Vector2 ConstrainToWater(Vector2 from, Vector2 dir)
        {
            if (config == null || !config.waterOnly) return dir;

            Vector2 next = from + dir.normalized * 0.6f;

            if (MapManager.IsWater(next)) return dir;

            // 沿两个切向试探，能留在水里就走
            Vector2 left = new Vector2(-dir.y, dir.x);
            Vector2 right = new Vector2(dir.y, -dir.x);

            if (MapManager.IsWater(from + left.normalized * 0.6f)) return left;
            if (MapManager.IsWater(from + right.normalized * 0.6f)) return right;

            // 四面都是岸：原地小幅摆动，看起来在踩水
            return Vector2.zero;
        }

        /// <summary>樱花大道（A 图）敌人移速降 25%。</summary>
        private static float MoveSpeedScale()
        {
            var mgr = MapManager.Instance;

            return mgr != null && mgr.CurrentMapId == "sakura_avenue" ? 0.75f : 1f;
        }

        /// <summary>A~D 图敌人技能频率降 20%（冷却 ×1.25），E 图保持原样。</summary>
        private float SkillRateScale()
        {
            // waterRateBuff：水上报告厅的非 BOSS 怪攻击频率 +20%（冷却 ×0.833）
            if (config != null && config.enemyId != null && config.enemyId.StartsWith("Enemy_B_")
                && config.rank != EnemyRank.Boss)
            {
                return 0.833f;
            }

            var mgr = MapManager.Instance;
            string id = mgr != null ? mgr.CurrentMapId : null;

            switch (id)
            {
                case "sakura_avenue":
                case "water_hall":
                case "guo_moruo_plaza":
                case "canteen":
                    return 1.25f;
                default:
                    return 1f;
            }
        }

        private void Move(float dt, float now)
        {
            var player = PlayerController.Instance;

            if (player == null || !player.IsAlive) return;

            // 冲刺中：沿固定方向高速移动（受墙体/地图边界约束）
            if (now < dashUntil)
            {
                MoveWithClamp(dashDir * (dashSpeed * dt));
                return;
            }

            if (Stunned) return;

            float speed = config.SafeMoveSpeed * MoveSpeedScale() * CurrentSlowFactor(now);

            // 体测：1000 米跑时怪也加速
            speed *= FitnessMods.EnemySpeedMul;

            // 同伴给的加速（广场辅助怪）
            if (Time.time < buffUntil) speed *= buffSpeed;

            Vector2 self = Position;
            Vector2 toPlayer = player.Position - self;
            float distance = toPlayer.magnitude;

            Vector2 dir;

            switch (config.moveMode)
            {
                case MoveMode.Wander:
                    dir = WanderDirection(dt);
                    break;

                case MoveMode.Orbit:
                    dir = OrbitDirection(toPlayer, distance);
                    break;

                default:
                    dir = distance > 0.0001f ? toPlayer / distance : Vector2.zero;
                    break;
            }

            // 撤退：太近了就往后拉
            if (config.retreatTriggerRange > 0f && distance < config.retreatTriggerRange && distance > 0.0001f)
            {
                dir = -toPlayer / distance;
            }

            // 贴身就别再往中间挤，否则一堆敌人会叠成一点
            if (config.moveMode == MoveMode.Chase && distance <= Radius + player.Radius + 0.05f)
            {
                dir = Vector2.zero;
            }

            // ── 水鸟只能待在水里 ──
            //  下一步会离开水面时：先试着沿水面边缘滑动（x 或 y 单独走），
            //  两个方向都不行就停住，宁可贴着岸也不会上岸。
            if (config.waterOnly && dir.sqrMagnitude > 0.0001f)
            {
                Vector2 step = dir.normalized * (speed * dt * 2.5f);
                Vector2 next = self + step;

                if (!MapManager.IsWater(next))
                {
                    Vector2 slideX = self + new Vector2(step.x, 0f);
                    Vector2 slideY = self + new Vector2(0f, step.y);

                    if (MapManager.IsWater(slideX)) dir = new Vector2(dir.x, 0f);
                    else if (MapManager.IsWater(slideY)) dir = new Vector2(0f, dir.y);
                    else dir = Vector2.zero;
                }
            }

            // 体测：立定跳远 —— 不连续走，按固定节奏跳一段
            if (FitnessMods.Teleport)
            {
                hopTimer -= dt;

                if (hopTimer > 0f) return;

                hopTimer = 0.28f;

                if (dir.sqrMagnitude > 0.0001f)
                {
                    Vector2 hop = dir.normalized * (speed * 0.28f);

                    if (MapManager.IsWalkable(Position + hop, Radius)) transform.position += (Vector3)hop;
                }

                return;
            }

            if (dir.sqrMagnitude > 0.0001f)
            {
                transform.position += (Vector3)(dir * (speed * dt));
            }
        }

        private Vector2 WanderDirection(float dt)
        {
            wanderTimer -= dt;

            if (wanderTimer <= 0f || wanderDir.sqrMagnitude < 0.01f)
            {
                wanderTimer = Random.Range(0.8f, 2.0f);

                float angle = Random.Range(0f, Mathf.PI * 2f);
                wanderDir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            }

            return wanderDir;
        }

        /// <summary>围绕：保持攻击距离绕圈</summary>
        private Vector2 OrbitDirection(Vector2 toPlayer, float distance)
        {
            if (distance < 0.0001f) return Vector2.zero;

            Vector2 radial = toPlayer / distance;
            Vector2 tangent = new Vector2(-radial.y, radial.x);

            float desired = Mathf.Max(config.attackRange, Radius + 0.4f);

            float radialBias = Mathf.Clamp((distance - desired) / Mathf.Max(0.5f, desired), -1f, 1f);

            return (tangent + radial * radialBias).normalized;
        }

        private void ApplyKnockback(float dt)
        {
            if (knockVelocity.sqrMagnitude < 0.0001f)
            {
                knockVelocity = Vector2.zero;
                return;
            }

            MoveWithClamp(knockVelocity * dt);

            // 指数衰减：比线性减速自然
            knockVelocity *= Mathf.Exp(-8f * dt);

            if (knockVelocity.sqrMagnitude < 0.01f) knockVelocity = Vector2.zero;
        }

        private void MoveWithClamp(Vector2 delta)
        {
            if (delta.sqrMagnitude < 0.000001f) return;

            Vector2 from = Position;
            Vector2 next = from + delta;
            bool waterOnly = config != null && config.waterOnly;

            if (CanStandAt(next, waterOnly))
            {
                transform.position = new Vector3(next.x, next.y, 0f);
                return;
            }

            Vector2 slideX = new Vector2(from.x + delta.x, from.y);
            if (Mathf.Abs(delta.x) > 0.0001f && CanStandAt(slideX, waterOnly))
            {
                transform.position = new Vector3(slideX.x, slideX.y, 0f);
                return;
            }

            Vector2 slideY = new Vector2(from.x, from.y + delta.y);
            if (Mathf.Abs(delta.y) > 0.0001f && CanStandAt(slideY, waterOnly))
            {
                transform.position = new Vector3(slideY.x, slideY.y, 0f);
                return;
            }

            // 脱困兜底：若当前位置本身就落在墙内/图外，允许朝玩家（可行走区）逐步挪回图内，避免永久卡死
            if (!waterOnly && !CanStandAt(from, false))
            {
                var player = PlayerController.Instance;
                if (player != null)
                {
                    Vector2 target = player.Position;
                    if ((next - target).sqrMagnitude < (from - target).sqrMagnitude)
                    {
                        transform.position = new Vector3(next.x, next.y, 0f);
                    }
                }
            }
        }

        private bool CanStandAt(Vector2 p, bool waterOnly)
        {
            if (waterOnly) return MapManager.IsWater(p);

            if (MapManager.Instance == null || MapManager.Instance.CurrentMap == null) return true;

            return MapManager.IsWalkable(p, Radius);
        }

        // ════════════════════════════════════════════════════
        //  接触伤害
        // ════════════════════════════════════════════════════

        private void ContactDamage(float now)
        {
            if (config.contactDamage <= 0f) return;
            if (now < contactCooldownUntil) return;

            var player = PlayerController.Instance;

            if (player == null || !player.IsAlive) return;

            float limit = Radius + player.Radius;

            if ((player.Position - Position).sqrMagnitude > limit * limit) return;

            contactCooldownUntil = now + Mathf.Max(0.1f, config.contactInterval);

            var info = DamageInfo.Create(config.contactDamage, gameObject, player.Position);

            player.TakeDamage(info);
        }

        // ════════════════════════════════════════════════════
        //  技能
        // ════════════════════════════════════════════════════

        private void TickSkills(float now)
        {
            // 正在前摇：时间到就执行
            if (pendingSkill != null)
            {
                if (now >= pendingExecuteTime)
                {
                    var skill = pendingSkill;
                    pendingSkill = null;
                    ExecuteSkill(skill, now);
                }

                return;
            }

            // 被沉默：不能起手新技能（已释放的不打断）
            if (Status.IsSilenced(now)) return;

            if (now < skillCooldownUntil) return;

            if (config.skillIds == null || config.skillIds.Length == 0) return;

            float distance = DistanceToPlayer();

            // 「进入攻击范围」才起手。
            //
            // 【为什么要加 0.5 米容差】
            //  围绕型敌人（B_001 查课老师）的轨道半径就是攻击距离 3，
            //  它会稳定保持在「距离 ≈ 3.0」的位置上。
            //  此时 distance > 3 有一半概率成立（浮点抖动），
            //  表现就是「冲刺技能时有时无、多数时候完全不触发」——
            //  实测自检里它就报过"从未起手"。
            //  加一点容差让边界情况确定触发，这才是玩家期望的手感。
            float triggerRange = (config.attackRange > 0f ? config.attackRange : config.aggroRange) + 0.5f;

            if (distance > triggerRange) return;

            var chosen = PickSkill();

            if (chosen == null || chosen.IsOnDeath) return;

            skillCooldownUntil = now + Mathf.Max(chosen.SafeCooldown, chosen.recovery) * SkillRateScale();

            if (chosen.windup > 0f)
            {
                pendingSkill = chosen;
                pendingExecuteTime = now + chosen.windup;

                // 前摇必须有可见提示。
                // 表里的前摇是 0.5～1 秒，如果这期间敌人外观毫无变化，
                // 玩家根本不知道有技能在酝酿 —— 会觉得"技能没实现"，
                // 而且躲不开（没有预警的冲刺等于必中）。
                telegraphColor = chosen.color;
                telegraphStart = now;
                telegraphEnd = now + chosen.windup;

                if (config != null && GameBootstrap.Instance != null
                    && GameBootstrap.Instance.Config != null
                    && GameBootstrap.Instance.Config.logStatus)
                {
                    // 带上实例 id：Unity 会把「完全相同的日志」折叠成一条带计数，
                    // 不带的话看起来就像"只放了一次技能"。
                    skillLogCount++;

                    Debug.Log($"[技能] {config.enemyId}#{GetEntityId()} " +
                              $"起手 {chosen.skillId}（前摇 {chosen.windup:0.##}s）第 {skillLogCount} 次");
                }
            }
            else
            {
                ExecuteSkill(chosen, now);
            }
        }

        private float DistanceToPlayer()
        {
            var player = PlayerController.Instance;

            if (player == null || !player.IsAlive) return float.MaxValue;

            return Vector2.Distance(player.Position, Position);
        }

        private SkillConfig PickSkill()
        {
            float total = 0f;
            int count = config.skillIds.Length;

            for (int i = 0; i < count; i++)
            {
                if (!config.HasSkill(i)) continue;

                // 死亡技能不参与「活着时的施法」抽取。
                // 表里 OnDeath 技能权重都是 0，但那是数据约定；
                // 这里再挡一层，免得以后填错权重把死亡技能变成主动技。
                var s = SkillLibrary.Find(config.skillIds[i]);

                if (s == null || s.IsOnDeath) continue;

                total += config.WeightOf(i);
            }

            if (total <= 0f) return null;

            float roll = Random.value * total;

            for (int i = 0; i < count; i++)
            {
                if (!config.HasSkill(i)) continue;

                var skill = SkillLibrary.Find(config.skillIds[i]);

                if (skill == null || skill.IsOnDeath) continue;

                float w = config.WeightOf(i);

                if (roll < w) return skill;

                roll -= w;
            }

            return null;
        }

        private void ExecuteSkill(SkillConfig skill, float now)
        {
            if (skill == null || !alive) return;

            var player = PlayerController.Instance;

            if (player == null || !player.IsAlive) return;

            Vector2 self = Position;
            Vector2 toPlayer = player.Position - self;
            Vector2 dir = toPlayer.sqrMagnitude > 0.0001f ? toPlayer.normalized : Vector2.right;

            float damage = skill.DamageFor(BuffedAttackPower);

            if (skill.shape != SkillShape.Dash)
            {
                stunUntil = now + Mathf.Max(0f, skill.recovery);
            }

            switch (skill.shape)
            {
                case SkillShape.Projectile:
                    FireProjectiles(skill, self, dir, damage);
                    break;

                case SkillShape.Dash:
                    StartDash(skill, dir, now);
                    stunUntil = dashUntil + Mathf.Max(0f, skill.recovery);
                    break;

                case SkillShape.Cone:
                    DoCone(skill, self, dir, damage);
                    break;

                case SkillShape.GroundSpike:
                    GroundSpike.Spawn(player.Position,
                        skill.radius > 0f ? skill.radius : 1.2f,
                        damage, skill.windup, Mathf.Max(0.2f, skill.duration),
                        gameObject, skill.color);
                    break;

                case SkillShape.PoisonPool:
                    // 敌人放的毒潭伤「玩家」，不是伤敌人。
                    // 表里 skill_4 的说明就是「玩家触碰时每秒造成伤害」。
                    GroundZone.SpawnEnemyPoison(self,
                        skill.radius > 0f ? skill.radius : 1.5f,
                        Mathf.Max(0.5f, skill.duration),
                        damage,
                        1f,   // 表里写的是「每秒造成伤害」
                        gameObject);
                    break;

                case SkillShape.Summon:
                    Summon(skill);
                    break;

                case SkillShape.Ring:
                    DoSonicRing(skill, self, damage);
                    break;

                case SkillShape.AllyBuff:
                    DoAllyBuff(skill, self);
                    break;
            }

            // 执行完成日志：和「起手」配对，能一眼看出是不是卡在前摇
            if (config != null && GameBootstrap.Instance != null
                && GameBootstrap.Instance.Config != null
                && GameBootstrap.Instance.Config.logStatus)
            {
                skillLogCount++;

                Debug.Log($"[技能] {config.enemyId}#{GetEntityId()} " +
                          $"释放 {skill.skillId}({skill.shape}) 第 {skillLogCount} 次");
            }
        }

        private void FireProjectiles(SkillConfig skill, Vector2 self, Vector2 dir, float damage)
        {
            int count = Mathf.Max(1, skill.count);

            // 0 度 = 完全不散射，此时不该硬塞 12 度，否则单发子弹会莫名歪
            float spread = skill.angle > 0f ? Mathf.Min(skill.angle, 180f) : 0f;

            float speed = skill.speed > 0f ? skill.speed : 6f;

            // 经 EnemyProjectile.LifetimeForRange 统一换算寿命（补偿 SpeedScale = 0.75），
            // 确保远程敌人的子弹真正飞满 skill.range 而不是短 25%
            float life = skill.range > 0f
                ? EnemyProjectile.LifetimeForRange(skill.range, speed, 0.5f)
                : 3f;

            for (int i = 0; i < count; i++)
            {
                float t = count == 1 ? 0f : (i / (float)(count - 1) - 0.5f);
                float angle = t * spread;

                Vector2 d = Quaternion.Euler(0f, 0f, angle) * dir;

                EnemyProjectile.Launch(self + d * (Radius + 0.2f), d, speed, damage, life, skill.color,
                    skill.projectileSprite, skill.projectileSize);
            }
        }

        private void StartDash(SkillConfig skill, Vector2 dir, float now)
        {
            dashDir = dir;
            dashSpeed = skill.speed > 0f ? skill.speed : 12f;

            // 冲刺距离 / 速度 = 持续时间
            float distance = skill.range > 0f ? skill.range : 4f;

            dashUntil = now + Mathf.Clamp(distance / Mathf.Max(1f, dashSpeed), 0.1f, 1.5f);
        }

        /// <summary>扇形近战：对玩家方向指定张角、指定距离内造成伤害</summary>
        /// <summary>
        /// 范围冲击波：以自己为中心的一圈伤害。
        /// 奶龙笑的时候就是这个——不看朝向，只看到没到范围。
        /// </summary>
        /// <summary>
        /// 群体增益：以自己为圆心，给范围内所有敌人回血（damagePercent = 最大生命的百分比），
        /// 并可选加速（angle 当百分比用，0~100）。
        /// </summary>
        private void DoAllyBuff(SkillConfig skill, Vector2 self)
        {
            float radius = skill.radius > 0f ? skill.radius : 4f;
            float healPct = Mathf.Max(0f, skill.damagePercent) / 100f;
            float speedPct = Mathf.Max(0f, skill.angle) / 100f;
            float powerPct = Mathf.Max(0f, skill.projectileSize) / 100f;   // 借用字段表示攻击加成
            float duration = skill.duration > 0f ? skill.duration : 3f;

            int affected = 0;

            for (int i = 0; i < Active.Count; i++)
            {
                var ally = Active[i];

                if (ally == null || !ally.IsAlive) continue;

                if ((ally.Position - self).sqrMagnitude > radius * radius) continue;

                if (healPct > 0f) ally.HealBy(ally.MaxHealth * healPct);

                if (speedPct > 0f || powerPct > 0f)
                {
                    ally.BuffSpeed(1f + speedPct, duration, 1f + powerPct);
                }

                affected++;
            }

            // 视觉：实心范围内冒加号（回血）/ 箭头（加速），不再是圆环
            bool healing = healPct > 0f;
            var fxColor = healing ? new Color(0.45f, 1f, 0.5f) : new Color(0.5f, 0.85f, 1f);

            AllyBuffFx.Play(self, radius, healing ? AllyBuffFx.Kind.Heal : AllyBuffFx.Kind.Haste, fxColor);

            if (affected == 0)
            {
                FxKit.Sparks(self, 4, 1.4f, fxColor, Color.white, 0.1f, 0.3f);
            }
        }

        private void DoSonicRing(SkillConfig skill, Vector2 self, float damage)
        {
            float radius = skill.radius > 0f ? skill.radius : 3f;

            var player = PlayerController.Instance;

            if (player != null && player.IsAlive)
            {
                float distance = Vector2.Distance(player.Position, self);

                if (distance <= radius + player.Radius)
                {
                    var info = DamageInfo.Create(damage, gameObject, self);

                    player.TakeDamage(info);
                }
            }

            // 视觉：三层扩散 + 高亮闪光，保证密集战斗里也看得见
            FxKit.Ring(self, radius, skill.color, new Color(1f, 1f, 0.9f, 0.95f), 0.42f);
            FxKit.Flash(self, radius * 0.55f, new Color(1f, 0.95f, 0.55f, 0.9f), 0.2f);
            FxKit.Sparks(self, 18, radius * 1.3f, skill.color, new Color(1f, 0.95f, 0.7f), 0.18f, 0.4f);
        }

        private void DoCone(SkillConfig skill, Vector2 self, Vector2 dir, float damage)
        {
            var player = PlayerController.Instance;

            if (player == null || !player.IsAlive) return;

            Vector2 toPlayer = player.Position - self;
            float distance = toPlayer.magnitude;

            float range = skill.range > 0f ? skill.range : 3f;

            if (distance > range + player.Radius) return;

            float halfAngle = Mathf.Clamp(skill.angle > 0f ? skill.angle : 120f, 0f, 360f) * 0.5f;

            if (halfAngle < 179f && distance > 0.0001f)
            {
                float cos = Vector2.Dot(toPlayer / distance, dir);

                if (cos < Mathf.Cos(halfAngle * Mathf.Deg2Rad)) return;
            }

            var info = DamageInfo.Create(damage, gameObject, player.Position);

            player.TakeDamage(info);
        }

        private void Summon(SkillConfig skill)
        {
            if (owner == null || string.IsNullOrEmpty(skill.summonEnemyId)) return;

            int count = Mathf.Max(1, skill.summonCount);

            for (int i = 0; i < count; i++)
            {
                float angle = Random.Range(0f, Mathf.PI * 2f);
                float dist = Random.Range(0.3f, 0.9f);

                Vector2 offset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * dist;

                owner.SpawnById(skill.summonEnemyId, Position + offset);
            }
        }

        /// <summary>死亡技能（分裂、毒潭）</summary>
        private void ExecuteDeathSkills()
        {
            if (config.skillIds == null) return;

            for (int i = 0; i < config.skillIds.Length; i++)
            {
                if (!config.HasSkill(i)) continue;

                var skill = SkillLibrary.Find(config.skillIds[i]);

                if (skill == null || !skill.IsOnDeath) continue;

                ExecuteSkill(skill, Time.time);
            }
        }

        // ════════════════════════════════════════════════════
        //  受伤 / 死亡
        // ════════════════════════════════════════════════════

        /// <summary>被同伴治疗：不超过上限，并飘一点绿色数字感（用火花代替）。</summary>
        /// <summary>把一个外部贴图套到这只敌人身上（雕像变 BOSS 用）。</summary>
        public void ApplyCustomSprite(Sprite art, float heightMeters)
        {
            if (art == null || visualSr == null) return;

            visualSr.sprite = art;
            visualSr.color = Color.white;

            var visual = visualSr.transform;

            float spriteHeight = Mathf.Max(0.01f, art.bounds.size.y);
            float scale = Mathf.Max(0.1f, heightMeters) / spriteHeight;

            visual.localScale = new Vector3(scale, scale, 1f);
            visualBaseScale = visual.localScale;

            visual.localPosition = new Vector3(0f, heightMeters * 0.5f, 0f);
        }

        public void HealBy(float amount)
        {
            if (dying || amount <= 0f) return;

            float before = health;

            health = Mathf.Min(MaxHealth, health + amount);

            if (health - before > 0.01f)
            {
                FxKit.Sparks(Position, 4, 1.6f, new Color(0.6f, 1f, 0.65f),
                    new Color(0.9f, 1f, 0.8f), 0.1f, 0.3f, Vector2.up, 50f);
            }
        }

        /// <summary>同伴给的加速 / 加攻。</summary>
        public void BuffSpeed(float multiplier, float duration, float power = 1f)
        {
            buffSpeed = Mathf.Max(1f, multiplier);
            buffPower = Mathf.Max(1f, power);
            buffUntil = Time.time + Mathf.Max(0.1f, duration);
        }

        /// <summary>当前攻击力（含同伴给的加成）。</summary>
        private float BuffedAttackPower
        {
            get
            {
                float basePower = config != null ? config.attackPower : 0f;

                return basePower * (Time.time < buffUntil ? buffPower : 1f);
            }
        }

        public void TakeDamage(in DamageInfo info)
        {
            if (!alive || dying) return;

            if (Invulnerable)
            {
                FxKit.Hit(Position, new Color(0.8f, 0.9f, 1f), 0.7f);
                return;
            }

            float now = Time.time;

            float pierce = Status.ActiveArmorPierce(now);

            var talents = TalentState.Current;
            bool frozen = Status.IsFrozen(now);

            // 冻结目标的元素抗性削减（旧版 2-3 满级）
            float elementResist = config.elementResist;

            if (frozen && talents != null) elementResist -= talents.FrozenElementResistReduction;

            // 毒 3-2 / 2-3 / 4-3：中毒目标元素抗性下降（施加在状态里，有持续时间）
            elementResist -= PoisonSystem.ResistDownOf(this);

            // 毒 3-1：中毒目标降防（走破甲通道，等价于降低防御力）
            float poisonDefense = talents != null && Status.IsPoisoned ? talents.PoisonDefenseDown : 0f;

            float damage = DamageCalculator.Total(
                info, config.defense, config.physicalResist, elementResist, pierce + poisonDefense);

            // 毒 3-3 / 4-3：中毒目标受到的状态伤害提升
            if (info.IsDot || info.Element == ElementType.Frost
                || info.Element == ElementType.Fire || info.Element == ElementType.Poison
                || info.Element == ElementType.Electric)
            {
                damage *= 1f + PoisonSystem.StatusDamageTakenUpOf(this);

                if (Status.IsPoisoned && talents != null)
                {
                    damage *= 1f + talents.PoisonStatusDamageBonus;
                }
            }

            // 状态倍率（狂野足球等 BOSS 用）
            damage *= Mathf.Max(0.01f, IncomingDamageScale);

            // 命中音效（按伤害轻重区分轻/重击）
            Sfx.PlayHit(damage);

            // 毒 2-4：传播施加的易伤
            damage *= 1f + PoisonSystem.VulnerabilityOf(this);

            // 天赋增伤：对冻结目标 / 每层寒冷
            damage *= TalentDamageScale(info.Element == ElementType.Frost, frozen, Status.ColdStacks, talents);

            // 道具增伤（商店表）：
            //   「物理增伤 +N%」只放大物理部分
            //   「元素增伤 +N%」只放大元素附加与状态伤害
            var boost = PlayerController.Instance;

            if (boost != null && info.Source == boost.gameObject)
            {
                bool elemental = info.IsDot
                                 || info.Element == ElementType.Frost
                                 || info.Element == ElementType.Fire
                                 || info.Element == ElementType.Poison
                                 || info.Element == ElementType.Electric;

                damage *= 1f + (elemental ? boost.ElementalDamageBonus : boost.PhysicalDamageBonus);
            }

            // 火焰易伤：燃烧 / 余烬 / 爆炸后的敌人受到**所有来源**伤害提高。
            damage *= FireSystem.VulnerabilityMultiplier(this);

            // 暴击只在这里乘一次（经 WeaponDamage 统一读玩家实时 CritMultiplier，含圣遗物 r09 / 饰品暴伤）
            if (info.IsCritical)
            {
                float baseMultiplier = WeaponDamage.CurrentCritMultiplier;

                float critBonus = frozen && talents != null ? talents.CritDamageVsFrozen : 0f;

                damage *= baseMultiplier + critBonus;
            }

            if (info.ArmorPierce > 0f)
            {
                FrostSystem.ApplyArmorPierce(this, info.ArmorPierce, info.ArmorPierceDuration);
            }

            if (info.KnockbackForce > 0f)
            {
                float resist = Mathf.Clamp01(config.knockbackResistance / 100f);

                knockVelocity += info.KnockbackDirection * (info.KnockbackForce * (1f - resist) * 8f);
            }

            health -= damage;

            if (MinHealthFloor > 0f && health < MinHealthFloor) health = MinHealthFloor;

            flashTimer = 0.045f;

            // 独立的一层加色闪光：白毛的鸟、黑毛的天鹅都能看出"被打到了"
            FxKit.Flash(Position, config.SafeSize * 1.5f, new Color(1f, 0.95f, 0.85f, 0.85f), 0.10f);

            // 雷元素附加命中 → 连锁。
            // 「本次雷元素附加的最终伤害」= 原始伤害 × 雷比例 × 元素抗性系数，
            // 和 DamageCalculator 里那一段的算法保持一致。
            float electricPortion = Mathf.Clamp01(info.ElectricPortion);

            if (electricPortion > 0.0001f)
            {
                float resistFactor = DamageCalculator.ResistMultiplier(elementResist);

                float lightningDamage = info.Amount * electricPortion * resistFactor;

                ElectricSystem.OnLightningHit(this, lightningDamage);
            }

            if (health <= 0f)
            {
                Die();
                return;
            }

            // 武器附加的寒冷（武器表里的触发系数在 FrostSystem 里处理）
            FrostSystem.OnWeaponHit(this, info);

            // 道具 goods_B_002「攻击敌人时 33% 概率回复 1 点生命」。
            // 只在「玩家造成、且不是持续伤害」时触发 ——
            // 否则毒潭每秒跳一次也会回血，那就变成无限续航了。
            var attacker = PlayerController.Instance;

            if (!info.IsDot && attacker != null && info.Source == attacker.gameObject)
            {
                attacker.OnPlayerHitEnemy();
            }

            // 武器附加的燃烧（火焰核心装备时才生效）
            FireSystem.TryIgnite(this, info);

            // 武器附加的中毒（剧毒核心装备时才生效）
            PoisonSystem.TryPoison(this, info);

            // 武器附加的感电（雷电核心装备时才生效）
            ElectricSystem.TryShock(this, info);

            // 火 2-3：火焰伤害命中带余烬的敌人 → 概率重燃
            if (info.Element == ElementType.Fire || info.Type == DamageType.Fire)
            {
                FireSystem.TryRelight(this);
            }

            // 冰 4-4：冻结敌人被攻击时立刻破冰并补寒冷
            TryBreakFreezeOnHit(talents);

            // 爆炸触发：叠满燃烧后再次命中即可引爆（文档 2-1）
            // 暴击也算一次额外触发，符合文档「需节点或暴击触发」
            FireSystem.TryExplode(this, info.IsCritical);

            // 受到火伤时有概率叠余烬（分支 3-3）
            if (info.Element == ElementType.Fire || info.Type == DamageType.Fire
                || info.Type == DamageType.Burn)
            {
                FireSystem.OnFireHit(this);
            }
        }

        private static float TalentDamageScale(bool isFrost, bool frozen, int coldStacks, TalentState talents)
        {
            if (talents == null) return 1f;

            float scale = 1f;

            if (frozen) scale += talents.DamageVsFrozen;

            if (isFrost && talents.DamagePerColdStack > 0f)
            {
                int stacks = frozen ? talents.ColdMaxStacks : Mathf.Max(0, coldStacks);

                scale += talents.DamagePerColdStack * stacks;
            }

            return Mathf.Max(0.05f, scale);
        }

        /// <summary>不吃防御力的冰霜伤害（冰爆等），只受元素抗性影响</summary>
        public void TakeFrostDamage(float amount, GameObject source)
        {
            TakeElementalDamage(amount, source, ElementType.Frost);
        }

        /// <summary>
        /// 不吃防御力的元素伤害（冰 / 火）。只受元素抗性影响。
        ///
        /// 【为什么冰火共用一条通道】
        ///  设计文档对两者是同一句描述：「不受防御力减伤，但受元素抗性影响」。
        ///  区别只在「冻结减抗」这类霜冻专属修正，所以按元素分支处理那一小段。
        /// </summary>
        public void TakeElementalDamage(
            float amount, GameObject source, ElementType element, float extraResistDown = 0f)
        {
            if (!alive || dying || Invulnerable || amount <= 0f) return;

            var talents = TalentState.Current;

            float resist = (config != null ? config.elementResist : 0f) - extraResistDown;

            // 霜冻专属：冻结目标元素抗性降低（分支 2-3 满级）
            if (element == ElementType.Frost && Status.IsFrozen(Time.time) && talents != null)
            {
                resist -= talents.FrozenElementResistReduction;
            }

            // 火焰专属：3 层以上余烬的敌人受到火伤 +10%（3-1 满级）
            if (element == ElementType.Fire && talents != null)
            {
                amount *= 1f + talents.EmberFireDamageBonus(Status.EmberStacks);
            }

            float finalDmg = DamageCalculator.Elemental(amount, resist) * IncomingDamageScale;
            if (finalDmg <= 0f) return;

            health -= finalDmg;

            if (MinHealthFloor > 0f && health < MinHealthFloor) health = MinHealthFloor;

            flashTimer = 0.045f;

            if (health <= 0f) Die();
        }

        /// <summary>
        /// 冰 4-4：冻结中的敌人被攻击时，立刻结束冻结并补上一层寒冷。
        ///
        /// 【为什么这条要放在受击里】
        ///  它把「冻结」从一次性控制变成可循环的节奏：
        ///  冻住 → 打碎 → 补寒冷 → 又快冻住。
        ///  放在状态系统里没有"被攻击"这个时机，所以只能在 TakeDamage 里做。
        /// </summary>
        private void TryBreakFreezeOnHit(TalentState talents)
        {
            if (talents == null) return;

            int stacks = talents.FreezeBreakStacks;

            if (stacks <= 0) return;

            if (!Status.IsFrozen(Time.time)) return;

            // 提前结束冻结：触发冻结结束结算（冰爆/扩散）并清空寒冷层数，避免立即二次满层重冻
            Status.FreezeUntil = 0f;
            Status.FreezeEndHandled = true;
            Status.ColdStacks = 0;
            Status.ColdExpireTime = 0f;

            FrostSystem.OnFreezeEnd(this);

            if (!alive || dying) return;

            Vfx.FreezeShatter(Position, Mathf.Max(0.5f, Radius * 2f));

            FrostSystem.AddCold(this, stacks, true);
        }

        private void Die()
        {
            if (!alive || dying) return;

            // 死后召唤低序号同类（嵌套链）：004 → 003 → 002 → 001
            var chain = GetComponent<DeathSummon>();

            if (chain != null) chain.SummonOnDeath();

            // ══ 死亡技能必须在 alive 置 false 之前执行 ══
            //
            // ExecuteSkill 的第一句是 `if (skill == null || !alive) return;`。
            // 原先是先 `alive = false` 再调 ExecuteDeathSkills，
            // 结果所有「死亡技能」——A_003 分裂、B_002 毒潭、召唤 2×A_005——
            // 全在第一行就被挡掉，一点动静都没有，而且**没有任何报错**。
            // 这类"守卫条件把功能吃掉"的 bug 最难查：日志干净，表现就是"没实现"。
            dying = true;

            // 死亡溶解：用现成的贴图撒一圈残影，再淡出
            DeathDissolve.Play(
                transform.position,
                visualSr != null ? visualSr.sprite : null,
                visualSr != null ? visualSr.color : Color.white,
                visualSr != null ? visualSr.sortingOrder : 1000,
                visualSr != null ? visualSr.transform.lossyScale.x : 1f,
                config != null ? config.SafeSize : 1f);

            bool wasFrozen = Status.IsFrozen(Time.time);

            bool wasBurning = Status.IsBurning;

            var talents = TalentState.Current;

            // 死亡时把燃烧/余烬登记摘掉：对象马上要回池，
            // 如果留在 FireSystem 的列表里，下一帧还会对着这个坐标跳伤
            FireSystem.OnTargetGone(this);

            // 毒 2-1：中毒敌人死亡时把剩余层数传播出去。
            // 必须在 OnTargetGone 之前读层数（之后状态会被清），
            // 所以这里先传播再摘登记。
            PoisonSystem.OnTargetDied(this);

            PoisonSystem.OnTargetGone(this);

            // 冰 1-4：冻结敌人死亡时向周围扩散寒冷
            if (wasFrozen && talents != null && talents.FrostDeathSpreadRadius > 0f)
            {
                FrostSystem.SpreadOnDeath(this, talents.FrostDeathSpreadRadius, talents.FrostDeathSpreadStacks);
            }

            // 火 1-4：燃烧敌人死亡时把剩余层数传播出去
            if (wasBurning && talents != null && talents.BurnDeathSpreadRadius > 0f)
            {
                FireSystem.SpreadOnDeath(this, talents.BurnDeathSpreadRadius);
            }

            // 电：击杀带感电的敌人 → 电球充能（必须在状态被清之前）
            ElectricSystem.OnShockedEnemyKilled(this);

            ElectricSystem.OnTargetGone(this);

            // 分支 4-2：击杀燃烧中的敌人回血
            if (wasBurning && talents != null && talents.HealOnBurningKill > 0f)
            {
                var p = PlayerController.Instance;

                if (p != null) p.TryBurningKillHeal(talents.HealOnBurningKill, talents.HealOnBurningKillCooldown);
            }

            // 死亡技能：分裂、毒潭 —— 此时 alive 仍为 true，才能通过守卫
            ExecuteDeathSkills();

            alive = false;

            Active.Remove(this);

            if (owner != null)
            {
                // 由刷怪器负责回收（它还要掉经验球、给经验）。
                // 这里绝不能再调一次 Recycle —— 同一个对象进两次池，
                // 之后会被两个敌人同时"借"出去，出现分身、瞬移、血量串台。
                owner.HandleEnemyKilled(this, wasFrozen);
            }
            else
            {
                Recycle();
            }
        }

        private void CullCheck(float now)
        {
            if (now < nextCullCheck) return;

            nextCullCheck = now + 1f;

            // BOSS / 精英不按距离剔除。
            // 玩家移速 150 时能跑过 60 的 BOSS，一旦被剔除，
            // 「打死 BOSS 通关」就变成了「跑赢 BOSS 通关」——
            // 而且场上会莫名其妙少一只怪，玩家根本不知道发生了什么。
            var body = Config;

            if (body != null && body.rank != EnemyRank.Normal) return;

            var bootstrap = GameBootstrap.Instance;

            if (bootstrap == null || bootstrap.Config == null) return;

            var player = PlayerController.Instance;

            if (player == null) return;

            // 剔除半径跟随实时相机视野（兼容 CameraZoomByLevel 拉远与 20:9 超宽屏），避免刚刷出的怪被秒回收
            float visibleRadius = EnemySpawner.CurrentVisibleRadius(Camera.main, bootstrap.Config);
            float limit = Mathf.Max(bootstrap.Config.cameraSize * 3.5f, visibleRadius + 12f);

            float sqrDist = (Position - player.Position).sqrMagnitude;
            if (sqrDist > limit * limit)
            {
                Recycle();
                return;
            }

            // 异常卡墙/图外兜底：普通怪若连续 2 秒处于不可行走区且远离玩家，主动回收释放同屏上限名额
            bool waterOnly = body != null && body.waterOnly;
            if (!CanStandAt(Position, waterOnly))
            {
                stuckUnwalkableTicks++;
                if (stuckUnwalkableTicks >= 2 && sqrDist > 64f) Recycle();
            }
            else
            {
                stuckUnwalkableTicks = 0;
            }
        }

        public void Recycle()
        {
            var pool = ObjectPoolManager.Instance;

            if (pool != null) pool.Release(this);
            else
            {
                OnDespawned();
                gameObject.SetActive(false);
            }
        }
    }
}
