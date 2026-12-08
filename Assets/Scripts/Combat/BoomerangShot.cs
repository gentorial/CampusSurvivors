using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 绿色圆圈：扔出一圈花环，往前飞一段（射程），再飞回玩家手里。
    ///
    /// 为什么不用 Projectile：
    ///          普通弹丸是"一直飞、飞出寿命就消失"，方向固定、撞到就扣一次；
    ///  回旋镖要自己转向，而且同一趟里可以被多个敌人挡到，
    ///  运动模型不同，强行套参数只会得到一个飞出去不回来的弹。
    ///
    /// 命中判定不走物理碰撞：每帧检查半径内的敌人，
    /// 每个目标每趟只打一次（出程一次、回程一次），伤害可预测。
    /// </summary>
    public sealed class BoomerangShot : MonoBehaviour
    {
        private const float HitCooldownPerTarget = 0.30f;

        private static readonly List<BoomerangShot> active = new List<BoomerangShot>(16);
        private static readonly List<EnemyAI> enemySnapshot = new List<EnemyAI>(64);

        private SpriteRenderer sr;
        private Transform owner;
        private WeaponConfig weapon;
        private WeaponRuntime runtime;
        private Vector2 direction;
        private float speed;
        private float damage;
        private float radius;
        private float travel;
        private float travelled;
        private float spin;
        private float returnElapsed;
        private bool returning;

        private readonly Dictionary<EnemyAI, float> lastHitAt = new Dictionary<EnemyAI, float>(16);

        public static void ClearAll()
        {
            for (int i = active.Count - 1; i >= 0; i--)
            {
                if (active[i] != null) Destroy(active[i].gameObject);
            }

            active.Clear();
        }

        public static void Spawn(
            Transform owner, Vector2 from, Vector2 dir, Sprite sprite,
            float speed, float damage, float radius, float travel, Color color,
            WeaponConfig weapon = null, WeaponRuntime runtime = null)
        {
            var go = new GameObject("BoomerangShot");
            RunLifecycle.AttachTransient(go, false);
            go.transform.position = new Vector3(from.x, from.y, 0f);

            var shot = go.AddComponent<BoomerangShot>();
            shot.owner = owner;
            shot.weapon = weapon;
            shot.runtime = runtime;
            shot.direction = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.right;
            shot.speed = Mathf.Max(1f, speed);
            shot.damage = damage;
            shot.radius = Mathf.Max(0.2f, radius);
            shot.travel = Mathf.Max(1f, travel);

            shot.sr = go.AddComponent<SpriteRenderer>();
            shot.sr.sprite = sprite != null ? sprite : SpriteFactory.Ring;
            shot.sr.color = sprite != null ? Color.white : color;
            shot.sr.sortingOrder = 995;

            if (sprite != null)
            {
                float biggest = Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y);
                float scale = biggest > 0.001f ? (radius * 2f) / biggest : 1f;
                go.transform.localScale = Vector3.one * scale;
            }
            else
            {
                go.transform.localScale = Vector3.one * (radius * 2f);
            }

            active.Add(shot);
        }

        private void OnDestroy()
        {
            active.Remove(this);
        }

        private void Update()
        {
            if (owner == null)
            {
                Destroy(gameObject);
                return;
            }

            float dt = Time.deltaTime;

            Vector2 pos = transform.position;

            if (!returning)
            {
                pos += direction * (speed * dt);
                travelled += speed * dt;

                if (travelled >= travel) returning = true;
            }
            else
            {
                Vector2 target = owner.position;

                Vector2 toOwner = target - pos;
                float dist = toOwner.magnitude;

                returnElapsed += dt;
                float maxReturnTime = Mathf.Max(4f, (travel / Mathf.Max(1f, speed)) * 3f);
                float step = speed * 1.15f * dt;

                if (dist <= Mathf.Max(0.35f, step) || returnElapsed >= maxReturnTime)
                {
                    Destroy(gameObject);
                    return;
                }

                pos += (toOwner / dist) * step;
            }

            transform.position = new Vector3(pos.x, pos.y, 0f);

            spin += 720f * dt;
            transform.rotation = Quaternion.Euler(0f, 0f, spin);

            HitEnemies(pos);
        }

        private void HitEnemies(Vector2 pos)
        {
            float now = Time.time;

            enemySnapshot.Clear();
            enemySnapshot.AddRange(EnemyAI.Active);

            GameObject sourceGo = owner != null ? owner.gameObject : gameObject;

            for (int i = 0; i < enemySnapshot.Count; i++)
            {
                var e = enemySnapshot[i];

                if (e == null || !e.IsAlive) continue;

                if ((e.Position - pos).sqrMagnitude > (radius + e.Radius) * (radius + e.Radius)) continue;

                if (lastHitAt.TryGetValue(e, out float last) && now - last < HitCooldownPerTarget) continue;

                lastHitAt[e] = now;

                Vector2 kbDir = e.Position - pos;
                if (kbDir.sqrMagnitude <= 0.0001f) kbDir = direction;

                if (WeaponDamage.ApplyDirectHit(e, damage, sourceGo, pos, weapon, runtime, kbDir))
                {
                    FxKit.Hit(e.Position, new Color(0.72f, 1f, 0.6f), 0.8f);
                }
            }
        }
    }
}
