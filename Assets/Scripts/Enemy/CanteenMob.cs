using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 食堂小怪特性：
    ///   · 扣血时爆毒圈（每受击累计一定伤害就炸一次，半径内持续中毒伤害）
    ///   · 第一次被打死会复活一次（半血回归）
    ///
    /// 挂在所有 Enemy_D_A_* 身上。
    /// </summary>
    [DefaultExecutionOrder(1500)]
    public sealed class CanteenMob : MonoBehaviour, IEnemyAttachment
    {
        private EnemyAI enemy;

        public void OnEnemyDespawn()
        {
            enemy = null;
        }

        private double hpAtLastBurst;
        private double burstEvery;       // 每掉这么多血炸一次
        private double lastHealth = -1d;

        private const float BurstRadius = 2.6f;
        private const float BurstDamage = 8f;
        private const float BurstLinger = 3f;

        public static void Attach(EnemyAI e)
        {
            if (e == null || e.Config == null) return;
            if (!e.Config.enemyId.StartsWith("Enemy_D_A_")) return;

            var mob = e.GetComponent<CanteenMob>();
            if (mob == null) mob = e.gameObject.AddComponent<CanteenMob>();

            mob.enemy = e;
            mob.lastHealth = -1d;
            mob.RefreshHealthThresholds();
        }

        /// <summary>同步最大生命缩血后的爆毒阈值（套娃分裂 ApplyHealthScale 后调用）。</summary>
        public void RefreshHealthThresholds()
        {
            if (enemy == null) return;
            hpAtLastBurst = enemy.MaxHealth;
            burstEvery = System.Math.Max(20d, enemy.MaxHealth * 0.25d);
            lastHealth = -1d;
        }

        private void Update()
        {
            if (enemy == null || !enemy.IsAlive || enemy.Config == null
                || !enemy.Config.enemyId.StartsWith("Enemy_D_")) return;

            double hp = enemy.Health;

            // 掉血炸毒圈
            if (lastHealth > 0d && hp < lastHealth)
            {
                if (hpAtLastBurst - hp >= burstEvery)
                {
                    hpAtLastBurst = hp;
                    Burst(1f);
                }
            }

            if (lastHealth < 0d) hpAtLastBurst = hp;

            lastHealth = hp;
        }

        private void Burst(float scale)
        {
            var at = enemy.Position;

            Vfx.PoisonStatus(at, BurstRadius * scale);

            GroundZone.SpawnEnemyHazard(
                at, BurstRadius * scale, BurstLinger, BurstDamage, 0.5f,
                enemy != null ? enemy.gameObject : gameObject,
                SpriteFactory.Ring, new Color(0.45f, 0.9f, 0.35f, 0.55f),
                sortingOrder: 700, fadeDuration: 1f);
        }
    }
}
