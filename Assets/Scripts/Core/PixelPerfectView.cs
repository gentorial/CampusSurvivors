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

        private void Build(Camera camera)
        {
            cam = camera;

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

        private void Update()
        {
            if (Screen.width != lastW || Screen.height != lastH) Layout();
        }

        private void Layout()
        {
            if (screen == null) return;

            lastW = Screen.width;
            lastH = Screen.height;

            if (lastW <= 0 || lastH <= 0) return;

            // 渲染分辨率跟着窗口走（上限 2560×1440），避免放大后发糊
            ResizeToScreen();

            // ── 铺满屏幕：取较大的缩放倍率，宁可裁掉一点边缘也不留黑边 ──
            float scaleX = lastW / (float)RenderWidth;
            float scaleY = lastH / (float)RenderHeight;
            float scale = Mathf.Max(scaleX, scaleY);

            var rt = screen.rectTransform;

            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);

            rt.sizeDelta = new Vector2(RenderWidth * scale, RenderHeight * scale);

            // 优先护住左下角：画面超出时多出来的部分从「上 / 右」裁掉
            float overflowX = RenderWidth * scale - lastW;
            float overflowY = RenderHeight * scale - lastH;

            rt.anchoredPosition = new Vector2(overflowX * 0.5f, overflowY * 0.5f);
        }

        /// <summary>按窗口尺寸重建 RenderTexture（保持 16:9 取景，像素密度跟屏幕）。</summary>
        private void ResizeToScreen()
        {
            int w = Mathf.Clamp(lastW, 1280, 2560);
            int h = Mathf.Clamp(Mathf.RoundToInt(w * 9f / 16f), 720, 1440);

            if (target == null || (target.width == w && target.height == h)) return;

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

            if (cam != null)
            {
                cam.targetTexture = target;
                cam.aspect = (float)RenderWidth / RenderHeight;
            }

            if (screen != null) screen.texture = target;
        }

        private void Apply(bool on)
        {
            if (cam == null || target == null) return;

            if (on)
            {
                cam.targetTexture = target;
                cam.aspect = (float)RenderWidth / RenderHeight;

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
