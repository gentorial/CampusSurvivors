using System;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;

namespace Campus
{
    /// <summary>
    /// 结束界面（死亡 / 通关 / 无尽阵亡）：
    ///  · 普通死亡：点击任意位置或按 R 返回主菜单
    ///  · 击败 KTX 通关：提供「继续无尽模式」与「返回主菜单」双按钮
    ///  · 无尽阵亡：展示无尽波次、总时长、无尽存活时长、总击杀与无尽 BOSS 击杀数
    /// </summary>
    public sealed class EndOverlay : MonoBehaviour
    {
        private const float InputGuardSeconds = 0.45f;

        private static EndOverlay instance;

        public static bool IsShowing => instance != null && instance.showing;

        private GameObject root;
        private Text line1;
        private Text line2;
        private Text statsLine;
        private Text line3;
        private Image mask;
        private Button maskButton;
        private GameObject buttonRow;
        private Button continueEndlessBtn;
        private Button returnMenuBtn;
        private Action pendingContinueEndless;
        private bool showing;
        private bool isClear;
        private float shownAtUnscaledTime;

        public static void Hide()
        {
            if (instance == null) return;

            instance.pendingContinueEndless = null;

            if (instance.showing)
            {
                instance.showing = false;
                UiModalStack.Pop(instance);
            }

            if (instance.root != null) instance.root.SetActive(false);
        }

        private void OnDisable()
        {
            pendingContinueEndless = null;

            if (showing)
            {
                showing = false;
                UiModalStack.Pop(this);
            }
        }

        private void OnDestroy()
        {
            pendingContinueEndless = null;

            if (showing)
            {
                showing = false;
                UiModalStack.Pop(this);
            }

            if (instance == this) instance = null;
        }

        public static void ShowDeath(string killer, float survivedSeconds, int kills)
        {
            Ensure();

            instance.Present(
                "你已死亡",
                $"致命一击：{killer}",
                null,
                "",
                new Color(0.95f, 0.35f, 0.35f),
                clear: false,
                onContinueEndless: null);
        }

        public static void ShowEndlessDeath(
            string killer, int wave, float totalSeconds, float endlessSeconds, int kills, int bossKills)
        {
            Ensure();

            string totalClock = FormatClock(totalSeconds);
            string endlessClock = FormatClock(endlessSeconds);
            string stats =
                $"无尽第 {Mathf.Max(1, wave)} 波　总时长 {totalClock}　总击杀 {kills}\n" +
                $"无尽存活 {endlessClock}　BOSS 击杀 {Mathf.Max(0, bossKills)}";

            instance.Present(
                "无尽模式结束",
                $"致命一击：{killer}",
                stats,
                "",
                new Color(1f, 0.72f, 0.36f),
                clear: false,
                onContinueEndless: null);
        }

        public static void ShowClear(float seconds, int kills)
        {
            ShowClear(seconds, kills, null);
        }

        public static void ShowClear(float seconds, int kills, Action onContinueEndless)
        {
            Ensure();

            string clock = FormatClock(seconds);

            instance.Present(
                "你已通关",
                $"总用时 {clock}（{seconds:0} 秒）　总击杀 {kills}",
                null,
                "",
                new Color(0.55f, 0.9f, 1f),
                clear: true,
                onContinueEndless: onContinueEndless);
        }

        private static string FormatClock(float seconds)
        {
            float clamped = Mathf.Max(0f, seconds);
            int m = Mathf.FloorToInt(clamped / 60f);
            int s = Mathf.FloorToInt(clamped % 60f);
            return $"{m:00}:{s:00}";
        }

        private static void Ensure()
        {
            if (instance != null) return;

            var go = new GameObject("[EndOverlay]");
            RunLifecycle.AttachRunScoped(go);

            instance = go.AddComponent<EndOverlay>();
            instance.Build();
        }

