using UnityEngine;
using UnityEngine.UI;

namespace Campus
{
    /// <summary>
    /// 常驻的两个小圆钮：背包、暂停。
    ///
    /// 为什么不用文字按钮：录素材和直播时画面里出现"背包/暂停"四个字很出戏，
    /// 这里用程序化画的图标（书包 = 圆角方块 + 提手；暂停 = 两根竖条），
    /// 和 HUD 的像素风一致。
    ///
    /// 快捷键：I / B 背包，P / Esc 暂停。
    /// </summary>
    [DefaultExecutionOrder(1200)]
    public sealed class HudButtons : MonoBehaviour
    {
        private static HudButtons instance;

        private GameObject pauseRoot;
        private Text pauseTipText;
        private bool paused;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            instance = null;
        }

        /// <summary>供切后台 / WebGL 切标签页等系统事件请求暂停。</summary>
        public static void RequestPause()
        {
            if (instance != null && !instance.paused)
            {
                instance.TogglePause();
            }
        }

        public static HudButtons Create(Transform parent)
        {
            var go = new GameObject("[HudButtons]");
            go.transform.SetParent(parent, false);

            var comp = go.AddComponent<HudButtons>();
            comp.Build(go.transform);
            instance = comp;

            return comp;
        }

        private void Build(Transform parent)
        {
            var canvasGo = new GameObject("HudButtonsCanvas");
            canvasGo.transform.SetParent(parent, false);

            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 95;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            var safeRt = UiFlatKit.CreateRect(canvasGo.transform, "SafeArea");
            UiFlatKit.Stretch(safeRt);
            safeRt.gameObject.AddComponent<SafeAreaFitter>();

            // 放在右上角时间/击杀文字下方，按钮放大到 96×96 兼顾桌面与触屏点击
            MakeIconButton(safeRt, "BagButton", new Vector2(-84f, -196f), IconKind.Bag, ToggleBag);
            MakeIconButton(safeRt, "PauseButton", new Vector2(-196f, -196f), IconKind.Pause, TogglePause);
        }

        private void OnDisable()
        {
            if (paused) Resume();
        }

        private void OnDestroy()
        {
            if (paused) Resume();
            if (instance == this) instance = null;
        }

        private void Update()
        {
            // 暂停中：P 或作为栈顶消费 Esc 均可继续
            if (paused)
            {
                if (Input.GetKeyDown(KeyCode.P) || UiModalStack.TryConsumeEscape(this)) Resume();

                return;
            }

            // 无任何模态面板且本帧未消费 Esc 时才打开暂停菜单
            if (UiModalStack.TryConsumeEscapeWhenIdle()
                || (Input.GetKeyDown(KeyCode.P) && !UiModalStack.IsAnyOpen && !GamePause.IsPaused))
            {
                TogglePause();
            }
        }

        private void ToggleBag()
        {
            if (paused) return;

            BackpackPanel.Instance?.Toggle();
        }

        private void TogglePause()
        {
            if (paused)
            {
                Resume();
                return;
            }

            // 有其它模态面板时不抢焦点
            if (UiModalStack.IsAnyOpen || GamePause.IsPaused) return;

            paused = true;

            UiModalStack.Push(this);

            EnsurePauseMenu();
            if (pauseTipText != null)
            {
                pauseTipText.text = MobilePlatform.IsTouchMode ? "点击「继续游戏」恢复" : "P / Esc 也可以继续";
            }
            pauseRoot.SetActive(true);
        }

        private void Resume()
        {
            paused = false;

            UiModalStack.Pop(this);

            if (pauseRoot != null) pauseRoot.SetActive(false);
        }

