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
        private const string VideoRelativePath = "Video/menu_loop.mp4";
        private const string FallbackVideoResource = "Video/menu_loop";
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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetStatic()
        {
            TearProgress = 0f;
            instance = null;
        }

        public static void HideImmediate()
        {
            if (instance != null && !instance.tearing) instance.HideAll();
        }

        private void OnDestroy()
        {
            MobilePlatform.AudioUnlocked -= HandleAudioUnlocked;
            MobilePlatform.TouchModeChanged -= HandleTouchModeChanged;

            if (instance == this) instance = null;

            if (player != null)
            {
                player.Stop();
                player.targetTexture = null;
            }

            if (rt != null)
            {
                rt.Release();
                Destroy(rt);
                rt = null;
            }

            if (leftMat != null)
            {
                Destroy(leftMat);
                leftMat = null;
            }

            if (rightMat != null)
            {
                Destroy(rightMat);
                rightMat = null;
            }
        }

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
            var canvasRt = UiFlatKit.CreateOverlayCanvas(transform, "Canvas", 250, out var canvas, withSafeArea: false, raycastable: false);
            var canvasGo = canvas.gameObject;
            canvasRoot = canvasGo;

            MobilePlatform.TouchModeChanged -= HandleTouchModeChanged;
            MobilePlatform.TouchModeChanged += HandleTouchModeChanged;

            // ── 视频（先预绘静态背景到 RenderTexture，防止缓冲首帧黑屏与 WebGL 异步撕裂空白）──
            var artSprite = SpriteLoader.Load("Art/Maps/sakura_avenue", 32f);

            rt = new RenderTexture(1920, 1080, 0, RenderTextureFormat.ARGB32);
            rt.Create();

            if (artSprite != null && artSprite.texture != null)
            {
                Graphics.Blit(artSprite.texture, rt);
            }

            screen = MakeRaw(canvasGo.transform, "Screen", rt);
            CutVideosIntoHalves(canvasGo.transform, rt);

#if UNITY_WEBGL && !UNITY_EDITOR
            // 手机端 WebGL 跳过大体积背景视频（避开首屏下载慢与移动端浏览器自动播放策略拦截），直接使用已预绘静态图
            bool useUrl = !MobilePlatform.IsMobileWeb;
            string videoUrl = useUrl ? Application.streamingAssetsPath.TrimEnd('/') + "/" + VideoRelativePath : null;
#elif UNITY_ANDROID && !UNITY_EDITOR
            // Android 的 StreamingAssets 位于 APK 压缩包内，File.Exists 恒为 false，需直接传 jar URL 给 VideoPlayer
            string videoUrl = Application.streamingAssetsPath.TrimEnd('/') + "/" + VideoRelativePath;
            bool useUrl = true;
#else
            string localVideo = System.IO.Path.Combine(Application.streamingAssetsPath, VideoRelativePath);
            bool useUrl = System.IO.File.Exists(localVideo);
            string videoUrl = useUrl ? new System.Uri(localVideo).AbsoluteUri : null;
