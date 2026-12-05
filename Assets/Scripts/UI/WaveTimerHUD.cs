using UnityEngine;
using UnityEngine.UI;

namespace Campus
{
    /// <summary>
    /// 屏幕上方中间的节奏提示：距离大波 / BOSS 还有多久。
    /// 数据直接读 RunDirector，不额外维护计时。
    /// </summary>
    [DefaultExecutionOrder(1700)]
    public sealed class WaveTimerHUD : MonoBehaviour
    {
        private RunDirector director;
        private Text label;
        private Image bar;
        private RectTransform barFill;

        public static WaveTimerHUD Create(Transform parent)
        {
            var go = new GameObject("[WaveTimerHUD]");
            go.transform.SetParent(parent, false);

            var hud = go.AddComponent<WaveTimerHUD>();
            hud.Build();

            return hud;
        }

        private void Build()
        {
            var canvasGo = new GameObject("Canvas");
            canvasGo.transform.SetParent(transform, false);

            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 60;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var safeRt = UiFlatKit.CreateRect(canvasGo.transform, "SafeArea");
            UiFlatKit.Stretch(safeRt);
            safeRt.gameObject.AddComponent<SafeAreaFitter>();

            // 底框
            var boxGo = new GameObject("Box");
            boxGo.transform.SetParent(safeRt, false);

            bar = boxGo.AddComponent<Image>();
            bar.color = new Color(0.06f, 0.08f, 0.11f, 0.62f);
            bar.raycastTarget = false;

            var boxRt = bar.rectTransform;
            boxRt.anchorMin = new Vector2(0.5f, 1f);
            boxRt.anchorMax = new Vector2(0.5f, 1f);
            boxRt.pivot = new Vector2(0.5f, 1f);
            boxRt.anchoredPosition = new Vector2(0f, -18f);
            boxRt.sizeDelta = new Vector2(760f, 54f);

            // 进度条
            var fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(boxGo.transform, false);

            var fill = fillGo.AddComponent<Image>();
            fill.color = new Color(1f, 0.78f, 0.32f, 0.85f);
            fill.raycastTarget = false;

            barFill = fill.rectTransform;
            barFill.anchorMin = new Vector2(0f, 0f);
            barFill.anchorMax = new Vector2(1f, 0f);
            barFill.pivot = new Vector2(0f, 0f);
            barFill.anchoredPosition = new Vector2(0f, 0f);
            barFill.sizeDelta = new Vector2(0f, 5f);

            // 文本
            var textGo = new GameObject("Text");
            textGo.transform.SetParent(boxGo.transform, false);

            label = textGo.AddComponent<Text>();
            label.fontSize = 30;
            label.alignment = TextAnchor.MiddleCenter;

            // 横幅里会出现长句（"击杀后解锁 XXX / YYY"），
            // 固定字号会被父节点裁掉 —— 用它内置的 Best Fit 自动缩。
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 16;
            label.resizeTextMaxSize = 30;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.color = new Color(0.96f, 0.97f, 1f);
            label.font = UiFonts.Default;
            label.raycastTarget = false;

            var textRt = label.rectTransform;
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = new Vector2(8f, 6f);
            textRt.offsetMax = new Vector2(-8f, -8f);
        }

        private void Update()
        {
            if (label == null) return;

            if (director == null) director = RunDirector.Instance;

            if (director == null)
            {
                label.text = "";
                return;
            }

            float remain = director.TimeToNextNode;

            string clock = $"{Mathf.FloorToInt(remain / 60f):00}:{Mathf.FloorToInt(remain % 60f):00}";

            switch (director.Phase)
            {
                case 0:
                    label.text = $"大波次 {clock}";
                    break;

                case 1:
                    label.text = $"BOSS {clock}";
                    break;

                case 2:
                {
                    // 前两张图（tier 1/2）打赢只是解锁更高难度，不是通关
                    var map = MapManager.Instance != null ? MapManager.Instance.CurrentMapId : null;

                    int tier = RunProgress.TierOf(map);

                    if (tier >= 4)
                    {
                        label.text = "终极 BOSS 已降临 · 击杀即通关";
                    }
                    else
                    {
                        label.text = tier == 1
                            ? "击杀后解锁：水上报告厅 / 郭沫若广场"
                            : tier == 2
                                ? "击杀后解锁：食堂 / 操场"
                                : "击杀后解锁：KTX 实验大厅（难度 Ⅳ）";

                        // 由 Best Fit 自动缩放，无需手动改字号
                    }

                    break;
                }

                default:
                    label.text = "通关";
                    break;
            }

            // 进度条：两阶段时长均为 120s（0→120s 大波，120→240s BOSS）
            if (barFill != null)
            {
                float total = 120f;
                float ratio = total > 0.01f ? Mathf.Clamp01(remain / total) : 0f;

                barFill.anchorMax = new Vector2(ratio, 0f);
            }

            if (bar != null)
            {
                var c = bar.color;
                c.a = Mathf.Lerp(c.a, director.Phase >= 2 ? 0.75f : 0.62f, Time.deltaTime * 4f);
                bar.color = c;
            }
        }
    }
}
