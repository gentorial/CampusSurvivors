using UnityEngine;
using UnityEngine.UI;

namespace Campus
{
    /// <summary>
    /// 低分辨率渲染管线（方案 B）。
    ///
    /// 做法：
    ///   · 主相机不直接画屏幕，而是渲染到一张 640×360 的 RenderTexture；
    ///   · 用一个全屏 RawImage 把它**按整数倍**放大贴到屏幕上；
    ///   · UI（卡牌/HUD/菜单）不在这条链路上，保持 1920×1080 绘制，依然清晰。
    ///
    /// 当前是 960×540（1080p 下正好 2 倍）：
    ///   一屏 21.3 米 ÷ 960 ≈ 每米 45 像素，
    ///   比 640×360 细腻一档，又不至于像原生分辨率那样完全没有"画"的质感。
    ///
    /// 为什么必须整数倍：
    ///   2.5 倍那种非整数放大，会让相邻像素一大一小，横移时整片画面在抖（pixel swimming）。
    ///   宁可留黑边也要整数倍。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PixelPerfectView : MonoBehaviour
    {
        public const int RenderWidth = 1920;
        public const int RenderHeight = 1080;

        private static PixelPerfectView instance;

        private RenderTexture target;
        private RawImage screen;
        private Canvas canvas;
        private Camera cam;
        private Camera screenCam;

        private int lastW;
        private int lastH;

        public static PixelPerfectView Create(Camera camera, Transform parent)
        {
            if (instance != null) return instance;

            var go = new GameObject("[PixelPerfectView]");
            go.transform.SetParent(parent, false);

            var view = go.AddComponent<PixelPerfectView>();
            view.Build(camera);

            instance = view;

            return view;
        }

        public static void SetEnabled(bool on)
        {
            if (instance == null) return;

            instance.Apply(on);
        }

        private bool bypassOnMobile;
        private bool userEnabled = true;

        private void Build(Camera camera)
        {
            cam = camera;
            MobilePlatform.TouchModeChanged += HandleTouchModeChanged;
            bypassOnMobile = MobilePlatform.IsMobileRuntime;

            // 移动端（Android / 手机端 WebGL）跳过离屏 RenderTexture 二次 Blit：
            //  · 20:9 / 19.5:9 全面屏直接按原生宽高比渲染，主角始终居中且不裁切上下视野；
            //  · 省去全屏 RT 显存与 Blit 带宽，显著降低手机发热并提升帧率。
            if (bypassOnMobile)
            {
                cam.targetTexture = null;
                cam.ResetAspect();
                return;
            }

            target = new RenderTexture(RenderWidth, RenderHeight, 16, RenderTextureFormat.ARGB32)
            {
                // 卡通向：Bilinear。Point 会在非整数倍时出现"有的像素两格宽、有的只有一格"的抖动
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                antiAliasing = 1,
            };

            target.Create();

            cam.targetTexture = target;
            cam.aspect = (float)RenderWidth / RenderHeight;

            // 相机都渲到 RT 之后，屏幕就没有相机了，Unity 会在 Game 视图里提示
            // "No cameras rendering"。加一台什么都不画的空相机，让它负责清屏即可。
            var screenCamGo = new GameObject("ScreenCamera");
            screenCamGo.transform.SetParent(transform, false);

            screenCam = screenCamGo.AddComponent<Camera>();
            screenCam.clearFlags = CameraClearFlags.SolidColor;
            screenCam.backgroundColor = Color.black;
            screenCam.cullingMask = 0;
            screenCam.depth = -100f;
            screenCam.orthographic = true;
            screenCam.orthographicSize = 5f;
            screenCam.allowHDR = false;
            screenCam.allowMSAA = false;

            // 黑底画布：负责整数倍放大 + 黑边（letterbox）
            var canvasGo = new GameObject("ViewCanvas");
            canvasGo.transform.SetParent(transform, false);

            canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = -100;   // 压在所有 UI 之下

            // 背景黑：非整数倍时露出的边
            var blackGo = new GameObject("Letterbox");
            blackGo.transform.SetParent(canvasGo.transform, false);

            var black = blackGo.AddComponent<Image>();
            black.color = Color.black;
            black.raycastTarget = false;

            var brt = black.rectTransform;
            brt.anchorMin = Vector2.zero;
            brt.anchorMax = Vector2.one;
            brt.offsetMin = Vector2.zero;
            brt.offsetMax = Vector2.zero;

            // 画面
            var imgGo = new GameObject("GameView");
            imgGo.transform.SetParent(canvasGo.transform, false);

            screen = imgGo.AddComponent<RawImage>();
            screen.texture = target;
            screen.raycastTarget = false;

            var rt = screen.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);

            Layout();
        }

