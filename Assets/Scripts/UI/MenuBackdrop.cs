using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace Campus
{
    /// <summary>
    /// 主菜单背景：循环视频 + 循环 BGM。
    ///
    ///  · 视频渲染到 1920×1080 的 RenderTexture，再用 RawImage 铺满屏幕（保持原分辨率与比例）
    ///  · 开场时把画面「冻结 + 沿对角线撕开」，用于进入游戏的转场
    /// </summary>
    public sealed class MenuBackdrop : MonoBehaviour
    {
        private const string VideoPath = "Video/menu_loop";
        private const string BgmPath = "Audio/menu_bgm";

        private static MenuBackdrop instance;

        private VideoPlayer player;
        private RenderTexture rt;
        private RawImage screen;

        private GameObject canvasRoot;

        private RawImage leftHalf;
        private RawImage rightHalf;
        private Material leftMat;
        private Material rightMat;

        private AudioSource bgm;
        private RawImage whiteFlash;

        private bool tearing;
        private float tearTime;

        public static MenuBackdrop Create(Transform parent)
        {
            var go = new GameObject("[MenuBackdrop]");
            go.transform.SetParent(parent, false);

            var backdrop = go.AddComponent<MenuBackdrop>();
            backdrop.Build();

            instance = backdrop;

            return backdrop;
        }

        private void Build()
        {
            var canvasGo = new GameObject("Canvas");
            canvasGo.transform.SetParent(transform, false);

            canvasRoot = canvasGo;

            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 250;          // 在菜单面板下面

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // ── 视频 ──
            var clip = Resources.Load<VideoClip>(VideoPath);

            if (clip != null)
            {
                rt = new RenderTexture(1920, 1080, 0, RenderTextureFormat.ARGB32);
                rt.Create();

                player = gameObject.AddComponent<VideoPlayer>();
                player.clip = clip;
                player.isLooping = true;
                player.playOnAwake = false;
                player.renderMode = VideoRenderMode.RenderTexture;
                player.targetTexture = rt;
                player.audioOutputMode = VideoAudioOutputMode.None;

                // 循环时长压到约 15 秒（原片多长就按比例降速）
                if (clip.length > 0.01f)
                {
                    player.playbackSpeed = Mathf.Clamp((float)(clip.length / 15.0), 0.15f, 1f);
                }

                player.Play();

                screen = MakeRaw(canvasGo.transform, "Screen", rt);
                CutVideosIntoHalves(canvasGo.transform, rt);
            }
            else
            {
                Debug.LogWarning("[主页] 没找到视频 Resources/" + VideoPath + ".mp4，退回静态背景");

                var artSprite = SpriteLoader.Load("Art/Maps/sakura_avenue", 32f);

                if (artSprite != null)
                {
                    var go = new GameObject("Fallback");
                    go.transform.SetParent(canvasGo.transform, false);

                    var img = go.AddComponent<Image>();
                    img.sprite = artSprite;
                    img.color = new Color(0.6f, 0.7f, 0.9f, 0.9f);

                    var t = img.rectTransform;
                    t.anchorMin = Vector2.zero;
                    t.anchorMax = Vector2.one;
                    t.offsetMin = Vector2.zero;
                    t.offsetMax = Vector2.zero;
                }
            }

            // ── BGM ──
            var clipBgm = Resources.Load<AudioClip>(BgmPath);

            if (clipBgm != null)
            {
                bgm = gameObject.AddComponent<AudioSource>();
                bgm.clip = clipBgm;
                bgm.loop = true;
                bgm.volume = 0.85f;
                bgm.spatialBlend = 0f;
                bgm.ignoreListenerPause = true;
                bgm.playOnAwake = false;
                bgm.Play();

                Debug.Log($"[主页] BGM 播放：{clipBgm.name}，时长 {clipBgm.length:0.0} 秒，音量 {bgm.volume}");
            }
            else
            {
                Debug.LogWarning("[主页] 没找到 BGM Resources/" + BgmPath + ".wav");
            }
        }

        private static RawImage MakeRaw(Transform parent, string name, Texture tex)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);

            var raw = go.AddComponent<RawImage>();
            raw.texture = tex;
            raw.raycastTarget = false;

            FitToBottomLeft(raw.rectTransform, 1920f, 1080f, Screen.width, Screen.height);

            var t = raw.rectTransform;
            t.anchorMin = Vector2.zero;
            t.anchorMax = Vector2.one;
            t.offsetMin = Vector2.zero;
            t.offsetMax = Vector2.zero;

            return raw;
        }

        /// <summary>用两张 RawImage 分别显示左右两半，供撕裂动画使用。</summary>

        /// <summary>
        /// 主界面视频排版：保住左下角，右侧/上侧多余部分裁掉；
        /// 允许最多 5% 的拉伸来减少裁切量。
        /// </summary>
        private static void FitToBottomLeft(RectTransform rt, float videoW, float videoH, float screenW, float screenH)
        {
            if (rt == null || videoW <= 1f || videoH <= 1f || screenW <= 1f || screenH <= 1f) return;

            // 先按铺满屏幕算缩放（取较大的那个比例）
            float scale = Mathf.Max(screenW / videoW, screenH / videoH);

            // 如果裁切太多（超过 5%），就允许轻微压缩，把裁切量拉回来
            float cropX = (videoW * scale - screenW) / Mathf.Max(1f, screenW);
            float cropY = (videoH * scale - screenH) / Mathf.Max(1f, screenH);

            float allowedStretch = 0.05f;

            if (cropX > allowedStretch || cropY > allowedStretch)
            {
                // 用刚好铺满的比例，再让宽或高最多多出 5%
                scale = Mathf.Min(scale, Mathf.Max(screenW / videoW, screenH / videoH) * (1f + allowedStretch) * 0.98f);
            }

            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.sizeDelta = new Vector2(videoW * scale, videoH * scale);
            rt.anchoredPosition = Vector2.zero;
        }

        private void CutVideosIntoHalves(Transform parent, RenderTexture tex)
        {
            var shader = Shader.Find("Campus/DiagSplit");

            leftHalf = MakeRaw(parent, "HalfLeft", tex);
            leftHalf.uvRect = new Rect(0f, 0f, 1f, 1f);
            leftHalf.gameObject.SetActive(false);

            rightHalf = MakeRaw(parent, "HalfRight", tex);
            rightHalf.uvRect = new Rect(0f, 0f, 1f, 1f);
            rightHalf.gameObject.SetActive(false);

            if (shader != null)
            {
                leftMat = new Material(shader);
                leftMat.SetFloat("_Dir", -1f);
                leftMat.SetFloat("_Cut", 0.5f);
                leftMat.SetFloat("_Slope", 1f);
                leftMat.SetFloat("_Offset", 0f);

                rightMat = new Material(shader);
                rightMat.SetFloat("_Dir", 1f);
                rightMat.SetFloat("_Cut", 0.5f);
                rightMat.SetFloat("_Slope", 1f);
                rightMat.SetFloat("_Offset", 0f);

                leftHalf.material = leftMat;
                rightHalf.material = rightMat;
            }
            else
            {
                Debug.LogWarning("[主页] 没找到 Campus/DiagSplit 着色器，撕裂退回左右分屏");

                leftHalf.uvRect = new Rect(0f, 0f, 0.5f, 1f);
                rightHalf.uvRect = new Rect(0.5f, 0f, 0.5f, 1f);
            }
        }

        /// <summary>开始播放撕裂转场（视频冻结）。</summary>
        /// <summary>进游戏时停掉菜单 BGM（地图有自己的 BGM，两者不能同时响）。</summary>
        public static void StopMenuBgm()
        {
            var found = Object.FindObjectsByType<MenuBackdrop>();

            for (int i = 0; i < found.Length; i++)
            {
                var b = found[i];

                if (b == null || b.bgm == null) continue;

                b.bgm.Stop();
                b.bgm.enabled = false;
            }
        }

        public static void PlayTear(System.Action onDone = null)
        {
            if (instance == null)
            {
                onDone?.Invoke();
                return;
            }

            instance.StartTear(onDone);
        }

        private void StartTear(System.Action onDone)
        {
            if (tearing) return;

            tearing = true;
            tearTime = 0f;

            if (player != null) player.Pause();

            if (screen != null) screen.gameObject.SetActive(false);

            if (leftHalf != null) leftHalf.gameObject.SetActive(true);
            if (rightHalf != null) rightHalf.gameObject.SetActive(true);

            // 白光一闪 + 裂缝
            var flashGo = new GameObject("Flash");
            flashGo.transform.SetParent(transform, false);

            whiteFlash = flashGo.AddComponent<RawImage>();
            whiteFlash.color = new Color(1f, 1f, 1f, 0f);
            whiteFlash.raycastTarget = false;

            var t = whiteFlash.rectTransform;
            t.anchorMin = Vector2.zero;
            t.anchorMax = Vector2.one;
            t.offsetMin = Vector2.zero;
            t.offsetMax = Vector2.zero;

            LightningCrack.Spawn(transform, new Vector2(0.06f, 0.94f), new Vector2(0.94f, 0.06f));

            TearProgress = 0f;
            StartCoroutine(FinishTear(onDone));
        }

        /// <summary>撕裂动画进度 0~1（标题等元素跟着一起动）。</summary>
        public static float TearProgress { get; private set; }

        private System.Collections.IEnumerator FinishTear(System.Action onDone)
        {
            const float duration = 1.05f;
            float t = 0f;

            while (t < duration)
            {
                t += Time.unscaledDeltaTime;

                float k = Mathf.Clamp01(t / duration);

                TearProgress = k;

                // 前 25% 只裂缝，然后两侧推开
                float slide = Mathf.Clamp01((k - 0.18f) / 0.82f);
                float eased = slide * slide;

                // 斜缝滑开：用着色器把两半各自沿对角方向推开
                if (leftMat != null && rightMat != null)
                {
                    float cut = Mathf.Lerp(0.5f, -0.25f, eased);
                    float off = eased * 0.55f;

                    leftMat.SetFloat("_Cut", cut);
                    leftMat.SetFloat("_Offset", -off);

                    rightMat.SetFloat("_Cut", 1.25f - cut);
                    rightMat.SetFloat("_Offset", off);

                    // 裂缝辉光随着撕开变淡
                    leftMat.SetFloat("_GlowWidth", Mathf.Lerp(0.08f, 0.005f, eased));
                    rightMat.SetFloat("_GlowWidth", Mathf.Lerp(0.08f, 0.005f, eased));
                }
                else
                {
                    if (leftHalf != null)
                    {
                        var r = leftHalf.rectTransform;
                        r.anchorMin = new Vector2(-eased * 0.85f, 0f);
                        r.anchorMax = new Vector2(0.5f - eased * 0.85f, 1f);
                    }

                    if (rightHalf != null)
                    {
                        var r = rightHalf.rectTransform;
                        r.anchorMin = new Vector2(0.5f + eased * 0.85f, 0f);
                        r.anchorMax = new Vector2(1f + eased * 0.85f, 1f);
                    }
                }

                if (whiteFlash != null)
                {
                    float a = Mathf.Clamp01(1f - k * 3f) * 0.85f;
                    whiteFlash.color = new Color(1f, 1f, 1f, a);
                }

                if (bgm != null) bgm.volume = Mathf.Lerp(0.55f, 0f, k);

                yield return null;
            }

            if (bgm != null) bgm.Stop();

            // 关键：整层关掉，否则残留的半块视频会盖在游戏画面上
            HideAll();

            onDone?.Invoke();
        }

        private void HideAll()
        {
            if (leftHalf != null) leftHalf.gameObject.SetActive(false);
            if (rightHalf != null) rightHalf.gameObject.SetActive(false);

            if (whiteFlash != null) whiteFlash.gameObject.SetActive(false);

            if (canvasRoot != null) canvasRoot.SetActive(false);
        }

        /// <summary>重新回到主菜单时恢复视频与音乐。</summary>
        public void Resume()
        {
            tearing = false;

            if (canvasRoot != null) canvasRoot.SetActive(true);

            if (screen != null) screen.gameObject.SetActive(true);

            if (leftHalf != null)
            {
                leftHalf.gameObject.SetActive(false);
                leftHalf.rectTransform.anchorMin = new Vector2(0f, 0f);
                leftHalf.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            }

            if (rightHalf != null)
            {
                rightHalf.gameObject.SetActive(false);
                rightHalf.rectTransform.anchorMin = new Vector2(0.5f, 0f);
                rightHalf.rectTransform.anchorMax = new Vector2(1f, 1f);
            }

            if (player != null && !player.isPlaying) player.Play();
            if (bgm != null && !bgm.isPlaying) bgm.Play();
        }
    }
}
