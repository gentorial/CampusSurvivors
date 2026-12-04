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

        private float hpAtLastBurst;
        private float burstEvery;       // 每掉这么多血炸一次
        private float lastHealth = -1f;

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
            mob.lastHealth = -1f;
            mob.hpAtLastBurst = e.MaxHealth;
            mob.burstEvery = Mathf.Max(20f, e.MaxHealth * 0.25f);
        }

        private void Update()
        {
            if (enemy == null || !enemy.IsAlive || enemy.Config == null
                || !enemy.Config.enemyId.StartsWith("Enemy_D_")) return;

            float hp = enemy.MaxHealth * enemy.HealthRatio;

            // 掉血炸毒圈
            if (lastHealth > 0f && hp < lastHealth)
            {
                if (hpAtLastBurst - hp >= burstEvery)
                {
                    hpAtLastBurst = hp;
                    Burst(1f);
                }
            }

            if (lastHealth < 0f) hpAtLastBurst = hp;

            lastHealth = hp;
        }

        private void Burst(float scale)
        {
            var at = enemy.Position;

            Vfx.PoisonStatus(at, BurstRadius * scale);

            var go = new GameObject("CanteenPoison");
            RunLifecycle.AttachTransient(go, false);
            go.transform.position = at;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = SpriteFactory.Ring;
            sr.color = new Color(0.45f, 0.9f, 0.35f, 0.55f);
            sr.sortingOrder = 700;
            go.transform.localScale = Vector3.one * (BurstRadius * 2f * scale);

            var zone = go.AddComponent<OilZone>();
            zone.Setup(BurstRadius * scale, BurstLinger, BurstDamage, 0.5f);
        }
    }
}
