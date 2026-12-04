using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Campus
{
    /// <summary>
    /// 背包面板（Tab / B 开关）：
    /// 武器（含 5 个配件槽）、元素核心、圣遗物统一收在这里，
    /// 避免主界面被一堆文字铺满。
    /// </summary>
    [DefaultExecutionOrder(1600)]
    public sealed class BackpackPanel : MonoBehaviour
    {
        private GameObject canvasGo;
        private GameObject overlay;
        private Text weaponText;
        private Text coreText;
        private Text relicText;
        private bool open;

        public bool IsOpen => open;

        /// <summary>供 HUD 图标按钮调用。</summary>
        public static BackpackPanel Instance { get; private set; }

        public static BackpackPanel Create(Transform parent)
        {
            var created = BuildInternal(parent);

            Instance = created;

            return created;
        }

        private static BackpackPanel BuildInternal(Transform parent)
        {
            var go = new GameObject("[BackpackPanel]");
            go.transform.SetParent(parent, false);

            var panel = go.AddComponent<BackpackPanel>();
            panel.Build();

            return panel;
        }

        private void OnDisable()
        {
            if (open) Close();
            else UiModalStack.Pop(this);
        }

        private void OnDestroy()
        {
            if (open) Close();
            else UiModalStack.Pop(this);

            if (Instance == this) Instance = null;
        }

        private void Build()
        {
            canvasGo = new GameObject("BackpackCanvas");
            canvasGo.transform.SetParent(transform, false);

            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 90;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            var bgGo = new GameObject("Overlay");
            bgGo.transform.SetParent(canvasGo.transform, false);

            var bg = bgGo.AddComponent<Image>();
            bg.sprite = SpriteFactory.Square;
            bg.color = new Color(0.05f, 0.07f, 0.12f, 0.92f);

            var rt = bg.rectTransform;
            rt.anchorMin = new Vector2(0.08f, 0.10f);
            rt.anchorMax = new Vector2(0.92f, 0.90f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            overlay = bgGo;

            MakeText(overlay.transform, "背包　(I / B 开关　Esc 关闭)", 40, new Vector2(0f, 0.90f), new Vector2(1f, 1f),
                new Color(0.85f, 0.93f, 1f));

            weaponText = MakeText(overlay.transform, "", 26, new Vector2(0.03f, 0.10f), new Vector2(0.52f, 0.88f),
                new Color(1f, 0.93f, 0.80f), TextAnchor.UpperLeft);
            weaponText.resizeTextForBestFit = true;
            weaponText.resizeTextMinSize = 14;
            weaponText.resizeTextMaxSize = 26;
            weaponText.verticalOverflow = VerticalWrapMode.Truncate;

            coreText = MakeText(overlay.transform, "", 26, new Vector2(0.53f, 0.50f), new Vector2(0.97f, 0.88f),
                new Color(0.80f, 0.92f, 1f), TextAnchor.UpperLeft);

            relicText = MakeText(overlay.transform, "", 26, new Vector2(0.53f, 0.10f), new Vector2(0.97f, 0.49f),
                new Color(1f, 0.80f, 0.45f), TextAnchor.UpperLeft);
            relicText.resizeTextForBestFit = true;
            relicText.resizeTextMinSize = 14;
            relicText.resizeTextMaxSize = 26;
            relicText.verticalOverflow = VerticalWrapMode.Truncate;

            overlay.SetActive(false);
        }

        private static Text MakeText(Transform parent, string text, int size, Vector2 min, Vector2 max,
            Color color, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(parent, false);

            var t = go.AddComponent<Text>();
            t.text = text;
            t.fontSize = size;
            t.alignment = anchor;
            t.color = color;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.font = UiFonts.Default;

            var rt = t.rectTransform;
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            return t;
        }

        private void Update()
        {
            // 快捷键：I（背包）/ B（Bag）；Tab 留给主菜单的装备页，避免冲突
            if (Input.GetKeyDown(KeyCode.I) || Input.GetKeyDown(KeyCode.B))
            {
                if (open) Close();
                else if (CanOpen()) Open();
            }

            if (open && UiModalStack.TryConsumeEscape(this)) Close();
        }

        /// <summary>任意其它模态面板开着时不许开背包（统一读 UiModalStack）。</summary>
        private static bool CanOpen()
        {
            return !UiModalStack.IsAnyOpen && !GamePause.IsPaused;
        }

        private void Open()
        {
            open = true;

            overlay.SetActive(true);

            // 背包算模态菜单：入栈并暂停游戏
            UiModalStack.Push(this);

            Refresh();
        }

        private void Close()
        {
            if (!open) return;

            open = false;

            overlay.SetActive(false);

            UiModalStack.Pop(this);
        }

        public void Toggle()
        {
            if (open) Close();
            else if (CanOpen()) Open();
        }

        private void Refresh()
        {
            var ctl = WeaponController.Instance;

            // ── 武器 + 配件 ──
            var sb = new System.Text.StringBuilder();

            sb.AppendLine("<color=#ffd479>武器</color>");

            if (ctl != null && ctl.Weapons != null && ctl.Weapons.Count > 0)
            {
                for (int i = 0; i < ctl.Weapons.Count; i++)
                {
                    var wp = ctl.Weapons[i];

                    if (wp == null || wp.Source == null) continue;

                    sb.AppendLine($"　{wp.Source.displayName}  Lv.{wp.Level}　配件 {wp.PartCount}/{WeaponRuntime.MaxParts}");

                    var parts = wp.Parts;

                    if (parts != null)
                    {
                        for (int p = 0; p < parts.Count; p++)
                        {
                            if (parts[p] == null) continue;

                            sb.AppendLine($"　　· {parts[p].displayName}");
                        }
                    }
                }
            }
            else
            {
                sb.AppendLine("　（空手）");
            }

            weaponText.text = sb.ToString();

            // ── 元素核心 ──
            var talents = TalentState.Current;
            var coreSb = new System.Text.StringBuilder();

            coreSb.AppendLine("<color=#8ad0ff>元素核心</color>");

            if (talents != null)
            {
                coreSb.AppendLine($"　已解锁：{DescribeCores(talents)}");
            }
            else
            {
                coreSb.AppendLine("　（无）");
            }

            coreText.text = coreSb.ToString();

            // ── 圣遗物 ──
            var relicSb = new System.Text.StringBuilder();
            relicSb.AppendLine("<color=#ffb340>圣遗物</color>");

            bool any = false;

            for (int i = 0; i < RelicState.All.Length; i++)
            {
                var r = RelicState.All[i];

                if (!RelicState.Has(r.id)) continue;

                relicSb.AppendLine($"　· {r.name}　{r.desc}");
                any = true;
            }

            if (!any) relicSb.AppendLine("　（无）");

            relicText.text = relicSb.ToString();
        }

        private static string DescribeCores(TalentState talents)
        {
            var list = new List<string>();

            if (talents.HasCore(TalentCore.Fire)) list.Add("火");
            if (talents.HasCore(TalentCore.Frost)) list.Add("冰");
            if (talents.HasCore(TalentCore.Poison)) list.Add("毒");
            if (talents.HasCore(TalentCore.Electric)) list.Add("雷");

            return list.Count > 0 ? string.Join(" / ", list) : "（无）";
        }
    }
}