        private void Build()
        {
            var canvasRt = UiFlatKit.CreateOverlayCanvas(transform, "Canvas", 5000, out var canvas, withSafeArea: false);
            root = canvas.gameObject;

            mask = UiFlatKit.CreateFullImage(canvasRt, "Mask", SpriteFactory.Square, new Color(0.02f, 0.03f, 0.05f, 0.82f), raycastTarget: true);
            maskButton = mask.gameObject.AddComponent<Button>();
            maskButton.targetGraphic = mask;
            maskButton.transition = Selectable.Transition.None;
            maskButton.onClick.AddListener(OnClick);

            var safeRt = UiFlatKit.CreateRect(canvasRt, "SafeArea");
            UiFlatKit.Stretch(safeRt);
            safeRt.gameObject.AddComponent<SafeAreaFitter>();

            line1 = UiFlatKit.CreateAnchoredText(
                safeRt, "Line1", "", 84, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.04f, 0.62f), new Vector2(0.96f, 0.74f), Vector2.zero, Vector2.zero);
            line1.resizeTextForBestFit = true;
            line1.resizeTextMinSize = 40;
            line1.resizeTextMaxSize = 84;

            line2 = UiFlatKit.CreateAnchoredText(
                safeRt, "Line2", "", 44, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.05f, 0.51f), new Vector2(0.95f, 0.60f), Vector2.zero, Vector2.zero, wrap: true);
            line2.resizeTextForBestFit = true;
            line2.resizeTextMinSize = 22;
            line2.resizeTextMaxSize = 44;

            statsLine = UiFlatKit.CreateAnchoredText(
                safeRt, "StatsLine", "", 34, new Color(0.92f, 0.96f, 1f, 0.94f), TextAnchor.MiddleCenter,
                new Vector2(0.06f, 0.36f), new Vector2(0.94f, 0.49f), Vector2.zero, Vector2.zero, wrap: true);
            statsLine.resizeTextForBestFit = true;
            statsLine.resizeTextMinSize = 18;
            statsLine.resizeTextMaxSize = 34;
            statsLine.lineSpacing = 1.25f;
            statsLine.gameObject.SetActive(false);

            var rowRt = UiFlatKit.CreateRect(safeRt, "ClearButtons");
            rowRt.anchorMin = new Vector2(0.5f, 0.39f);
            rowRt.anchorMax = new Vector2(0.5f, 0.39f);
            rowRt.pivot = new Vector2(0.5f, 0.5f);
            rowRt.sizeDelta = new Vector2(720f, 80f);
            rowRt.anchoredPosition = Vector2.zero;
            UiFitBox.Attach(rowRt, 720f, 80f, 24f, 0f);
            buttonRow = rowRt.gameObject;

            continueEndlessBtn = UiFlatKit.CreateFlatButton(
                rowRt, "继续无尽模式", 32, new Vector2(336f, 74f), OnContinueEndlessClicked,
                UiFlatKit.AccentGold, new Color(0.18f, 0.13f, 0.05f, 0.92f));
            var contRt = (RectTransform)continueEndlessBtn.transform;
            contRt.anchorMin = new Vector2(0.5f, 0.5f);
            contRt.anchorMax = new Vector2(0.5f, 0.5f);
            contRt.pivot = new Vector2(0.5f, 0.5f);
            contRt.anchoredPosition = new Vector2(-180f, 0f);

            returnMenuBtn = UiFlatKit.CreateFlatButton(
                rowRt, "返回主菜单", 32, new Vector2(304f, 74f), OnReturnMenuClicked,
                UiFlatKit.BorderSubtle, new Color(0.06f, 0.09f, 0.14f, 0.90f));
            var retRt = (RectTransform)returnMenuBtn.transform;
            retRt.anchorMin = new Vector2(0.5f, 0.5f);
            retRt.anchorMax = new Vector2(0.5f, 0.5f);
            retRt.pivot = new Vector2(0.5f, 0.5f);
            retRt.anchoredPosition = new Vector2(180f, 0f);

            buttonRow.SetActive(false);

