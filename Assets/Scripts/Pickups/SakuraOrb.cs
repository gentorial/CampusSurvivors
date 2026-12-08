using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 樱花球：A 图（樱花大道）樱花树下定时刷新，拾取回 10% 血。
    /// 视觉参考经验球：轻微上下浮动 + 柔光脉动。
    /// </summary>
    public sealed class SakuraOrb : MonoBehaviour
    {
        private const float PickupRadius = 1.1f;
        private const float HealPercent = 10f;

        private Vector3 basePos;
        private float phase;
        private float life = 60f;
        private float age;

        private SpriteRenderer sr;
        private SpriteRenderer glow;

        public static SakuraOrb Spawn(Vector2 at)
        {
            var go = new GameObject("SakuraOrb");
            go.transform.position = new Vector3(at.x, at.y, 0f);

            var orb = go.AddComponent<SakuraOrb>();
            // 先在世界坐标系计算 0.9m 目标尺寸，再以 worldPositionStays=true 挂到 MapRoot，避免叠乘地图背景缩放
            orb.Build();

            // 挂到当前地图根节点：换图时随地图一起销毁，不会飘到别的图
            var mgr = MapManager.Instance;

            if (mgr != null && mgr.MapRoot != null) go.transform.SetParent(mgr.MapRoot, true);

            return orb;
        }

        private void Build()
        {
            basePos = transform.position;
            phase = Random.Range(0f, Mathf.PI * 2f);

            // 柔光（叠一层放大、低透明度的同图做高光/光晕）
            var glowGo = new GameObject("Glow");
            glowGo.transform.SetParent(transform, false);

            glow = glowGo.AddComponent<SpriteRenderer>();
            glow.sprite = SpriteLoader.Load("Art/Pickups/sakura_orb", 100f);
            glow.color = new Color(1f, 0.85f, 0.92f, 0.35f);
            glow.sortingOrder = 1300;
            glowGo.transform.localScale = Vector3.one * 1.45f;

            sr = gameObject.AddComponent<SpriteRenderer>();
            sr.sprite = glow.sprite;
            sr.sortingOrder = 1310;

            if (sr.sprite != null)
            {
                float target = 0.9f;
                float size = Mathf.Max(0.01f, Mathf.Max(sr.sprite.bounds.size.x, sr.sprite.bounds.size.y));

                transform.localScale = Vector3.one * (target / size);
            }
        }

        private void Update()
        {
            age += Time.deltaTime;

            // 上下浮动 + 光晕呼吸
            float bob = Mathf.Sin(Time.time * 2.4f + phase) * 0.12f;

            transform.position = basePos + new Vector3(0f, bob, 0f);

            if (glow != null)
            {
                float pulse = 0.30f + Mathf.Sin(Time.time * 3.2f + phase) * 0.12f;

                var c = glow.color;
                c.a = pulse;
                glow.color = c;

                glow.transform.localScale = Vector3.one * (1.35f + Mathf.Sin(Time.time * 3.2f + phase) * 0.08f);
            }

            if (age > life)
            {
                Destroy(gameObject);
                return;
            }

            var player = PlayerController.Instance;

            if (player == null || !player.IsAlive) return;

            if ((player.Position - (Vector2)transform.position).sqrMagnitude > PickupRadius * PickupRadius) return;

            // 拾取：回 10% 血 + 绿色治疗特效 + 两个音效
            player.Heal(player.MaxHealth * (HealPercent / 100f));

            HealFx.Play(player.Position);
            Sfx.Play(Sfx.OrbPickup, 0.6f, 0.05f);
            Sfx.Play(Sfx.Heal, 0.6f, 0.03f);

            Destroy(gameObject);
        }
    }

    /// <summary>回血绿色特效：向上飘的绿色光点 + 一圈扩散的绿色光环。</summary>
    public static class HealFx
    {
        public static void Play(Vector2 at)
        {
            // 扩散光环
            var ringGo = new GameObject("HealRing");
            ringGo.transform.position = new Vector3(at.x, at.y, 0f);

            var ring = ringGo.AddComponent<SpriteRenderer>();
            ring.sprite = SpriteFactory.Circle;
            ring.color = new Color(0.35f, 1f, 0.55f, 0.85f);
            ring.sortingOrder = 1400;

            var fx = ringGo.AddComponent<HealRingFx>();
            fx.Setup();

            // 上飘光点
            for (int i = 0; i < 6; i++)
            {
                var dot = new GameObject("HealDot");
                dot.transform.position = new Vector3(
                    at.x + Random.Range(-0.45f, 0.45f),
                    at.y + Random.Range(-0.2f, 0.4f), 0f);

                var sr = dot.AddComponent<SpriteRenderer>();
                sr.sprite = SpriteFactory.Circle;
                sr.color = new Color(0.55f, 1f, 0.7f, 0.9f);
                sr.sortingOrder = 1410;

                float size = Random.Range(0.10f, 0.18f);
                dot.transform.localScale = Vector3.one * size;

                var dotFx = dot.AddComponent<HealDotFx>();
                dotFx.Setup(Random.Range(0.5f, 0.9f));
            }
        }
    }

    public sealed class HealRingFx : MonoBehaviour
    {
        private SpriteRenderer sr;
        private Color baseColor;
        private float age;
        private const float Life = 0.5f;

        public void Setup()
        {
            sr = GetComponent<SpriteRenderer>();
            baseColor = sr != null ? sr.color : Color.green;
        }

        private void Update()
        {
            age += Time.deltaTime;

            float t = Mathf.Clamp01(age / Life);

            transform.localScale = Vector3.one * Mathf.Lerp(0.4f, 2.8f, t);

            if (sr != null)
            {
                var c = baseColor;
                c.a = baseColor.a * (1f - t);
                sr.color = c;
            }

            if (t >= 1f) Destroy(gameObject);
        }
    }

    public sealed class HealDotFx : MonoBehaviour
    {
        private SpriteRenderer sr;
        private Color baseColor;
        private float age;
        private float life;

        public void Setup(float lifetime)
        {
            life = lifetime;
            sr = GetComponent<SpriteRenderer>();
            baseColor = sr != null ? sr.color : Color.green;
        }

        private void Update()
        {
            age += Time.deltaTime;

            float t = Mathf.Clamp01(age / Mathf.Max(0.05f, life));

            transform.position += new Vector3(0f, Time.deltaTime * 1.1f, 0f);

            if (sr != null)
            {
                var c = baseColor;
                c.a = baseColor.a * (1f - t);
                sr.color = c;
            }

            if (t >= 1f) Destroy(gameObject);
        }
    }
}
