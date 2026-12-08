using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Campus
{
    /// <summary>
    /// 极简像素直角 UI 基础工具 + 全局共享 Hover 浮层。
    ///
    /// 设计约束（对齐 Docs/Design/ui_prototype.html 定稿）：
    ///  · 纯直角（SpriteFactory.Square）、零无意义底色块、靠朴素留白分区；
    ///  · 仅在图标槽、按钮、浮层外框保留克制的 1px 直角细线；
    ///  · 零 Prefab / 零 TMP，全代码 uGUI，1920×1080 参考分辨率。
    /// </summary>
    public static class UiFlatKit
    {
        public static readonly Color ScrimBg = new Color(0.027f, 0.039f, 0.071f, 0.91f);
        public static readonly Color DialogBg = new Color(0.035f, 0.051f, 0.094f, 0.96f);
        public static readonly Color TooltipBg = new Color(0.031f, 0.047f, 0.086f, 0.97f);
        public static readonly Color HoverFill = new Color(1f, 1f, 1f, 0.07f);
        public static readonly Color SelectFill = new Color(1f, 1f, 1f, 0.09f);
        public static readonly Color ClearFill = new Color(0f, 0f, 0f, 0f);

        public static readonly Color TextMain = new Color(0.94f, 0.965f, 1f, 1f);
        public static readonly Color TextBody = new Color(0.82f, 0.89f, 0.98f, 1f);
        public static readonly Color TextSub = new Color(0.73f, 0.83f, 0.95f, 0.68f);
        public static readonly Color TextDim = new Color(0.75f, 0.84f, 0.96f, 0.52f);

        public static readonly Color Divider = new Color(1f, 1f, 1f, 0.11f);
        public static readonly Color BorderSubtle = new Color(1f, 1f, 1f, 0.22f);
        public static readonly Color BorderEmpty = new Color(1f, 1f, 1f, 0.09f);
        public static readonly Color BorderStrong = new Color(1f, 1f, 1f, 0.85f);

        public static readonly Color AccentBlue = new Color(0.56f, 0.816f, 1f, 1f);
        public static readonly Color AccentGold = new Color(1f, 0.831f, 0.475f, 1f);
        public static readonly Color BonusGreen = new Color(0.494f, 0.949f, 0.651f, 1f);
        public static readonly Color BossRed = new Color(1f, 0.47f, 0.38f, 1f);

        public struct BorderedBox
        {
            public RectTransform Root;
            public Image Fill;
            public Image[] Edges;

            public void SetBorderColor(Color color)
            {
                if (Edges == null) return;
                for (int i = 0; i < Edges.Length; i++)
                {
                    if (Edges[i] != null) Edges[i].color = color;
                }
            }
        }

        public sealed class TabLink
        {
            public Button Button;
            public Text Label;
            public Image Underline;

            public void SetActive(bool active)
            {
                if (Label != null)
                {
                    Label.color = active ? Color.white : new Color(0.78f, 0.86f, 0.96f, 0.56f);
                }

                if (Underline != null)
                {
                    Underline.color = active ? AccentBlue : ClearFill;
                }
            }
        }

        public struct FlipCardParts
        {
            public GameObject Root;
            public RectTransform Rect;
            public Image Bg;
            public CanvasGroup Group;
            public Image Back;
            public Image Face;
            public RectTransform ContentRoot;
            public CanvasGroup ContentGroup;
        }

        public struct ChoiceInputGuard
        {
            public int OpenedAtFrame;
            public float OpenedAtUnscaledTime;

            public void MarkOpened()
            {
                OpenedAtFrame = Time.frameCount;
                OpenedAtUnscaledTime = Time.unscaledTime;
            }

            public bool IsSameFrame => Time.frameCount == OpenedAtFrame;

            public bool CanClick(float minDelaySeconds)
            {
                return Time.frameCount != OpenedAtFrame
                    && Time.unscaledTime - OpenedAtUnscaledTime >= minDelaySeconds;
            }

            public static int PollNumberKey(int maxChoices)
            {
                int count = Mathf.Clamp(maxChoices, 0, 9);
                for (int i = 0; i < count; i++)
                {
                    if (Input.GetKeyDown(KeyCode.Alpha1 + i)) return i;
                }
                return -1;
            }
        }

        public static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        public static void SetTopRect(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        public static void SetAnchoredRect(
            RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
        }

        public static RectTransform CreateRect(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.AddComponent<RectTransform>();
        }

        /// <summary>
        /// 统一创建 1920×1080 ScreenSpaceOverlay 画布（含 CanvasScaler 与可选 GraphicRaycaster / SafeAreaFitter）。
        /// 返回可直接挂内容的根节点（开启 withSafeArea 时为 SafeArea，否则为 Canvas 根）。
        /// </summary>
        public static RectTransform CreateOverlayCanvas(
            Transform parent, string name, int sortingOrder, bool withSafeArea = true, bool raycastable = true)
        {
            return CreateOverlayCanvas(parent, name, sortingOrder, out _, withSafeArea, raycastable);
        }

        public static RectTransform CreateOverlayCanvas(
            Transform parent, string name, int sortingOrder, out Canvas canvas,
            bool withSafeArea = true, bool raycastable = true)
        {
            var canvasGo = new GameObject(name);
            canvasGo.transform.SetParent(parent, false);

            canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            if (raycastable) canvasGo.AddComponent<GraphicRaycaster>();

            if (!withSafeArea) return canvasGo.GetComponent<RectTransform>();

            var safeRt = CreateRect(canvasGo.transform, "SafeArea");
            Stretch(safeRt);
            safeRt.gameObject.AddComponent<SafeAreaFitter>();
            return safeRt;
        }

        /// <summary>创建全屏暗幕 Overlay 及其内部 SafeAreaFitter，供选择弹窗/背包共用。</summary>
        public static RectTransform CreateChoiceScrim(
            Transform canvasParent, Color scrimColor, out GameObject overlayGo)
        {
            var bg = CreateFullImage(canvasParent, "Overlay", SpriteFactory.Square, scrimColor, raycastTarget: true);
            overlayGo = bg.gameObject;

            var safeRt = CreateRect(overlayGo.transform, "SafeArea");
            Stretch(safeRt);
            safeRt.gameObject.AddComponent<SafeAreaFitter>();
            return safeRt;
        }

        /// <summary>创建铺满父节点的纯色/贴图 Image。</summary>
        public static Image CreateFullImage(
            Transform parent, string name, Sprite sprite, Color? color = null, bool raycastTarget = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);

            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color ?? Color.white;
            img.raycastTarget = raycastTarget;
            img.preserveAspect = false;
            Stretch(img.rectTransform);
            return img;
        }

        /// <summary>构建带正反面翻牌层、深色内容蒙版与悬停高亮框的选择卡片骨架。</summary>
        public static FlipCardParts CreateFlipCard(
            Transform parent, string name, float width, float height, float offsetX,
            Action onClick, Color? hoverAccent = null, Color? baseFill = null)
        {
            var cardGo = new GameObject(name);
            cardGo.transform.SetParent(parent, false);

            var cardBg = cardGo.AddComponent<Image>();
            cardBg.sprite = SpriteFactory.Square;
            cardBg.color = baseFill ?? new Color(1f, 1f, 1f, 0.05f);
            cardBg.raycastTarget = true;

            var btn = cardGo.AddComponent<Button>();
            btn.targetGraphic = cardBg;
            btn.transition = Selectable.Transition.None;
            if (onClick != null) btn.onClick.AddListener(() => onClick());

            UiCardHoverHighlight.Attach(cardGo, hoverAccent ?? AccentBlue, 3f);

            var cardRt = cardBg.rectTransform;
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.pivot = new Vector2(0.5f, 0.5f);
            cardRt.sizeDelta = new Vector2(width, height);
            cardRt.anchoredPosition = new Vector2(offsetX, 0f);

            var group = cardGo.AddComponent<CanvasGroup>();

            var back = CreateFullImage(cardGo.transform, "Back", UICardStyle.BackSprite());
            var face = CreateFullImage(cardGo.transform, "Face", null);
            face.gameObject.SetActive(false);

            var contentRt = CreateRect(cardGo.transform, "Content");
            Stretch(contentRt);
            var contentGroup = contentRt.gameObject.AddComponent<CanvasGroup>();

            // 蒙版挂到文字层下面：卡背阶段整层 alpha=0，卡背上不会压着深色板
            var maskGo = new GameObject("Mask");
            maskGo.transform.SetParent(contentRt, false);

            var mask = maskGo.AddComponent<Image>();
            mask.sprite = SpriteFactory.Square;
            mask.color = new Color(0.02f, 0.04f, 0.09f, 0.84f);
            mask.raycastTarget = false;
            SetAnchoredRect(mask.rectTransform, new Vector2(0.05f, 0.03f), new Vector2(0.95f, 0.95f), Vector2.zero, Vector2.zero);

            return new FlipCardParts
            {
                Root = cardGo,
                Rect = cardRt,
                Bg = cardBg,
                Group = group,
                Back = back,
                Face = face,
                ContentRoot = contentRt,
                ContentGroup = contentGroup,
            };
        }

        /// <summary>统一触发卡片翻面入场动画。</summary>
        public static void PlayCardFlip(
            RectTransform cardRect, Image back, Image face, CanvasGroup content, CanvasGroup group, float delay)
        {
            if (cardRect == null) return;

            var flip = cardRect.GetComponent<CardFlipFx>();
            if (flip == null) flip = cardRect.gameObject.AddComponent<CardFlipFx>();

            flip.Setup(back, face, content, group);
            flip.Play(delay);
        }

        /// <summary>创建按锚点与边距定位的文本。</summary>
        public static Text CreateAnchoredText(
            Transform parent, string name, string content, int fontSize, Color color, TextAnchor alignment,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax,
            bool wrap = false, bool truncateVertical = false)
        {
            var text = CreateText(parent, name, content, fontSize, color, alignment, wrap);
            if (truncateVertical) text.verticalOverflow = VerticalWrapMode.Truncate;
            SetAnchoredRect(text.rectTransform, anchorMin, anchorMax, offsetMin, offsetMax);
            return text;
        }

        /// <summary>测量自动换行文本在给定宽度下的逻辑像素高度。</summary>
        public static float MeasureTextHeight(Text text, float width, float pad = 4f, float minHeight = 0f)
        {
            if (text == null || string.IsNullOrEmpty(text.text)) return minHeight;

            var settings = text.GetGenerationSettings(new Vector2(width, 0f));
            var gen = new TextGenerator();
            float h = gen.GetPreferredHeight(text.text, settings);
            float scale = text.canvas != null && text.canvas.scaleFactor > 0f ? text.canvas.scaleFactor : 1f;
            return Mathf.Max(minHeight, Mathf.Ceil(h / scale) + pad);
        }

        /// <summary>
        /// 在 container 内按双列渲染属性键值表，返回网格总高度，并将创建的单元格记入 spawnedCells 供复用清理。
        /// </summary>
        public static float RenderStatGrid(
            RectTransform container, UiTooltipStat[] stats, float width, float colGap,
            List<GameObject> spawnedCells, bool allowHighlight = true, float rowH = 26f, float rowGap = 6f)
        {
            if (container == null || stats == null || stats.Length == 0) return 0f;

            int count = stats.Length;
            int rows = (count + 1) / 2;
            float colW = (width - colGap) * 0.5f;
            float gridH = rows * rowH + Mathf.Max(0, rows - 1) * rowGap;

            for (int i = 0; i < count; i++)
            {
                int col = i % 2;
                int row = i / 2;
                var cell = CreateRect(container, "Stat_" + i);
                SetTopRect(cell, col * (colW + colGap), -row * (rowH + rowGap), colW, rowH);
                spawnedCells?.Add(cell.gameObject);

                var st = stats[i];
                var kTxt = CreateText(cell, "K", st.Label, 16, TextSub, TextAnchor.MiddleLeft);
                Stretch(kTxt.rectTransform);

                var valColor = allowHighlight && st.Highlight ? BonusGreen : Color.white;
                var vTxt = CreateText(cell, "V", st.Value, 18, valColor, TextAnchor.MiddleRight);
                Stretch(vTxt.rectTransform);
            }

            return gridH;
        }

        /// <summary>边框逻辑最小像素（1920×1080 参考分辨率下），防止小屏/手机缩放后亚像素丢边。</summary>
        public const float MinLogicalBorderPx = 2f;

        /// <summary>边框真实物理最小像素，配合 UiBorderWidthGuard 在低分/缩放容器下动态保底。</summary>
        public const float MinPhysicalBorderPx = 1.6f;

        /// <summary>创建真正空心的直角细框容器：底色挂在 Root，四条细边沿四周绘制（左右边上下内缩防四角叠色），并保证低分/手机端不丢边。</summary>
        public static BorderedBox CreateBorderedBox(
            Transform parent, string name, Color fillColor, Color borderColor,
            float borderPx = MinLogicalBorderPx, bool raycastTarget = false)
        {
            float baseBorder = borderPx > 0f ? Mathf.Max(borderPx, MinLogicalBorderPx) : 0f;

            var rootGo = new GameObject(name);
            rootGo.transform.SetParent(parent, false);

            var fillImg = rootGo.AddComponent<Image>();
            fillImg.sprite = SpriteFactory.Square;
            fillImg.color = fillColor;
            fillImg.raycastTarget = raycastTarget;

            var edges = new Image[4];

            // 上边
            edges[0] = CreateDivider(rootGo.transform, "EdgeTop", borderColor);
            var topRt = edges[0].rectTransform;
            topRt.anchorMin = new Vector2(0f, 1f);
            topRt.anchorMax = new Vector2(1f, 1f);
            topRt.pivot = new Vector2(0.5f, 1f);

            // 下边
            edges[1] = CreateDivider(rootGo.transform, "EdgeBottom", borderColor);
            var botRt = edges[1].rectTransform;
            botRt.anchorMin = new Vector2(0f, 0f);
            botRt.anchorMax = new Vector2(1f, 0f);
            botRt.pivot = new Vector2(0.5f, 0f);

            // 左边
            edges[2] = CreateDivider(rootGo.transform, "EdgeLeft", borderColor);
            var leftRt = edges[2].rectTransform;
            leftRt.anchorMin = new Vector2(0f, 0f);
            leftRt.anchorMax = new Vector2(0f, 1f);
            leftRt.pivot = new Vector2(0f, 0.5f);

            // 右边
            edges[3] = CreateDivider(rootGo.transform, "EdgeRight", borderColor);
            var rightRt = edges[3].rectTransform;
            rightRt.anchorMin = new Vector2(1f, 0f);
            rightRt.anchorMax = new Vector2(1f, 1f);
            rightRt.pivot = new Vector2(1f, 0.5f);

            ApplyEdgeThickness(edges, baseBorder);

            if (baseBorder > 0f)
            {
                var guard = rootGo.AddComponent<UiBorderWidthGuard>();
                guard.Init(edges, baseBorder);
            }

            return new BorderedBox
            {
                Root = fillImg.rectTransform,
                Fill = fillImg,
                Edges = edges,
            };
        }

        internal static void ApplyEdgeThickness(Image[] edges, float px)
        {
            if (edges == null || edges.Length < 4) return;

            if (edges[0] != null)
            {
                var rt = edges[0].rectTransform;
                rt.offsetMin = new Vector2(0f, -px);
                rt.offsetMax = Vector2.zero;
            }

            if (edges[1] != null)
            {
                var rt = edges[1].rectTransform;
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = new Vector2(0f, px);
            }

            // 左右边上下内缩 px，避免半透明边框在四角双重叠加发亮
            if (edges[2] != null)
            {
                var rt = edges[2].rectTransform;
                rt.offsetMin = new Vector2(0f, px);
                rt.offsetMax = new Vector2(px, -px);
            }

            if (edges[3] != null)
            {
                var rt = edges[3].rectTransform;
                rt.offsetMin = new Vector2(-px, px);
                rt.offsetMax = new Vector2(0f, -px);
            }
        }

        /// <summary>画一条 1px 纯色直角分割线。</summary>
        public static Image CreateDivider(Transform parent, string name, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);

            var img = go.AddComponent<Image>();
            img.sprite = SpriteFactory.Square;
            img.color = color;
            img.raycastTarget = false;

            return img;
        }

        public static Text CreateText(
            Transform parent, string name, string content, int fontSize, Color color,
            TextAnchor alignment = TextAnchor.MiddleLeft, bool wrap = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);

            var t = go.AddComponent<Text>();
            t.text = content;
            t.font = UiFonts.Default;
            t.fontSize = fontSize;
            t.color = color;
            t.alignment = alignment;
            t.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;

            return t;
        }

        /// <summary>朴素直角按钮（透明底 + 1px 直角细框 + 悬停微亮）。</summary>
        public static Button CreateFlatButton(
            Transform parent, string label, int fontSize, Vector2 size, Action onClick,
            Color? borderColor = null, Color? fillColor = null)
        {
            var bColor = borderColor ?? BorderSubtle;
            var fColor = fillColor ?? new Color(0.055f, 0.08f, 0.125f, 0.72f);

            var box = CreateBorderedBox(parent, "Btn_" + label, fColor, bColor, 1f, raycastTarget: true);
            box.Root.sizeDelta = size;

            var btn = box.Root.gameObject.AddComponent<Button>();
            btn.targetGraphic = box.Fill;

            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.55f, 1.65f, 1.85f, 1f);
            colors.pressedColor = new Color(0.85f, 0.90f, 1f, 1f);
            colors.fadeDuration = 0.06f;
            btn.colors = colors;

            var text = CreateText(box.Root, "Text", label, fontSize, TextMain, TextAnchor.MiddleCenter);
            Stretch(text.rectTransform);

            btn.onClick.AddListener(() =>
            {
                Sfx.Play(Sfx.UiClick, 0.45f);
                onClick?.Invoke();
            });

            return btn;
        }

        /// <summary>纯文字分页/筛选链接（无底色块，仅底部 2px 细线指示选中）。</summary>
        public static TabLink CreateTabLink(
            Transform parent, string label, int fontSize, float width, float height, Action onClick)
        {
            var go = new GameObject("Tab_" + label);
            go.transform.SetParent(parent, false);

            var hit = go.AddComponent<Image>();
            hit.sprite = SpriteFactory.Square;
            hit.color = ClearFill;
            hit.raycastTarget = true;

            var rt = hit.rectTransform;
            rt.sizeDelta = new Vector2(width, height);

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = hit;
            btn.transition = Selectable.Transition.None;

            var txt = CreateText(go.transform, "Label", label, fontSize, TextDim, TextAnchor.MiddleCenter);
            Stretch(txt.rectTransform);

            var line = CreateDivider(go.transform, "Underline", ClearFill);
            var lrt = line.rectTransform;
            lrt.anchorMin = new Vector2(0f, 0f);
            lrt.anchorMax = new Vector2(1f, 0f);
            lrt.pivot = new Vector2(0.5f, 0f);
            lrt.sizeDelta = new Vector2(0f, 2f);
            lrt.anchoredPosition = Vector2.zero;

            btn.onClick.AddListener(() =>
            {
                Sfx.Play(Sfx.UiClick, 0.40f);
                onClick?.Invoke();
            });

            return new TabLink
            {
                Button = btn,
                Label = txt,
                Underline = line,
            };
        }

        /// <summary>带 RectMask2D 裁切的纵向 ScrollRect。</summary>
        public static ScrollRect CreateVerticalScroll(Transform parent, string name, out RectTransform content)
        {
            var scrollGo = new GameObject(name);
            scrollGo.transform.SetParent(parent, false);

            // 透明底接收滚轮事件
            var scrollBg = scrollGo.AddComponent<Image>();
            scrollBg.sprite = SpriteFactory.Square;
            scrollBg.color = ClearFill;
            scrollBg.raycastTarget = true;

            var scroll = scrollGo.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 48f;

            var viewportRt = CreateRect(scrollGo.transform, "Viewport");
            Stretch(viewportRt);
            var mask = viewportRt.gameObject.AddComponent<RectMask2D>();
            // 左右外扩 2px 容差，避免贴边卡片的左右细框因浮点舍入被裁掉
            mask.padding = new Vector4(-2f, 0f, -2f, 0f);

            content = CreateRect(viewportRt, "Content");
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.offsetMin = Vector2.zero;
            content.offsetMax = Vector2.zero;

            scroll.viewport = viewportRt;
            scroll.content = content;

            return scroll;
        }

        // ── 稀有度 / 核心 / 贴图 统一定位 ──

        public static Color RarityEdgeColor(CardTier tier)
        {
            switch (tier)
            {
                case CardTier.Rare: return new Color(0.45f, 0.95f, 0.60f, 1f);
                case CardTier.Epic: return new Color(0.74f, 0.52f, 1f, 1f);
                case CardTier.Legendary: return new Color(1f, 0.80f, 0.35f, 1f);
                case CardTier.Core: return new Color(0.70f, 0.86f, 1f, 1f);
                default: return new Color(0.55f, 0.58f, 0.66f, 1f);
            }
        }

        public static Color RarityBorderColor(CardTier tier)
        {
            switch (tier)
            {
                case CardTier.Rare: return new Color(0.45f, 0.95f, 0.60f, 0.78f);
                case CardTier.Epic: return new Color(0.74f, 0.52f, 1f, 0.82f);
                case CardTier.Legendary: return new Color(1f, 0.80f, 0.35f, 0.88f);
                case CardTier.Core: return new Color(0.56f, 0.82f, 1f, 0.75f);
                default: return new Color(0.58f, 0.62f, 0.72f, 0.58f);
            }
        }

        public static Color RarityBorderColor(ShopRarity rarity)
        {
            return RarityBorderColor(UICardStyle.FromShop(rarity));
        }

        public static Color RarityIconColor(ShopRarity rarity)
        {
            switch (rarity)
            {
                case ShopRarity.Rare: return new Color(0.55f, 0.82f, 1f, 1f);
                case ShopRarity.Epic: return new Color(0.76f, 0.55f, 1f, 1f);
                case ShopRarity.Legendary: return new Color(1f, 0.72f, 0.25f, 1f);
                default: return new Color(0.80f, 0.80f, 0.80f, 1f);
            }
        }

        public static string RarityHex(ShopRarity rarity)
        {
            switch (rarity)
            {
                case ShopRarity.Legendary: return "#ffb340";
                case ShopRarity.Epic: return "#c08aff";
                case ShopRarity.Rare: return "#8ad0ff";
                default: return "#cccccc";
            }
        }

        public static Color CoreAccentColor(TalentCore core)
        {
            switch (core)
            {
                case TalentCore.Frost: return new Color(0.56f, 0.82f, 1f, 1f);
                case TalentCore.Fire: return new Color(1f, 0.58f, 0.34f, 1f);
                case TalentCore.Poison: return new Color(0.55f, 0.91f, 0.41f, 1f);
                case TalentCore.Electric: return new Color(1f, 0.91f, 0.40f, 1f);
                default: return AccentBlue;
            }
        }

        public static string CoreShortLabel(TalentCore core)
        {
            switch (core)
            {
                case TalentCore.Frost: return "冰";
                case TalentCore.Fire: return "火";
                case TalentCore.Poison: return "毒";
                case TalentCore.Electric: return "雷";
                default: return "核";
            }
        }

        public static string CoreTheme(TalentCore core)
        {
            switch (core)
            {
                case TalentCore.Frost: return "frost";
                case TalentCore.Fire: return "fire";
                case TalentCore.Poison: return "poison";
                case TalentCore.Electric: return "electric";
                default: return "arcane";
            }
        }

        public static ElementType CoreElementType(TalentCore core)
        {
            switch (core)
            {
                case TalentCore.Frost: return ElementType.Frost;
                case TalentCore.Fire: return ElementType.Fire;
                case TalentCore.Poison: return ElementType.Poison;
                case TalentCore.Electric: return ElementType.Electric;
                default: return ElementType.Physical;
            }
        }

        /// <summary>核心 → 院徽图标（冰=信息、火=化学、电=物理、毒=生命）。</summary>
        public static Sprite CoreEmblem(TalentCore core)
        {
            string key;
            switch (core)
            {
                case TalentCore.Frost: key = "core_info"; break;
                case TalentCore.Fire: key = "core_chem"; break;
                case TalentCore.Electric: key = "core_physics"; break;
                case TalentCore.Poison: key = "core_life"; break;
                default: return null;
            }
            return Resources.Load<Sprite>("Art/Cores/" + key);
        }

        public static string BuildCoreRootSummary(TalentTreeConfig tree)
        {
            if (tree == null) return "";

            switch (tree.coreType)
            {
                case TalentCore.Frost:
                    return $"冰附加 {tree.frostConvertRatio * 100f:0}% · {tree.baseColdChance * 100f:0}% 触发寒冷（减速 {tree.coldSlow * 100f:0}%，上限 {tree.coldMaxStacks} 层）· 叠满冻结 {tree.freezeDuration:0.#}s";
                case TalentCore.Fire:
                    return $"火附加 {tree.fireConvertRatio * 100f:0}% · {tree.baseBurnChance * 100f:0}% 触发燃烧（每层 {tree.burnDamagePerSecond:0.#}/s，上限 {tree.burnMaxStacks} 层，易伤 +{tree.baseBurnVulnerability * 100f:0}%）· 熄灭转余烬";
                case TalentCore.Poison:
                    return $"毒附加 {tree.poisonConvertRatio * 100f:0}% · {tree.basePoisonChance * 100f:0}% 触发中毒（每层 {tree.poisonDamagePerSecond:0.#}/s，上限 {tree.poisonMaxStacks} 层）· 死亡传播一半至 {tree.poisonDeathSpreadRadius:0.#}m";
                case TalentCore.Electric:
                    return $"雷附加 {tree.electricConvertRatio * 100f:0}% · {tree.baseShockChance * 100f:0}% 触发感电（无持续伤害，上限 {tree.shockMaxStacks} 层）· 雷伤触发连锁电离 · 满 {tree.orbChargeMax} 充能发射弹射电球";
                default:
                    return "";
            }
        }

        /// <summary>层数/难度罗马数字标记 Ⅰ Ⅱ Ⅲ Ⅳ。</summary>
        public static string TierMark(int tier)
        {
            switch (tier)
            {
                case 1: return "Ⅰ";
                case 2: return "Ⅱ";
                case 3: return "Ⅲ";
                case 4: return "Ⅳ";
                default: return "";
            }
        }

        /// <summary>统一的天赋等级数值格式化（百分比效果按百分数显示，计数效果保持原值）。</summary>
        public static string FormatRankValue(TalentEffect effect, float value)
        {
            return FormatValue(value, IsPercentEffect(effect));
        }

        public static string FormatValue(float value, bool percent)
        {
            if (percent) return $"{value * 100f:0.#}%";
            if (Mathf.Approximately(value, Mathf.Round(value))) return value.ToString("0");
            return value.ToString("0.##");
        }

        /// <summary>
        /// 比例型天赋效果显式白名单：避免把「每层感电 +0.5 跳」等小计数值误显示成百分比。
        /// </summary>
        public static bool IsPercentEffect(TalentEffect effect)
        {
            switch (effect)
            {
                // ── 冰 ──
                case TalentEffect.ColdChance:
                case TalentEffect.FrostExtraStack:
                case TalentEffect.SilenceFrostConvert:
                case TalentEffect.ColdSlowBoost:
                case TalentEffect.FrostGroundExtraStack:
                case TalentEffect.DamageVsFrozen:
                case TalentEffect.ColdFrostConvert:
                case TalentEffect.FreezeExplosion:

                // ── 火 ──
                case TalentEffect.BurnChance:
                case TalentEffect.FireExtraStack:
                case TalentEffect.EmberVulnerability:
                case TalentEffect.EmberOnFireHit:
                case TalentEffect.EmberFireConvert:
                case TalentEffect.IgniteExplosion:
                case TalentEffect.ExplosionDamage:
                case TalentEffect.BurnEmberDamage:
                case TalentEffect.BurnTargetFireConvert:
                case TalentEffect.BurnVulnerability:
                case TalentEffect.LowHealthDamage:
                case TalentEffect.BurningState:
                case TalentEffect.PhoenixNirvana:

                // ── 毒 ──
                case TalentEffect.PoisonChance:
                case TalentEffect.PoisonExtraStack:
                case TalentEffect.PoisonSpreadRadius:
                case TalentEffect.PoisonSpreadResist:
                case TalentEffect.PoisonSpreadVuln:
                case TalentEffect.PoisonResistDown:
                case TalentEffect.PoisonStatusDamage:
                case TalentEffect.PoisonElementConvert:
                case TalentEffect.PoisonStatusSpread:

                // ── 电 ──
                case TalentEffect.ShockChance:
                case TalentEffect.ShockExtraStack:
                case TalentEffect.ShockAmplifyPerStack:
                case TalentEffect.ChainDamageRatio:
                case TalentEffect.ChainDamageVsShocked:
                case TalentEffect.OrbChargeOnKillChance:
                case TalentEffect.OrbChargeFromDeath:
                case TalentEffect.OrbChargeOnChain:
                case TalentEffect.OrbDamageRatio:
                case TalentEffect.OrbDamageVsShocked:
                    return true;

                default:
                    return false;
            }
        }

        public static string WeaponTypeLabel(WeaponType type)
        {
            switch (type)
            {
                case WeaponType.Melee: return "挥砍";
                case WeaponType.Barrage: return "弹幕";
                case WeaponType.Pierce: return "穿刺";
                case WeaponType.Ground: return "地面";
                case WeaponType.C4: return "爆破";
                case WeaponType.Boomerang: return "回旋";
                case WeaponType.Orbit: return "环绕";
                default: return type.ToString();
            }
        }

        public static string RarityLabel(CardTier tier)
        {
            switch (tier)
            {
                case CardTier.Rare: return "稀有";
                case CardTier.Epic: return "史诗";
                case CardTier.Legendary: return "传说";
                case CardTier.Core: return "普通";
                default: return "普通";
            }
        }

        public static string RarityLabel(ShopRarity rarity)
        {
            return RarityLabel(UICardStyle.FromShop(rarity));
        }

        public static string PartFitLabel(WeaponPartConfig part)
        {
            if (part == null || part.anyWeapon) return "通用";
            return WeaponTypeLabel(part.weaponType) + "专属";
        }

        public static Sprite WeaponIcon(WeaponConfig w)
        {
            if (w == null) return null;
            if (w.type == WeaponType.Orbit && w.orbitSprite != null) return w.orbitSprite;
            if (w.weaponId == "E_02")
            {
                var logo = Resources.Load<Sprite>("Art/Weapons/ustc_logo");
                if (logo != null) return logo;
            }
            if (w.icon != null) return w.icon;
            var loaded = SpriteLoader.Load("Art/Weapons/" + w.weaponId, 100f);
            if (loaded != null) return loaded;
            if (w.type == WeaponType.Melee && w.sweepSprite != null) return w.sweepSprite;
            if (w.type == WeaponType.Ground && w.groundSprite != null) return w.groundSprite;
            return w.projectileSprite;
        }

        public static Sprite PartIcon(WeaponPartConfig p)
        {
            if (p == null) return null;
            if (p.icon != null) return p.icon;
            return SpriteLoader.Load("Art/Parts/" + p.partId, 100f);
        }

        public static Sprite EnemyIcon(EnemyConfig e)
        {
            if (e == null) return null;
            if (e.sprite != null) return e.sprite;
            if (e.enemyId == "Enemy_C_BOSS_001")
            {
                var statue = SpriteLoader.Load("Art/Props/statue_guo", 100f);
                if (statue != null) return statue;
            }
            return SpriteLoader.Load("Art/Enemies/" + e.enemyId, 100f)
                ?? SpriteLoader.Load("Art/Enemies/" + e.enemyId + "_0", 100f);
        }

        public static Sprite PlayerAvatarSprite()
        {
            return SpriteLoader.Load("Art/Player/walk/front_1", 100f)
                ?? SpriteLoader.Load("Art/Player/pixel_down", 32f)
                ?? SpriteFactory.Square;
        }
    }

    /// <summary>
    /// 任意宽高比防裁切等比适配：当父容器比设计尺寸（如 1680×920）更扁或更窄时自动等比缩小，
    /// 保证顶栏、网格与右侧卡片在 21:9 / 宽扁编辑器窗口 / 4:3 下都能 100% 完整显示。
    /// </summary>
    public sealed class UiFitBox : MonoBehaviour
    {
        private RectTransform selfRt;
        private RectTransform parentRt;
        private Vector2 designSize;
        private Vector2 padding;
        private Vector2 lastParentSize;

        public static void Attach(RectTransform target, float designWidth, float designHeight, float padX = 40f, float padY = 36f)
        {
            if (target == null) return;

            var fit = target.gameObject.AddComponent<UiFitBox>();
            fit.selfRt = target;
            fit.parentRt = target.parent as RectTransform;
            fit.designSize = new Vector2(designWidth, designHeight);
            fit.padding = new Vector2(padX, padY);
            fit.Apply();
        }

        private void OnEnable()
        {
            lastParentSize = Vector2.zero;
            Apply();
        }

        private void LateUpdate()
        {
            Apply();
        }

        private void Apply()
        {
            if (selfRt == null) selfRt = transform as RectTransform;
            if (parentRt == null) parentRt = transform.parent as RectTransform;
            if (selfRt == null || parentRt == null) return;

            Vector2 size = parentRt.rect.size;
            if (size.x <= 1f || size.y <= 1f) return;
            if (Mathf.Approximately(size.x, lastParentSize.x) && Mathf.Approximately(size.y, lastParentSize.y)) return;

            lastParentSize = size;

            float availW = Mathf.Max(100f, size.x - padding.x * 2f);
            float availH = Mathf.Max(100f, size.y - padding.y * 2f);
            float scale = Mathf.Clamp(Mathf.Min(availW / designSize.x, availH / designSize.y), 0.35f, 1f);
            selfRt.localScale = new Vector3(scale, scale, 1f);
            CurrentScale = scale;

            var guards = GetComponentsInChildren<UiBorderWidthGuard>(true);
            for (int i = 0; i < guards.Length; i++)
            {
                if (guards[i] != null) guards[i].Refresh();
            }
        }

        public float CurrentScale { get; private set; } = 1f;
    }

    /// <summary>
    /// 按当前 Canvas.scaleFactor 与父级 UiFitBox 缩放动态保底边框厚度，
    /// 确保四条边在手机/小窗/旋转屏下始终至少占 UiFlatKit.MinPhysicalBorderPx 真实物理像素。
    /// </summary>
    [DisallowMultipleComponent]
    internal sealed class UiBorderWidthGuard : MonoBehaviour
    {
        private const float MaxAutoBorderPx = 6f;

        private static readonly List<UiBorderWidthGuard> active = new List<UiBorderWidthGuard>(64);
        private static bool hooked;
        private static bool dirty;
        private static int lastScreenW = -1;
        private static int lastScreenH = -1;

        private Image[] edges;
        private float baseBorderPx = UiFlatKit.MinLogicalBorderPx;
        private float appliedPx = -1f;
        private Canvas rootCanvas;
        private UiFitBox fitBox;
        private RectTransform selfRt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            if (hooked)
            {
                Canvas.willRenderCanvases -= OnWillRenderCanvases;
                hooked = false;
            }

            active.Clear();
            dirty = false;
            lastScreenW = -1;
            lastScreenH = -1;
        }

        public void Init(Image[] borderEdges, float basePx)
        {
            edges = borderEdges;
            baseBorderPx = basePx;
            selfRt = transform as RectTransform;
            appliedPx = basePx;
            dirty = true;
            ResolveParents();
            Refresh();
        }

        private void OnEnable()
        {
            if (!hooked)
            {
                Canvas.willRenderCanvases += OnWillRenderCanvases;
                hooked = true;
            }

            active.Add(this);
            dirty = true;
            ResolveParents();
            Refresh();
        }

        private void OnDisable()
        {
            int idx = active.LastIndexOf(this);
            if (idx >= 0)
            {
                int last = active.Count - 1;
                active[idx] = active[last];
                active.RemoveAt(last);
            }
        }

        private void OnTransformParentChanged()
        {
            ResolveParents();
            Refresh();
        }

        private void OnRectTransformDimensionsChange()
        {
            Refresh();
        }

        private static void OnWillRenderCanvases()
        {
            int w = Screen.width;
            int h = Screen.height;
            if (!dirty && w == lastScreenW && h == lastScreenH) return;

            dirty = false;
            lastScreenW = w;
            lastScreenH = h;

            for (int i = active.Count - 1; i >= 0; i--)
            {
                var g = active[i];
                if (g == null)
                {
                    int last = active.Count - 1;
                    active[i] = active[last];
                    active.RemoveAt(last);
                    continue;
                }

                g.Refresh();
            }
        }

        private void ResolveParents()
        {
            var c = GetComponentInParent<Canvas>(true);
            rootCanvas = c != null ? c.rootCanvas : null;
            fitBox = GetComponentInParent<UiFitBox>(true);
        }

        public void Refresh()
        {
            if (edges == null || baseBorderPx <= 0f) return;
            if (rootCanvas == null) ResolveParents();

            float canvasScale = rootCanvas != null && rootCanvas.scaleFactor > 0.05f
                ? rootCanvas.scaleFactor
                : 1f;
            float fitScale = fitBox != null ? fitBox.CurrentScale : 1f;
            float totalScale = canvasScale * fitScale;

            float maxPx = Mathf.Max(baseBorderPx, MaxAutoBorderPx);
            float px = totalScale > 0.05f
                ? Mathf.Min(Mathf.Max(baseBorderPx, UiFlatKit.MinPhysicalBorderPx / totalScale), maxPx)
                : baseBorderPx;

            if (selfRt != null)
            {
                float minDim = Mathf.Min(selfRt.rect.width, selfRt.rect.height);
                if (minDim > 1f) px = Mathf.Min(px, minDim * 0.25f);
            }

            if (Mathf.Abs(px - appliedPx) <= 0.02f) return;

            appliedPx = px;
            UiFlatKit.ApplyEdgeThickness(edges, px);
        }
    }

    // ════════════════════════════════════════════════════════════
    //  Hover 浮层数据 + 全局唯一 Tooltip + 悬停触发组件
    // ════════════════════════════════════════════════════════════

    public struct UiTooltipStat
    {
        public string Label;
        public string Value;
        public bool Highlight;

        public UiTooltipStat(string label, string value, bool highlight = false)
        {
            Label = label;
            Value = value;
            Highlight = highlight;
        }
    }

    public sealed class UiTooltipData
    {
        public string Title;
        public string Tag;
        public Color TagColor = UiFlatKit.AccentBlue;
        public UiTooltipStat[] Stats;
        public string Description;
    }

    /// <summary>
    /// 卡片悬停/按下高亮框：不修改 localScale（避免和 CardFlipFx 冲突），
    /// 通过四条 3px 亮边在悬停/按下时清晰反馈当前选中的卡片。
    /// </summary>
    public sealed class UiCardHoverHighlight : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        private UiFlatKit.BorderedBox frame;
        private Color activeColor;
        private bool hovered;
        private bool pressed;

        public static UiCardHoverHighlight Attach(GameObject target, Color? accent = null, float borderPx = 3f)
        {
            if (target == null) return null;

            var existing = target.GetComponent<UiCardHoverHighlight>();
            if (existing != null) return existing;

            var comp = target.AddComponent<UiCardHoverHighlight>();
            comp.activeColor = accent ?? UiFlatKit.AccentBlue;
            comp.frame = UiFlatKit.CreateBorderedBox(
                target.transform, "HoverFrame", UiFlatKit.ClearFill, comp.activeColor, borderPx, raycastTarget: false);
            UiFlatKit.Stretch(comp.frame.Root);
            comp.frame.Root.SetAsLastSibling();
            comp.frame.Root.gameObject.SetActive(false);
            return comp;
        }

        private void Refresh()
        {
            if (frame.Root == null) return;

            bool show = hovered || pressed;
            if (frame.Root.gameObject.activeSelf != show)
            {
                frame.Root.gameObject.SetActive(show);
            }

            if (show)
            {
                frame.Root.SetAsLastSibling();
                frame.SetBorderColor(pressed ? Color.white : activeColor);
                if (frame.Fill != null)
                {
                    frame.Fill.color = pressed
                        ? new Color(1f, 1f, 1f, 0.12f)
                        : new Color(activeColor.r, activeColor.g, activeColor.b, 0.06f);
                }
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (eventData != null && eventData.pointerId >= 0) return;
            hovered = true;
            Refresh();
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            hovered = false;
            pressed = false;
            Refresh();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            pressed = true;
            Refresh();
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            pressed = false;
            Refresh();
        }

        private void OnDisable()
        {
            hovered = false;
            pressed = false;
            if (frame.Root != null) frame.Root.gameObject.SetActive(false);
        }
    }

    /// <summary>挂在任意 uGUI 节点上，桌面端悬停 / 触屏端点击时驱动全局 UiHoverTooltip。</summary>
    public sealed class UiHoverTrigger : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler, IPointerMoveHandler, IPointerClickHandler
    {
        private Func<UiTooltipData> provider;
        private bool hovering;

        public static UiHoverTrigger Attach(GameObject target, Func<UiTooltipData> dataProvider)
        {
            if (target == null) return null;

            var trigger = target.GetComponent<UiHoverTrigger>();
            if (trigger == null) trigger = target.AddComponent<UiHoverTrigger>();
            trigger.provider = dataProvider;
            return trigger;
        }

        public void SetProvider(Func<UiTooltipData> dataProvider)
        {
            provider = dataProvider;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (eventData != null && (eventData.pointerId >= 0 || MobilePlatform.IsTouchMode)) return;

            hovering = true;
            if (provider == null) return;

            var data = provider();
            if (data != null) UiHoverTooltip.Show(this, data, eventData.position, pinnedByTap: false);
        }

        public void OnPointerMove(PointerEventData eventData)
        {
            if (hovering && (eventData == null || eventData.pointerId < 0))
            {
                UiHoverTooltip.Move(eventData.position);
            }
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (eventData != null && eventData.pointerId >= 0) return;

            hovering = false;
            if (!UiHoverTooltip.IsPinnedByTap(this)) UiHoverTooltip.Hide(this);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData == null) return;

            bool isTouch = eventData.pointerId >= 0 || MobilePlatform.IsTouchMode;
            if (!isTouch) return;

            if (eventData.pointerId >= 0) MobilePlatform.NotifyTouchSeen();

            if (UiHoverTooltip.IsPinnedByTap(this))
            {
                UiHoverTooltip.Hide(this);
                return;
            }

            if (provider == null) return;

            var data = provider();
            if (data != null) UiHoverTooltip.Show(this, data, eventData.position, pinnedByTap: true);
        }

        private void OnDisable()
        {
            if (hovering || UiHoverTooltip.IsPinnedByTap(this))
            {
                hovering = false;
                UiHoverTooltip.Hide(this);
            }
        }
    }

    /// <summary>
    /// 全局共享直角 Hover 浮层：
    ///  · 独立顶层 Overlay Canvas（sortingOrder = 950），不拦截射线；
    ///  · 自动根据屏幕坐标换算 1920×1080 画布局部坐标，贴边自动翻转并硬钳制防截断。
    /// </summary>
    public sealed class UiHoverTooltip : MonoBehaviour
    {
        private const float BoxWidth = 396f;
        private const float PadX = 20f;
        private const float PadY = 18f;
        private const float CursorOffset = 22f;
        private const float ScreenMargin = 24f;

        private static UiHoverTooltip instance;

        private UiHoverTrigger currentOwner;
        private bool pinnedByTap;
        private int pinnedAtFrame = -1;
        private RectTransform canvasRect;
        private RectTransform boxRoot;
        private GameObject panelGo;

        private GameObject headGo;
        private Text titleText;
        private Text tagText;

        private Image divTop;
        private RectTransform statsGrid;
        private Image divBottom;
        private Text descText;

        private readonly List<GameObject> statCells = new List<GameObject>(12);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            instance = null;
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        private static UiHoverTooltip Ensure()
        {
            if (instance != null) return instance;

            var go = new GameObject("[UiHoverTooltip]");
            RunLifecycle.AttachRunScoped(go);
            instance = go.AddComponent<UiHoverTooltip>();
            instance.Build();
            return instance;
        }

        private void Build()
        {
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 950;

            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasRect = GetComponent<RectTransform>();

            var box = UiFlatKit.CreateBorderedBox(
                transform, "TooltipBox", UiFlatKit.TooltipBg, new Color(1f, 1f, 1f, 0.28f), 1f);

            boxRoot = box.Root;
            panelGo = boxRoot.gameObject;
            boxRoot.anchorMin = new Vector2(0.5f, 0.5f);
            boxRoot.anchorMax = new Vector2(0.5f, 0.5f);
            boxRoot.pivot = new Vector2(0f, 1f);
            boxRoot.sizeDelta = new Vector2(BoxWidth, 120f);

            var bodyRt = UiFlatKit.CreateRect(boxRoot, "Body");
            UiFlatKit.Stretch(bodyRt);

            // 手工按各子块 preferredHeight 精准排版，零 Layout 抖动、零高度偏差
            var headRt = UiFlatKit.CreateRect(bodyRt, "Head");
            headGo = headRt.gameObject;

            titleText = UiFlatKit.CreateText(headRt, "Title", "", 23, Color.white, TextAnchor.UpperLeft, true);
            tagText = UiFlatKit.CreateText(headRt, "Tag", "", 16, UiFlatKit.AccentBlue, TextAnchor.UpperLeft, true);

            // 分割线 1
            divTop = UiFlatKit.CreateDivider(bodyRt, "DivTop", UiFlatKit.Divider);

            // 属性双列容器
            statsGrid = UiFlatKit.CreateRect(bodyRt, "Stats");

            // 分割线 2
            divBottom = UiFlatKit.CreateDivider(bodyRt, "DivBottom", UiFlatKit.Divider);

            // 说明文本
            descText = UiFlatKit.CreateText(bodyRt, "Desc", "", 18, UiFlatKit.TextBody, TextAnchor.UpperLeft, true);
            descText.lineSpacing = 1.25f;

            panelGo.SetActive(false);
        }

        public static bool IsPinnedByTap(UiHoverTrigger owner)
        {
            return instance != null && instance.panelGo != null && instance.panelGo.activeSelf
                && instance.pinnedByTap && (owner == null || instance.currentOwner == owner);
        }

        public static void Show(UiHoverTrigger owner, UiTooltipData data, Vector2 screenPos, bool pinnedByTap = false)
        {
            if (data == null)
            {
                Hide(owner);
                return;
            }

            var tip = Ensure();
            tip.currentOwner = owner;
            tip.pinnedByTap = pinnedByTap;
            tip.pinnedAtFrame = pinnedByTap ? Time.frameCount : -1;
            tip.Apply(data);
            tip.panelGo.SetActive(true);
            tip.PositionAt(screenPos, preferAbove: pinnedByTap);
        }

        public static void Move(Vector2 screenPos)
        {
            if (instance != null && instance.panelGo != null && instance.panelGo.activeSelf && !instance.pinnedByTap)
            {
                instance.PositionAt(screenPos, preferAbove: false);
            }
        }

        public static void Hide(UiHoverTrigger owner = null)
        {
            if (instance == null || instance.panelGo == null) return;
            if (owner != null && instance.currentOwner != owner) return;

            instance.currentOwner = null;
            instance.pinnedByTap = false;
            instance.pinnedAtFrame = -1;
            instance.panelGo.SetActive(false);
        }

        private void LateUpdate()
        {
            if (!pinnedByTap || panelGo == null || !panelGo.activeSelf) return;

            // 所属节点已关闭或切走时自动隐藏
            if (currentOwner == null || !currentOwner.isActiveAndEnabled)
            {
                Hide();
                return;
            }

            if (Time.frameCount == pinnedAtFrame) return;

            bool tapped = false;
            Vector2 tapPos = Vector2.zero;

            if (Input.GetMouseButtonDown(0))
            {
                tapped = true;
                tapPos = Input.mousePosition;
            }
            else
            {
                for (int i = 0; i < Input.touchCount; i++)
                {
                    var touch = Input.GetTouch(i);
                    if (touch.phase == TouchPhase.Began)
                    {
                        tapped = true;
                        tapPos = touch.position;
                        break;
                    }
                }
            }

            if (tapped)
            {
                // 若点击落在当前 owner 槽位内，交由抬起帧的 OnPointerClick 切换关闭，避免按下隐藏→抬起立刻重开
                var ownerRt = currentOwner.transform as RectTransform;
                if (ownerRt != null)
                {
                    var ownerCanvas = currentOwner.GetComponentInParent<Canvas>();
                    Camera ownerCam = ownerCanvas != null && ownerCanvas.renderMode != RenderMode.ScreenSpaceOverlay
                        ? ownerCanvas.worldCamera
                        : null;
                    if (RectTransformUtility.RectangleContainsScreenPoint(ownerRt, tapPos, ownerCam))
                    {
                        return;
                    }
                }

                Hide();
            }
        }

        private void Apply(UiTooltipData data)
        {
            float innerW = BoxWidth - PadX * 2f;
            float y = -PadY;

            bool hasTitle = !string.IsNullOrEmpty(data.Title);
            bool hasTag = !string.IsNullOrEmpty(data.Tag);
            bool hasHead = hasTitle || hasTag;

            headGo.SetActive(hasHead);
            if (hasHead)
            {
                var headRt = (RectTransform)headGo.transform;
                UiFlatKit.SetTopRect(headRt, PadX, y, innerW, 0f);

                float hy = 0f;
                titleText.gameObject.SetActive(hasTitle);
                if (hasTitle)
                {
                    titleText.text = data.Title;
                    float th = UiFlatKit.MeasureTextHeight(titleText, innerW);
                    UiFlatKit.SetTopRect(titleText.rectTransform, 0f, hy, innerW, th);
                    hy -= th + 4f;
                }

                tagText.gameObject.SetActive(hasTag);
                if (hasTag)
                {
                    tagText.text = data.Tag;
                    tagText.color = data.TagColor;
                    float gh = UiFlatKit.MeasureTextHeight(tagText, innerW);
                    UiFlatKit.SetTopRect(tagText.rectTransform, 0f, hy, innerW, gh);
                    hy -= gh;
                }

                float headH = -hy;
                UiFlatKit.SetTopRect(headRt, PadX, y, innerW, headH);
                y -= headH + 10f;
            }

            bool hasStats = data.Stats != null && data.Stats.Length > 0;
            bool hasDesc = !string.IsNullOrEmpty(data.Description);

            // 头与属性之间的细分割线
            divTop.gameObject.SetActive(hasHead && hasStats);
            if (hasHead && hasStats)
            {
                UiFlatKit.SetTopRect(divTop.rectTransform, PadX, y, innerW, 1f);
                y -= 11f;
            }

            // 属性双列
            for (int i = 0; i < statCells.Count; i++) Destroy(statCells[i]);
            statCells.Clear();

            statsGrid.gameObject.SetActive(hasStats);
            if (hasStats)
            {
                float gridH = UiFlatKit.RenderStatGrid(statsGrid, data.Stats, innerW, 20f, statCells);
                UiFlatKit.SetTopRect(statsGrid, PadX, y, innerW, gridH);
                y -= gridH + 10f;
            }

            // 属性/头 与 说明 之间的细分割线
            divBottom.gameObject.SetActive(hasDesc && (hasStats || hasHead));
            if (hasDesc && (hasStats || hasHead))
            {
                UiFlatKit.SetTopRect(divBottom.rectTransform, PadX, y, innerW, 1f);
                y -= 11f;
            }

            descText.gameObject.SetActive(hasDesc);
            if (hasDesc)
            {
                descText.text = data.Description;
                float dh = UiFlatKit.MeasureTextHeight(descText, innerW);
                UiFlatKit.SetTopRect(descText.rectTransform, PadX, y, innerW, dh);
                y -= dh;
            }

            float totalH = Mathf.Max(60f, -y + PadY);
            boxRoot.sizeDelta = new Vector2(BoxWidth, totalH);
        }

        private void PositionAt(Vector2 screenPos, bool preferAbove = false)
        {
            if (canvasRect == null || boxRoot == null) return;

            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPos, null, out Vector2 local);

            Rect bounds = canvasRect.rect;
            float w = boxRoot.sizeDelta.x;
            float h = boxRoot.sizeDelta.y;

            // 按有效安全区收敛边界，避免手机刘海/手势条裁切浮层
            float padL = ScreenMargin;
            float padR = ScreenMargin;
            float padB = ScreenMargin;
            float padT = ScreenMargin;
            if (Screen.width > 0 && Screen.height > 0)
            {
                Rect safe = MobilePlatform.EffectiveSafeArea;
                float scaleX = bounds.width / Screen.width;
                float scaleY = bounds.height / Screen.height;
                padL = Mathf.Max(ScreenMargin, safe.xMin * scaleX + 12f);
                padR = Mathf.Max(ScreenMargin, (Screen.width - safe.xMax) * scaleX + 12f);
                padB = Mathf.Max(ScreenMargin, safe.yMin * scaleY + 12f);
                padT = Mathf.Max(ScreenMargin, (Screen.height - safe.yMax) * scaleY + 12f);
            }

            // 触屏点击时优先弹在手指上方居中，避免被拇指遮住；桌面悬停默认落在光标右下方
            float x;
            float y;
            if (preferAbove)
            {
                x = local.x - w * 0.5f;
                y = local.y + h + 42f;
                if (y > bounds.yMax - padT) y = local.y - 42f;
            }
            else
            {
                x = local.x + CursorOffset;
                y = local.y - CursorOffset;
                if (x + w > bounds.xMax - padR) x = local.x - w - CursorOffset;
                if (y - h < bounds.yMin + padB) y = local.y + h + CursorOffset;
            }

            x = Mathf.Clamp(x, bounds.xMin + padL, bounds.xMax - w - padR);
            y = Mathf.Clamp(y, bounds.yMin + h + padB, bounds.yMax - padT);

            boxRoot.anchoredPosition = new Vector2(x, y);
        }
    }
}
