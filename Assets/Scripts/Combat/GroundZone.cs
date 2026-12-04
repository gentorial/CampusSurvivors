using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 地面区域：冰霜地面 / 毒潭共用一套逻辑。
    ///
    /// 【为什么两种地面合成一个类】
    ///  它们的生命周期完全一样（生成 → 每帧影响范围内敌人 → 到时回收），
    ///  差别只有「减速」还是「掉血」。合成一个类省一套对象池和一套 Update。
    ///
    /// 【为什么用扁平圆而不是真正的贴花】
    ///  本工程的判定全是距离遍历，圆最省事也最准；
    ///  视觉上就是一个半透明圆环，和逻辑完全一致。
    /// </summary>
    public sealed class GroundZone : MonoBehaviour, IPoolable
    {
        private const int SortingOrder = 120;

        private SpriteRenderer sr;
        private Transform visual;

        private bool isFrost;
        private float radius;
        private float lifeLeft;
        private float totalLife;
        private float slowAmount;

        private float damagePerTick;
        private float tickInterval;
        private float tickTimer;
        private GameObject source;
        private Color baseColor;

        /// <summary>true = 这个区域伤玩家（敌人技能放的毒潭）</summary>
        private bool damagesPlayer;

        /// <summary>生成这个区域的武器运行时（配件效果需要它）</summary>
        private WeaponRuntime runtime;

        private float nextColdTime;

        private static readonly List<EnemyAI> enemySnapshot = new List<EnemyAI>(64);

        // ════════════════════════════════════════════════════
        //  生成入口
        // ════════════════════════════════════════════════════

        /// <summary>冰霜地面：持续减速，满级天赋时还能叠加寒冷</summary>
        public static GroundZone SpawnFrost(Vector2 position, float radius, float duration, float slow)
        {
            var zone = Rent();

            if (zone == null) return null;

            zone.isFrost = true;
            zone.damagesPlayer = false;
            zone.runtime = null;
            zone.nextColdTime = 0f;
            zone.radius = Mathf.Max(0.2f, radius);
            zone.totalLife = Mathf.Max(0.1f, duration);
            zone.lifeLeft = zone.totalLife;
            zone.slowAmount = Mathf.Clamp01(slow);
            zone.damagePerTick = 0f;
            zone.tickInterval = 0f;
            zone.tickTimer = 0f;
            zone.source = null;
            zone.baseColor = new Color(0.45f, 0.80f, 1f, 0.30f);

            zone.ApplyTransform(position);

            return zone;
        }

        /// <summary>
        /// 敌方毒潭：玩家踩上去每秒掉血。
        ///
        /// 【和 SpawnPoison 的区别只在「伤谁」】
        ///  同一个绿色区域，玩家武器放的伤敌人，敌人技能放的伤玩家。
        ///  分成两个入口而不是加个 bool 参数，是因为调用点一眼就能看出
        ///  「这个池子是谁的」—— 加错方向会导致玩家被自己的毒毒死，
        ///  而且这种错很难在测试里发现（伤害数字看起来都正常）。
        /// </summary>
        public static GroundZone SpawnEnemyPoison(
            Vector2 position, float radius, float duration,
            float damagePerSecond, float tickInterval, GameObject source)
        {
            var zone = SpawnPoison(position, radius, duration, damagePerSecond, tickInterval, source);

            if (zone == null) return null;

            zone.damagesPlayer = true;
            zone.baseColor = new Color(0.55f, 0.80f, 0.30f, 0.40f);
            if (zone.sr != null) zone.sr.color = zone.baseColor;

            return zone;
        }

        /// <summary>毒潭：持续伤害（不吃防御力）</summary>
        public static GroundZone SpawnPoison(
            Vector2 position, float radius, float duration,
            float damagePerTick, float tickInterval, GameObject source,
            WeaponRuntime sourceRuntime = null)
        {
            var zone = Rent();

            if (zone == null) return null;

            zone.isFrost = false;
            zone.damagesPlayer = false;
            zone.nextColdTime = 0f;
            zone.radius = Mathf.Max(0.2f, radius);
            zone.totalLife = Mathf.Max(0.1f, duration);
            zone.lifeLeft = zone.totalLife;
            zone.slowAmount = 0f;
            zone.damagePerTick = Mathf.Max(0f, damagePerTick);
            zone.tickInterval = Mathf.Max(0.1f, tickInterval);
            zone.tickTimer = 0f;
            zone.source = source;
            zone.runtime = sourceRuntime;
            zone.baseColor = new Color(0.45f, 0.85f, 0.30f, 0.35f);

            zone.ApplyTransform(position);

            return zone;
        }

        private static GroundZone Rent()
        {
            var pool = ObjectPoolManager.Instance;

            if (pool == null)
            {
                Debug.LogError("[地面] 没有对象池，无法生成地面区域。");
                return null;
            }

            return pool.Get(() => CreateEmpty(null));
        }

        private static GroundZone CreateEmpty(Transform parent)
        {
            var go = new GameObject("GroundZone");
            go.transform.SetParent(parent, false);

            var zone = go.AddComponent<GroundZone>();

            zone.visual = go.transform;

            zone.sr = SpriteFactory.CreateVisual("Visual", go.transform, SpriteFactory.Circle,
                new Color(0.45f, 0.8f, 1f, 0.3f), SortingOrder);

            return zone;
        }

        private void ApplyTransform(Vector2 position)
        {
            transform.position = new Vector3(position.x, position.y, 0f);

            // 一张精灵 = 1 世界单位，所以直径直接填 2r
            transform.localScale = Vector3.one * (radius * 2f);

            if (sr != null) sr.color = baseColor;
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
            isFrost = false;
            damagesPlayer = false;
            damagePerTick = 0f;
            slowAmount = 0f;
            source = null;
            runtime = null;
            nextColdTime = 0f;
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            lifeLeft -= dt;

            // 尾巴 0.5 秒淡出，避免突然消失
            float fade = Mathf.Clamp01(lifeLeft / Mathf.Max(0.01f, Mathf.Min(0.5f, totalLife)));

            if (sr != null)
            {
                var c = baseColor;
                c.a = baseColor.a * Mathf.Clamp01(fade);
                sr.color = c;
            }

            if (lifeLeft <= 0f)
            {
                Recycle();
                return;
            }

            AffectEnemies(dt, Time.time);
        }

        private void AffectEnemies(float dt, float now)
        {
            var talents = TalentState.Current;

            // 计时按「区域」走，不按敌人走 ——
            // 否则站在毒潭里的敌人越多，每个人各自计时就会导致伤害翻几倍。
            tickTimer += dt;

            bool doDamage = !isFrost && damagePerTick > 0f && tickInterval > 0f && tickTimer >= tickInterval;

            if (doDamage) tickTimer = 0f;

            bool doCold = isFrost && now >= nextColdTime && talents != null
                && (talents.IsEffectMaxed(TalentEffect.FrostNova)
                    || talents.IsEffectMaxed(TalentEffect.FreezeGround));

            if (doCold)
            {
                // 设计文档：冰霜地面触发寒冷的内置 CD 是 1.7 秒
                nextColdTime = now + 1.7f;
            }

            float sqrRadius = radius * radius;
            Vector2 center = transform.position;

            // ── 敌方毒潭：只伤玩家 ──
            if (damagesPlayer)
            {
                if (!doDamage) return;

                var target = PlayerController.Instance;

                if (target == null || !target.IsAlive) return;

                if ((target.Position - center).sqrMagnitude > sqrRadius) return;

                var hit = DamageInfo.Create(damagePerTick, source, target.Position);
                hit.IsDot = true;
                hit.Element = ElementType.Fire;
                hit.Type = DamageType.Poison;

                target.TakeDamage(hit);

                return;
            }

            enemySnapshot.Clear();
            enemySnapshot.AddRange(EnemyAI.Active);

            for (int i = 0; i < enemySnapshot.Count; i++)
            {
                var enemy = enemySnapshot[i];

                if (enemy == null || !enemy.IsAlive) continue;

                if ((enemy.Position - center).sqrMagnitude > sqrRadius) continue;

                if (isFrost)
                {
                    // 冰霜地面：持续刷新减速
                    FrostSystem.ApplySlow(enemy, slowAmount, 0.25f);

                    if (doCold) FrostSystem.AddCold(enemy, 1, true);
                }
                else if (doDamage)
                {
                    WeaponDamage.ApplyDotHit(enemy, damagePerTick, source, enemy.Position, ElementType.Poison, runtime);
                }
            }
        }

        public void Recycle()
        {
            var pool = ObjectPoolManager.Instance;

            if (pool != null) pool.Release(this);
            else gameObject.SetActive(false);
        }
    }
}
