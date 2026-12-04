using UnityEngine;
using UnityEngine.UI;

namespace Campus
{
    /// <summary>
    /// 三选一卡片的"刷出"动画。
    ///
    /// 参考（云顶之弈的卡牌翻出、崩铁货币战争的奖励弹出），
    /// 但按我们的像素粒子画风重做：
    ///   1. 卡片从 0.86 倍放大弹到 1.02 再回落到 1，带一点过冲；
    ///   2. 三张按 0.07 秒错开，从左到右依次弹出；
    ///   3. 弹出瞬间在卡片中心放一圈**像素小方块**粒子，向外飞散并淡出；
    ///   4. 卡片整体从下方轻微上浮 24 像素。
    ///
    /// 全部用 uGUI 的 RectTransform + CanvasGroup 做，不依赖 DOTween。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CardIntroFx : MonoBehaviour
    {
        private RectTransform rt;
        private CanvasGroup group;

        private float delay;
        private float t;
        private Vector2 homePos;
        private bool hasHomePos;
        private bool burst;

        private const float Duration = 0.34f;
        private const float Rise = 26f;

        public static void Play(RectTransform cardRt, CanvasGroup cardGroup, float delaySeconds)
        {
            if (cardRt == null) return;

            var fx = cardRt.GetComponent<CardIntroFx>();

            if (fx == null) fx = cardRt.gameObject.AddComponent<CardIntroFx>();

            fx.Begin(cardGroup, delaySeconds);
        }

        private void Begin(CanvasGroup cardGroup, float delaySeconds)
        {
            rt = (RectTransform)transform;
            group = cardGroup;

            delay = delaySeconds;
            t = 0f;
            burst = false;
            if (!hasHomePos && rt != null)
            {
                homePos = rt.anchoredPosition;
                hasHomePos = true;
            }

            rt.localScale = Vector3.one * 0.86f;
            rt.anchoredPosition = homePos + new Vector2(0f, -Rise);

            if (group != null) group.alpha = 0f;
        }

        private void OnDisable()
        {
            if (hasHomePos && rt != null)
            {
                rt.anchoredPosition = homePos;
                rt.localScale = Vector3.one;
            }
        }

        private void Update()
        {
            if (rt == null) return;

            t += Time.unscaledDeltaTime;

            float k = Mathf.Clamp01((t - delay) / Duration);

            if (k <= 0f)
            {
                if (group != null) group.alpha = 0f;
                return;
            }

            // 过冲曲线：0 → 1.06 → 1
            float scale = k < 0.72f
                ? Mathf.Lerp(0.86f, 1.055f, EaseOut(k / 0.72f))
                : Mathf.Lerp(1.055f, 1f, EaseOut((k - 0.72f) / 0.28f));

            rt.localScale = Vector3.one * scale;
            rt.anchoredPosition = homePos + new Vector2(0f, -Rise * (1f - EaseOut(k)));

            if (group != null) group.alpha = Mathf.Clamp01(k * 3f);

            if (!burst)
            {
                burst = true;
                SpawnParticles();
            }

            if (k >= 1f && rt.localScale.x == 1f)
            {
                rt.localScale = Vector3.one;
                rt.anchoredPosition = homePos;

                if (group != null) group.alpha = 1f;

                Destroy(this);
            }
        }

        private static float EaseOut(float x)
        {
            x = Mathf.Clamp01(x);
            return 1f - (1f - x) * (1f - x);
        }

        /// <summary>像素方块粒子：从卡片中心往外飞，边飞边缩小淡出。</summary>
        private void SpawnParticles()
        {
            var layer = new GameObject("Burst", typeof(RectTransform));
            layer.transform.SetParent(transform, false);

            var lrt = (RectTransform)layer.transform;
            lrt.anchorMin = new Vector2(0.5f, 0.5f);
            lrt.anchorMax = new Vector2(0.5f, 0.5f);
            lrt.sizeDelta = Vector2.zero;

            int count = 10;

            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("p" + i, typeof(RectTransform));
                go.transform.SetParent(layer.transform, false);

                var img = go.AddComponent<Image>();
                img.sprite = SpriteFactory.Square;
                img.raycastTarget = false;

                float size = Random.Range(4f, 9f);
                img.rectTransform.sizeDelta = new Vector2(size, size);

                img.color = new Color(1f, 0.95f, 0.75f, 1f);

                float ang = Mathf.PI * 2f * i / count + Random.Range(-0.3f, 0.3f);
                float dist = Random.Range(52f, 96f);

                var p = go.AddComponent<PixelBurst>();
                p.Init(new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * dist, Random.Range(0.26f, 0.42f));
            }

            layer.AddComponent<UnscaledDestroyAfter>().Init(0.5f);
        }
    }

    /// <summary>单个像素粒子的位移 + 淡出。</summary>
    public sealed class PixelBurst : MonoBehaviour
    {
        private RectTransform rt;
        private Image img;
        private Vector2 dir;
        private float life;
        private float t;

        public void Init(Vector2 direction, float duration)
        {
            rt = (RectTransform)transform;
            img = GetComponent<Image>();
            dir = direction;
            life = duration;
        }

        private void Update()
        {
            if (rt == null) return;

            t += Time.unscaledDeltaTime;

            float k = Mathf.Clamp01(t / life);

            rt.anchoredPosition = dir * (1f - (1f - k) * (1f - k));

            if (img != null)
            {
                var c = img.color;
                c.a = 1f - k;
                img.color = c;
            }

            if (k >= 1f) Destroy(gameObject);
        }
    }
}
