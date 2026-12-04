using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 玩家投射物（墨水弹 / 穿刺弹共用）。
    ///
    /// 命中判定用「距离遍历 EnemyAI.Active」而不是物理 trigger，
    /// 这样不需要任何 Collider / 层配置，也不会出现
    /// 「明明是 Trigger 但 queriesHitTriggers 关了就永远打不中」这类静默失效。
    ///
    /// 数值全部来自 WeaponConfig：穿透、击退概率、破甲概率都在这算，
    /// 加一把新投射物武器只需要新建一个 .asset。
    /// </summary>
    public sealed class Projectile : MonoBehaviour, IPoolable
    {
        private const int SortingOrder = 320;

        private SpriteRenderer sr;
        private float trailMark;
        private Color bulletColor = Color.white;
        private float bulletSize = 0.2f;

        private WeaponConfig weapon;
        private GameObject owner;

        private Vector2 velocity;
        private float damage;
        private float lifeLeft;
        private float radius = 0.16f;

        private int pierceLeft;

        /// <summary>发射来源的武器运行时（配件效果需要它）</summary>
        private WeaponRuntime runtime;

        /// <summary>这颗子弹本次已经命中几个敌人（配件：命中多敌增伤）</summary>
        private int hitCount;

        private readonly HashSet<EnemyAI> alreadyHit = new HashSet<EnemyAI>();

        public static Projectile Launch(
            Vector2 position, Vector2 direction, WeaponConfig weapon,
            float damage, GameObject owner, WeaponRuntime sourceRuntime = null,
            Sprite spriteOverride = null)
        {
            var pool = ObjectPoolManager.Instance;

            if (pool == null) return null;

            var proj = pool.Get(() => CreateEmpty(null));

            if (proj == null) return null;

            Vector2 dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;

            float speed = weapon != null && weapon.projectileSpeed > 0f ? weapon.projectileSpeed : 13f;

            proj.transform.position = new Vector3(position.x, position.y, 0f);
            proj.velocity = dir * speed;
            proj.damage = Mathf.Max(0f, damage);
            proj.weapon = weapon;
            proj.owner = owner;

            // 射程 / 速度 = 存活时间（武器表里给的是射程）
            float range = weapon != null ? weapon.SafeRange : 10f;
            proj.lifeLeft = Mathf.Clamp(range / Mathf.Max(0.1f, speed), 0.2f, 6f);

            proj.pierceLeft = weapon != null ? weapon.pierce : 0;

            proj.alreadyHit.Clear();

            proj.runtime = sourceRuntime;
            proj.hitCount = 0;

            if (proj.sr != null)
            {
                // 弹道美术可选：武器资产里拖了图就用图，否则用武器颜色的纯色圆
                var tint = weapon != null ? weapon.color : new Color(0.35f, 0.65f, 1f, 1f);

                var bulletSprite = spriteOverride != null
                    ? spriteOverride
                    : (weapon != null ? weapon.projectileSprite : null);

                ArtResolver.Apply(
                    proj.sr,
                    bulletSprite,
                    SpriteFactory.Circle,
                    tint,
                    SortingOrder);

                // 用专属贴图时保持原色（白色），不要被武器颜色染成一片蓝
                if (bulletSprite != null && proj.sr != null)
                {
                    proj.sr.color = Color.white;
                }

                // 有贴图时统一定尺寸
                if (bulletSprite != null)
                {
                    var b = bulletSprite.bounds.size;
                    float biggest = Mathf.Max(b.x, b.y);

                    if (biggest > 0.0001f) proj.transform.localScale = Vector3.one * (0.61f / biggest);
                }

                proj.bulletColor = tint;
                proj.bulletSize = Mathf.Max(0.16f, proj.transform.localScale.x);

                // 颜色层次：贴图下面垫一层武器色光晕
                var glow = proj.transform.Find("GlowLayer");

                if (glow == null)
                {
                    var glowGo = new GameObject("GlowLayer");
                    glowGo.transform.SetParent(proj.transform, false);
                    glow = glowGo.transform;

                    var gsr = glowGo.AddComponent<SpriteRenderer>();
                    gsr.sprite = SpriteFactory.Circle;
                    gsr.sortingOrder = SortingOrder - 1;

                    glow.localScale = Vector3.one * 2.1f;
                }

                var glowSr = glow.GetComponent<SpriteRenderer>();

                if (glowSr != null)
                {
                    glowSr.color = new Color(tint.r, tint.g, tint.b, 0.35f);
                }
            }

            proj.gameObject.SetActive(true);

            return proj;
        }

        private static Projectile CreateEmpty(Transform parent)
        {
            var go = new GameObject("Projectile");
            go.transform.SetParent(parent, false);

            var proj = go.AddComponent<Projectile>();

            proj.sr = SpriteFactory.CreateVisual("Visual", go.transform, SpriteFactory.Circle,
                new Color(0.35f, 0.65f, 1f, 1f), SortingOrder);

            proj.transform.localScale = Vector3.one * (proj.radius * 2f);

            return proj;
        }

        public void OnSpawned()
        {
            gameObject.SetActive(true);
        }

        public void OnDespawned()
        {
            weapon = null;
            owner = null;
            velocity = Vector2.zero;
            damage = 0f;
            alreadyHit.Clear();
        }

        private void TrailTick()
        {
            trailMark -= Time.deltaTime;

            if (trailMark > 0f) return;

            trailMark = 0.035f;

            BulletFx.Trail(transform.position, sr != null ? sr.sprite : null, bulletColor,
                bulletSize * 0.9f, sr != null ? sr.sortingOrder : 1000);
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            transform.position += (Vector3)(velocity * dt);

            TrailTick();

            lifeLeft -= dt;

            if (lifeLeft <= 0f)
            {
                BulletFx.Burst(transform.position, bulletColor, bulletSize);

                Recycle();
                return;
            }

            CheckHits();
        }

        private void CheckHits()
        {
            var list = EnemyAI.Active;

            Vector2 self = transform.position;

            for (int i = list.Count - 1; i >= 0; i--)
            {
                var enemy = list[i];

                if (enemy == null || !enemy.IsAlive) continue;

                if (alreadyHit.Contains(enemy)) continue;

                float hitDistance = radius + enemy.Radius;

                if ((enemy.Position - self).sqrMagnitude > hitDistance * hitDistance) continue;

                alreadyHit.Add(enemy);

                ApplyHit(enemy);

                // 命中反馈：院士发射器走专属四帧爆炸 + 范围溅射，其它武器用常规爆点
                if (weapon != null && weapon.weaponId == "G_01")
                {
                    G01Explosion.Play(enemy.Position, 2.53f);
                    Splash(enemy.Position, enemy);

                    Recycle();
                    return;
                }
                else
                {
                    BulletFx.Burst(enemy.Position, bulletColor, bulletSize);
                }

                // 穿透次数用完就消失。-1 = 无限
                if (pierceLeft == 0)
                {
                    Recycle();
                    return;
                }

                if (pierceLeft > 0) pierceLeft--;
            }
        }

        /// <summary>
        /// 院士发射器：命中第一个敌人后，以命中点为圆心 2.2 米内**所有敌人同等伤害**。
        /// 被直接命中的那只已经由 ApplyHit 结算过，这里跳过它，避免打两次。
        /// </summary>
        private void Splash(Vector2 center, EnemyAI direct)
        {
            const float radius = 2.53f;
            const float ratio = 1f;

            for (int i = EnemyAI.Active.Count - 1; i >= 0; i--)
            {
                var e = EnemyAI.Active[i];

                if (e == null || !e.IsAlive || e == direct) continue;

                if ((e.Position - center).sqrMagnitude > radius * radius) continue;

                var info = DamageInfo.Create(damage * ratio, gameObject, center);
                e.TakeDamage(info);
            }
        }

        private void ApplyHit(EnemyAI enemy)
        {
            var talents = TalentState.Current;
            var config = GameBootstrap.Instance != null ? GameBootstrap.Instance.Config : null;

            var info = DamageInfo.Create(damage, owner, enemy.Position);

            // 元素附加：冰 / 火 / 毒三个核心可同时装，
            // 条件加成（对沉默/寒冷/燃烧/余烬/中毒目标）由 ComputePortions 统一算
            if (talents != null)
            {
                talents.ComputePortions(enemy, out float fp, out float fip, out float pp, out float ep);

                info.FrostPortion = fp;
                info.FirePortion = fip;
                info.PoisonPortion = pp;
                    info.ElectricPortion = ep;
            }

            info.TriggerFactor = (weapon != null ? weapon.triggerFactor : 1f)
                    * 1.4f                                  // 元素触发概率整体 +40%
                    * (1f + RelicState.ElementalApplyPct);   // 圣遗物：元素状态附加率

            // 击退：概率触发，强度来自武器表
            if (weapon != null && weapon.knockbackChance > 0f
                && Random.value < weapon.knockbackChance * info.TriggerFactor)
            {
                info.KnockbackDirection = velocity.sqrMagnitude > 0.0001f ? velocity.normalized : Vector2.right;
                info.KnockbackForce = weapon.knockbackForce;
            }

            // 破甲：概率触发
            if (weapon != null && weapon.armorBreakChance > 0f
                && Random.value < weapon.armorBreakChance * info.TriggerFactor)
            {
                info.ArmorPierce = weapon.armorBreakValue;
                info.ArmorPierceDuration = 3f;
            }

            // 暴击：只标记，倍率由 EnemyAI.TakeDamage 统一结算
            if (config != null && Random.value < config.playerCritChance)
            {
                info.IsCritical = true;
            }

            enemy.TakeDamage(info);

            hitCount++;

            // 配件「命中 N 个以上敌人时增伤」：穿透武器靠这条生效。
            // 以前只有近战统计命中数，穿甲弹头装在穿透武器上等于白买。
            runtime?.ReportCrowdHit(hitCount);

            // 配件「每次命中获得经验」。地面武器走 GroundZone，
            // 投射物武器必须在这里单独给，否则灰烬税类的效果只对近战有效。

        }

        public void Recycle()
        {
            var pool = ObjectPoolManager.Instance;

            if (pool != null) pool.Release(this);
            else gameObject.SetActive(false);
        }
    }
}