        private void EnsurePauseMenu()
        {
            if (pauseRoot != null) return;

            pauseRoot = new GameObject("PauseMenu");

            var canvasGo = new GameObject("Canvas");
            canvasGo.transform.SetParent(pauseRoot.transform, false);

            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 320;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // 没有 GraphicRaycaster 的 Canvas = 看得见、点不动（本项目踩过两次）
            canvasGo.AddComponent<UnityEngine.UI.GraphicRaycaster>();

            var maskGo = new GameObject("Mask");
            maskGo.transform.SetParent(canvasGo.transform, false);

            var mask = maskGo.AddComponent<Image>();
            mask.sprite = SpriteFactory.Square;
            mask.color = new Color(0f, 0f, 0f, 0.72f);

            var mrt = mask.rectTransform;
            mrt.anchorMin = Vector2.zero;
            mrt.anchorMax = Vector2.one;
            mrt.offsetMin = Vector2.zero;
            mrt.offsetMax = Vector2.zero;

            var safeRt = UiFlatKit.CreateRect(canvasGo.transform, "SafeArea");
            UiFlatKit.Stretch(safeRt);
            safeRt.gameObject.AddComponent<SafeAreaFitter>();

            var title = MakeText(safeRt, "已暂停", 64, new Vector2(0f, 0.64f), new Vector2(1f, 0.76f));
            title.text = "已暂停";

            MakeMenuButton(safeRt, "继续游戏", new Vector2(0f, 44f), Resume);
            MakeMenuButton(safeRt, "重新开始", new Vector2(0f, -44f), RestartRun);

            pauseTipText = MakeText(safeRt, "提示", 24, new Vector2(0f, 0.28f), new Vector2(1f, 0.34f));
            pauseTipText.text = "P / Esc 也可以继续";

            pauseRoot.transform.SetParent(transform, false);
            pauseRoot.SetActive(false);
        }

        private void RestartRun()
        {
            Resume();

            GameBootstrap.Instance?.Restart();
        }

        private static void MakeMenuButton(Transform parent, string label, Vector2 offset, System.Action onClick)
        {
            var go = new GameObject("Btn_" + label);
            go.transform.SetParent(parent, false);

            var img = go.AddComponent<Image>();
            img.sprite = SpriteFactory.Square;
            img.color = new Color(0.12f, 0.18f, 0.26f, 0.95f);

            var rt = img.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(320f, 62f);
            rt.anchoredPosition = offset;

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.ColorTint;

            btn.onClick.AddListener(() =>
            {
                Sfx.Play(Sfx.UiClick, 0.45f);
                onClick?.Invoke();
            });

            var textGo = new GameObject("Text");
            textGo.transform.SetParent(go.transform, false);

            var t = textGo.AddComponent<Text>();
            t.text = label;
            t.fontSize = 28;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = Color.white;
            t.font = UiFonts.Default;
            t.raycastTarget = false;

            var trt = t.rectTransform;
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;
        }

        private static Text MakeText(Transform parent, string name, int size, Vector2 min, Vector2 max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);

            var t = go.AddComponent<Text>();
            t.fontSize = size;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = Color.white;
            t.font = UiFonts.Default;
            t.raycastTarget = false;

            var rt = t.rectTransform;
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            return t;
        }

        // ── 图标绘制 ──
        private enum IconKind { Bag, Pause }

        private static void MakeIconButton(
            Transform parent, string name, Vector2 pos, IconKind kind, System.Action onClick)
        {
            var btnGo = new GameObject(name);
            btnGo.transform.SetParent(parent, false);

            var img = btnGo.AddComponent<Image>();
            img.sprite = SpriteFactory.Square;
            img.color = new Color(0.07f, 0.10f, 0.15f, 0.78f);

            var rt = img.rectTransform;
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(96f, 96f);
            rt.anchoredPosition = pos;

            var btn = btnGo.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.ColorTint;

            btn.onClick.AddListener(() =>
            {
                Sfx.Play(Sfx.UiClick, 0.4f);
                onClick?.Invoke();
            });

            DrawIcon(btnGo.transform, kind);
        }

        /// <summary>用矩形拼出图标：背包 = 方形包体 + 提手；暂停 = 两根竖条。</summary>
        private static void DrawIcon(Transform parent, IconKind kind)
        {
            var color = new Color(0.93f, 0.96f, 1f, 0.95f);

            if (kind == IconKind.Pause)
            {
                Bar(parent, new Vector2(-9f, 2f), new Vector2(9f, 34f), color);
                Bar(parent, new Vector2(9f, 2f), new Vector2(9f, 34f), color);

                return;
            }

            // 包体
            Bar(parent, new Vector2(0f, -4f), new Vector2(44f, 34f), color);

            // 提手
            Bar(parent, new Vector2(0f, 16f), new Vector2(24f, 7f), color);

            // 中间的扣带（用深色压一条，做出"书包"的感觉）
            Bar(parent, new Vector2(0f, -4f), new Vector2(8f, 30f), new Color(0.07f, 0.10f, 0.15f, 1f));
        }

        private static void Bar(Transform parent, Vector2 pos, Vector2 size, Color color)
        {
            var go = new GameObject("Bar");
            go.transform.SetParent(parent, false);

            var img = go.AddComponent<Image>();
            img.sprite = SpriteFactory.Square;
            img.color = color;
            img.raycastTarget = false;

            var rt = img.rectTransform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
        }
    }
}