#endif

            if (useUrl)
            {
                player = gameObject.AddComponent<VideoPlayer>();
                player.source = VideoSource.Url;
                player.url = videoUrl;
                player.isLooping = true;
                player.playOnAwake = false;
                player.renderMode = VideoRenderMode.RenderTexture;
                player.targetTexture = rt;
                player.audioOutputMode = VideoAudioOutputMode.None;

                player.prepareCompleted += vp =>
                {
                    if (vp == null) return;

                    if (MobilePlatform.IsMobileWeb)
                    {
                        vp.Stop();
                        return;
                    }

                    if (vp.length > 0.01)
                    {
                        vp.playbackSpeed = Mathf.Clamp((float)(vp.length / 15.0), 0.15f, 1f);
                    }

                    if (!tearing && canvasRoot != null && canvasRoot.activeSelf) vp.Play();
                };

                player.errorReceived += (_, msg) =>
                    Debug.LogWarning("[主页] 视频加载失败，保留静态背景：" + msg);

                player.Prepare();
            }
            else
            {
                var clip = Resources.Load<VideoClip>(FallbackVideoResource);

                if (clip != null)
                {
                    player = gameObject.AddComponent<VideoPlayer>();
                    player.clip = clip;
                    player.isLooping = true;
                    player.playOnAwake = false;
                    player.renderMode = VideoRenderMode.RenderTexture;
                    player.targetTexture = rt;
                    player.audioOutputMode = VideoAudioOutputMode.None;

                    if (clip.length > 0.01f)
                    {
                        player.playbackSpeed = Mathf.Clamp((float)(clip.length / 15.0), 0.15f, 1f);
                    }

                    player.Play();
                }
                else
                {
                    Debug.LogWarning("[主页] 没找到 StreamingAssets/" + VideoRelativePath + "，使用静态背景");
                }
            }

            // ── BGM ──
            var clipBgm = Resources.Load<AudioClip>(BgmPath);

            if (clipBgm != null)
            {
                Sfx.EnsureClipLoaded(clipBgm);

                bgm = gameObject.AddComponent<AudioSource>();
                bgm.clip = clipBgm;
                bgm.loop = true;
                bgm.volume = 0.85f;
                bgm.spatialBlend = 0f;
                bgm.ignoreListenerPause = true;
                bgm.playOnAwake = false;

                // WebGL 浏览器 Autoplay Policy 会挂起首帧音频，等用户首次交互与解码完成后再播
                MobilePlatform.AudioUnlocked += HandleAudioUnlocked;
                TryStartBgm();

                Debug.Log($"[主页] BGM 就绪：{clipBgm.name}，时长 {clipBgm.length:0.0} 秒，音量 {bgm.volume}");
            }
            else
            {
                Debug.LogWarning("[主页] 没找到 BGM Resources/" + BgmPath + ".wav");
            }
        }

        private void Update()
        {
            if (bgm != null && !bgm.isPlaying) TryStartBgm();
        }

        private void HandleAudioUnlocked()
        {
            TryStartBgm(forceRestartIfStalled: true);
        }

        private void TryStartBgm(bool forceRestartIfStalled = false)
        {
            if (tearing || bgm == null || !bgm.enabled || bgm.clip == null) return;
            if (canvasRoot == null || !canvasRoot.activeSelf) return;

#if UNITY_WEBGL && !UNITY_EDITOR
            if (!MobilePlatform.HasUserGestureUnlockedAudio) return;
#endif
            if (!Sfx.EnsureClipLoaded(bgm.clip)) return;

            if (!bgm.isPlaying)
            {
                bgm.Play();
            }
            else if (forceRestartIfStalled && bgm.time <= 0.01f)
            {
                bgm.Stop();
                bgm.Play();
            }
        }

        private static RawImage MakeRaw(Transform parent, string name, Texture tex)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);

            var raw = go.AddComponent<RawImage>();
            raw.texture = tex;
            raw.raycastTarget = false;

            var t = raw.rectTransform;
            t.anchorMin = Vector2.zero;
            t.anchorMax = Vector2.one;
            t.offsetMin = Vector2.zero;
            t.offsetMax = Vector2.zero;

            return raw;
        }

        private void CutVideosIntoHalves(Transform parent, RenderTexture tex)
        {
            var shader = Resources.Load<Shader>("Shaders/DiagSplit");
            if (shader == null) shader = Shader.Find("Campus/DiagSplit");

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

            if (player != null) player.Pause();

            if (screen != null) screen.gameObject.SetActive(false);

            if (leftHalf != null) leftHalf.gameObject.SetActive(true);
            if (rightHalf != null) rightHalf.gameObject.SetActive(true);

            // 白光一闪 + 裂缝（白闪必须挂在 Canvas 下才会渲染）
            var flashGo = new GameObject("Flash");
            flashGo.transform.SetParent(canvasRoot != null ? canvasRoot.transform : transform, false);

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

                // 斜缝滑开：DiagSplit 着色器内部已乘以 _Dir（-1 / +1），两侧都传正的 +off 才会背向拉开
                if (leftMat != null && rightMat != null)
                {
                    float cut = Mathf.Lerp(0.5f, -0.25f, eased);
                    float off = eased * 0.55f;

                    leftMat.SetFloat("_Cut", cut);
                    leftMat.SetFloat("_Offset", off);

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

            if (player != null && !player.isPlaying && !MobilePlatform.IsMobileWeb) player.Play();
            if (bgm != null)
            {
                bgm.enabled = true;
                TryStartBgm();
            }
        }
        private void HandleTouchModeChanged()
        {
            if (!MobilePlatform.IsMobileWeb || player == null) return;

            player.Stop();
            player.targetTexture = null;
            Destroy(player);
            player = null;

            if (rt != null)
            {
                var artSprite = SpriteLoader.Load("Art/Maps/sakura_avenue", 32f);
                if (artSprite != null && artSprite.texture != null)
                {
                    Graphics.Blit(artSprite.texture, rt);
                }
            }
        }
    }
}
