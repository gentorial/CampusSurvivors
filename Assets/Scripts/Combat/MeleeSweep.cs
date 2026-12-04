using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 挥砍（范围近战）。
    ///
    /// 一次性完成两件事：
    ///   1. 对扇形范围内的敌人瞬间结算伤害
    ///   2. 播一个逐渐变淡的圆环特效，让玩家知道"这一下打到了"
    ///
    /// 【为什么先判距离再判角度】
    ///  距离判定便宜（一次平方比较），角度判定要除法。
    ///  先用便宜的筛掉绝大多数，同屏几十个敌人时省的是真实开销。
    /// </summary>
    public sealed class MeleeSweep : MonoBehaviour, IPoolable
    {
        private const int SortingOrder = 340;

        private SpriteRenderer sr;
        private Color baseColor;
        private bool hasSlashArt;
        private Vector3 baseScale = Vector3.one;
        private SpriteRenderer echo;
        private float age;
        private Vector2 slashDir = Vector2.right;

        private float lifeLeft;
        private float totalLife = 0.22f;

        private static readonly List<EnemyAI> buffer = new List<EnemyAI>(64);

        public static MeleeSweep Sweep(
            Vector2 center, Vector2 direction, WeaponConfig weapon,
            float damage, GameObject source, WeaponRuntime runtime = null)
        {
            var pool = ObjectPoolManager.Instance;

            if (pool == null) return null;

            var sweep = pool.Get(() => CreateEmpty(null));

            if (sweep == null) return null;

            Sfx.Play(Sfx.Swing, 0.35f, 0.1f);

            var w = weapon;

            float radius = w != null ? w.SafeRange : 2.5f;
            float halfAngleCos = w != null ? w.HalfAngleCos : -1f;

            sweep.transform.position = new Vector3(center.x, center.y, 0f);
            sweep.transform.localScale = Vector3.one * (radius * 2f);

            sweep.baseColor = w != null ? w.color : new Color(1f, 0.72f, 0.30f, 1f);
            sweep.totalLife = 0.22f;
            sweep.lifeLeft = sweep.totalLife;

            if (sweep.sr != null)
            {
                // 贴图本身已分层上色，这里保持白色，避免被武器色整体染平
                sweep.sr.color = sweep.hasSlashArt ? Color.white : sweep.baseColor;
            }

            sweep.slashDir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;

            if (sweep.hasSlashArt && sweep.sr != null && sweep.sr.sprite != null)
            {
                float ang = Mathf.Atan2(sweep.slashDir.y, sweep.slashDir.x) * Mathf.Rad2Deg;

                sweep.transform.rotation = Quaternion.Euler(0f, 0f, ang);

                // 刀光贴图里，弧的外缘半径 = 246/512 的贴图宽度。
                // 想让它正好等于武器射程，就按这个比例换算缩放。
                var spr = sweep.sr.sprite;
                float spriteWidth = spr.rect.width / Mathf.Max(0.01f, spr.pixelsPerUnit);
                const float arcOuterRatio = 246f / 512f;

                float arcOuterWorld = spriteWidth * arcOuterRatio;
                float scale = arcOuterWorld > 0.0001f ? radius / arcOuterWorld : 1f;

                sweep.transform.localScale = Vector3.one * scale;
                sweep.baseScale = Vector3.one * scale;
            }

            if (sweep.hasSlashArt)
            {
                Vector2 dirN = sweep.slashDir;
                float baseAng = Mathf.Atan2(dirN.y, dirN.x) * Mathf.Rad2Deg;

                for (int k = 0; k < 10; k++)
                {
                    float a = (baseAng + Random.Range(-58f, 58f)) * Mathf.Deg2Rad;
                    var sparkDir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    var at = center + sparkDir * (radius * Random.Range(0.55f, 0.95f));

                    FxKit.Sparks(at, 3, 2.4f, new Color(1f, 0.78f, 0.45f),
                        new Color(1f, 0.55f, 0.25f), 0.09f, 0.22f, sparkDir, 40f);
                }
            }

            sweep.gameObject.SetActive(true);

            int hits = sweep.ApplyDamage(center, direction, w, radius, halfAngleCos, damage, source, runtime);

            // 配件「命中 N 个以上敌人时增伤」：用这一刀的实际命中数判定
            runtime?.ReportCrowdHit(hits);

            return sweep;
        }

        private static MeleeSweep CreateEmpty(Transform parent)
        {
            var go = new GameObject("MeleeSweep");
            go.transform.SetParent(parent, false);

            var sweep = go.AddComponent<MeleeSweep>();

            var slashSprite = Resources.Load<Sprite>("Art/Weapons/slash");

            sweep.sr = SpriteFactory.CreateVisual("Visual", go.transform,
                slashSprite != null ? slashSprite : SpriteFactory.Ring,
                new Color(1f, 0.72f, 0.30f, 1f), SortingOrder);

            // 刀光贴图是“朝右”画的新月，按攻击方向旋转
            sweep.hasSlashArt = slashSprite != null;

            // 第二层残影：内层快弧，晚 0.05 秒出现、多转一点
            var innerSprite = Resources.Load<Sprite>("Art/Weapons/slash_inner");

            if (innerSprite != null)
            {
                var echoGo = new GameObject("Echo");
                echoGo.transform.SetParent(go.transform, false);

                sweep.echo = echoGo.AddComponent<SpriteRenderer>();
                sweep.echo.sprite = innerSprite;
                sweep.echo.sortingOrder = SortingOrder - 1;
                sweep.echo.color = new Color(1f, 1f, 1f, 0f);
            }

            return sweep;
        }

        private int ApplyDamage(
            Vector2 center, Vector2 direction, WeaponConfig weapon,
            float radius, float halfAngleCos, float damage, GameObject source,
            WeaponRuntime runtime)
        {
            Vector2 dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;

            var talents = TalentState.Current;
            var config = GameBootstrap.Instance != null ? GameBootstrap.Instance.Config : null;

            float sqrRadius = radius * radius;

            int hitCount = 0;

            for (int i = 0; i < EnemyAI.Active.Count; i++)
            {
                var enemy = EnemyAI.Active[i];

                if (enemy == null || !enemy.IsAlive) continue;

                Vector2 toEnemy = enemy.Position - center;

                // 用「半径 + 敌人半径」做判定，大体积敌人不会被漏掉
                float limit = radius + enemy.Radius;

                float distance = toEnemy.magnitude;

                if (distance > limit) continue;

                if (halfAngleCos > -1f && distance > 0.0001f)
                {
                    float cos = Vector2.Dot(toEnemy / distance, dir);

                    if (cos < halfAngleCos) continue;
                }

                var info = DamageInfo.Create(damage, source, enemy.Position);

                // 冰霜 / 火焰元素附加，两个核心可同时生效
                // 条件元素附加（对沉默 / 寒冷 / 燃烧 / 余烬 / 中毒目标有额外加成）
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

                if (weapon != null && weapon.knockbackChance > 0f
                    && Random.value < weapon.knockbackChance * info.TriggerFactor)
                {
                    info.KnockbackDirection = distance > 0.0001f ? toEnemy / distance : dir;
                    info.KnockbackForce = weapon.knockbackForce;
                }

                if (weapon != null && weapon.armorBreakChance > 0f
                    && Random.value < weapon.armorBreakChance * info.TriggerFactor)
                {
                    info.ArmorPierce = weapon.armorBreakValue;
                    info.ArmorPierceDuration = 3f;
                }

                if (config != null && Random.value < config.playerCritChance)
                {
                    // 只标记，倍率由 EnemyAI.TakeDamage 统一结算
                    info.IsCritical = true;
                }

                enemy.TakeDamage(info);

                hitCount++;

                // 命中反馈：小火花 + 一次白色闪
                FxKit.Hit(enemy.Position, baseColor, 0.9f);

                // 配件「每次命中获得经验」（A_D_014 灰烬税）

            }

            return hitCount;
        }

        public void OnSpawned()
        {
            gameObject.SetActive(true);
        }

        public void OnDespawned()
        {
            lifeLeft = 0f;
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            lifeLeft -= dt;

            if (lifeLeft <= 0f)
            {
                Recycle();
                return;
            }

            float t = Mathf.Clamp01(lifeLeft / totalLife);

            if (sr != null)
            {
                var c = baseColor;

                // 刀光：前段亮到接近白，后段快速淡出（有“闪”的感觉）
                float peak = Mathf.Clamp01(1f - Mathf.Abs(t - 0.75f) / 0.75f);
                c = Color.Lerp(c, Color.white, peak * 0.55f);
                c.a = baseColor.a * Mathf.Pow(t, 0.7f);

                sr.color = c;
            }

            if (hasSlashArt)
            {
                // 只做极轻微的扩散（8%），范围始终贴着判定半径
                transform.localScale = baseScale * Mathf.Lerp(0.94f, 1.02f, 1f - t);

                age += dt;

                if (echo != null)
                {
                    float e = Mathf.Clamp01((age - 0.05f) / Mathf.Max(0.01f, totalLife - 0.05f));

                    var ec = Color.white;
                    ec.a = Mathf.Sin(e * Mathf.PI) * 0.85f;
                    echo.color = ec;

                    float ang = Mathf.Atan2(slashDir.y, slashDir.x) * Mathf.Rad2Deg;
                    echo.transform.rotation = Quaternion.Euler(0f, 0f, ang - 8f - e * 10f);
                    echo.transform.localScale = Vector3.one * Mathf.Lerp(1.04f, 0.96f, e);
                }
            }
            else
            {
                transform.localScale *= 1f + 1.6f * dt;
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
