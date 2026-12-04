using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 出场特效：玩家出现时脚下扩散一圈半透明蓝环 + 柔光。
    /// 开局、每次传送落地都会播一次。
    /// </summary>
    public static class SpawnRingFx
    {
        public static void Play(Vector2 position, float radius = 1.1f)
        {
            PlayRing(position, radius, new Color(0.55f, 0.8f, 1f, 0.85f));
            PlayGlow(position, radius * 1.1f, new Color(0.5f, 0.78f, 1f, 0.35f));
        }

        private static void PlayRing(Vector2 position, float radius, Color color)
        {
            var go = new GameObject("SpawnRing");
            RunLifecycle.AttachTransient(go, false);
            go.transform.position = new Vector3(position.x, position.y, 0f);
            go.transform.localScale = Vector3.one * (radius * 2f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = UiArt.Ring();
            sr.color = color;
            sr.sortingOrder = 1350;

            go.AddComponent<RingTween>().Init(sr, color, radius * 2f, radius * 4.4f, 0.55f);
        }

        private static void PlayGlow(Vector2 position, float radius, Color color)
        {
            var go = new GameObject("SpawnGlow");
            RunLifecycle.AttachTransient(go, false);
            go.transform.position = new Vector3(position.x, position.y, 0f);
            go.transform.localScale = Vector3.one * (radius * 2f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = UiArt.Glow();
            sr.color = color;
            sr.sortingOrder = 1340;

            go.AddComponent<RingTween>().Init(sr, color, radius * 2f, radius * 3.6f, 0.45f);
        }

        public sealed class RingTween : MonoBehaviour
        {
            private SpriteRenderer sr;
            private Color baseColor;
            private float from;
            private float to;
            private float life;
            private float age;

            public void Init(SpriteRenderer renderer, Color color, float startScale, float endScale, float lifetime)
            {
                sr = renderer;
                baseColor = color;
                from = startScale;
                to = endScale;
                life = Mathf.Max(0.05f, lifetime);
            }

            private void Update()
            {
                age += Time.deltaTime;

                float t = Mathf.Clamp01(age / life);

                float s = Mathf.Lerp(from, to, t);
                transform.localScale = new Vector3(s, s, 1f);

                if (sr != null)
                {
                    var c = baseColor;
                    c.a = baseColor.a * (1f - t) * (1f - t);
                    sr.color = c;
                }

                if (t >= 1f) Destroy(gameObject);
            }
        }
    }
}
