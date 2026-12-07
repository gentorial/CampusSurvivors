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
        private static readonly Color NormalBarColor = new Color(1f, 0.78f, 0.32f, 0.85f);
        private static readonly Color EndlessBarColor = new Color(0.84f, 0.56f, 1f, 0.90f);
        private static readonly Color EndlessBossBarColor = new Color(1f, 0.36f, 0.36f, 0.95f);

        private RunDirector director;
        private Text label;
        private Image bar;
        private Image barFillImage;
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
            var safeRt = UiFlatKit.CreateOverlayCanvas(transform, "Canvas", 60, withSafeArea: true, raycastable: false);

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
            fill.color = NormalBarColor;
            fill.raycastTarget = false;
            barFillImage = fill;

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

                case RunDirector.PhaseEndless:
                {
                    int wave = Mathf.Max(1, director.EndlessWave);
                    bool nextIsBoss = (wave + 1) % RunDirector.EndlessBossEveryWaves == 0;
                    if (nextIsBoss)
                    {
                        string curMap = MapManager.Instance != null ? MapManager.Instance.CurrentMapId : null;
                        float previewHp = RunDirector.ComputeEndlessBossTargetHealth(
                            MapCatalog.BossIdOf(curMap), 1f, director.EndlessElapsed + remain);
                        label.text =
                            $"无尽第 {wave} 波 · 强化 BOSS {clock}  |  BOSS {RunDirector.FormatCompactHp(previewHp)}  攻×{RunDirector.EndlessDamageScale:0.##}";
                    }
                    else
                    {
                        label.text =
                            $"无尽第 {wave} 波 · 精英潮 {clock}  |  怪HP×{RunDirector.EndlessHealthScale:0.##}  攻×{RunDirector.EndlessDamageScale:0.##}";
                    }
                    break;
                }

                case RunDirector.PhaseEndlessBoss:
                {
                    int wave = Mathf.Max(1, director.EndlessWave);
                    label.text =
                        $"无尽第 {wave} 波 · 强化 BOSS 激战中  |  攻×{RunDirector.EndlessDamageScale:0.##}";
                    break;
                }

                default:
                    label.text = "通关";
                    break;
            }

            // 进度条：常规阶段 120s，无尽波次 EndlessWaveDuration，无尽 BOSS 战满条警示
            if (barFill != null)
            {
                float ratio;
                if (director.Phase == RunDirector.PhaseEndless)
                {
                    ratio = Mathf.Clamp01(remain / Mathf.Max(0.01f, RunDirector.EndlessWaveDuration));
                }
                else if (director.Phase == RunDirector.PhaseEndlessBoss)
                {
                    ratio = 1f;
                }
                else
                {
                    float total = 120f;
                    ratio = total > 0.01f ? Mathf.Clamp01(remain / total) : 0f;
                }

                barFill.anchorMax = new Vector2(ratio, 0f);
            }

            if (barFillImage != null)
            {
                barFillImage.color = director.Phase == RunDirector.PhaseEndlessBoss
                    ? EndlessBossBarColor
                    : director.Phase == RunDirector.PhaseEndless
                        ? EndlessBarColor
                        : NormalBarColor;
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
