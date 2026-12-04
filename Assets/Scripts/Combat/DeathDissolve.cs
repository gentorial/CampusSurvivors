using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 死亡溶解：敌人倒下时不做"直接消失"，而是
    ///  ① 原地撒 5~7 个逐渐变淡、边变大的残影（读作"化开"）
    ///  ② 补一圈向上的碎屑火花
    /// 残影用敌人自己的贴图裁剪，所以每种怪溶解的颜色/形状都是它自己。
    /// </summary>
    public static class DeathDissolve
    {
        public static void Play(Vector2 position, Sprite sprite, Color tint,
            int sortingOrder, float scale, float size)
        {
            int ghosts = Mathf.Clamp(Mathf.RoundToInt(size * 6f), 4, 8);

            for (int i = 0; i < ghosts; i++)
            {
                var go = new GameObject("DissolveGhost");
                RunLifecycle.AttachTransient(go, false);
                go.transform.position = new Vector3(position.x, position.y, 0f);

                float s = Mathf.Max(0.05f, scale) * Random.Range(0.85f, 1.15f);
                go.transform.localScale = new Vector3(s, s, 1f);

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.color = new Color(tint.r, tint.g, tint.b, 0.55f);
                sr.sortingOrder = sortingOrder - 1;

                // 稍微散开一点，避免看上去只是"叠了五层"
                var dir = Random.insideUnitCircle * (size * 0.35f);

                var fade = go.AddComponent<DissolveGhost>();
                fade.Setup(0.45f + Random.Range(0f, 0.25f), dir, Random.Range(0.3f, 0.6f));
            }

            FxKit.Sparks(position, 10, size * 2.2f, new Color(0.9f, 0.9f, 0.8f, 1f),
                new Color(tint.r, tint.g, tint.b, 1f), 0.12f, 0.45f, Vector2.up, 80f);
            FxKit.Ring(position, size * 0.9f, new Color(1f, 1f, 1f, 0.5f),
                new Color(tint.r, tint.g, tint.b, 0.4f), 0.35f);
        }

        /// <summary>单个残影：飘一点、放大、淡出。</summary>
        public sealed class DissolveGhost : MonoBehaviour
        {
            private SpriteRenderer sr;
            private Vector2 drift;
            private float life;
            private float grow;
            private float age;
            private Color start;

            public void Setup(float lifetime, Vector2 direction, float growFactor)
            {
                sr = GetComponent<SpriteRenderer>();
                life = Mathf.Max(0.1f, lifetime);
                drift = direction;
                grow = growFactor;
                start = sr != null ? sr.color : Color.white;
            }

            private void Update()
            {
                float dt = Time.deltaTime;
                age += dt;

                float t = Mathf.Clamp01(age / life);

                transform.position += (Vector3)(drift * dt);
                transform.localScale *= 1f + grow * dt;

                if (sr != null)
                {
                    var c = start;
                    c.a = start.a * (1f - t) * (1f - t);
                    sr.color = c;
                }

                if (t >= 1f) Destroy(gameObject);
            }
        }
    }
}
