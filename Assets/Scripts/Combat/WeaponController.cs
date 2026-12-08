using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 武器控制器：既是「武器栏」，也是「开火器」。
    ///
    /// ════════════════════════════════════════════════════════════
    /// 【为什么武器要有等级】
    ///  数据表给的是「基础值」。如果一局里武器永远只有基础值，
    ///  升级就只能加天赋 —— 玩家的成长感全压在一条树上，
    ///  而且抽到不合流派的节点就等于没变强。
    ///  武器等级是第二条成长曲线：拿在手里的东西会变强，
    ///  这条曲线不依赖运气（抽不到核心天赋也还有它兜底）。
    ///
    /// 【等级怎么加，为什么这么加】
    ///  每级 +12% 伤害，每级 -6% 冷却（冷却最低压到 45%）。
    ///  满级 5 级 → 伤害 ×1.48、冷却 ×0.76 → 单位时间输出约 ×1.95。
    ///
    /// 【配件系统（第三层成长）】
    ///  每把武器最多 5 个配件，可来自升级三选一或商店。
    ///  配件改的是「这一把武器」的参数（冷却/数量/穿透/特殊机制），
    ///  不共享 —— 同一个 WeaponConfig 装在不同位置可以配出完全不同打法。
    ///  实现上每把武器持有一个 WeaponRuntime（原始资产 + 生效副本 + 配件表）。
    /// ════════════════════════════════════════════════════════════
    /// </summary>
    public sealed class WeaponController : MonoBehaviour
    {
        /// <summary>常规模式单把武器的最高等级</summary>
        public const int MaxLevel = 5;

        /// <summary>无尽模式武器突破上限</summary>
        public const int EndlessMaxLevel = 99;

        /// <summary>当前生效的武器最高等级（常规 5，无尽解除限制可突破至 99）</summary>
        public static int EffectiveMaxLevel => RunDirector.IsEndlessMode ? EndlessMaxLevel : MaxLevel;

        /// <summary>无尽模式突破 Lv.5 后每级的复利伤害倍率</summary>
        private const float BreakthroughDamageFactor = 1.18f;

        /// <summary>武器等级伤害倍率安全上限（覆盖无尽 Lv.99 ≈ 8.46×10^6，避免 Lv.87–99 出现零收益卡）</summary>
        private const float MaxDamageScale = 10_000_000f;

        /// <summary>每级伤害加成</summary>
        private const float DamagePerLevel = 0.12f;

        /// <summary>每级冷却缩减</summary>
        private const float CooldownPerLevel = 0.06f;

        /// <summary>圣遗物动态冷却（统一经 RelicState.EffectiveCooldownScale 计算）。</summary>
        private static float RelicCooldownScale => RelicState.EffectiveCooldownScale(PlayerController.Instance);

        /// <summary>冷却缩减下限（避免冷却被压到 0 变成每帧开火）</summary>
        private const float MinCooldownScale = 0.45f;

        /// <summary>环绕武器等效冷却倍率下限（避免叠加后除零或倍率失控）</summary>
        private const float MinOrbitCooldownScale = 0.15f;

        public static WeaponController Instance { get; private set; }

        /// <summary>某把武器刚开火（悬浮球用它做后坐反馈）</summary>
        public static event System.Action<WeaponConfig> Fired;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            Instance = null;
            Fired = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void BindLifecycle() => RunLifecycle.RegisterReset(ResetStatic);

        private GameConfig config;
        private PlayerController player;

        /// <summary>已装备武器（每把含等级与配件）</summary>
        private readonly List<WeaponRuntime> weapons = new List<WeaponRuntime>(8);

        private readonly List<float> nextReady = new List<float>(8);

        /// <summary>对外只读的武器本体列表（HUD / 面板用）</summary>
        private readonly List<WeaponConfig> equipped = new List<WeaponConfig>(8);

        private Vector2 aimDirection = Vector2.right;

        public Vector2 AimDirection => aimDirection;

        public EnemyAI CurrentTarget { get; private set; }

        public IReadOnlyList<WeaponConfig> Equipped => equipped;

        public IReadOnlyList<WeaponRuntime> Weapons => weapons;

        public int Count => weapons.Count;

        private int MaxSlots => config != null ? Mathf.Max(1, config.maxWeaponSlots) : 4;

        /// <summary>还有空位可以拿新武器吗</summary>
        public bool HasFreeSlot => weapons.Count < MaxSlots;

        public static WeaponController Create(
            GameConfig config, PlayerController player, Transform parent, WeaponConfig[] weapons)
        {
            var go = new GameObject("[WeaponController]");
            go.transform.SetParent(parent, false);

            var controller = go.AddComponent<WeaponController>();

            Instance = controller;

            controller.config = config;
            controller.player = player;

            controller.EquipRange(weapons);

            return controller;
        }

        private void OnDestroy()
        {
            // 释放运行时副本，避免 ScriptableObject 泄漏
            for (int i = 0; i < weapons.Count; i++) weapons[i]?.Dispose();

            weapons.Clear();
            equipped.Clear();

            if (Instance == this) Instance = null;
        }

        // ════════════════════════════════════════════════════
        //  武器栏
        // ════════════════════════════════════════════════════

        public void EquipRange(WeaponConfig[] list)
        {
            if (list == null) return;

            for (int i = 0; i < list.Length; i++) Equip(list[i]);
        }

        /// <summary>装备一把武器（1 级）。已装备或没空位返回 false。</summary>
        public bool Equip(WeaponConfig weapon)
        {
            if (weapon == null) return false;

            if (Index(weapon) >= 0) return false;

            if (!HasFreeSlot) return false;

            weapons.Add(new WeaponRuntime(weapon));
            equipped.Add(weapon);

            // 新武器先冷却一半，避免一次全部打出去形成爆发峰值
            nextReady.Add(Time.time + weapon.SafeCooldown * 0.5f * RelicCooldownScale);

            GameEvents.RaiseWeaponsChanged();

            return true;
        }

        /// <summary>
        /// 按位置替换武器：旧的运行时（含配件）直接 Dispose，不返还、不保留。
        /// 用在「武器栏满了，选一个替换」的流程里。
        /// </summary>
        public bool ReplaceWeaponAt(int index, WeaponConfig weapon)
        {
            if (weapon == null) return false;
            if (index < 0 || index >= weapons.Count) return false;

            var old = weapons[index];

            if (old != null)
            {
                // 丢掉旧武器时，把它的环绕体一起清掉，
                // 否则会留下一个永远转的贴图（外形还在但已经没伤害来源）。
                if (old.Source != null && old.Source.type == WeaponType.Orbit)
                {
                    OrbitWeapon.Release(old.Source.weaponId);
                }

                old.Dispose();
                old = null;
            }

            weapons[index] = new WeaponRuntime(weapon);
            equipped[index] = weapon;
            nextReady[index] = Time.time + weapon.SafeCooldown * 0.5f * RelicCooldownScale;

            GameEvents.RaiseWeaponsChanged();

            return true;
        }

        public bool Has(WeaponConfig weapon) => weapon != null && Index(weapon) >= 0;

        private int Index(WeaponConfig weapon)
        {
            if (weapon == null) return -1;

            for (int i = 0; i < weapons.Count; i++)
            {
                if (weapons[i] != null && weapons[i].Source == weapon) return i;
            }

            return -1;
        }

        /// <summary>返回武器等级，未装备返回 0</summary>
        public int GetLevel(WeaponConfig weapon)
        {
            int index = Index(weapon);

            return index >= 0 ? weapons[index].Level : 0;
        }

        /// <summary>升一级。已满级或未装备返回 false。</summary>
        public bool LevelUp(WeaponConfig weapon)
        {
            int index = Index(weapon);

            if (index < 0) return false;

            if (weapons[index].Level >= EffectiveMaxLevel) return false;

            weapons[index].Level++;

            GameEvents.RaiseWeaponsChanged();

            return true;
        }

        /// <summary>该武器能否再升级（同时过滤伤害与冷却均已触顶的零收益等级）</summary>
        public bool CanLevelUp(WeaponConfig weapon)
        {
            int level = GetLevel(weapon);
            if (level <= 0 || level >= EffectiveMaxLevel) return false;

            return DamageScale(level + 1) > DamageScale(level)
                || CooldownScale(level + 1) < CooldownScale(level);
        }

        // ════════════════════════════════════════════════════
        //  配件
        // ════════════════════════════════════════════════════

        /// <summary>取某把武器的运行时（含配件）。没有返回 null。</summary>
        public WeaponRuntime GetRuntime(WeaponConfig weapon)
        {
            int index = Index(weapon);

            return index >= 0 ? weapons[index] : null;
        }

        /// <summary>
        /// 找一个能装下该配件的武器（优先槽位最少的）。
        /// 找不到返回 null —— 调用方据此决定是否给出这个选项。
        /// </summary>
        public WeaponRuntime FindReceiverFor(WeaponPartConfig part)
        {
            if (part == null) return null;

            WeaponRuntime best = null;

            for (int i = 0; i < weapons.Count; i++)
            {
                var r = weapons[i];

                if (r == null) continue;

                if (!part.Fits(r.Source)) continue;

                if (r.HasPart(part)) continue;

                if (!r.HasFreePartSlot) continue;

                if (best == null || r.PartCount < best.PartCount) best = r;
            }

            return best;
        }

        /// <summary>装上一个配件。返回失败原因（成功返回 null）。</summary>
        public string AddPart(WeaponPartConfig part)
        {
            var receiver = FindReceiverFor(part);

            if (receiver == null) return "没有可用的配件槽";

            string error = receiver.TryAddPart(part);

            if (error == null) GameEvents.RaiseWeaponsChanged();

            return error;
        }

        /// <summary>给指定武器装配件</summary>
        public string AddPart(WeaponConfig weapon, WeaponPartConfig part)
        {
            var runtime = GetRuntime(weapon);

            if (runtime == null) return "武器未装备";

            string error = runtime.TryAddPart(part);

            if (error == null) GameEvents.RaiseWeaponsChanged();

            return error;
        }

        /// <summary>替换指定武器某个槽位的配件。返回失败原因（成功返回 null）。</summary>
        public string ReplacePart(WeaponConfig weapon, int slotIndex, WeaponPartConfig part)
        {
            var runtime = GetRuntime(weapon);

            if (runtime == null) return "武器未装备";

            if (part == null) return "配件为空";

            if (!part.Fits(runtime.Source)) return $"{part.displayName} 不适用于 {runtime.Source.displayName}";

            if (runtime.HasPart(part)) return "同名配件不能重复装备";

            if (slotIndex < 0 || slotIndex >= runtime.PartCount) return "配件槽位无效";

            runtime.ReplacePart(slotIndex, part);
            GameEvents.RaiseWeaponsChanged();

            return null;
        }

        /// <summary>
        /// 找出所有可接收该配件的武器（含满槽可替换的武器，按单武器去重，允许跨武器重复装备）。
        /// 供「让玩家自己选装哪把 / 替换哪个槽位」的交互用。
        /// </summary>
        public List<WeaponRuntime> FindReceivers(WeaponPartConfig part)
        {
            var list = new List<WeaponRuntime>(4);

            if (part == null) return list;

            for (int i = 0; i < weapons.Count; i++)
            {
                var r = weapons[i];

                if (r == null) continue;

                if (!part.Fits(r.Source)) continue;

                if (r.HasPart(part)) continue;

                list.Add(r);
            }

            return list;
        }

        /// <summary>是否至少有一把武器能直接装入（有空槽，无需替换）</summary>
        public bool HasFreeReceiver(WeaponPartConfig part) => FindReceiverFor(part) != null;

        /// <summary>还有武器能装入或替换该配件吗（三选一用来过滤选项）</summary>
        public bool CanAcquire(WeaponPartConfig part) => FindReceivers(part).Count > 0;

        /// <summary>
        /// 全部武器配件叠加的「击杀额外经验比例」。
        ///
        /// 【为什么求和，而不是只算击杀的那把武器】
        ///  击杀结算发生在 EnemySpawner，那里拿不到「是哪把武器打死的」
        ///  （敌人可能死于毒潭、燃烧、冰爆，这些都不挂武器）。
        ///  所以按装备中所有武器的该属性之和算 ——
        ///  玩家视角也说得通：带了这个配件，杀怪就给更多钱。
        /// </summary>
        public float TotalXpOnKillPct
        {
            get
            {
                float sum = 0f;

                for (int i = 0; i < weapons.Count; i++)
                {
                    if (weapons[i] != null) sum += weapons[i].XpOnKillPct;
                }

                return sum;
            }
        }

        // ════════════════════════════════════════════════════
        //  每帧
        // ════════════════════════════════════════════════════

        private void Update()
        {
            if (player == null || !player.IsAlive) return;

            CurrentTarget = FindNearestEnemy();

            if (CurrentTarget != null)
            {
                Vector2 to = CurrentTarget.Position - player.Position;

                if (to.sqrMagnitude > 0.0001f) aimDirection = to.normalized;
            }

            float now = Time.time;

            TickPendingStrikes();

            for (int i = 0; i < weapons.Count; i++)
            {
                var runtime = weapons[i];

                if (runtime == null || runtime.Effective == null) continue;

                // 环绕武器只需持续维护环绕体，不依赖目标且不 20Hz 刷 Fired 事件
                if (runtime.Effective.type == WeaponType.Orbit)
                {
                    OrbitWeapon.Ensure(runtime, runtime.Effective);
                    continue;
                }

                if (now < nextReady[i]) continue;

                // 每把武器开火前重新确认目标存活（前一把武器可能刚把它秒杀）
                if (CurrentTarget == null || !CurrentTarget.IsAlive)
                {
                    CurrentTarget = FindNearestEnemy();

                    if (CurrentTarget == null) continue;

                    Vector2 to = CurrentTarget.Position - player.Position;

                    if (to.sqrMagnitude > 0.0001f) aimDirection = to.normalized;
                }

                Fire(runtime);

                // 凤凰流 4-3 + 道具攻速 + 道具冷却缩减 + 圣遗物冷却倍率 + 命中缓存冷却缩减
                float cooldown = runtime.Effective.SafeCooldown
                    * ComputeCooldownMultiplier(player, runtime.Level)
                    * runtime.ActiveHitStreakCooldownScale(now);

                nextReady[i] = now + Mathf.Max(0.05f, cooldown);
            }
        }

        private static float DamageScale(int level)
        {
            int lv = Mathf.Max(1, level);
            if (lv <= MaxLevel) return 1f + DamagePerLevel * (lv - 1);

            float baseAtCap = 1f + DamagePerLevel * (MaxLevel - 1);
            float growth = Mathf.Pow(BreakthroughDamageFactor, lv - MaxLevel);
            if (!float.IsFinite(growth)) return MaxDamageScale;

            float total = baseAtCap * growth;
            return float.IsFinite(total) ? Mathf.Min(MaxDamageScale, total) : MaxDamageScale;
        }

        private static float CooldownScale(int level)
        {
            return Mathf.Max(MinCooldownScale, 1f - CooldownPerLevel * Mathf.Max(0, level - 1));
        }

        /// <summary>给 UI 用：某等级的伤害系数</summary>
        public static float DamageScaleOf(int level) => DamageScale(level);

        /// <summary>给 UI 用：某等级的冷却系数</summary>
        public static float CooldownScaleOf(int level) => CooldownScale(level);

        /// <summary>计算等级、攻速、饰品冷却缩减与圣遗物冷却叠乘后的总冷却倍率。</summary>
        public static float ComputeCooldownMultiplier(PlayerController player, int level)
        {
            float scale = CooldownScale(level);

            if (player == null) return scale;

            float attackSpeed = player.BurningStateAttackSpeed + player.TrinketAttackSpeed;
            float speedScale = attackSpeed > 0f ? 1f / (1f + attackSpeed) : 1f;
            float trinketCdr = Mathf.Max(0.05f, 1f - player.TrinketCooldownReduction);

            return scale * speedScale * trinketCdr * RelicState.EffectiveCooldownScale(player);
        }

        /// <summary>
        /// 环绕武器无单次开火 CD，将配件冷却、伤害间隔、武器等级冷却、攻速与圣遗物冷却
        /// 统一折算为等效输出频率倍率（1 / cooldownScale）。
        /// </summary>
        public static float ComputeOrbitRateScale(PlayerController player, WeaponRuntime runtime)
        {
            int level = runtime != null ? runtime.Level : 1;
            float partCd = runtime != null ? runtime.CooldownModifierScale : 1f;
            float interval = runtime != null ? runtime.DamageIntervalModifierScale : 1f;
            float streakCd = runtime != null ? runtime.ActiveHitStreakCooldownScale(Time.time) : 1f;
            float globalCd = ComputeCooldownMultiplier(player, level);

            float combined = Mathf.Max(MinOrbitCooldownScale, partCd * interval * streakCd * globalCd);
            return 1f / combined;
        }

        /// <summary>给 UI 用的一行摘要，例如「墨水挥砍 Lv.2 [3/5]」</summary>
        public string Describe()
        {
            if (weapons.Count == 0) return "空手";

            var sb = new System.Text.StringBuilder(64);

            for (int i = 0; i < weapons.Count; i++)
            {
                if (weapons[i] == null) continue;

                if (sb.Length > 0) sb.Append(" · ");

                sb.Append(weapons[i].Describe());
            }

            return sb.ToString();
        }

        private EnemyAI FindNearestEnemy()
        {
            if (EnemyAI.Active.Count == 0) return null;

            var cam = GameBootstrap.Instance != null ? GameBootstrap.Instance.MainCamera : null;

            float searchRadius = 20f;

            if (cam != null)
            {
                float halfHeight = cam.orthographicSize;
                float halfWidth = halfHeight * Mathf.Max(0.1f, cam.aspect);

                searchRadius = Mathf.Sqrt(halfWidth * halfWidth + halfHeight * halfHeight) + 2f;
            }

            return EnemyAI.FindNearest(player.Position, searchRadius);
        }

        // ════════════════════════════════════════════════════
        //  开火
        // ════════════════════════════════════════════════════

        private void Fire(WeaponRuntime runtime)
        {
            if (runtime != null && Fired != null) Fired(runtime.Source);

            var weapon = runtime.Effective;

            if (weapon == null) return;

            float baseDamage = WeaponDamage.ComputeBaseDamage(player, runtime, weapon);

            // 配件：攻击方向随机
            Vector2 dir = runtime.RandomDirection
                ? Random.insideUnitCircle.normalized
                : aimDirection;

            // 第一刀立刻打出
            FireOnce(runtime, weapon, baseDamage, dir);

            // 配件「双持」：第二刀隔一小段时间再打。
            //
            // 【为什么不能同帧打两下】
            //  同一帧打出两次，两个扇形/两批子弹完全重叠，
            //  玩家只看到"一次更亮的攻击"，根本感觉不到双持。
            //  隔 0.12 秒才有"啪啪两下"的手感，也才看得出是两段伤害。
            if (runtime.ExtraStrike)
            {
                pendingStrikes.Add(new PendingStrike
                {
                    runtime = runtime,
                    weapon = weapon,
                    damage = baseDamage,
                    direction = dir,
                    at = Time.time + ExtraStrikeDelay,
                });
            }
        }

        /// <summary>「双持」第二刀的延迟（秒）</summary>
        private const float ExtraStrikeDelay = 0.12f;

        /// <summary>一次待执行的追击</summary>
        private struct PendingStrike
        {
            public WeaponRuntime runtime;
            public WeaponConfig weapon;
            public float damage;
            public Vector2 direction;
            public float at;
        }

        private readonly List<PendingStrike> pendingStrikes = new List<PendingStrike>(8);

        /// <summary>处理延迟的第二刀</summary>
        private void TickPendingStrikes()
        {
            if (pendingStrikes.Count == 0) return;

            float now = Time.time;

            for (int i = pendingStrikes.Count - 1; i >= 0; i--)
            {
                var s = pendingStrikes[i];

                if (now < s.at) continue;

                pendingStrikes.RemoveAt(i);

                if (s.runtime == null || s.weapon == null) continue;

                // 玩家已死或武器已卸下就不再补刀
                if (player == null || !player.IsAlive || !weapons.Contains(s.runtime)) continue;

                FireOnce(s.runtime, s.weapon, s.damage, s.direction);
            }
        }

        private void FireOnce(WeaponRuntime runtime, WeaponConfig weapon, float damage, Vector2 dir)
        {
            switch (weapon.type)
            {
                case WeaponType.Melee:
                    MeleeSweep.Sweep(player.Position, dir, weapon, damage, player.gameObject, runtime);

                    // 圣遗物「哈基米」：近战额外一段（反向补扫）
                    if (RelicState.ExtraStrike > 0)
                    {
                        MeleeSweep.Sweep(player.Position, -dir, weapon, damage * 0.75f, player.gameObject, runtime);
                    }

                    break;

                case WeaponType.Barrage:
                    FireBarrage(weapon, damage, dir, runtime);
                    break;

                case WeaponType.Pierce:
                    FirePierce(weapon, damage, dir, runtime);

                    // 圣遗物「哈基米」：贯穿额外一段（侧向补一发）
                    if (RelicState.ExtraStrike > 0)
                    {
                        Vector2 side = new Vector2(-dir.y, dir.x);

                        Projectile.Launch(
                            player.Position + side * (player.Radius + 0.15f),
                            side,
                            weapon,
                            damage * 0.75f,
                            player.gameObject,
                            runtime);
                    }

                    break;

                case WeaponType.Ground:
                    FireGround(weapon, damage, dir, runtime);
                    break;

                case WeaponType.C4:
                    FireC4(weapon, damage, dir, runtime);
                    break;

                case WeaponType.Orbit:
                    OrbitWeapon.Ensure(runtime, weapon);
                    break;

                case WeaponType.Boomerang:
                    FireBoomerang(weapon, damage, dir, runtime);
                    break;
            }

            // 配件：向反方向补一枪（弹幕类专属感觉，但通用实现更简单）
            if (runtime.ReverseShot)
            {
                Vector2 back = -dir;

                Projectile.Launch(
                    player.Position + back * (player.Radius + 0.15f),
                    back, weapon, damage, player.gameObject, runtime);
            }
        }

        private void FireBarrage(WeaponConfig weapon, float damage, Vector2 direction, WeaponRuntime runtime)
        {
            int count = Mathf.Max(1, weapon.count);

            float spread = Mathf.Clamp(weapon.angle, 0f, 180f);

            for (int i = 0; i < count; i++)
            {
                float t = count == 1 ? 0f : (i / (float)(count - 1) - 0.5f);
                float angle = t * spread;

                Vector2 dir = Quaternion.Euler(0f, 0f, angle) * direction;

                // 随机弹种（某科学的超计算机）：每发贴图与伤害都从表里随机取
                var sprite = PickAltSprite(weapon, out float mult);

                Projectile.Launch(
                    player.Position + dir * (player.Radius + 0.15f),
                    dir, weapon, damage * mult, player.gameObject, runtime, sprite);
            }
        }

        /// <summary>从随机弹种表里抽一个，返回贴图并给出这一发的伤害倍率。</summary>
        private static Sprite PickAltSprite(WeaponConfig weapon, out float multiplier)
        {
            multiplier = 1f;

            if (weapon == null || weapon.altProjectiles == null || weapon.altProjectiles.Length == 0) return null;

            int index = Random.Range(0, weapon.altProjectiles.Length);

            if (weapon.altDamageMultipliers != null && index < weapon.altDamageMultipliers.Length)
            {
                multiplier = Mathf.Max(0.01f, weapon.altDamageMultipliers[index]);
            }

            return weapon.altProjectiles[index];
        }

        private void FirePierce(WeaponConfig weapon, float damage, Vector2 direction, WeaponRuntime runtime)
        {
            int count = Mathf.Max(1, weapon.count);

            // 穿刺是「一条线」，多发时轻微错开，免得完全重叠看不出数量
            Vector2 perpendicular = new Vector2(-direction.y, direction.x);

            float spread = Mathf.Clamp(weapon.angle, 0f, 180f);

            for (int i = 0; i < count; i++)
            {
                float offset = count == 1 ? 0f : (i - (count - 1) * 0.5f) * 0.18f;

                // 散射角：配件可以给它加度数
                float t = count == 1 ? 0f : (i / (float)(count - 1) - 0.5f);

                Vector2 dir = Quaternion.Euler(0f, 0f, t * spread) * direction;

                Vector2 origin = player.Position + dir * (player.Radius + 0.15f)
                                + perpendicular * offset;

                Projectile.Launch(origin, dir, weapon, damage, player.gameObject, runtime);
            }
        }

        /// <summary>民用C4：扔到最近敌人脚下，3 秒后炸一圈。</summary>
        private void FireC4(WeaponConfig weapon, float damage, Vector2 direction, WeaponRuntime runtime)
        {
            var pl = player != null ? player : PlayerController.Instance;

            if (pl == null) return;

            C4Charge.Spawn(pl.Position, weapon.projectileSprite != null ? weapon.projectileSprite : weapon.icon,
                damage, (weapon.SafeRange * 0.9f + 0.8f) * 0.8f, weapon.SafeRange,
                pl.gameObject, weapon, runtime);
        }

        /// <summary>绿色圆圈：放出花环，飞到射程尽头折返。</summary>
        private void FireBoomerang(WeaponConfig weapon, float damage, Vector2 direction, WeaponRuntime runtime)
        {
            var pl = player != null ? player : PlayerController.Instance;

            if (pl == null) return;

            int count = Mathf.Max(1, weapon.count);
            float spread = weapon.angle > 0f ? Mathf.Clamp(weapon.angle, 0f, 180f) : (count > 1 ? 24f : 0f);
            var sprite = weapon.projectileSprite != null ? weapon.projectileSprite : weapon.icon;

            for (int i = 0; i < count; i++)
            {
                float t = count == 1 ? 0f : (i / (float)(count - 1) - 0.5f);
                Vector2 dir = Quaternion.Euler(0f, 0f, t * spread) * direction;

                BoomerangShot.Spawn(pl.transform, pl.Position, dir,
                    sprite, weapon.projectileSpeed, damage, weapon.range * 0.18f + 0.35f,
                    weapon.SafeRange, weapon.color, weapon, runtime);
            }
        }

        private void FireGround(WeaponConfig weapon, float damage, Vector2 direction, WeaponRuntime runtime)
        {
            if (CurrentTarget == null || !CurrentTarget.IsAlive) return;

            if (weapon.weaponId == "D_02")
            {
                FireWaterCup(weapon, damage, direction, runtime);
                return;
            }

            int count = Mathf.Max(1, weapon.count);

            float scatter = Mathf.Clamp(weapon.angle, 0f, 180f);

            // 地面伤害是「每跳」，一放就是好几跳，所以要打折，
            // 否则同屏三块地一秒能把精英怪烧穿。
            float perTick = damage * 0.4f;

            float tickInterval = weapon.damageInterval > 0f ? weapon.damageInterval : 0.5f;

            for (int i = 0; i < count; i++)
            {
                float t = count == 1 ? 0f : (i / (float)(count - 1) - 0.5f);
                float angle = t * scatter;

                Vector2 dir = Quaternion.Euler(0f, 0f, angle) * direction;

                Vector2 position = CurrentTarget.Position + dir * Random.Range(0f, weapon.SafeRange * 0.6f);

                GroundZone.SpawnPoison(
                    position, weapon.SafeRange, Mathf.Max(0.3f, weapon.duration),
                    perTick, tickInterval, player.gameObject, runtime);
            }
        }

        private void FireWaterCup(WeaponConfig weapon, float damage, Vector2 direction, WeaponRuntime runtime)
        {
            if (player == null || CurrentTarget == null || !CurrentTarget.IsAlive) return;

            int count = Mathf.Max(1, weapon.count);
            float scatter = Mathf.Clamp(weapon.angle > 0f ? weapon.angle : 50f, 0f, 180f);
            float tickInterval = weapon.damageInterval > 0f ? weapon.damageInterval : 0.5f;
            float duration = Mathf.Max(0.3f, weapon.duration);

            Vector2 origin = player.Position;
            Vector2 toTarget = CurrentTarget.Position - origin;
            float rawDist = toTarget.magnitude;
            float dist = Mathf.Clamp(rawDist, 0f, WaterCupLob.MaxThrowRange);

            Vector2 baseDir = runtime != null && runtime.RandomDirection
                ? (direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right)
                : (rawDist > 0.0001f ? toTarget / rawDist : (direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right));

            if (count > 1 || (runtime != null && runtime.RandomDirection))
            {
                dist = Mathf.Clamp(dist, 2.2f, WaterCupLob.MaxThrowRange);
            }

            var cupSprite = weapon.projectileSprite != null ? weapon.projectileSprite : weapon.icon;

            for (int i = 0; i < count; i++)
            {
                float t = count == 1 ? 0f : (i / (float)(count - 1) - 0.5f);
                Vector2 dir = Quaternion.Euler(0f, 0f, t * scatter) * baseDir;
                Vector2 land = origin + dir * dist;

                WaterCupLob.Spawn(
                    origin, land, cupSprite, weapon.groundSprite,
                    damage, weapon.SafeRange, duration, tickInterval,
                    player.gameObject, weapon, runtime);
            }
        }
    }
}
