using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 群体增益的地面表现：不用"圆环"，改成**实心区域**。
    ///
    ///  - 一层半透明实心圆（低透明度，读作"范围"）
    ///  - 范围内不断冒出的图标：回血是绿色加号，加速是蓝色箭头
    ///  - 图标边升边淡出，方向朝上，配合实心圆形成"领域"感
    /// </summary>
    public static class AllyBuffFx
    {
        public enum Kind
        {
            Heal,
            Haste,
        }

        public static void Play(Vector2 position, float radius, Kind kind, Color tint)
        {
            PlayDisc(position, radius, tint);
            PlayIcons(position, radius, kind, tint);
        }

        /// <summary>实心范围圆：半透明填充 + 轻微扩散后淡出。</summary>
        private static void PlayDisc(Vector2 position, float radius, Color tint)
        {
            var go = new GameObject("AllyZone");
            RunLifecycle.AttachTransient(go, false);
            go.transform.position = new Vector3(position.x, position.y, 0f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = SpriteFactory.Circle;
            sr.color = new Color(tint.r, tint.g, tint.b, 0.26f);
            sr.sortingOrder = 820;

            float d = radius * 2f;
            go.transform.localScale = new Vector3(d, d, 1f);

            go.AddComponent<ZoneFx>().Init(sr, new Color(tint.r, tint.g, tint.b, 0.26f), radius, 0.7f);
        }

        /// <summary>范围里冒出来的加号/箭头。</summary>
        private static void PlayIcons(Vector2 position, float radius, Kind kind, Color tint)
        {
            var sprite = Resources.Load<Sprite>(kind == Kind.Heal ? "Art/Fx/plus" : "Art/Fx/arrow");

            if (sprite == null) return;

            int count = kind == Kind.Heal ? 8 : 6;

            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("AllyIcon");
                RunLifecycle.AttachTransient(go, false);
                go.transform.position = new Vector3(position.x, position.y, 0f);

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.color = new Color(1f, 1f, 1f, 0.95f);
                sr.sortingOrder = 1400;

                float sc = Random.Range(0.28f, 0.42f);
                go.transform.localScale = new Vector3(sc, sc, 1f);

                var offset = Random.insideUnitCircle * (radius * 0.8f);

                go.AddComponent<IconFx>().Init(offset, Random.Range(0.55f, 0.9f), Random.Range(0.6f, 1.4f));
            }
        }

        /// <summary>实心范围圆：从 0.85 倍扩散到 1.05 倍，然后淡出。</summary>
        public sealed class ZoneFx : MonoBehaviour
        {
            private SpriteRenderer sr;
            private Color start;
            private float radius;
            private float life;
            private float age;

            public void Init(SpriteRenderer renderer, Color color, float r, float lifetime)
            {
                sr = renderer;
                start = color;
                radius = r;
                life = Mathf.Max(0.1f, lifetime);
            }

            private void Update()
            {
                float dt = Time.deltaTime;
                age += dt;

                float t = Mathf.Clamp01(age / life);
                float k = Mathf.Lerp(0.85f, 1.05f, t);

                transform.localScale = new Vector3(radius * 2f * k, radius * 2f * k, 1f);

                if (sr != null)
                {
                    var c = start;
                    c.a = start.a * (1f - t * t);
                    sr.color = c;
                }

                if (t >= 1f) Destroy(gameObject);
            }
        }

        /// <summary>单个图标：从区域里往上浮，边浮边淡。</summary>
        public sealed class IconFx : MonoBehaviour
        {
            private SpriteRenderer sr;
            private Vector2 offset;
            private float life;
            private float rise;
            private float age;
            private Vector3 origin;

            public void Init(Vector2 localOffset, float lifetime, float riseSpeed)
            {
                sr = GetComponent<SpriteRenderer>();
                offset = localOffset;
                life = Mathf.Max(0.1f, lifetime);
                rise = riseSpeed;
                origin = transform.position;
                transform.position = origin + (Vector3)offset;
            }

            private void Update()
            {
                float dt = Time.deltaTime;
                age += dt;

                float t = Mathf.Clamp01(age / life);

                transform.position = origin + (Vector3)offset + Vector3.up * (rise * age);

                if (sr != null)
                {
                    var c = sr.color;
                    c.a = 1f - t * t;
                    sr.color = c;
                }

                if (t >= 1f) Destroy(gameObject);
            }
        }
    }
}
