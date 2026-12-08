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
        private Text pauseVfxLabel;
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
            var safeRt = UiFlatKit.CreateOverlayCanvas(parent, "HudButtonsCanvas", 95);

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
            // 暂停中：仅作为栈顶时响应 P 或 Esc 继续，避免盖在上面的二级面板被误关
            if (paused)
            {
                if ((Input.GetKeyDown(KeyCode.P) && UiModalStack.IsTop(this))
                    || UiModalStack.TryConsumeEscape(this))
                {
                    Resume();
                }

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
            RefreshPauseVfxLabel();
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
            pauseRoot.transform.SetParent(transform, false);

            var canvasRt = UiFlatKit.CreateOverlayCanvas(pauseRoot.transform, "Canvas", 320, withSafeArea: false);
            var safeRt = UiFlatKit.CreateChoiceScrim(canvasRt, new Color(0f, 0f, 0f, 0.72f), out _);

            UiFlatKit.CreateAnchoredText(
                safeRt, "已暂停", "已暂停", 64, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0f, 0.64f), new Vector2(1f, 0.76f), Vector2.zero, Vector2.zero);

            MakeMenuButton(safeRt, "继续游戏", new Vector2(0f, 78f), Resume);
            var vfxBtn = MakeMenuButton(safeRt, "特效：完整", Vector2.zero, CyclePauseVfx);
            pauseVfxLabel = vfxBtn.GetComponentInChildren<Text>();
            MakeMenuButton(safeRt, "重新开始", new Vector2(0f, -78f), RestartRun);

            pauseTipText = UiFlatKit.CreateAnchoredText(
                safeRt, "提示", "P / Esc 也可以继续", 24, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0f, 0.22f), new Vector2(1f, 0.28f), Vector2.zero, Vector2.zero);

            RefreshPauseVfxLabel();
            pauseRoot.SetActive(false);
        }

        private void CyclePauseVfx()
        {
            FxKit.CycleQuality();
            RefreshPauseVfxLabel();
        }

        private void RefreshPauseVfxLabel()
        {
            if (pauseVfxLabel != null)
            {
                pauseVfxLabel.text = $"特效：{FxKit.EffectiveQualityLabel()}";
            }
        }

        private void RestartRun()
        {
            Resume();

            GameBootstrap.Instance?.Restart();
        }

        private static Button MakeMenuButton(Transform parent, string label, Vector2 offset, System.Action onClick)
        {
            var btn = UiFlatKit.CreateFlatButton(
                parent, label, 28, new Vector2(320f, 62f), onClick,
                UiFlatKit.BorderSubtle, new Color(0.12f, 0.18f, 0.26f, 0.95f));
            var rt = (RectTransform)btn.transform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = offset;
            return btn;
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
