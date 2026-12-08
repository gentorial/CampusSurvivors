using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Campus
{
    /// <summary>
    /// 卡片"刷出 → 翻面 → 显字"的成套动画。
    ///
    /// 时序（秒，全部不受 timeScale 影响，暂停时也能播）：
    ///   0.00  卡背弹出（0.86 → 1.05 → 1 的过冲），同时放一圈像素火花
    ///   0.16  开始翻面，scaleX 1 → 0 → 1，翻到一半时换成卡面
    ///   0.50  卡面亮的瞬间再放一次更华丽的粒子（外圈 + 四角）
    ///   0.62  中间蒙版与文字淡入
    ///
    /// 翻面用 scaleX 而不是 Y 轴旋转：
    /// ScreenSpaceOverlay 下 Y 轴旋转会把图镜像，翻到背面时文字会反着，
    /// 用 scaleX 压缩 + 中途换图，视觉上一样是"转半圈"，但没有镜像问题。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CardFlipFx : MonoBehaviour
    {
        private RectTransform rt;
        private Image back;
        private Image face;
        private CanvasGroup content;
        private CanvasGroup shell;

        private float delay;
        private float t;
        private bool firstBurst;
        private bool secondBurst;
        private bool swapped;

        private const float PopTime = 0.16f;
        private const float FlipStart = 0.16f;
        private const float FlipTime = 0.39f;   // 比原来慢 15%
        private const float ContentStart = 0.52f;

        private Vector2 homePos;
        private bool hasHomePos;

        public void Setup(Image backImage, Image faceImage, CanvasGroup contentGroup, CanvasGroup shellGroup)
        {
            rt = (RectTransform)transform;
            back = backImage;
            face = faceImage;
            content = contentGroup;
            shell = shellGroup;

            if (rt != null)
            {
                // 每次 Setup 无条件刷新 homePos，防止候选数量变化重排后旧 CardFlipFx 把卡片拉回旧坐标叠压
                homePos = rt.anchoredPosition;
                hasHomePos = true;
            }
        }

        public void Play(float delaySeconds)
        {
            delay = delaySeconds;
            t = 0f;
            firstBurst = false;
            secondBurst = false;
            swapped = false;

            if (!hasHomePos && rt != null)
            {
                homePos = rt.anchoredPosition;
                hasHomePos = true;
            }

            if (shell != null) shell.alpha = 0f;
            if (content != null) content.alpha = 0f;

            SetFaceVisible(false);

            rt.localScale = Vector3.one * 0.94f;
            rt.anchoredPosition = homePos + new Vector2(0f, -26f);
        }

        private void OnDisable()
        {
            if (hasHomePos && rt != null)
            {
                rt.anchoredPosition = homePos;
                rt.localScale = Vector3.one;
            }
        }

        private void SetFaceVisible(bool faceUp)
        {
            if (back != null) back.gameObject.SetActive(!faceUp);
            if (face != null) face.gameObject.SetActive(faceUp);
        }

        private void Update()
        {
            if (rt == null) return;

            t += Time.unscaledDeltaTime;

            float k = t - delay;

            if (k < 0f)
            {
                if (shell != null) shell.alpha = 0f;
                return;
            }

            // ── 1. 弹出 ──
            if (k < PopTime)
            {
                float p = k / PopTime;

                float scale = p < 0.7f
                    ? Mathf.Lerp(0.94f, 1.03f, Ease(p / 0.7f))
                    : Mathf.Lerp(1.03f, 1f, Ease((p - 0.7f) / 0.3f));

                rt.localScale = new Vector3(scale, scale, 1f);
                rt.anchoredPosition = homePos + new Vector2(0f, -26f * (1f - Ease(p)));

                if (shell != null) shell.alpha = Mathf.Clamp01(p * 2.5f);

                if (!firstBurst)
                {
                    firstBurst = true;
                    Burst(18, 80f, new Color(0.78f, 0.92f, 1f, 1f), 0.32f);
                }

                return;
            }

            // ── 2. 翻面 ──
            if (k < FlipStart + FlipTime)
            {
                float p = Mathf.Clamp01((k - FlipStart) / FlipTime);

                float sx = Mathf.Abs(Mathf.Cos(p * Mathf.PI));

                rt.localScale = new Vector3(Mathf.Max(0.02f, sx), 1f, 1f);
                rt.anchoredPosition = homePos;

                if (shell != null) shell.alpha = 1f;

                if (!swapped && p >= 0.5f)
                {
                    swapped = true;
                    SetFaceVisible(true);
                }

                return;
            }

            // ── 3. 卡面 + 粒子 + 文字 ──
            rt.localScale = Vector3.one;
            rt.anchoredPosition = homePos;

            if (shell != null) shell.alpha = 1f;

            if (!swapped)
            {
                swapped = true;
                SetFaceVisible(true);
            }

            if (!secondBurst)
            {
                secondBurst = true;

                Burst(36, 150f, new Color(1f, 0.94f, 0.72f, 1f), 0.48f);
                Burst(18, 78f, new Color(0.85f, 0.95f, 1f, 1f), 0.60f);
                Burst(12, 40f, new Color(1f, 1f, 0.94f, 1f), 0.30f);
                RingFlash();
            }

            if (k >= ContentStart && content != null)
            {
                content.alpha = Mathf.Clamp01((k - ContentStart) / 0.22f);
            }

            if (k > ContentStart + 0.5f)
            {
                if (content != null) content.alpha = 1f;
                Destroy(this);
            }
        }

        private static float Ease(float x)
        {
            x = Mathf.Clamp01(x);
            return 1f - (1f - x) * (1f - x);
        }

        /// <summary>像素方块粒子：从卡片中心往外飞散。</summary>
        private void Burst(int count, float distance, Color color, float life)
        {
            var layer = new GameObject("Burst", typeof(RectTransform));
            layer.transform.SetParent(transform, false);

            var lrt = (RectTransform)layer.transform;
            lrt.anchorMin = new Vector2(0.5f, 0.5f);
            lrt.anchorMax = new Vector2(0.5f, 0.5f);
            lrt.sizeDelta = Vector2.zero;

            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("p" + i, typeof(RectTransform));
                go.transform.SetParent(layer.transform, false);

                var img = go.AddComponent<Image>();
                img.sprite = SpriteFactory.Square;
                img.raycastTarget = false;

                float size = Random.Range(4f, 12f);
                img.rectTransform.sizeDelta = new Vector2(size, size);
                img.color = color;

                float ang = Mathf.PI * 2f * i / count + Random.Range(-0.25f, 0.25f);
                float dist = distance * Random.Range(0.7f, 1.25f);

                var p = go.AddComponent<PixelBurst>();
                p.Init(new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * dist, life * Random.Range(0.8f, 1.2f));
            }

            // 粒子全部结束后清掉空 Burst 容器，避免卡片层级无限累积空节点
            layer.AddComponent<UnscaledDestroyAfter>().Init(life * 1.25f + 0.05f);
        }

        private static readonly System.Collections.Generic.Dictionary<string, Sprite> RingCache =
            new System.Collections.Generic.Dictionary<string, Sprite>();

        /// <summary>
        /// 和卡片同形状的长方形光环：
        /// 按卡片的宽高比例现画一张圆角矩形描边（描边 4.5px，比原来粗 50%），
        /// 贴到卡外 1.15 倍大小 —— 不再是圆环，而是围着卡的一圈矩形光。
        /// </summary>
        private static Sprite RectRing(float w, float h, float stroke)
        {
            int tw = 256;
            int th = Mathf.Max(8, Mathf.RoundToInt(tw * h / Mathf.Max(1f, w)));
            string key = tw + "x" + th + "s" + stroke.ToString("0.0");

            Sprite cached;

            if (RingCache.TryGetValue(key, out cached) && cached != null) return cached;

            var tex = new Texture2D(tw, th, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;

            var px = new Color[tw * th];

            float pad = 6f;
            float r = Mathf.Min(tw, th) * 0.10f;

            for (int y = 0; y < th; y++)
            {
                for (int x = 0; x < tw; x++)
                {
                    float fx = x + 0.5f;
                    float fy = y + 0.5f;

                    // 圆角矩形的"到边框的距离"（SDF 近似）
                    float dx = Mathf.Max(pad + r - fx, fx - (tw - pad - r), 0f);
                    float dy = Mathf.Max(pad + r - fy, fy - (th - pad - r), 0f);

                    float d = Mathf.Sqrt(dx * dx + dy * dy) - r;

                    float a = 1f - Mathf.Clamp01(Mathf.Abs(d + stroke * 0.5f) / (stroke * 0.5f));

                    px[y * tw + x] = new Color(1f, 1f, 1f, a * a);
                }
            }

            tex.SetPixels(px);
            tex.Apply();

            cached = Sprite.Create(tex, new Rect(0, 0, tw, th), new Vector2(0.5f, 0.5f), 100f);
            RingCache[key] = cached;

            return cached;
        }

        /// <summary>
        /// 翻面瞬间的光环：挂在卡片的**父节点**上，
        /// 尺寸比卡片大 1.5 倍、从卡片外缘向外扩散，
        /// 这样是"围着卡片炸开"，而不是压在卡面中间糊住字。
        /// </summary>
        private void RingFlash()
        {
            var parent = rt.parent;

            if (parent == null) return;

            var go = new GameObject("Ring", typeof(RectTransform));
            go.transform.SetParent(parent, false);

            var img = go.AddComponent<Image>();
            img.sprite = RectRing(rt.rect.width * 1.15f, rt.rect.height * 1.15f, 4.5f);
            img.raycastTarget = false;
            img.color = new Color(1f, 0.97f, 0.86f, 0.9f);

            var ringRt = img.rectTransform;

            // 卡片是按 anchorMin/Max 拉伸定位的，anchoredPosition 永远是 (0,0)——
            // 之前三个光环全叠在屏幕中央就是这个原因。
            // 这里把光环锚到"卡片自己的中心"（anchor 中点），位置才是对的。
            // 卡片现在用「中心锚点 + anchoredPosition 偏移」定位，
            // 光环必须跟着卡片的偏移走，否则三张卡的光环又全叠在屏幕中心
            ringRt.anchorMin = new Vector2(0.5f, 0.5f);
            ringRt.anchorMax = new Vector2(0.5f, 0.5f);
            ringRt.anchoredPosition = rt.anchoredPosition;

            Vector2 cardSize = rt.rect.size;

            ringRt.sizeDelta = new Vector2(cardSize.x * 1.15f, cardSize.y * 1.15f);

            go.AddComponent<RingFlashFx>().Init(0.94f, 1.22f, 0.45f);
        }
    }

    /// <summary>白光圈：在卡外扩散并淡出。</summary>
    public sealed class RingFlashFx : MonoBehaviour
    {
        private RectTransform rt;
        private Image img;
        private float t;

        private float startScale = 0.95f;
        private float endScale = 1.55f;
        private float life = 0.42f;

        public void Init(float from, float to, float duration)
        {
            startScale = from;
            endScale = to;
            life = Mathf.Max(0.05f, duration);
        }

        private void Awake()
        {
            rt = (RectTransform)transform;
            img = GetComponent<Image>();
        }

        private void Update()
        {
            t += Time.unscaledDeltaTime;

            float k = Mathf.Clamp01(t / life);

            rt.localScale = Vector3.one * Mathf.Lerp(startScale, endScale, 1f - (1f - k) * (1f - k));

            if (img != null)
            {
                var c = img.color;
                c.a = 0.9f * (1f - k);
                img.color = c;
            }

            if (k >= 1f) Destroy(gameObject);
        }
    }

    /// <summary>按不受 timeScale 影响的计时销毁空特效容器。</summary>
    public sealed class UnscaledDestroyAfter : MonoBehaviour
    {
        private float remain;

        public void Init(float seconds) { remain = Mathf.Max(0.05f, seconds); }

        private void Update()
        {
            remain -= Time.unscaledDeltaTime;
            if (remain <= 0f) Destroy(gameObject);
        }
    }
}