            line3 = UiFlatKit.CreateAnchoredText(
                safeRt, "Line3", "", 30, new Color(0.85f, 0.92f, 1f, 0.72f), TextAnchor.MiddleCenter,
                new Vector2(0.05f, 0.24f), new Vector2(0.95f, 0.32f), Vector2.zero, Vector2.zero, wrap: true);
            line3.resizeTextForBestFit = true;
            line3.resizeTextMinSize = 16;
            line3.resizeTextMaxSize = 30;

            root.SetActive(false);
        }

        private void Present(string a, string b, string stats, string c, Color accent, bool clear, Action onContinueEndless)
        {
            showing = true;
            isClear = clear;
            pendingContinueEndless = clear ? onContinueEndless : null;
            shownAtUnscaledTime = Time.unscaledTime;

            Sfx.Play(isClear ? Sfx.Victory : Sfx.Defeat);

            line1.text = a;
            line1.color = accent;

            line2.text = b;

            bool hasStats = !string.IsNullOrEmpty(stats);
            if (statsLine != null)
            {
                statsLine.text = hasStats ? stats : "";
                statsLine.gameObject.SetActive(hasStats);
            }

            bool hasClearButtons = clear && pendingContinueEndless != null;
            if (buttonRow != null) buttonRow.SetActive(hasClearButtons);
            if (maskButton != null) maskButton.interactable = !hasClearButtons;

            if (hasClearButtons && string.IsNullOrEmpty(c))
            {
                line3.text = "";
            }
            else
            {
                line3.text = string.IsNullOrEmpty(c)
                    ? (MobilePlatform.IsTouchMode ? "点击任意位置返回主菜单" : "点击任意位置 或 按 R 返回主菜单")
                    : c;
            }

            root.SetActive(true);

            UiModalStack.Push(this);

            PlayEndFx(clear);
        }

        /// <summary>死亡：整屏泛红 + 收缩；通关：金色礼花从底部喷出。</summary>
        private void PlayEndFx(bool clear)
        {
            if (mask != null)
            {
                mask.color = clear
                    ? new Color(0.06f, 0.10f, 0.16f, 0.86f)
                    : new Color(0.42f, 0.05f, 0.05f, 0.90f);
            }

            if (clear)
            {
                for (int i = 0; i < 26; i++)
                {
                    var at = new Vector2(Random.Range(-0.4f, 0.4f) * Screen.width, -Screen.height * 0.1f);

                    FxKit.Sparks(
                        Camera.main != null
                            ? (Vector2)Camera.main.ScreenToWorldPoint(new Vector3(at.x + Screen.width * 0.5f, 0f, 10f))
                            : Vector2.zero,
                        6, 6f,
                        new Color(1f, 0.85f, 0.35f), new Color(1f, 0.55f, 0.2f),
                        0.18f, 0.9f, new Vector2(0f, 1f), 35f);
                }
            }
            else
            {
                var p0 = Camera.main != null
                    ? (Vector2)Camera.main.ScreenToWorldPoint(new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 10f))
                    : Vector2.zero;

                FxKit.Explosion(p0, 2.4f, new Color(0.9f, 0.2f, 0.2f), new Color(0.4f, 0.05f, 0.05f));
            }
        }

        private bool CanAcceptInput()
        {
            return showing && Time.unscaledTime - shownAtUnscaledTime >= InputGuardSeconds;
        }

        private void OnClick()
        {
            if (isClear && pendingContinueEndless != null) return;
            OnReturnMenuClicked();
        }

        private void OnContinueEndlessClicked()
        {
            if (!CanAcceptInput()) return;

            var callback = pendingContinueEndless;
            pendingContinueEndless = null;

            showing = false;
            root.SetActive(false);
            UiModalStack.Pop(this);

            callback?.Invoke();
        }

        private void OnReturnMenuClicked()
        {
            if (!CanAcceptInput()) return;

            pendingContinueEndless = null;
            showing = false;
            root.SetActive(false);
            UiModalStack.Pop(this);

            // 回到初始界面 = 重开一局（菜单会重新弹出来）
            GameBootstrap.Instance?.Restart();
        }
    }
}
