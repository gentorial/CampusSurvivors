using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Campus
{
    /// <summary>
    /// 升级三选一：天赋节点 / 新武器 / 武器升级，混在同一个池子里抽。
    ///
    /// ════════════════════════════════════════════════════════════
    /// 【为什么要混在一起】
    ///  只给天赋的话，玩家的成长完全是一条树 + 一点运气：
    ///  抽不到核心节点就是"这一局白升级"。
    ///  武器是第二条曲线 —— 拿在手里的东西会实实在在变强，
    ///  不依赖抽签，而且能直接改变打法（近战 / 弹幕 / 穿刺 / 地面）。
    ///
    /// 【抽取规则（对齐设计文档第三节）】
    ///   · 第 1 个候选：只从天赋里抽（「必强化已装备核心」）
    ///   · 第 2、3 个：天赋 + 武器混合
    ///   · 天赋层级越深权重越低（1.4 / 1.0 / 0.8 / 0.6），避免开局抽到终极节点
    ///   · 新武器权重 1.3、武器升级权重 1.1
    ///     —— 比天赋略高一点，因为 5 把武器只有 4 个槽位，
    ///        不给点偏置的话可能整局都见不到第三把武器
    ///   · 只从「已解锁且未满级」的天赋、「没装备且有空位」的武器里抽
    ///   · 全都没得抽时给通用强化
    ///
    /// 【为什么用 1/2/3 数字键】
    ///  uGUI 点击需要 EventSystem + InputModule，漏配就是静默失效
    ///  （按钮点不动但没有任何报错）。数字键不依赖任何 UI 输入设施。
    /// ════════════════════════════════════════════════════════════
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TalentPanel : MonoBehaviour
    {
        /// <summary>一个候选。抽签只认权重，显示和执行都在这里，面板不用知道来源。</summary>
        private sealed class Option
        {
            /// <summary>名字（卡片第一行）</summary>
            public string title;

            /// <summary>注释（卡片第三行，可空）</summary>
            public string comment;

            /// <summary>效果（卡片最后一行）</summary>
            public string effect;

            /// <summary>是否是武器配件（保底逻辑要用）</summary>
            public bool isPart;

            /// <summary>选中后会弹出二级面板（换武器 / 装配件）。</summary>
            public bool opensModal;

            /// <summary>卡片图片（非配件/武器/核心时为空，显示占位色块）</summary>
            public Sprite icon;

            /// <summary>图标占位色（没有图时用）</summary>
            public Color iconColor = Color.white;

            /// <summary>卡片档次：决定底色（普通白 / 稀有绿 / 史诗紫 / 核心主题底）</summary>
            public CardTier tier = CardTier.Normal;

            /// <summary>核心主题：frost / fire / electric / poison / arcane</summary>
            public string theme;

            public Action apply;
        }

        private PlayerController player;

        private GameObject overlay;
        private Text titleText;
        private Text summaryText;
        private Text hintText;
        private int openedAtFrame = -1;
        private float openedAtUnscaledTime;

        private readonly Text[] optionTitles = new Text[3];

        private readonly Text[] optionComments = new Text[3];

        private readonly Text[] optionEffects = new Text[3];

        private readonly Image[] optionIcons = new Image[3];

        private readonly Image[] cardBgs = new Image[3];

        private readonly CanvasGroup[] cardGroups = new CanvasGroup[3];

        private readonly RectTransform[] cardRects = new RectTransform[3];

        private readonly Image[] cardBacks = new Image[3];
        private readonly Image[] cardFaces = new Image[3];
        private readonly CanvasGroup[] cardContents = new CanvasGroup[3];

        private readonly List<Option> current = new List<Option>(3);

        private int pendingLevelUps;
        private bool open;
        private int stuckFrames;

        private static TalentPanel Current;

        /// <summary>升级面板是否正在显示（给暂停菜单判断用）。</summary>
        public static bool IsOpen => Current != null && Current.open;

        // ════════════════════════════════════════════════════
        //  构建
        // ════════════════════════════════════════════════════

        public static TalentPanel Create(Transform parent, PlayerController player)
        {
            var go = new GameObject("[TalentPanel]");
            go.transform.SetParent(parent, false);

            var panel = go.AddComponent<TalentPanel>();
            Current = panel;
            panel.player = player;
            panel.BuildUI();

            return panel;
        }

        private void BuildUI()
        {
            var canvasGo = new GameObject("TalentCanvas");
            canvasGo.transform.SetParent(transform, false);

            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);   // 横屏：和实际画面一致
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            var root = canvasGo.transform;

            // 遮罩 + 所有文字都挂在这一个节点下面。
            // 只把文字挂到 Canvas 根上的话，SetActive(false) 只会关掉背景，
            // 文字会一直飘在画面上 —— 这种"关不掉的 UI"排查起来最费时间。
            var bgGo = new GameObject("Overlay");
            bgGo.transform.SetParent(root, false);

            var bg = bgGo.AddComponent<Image>();
            bg.sprite = SpriteFactory.Square;
            bg.color = new Color(0.04f, 0.06f, 0.12f, 0.86f);

            var bgRt = bg.rectTransform;
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;

            overlay = bgGo;

            var safeRt = UiFlatKit.CreateRect(overlay.transform, "SafeArea");
            UiFlatKit.Stretch(safeRt);
            safeRt.gameObject.AddComponent<SafeAreaFitter>();

            titleText = CreateText(safeRt, "TitleText", "升级 · 选择一项", 48, TextAnchor.MiddleCenter,
                new Vector2(0f, 0.885f), new Vector2(1f, 0.96f),
                new Vector2(40f, 0f), new Vector2(-40f, 0f), new Color(0.70f, 0.92f, 1f));

            // ══ 三张竖卡「从左到右」并排 ══
            // 卡片装入等比防裁切容器（UiFitBox），保证 20:9 / 小屏 / 窄窗都不会裁掉边缘
            var cardsArea = UiFlatKit.CreateRect(safeRt, "CardsArea");
            cardsArea.anchorMin = new Vector2(0f, 0.14f);
            cardsArea.anchorMax = new Vector2(1f, 0.88f);
            cardsArea.offsetMin = Vector2.zero;
            cardsArea.offsetMax = Vector2.zero;

            var cardsContainer = UiFlatKit.CreateRect(cardsArea, "CardsContainer");
            cardsContainer.anchorMin = new Vector2(0.5f, 0.5f);
            cardsContainer.anchorMax = new Vector2(0.5f, 0.5f);
            cardsContainer.pivot = new Vector2(0.5f, 0.5f);
            cardsContainer.sizeDelta = new Vector2(1460f, 680f);
            cardsContainer.anchoredPosition = Vector2.zero;
            UiFitBox.Attach(cardsContainer, 1460f, 680f, 24f, 12f);

            const float cardW = 430f;
            const float cardH = 660f;
            const float gap = 70f;

            for (int i = 0; i < 3; i++)
            {
                float offsetX = (i - 1) * (cardW + gap);

                BuildCard(cardsContainer, i, cardW, cardH, offsetX);
            }

            summaryText = CreateText(safeRt, "SummaryText", "", 26, TextAnchor.MiddleCenter,
                new Vector2(0f, 0.075f), new Vector2(1f, 0.135f),
                new Vector2(20f, 0f), new Vector2(-20f, 0f), new Color(0.8f, 0.9f, 1f, 0.65f));

            hintText = CreateText(safeRt, "HintText", "点击卡片 或 按 1 / 2 / 3 选择", 30, TextAnchor.MiddleCenter,
                new Vector2(0f, 0.015f), new Vector2(1f, 0.065f),
                new Vector2(20f, 0f), new Vector2(-20f, 0f), new Color(1f, 1f, 1f, 0.55f));

            overlay.SetActive(false);
        }

        /// <summary>
        /// 构建一张竖卡（横向排布的第 index 张）。
        ///
        /// 卡片内部布局（相对卡片高度）：
        ///   名字   0.84 – 0.99   多行居中，长名字会换行
        ///   图片   固定 96×96，锚在 0.70 处
        ///   注释   0.50 – 0.64   小字灰（可空）
        ///   效果   0.02 – 0.50   彩色，允许换行
        /// </summary>
        private void BuildCard(Transform parent, int index, float width, float height, float offsetX)
        {
            // 卡片底板（同时作为点击热区，支持鼠标点击与触屏点击）
            var cardGo = new GameObject($"Card{index + 1}");
            cardGo.transform.SetParent(parent, false);

            var cardBg = cardGo.AddComponent<Image>();
            cardBg.sprite = SpriteFactory.Square;
            cardBg.color = new Color(1f, 1f, 1f, 0.05f);
            cardBg.raycastTarget = true;

            var btn = cardGo.AddComponent<Button>();
            btn.targetGraphic = cardBg;
            btn.transition = Selectable.Transition.None;
            int captured = index;
            btn.onClick.AddListener(() => OnCardClicked(captured));

            UiCardHoverHighlight.Attach(cardGo, UiFlatKit.AccentBlue, 3f);

            var cardRt = cardBg.rectTransform;
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.pivot = new Vector2(0.5f, 0.5f);
            cardRt.sizeDelta = new Vector2(width, height);
            cardRt.anchoredPosition = new Vector2(offsetX, 0f);

            cardBgs[index] = cardBg;

            var group = cardGo.AddComponent<CanvasGroup>();
            cardGroups[index] = group;
            cardRects[index] = cardRt;

            // 卡背 / 卡面 / 中间蒙版 / 文字层
            cardBacks[index] = CreateFullImage(cardGo.transform, "Back", UICardStyle.BackSprite());
            cardFaces[index] = CreateFullImage(cardGo.transform, "Face", null);
            cardFaces[index].gameObject.SetActive(false);

            var maskGo = new GameObject("Mask");
            maskGo.transform.SetParent(cardGo.transform, false);

            var mask = maskGo.AddComponent<Image>();
            mask.sprite = SpriteFactory.Square;
            mask.color = new Color(0.02f, 0.04f, 0.09f, 0.84f);
            mask.raycastTarget = false;

            var maskRt = mask.rectTransform;
            maskRt.anchorMin = new Vector2(0.05f, 0.03f);
            maskRt.anchorMax = new Vector2(0.95f, 0.95f);
            maskRt.offsetMin = Vector2.zero;
            maskRt.offsetMax = Vector2.zero;

            var contentGo = new GameObject("Content");
            contentGo.transform.SetParent(cardGo.transform, false);

            var contentGroup = contentGo.AddComponent<CanvasGroup>();
            cardContents[index] = contentGroup;

            var contentRt = contentGo.AddComponent<RectTransform>();
            contentRt.anchorMin = Vector2.zero;
            contentRt.anchorMax = Vector2.one;
            contentRt.offsetMin = Vector2.zero;
            contentRt.offsetMax = Vector2.zero;

            // 蒙版挂到文字层下面：卡背阶段整层 alpha=0，卡背上就不会压着一块深色板
            maskGo.transform.SetParent(contentGo.transform, false);

            var card = contentGo.transform;

            // 名字（多行居中：分支名 + 层数可能较长）
            optionTitles[index] = CreateText(card, "Title", "", 26, TextAnchor.MiddleCenter,
                new Vector2(0.05f, 0.835f), new Vector2(0.95f, 0.99f),
                Vector2.zero, Vector2.zero, Color.white);

            // 图片空间（固定 96×96）
            optionIcons[index] = CreateIcon(card, "Icon", 0.70f, 120f);

            // 注释
            optionComments[index] = CreateText(card, "Comment", "", 21, TextAnchor.MiddleCenter,
                new Vector2(0.06f, 0.50f), new Vector2(0.94f, 0.62f),
                Vector2.zero, Vector2.zero, new Color(0.75f, 0.80f, 0.88f, 0.9f));

            // 效果
            optionEffects[index] = CreateText(card, "Effect", "", 21, TextAnchor.UpperCenter,
                new Vector2(0.06f, 0.02f), new Vector2(0.94f, 0.49f),
                Vector2.zero, Vector2.zero, new Color(0.72f, 0.88f, 1f));

            // 卡片里的文字必须换行。
            // CreateText 默认用 Overflow（不换行），那是给 HUD 单行标签用的；
            // 节点说明经常二十多个字，不换行会直接横着冲出卡片边框。
            EnableWrap(optionTitles[index]);
            EnableWrap(optionComments[index]);
            EnableWrap(optionEffects[index]);
        }

        private static Image CreateFullImage(Transform parent, string name, Sprite sprite)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);

            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.raycastTarget = false;
            img.preserveAspect = false;

            var rt = img.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            return img;
        }

        private static void EnableWrap(Text text)
        {
            if (text == null) return;

            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
        }

        /// <summary>卡片里的图标位：锚在卡片中心，固定正方形</summary>
        private static Image CreateIcon(Transform parent, string name, float centerY, float sizePx)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);

            var image = go.AddComponent<Image>();

            image.sprite = SpriteFactory.Diamond;
            image.preserveAspect = true;
            image.raycastTarget = false;
            image.color = new Color(1f, 1f, 1f, 0f);

            var rt = image.rectTransform;

            rt.anchorMin = new Vector2(0.5f, centerY);
            rt.anchorMax = new Vector2(0.5f, centerY);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(sizePx, sizePx);
            rt.anchoredPosition = Vector2.zero;

            return image;
        }

        private static Text CreateText(
            Transform parent, string name, string content, int size, TextAnchor anchor,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);

            var text = go.AddComponent<Text>();
            text.text = content;
            text.font = UiFonts.Default;
            text.fontSize = size;
            text.alignment = anchor;
            text.color = color;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;

            var rt = text.rectTransform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;

            return text;
        }

        // ════════════════════════════════════════════════════
        //  事件
        // ════════════════════════════════════════════════════

        private void OnEnable()
        {
            GameEvents.LevelUp += OnLevelUp;
        }

        private void OnDisable()
        {
            GameEvents.LevelUp -= OnLevelUp;

            // 万一面板还在显示时被销毁，必须恢复时间，否则整局卡死
            if (open) RestoreTimeScale();
            else UiModalStack.Pop(this);
        }

        private void OnDestroy()
        {
            if (open) RestoreTimeScale();
            else UiModalStack.Pop(this);

            if (Current == this) Current = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetStatic()
        {
            BossRewardBoost = false;
            bossChoicesLeft = 0;
        }

        private void OnLevelUp(int newLevel, float intoLevel, float xpToNext)
        {
            pendingLevelUps++;

            // 训练场里不自动弹：升级次数先攒着，按 H 手动打开
            if (TrainingGround.SuppressAutoLevelUp) return;

            if (!open) ShowNext();
        }

        /// <summary>手动打开一次三选一（训练场调试用）。</summary>
        /// <summary>额外塞一次三选一（BOSS 掉落用），不受等级限制。</summary>
        /// <summary>BOSS 掉落：武器权重更高、更容易出高稀有度。</summary>
        public static void GrantBossChoice()
        {
            BossRewardBoost = true;
            bossChoicesLeft++;

            GrantBonusChoice();
        }

        public static void GrantBonusChoice()
        {
            if (Current == null) return;

            Current.pendingLevelUps++;

            if (!Current.open) Current.ShowNext();
        }

        public static void OpenManually()
        {
            if (Current != null) Current.ShowNext();
        }

        // ════════════════════════════════════════════════════
        //  显示
        // ════════════════════════════════════════════════════

        private void ShowNext()
        {
            if (pendingLevelUps <= 0) return;

            pendingLevelUps--;
            drawGeneration++;

            try
            {
                BuildCandidates();
            }
            catch (System.Exception ex)
            {
                // 候选构建异常（数据表空、引用丢失）时不能把队列卡在这里：
                // 记日志、发一个兜底奖励、然后继续下一张。
                Debug.LogError("[奖励] 构建候选失败，跳过本次：" + ex);

                ApplyFallback(0);

                if (pendingLevelUps > 0) ShowNext();
                else RelicPanel.TryShowPending();

                return;
            }

            if (current.Count == 0)
            {
                ShowFallback();
                return;
            }

            titleText.text = startingCorePick ? "选择起始核心" : "升级 · 选择一项";

            for (int i = 0; i < 3; i++)
            {
                bool has = i < current.Count;

                if (cardBgs[i] != null)
                {
                    cardBgs[i].color = has
                        ? new Color(1f, 1f, 1f, 0.07f)
                        : new Color(1f, 1f, 1f, 0.02f);
                }

                if (!has)
                {
                    if (optionTitles[i] != null) optionTitles[i].text = "";
                    if (optionComments[i] != null) optionComments[i].text = "";
                    if (optionEffects[i] != null) optionEffects[i].text = "";

                    HideOptionIcon(i);
                    continue;
                }

                var option = current[i];

                ApplyCardLook(i, option);

                // ① 名字
                if (optionTitles[i] != null)
                {
                    optionTitles[i].text = $"<color=#8fe0ff>{i + 1}</color>   {option.title}";
                }

                // ② 图片（由 RefreshOptionIcon 处理）

                // ③ 注释（可空）
                if (optionComments[i] != null)
                {
                    optionComments[i].text = string.IsNullOrEmpty(option.comment) ? "" : option.comment;
                }

                // ④ 效果
                if (optionEffects[i] != null) optionEffects[i].text = option.effect;

                RefreshOptionIcon(i, option);
            }

            if (summaryText != null) summaryText.text = BuildSummary();

            OpenPanel();

            PlayIntro();
        }

        /// <summary>卡片底色 / 描边 / 文字配色，按 Option 的档次走。</summary>
        private void ApplyCardLook(int i, Option option)
        {
            CardTier tier = option != null ? option.tier : CardTier.Normal;
            string theme = option != null ? option.theme : null;

            if (cardBgs[i] != null)
            {
                cardBgs[i].sprite = SpriteFactory.Square;
                cardBgs[i].color = new Color(0f, 0f, 0f, 0f);
            }

            // 卡背也用这张卡自己的牌面：同一套花纹、压暗一档，
            // 翻面时是"同一张牌转过来"，而不是换了一张图。
            if (cardBacks[i] != null)
            {
                cardBacks[i].sprite = UICardStyle.BackSpriteFor(tier, theme);
                cardBacks[i].color = Color.white;
            }

            if (cardFaces[i] != null)
            {
                cardFaces[i].sprite = UICardStyle.FaceSprite(tier, theme);
                cardFaces[i].color = Color.white;
            }

            Color title = UICardStyle.TitleColor(tier);
            Color body = UICardStyle.BodyColor(tier);

            if (optionTitles[i] != null) optionTitles[i].color = title;
            if (optionComments[i] != null) optionComments[i].color = body;
            if (optionEffects[i] != null) optionEffects[i].color = body;
        }

        /// <summary>三张卡依次弹出 + 像素粒子。</summary>
        private void PlayIntro()
        {
            for (int i = 0; i < 3; i++)
            {
                if (cardRects[i] == null) continue;

                var flip = cardRects[i].GetComponent<CardFlipFx>();

                if (flip == null) flip = cardRects[i].gameObject.AddComponent<CardFlipFx>();

                flip.Setup(cardBacks[i], cardFaces[i], cardContents[i], cardGroups[i]);
                flip.Play(i * 0.045f);
            }
        }

        private string BuildSummary()
        {
            var talents = Talents;

            string talentPart = talents != null ? talents.Summary : "";

            var weapons = WeaponController.Instance;

            string weaponPart = weapons != null ? weapons.Describe() : "";

            if (string.IsNullOrEmpty(talentPart)) return weaponPart;

            if (string.IsNullOrEmpty(weaponPart)) return talentPart;

            return talentPart + "    |    " + weaponPart;
        }

        private void ShowFallback()
        {
            for (int i = 0; i < 3; i++)
            {
                ApplyCardLook(i, null);

                if (cardBacks[i] != null) cardBacks[i].gameObject.SetActive(false);
                if (cardFaces[i] != null) cardFaces[i].gameObject.SetActive(true);
                if (cardContents[i] != null) cardContents[i].alpha = 1f;
                if (cardGroups[i] != null) cardGroups[i].alpha = 1f;

                if (optionTitles[i] != null) optionTitles[i].text = "";
                if (optionComments[i] != null) optionComments[i].text = "";
                if (optionEffects[i] != null) optionEffects[i].text = "";

                HideOptionIcon(i);
            }

            titleText.text = "天赋已点满 · 通用强化";

            current.Clear();

            if (optionTitles[0] != null)
            {
                optionTitles[0].text = "1.   最大生命 +10%";
                optionTitles[1].text = "2.   攻击力 +8%";
                optionTitles[2].text = "3.   回复 25% 生命";
            }

            if (summaryText != null) summaryText.text = BuildSummary();

            OpenPanel();
        }

        private TalentState Talents => player != null ? player.Talents : TalentState.Current;

        /// <summary>这一屏是不是「选起始核心」</summary>
        private bool startingCorePick;

        /// <summary>抽签代际编号：用于识别同步模态回调是否已经切到了下一轮面板。</summary>
        private int drawGeneration;

        // ════════════════════════════════════════════════════
        //  抽签
        // ════════════════════════════════════════════════════

        /// <summary>BOSS 奖励：武器权重更高、稀有度更好。</summary>
        public static bool BossRewardBoost;

        private static int bossChoicesLeft;

        /// <summary>
        /// 三选一的类别权重：核心 40 / 武器 25 / 配件 35。
        /// 等级越高，高稀有度出现的概率越高；BOSS 奖励时武器权重上调。
        /// </summary>
        private static void CategoryWeights(out float core, out float weapon, out float part)
        {
            core = 40f;
            weapon = 25f;
            part = 35f;

            if (BossRewardBoost)
            {
                // 打 BOSS 的奖励更偏向武器，但核心不低于 30%
                core = 30f;
                weapon = 40f;
                part = 30f;
            }
        }

        /// <summary>稀有度随等级放大：等级越高，稀有越容易出。</summary>
        private static float RarityFactor(CardTier tier, int level)
        {
            float t = Mathf.Clamp01((level - 1) / 24f);

            float factor;

            switch (tier)
            {
                case CardTier.Legendary: factor = Mathf.Lerp(0.25f, 1.6f, t); break;
                case CardTier.Epic: factor = Mathf.Lerp(0.6f, 1.8f, t); break;
                case CardTier.Rare: factor = Mathf.Lerp(0.9f, 1.6f, t); break;
                default: factor = Mathf.Lerp(1.4f, 1.0f, t); break;
            }

            if (BossRewardBoost) factor *= (tier != CardTier.Core && tier >= CardTier.Epic) ? 1.6f : 1.15f;

            return Mathf.Max(0.05f, factor);
        }

        private void BuildCandidates()
        {
            current.Clear();

            startingCorePick = false;

            var talentsNow = Talents;

            // ══ 开局第一次升级：先选一个起始核心 ══
            //  玩家开局不带核心（见 PlayerController.Build），
            //  所以这里必须先把「选流派」这一步做掉，
            //  否则会掉进"没有核心 → 天赋池为空 → 只能给武器/配件"的死循环。
            if (talentsNow == null || talentsNow.Trees.Count == 0)
            {
                BuildStarterCores(current);

                startingCorePick = current.Count > 0;

                if (startingCorePick) return;
            }

            // 天赋池（同时也是武器候选的补充来源）
            var talentPool = new List<Option>(8);
            var talentWeights = new List<float>(8);

            // 武器池（只放「新武器」，用于保底）
            var newWeaponPool = new List<Option>(4);
            var newWeaponWeights = new List<float>(4);

            // 已有武器的升级候选（同样算"武器"类别）
            var weaponUpgradeOptions = new List<Option>(8);

            // 全池（天赋 + 新武器 + 武器升级）
            var allPool = new List<Option>(12);
            var allWeights = new List<float>(12);

            // ── 天赋 ──
            var talents = Talents;

            if (talents != null)
            {
                var nodes = talents.PickableNodes();

                if (nodes != null)
                {
                    for (int i = 0; i < nodes.Count; i++)
                    {
                        var option = MakeTalentOption(nodes[i]);

                        float weight = RarityWeight(nodes[i]);

                        talentPool.Add(option);
                        talentWeights.Add(weight);

                        allPool.Add(option);
                        allWeights.Add(weight);
                    }
                }
            }

            // ── 武器配件 ──
            // 大纲第 3 节：配件从升级三选一奖励获取。
            // 只在「确实有武器能装下」时才进池 —— 否则选了会被拒绝，
            // 玩家会以为是系统坏了。
            var partCatalog = GameBootstrap.Instance != null ? GameBootstrap.Instance.WeaponParts : null;

            var weaponCtl = WeaponController.Instance;

            var partOptions = new List<Option>(16);

            if (partCatalog != null && weaponCtl != null)
            {
                for (int i = 0; i < partCatalog.Length; i++)
                {
                    var part = partCatalog[i];

                    if (part == null) continue;

                    if (!weaponCtl.CanAcquire(part)) continue;

                    var option = MakePartOption(part);

                    partOptions.Add(option);

                    allPool.Add(option);
                    allWeights.Add(1.2f);
                }
            }

            if (GameBootstrap.Instance != null && GameBootstrap.Instance.Config != null
                && GameBootstrap.Instance.Config.logStatus)
            {
                Debug.Log($"[配件] 三选一候选池：可用配件 {partOptions.Count} 个" +
                          $"（武器池共有 {partCatalog?.Length ?? 0} 个）");
            }

            // ── 新核心（文档第 8 节：第 2/3 个奖励可能是「新核心」）──
            var newCore = MakeNewCoreOption(talents);

            if (newCore != null)
            {
                // 【关键修复】之前只塞进 allPool（兜底混合池），
                // 而"核心"这一类抽的是 talentPool —— 所以新核心几乎永远抽不到。
                // 现在同时进两个池，并给较高权重。
                const float newCoreWeight = 2.6f;

                talentPool.Add(newCore);
                talentWeights.Add(newCoreWeight);

                allPool.Add(newCore);
                allWeights.Add(newCoreWeight);
            }

            // ── 武器 ──
            var weapons = WeaponController.Instance;
            var catalog = GameBootstrap.Instance != null ? GameBootstrap.Instance.WeaponTypes : null;

            if (weapons != null && catalog != null)
            {
                for (int i = 0; i < catalog.Length; i++)
                {
                    var weapon = catalog[i];

                    if (weapon == null) continue;

                    if (!weapons.Has(weapon))
                    {
                        // 武器槽满了也允许出现「新武器」，
                        // 只是权重压到 0.35 —— 选中后会弹四选一的替换面板。
                        bool full = !weapons.HasFreeSlot;

                        float weight = full ? 0.35f : 1.3f;

                        var option = MakeNewWeaponOption(weapon);

                        newWeaponPool.Add(option);
                        newWeaponWeights.Add(weight);

                        allPool.Add(option);
                        allWeights.Add(weight);
                    }
                    else if (weapons.CanLevelUp(weapon))
                    {
                        var up = MakeWeaponUpgradeOption(weapon, weapons.GetLevel(weapon));

                        weaponUpgradeOptions.Add(up);

                        allPool.Add(up);
                        allWeights.Add(1.1f);
                    }
                }
            }

            // ══ 三个候选：按类别权重抽（核心 40 / 武器 25 / 配件 35）══
            //  不再"第一格固定天赋、第三格固定配件"，
            //  每格独立按权重决定类别，同级稀有度随玩家等级提高。
            int level = PlayerController.Instance != null ? PlayerController.Instance.Level : 1;

            CategoryWeights(out float wCore, out float wWeapon, out float wPart);

            // 核心还没装满 3 个时，再把核心权重往上抬一点（否则后期全是武器/配件）
            var tn = Talents;

            if (tn != null && tn.Trees.Count < TalentState.MaxCores)
            {
                wCore *= 1.6f;
            }

            // 【奖励概率】把本次实际权重打到日志里，方便调参
            if (GameBootstrap.Instance != null && GameBootstrap.Instance.Config != null
                && GameBootstrap.Instance.Config.logStatus)
            {
                float totalW = Mathf.Max(0.001f, wCore + wWeapon + wPart);

                Debug.Log($"[奖励概率] 核心 {wCore / totalW:P0}｜武器 {wWeapon / totalW:P0}｜配件 {wPart / totalW:P0}"
                          + $"　池：核心节点 {talentPool.Count} / 新武器 {newWeaponPool.Count} / 武器升级 {weaponUpgradeOptions.Count} / 配件 {partOptions.Count}"
                          + $"　已装核心 {tn?.Trees.Count ?? 0}/{TalentState.MaxCores}");
            }

            var weaponPool = new List<Option>(8);
            var weaponWeights = new List<float>(8);

            for (int i = 0; i < newWeaponPool.Count; i++)
            {
                weaponPool.Add(newWeaponPool[i]);
                weaponWeights.Add(newWeaponWeights[i] * RarityFactor(newWeaponPool[i].tier, level));
            }

            for (int i = 0; i < weaponUpgradeOptions.Count; i++)
            {
                weaponPool.Add(weaponUpgradeOptions[i]);
                weaponWeights.Add(1.1f * RarityFactor(weaponUpgradeOptions[i].tier, level));
            }

            for (int slot = 0; slot < 3; slot++)
            {
                float total = wCore + wWeapon + wPart;
                float roll = UnityEngine.Random.value * total;

                bool TryCategory(string name, out List<Option> pool, out List<float> weights)
                {
                    pool = null;
                    weights = null;

                    switch (name)
                    {
                        case "core":
                            pool = talentPool;
                            weights = talentWeights;
                            break;
                        case "weapon":
                            pool = weaponPool;
                            weights = weaponWeights;
                            break;
                        default:
                            pool = partOptions;
                            weights = null;
                            break;
                    }

                    return pool != null && pool.Count > 0;
                }

                string pick = roll < wCore ? "core" : roll < wCore + wWeapon ? "weapon" : "part";

                if (!TryCategory(pick, out var pool0, out var weights0))
                {
                    // 该类别没货就顺延到其它类别
                    if (pick != "core" && TryCategory("core", out pool0, out weights0)) pick = "core";
                    else if (pick != "weapon" && TryCategory("weapon", out pool0, out weights0)) pick = "weapon";
                    else if (pick != "part" && TryCategory("part", out pool0, out weights0)) pick = "part";
                }

                if (pool0 == null || pool0.Count == 0) continue;

                if (weights0 == null)
                {
                    // 配件：按稀有度加权
                    weights0 = new List<float>(pool0.Count);

                    for (int i = 0; i < pool0.Count; i++)
                    {
                        weights0.Add(RarityFactor(pool0[i].tier, level));
                    }
                }

                DrawWeighted(pool0, weights0, 1, current);
            }

            // 兜底：候选不足 3 个时用混合池补齐
            if (current.Count < 3 && allPool.Count > 0)
            {
                RemoveDrawn(allPool, allWeights, current);
                DrawWeighted(allPool, allWeights, 3 - current.Count, current);
            }

            // BOSS 奖励用掉一次
            if (BossRewardBoost)
            {
                bossChoicesLeft--;

                if (bossChoicesLeft <= 0) BossRewardBoost = false;
            }
        }

        /// <summary>当前所有武器上一共装了几个配件</summary>
        private static int CountEquippedParts()
        {
            var ctl = WeaponController.Instance;

            if (ctl == null) return 0;

            int sum = 0;

            for (int i = 0; i < ctl.Weapons.Count; i++)
            {
                if (ctl.Weapons[i] != null) sum += ctl.Weapons[i].PartCount;
            }

            return sum;
        }

        private static bool HasPartOption(List<Option> list)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] != null && list[i].isPart) return true;
            }

            return false;
        }

        /// <summary>当前候选里是否已经包含给定池中的某一项</summary>
        private static bool ContainsAny(List<Option> current, List<Option> pool)
        {
            for (int i = 0; i < pool.Count; i++)
            {
                if (pool[i] != null && current.Contains(pool[i])) return true;
            }

            return false;
        }

        /// <summary>把已经抽中的候选从池子里去掉（避免同一项出现两次）</summary>
        private static void RemoveDrawn(List<Option> pool, List<float> weights, List<Option> drawn)
        {
            for (int i = 0; i < drawn.Count; i++)
            {
                int index = pool.IndexOf(drawn[i]);

                if (index < 0) continue;

                pool.RemoveAt(index);
                weights.RemoveAt(index);
            }
        }

        /// <summary>按权重抽 count 个，抽中的会从池里移除（不重复）</summary>
        private static void DrawWeighted(
            List<Option> pool, List<float> weights, int count, List<Option> into)
        {
            for (int pick = 0; pick < count; pick++)
            {
                if (pool.Count == 0) return;

                float total = 0f;

                for (int i = 0; i < weights.Count; i++) total += weights[i];

                if (total <= 0f) return;

                float roll = UnityEngine.Random.value * total;

                int chosen = pool.Count - 1;

                for (int i = 0; i < pool.Count; i++)
                {
                    if (roll < weights[i])
                    {
                        chosen = i;
                        break;
                    }

                    roll -= weights[i];
                }

                into.Add(pool[chosen]);

                pool.RemoveAt(chosen);
                weights.RemoveAt(chosen);
            }
        }

        /// <summary>
        /// 显示某一项的图片。
        ///
        /// 三档：
        ///   ① 有真图 → 原色
        ///   ② 没图   → 程序化菱形 + 对应配色（配件按稀有度，核心按元素色）
        ///   ③ 空位   → 完全透明
        ///
        /// 天赋节点没有自己的图，统一用所属核心的图 ——
        /// 玩家看到"这张卡的图就是这条路线的门面"，比每级换图更清楚。
        /// </summary>
        private void RefreshOptionIcon(int index, Option option)
        {
            var image = optionIcons[index];

            if (image == null) return;

            bool has = false;

            if (option != null && option.icon != null)
            {
                image.sprite = option.icon;
                image.color = Color.white;
                has = true;
            }

            if (!has)
            {
                image.sprite = SpriteFactory.Diamond;
                image.color = option != null ? option.iconColor : new Color(1f, 1f, 1f, 0f);
            }
        }

        private void HideOptionIcon(int index)
        {
            var image = optionIcons[index];

            if (image != null) image.color = new Color(1f, 1f, 1f, 0f);
        }


        /// <summary>
        /// 生成「武器配件」候选。
        ///
        /// 显示时会带上「装到哪把武器上」——
        /// 配件是绑武器的，不写清楚玩家不知道自己在给谁升级。
        /// </summary>
        private Option MakePartOption(WeaponPartConfig part)
        {
            var ctl = WeaponController.Instance;

            var receivers = ctl != null ? ctl.FindReceivers(part) : null;

            int requesterCount = receivers != null ? receivers.Count : 0;

            var receiver = requesterCount > 0 ? receivers[0] : null;

            string target = receiver != null && receiver.Source != null
                ? receiver.Source.displayName
                : "武器";

            string typeTag = part.anyWeapon ? "通用" : part.weaponType.ToString();

            string color = part.rarity == ShopRarity.Legendary ? "#ffb340"
                : part.rarity == ShopRarity.Epic ? "#c08aff"
                : part.rarity == ShopRarity.Rare ? "#8ad0ff"
                : "#cccccc";

            return new Option
            {
                title = $"<color={color}>配件</color> · {part.displayName}",
                comment = requesterCount > 1
                    ? $"[{typeTag}] 可选择装到 {requesterCount} 把武器之一"
                    : $"[{typeTag}] 装到 {target}（{receiver?.PartCount ?? 0}/{WeaponRuntime.MaxParts}）",
                effect = part.BuildEffectText(),
                isPart = true,
                opensModal = true,
                icon = part.icon,
                iconColor = RarityColor(part.rarity),
                tier = UICardStyle.FromShop(part.rarity),
                apply = () => AcquirePart(part),
            };
        }

        private static Color RarityColor(ShopRarity rarity)
        {
            switch (rarity)
            {
                case ShopRarity.Rare: return new Color(0.55f, 0.82f, 1f, 1f);
                case ShopRarity.Epic: return new Color(0.76f, 0.55f, 1f, 1f);
                case ShopRarity.Legendary: return new Color(1f, 0.72f, 0.25f, 1f);
                default: return new Color(0.80f, 0.80f, 0.80f, 1f);
            }
        }

        /// <summary>
        /// 获得一件配件：只有一把武器能装就直接装，多把则弹窗让玩家选。
        /// </summary>
        private static void AcquirePart(WeaponPartConfig part)
        {
            var ctl = WeaponController.Instance;

            if (ctl == null) return;

            var receivers = ctl.FindReceivers(part);

            var self = Current;

            if (receivers == null || receivers.Count == 0)
            {
                if (self != null) self.ContinueAfterModal();
                return;
            }

            PartAssignPanel.Request(part, receivers, weapon =>
            {
                if (weapon != null)
                {
                    WeaponController.Instance?.AddPart(weapon, part);
                    if (self != null) self.ContinueAfterModal();
                }
                else
                {
                    // 玩家按 Esc 取消分配：回到当前三选一，不白吞升级次数
                    if (self != null) self.ReopenCurrentChoice();
                }
            });
        }

        /// <summary>
        /// 生成「新核心」候选：还没装备的核心树。
        ///
        /// 文档第 8 节：第 2、3 个奖励可能是新核心；
        /// 「若全部核心已装备，第二、第三不再出现新核心」——
        /// 所以这里只在「有未装备的核心」时返回非 null。
        /// </summary>
        private Option MakeNewCoreOption(TalentState talents)
        {
            if (talents == null) return null;

            // 核心上限 3：没满就一直可能刷出"新核心"
            if (talents.Trees.Count >= TalentState.MaxCores) return null;

            var boot = GameBootstrap.Instance;

            if (boot == null) return null;

            // 收集所有尚未拥有的核心后等权随机抽一个，确保雷电核心等所有 4 个核心均可作为第 2/3 核心出现
            var available = new List<(TalentTreeConfig tree, string desc)>(4);

            if (!talents.HasCore(TalentCore.Fire) && boot.FireTalentTree != null)
            {
                available.Add((boot.FireTalentTree, "解锁后可用升级点数投入放热反应天赋"));
            }

            if (!talents.HasCore(TalentCore.Frost) && boot.TalentTree != null)
            {
                available.Add((boot.TalentTree, "解锁后可用升级点数投入零信任天赋"));
            }

            if (!talents.HasCore(TalentCore.Poison) && boot.PoisonTalentTree != null)
            {
                available.Add((boot.PoisonTalentTree, "解锁后可用升级点数投入病理扩散天赋"));
            }

            if (!talents.HasCore(TalentCore.Electric) && boot.ElectricTalentTree != null)
            {
                available.Add((boot.ElectricTalentTree, "解锁后可用升级点数投入电离链式天赋"));
            }

            if (available.Count == 0) return null;

            var pick = available[UnityEngine.Random.Range(0, available.Count)];

            return MakeCoreOption(pick.tree, pick.desc);
        }

        /// <summary>
        /// 把一个核心做成候选卡片。
        /// 卡片：核心名（院系·核心名）→ 图片 → 效果（四条分支 + 节点数）。
        /// </summary>
        private Option MakeCoreOption(TalentTreeConfig tree, string effect)
        {
            if (tree == null) return null;

            string branches = BranchListOf(tree);

            return new Option
            {
                title = $"<color=#ffd479>核心</color> · {tree.FullCoreName}",
                comment = $"{(tree.nodes != null ? tree.nodes.Length : 0)} 节点",
                effect = string.IsNullOrEmpty(branches)
                    ? effect
                    : $"<size=22><color=#6f96b0>{branches}</color></size>\n{effect}",
                icon = CoreEmblem(tree.coreType) ?? tree.icon,
                iconColor = CoreColor(tree),
                tier = CardTier.Core,
                theme = UICardStyle.ThemeOf(tree.coreType.ToString(), ElementTypeOf(tree.coreType)),
                apply = () =>
                {
                    if (Talents != null) Talents.AddTree(tree);
                },
            };
        }

        /// <summary>「协议铺设 / 静默封锁 / 蜜罐减速 / 破冰反制」</summary>
        private static string BranchListOf(TalentTreeConfig tree)
        {
            if (tree?.nodes == null) return "";

            var names = new List<string>(4);

            for (int b = 0; b < 4; b++)
            {
                foreach (var n in tree.nodes)
                {
                    if (n == null || n.branchIndex != b || n.tier != 1) continue;

                    if (!string.IsNullOrEmpty(n.branchName)) names.Add(n.branchName);

                    break;
                }
            }

            return string.Join(" / ", names);
        }

        /// <summary>
        /// 开局第一次升级：从所有核心中抽 3 个让玩家选第一个核心。
        ///
        /// 【为什么不能只给 1 个】
        ///  第一个核心决定整局流派，直接送就失去"选流派"的乐趣。
        /// 【为什么只给 3 个而不是 4 个】
        ///  三选一就 3 张卡；抽 3 个既能保证有得选，
        ///  又让没抽到的那个变成后面的「新核心」惊喜。
        /// </summary>
        private void BuildStarterCores(List<Option> into)
        {
            var boot = GameBootstrap.Instance;

            if (boot == null) return;

            var pool = new List<TalentTreeConfig>(4);

            if (boot.TalentTree != null) pool.Add(boot.TalentTree);
            if (boot.FireTalentTree != null) pool.Add(boot.FireTalentTree);
            if (boot.PoisonTalentTree != null) pool.Add(boot.PoisonTalentTree);
            if (boot.ElectricTalentTree != null) pool.Add(boot.ElectricTalentTree);

            // 洗牌后取前 3 个
            for (int i = pool.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);

                (pool[i], pool[j]) = (pool[j], pool[i]);
            }

            int take = Mathf.Min(3, pool.Count);

            for (int i = 0; i < take; i++)
            {
                var option = MakeCoreOption(pool[i], "选择后即可投入该核心的天赋节点");

                if (option != null) into.Add(option);
            }
        }

        /// <summary>
        /// 生成「天赋节点」候选。
        ///
        /// 【展示结构】
        ///   ① 分支名（大字）+ 机制标签（小字）—— 一眼看出这条线玩什么
        ///   ② 分支名｜节点短名 —— 保留"这条线在干什么"的上下文
        ///   ③ 节点说明 + 下一级数值 —— 数值仍然直给，不被名字挡掉
        ///
        /// 分支名和机制标签只在每个分支的 1 级节点上存一份，
        /// 这里通过 TalentState.BranchTagOfNode 查找（见 TalentTreeConfig.BranchTagOf）。
        /// </summary>
        private Option MakeTalentOption(TalentNode node)
        {
            var talents = Talents;

            int rank = talents != null ? talents.GetRank(node) : 0;

            string dots = new string('●', rank) + new string('○', Mathf.Max(0, node.MaxRank - rank));

            var tree = talents != null ? talents.TreeOfNode(node) : null;

            string core = tree != null ? tree.FullCoreName : "";

            string branch = node.branchName;

            // 层数标记：没有节点名之后，靠它区分同一分支的 4 个节点
            string tier = TierMark(node.tier);

            // 名称：核心名-分支名 + 层数
            // 例：网安 · 零信任核心 - 静默封锁 Ⅲ
            string title = string.IsNullOrEmpty(core)
                ? $"{branch} {tier}"
                : $"<size=26><color=#8fa8c0>{core}</color></size>   <color=#9fd8ff>{branch}</color> {tier}   <size=26>{dots}</size>";

            // 效果：机制标签 + 说明 + 逐级数值 + 满级/下一级
            var sb = new System.Text.StringBuilder(240);

            string tag = talents != null ? talents.BranchTagOfNode(node) : "";

            if (!string.IsNullOrEmpty(tag))
            {
                sb.Append($"<size=20><color=#6f96b0>{tag}</color></size>\n");
            }

            sb.Append($"<size=22>{node.description}</size>");

            string table = RankTable(node, rank);

            if (!string.IsNullOrEmpty(table))
            {
                sb.Append($"\n<size=21>{table}</size>");
            }

            sb.Append('\n');

            if (rank >= node.MaxRank)
            {
                sb.Append($"<size=21><color=#ffd479>满级：{StripMaxPrefix(node.maxRankDescription)}</color></size>");
            }
            else
            {
                bool percent = IsPercentEffect(node.effect);
                int targetRank = Mathf.Min(node.MaxRank, rank + 2);

                sb.Append($"<size=21><color=#8fe0ff>升级后 Lv.{targetRank}：{FormatValue(node.ValueAt(targetRank), percent)}</color></size>");

                if (!string.IsNullOrEmpty(node.maxRankDescription))
                {
                    sb.Append($"\n<size=19><color=#c8a860>满级：{StripMaxPrefix(node.maxRankDescription)}</color></size>");
                }
            }

            return new Option
            {
                title = title,
                comment = "",
                effect = sb.ToString(),
                icon = tree != null ? (CoreEmblem(tree.coreType) ?? tree.icon) : null,
                iconColor = CoreColor(tree),
                tier = CardTier.Core,
                theme = tree != null ? UICardStyle.ThemeOf(tree.coreType.ToString(), ElementTypeOf(tree.coreType)) : null,
                // 一局时间不长，一次选择直接投 2 级（节点最多 2 级 → 一次点满）
                apply = () =>
                {
                    if (Talents == null) return;

                    Talents.InvestTwice(node);
                },
            };
        }

        /// <summary>
        /// 去掉满级说明里重复的「满级：」前缀。
        /// 数据里的文案本来就写成「满级：xxx」，UI 又加了一次前缀，
        /// 结果会显示成「满级：满级：xxx」。
        /// </summary>
        private static string StripMaxPrefix(string desc)
        {
            if (string.IsNullOrEmpty(desc)) return "";

            const string prefix = "满级：";

            return desc.StartsWith(prefix) ? desc.Substring(prefix.Length) : desc;
        }
        /// <summary>层数标记 Ⅰ Ⅱ Ⅲ Ⅳ</summary>
        private static string TierMark(int tier)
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

        /// <summary>
        /// 逐级数值表：「1级 5% · 2级 10% · 3级 15%」，当前等级高亮。
        ///
        /// 【为什么必须列出来】
        ///  节点名删掉之后，卡片上只剩「分支名 + 层数」，
        ///  如果不同时把每一级的具体数值摆出来，玩家根本没法判断
        ///  这一级值不值得点 —— 名字可以删，数字不能删。
        /// </summary>
        private static string RankTable(TalentNode node, int currentRank)
        {
            if (node?.rankValues == null || node.rankValues.Length == 0) return "";

            var sb = new System.Text.StringBuilder(96);

            bool percent = IsPercentEffect(node.effect);

            for (int i = 0; i < node.rankValues.Length; i++)
            {
                int rank = i + 1;

                if (sb.Length > 0) sb.Append("  ·  ");

                string value = FormatValue(node.rankValues[i], percent);

                // 已点到的等级高亮，未点的灰一点
                sb.Append(rank <= currentRank
                    ? $"<color=#9fe0ff>{rank}级 {value}</color>"
                    : $"<color=#7f8b99>{rank}级 {value}</color>");
            }

            return sb.ToString();
        }

        /// <summary>数值格式化（供背包与图鉴共享，避免两套白名单漂移）。</summary>
        internal static string FormatRankValue(TalentEffect effect, float value)
        {
            return FormatValue(value, IsPercentEffect(effect));
        }

        /// <summary>数值格式化：百分比 / 秒 / 普通数字</summary>
        private static string FormatValue(float value, bool percent)
        {
            if (percent) return $"{value * 100f:0.#}%";

            // 整数值不显示小数点（3 → "3"，而不是 "3.00"）
            if (Mathf.Approximately(value, Mathf.Round(value))) return value.ToString("0");

            return value.ToString("0.##");
        }

        /// <summary>
        /// 这个效果的值是不是「比例」（0.15 应该显示成 15%）。
        ///
        /// 【为什么用白名单而不是猜】
        ///  自动判断「值 ≤1 就当百分比」会把「每层感电 +0.5 跳」误显示成 50%。
        ///  这里显式列出所有比例型效果，其余一律按普通数字显示 ——
        ///  加新节点时忘了登记，最坏情况是显示成 0.15 而不是 15%，
        ///  不会出现「50% 跳跃次数」这种离谱结果。
        /// </summary>
        private static bool IsPercentEffect(TalentEffect effect)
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

        /// <summary>核心 → 院徽图标（冰=信息、火=化学、电=物理、毒=生命）</summary>
        internal static Sprite CoreEmblem(TalentCore core)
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

        /// <summary>核心类型 → 元素类型（给卡片主题花纹用）</summary>
        private static ElementType ElementTypeOf(TalentCore core)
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

        /// <summary>核心配色（没有图时的占位色）</summary>
        private static Color CoreColor(TalentTreeConfig tree)
        {
            if (tree == null) return new Color(0.80f, 0.80f, 0.80f, 0.85f);

            switch (tree.coreType)
            {
                case TalentCore.Frost: return new Color(0.55f, 0.88f, 1f, 0.85f);
                case TalentCore.Fire: return new Color(1f, 0.62f, 0.28f, 0.85f);
                case TalentCore.Poison: return new Color(0.55f, 0.90f, 0.45f, 0.85f);
                case TalentCore.Electric: return new Color(0.95f, 0.92f, 0.45f, 0.85f);
                default: return new Color(0.80f, 0.80f, 0.80f, 0.85f);
            }
        }

        private Option MakeNewWeaponOption(WeaponConfig weapon)
        {
            var controller = WeaponController.Instance;

            string stats = $"倍率 {weapon.damageMultiplier:0.##} · CD {weapon.SafeCooldown:0.##}s";

            if (weapon.count > 1) stats += $" · {weapon.count} 发";

            if (weapon.IsUnlimitedPierce) stats += " · 穿透∞";
            else if (weapon.pierce > 0) stats += $" · 穿透 {weapon.pierce}";

            return new Option
            {
                title = $"<color=#ffd479>新武器</color> · {weapon.displayName}   <size=24>{TypeName(weapon.type)}</size>",
                comment = stats,
                effect = string.IsNullOrEmpty(weapon.cardHint) ? "装备后自动索敌开火" : weapon.cardHint,
                icon = SpriteForWeapon(weapon),
                iconColor = new Color(0.75f, 0.85f, 1f, 0.85f),
                tier = weapon.cardTier,
                opensModal = true,
                apply = () => WeaponSwapPanel.Acquire(weapon, ContinueAfterModal, ReopenCurrentChoice),
            };
        }

        private Option MakeWeaponUpgradeOption(WeaponConfig weapon, int level)
        {
            var controller = WeaponController.Instance;

            int next = level + 1;

            string effect =
                $"伤害 ×{WeaponController.DamageScaleOf(next):0.00} · " +
                $"冷却 ×{WeaponController.CooldownScaleOf(next):0.00}";

            string title = next >= WeaponController.MaxLevel
                ? $"{weapon.displayName} Lv.{level} → <color=#ffd479>{next}（满级）</color>"
                : $"{weapon.displayName} Lv.{level} → {next}";

            return new Option
            {
                title = title,
                comment = $"倍率 {weapon.damageMultiplier:0.##} · CD {weapon.SafeCooldown:0.##}s · {TypeName(weapon.type)}",
                effect = effect,
                icon = SpriteForWeapon(weapon),
                iconColor = new Color(0.75f, 0.85f, 1f, 0.85f),
                tier = weapon.cardTier,
                apply = () => { if (controller != null) controller.LevelUp(weapon); },
            };
        }

        /// <summary>
        /// 武器在卡片里显示哪张图：
        ///   近战 → 扇形挥击图；地面 → 地面贴花；其它 → 弹丸图。
        /// 都没有时返回 null，由调用方用占位菱形。
        /// </summary>
        private static Sprite SpriteForWeapon(WeaponConfig weapon)
        {
            if (weapon == null) return null;

            // 优先用武器自己的卡面/立绘（Resources/Art/Weapons/<id>.png），
            // 之前只回退到 projectileSprite，导致所有弹幕武器都显示同一颗白色胶囊。
            // 环绕武器：卡面直接用它真正的环绕体贴图（蜗壳 = 校徽），
            // 否则卡面图标和场上看到的完全对不上。
            if (weapon.type == WeaponType.Orbit && weapon.orbitSprite != null) return weapon.orbitSprite;

            if (weapon.icon != null) return weapon.icon;

            switch (weapon.type)
            {
                case WeaponType.Melee:
                    if (weapon.sweepSprite != null) return weapon.sweepSprite;
                    break;

                case WeaponType.Ground:
                    if (weapon.groundSprite != null) return weapon.groundSprite;
                    break;
            }

            return weapon.projectileSprite;
        }

        private static string TypeName(WeaponType type)
        {
            switch (type)
            {
                case WeaponType.Melee: return "近战";
                case WeaponType.Barrage: return "弹幕";
                case WeaponType.Pierce: return "穿刺";
                case WeaponType.Ground: return "地面";
                case WeaponType.C4: return "炸弹";
                case WeaponType.Orbit: return "环绕";
                case WeaponType.Boomerang: return "回旋";
                default: return "";
            }
        }

        private static float RarityWeight(TalentNode node)
        {
            switch (node.tier)
            {
                case 1: return 1.4f;
                case 2: return 1.0f;
                case 3: return 0.8f;
                default: return 0.6f;
            }
        }

        // ════════════════════════════════════════════════════
        //  开关 / 选择
        // ════════════════════════════════════════════════════

        private void OpenPanel()
        {
            Sfx.Play(Sfx.RewardShow);

            if (hintText != null)
            {
                hintText.text = MobilePlatform.IsTouchMode ? "点击卡片选择" : "点击卡片 或 按 1 / 2 / 3 选择";
            }

            openedAtFrame = Time.frameCount;
            openedAtUnscaledTime = Time.unscaledTime;

            if (open) return;

            open = true;

            // 统一模态栈与暂停管理：同时同步 GamePause 与焦点栈
            UiModalStack.Push(this);

            if (overlay != null)
            {
                overlay.SetActive(true);

                var cg = overlay.GetComponent<CanvasGroup>();

                if (cg == null) cg = overlay.AddComponent<CanvasGroup>();

                if (cg != null) cg.alpha = 1f;
            }

            // 卡片也可能被上一组的翻面动画留在透明/缩放异常状态
            for (int i = 0; i < cardGroups.Length; i++)
            {
                if (cardGroups[i] != null) cardGroups[i].alpha = 1f;
                if (cardRects[i] != null) cardRects[i].localScale = Vector3.one;
            }
        }

        private void RestoreTimeScale()
        {
            open = false;

            UiModalStack.Pop(this);

            if (overlay != null) overlay.SetActive(false);
        }

        private void Update()
        {
            WatchdogTick();

            if (!open) return;

            if (Input.GetKeyDown(KeyCode.Alpha1)) Choose(0);
            else if (Input.GetKeyDown(KeyCode.Alpha2)) Choose(1);
            else if (Input.GetKeyDown(KeyCode.Alpha3)) Choose(2);
        }

        private void OnCardClicked(int index)
        {
            if (!open) return;

            // 防误触：弹出瞬间若手指仍在按住屏幕移动，0.22 秒内的点击不立即选卡
            if (Time.frameCount == openedAtFrame || Time.unscaledTime - openedAtUnscaledTime < 0.22f) return;

            Choose(index);
        }

        private void Choose(int index)
        {
            if (current.Count == 0)
            {
                ApplyFallback(index);
                CloseAndContinue();
                return;
            }

            if (index >= current.Count) return;

            var option = current[index];

            Sfx.Play(Sfx.Choose);

            // 如果这个选项会弹二级面板（换武器 / 装配件），
            // 先把自己收起来，等二级面板关掉再继续，避免两个界面叠在一起。
            bool modalPending = option != null && option.opensModal;
            int genBefore = drawGeneration;

            try
            {
                option?.apply?.Invoke();
            }
            catch (System.Exception ex)
            {
                Debug.LogError("[奖励] 选项执行异常：" + ex);

                ContinueAfterModal();

                return;
            }

            if (modalPending)
            {
                // 关键：apply 可能同步走完整个流程（例如有空武器槽直接装备、配件只有一把武器可装），
                // 回调里直接 ContinueAfterModal → ShowNext → drawGeneration 已推进。
                // 此时绝不能再调 CloseAndContinue()，否则会把刚弹出的下一轮奖励直接吞掉！
                if (IsAnyModalOpen())
                {
                    HideForModal();
                    return;
                }

                if (drawGeneration != genBefore || !open) return;

                CloseAndContinue();     // 兜底：流程没动就自己往前推
                return;
            }

            CloseAndContinue();
        }

        private void ReopenCurrentChoice()
        {
            drawGeneration++;
            OpenPanel();
        }

        private void ApplyFallback(int index)
        {
            if (player == null) return;

            switch (index)
            {
                case 0:
                    player.AddMaxHealth(player.MaxHealth * 0.10f, false);
                    break;

                case 1:
                    float baseAtk = GameBootstrap.Instance != null && GameBootstrap.Instance.Config != null
                        ? GameBootstrap.Instance.Config.playerBaseAttack
                        : 10f;
                    player.AddAttackPower(Mathf.Max(1f, baseAtk * 0.08f));
                    break;

                default:
                    player.Heal(player.MaxHealth * 0.25f);
                    break;
            }
        }

        /// <summary>让出屏幕（但不结束升级流程）：二级面板关闭后回调 ContinueAfterModal。</summary>
        /// <summary>当前是否有二级面板（换武器 / 装配件 / 圣遗物）在显示。</summary>
        private static bool IsAnyModalOpen()
        {
            return UiModalStack.IsAnySubModalOpen;
        }

        private void HideForModal()
        {
            if (overlay != null) overlay.SetActive(false);

            open = false;
        }

        /// <summary>二级面板关闭后继续：还有没处理完的升级就接着弹。</summary>
        /// <summary>卡死兜底：不管当前状态如何，把奖励流程往前推一格。</summary>
        public static void ForceContinueAfterStuck()
        {
            if (Current == null) return;

            Current.RestoreTimeScale();

            if (!Current.open && Current.pendingLevelUps > 0) Current.ShowNext();
        }

        public void ContinueAfterModal()
        {
            RestoreTimeScale();

            if (pendingLevelUps > 0)
            {
                ShowNext();
                return;
            }

            // 最后一张奖励如果是"换武器/装配件"这种二级面板，
            // 之前会漏掉圣遗物三选一 —— 这里补上。
            RelicPanel.TryShowPending();
        }

        /// <summary>
        /// 卡死自查：如果面板已经隐藏、但还有奖励没发、且没人在暂停，
        /// 说明本轮流程被异常打断了 —— 自己把面板叫回来。
        /// </summary>
        private void WatchdogTick()
        {
            if (open)
            {
                // 开着却看不见 = 卡死（常见于连续多组奖励时动画没复位）
                bool invisible = overlay == null || !overlay.activeSelf;

                if (invisible)
                {
                    Debug.LogWarning("[兜底] 升级面板状态异常（开着但不可见），强制显示。");

                    if (overlay != null) overlay.SetActive(true);

                    for (int i = 0; i < cardGroups.Length; i++)
                    {
                        if (cardGroups[i] != null) cardGroups[i].alpha = 1f;
                        if (cardRects[i] != null) cardRects[i].localScale = Vector3.one;
                    }
                }

                return;
            }
            if (TrainingGround.SuppressAutoLevelUp) return;
            if (pendingLevelUps <= 0) return;
            if (GamePause.IsPaused) return;

            stuckFrames++;

            if (stuckFrames < 30) return;      // 约 0.5 秒

            stuckFrames = 0;

            Debug.LogWarning("[兜底] 升级面板已隐藏但奖励未发完，自动续接。");

            ShowNext();
        }

        private void CloseAndContinue()
        {
            RestoreTimeScale();

            // 一次升了好几级就接着弹
            if (pendingLevelUps > 0)
            {
                ShowNext();
                return;
            }

            // 普通奖励发完了 → 轮到圣遗物三选一
            RelicPanel.TryShowPending();
        }
    }
}
