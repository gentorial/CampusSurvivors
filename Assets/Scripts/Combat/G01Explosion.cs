using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 院士发射器的命中爆炸：4 帧序列动画（红黑爆烟 + 冲击碎片）。
    ///
    /// 不挂在子弹上：子弹命中后就回收了，
    /// 动画必须由独立的临时物体播完再自毁。
    /// </summary>
    public sealed class G01Explosion : MonoBehaviour
    {
        private const int Frames = 4;
        private static Sprite[] cached;

        private SpriteRenderer sr;
        private float frameTime = 0.12f;
        private float timer;
        private int index;

        public static void Play(Vector2 position, float radius)
        {
            if (cached == null || cached.Length == 0) cached = LoadFrames();

            var go = new GameObject("G01Explosion");
            RunLifecycle.AttachTransient(go, false);
            go.transform.position = new Vector3(position.x, position.y, 0f);

            float size = Mathf.Max(1f, radius * 2.6f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 1500;

            var spr = cached.Length > 0 ? cached[0] : null;

            if (spr != null)
            {
                float world = Mathf.Max(spr.bounds.size.x, spr.bounds.size.y);

                if (world > 0.0001f) go.transform.localScale = Vector3.one * (size / world);
            }

            sr.sprite = spr;

            var anim = go.AddComponent<G01Explosion>();
            anim.sr = sr;
            anim.frameTime = 0.12f;

            // 附带一层常规爆炸，保证不漏伤害反馈
            FxKit.Sparks(position, 14, radius * 3.4f, new Color(1f, 0.55f, 0.35f),
                new Color(0.8f, 0.2f, 0.15f), 0.16f, 0.45f);
        }

        private static Sprite[] LoadFrames()
        {
            var list = new System.Collections.Generic.List<Sprite>();

            for (int i = 0; i < Frames; i++)
            {
                var s = Resources.Load<Sprite>("Art/Explosion/g01_" + i);

                if (s == null) break;

                list.Add(s);
            }

            return list.ToArray();
        }

        private void Update()
        {
            if (cached == null || cached.Length == 0)
            {
                Destroy(gameObject);
                return;
            }

            timer += Time.deltaTime;

            while (timer >= frameTime)
            {
                timer -= frameTime;
                index++;

                if (index >= cached.Length)
                {
                    Destroy(gameObject);
                    return;
                }

                if (sr != null) sr.sprite = cached[index];
            }

            // 后段稍微放大 + 淡出
            float t = (float)index / Mathf.Max(1, cached.Length - 1);

            transform.localScale *= 1f + 0.35f * Time.deltaTime;

            if (sr != null && index >= cached.Length - 1)
            {
                var c = sr.color;
                c.a = Mathf.Max(0f, c.a - Time.deltaTime * 2.2f);
                sr.color = c;
            }
        }
    }
}
