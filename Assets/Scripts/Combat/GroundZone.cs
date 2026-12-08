using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 地面区域：冰霜地面 / 毒潭 / Boss 持续危害地面（油渍、火痕、毒圈）共用一套对象池逻辑。
    /// </summary>
    public sealed class GroundZone : MonoBehaviour, IPoolable
    {
        private const int SortingOrder = 120;

        private static readonly List<GroundZone> Active = new List<GroundZone>(32);
        private static readonly System.Func<GroundZone> Factory = () => CreateEmpty(null);
        private static readonly List<EnemyAI> enemySnapshot = new List<EnemyAI>(64);
        private static bool resetHooked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            Active.Clear();
            enemySnapshot.Clear();
            resetHooked = false;
        }

        private SpriteRenderer sr;
        private bool inActiveList;
        private uint spawnId;

        private bool isFrost;
        private float radius;
        private float lifeLeft;
        private float totalLife;
        private float fadeDuration = 0.5f;
        private float slowAmount;

        private float damagePerTick;
        private float tickInterval;
        private float tickTimer;
        private ElementType dotElement = ElementType.Poison;
        private float playerHasteAmount;
        private float playerHasteGrace = 0.35f;
        private GameObject source;
        private Color baseColor;

        /// <summary>true = 这个区域伤玩家（敌人技能/Boss 放的毒潭、油渍、火痕）</summary>
        private bool damagesPlayer;

        /// <summary>生成这个区域的武器运行时（配件效果需要它）</summary>
        private WeaponRuntime runtime;

        private float nextColdTime;

        /// <summary>每次从对象池重新配置时自增，供 Boss 安全追踪并在回收前校验是否仍为同一实例。</summary>
        public uint SpawnId => spawnId;

        // ════════════════════════════════════════════════════
        //  生成入口
        // ════════════════════════════════════════════════════

        /// <summary>冰霜地面：持续减速，满级天赋时还能叠加寒冷。</summary>
        public static GroundZone SpawnFrost(Vector2 position, float radius, float duration, float slow)
        {
            var zone = Rent();
            if (zone == null) return null;

            zone.ConfigureBase(
                isFrost: true, damagesPlayer: false,
                radius: radius, duration: duration, fadeSeconds: 0.5f,
                slow: slow, damage: 0f, tick: 0f, immediateTick: false,
                src: null, sourceRuntime: null,
                sprite: SpriteFactory.Circle,
                color: new Color(0.45f, 0.80f, 1f, 0.30f),
                sortingOrder: SortingOrder,
                position: position, rotationDeg: 0f, customScale: null);

            return zone;
        }

        /// <summary>
        /// 敌方毒潭：玩家踩上去持续掉血（可选自定义贴图与颜色）。
        /// 与 SpawnPoison 分成两个入口，避免误伤方向配反。
        /// </summary>
        public static GroundZone SpawnEnemyPoison(
            Vector2 position, float radius, float duration,
            float damagePerSecond, float tickInterval, GameObject source,
            Sprite sprite = null, Color? color = null)
        {
            var zone = Rent();
            if (zone == null) return null;

            zone.ConfigureBase(
                isFrost: false, damagesPlayer: true,
                radius: radius, duration: duration, fadeSeconds: 0.5f,
                slow: 0f, damage: damagePerSecond, tick: tickInterval, immediateTick: false,
                src: source, sourceRuntime: null,
                sprite: sprite != null ? sprite : SpriteFactory.Circle,
                color: color ?? new Color(0.55f, 0.80f, 0.30f, 0.40f),
                sortingOrder: SortingOrder,
                position: position, rotationDeg: 0f, customScale: null);

            return zone;
        }

        /// <summary>
        /// 敌方/Boss 持续地面危害（油渍、火痕、毒圈等）：
        /// 立即触发首次判定、支持自定义贴图/旋转/非均匀缩放/层级与尾段淡出时长。
        /// </summary>
        public static GroundZone SpawnEnemyHazard(
            Vector2 position, float radius, float duration,
            float damagePerTick, float tickInterval, GameObject source,
            Sprite sprite = null, Color? color = null,
            int sortingOrder = 700, float rotationDeg = 0f,
            Vector2? customScale = null, float fadeDuration = 1f)
        {
            var zone = Rent();
            if (zone == null) return null;

            zone.ConfigureBase(
                isFrost: false, damagesPlayer: true,
                radius: radius, duration: duration, fadeSeconds: fadeDuration,
                slow: 0f, damage: damagePerTick, tick: tickInterval, immediateTick: true,
                src: source, sourceRuntime: null,
                sprite: sprite != null ? sprite : SpriteFactory.Circle,
                color: color ?? new Color(1f, 0.9f, 0.55f, 0.9f),
                sortingOrder: sortingOrder,
                position: position, rotationDeg: rotationDeg, customScale: customScale);

            return zone;
        }

        /// <summary>毒潭：持续伤害（不吃防御力）。</summary>
        public static GroundZone SpawnPoison(
            Vector2 position, float radius, float duration,
            float damagePerTick, float tickInterval, GameObject source,
            WeaponRuntime sourceRuntime = null)
        {
            var zone = Rent();
            if (zone == null) return null;

            zone.ConfigureBase(
                isFrost: false, damagesPlayer: false,
                radius: radius, duration: duration, fadeSeconds: 0.5f,
                slow: 0f, damage: damagePerTick, tick: tickInterval, immediateTick: false,
                src: source, sourceRuntime: sourceRuntime,
                sprite: SpriteFactory.Circle,
                color: new Color(0.45f, 0.85f, 0.30f, 0.35f),
                sortingOrder: SortingOrder,
                position: position, rotationDeg: 0f, customScale: null);

            return zone;
        }

        /// <summary>滚烫水渍（水杯投手）：对敌人持续减速并造成火焰持续伤害，同时给踩在其中的玩家加速。</summary>
        public static GroundZone SpawnScaldingWater(
            Vector2 position, float radius, float duration,
            float damagePerTick, float tickInterval,
            float enemySlow, float playerHaste,
            GameObject source, WeaponRuntime sourceRuntime = null,
            Sprite sprite = null, Color? color = null)
        {
            var zone = Rent();
            if (zone == null) return null;

            Color tint = color ?? (sprite != null
                ? new Color(1f, 1f, 1f, 0.75f)
                : new Color(0.36f, 0.80f, 1f, 0.30f));

            zone.ConfigureBase(
                isFrost: false, damagesPlayer: false,
                radius: radius, duration: duration, fadeSeconds: 0.55f,
                slow: enemySlow, damage: damagePerTick, tick: tickInterval, immediateTick: true,
                src: source, sourceRuntime: sourceRuntime,
                sprite: sprite != null ? sprite : SpriteFactory.Circle,
                color: tint,
                sortingOrder: SortingOrder,
                position: position, rotationDeg: 0f, customScale: null);

            zone.dotElement = ElementType.Fire;
            zone.playerHasteAmount = Mathf.Max(0f, playerHaste);
            zone.playerHasteGrace = 0.35f;

            return zone;
        }

        private void ConfigureBase(
            bool isFrost, bool damagesPlayer,
            float radius, float duration, float fadeSeconds,
            float slow, float damage, float tick, bool immediateTick,
            GameObject src, WeaponRuntime sourceRuntime,
            Sprite sprite, Color color, int sortingOrder,
            Vector2 position, float rotationDeg, Vector2? customScale)
        {
            spawnId++;

            this.isFrost = isFrost;
            this.damagesPlayer = damagesPlayer;
            this.radius = Mathf.Max(0.2f, radius);
            this.totalLife = Mathf.Max(0.1f, duration);
            this.lifeLeft = this.totalLife;
            this.fadeDuration = Mathf.Max(0.05f, fadeSeconds);
            this.slowAmount = Mathf.Clamp01(slow);
            this.damagePerTick = Mathf.Max(0f, damage);
            this.tickInterval = tick > 0f ? Mathf.Max(0.1f, tick) : 0f;
            this.tickTimer = immediateTick ? this.tickInterval : 0f;
            this.dotElement = ElementType.Poison;
            this.playerHasteAmount = 0f;
            this.playerHasteGrace = 0.35f;
            this.source = src;
            this.runtime = sourceRuntime;
            this.nextColdTime = 0f;
            this.baseColor = color;

            if (sr != null)
            {
                sr.sprite = sprite != null ? sprite : SpriteFactory.Circle;
                sr.sortingOrder = sortingOrder;
                sr.color = baseColor;
            }

            ApplyTransform(position, rotationDeg, customScale);
            if (!damagesPlayer) EnforcePlayerZoneCap();
            RegisterActive();
        }

        /// <summary>限制我方地面区域（水渍/冰面/毒潭）同屏总数，超限时回收最早的一块（绝不裁剪敌方危害区）。</summary>
        private static void EnforcePlayerZoneCap()
        {
            int cap = FxKit.MaxPlayerGroundZones;
            int playerCount = 0;
            for (int i = 0; i < Active.Count; i++)
            {
                var z = Active[i];
                if (z != null && !z.damagesPlayer) playerCount++;
            }

            while (playerCount >= cap)
            {
                GroundZone oldest = null;
                for (int i = 0; i < Active.Count; i++)
                {
                    var z = Active[i];
                    if (z != null && !z.damagesPlayer)
                    {
                        oldest = z;
                        break;
                    }
                }

                if (oldest == null) break;
                oldest.Recycle();
                playerCount--;
            }
        }

        private static GroundZone Rent()
        {
            var pool = ObjectPoolManager.Instance;

            if (pool == null)
            {
                Debug.LogError("[地面] 没有对象池，无法生成地面区域。");
                return null;
            }

            if (!resetHooked)
            {
                resetHooked = true;
                RunLifecycle.RegisterReset(RecycleAllActive);
                RunLifecycle.RegisterTransientCleaner(RecycleAllActive);
            }

            return pool.Get(Factory);
        }

        private static GroundZone CreateEmpty(Transform parent)
        {
            var go = new GameObject("GroundZone");
            go.transform.SetParent(parent, false);

            var zone = go.AddComponent<GroundZone>();
            zone.sr = SpriteFactory.CreateVisual("Visual", go.transform, SpriteFactory.Circle,
                new Color(0.45f, 0.8f, 1f, 0.3f), SortingOrder);

            return zone;
        }

        private void ApplyTransform(Vector2 position, float rotationDeg, Vector2? customScale)
        {
            transform.position = new Vector3(position.x, position.y, 0f);
            transform.rotation = rotationDeg != 0f
                ? Quaternion.Euler(0f, 0f, rotationDeg)
                : Quaternion.identity;

            if (customScale.HasValue)
            {
                transform.localScale = new Vector3(customScale.Value.x, customScale.Value.y, 1f);
            }
            else
            {
                float spriteSize = 1f;
                if (sr != null && sr.sprite != null)
                {
                    var b = sr.sprite.bounds.size;
                    spriteSize = Mathf.Max(0.01f, Mathf.Max(b.x, b.y));
                }

                transform.localScale = Vector3.one * ((radius * 2f) / spriteSize);
            }

            if (sr != null) sr.color = baseColor;
        }

        public static void RecycleAllActive()
        {
            for (int i = Active.Count - 1; i >= 0; i--)
            {
                var z = Active[i];
                if (z != null) z.Recycle();
                else Active.RemoveAt(i);
            }
        }

        private void RegisterActive()
        {
            if (inActiveList) return;
            inActiveList = true;
            Active.Add(this);
        }

        private void UnregisterActive()
        {
            if (!inActiveList) return;
            inActiveList = false;
            Active.Remove(this);
        }

        // ════════════════════════════════════════════════════
        //  生命周期
        // ════════════════════════════════════════════════════

        public void OnSpawned()
        {
            gameObject.SetActive(true);
        }

        public void OnDespawned()
        {
            UnregisterActive();
            isFrost = false;
            damagesPlayer = false;
            damagePerTick = 0f;
            slowAmount = 0f;
            dotElement = ElementType.Poison;
            playerHasteAmount = 0f;
            playerHasteGrace = 0.35f;
            fadeDuration = 0.5f;
            source = null;
            runtime = null;
            nextColdTime = 0f;
            transform.rotation = Quaternion.identity;

            if (sr != null)
            {
                sr.sprite = SpriteFactory.Circle;
                sr.sortingOrder = SortingOrder;
            }
        }

        private void OnDestroy()
        {
            UnregisterActive();
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            lifeLeft -= dt;

            if (GameBootstrap.IsRestarting) return;

            // 尾段淡出，避免突然消失
            float fadeSpan = Mathf.Max(0.01f, Mathf.Min(fadeDuration, totalLife));
            float fade = Mathf.Clamp01(lifeLeft / fadeSpan);

            if (sr != null)
            {
                var c = baseColor;
                c.a = baseColor.a * fade;
                sr.color = c;
            }

            if (lifeLeft <= 0f)
            {
                Recycle();
                return;
            }

            AffectTargets(dt, Time.time);
        }

        private void AffectTargets(float dt, float now)
        {
            var talents = TalentState.Current;

            // 计时按「区域」走，不按敌人走 ——
            // 否则站在毒潭里的敌人越多，每个人各自计时就会导致伤害翻几倍。
            tickTimer += dt;

            bool doDamage = !isFrost && damagePerTick > 0f && tickInterval > 0f && tickTimer >= tickInterval;

            if (doDamage) tickTimer = 0f;

            bool legacyFrostCold = talents != null
                && (talents.IsEffectMaxed(TalentEffect.FrostNova)
                    || talents.IsEffectMaxed(TalentEffect.FreezeGround));
            float frostGroundColdChance = talents != null ? talents.FrostGroundExtraStackChance : 0f;

            bool doCold = isFrost && now >= nextColdTime && (legacyFrostCold || frostGroundColdChance > 0f);

            if (doCold)
            {
                // 设计文档：冰霜地面触发寒冷的内置 CD 是 1.7 秒
                nextColdTime = now + 1.7f;
            }

            float sqrRadius = radius * radius;
            Vector2 center = transform.position;

            // ── 敌方区域：只伤玩家 ──
            if (damagesPlayer)
            {
                if (!doDamage) return;

                var target = PlayerController.Instance;

                if (target == null || !target.IsAlive) return;

                if ((target.Position - center).sqrMagnitude > sqrRadius) return;

                var hit = DamageInfo.Create(damagePerTick, source != null ? source : gameObject, target.Position);
                hit.IsDot = true;
                hit.Element = ElementType.Fire;
                hit.Type = DamageType.Poison;

                target.TakeDamage(hit);

                return;
            }

            if (playerHasteAmount > 0f)
            {
                var player = PlayerController.Instance;
                if (player != null && player.IsAlive && (player.Position - center).sqrMagnitude <= sqrRadius)
                {
                    player.ApplyMoveSpeedBoost(playerHasteAmount, playerHasteGrace);
                }
            }

            enemySnapshot.Clear();
            enemySnapshot.AddRange(EnemyAI.Active);

            for (int i = 0; i < enemySnapshot.Count; i++)
            {
                var enemy = enemySnapshot[i];

                if (enemy == null || !enemy.IsAlive) continue;

                if ((enemy.Position - center).sqrMagnitude > sqrRadius) continue;

                if (slowAmount > 0f)
                {
                    // 持续刷新减速（EnemyStatus.ExtraSlow 为 TimedMaxStat，多滩不叠加）
                    enemy.Status.ApplySlow(slowAmount, 0.25f);
                }

                if (isFrost)
                {
                    // 冰 3-4（蜜罐标记）：标记敌人正处于冰霜地面上
                    if (now + 0.25f > enemy.Status.FrostGroundUntil)
                    {
                        enemy.Status.FrostGroundUntil = now + 0.25f;
                    }

                    if (doCold && (legacyFrostCold || Random.value < frostGroundColdChance))
                    {
                        FrostSystem.AddCold(enemy, 1, true);
                    }
                }
                else if (doDamage)
                {
                    WeaponDamage.ApplyDotHit(enemy, damagePerTick, source, enemy.Position, dotElement, runtime);
                }
            }
        }

        public void Recycle()
        {
            UnregisterActive();
            var pool = ObjectPoolManager.Instance;

            if (pool != null) pool.Release(this);
            else gameObject.SetActive(false);
        }
    }
}
