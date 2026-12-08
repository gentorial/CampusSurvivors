using System.Collections.Generic;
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

        /// <summary>所有敌方子弹统一减速系数（所有调用方必须经 LifetimeForRange 换算寿命，避免射程缩水 25%）。</summary>
        public const float SpeedScale = 0.75f;

        /// <summary>当前活跃的敌方子弹列表（替代 FindObjectsByType 全场景扫描）。</summary>
        public static readonly List<EnemyProjectile> Active = new List<EnemyProjectile>(64);

        private static bool hooksRegistered;
        private static uint nextSpawnId;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            Active.Clear();
            defaultBullet = null;
            hooksRegistered = false;
            nextSpawnId = 0;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void BindLifecycle()
        {
            EnsureHooks();
        }

        private static void EnsureHooks()
        {
            if (hooksRegistered) return;
            hooksRegistered = true;
            RunLifecycle.RegisterReset(RecycleAllActive);
            RunLifecycle.RegisterTransientCleaner(RecycleAllActive);
        }

        /// <summary>回收全部活跃的敌方子弹（换图、进无尽、重开时调用）。</summary>
        public static void RecycleAllActive()
        {
            while (Active.Count > 0)
            {
                int last = Active.Count - 1;
                var proj = Active[last];
                if (proj != null) proj.Recycle();
                else Active.RemoveAt(last);
            }
        }

        /// <summary>将当前活跃的敌方子弹安全快照到目标列表，供遍历时回收子弹使用。</summary>
        public static void SnapshotActive(List<EnemyProjectile> dst)
        {
            if (dst == null) return;

            dst.Clear();
            dst.AddRange(Active);
        }

        /// <summary>由期望射程与原始速度换算实际存活时间（已计入 SpeedScale）。</summary>
        public static float LifetimeForRange(float range, float rawSpeed, float minLife = 0.25f)
        {
            float effectiveSpeed = Mathf.Max(0.1f, rawSpeed * SpeedScale);
            return Mathf.Max(minLife, range / effectiveSpeed);
        }

        private bool inActiveList;

        /// <summary>每次 Launch 递增的实例代数，供协程/BOSS 安全校验池化子弹是否已被复用。</summary>
        public uint SpawnId { get; private set; }

        public float ActualSpeed => velocity.magnitude;
        public float LifeLeft => lifeLeft;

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

            EnsureHooks();

            var proj = pool.Get(() => CreateEmpty(null));

            if (proj == null) return null;

            proj.SpawnId = ++nextSpawnId;

            Vector2 dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;

            proj.transform.position = new Vector3(position.x, position.y, 0f);
            // 所有敌方子弹速度统一降 25%（经 SpeedScale 暴露，调用方用 LifetimeForRange 换算寿命）
            proj.velocity = dir * Mathf.Max(0.1f, speed * SpeedScale);
            proj.damage = Mathf.Max(0f, damage);
            proj.lifeLeft = Mathf.Max(0.1f, lifeTime);
            proj.baseColor = color;

            proj.bulletColor = color;
            proj.bulletSize = Mathf.Max(0.12f, size);
            proj.radius = Mathf.Clamp(0.34f * (proj.bulletSize / 0.45f), 0.12f, 1.5f);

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
            proj.RegisterActive();

            return proj;
        }

        /// <summary>向 centerDir 方向发射总张角为 totalSpreadDeg 的扇形弹幕。</summary>
        public static void LaunchFan(
            Vector2 origin, Vector2 centerDir, int count, float totalSpreadDeg,
            float speed, float damage, float lifeTime, Color color,
            Sprite sprite = null, float size = 0.45f)
        {
            if (count <= 0) return;

            Vector2 dir = centerDir.sqrMagnitude > 0.0001f ? centerDir.normalized : Vector2.right;
            float baseDeg = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            float halfSpread = totalSpreadDeg * 0.5f;

            for (int i = 0; i < count; i++)
            {
                float t = count == 1 ? 0.5f : i / (float)(count - 1);
                float rad = (baseDeg + Mathf.Lerp(-halfSpread, halfSpread, t)) * Mathf.Deg2Rad;
                Launch(origin, new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)),
                    speed, damage, lifeTime, color, sprite, size);
            }
        }

        /// <summary>
        /// 以 center 为圆心发射一圈均匀分布的环形弹幕。
        /// spawnRadius == 0 且 inward == false：从圆心向外扩散（如 KTX 纵场环形弹幕）；
        /// spawnRadius &gt; 0 且 inward == true：在半径处生成并向圆心收拢（如期中考卷包围弹幕）。
        /// </summary>
        public static void LaunchRing(
            Vector2 center, int count, float speed, float damage, float lifeTime, Color color,
            float startAngleDeg = 0f, float spawnRadius = 0f, bool inward = false,
            Sprite sprite = null, float size = 0.45f)
        {
            if (count <= 0) return;

            float step = 360f / count;

            for (int i = 0; i < count; i++)
            {
                float rad = (startAngleDeg + step * i) * Mathf.Deg2Rad;
                var radial = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
                Vector2 pos = spawnRadius > 0f ? center + radial * spawnRadius : center;
                Vector2 dir = inward ? -radial : radial;

                Launch(pos, dir, speed, damage, lifeTime, color, sprite, size);
            }
        }

        private static Sprite defaultBullet;

        private static Sprite DefaultBullet
        {
            get
            {
                if (defaultBullet == null) defaultBullet = Resources.Load<Sprite>("Art/Bullets/dust");

                return defaultBullet != null ? defaultBullet : SpriteFactory.Circle;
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

        public void OnSpawned()
        {
            gameObject.SetActive(true);
            RegisterActive();
        }

        public void OnDespawned()
        {
            UnregisterActive();
            damage = 0f;
            velocity = Vector2.zero;
        }

        private void OnDestroy()
        {
            UnregisterActive();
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
            if (GameBootstrap.IsRestarting) return;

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
