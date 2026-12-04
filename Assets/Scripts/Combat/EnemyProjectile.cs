using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 敌人发射的飞行物（Enemy_skill_1 等）。
    ///
    /// 和玩家的 Projectile 几乎是镜像，但**故意不合并**：
    ///   · 判定目标不同：这个只打玩家，玩家的只打敌人
    ///   · 生命周期不同：玩家子弹有穿透/冰元素，敌人子弹没有
    ///  强行合并会变成一堆 if (isEnemy) 分支，比现在两小份重复更糟。
    /// </summary>
    public sealed class EnemyProjectile : MonoBehaviour, IPoolable
    {
        private const int SortingOrder = 330;

        private SpriteRenderer sr;

        /// <summary>默认子弹贴图（首次创建时的图），用于池子复用后复位。</summary>
        private Sprite defaultSprite;
        private Color bulletColor = Color.white;
        private float bulletSize = 0.3f;
        private float trailMark;
        private Vector2 velocity;
        private float damage;
        private float lifeLeft;
        /// <summary>
        /// 子弹半径（米）。
        ///
        /// 【为什么从 0.22 提到 0.34】
        ///  表里 skill_1 的速度是「玩家的 30%」= 1.5 m/s，
        ///  我加了 6 m/s 下限后仍然偏慢，12 米要飞 2 秒。
        ///  慢子弹 + 小体积 = 玩家根本注意不到有东西飞过来，
        ///  会误以为「远程技能没实现」。
        ///  放大到 0.34 米（直径 0.68）后，在 6 米视野里是清晰可见的一颗弹。
        ///  另外碰撞判定也跟着变准：以前子弹小而玩家快，经常"擦边未命中"。
        /// </summary>
        private float radius = 0.34f;
        private Color baseColor;

        public static EnemyProjectile Launch(
            Vector2 position, Vector2 direction, float speed,
            float damage, float lifeTime, Color color,
            Sprite sprite = null, float size = 0.45f)
        {
            var pool = ObjectPoolManager.Instance;

            if (pool == null) return null;

            var proj = pool.Get(() => CreateEmpty(null));

            if (proj == null) return null;

            Vector2 dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;

            proj.transform.position = new Vector3(position.x, position.y, 0f);
            // 所有敌方子弹速度统一降 25%
            const float BulletSpeedScale = 0.75f;

            proj.velocity = dir * Mathf.Max(0.1f, speed * BulletSpeedScale);
            proj.damage = Mathf.Max(0f, damage);
            proj.lifeLeft = Mathf.Max(0.1f, lifeTime);
            proj.baseColor = color;

            proj.bulletColor = color;
            proj.bulletSize = Mathf.Max(0.12f, size);

            if (proj.sr != null)
            {
                // 池子复用：即使这次没传贴图，也必须把上一次的贴图清掉，
                // 否则鸽王的水弹图会"传染"给之后所有敌方子弹。
                if (sprite != null)
                {
                    if (proj.defaultSprite == null) proj.defaultSprite = proj.sr.sprite;

                    proj.sr.sprite = sprite;
                    proj.sr.color = Color.white;
                    proj.transform.localScale = Vector3.one * Mathf.Max(0.1f, size);
                }
                else
                {
                    proj.sr.sprite = proj.defaultSprite != null ? proj.defaultSprite : proj.sr.sprite;
                    proj.sr.color = color;
                    proj.transform.localScale = Vector3.one * Mathf.Max(0.1f, size);
                }
            }

            proj.gameObject.SetActive(true);

            return proj;
        }

        private static Sprite defaultBullet;

        private static Sprite DefaultBullet
        {
            get
            {
                if (defaultBullet == null) defaultBullet = Resources.Load<Sprite>("Art/Bullets/dust");

                return defaultBullet;
            }
        }

        private static EnemyProjectile CreateEmpty(Transform parent)
        {
            var go = new GameObject("EnemyProjectile");
            go.transform.SetParent(parent, false);

            var proj = go.AddComponent<EnemyProjectile>();

            proj.sr = SpriteFactory.CreateVisual("Visual", go.transform, DefaultBullet,
                new Color(1f, 0.45f, 0.35f, 1f), SortingOrder);

            proj.transform.localScale = Vector3.one * (proj.radius * 2f);

            return proj;
        }

        public void OnSpawned()
        {
            gameObject.SetActive(true);
        }

        public void OnDespawned()
        {
            damage = 0f;
            velocity = Vector2.zero;
        }

        private void TrailTick()
        {
            trailMark -= Time.deltaTime;

            if (trailMark > 0f) return;

            trailMark = 0.05f;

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

            var player = PlayerController.Instance;

            if (player == null || !player.IsAlive) return;

            float hitDistance = radius + player.Radius;

            if ((player.Position - (Vector2)transform.position).sqrMagnitude > hitDistance * hitDistance) return;

            var info = DamageInfo.Create(damage, gameObject, player.Position);
            info.KnockbackDirection = velocity.sqrMagnitude > 0.0001f ? velocity.normalized : Vector2.zero;
            info.KnockbackForce = 0f;

            player.TakeDamage(info);

            BulletFx.Burst(transform.position, bulletColor, bulletSize);

            Recycle();
        }

        public void Recycle()
        {
            var pool = ObjectPoolManager.Instance;

            if (pool != null) pool.Release(this);
            else gameObject.SetActive(false);
        }
    }
}
