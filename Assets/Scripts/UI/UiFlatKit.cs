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

        public static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        public static RectTransform CreateRect(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.AddComponent<RectTransform>();
        }

        /// <summary>创建真正空心的 1px 直角细框容器：底色挂在 Root，四条 1px 细边沿四周绘制，中心透明时绝不会变实心。</summary>
        public static BorderedBox CreateBorderedBox(
            Transform parent, string name, Color fillColor, Color borderColor,
            float borderPx = 1f, bool raycastTarget = false)
        {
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
            topRt.offsetMin = new Vector2(0f, -borderPx);
            topRt.offsetMax = Vector2.zero;

            // 下边
            edges[1] = CreateDivider(rootGo.transform, "EdgeBottom", borderColor);
            var botRt = edges[1].rectTransform;
            botRt.anchorMin = new Vector2(0f, 0f);
            botRt.anchorMax = new Vector2(1f, 0f);
            botRt.pivot = new Vector2(0.5f, 0f);
            botRt.offsetMin = Vector2.zero;
            botRt.offsetMax = new Vector2(0f, borderPx);

            // 左边
            edges[2] = CreateDivider(rootGo.transform, "EdgeLeft", borderColor);
            var leftRt = edges[2].rectTransform;
            leftRt.anchorMin = new Vector2(0f, 0f);
            leftRt.anchorMax = new Vector2(0f, 1f);
            leftRt.pivot = new Vector2(0f, 0.5f);
            leftRt.offsetMin = Vector2.zero;
            leftRt.offsetMax = new Vector2(borderPx, 0f);

            // 右边
            edges[3] = CreateDivider(rootGo.transform, "EdgeRight", borderColor);
            var rightRt = edges[3].rectTransform;
            rightRt.anchorMin = new Vector2(1f, 0f);
            rightRt.anchorMax = new Vector2(1f, 1f);
            rightRt.pivot = new Vector2(1f, 0.5f);
            rightRt.offsetMin = new Vector2(-borderPx, 0f);
            rightRt.offsetMax = Vector2.zero;

            return new BorderedBox
            {
                Root = fillImg.rectTransform,
                Fill = fillImg,
                Edges = edges,
            };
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
            viewportRt.gameObject.AddComponent<RectMask2D>();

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
            if (w.weaponId == "E_02")
            {
                var logo = Resources.Load<Sprite>("Art/Weapons/ustc_logo");
                if (logo != null) return logo;
            }
            if (w.icon != null) return w.icon;
            return SpriteLoader.Load("Art/Weapons/" + w.weaponId, 100f) ?? w.projectileSprite;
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
            if (Application.isPlaying) DontDestroyOnLoad(go);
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

            bool tapped = Input.GetMouseButtonDown(0);
            if (!tapped)
            {
                for (int i = 0; i < Input.touchCount; i++)
                {
                    if (Input.GetTouch(i).phase == TouchPhase.Began)
                    {
                        tapped = true;
                        break;
                    }
                }
            }

            if (tapped) Hide();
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
                SetTopBox(headRt, PadX, y, innerW, 0f);

                float hy = 0f;
                titleText.gameObject.SetActive(hasTitle);
                if (hasTitle)
                {
                    titleText.text = data.Title;
                    float th = MeasureHeight(titleText, innerW);
                    SetTopBox(titleText.rectTransform, 0f, hy, innerW, th);
                    hy -= th + 4f;
                }

                tagText.gameObject.SetActive(hasTag);
                if (hasTag)
                {
                    tagText.text = data.Tag;
                    tagText.color = data.TagColor;
                    float gh = MeasureHeight(tagText, innerW);
                    SetTopBox(tagText.rectTransform, 0f, hy, innerW, gh);
                    hy -= gh;
                }

                float headH = -hy;
                SetTopBox(headRt, PadX, y, innerW, headH);
                y -= headH + 10f;
            }

            bool hasStats = data.Stats != null && data.Stats.Length > 0;
            bool hasDesc = !string.IsNullOrEmpty(data.Description);

            // 头与属性之间的细分割线
            divTop.gameObject.SetActive(hasHead && hasStats);
            if (hasHead && hasStats)
            {
                SetTopBox(divTop.rectTransform, PadX, y, innerW, 1f);
                y -= 11f;
            }

            // 属性双列
            for (int i = 0; i < statCells.Count; i++) Destroy(statCells[i]);
            statCells.Clear();

            statsGrid.gameObject.SetActive(hasStats);
            if (hasStats)
            {
                int count = data.Stats.Length;
                int rows = (count + 1) / 2;
                float colGap = 20f;
                float colW = (innerW - colGap) * 0.5f;
                float rowH = 26f;
                float rowGap = 6f;

                float gridH = rows * rowH + Mathf.Max(0, rows - 1) * rowGap;
                SetTopBox(statsGrid, PadX, y, innerW, gridH);

                for (int i = 0; i < count; i++)
                {
                    int col = i % 2;
                    int row = i / 2;
                    float cx = col * (colW + colGap);
                    float cy = -row * (rowH + rowGap);

                    var cellRt = UiFlatKit.CreateRect(statsGrid, "Stat_" + i);
                    SetTopBox(cellRt, cx, cy, colW, rowH);
                    statCells.Add(cellRt.gameObject);

                    var st = data.Stats[i];
                    var kTxt = UiFlatKit.CreateText(cellRt, "K", st.Label, 16, UiFlatKit.TextSub, TextAnchor.MiddleLeft);
                    UiFlatKit.Stretch(kTxt.rectTransform);

                    var vTxt = UiFlatKit.CreateText(
                        cellRt, "V", st.Value, 18, st.Highlight ? UiFlatKit.BonusGreen : Color.white,
                        TextAnchor.MiddleRight);
                    UiFlatKit.Stretch(vTxt.rectTransform);
                }

                y -= gridH + 10f;
            }

            // 属性/头 与 说明 之间的细分割线
            divBottom.gameObject.SetActive(hasDesc && (hasStats || hasHead));
            if (hasDesc && (hasStats || hasHead))
            {
                SetTopBox(divBottom.rectTransform, PadX, y, innerW, 1f);
                y -= 11f;
            }

            descText.gameObject.SetActive(hasDesc);
            if (hasDesc)
            {
                descText.text = data.Description;
                float dh = MeasureHeight(descText, innerW);
                SetTopBox(descText.rectTransform, PadX, y, innerW, dh);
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

        private static void SetTopBox(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        private static float MeasureHeight(Text text, float width)
        {
            if (text == null || string.IsNullOrEmpty(text.text)) return 0f;

            var settings = text.GetGenerationSettings(new Vector2(width, 0f));
            var gen = new TextGenerator();
            float h = gen.GetPreferredHeight(text.text, settings);
            float scale = text.canvas != null && text.canvas.scaleFactor > 0f ? text.canvas.scaleFactor : 1f;
            return Mathf.Ceil(h / scale) + 4f;
        }
    }
}