        private void HandleTouchModeChanged()
        {
            if (bypassOnMobile || !MobilePlatform.IsMobileRuntime) return;

            bypassOnMobile = true;

            if (cam != null)
            {
                cam.targetTexture = null;
                cam.ResetAspect();
            }

            if (target != null)
            {
                target.Release();
                Destroy(target);
                target = null;
            }

            if (canvas != null)
            {
                Destroy(canvas.gameObject);
                canvas = null;
                screen = null;
            }

            if (screenCam != null)
            {
                Destroy(screenCam.gameObject);
                screenCam = null;
            }
        }

        private void Update()
        {
            if (bypassOnMobile || !userEnabled)
            {
                if (cam != null && (Screen.width != lastW || Screen.height != lastH))
                {
                    lastW = Screen.width;
                    lastH = Screen.height;
                    cam.ResetAspect();
                }

                return;
            }

            if (Screen.width != lastW || Screen.height != lastH) Layout();
        }

        private void Layout()
        {
            if (bypassOnMobile || screen == null) return;

            lastW = Screen.width;
            lastH = Screen.height;

            if (lastW <= 0 || lastH <= 0) return;

            // 渲染分辨率与宽高比跟着窗口走（兼容 16:9 / 16:10 / 21:9，不再硬裁切或偏移主角）
            ResizeToScreen();

            var rt = screen.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        /// <summary>按窗口实际宽高比重建 RenderTexture（上限 2560×1440），避免超宽屏裁切视野。</summary>
        private void ResizeToScreen()
        {
            float aspect = Mathf.Clamp(lastW / (float)Mathf.Max(1, lastH), 1.25f, 2.5f);
            int w = Mathf.Clamp(lastW, 1280, 2560);
            int h = Mathf.RoundToInt(w / aspect);

            if (h > 1440)
            {
                h = 1440;
                w = Mathf.Clamp(Mathf.RoundToInt(h * aspect), 1280, 2560);
            }
            else if (h < 720)
            {
                h = 720;
                w = Mathf.Clamp(Mathf.RoundToInt(h * aspect), 900, 2560);
            }

            if (target == null || (target.width == w && target.height == h))
            {
                if (userEnabled && cam != null && target != null) cam.aspect = (float)target.width / target.height;
                return;
            }

            if (target != null)
            {
                if (cam != null) cam.targetTexture = null;

                target.Release();
                Destroy(target);
            }

            target = new RenderTexture(w, h, 16, RenderTextureFormat.ARGB32)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                antiAliasing = 1,
            };

            target.Create();

            if (userEnabled && cam != null)
            {
                cam.targetTexture = target;
                cam.aspect = (float)w / h;
            }

            if (screen != null) screen.texture = target;
        }

        private void Apply(bool on)
        {
            userEnabled = on;
            if (bypassOnMobile || cam == null || target == null) return;

            if (on)
            {
                if (Screen.width != lastW || Screen.height != lastH) Layout();
                cam.targetTexture = target;
                cam.aspect = (float)target.width / target.height;

                if (canvas != null) canvas.enabled = true;
                if (screenCam != null) screenCam.enabled = true;
            }
            else
            {
                cam.targetTexture = null;
                cam.ResetAspect();

                // 整个画布一起关：只关 RawImage 的话，下面的黑色 letterbox 还会盖满屏幕
                if (canvas != null) canvas.enabled = false;
                if (screenCam != null) screenCam.enabled = false;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            instance = null;
        }

        private void OnDestroy()
        {
            MobilePlatform.TouchModeChanged -= HandleTouchModeChanged;
            if (instance == this) instance = null;

            if (cam != null)
            {
                cam.targetTexture = null;
                cam.ResetAspect();
            }

            if (target != null)
            {
                target.Release();
                Destroy(target);
            }
        }
    }
}
