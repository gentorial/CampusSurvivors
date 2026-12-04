using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 子弹拖尾 + 命中炸开的小工具。
    ///
    /// 做法：每隔一小段距离在原地留下一张会淡出的残影（而不是 TrailRenderer）。
    /// 原因：TrailRenderer 需要一个能透明排序的材质，和现在这套
    /// SpriteRenderer + 自定义排序的渲染管线混用会出排序问题；
    /// 用残影则完全走同一套排序，不会插到墙后面去。
    /// </summary>
    public static class BulletFx
    {
        private static Sprite ghostSprite;
        private static Material ghostMaterial;

        private static Sprite GhostSprite
        {
            get
            {
                if (ghostSprite == null) ghostSprite = SpriteFactory.Circle;

                return ghostSprite;
            }
        }

        /// <summary>在当前位置留一枚淡出的拖尾残影。</summary>
        public static void Trail(Vector2 position, Sprite sprite, Color color, float size, int order)
        {
            var go = new GameObject("BulletTrail");
            RunLifecycle.AttachTransient(go, false);
            go.transform.position = new Vector3(position.x, position.y, 0f);
            go.transform.localScale = Vector3.one * size;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite != null ? sprite : GhostSprite;
            sr.color = new Color(color.r, color.g, color.b, color.a * 0.55f);
            sr.sortingOrder = order - 1;

            var fade = go.AddComponent<FadeAndDie>();
            fade.Setup(0.18f, 0.55f);
        }

        private static Sprite shardSprite;

        private static Sprite ShardSprite
        {
            get
            {
                if (shardSprite == null) shardSprite = Resources.Load<Sprite>("Art/Bullets/shard");

                return shardSprite != null ? shardSprite : GhostSprite;
            }
        }

        /// <summary>命中时甩出几块贴图碎屑（会飞散、旋转、淡出）。</summary>
        public static void Shards(Vector2 position, Color color, float size, int count = 5)
        {
            var sprite = ShardSprite;

            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("BulletShard");
                RunLifecycle.AttachTransient(go, false);
                go.transform.position = new Vector3(position.x, position.y, 0f);
                go.transform.localScale = Vector3.one * (size * Random.Range(0.28f, 0.55f));

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.color = Color.Lerp(color, Color.white, 0.35f);
                sr.sortingOrder = 1210;

                float ang = Random.Range(0f, Mathf.PI * 2f);
                var dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));

                var fly = go.AddComponent<ShardFly>();
                fly.Setup(dir * Random.Range(2.2f, 4.6f), Random.Range(-720f, 720f), 0.32f);
            }
        }

        /// <summary>命中/消失时的一圈淡出闪光 + 火花。</summary>
        public static void Burst(Vector2 position, Color color, float size)
        {
            FxKit.Hit(position, color, Mathf.Max(0.5f, size * 1.4f));
            FxKit.Sparks(position, 6, 2.6f, color, Color.Lerp(color, Color.white, 0.6f), 0.12f, 0.28f);

            var go = new GameObject("BulletBurst");
            RunLifecycle.AttachTransient(go, false);
            go.transform.position = new Vector3(position.x, position.y, 0f);
            go.transform.localScale = Vector3.one * (size * 2.4f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = SpriteFactory.Ring;
            sr.color = new Color(color.r, color.g, color.b, 0.85f);
            sr.sortingOrder = 1200;

            var fade = go.AddComponent<FadeAndDie>();
            fade.Setup(0.22f, 2.2f);
        }
    }

    /// <summary>通用的「淡出 + 放大 + 自毁」，拖尾和炸开共用。</summary>
    public sealed class FadeAndDie : MonoBehaviour
    {
        private SpriteRenderer sr;
        private float life;
        private float grow;
        private float age;
        private Color start;
        private Vector3 startScale;

        public void Setup(float lifetime, float growFactor)
        {
            sr = GetComponent<SpriteRenderer>();
            life = Mathf.Max(0.05f, lifetime);
            grow = growFactor;
            start = sr != null ? sr.color : Color.white;
            startScale = transform.localScale;
        }

        private void Update()
        {
            age += Time.deltaTime;

            float t = Mathf.Clamp01(age / life);

            if (sr != null)
            {
                var c = start;
                c.a = start.a * (1f - t);
                sr.color = c;
            }

            transform.localScale = startScale * Mathf.Lerp(1f, grow, t);

            if (t >= 1f) Destroy(gameObject);
        }
    }
}


namespace Campus
{
    /// <summary>命中碎屑：沿给定方向飞出去，边转边淡出。</summary>
    public sealed class ShardFly : MonoBehaviour
    {
        private Vector2 velocity;
        private float spin;
        private float life;
        private float age;
        private SpriteRenderer sr;
        private Color start;

        public void Setup(Vector2 v, float spinDeg, float lifetime)
        {
            velocity = v;
            spin = spinDeg;
            life = Mathf.Max(0.05f, lifetime);
            sr = GetComponent<SpriteRenderer>();
            start = sr != null ? sr.color : Color.white;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            age += dt;

            transform.position += (Vector3)(velocity * dt);
            velocity *= Mathf.Exp(-3.5f * dt);
            transform.Rotate(0f, 0f, spin * dt);

            float t = Mathf.Clamp01(age / life);

            if (sr != null)
            {
                var c = start;
                c.a = start.a * (1f - t);
                sr.color = c;
            }

            if (t >= 1f) Destroy(gameObject);
        }
    }
}
