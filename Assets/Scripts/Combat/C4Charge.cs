using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 民用C4：扔到敌人脚下，倒计时 3 秒，然后范围爆炸。
    ///
    /// 为什么不复用 GroundZone：
    ///  地面区域是"持续伤害"，靠每帧 tick 判定；
    ///  而 C4 是"延迟一次"，倒计时结束只做一次范围判定。
    ///  两者的生命期与失败原因完全不同，混在一起以后会很难改。
    /// </summary>
    public sealed class C4Charge : MonoBehaviour
    {
        private const float FuseTime = 3f;
        private const float BlinkStep = 0.18f;

        private static readonly List<C4Charge> active = new List<C4Charge>(16);

        private SpriteRenderer sr;
        private SpriteRenderer ring;
        private float fuse;
        private float damage;
        private float radius;
        private float blinkTimer;

        /// <summary>投掷：优先落在最近的敌人脚下，没有敌人就落在射程内的随机点。</summary>
        public static void Spawn(Vector2 from, Sprite icon, float damage, float radius, float range)
        {
            EnemyAI nearest = null;
            float best = float.MaxValue;

            for (int i = 0; i < EnemyAI.Active.Count; i++)
            {
                var e = EnemyAI.Active[i];

                if (e == null) continue;

                float d = (e.Position - from).sqrMagnitude;

                if (d < best)
                {
                    best = d;
                    nearest = e;
                }
            }

            Vector2 land = nearest != null
                ? nearest.Position
                : from + Random.insideUnitCircle.normalized * Mathf.Max(1.5f, range * 0.7f);

            var go = new GameObject("C4Charge");
            go.transform.position = new Vector3(land.x, land.y, 0f);

            var c4 = go.AddComponent<C4Charge>();
            c4.damage = damage;
            c4.radius = radius;
            c4.fuse = FuseTime;

            c4.sr = go.AddComponent<SpriteRenderer>();
            c4.sr.sprite = icon != null ? icon : SpriteFactory.Square;
            c4.sr.sortingOrder = 985;

            float size = sr_size(c4.sr);
            go.transform.localScale = Vector3.one * size;

            // 爆炸范围预警圈：让玩家知道"三秒后这一圈会炸"
            var ringGo = new GameObject("Ring");
            ringGo.transform.SetParent(go.transform, false);
            ringGo.transform.localPosition = Vector3.zero;

            c4.ring = ringGo.AddComponent<SpriteRenderer>();
            c4.ring.sprite = SpriteFactory.Ring;
            c4.ring.color = new Color(1f, 0.55f, 0.35f, 0.22f);
            c4.ring.sortingOrder = 970;
            ringGo.transform.localScale = Vector3.one * (radius * 2f / size);

            active.Add(c4);
        }

        private static float sr_size(SpriteRenderer s)
        {
            if (s == null || s.sprite == null) return 1f;

            float biggest = Mathf.Max(s.sprite.bounds.size.x, s.sprite.bounds.size.y);

            return biggest > 0.001f ? 0.9f / biggest : 1f;
        }

        private void OnDestroy()
        {
            active.Remove(this);
        }

        private void Update()
        {
            fuse -= Time.deltaTime;

            // 倒计时越近闪得越快
            blinkTimer -= Time.deltaTime;

            if (blinkTimer <= 0f)
            {
                blinkTimer = Mathf.Lerp(0.05f, BlinkStep, Mathf.Clamp01(fuse / FuseTime));

                if (sr != null)
                {
                    sr.color = sr.color.a > 0.9f
                        ? new Color(1f, 1f, 1f, 0.55f)
                        : new Color(1f, 1f, 1f, 1f);
                }
            }

            if (ring != null)
            {
                var c = ring.color;
                c.a = 0.16f + Mathf.Abs(Mathf.Sin(Time.time * 6f)) * 0.24f;
                ring.color = c;
            }

            if (fuse > 0f) return;

            Explode();
        }

        private void Explode()
        {
            Vector2 center = transform.position;

            for (int i = EnemyAI.Active.Count - 1; i >= 0; i--)
            {
                var e = EnemyAI.Active[i];

                if (e == null) continue;

                if ((e.Position - center).sqrMagnitude > radius * radius) continue;

                var info = DamageInfo.Create(damage, gameObject, center);

                e.TakeDamage(info);
            }

            FxKit.Explosion(center, radius,
                new Color(1f, 0.86f, 0.55f), new Color(1f, 0.42f, 0.18f));

            Destroy(gameObject);
        }
    }
}
