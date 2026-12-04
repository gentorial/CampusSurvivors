using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 环绕武器：本体（蜗壳 / 无人机）绕着玩家公转，
    ///  · 碰到敌人按 damageInterval 持续造成伤害
    ///  · orbitBlocksBullets = true 时，还会吞掉进入范围的敌人子弹（E_02 的"阻挡"）
    ///
    /// 生命周期跟着 WeaponRuntime 走：同一把武器只建一次，之后只更新参数。
    /// </summary>
    public sealed class OrbitWeapon : MonoBehaviour
    {
        private const int SortingOrder = 1300;

        private static readonly List<EnemyAI> EnemyBuffer = new List<EnemyAI>(64);
        private static readonly List<EnemyProjectile> BulletBuffer = new List<EnemyProjectile>(32);

        private PlayerController player;
        private WeaponConfig weapon;
        private WeaponRuntime runtime;
        private bool loggedFirstHit;
        private SpriteRenderer sr;
        private Transform visual;
        private float angle;
        private float hitTimer;

        private static readonly Dictionary<string, OrbitWeapon> Instances =
            new Dictionary<string, OrbitWeapon>();

        /// <summary>武器被丢掉/替换时，把它的环绕体一起销毁。</summary>
        public static void Release(string weaponId)
        {
            if (string.IsNullOrEmpty(weaponId)) return;

            if (Instances.TryGetValue(weaponId, out var orbit))
            {
                Instances.Remove(weaponId);

                if (orbit != null) Object.Destroy(orbit.gameObject);
            }
        }

        /// <summary>清掉所有没人装备的环绕体（保险：换图/重开时调用）。</summary>
        public static void ReleaseAll()
        {
            foreach (var kv in Instances)
            {
                if (kv.Value != null) Object.Destroy(kv.Value.gameObject);
            }

            Instances.Clear();
        }

        public static OrbitWeapon Ensure(WeaponRuntime runtime, WeaponConfig cfg)
        {
            if (cfg == null) return null;

            if (Instances.TryGetValue(cfg.weaponId, out var existing) && existing != null)
            {
                existing.Refresh(runtime, cfg);
                return existing;
            }

            var player = PlayerController.Instance;

            if (player == null) return null;

            var go = new GameObject("Orbit_" + cfg.weaponId);
            go.transform.SetParent(player.transform, false);

            var orbit = go.AddComponent<OrbitWeapon>();
            orbit.runtime = runtime;
            orbit.Build(cfg);

            Instances[cfg.weaponId] = orbit;

            return orbit;
        }

        private void Build(WeaponConfig cfg)
        {
            player = PlayerController.Instance;
            weapon = cfg;

            var art = cfg.orbitSprite != null ? cfg.orbitSprite : cfg.icon;

            sr = gameObject.AddComponent<SpriteRenderer>();
            sr.sprite = art != null ? art : SpriteFactory.Circle;
            sr.sortingOrder = SortingOrder;

            if (art == null) sr.color = cfg.color;
            else sr.color = Color.white;

            // 尺寸：以直径 = 目标武器尺寸为准
            float biggest = art != null ? Mathf.Max(art.bounds.size.x, art.bounds.size.y) : 1f;

            if (biggest < 0.0001f) biggest = 1f;

            float size = Mathf.Max(0.5f, cfg.orbitHitRadius * 2.2f);

            transform.localScale = Vector3.one * (size / biggest);

            visual = transform;
        }

        private void Refresh(WeaponRuntime rt, WeaponConfig cfg)
        {
            weapon = cfg;
            runtime = rt;

            if (sr != null && (cfg.orbitSprite != null || cfg.icon != null))
            {
                sr.sprite = cfg.orbitSprite != null ? cfg.orbitSprite : cfg.icon;
            }
        }

        private void Update()
        {
            if (player == null) player = PlayerController.Instance;

            if (player == null || weapon == null) return;

            float dt = Time.deltaTime;

            angle += weapon.orbitSpinSpeed * dt;

            float rad = angle * Mathf.Deg2Rad;

            Vector2 offset = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * weapon.orbitRadius;

            transform.position = (Vector3)(player.Position + offset);
            transform.rotation = Quaternion.Euler(0f, 0f, angle * 1.6f);

            TickDamage(dt);
            TickBlock();
        }

        private void TickDamage(float dt)
        {
            if (player == null) player = PlayerController.Instance;

            if (player == null || !player.IsAlive || weapon == null) return;

            hitTimer -= dt;

            if (hitTimer > 0f) return;

            // 帧伤模式：每 0.1 秒结算一次，伤害 = DPS × 0.1
            const float TickInterval = 0.1f;

            hitTimer = TickInterval;

            var cfg = runtime != null && runtime.Effective != null ? runtime.Effective : weapon;

            // 伤害保底 1 点：攻击力还没成长起来时也不至于"完全没伤害"
            // 圣遗物「哈基米」：环绕类武器伤害倍率 +75%
            // DPS 换算：通过 WeaponDamage.ComputeBaseDamage 统一算全套乘区，再乘 2.0 与 0.1 秒
            float dps = WeaponDamage.ComputeBaseDamage(
                player, runtime, cfg, 2f * (1f + RelicState.OrbitDamagePct));

            float damage = Mathf.Max(1f, dps * TickInterval);

            // 判定半径放大一点：环绕本体很小，人物模型和敌人都有体积
            float hitRadius = Mathf.Max(0.95f, cfg.orbitHitRadius);

            EnemyBuffer.Clear();
            EnemyAI.CollectInRadius(transform.position, hitRadius, EnemyBuffer);

            if (EnemyBuffer.Count == 0) return;

            int hitCount = 0;

            for (int i = 0; i < EnemyBuffer.Count; i++)
            {
                var e = EnemyBuffer[i];

                if (e == null || !e.IsAlive) continue;

                Vector2 dir = e.Position - (Vector2)transform.position;

                if (!WeaponDamage.ApplyDirectHit(
                    e, damage, player.gameObject, transform.position, cfg, runtime,
                    dir, knockbackScale: 0.4f, forceKnockbackWhenZeroChance: true))
                {
                    continue;
                }

                hitCount++;

                FxKit.Sparks(e.Position, 3, 2.2f, cfg.color, Color.white, 0.08f, 0.22f);

                if (!loggedFirstHit)
                {
                    loggedFirstHit = true;
                    Debug.Log($"[环绕] 首次命中 {e.name}，伤害 {damage:0.#}");
                }
            }

            if (hitCount > 0) runtime?.ReportCrowdHit(hitCount);

            FxKit.Hit(transform.position, cfg.color, 0.9f);
        }

        private void TickBlock()
        {
            if (!weapon.orbitBlocksBullets) return;

            EnemyProjectile.SnapshotActive(BulletBuffer);

            float maxSqr = weapon.orbitHitRadius * 1.3f;
            maxSqr *= maxSqr;
            Vector2 self = transform.position;

            for (int i = 0; i < BulletBuffer.Count; i++)
            {
                var b = BulletBuffer[i];

                if (b == null || !b.gameObject.activeInHierarchy) continue;

                if (((Vector2)b.transform.position - self).sqrMagnitude > maxSqr) continue;

                FxKit.Sparks(b.transform.position, 4, 1.2f, weapon.color, Color.white, 0.08f, 0.25f);
                b.Recycle();
            }
        }
    }
}
