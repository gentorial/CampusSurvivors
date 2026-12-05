using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Campus
{
    /// <summary>
    /// 配件安装选择：一件配件能装到多把武器上时，弹出来让玩家选。
    ///
    /// 【这一版的样子】
    ///  和升级三选一同一套视觉——三张竖卡：
    ///    · 中间 = 第 1 把（第一把武器，通常是主武器，放最显眼的位置）
    ///    · 左  = 第 2 把
    ///    · 右  = 第 3 把（不够三把就不显示）
    ///  卡片底色跟配件稀有度走（普通白 / 稀有绿 / 史诗紫 / 传说金），
    ///  入场有和升级卡一样的弹出 + 像素粒子动画。
    ///
    /// 【为什么还是数字键】
    ///  uGUI 点击要 EventSystem + InputModule，漏配就是"按钮点不动且没有报错"。
    ///  数字键不会静默失效。按键编号按屏幕位置来：1 = 中，2 = 左，3 = 右。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PartAssignPanel : MonoBehaviour
    {
        public static PartAssignPanel Instance { get; private set; }

        private GameObject overlay;

        private Text titleText;
        private Text hintText;

        private readonly Image[] cardBgs = new Image[4];
        private readonly CanvasGroup[] cardGroups = new CanvasGroup[4];
        private readonly RectTransform[] cardRects = new RectTransform[4];
        private readonly Text[] cardTitles = new Text[4];
        private readonly Text[] cardPips = new Text[4];
        private readonly Text[] cardHints = new Text[4];
        private readonly Image[] cardIcons = new Image[4];
        private readonly Image[] cardBacks = new Image[4];
        private readonly Image[] cardFaces = new Image[4];
        private readonly CanvasGroup[] cardContents = new CanvasGroup[4];

        /// <summary>槽位 → 候选下标：0 中，1 左，2 右</summary>
        private readonly int[] slotToCandidate = { 0, 1, 2, 3 };

        private readonly List<WeaponRuntime> candidates = new List<WeaponRuntime>(8);

        private Action<WeaponConfig> onChosen;

        private WeaponPartConfig currentPart;

        private bool open;

        private int openedAtFrame = -1;
        private float openedAtUnscaledTime;

        public bool IsOpen => open;

        public static PartAssignPanel Create(Transform parent)
        {
            var go = new GameObject("[PartAssignPanel]");
            go.transform.SetParent(parent, false);

            var panel = go.AddComponent<PartAssignPanel>();

            Instance = panel;

            panel.BuildUI();

            return panel;
        }

        private void OnDestroy()
        {
            if (open) Close();
            else UiModalStack.Pop(this);

            if (Instance == this) Instance = null;
        }

        /// <summary>
        /// 请求选择武器。候选为空或只有一把时立即回调，不弹窗。
        /// </summary>
        public static void Request(
            WeaponPartConfig part, List<WeaponRuntime> weapons, Action<WeaponConfig> callback)
        {
            if (callback == null) return;

            if (part == null || weapons == null || weapons.Count == 0)
            {
                callback(null);
                return;
            }

            if (weapons.Count == 1)
            {
                callback(weapons[0].Source);
                return;
            }

            if (Instance == null)
            {
                callback(weapons[0].Source);
                return;
            }

            Instance.Show(part, weapons, callback);
        }

        private void Show(WeaponPartConfig part, List<WeaponRuntime> weapons, Action<WeaponConfig> callback)
        {
            if (open) return;

            currentPart = part;
            onChosen = callback;

            candidates.Clear();

            for (int i = 0; i < weapons.Count; i++)
            {
                if (weapons[i] != null) candidates.Add(weapons[i]);
            }

            open = true;
            openedAtFrame = Time.frameCount;
            openedAtUnscaledTime = Time.unscaledTime;

            if (hintText != null)
            {
                hintText.text = MobilePlatform.IsTouchMode
                    ? "点击武器卡片装入配件"
                    : "点击武器卡片 或 按 1~4 选择    Esc 取消";
            }

            UiModalStack.Push(this, isSubModal: true);

            if (overlay != null) overlay.SetActive(true);

            Refresh();
        }

        private void Refresh()
        {
            CardTier tier = UICardStyle.FromShop(currentPart != null ? currentPart.rarity : ShopRarity.Common);

            if (titleText != null)
            {
                titleText.text = $"把「{currentPart?.displayName}」装到哪把武器？";
            }

            for (int slot = 0; slot < cardRects.Length; slot++)
            {
                int cand = slotToCandidate[slot];
                bool has = cand < candidates.Count;

                var cardGo = cardBgs[slot] != null ? cardBgs[slot].gameObject : null;

                if (cardGo != null) cardGo.SetActive(has);

                if (!has) continue;

                var rt = candidates[cand];

                if (cardBgs[slot] != null)
                {
                    cardBgs[slot].sprite = SpriteFactory.Square;
                    cardBgs[slot].color = new Color(0f, 0f, 0f, 0f);
                }

                if (cardFaces[slot] != null)
                {
                    cardFaces[slot].sprite = UICardStyle.FaceSprite(tier, null);
                    cardFaces[slot].color = Color.white;
                }

                if (cardBacks[slot] != null)
                {
                    cardBacks[slot].sprite = UICardStyle.BackSpriteFor(tier, null);
                    cardBacks[slot].color = Color.white;
                }

                Color titleCol = UICardStyle.TitleColor(tier);
                Color bodyCol = UICardStyle.BodyColor(tier);

                if (cardTitles[slot] != null)
                {
                    cardTitles[slot].color = titleCol;
                    cardTitles[slot].text = $"{rt.Source.displayName}\n<size=22>Lv.{rt.Level}</size>";
                }

                if (cardPips[slot] != null)
                {
                    cardPips[slot].color = bodyCol;

                    string pips = "";

                    for (int s = 0; s < WeaponRuntime.MaxParts; s++)
                    {
                        pips += s < rt.PartCount ? "●" : "○";
                    }

                    cardPips[slot].text = pips;
                }

                if (cardHints[slot] != null)
                {
                    cardHints[slot].color = bodyCol;
                    if (MobilePlatform.IsTouchMode)
                    {
                        cardHints[slot].text = slot == 0 ? "点击装备（主武器）" : "点击装备";
                    }
                    else
                    {
                        cardHints[slot].text = slot == 0 ? "点击 / 按 1（主武器）" : $"点击 / 按 {slot + 1}";
                    }
                }

                if (cardIcons[slot] != null)
                {
                    Sprite icon = rt.Source.icon != null ? rt.Source.icon : rt.Source.projectileSprite;

                    cardIcons[slot].sprite = icon != null ? icon : SpriteFactory.Diamond;
                    cardIcons[slot].color = icon != null ? Color.white : UICardStyle.EdgeColor(tier);
                }
            }

            for (int slot = 0; slot < cardRects.Length; slot++)
            {
                if (cardRects[slot] == null) continue;
                if (cardBgs[slot] == null || !cardBgs[slot].gameObject.activeSelf) continue;

                var flip = cardRects[slot].GetComponent<CardFlipFx>();

                if (flip == null) flip = cardRects[slot].gameObject.AddComponent<CardFlipFx>();

                flip.Setup(cardBacks[slot], cardFaces[slot], cardContents[slot], cardGroups[slot]);
                flip.Play(slot * 0.045f);
            }
        }

        private void Update()
        {
            if (!open) return;

            // 跳过打开的那一帧，避免把触发它的按键当成选择
            if (Time.frameCount == openedAtFrame) return;

            if (UiModalStack.TryConsumeEscape(this))
            {
                Chosen(null);
                return;
            }

            for (int slot = 0; slot < cardRects.Length; slot++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1 + slot))
                {
                    SelectSlot(slot);
                    return;
                }
            }
        }

        private void OnCardClicked(int slot)
        {
            if (!open || Time.frameCount == openedAtFrame || Time.unscaledTime - openedAtUnscaledTime < 0.20f) return;
            SelectSlot(slot);
        }

        private void SelectSlot(int slot)
        {
            if (!open || Time.frameCount == openedAtFrame) return;
            if (slot < 0 || slot >= slotToCandidate.Length) return;

            int cand = slotToCandidate[slot];
            if (cand >= candidates.Count) return;

            Chosen(candidates[cand].Source);
        }

        private void Chosen(WeaponConfig weapon)
        {
            var callback = onChosen;

            onChosen = null;
            currentPart = null;
            candidates.Clear();

            Close();

            callback?.Invoke(weapon);
        }

        private void Close()
        {
            if (!open) return;

            open = false;

            UiModalStack.Pop(this);

            if (overlay != null) overlay.SetActive(false);
        }

        private void OnDisable()
        {
            if (open) Close();
            else UiModalStack.Pop(this);
        }

        // ════════════════════════════════════════════════════
        //  构建
        // ════════════════════════════════════════════════════

        private void BuildUI()
        {
            var canvasGo = new GameObject("PartAssignCanvas");
            canvasGo.transform.SetParent(transform, false);

            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 120;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);   // 横屏：和实际画面一致
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            var root = canvasGo.transform;

            var bgGo = new GameObject("Overlay");
            bgGo.transform.SetParent(root, false);

            var bg = bgGo.AddComponent<Image>();
            bg.sprite = SpriteFactory.Square;
            bg.color = new Color(0.04f, 0.06f, 0.12f, 0.90f);

            var bgRt = bg.rectTransform;
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;

            overlay = bgGo;

            var safeRt = UiFlatKit.CreateRect(overlay.transform, "SafeArea");
            UiFlatKit.Stretch(safeRt);
            safeRt.gameObject.AddComponent<SafeAreaFitter>();

            titleText = CreateText(safeRt, "Title", "装到哪把武器？", 44, TextAnchor.MiddleCenter,
                new Vector2(0f, 0.86f), new Vector2(1f, 0.95f),
                new Vector2(30f, 0f), new Vector2(-30f, 0f), new Color(0.78f, 0.93f, 1f));

            // 四张竖卡装入等比防裁切容器，兼容所有纵横比
            var cardsArea = UiFlatKit.CreateRect(safeRt, "CardsArea");
            cardsArea.anchorMin = new Vector2(0f, 0.16f);
            cardsArea.anchorMax = new Vector2(1f, 0.85f);
            cardsArea.offsetMin = Vector2.zero;
            cardsArea.offsetMax = Vector2.zero;

            var cardsContainer = UiFlatKit.CreateRect(cardsArea, "CardsContainer");
            cardsContainer.anchorMin = new Vector2(0.5f, 0.5f);
            cardsContainer.anchorMax = new Vector2(0.5f, 0.5f);
            cardsContainer.pivot = new Vector2(0.5f, 0.5f);
            cardsContainer.sizeDelta = new Vector2(1600f, 620f);
            cardsContainer.anchoredPosition = Vector2.zero;
            UiFitBox.Attach(cardsContainer, 1600f, 620f, 24f, 12f);

            const float cardW = 360f;
            const float cardH = 600f;
            const float gap = 46f;

            for (int i = 0; i < 4; i++)
            {
                float offsetX = (i - 1.5f) * (cardW + gap);

                BuildCard(cardsContainer, i, cardW, cardH, offsetX);
            }

            // 底部提示 + 可点击「取消」按钮（桌面与触屏均无需依赖 Esc）
            hintText = CreateText(safeRt, "Hint", "点击武器卡片 或 按 1~4 选择    Esc 取消", 24,
                TextAnchor.MiddleCenter, new Vector2(0f, 0.105f), new Vector2(1f, 0.15f),
                new Vector2(20f, 0f), new Vector2(-20f, 0f), new Color(1f, 1f, 1f, 0.65f));

            var cancelBtn = UiFlatKit.CreateFlatButton(
                safeRt, "取消", 28, new Vector2(210f, 58f), () => Chosen(null),
                UiFlatKit.BorderSubtle, new Color(0.08f, 0.12f, 0.20f, 0.88f));
            var cancelRt = (RectTransform)cancelBtn.transform;
            cancelRt.anchorMin = new Vector2(0.5f, 0.055f);
            cancelRt.anchorMax = new Vector2(0.5f, 0.055f);
            cancelRt.pivot = new Vector2(0.5f, 0.5f);
            cancelRt.anchoredPosition = Vector2.zero;

            overlay.SetActive(false);
        }

        private void BuildCard(Transform parent, int index, float width, float height, float offsetX)
        {
            var cardGo = new GameObject($"WeaponCard{index + 1}");
            cardGo.transform.SetParent(parent, false);

            var cardBg = cardGo.AddComponent<Image>();
            cardBg.sprite = SpriteFactory.Square;
            cardBg.color = Color.white;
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
            cardRects[index] = cardRt;

            var group = cardGo.AddComponent<CanvasGroup>();
            cardGroups[index] = group;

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

            cardContents[index] = contentGo.AddComponent<CanvasGroup>();

            var contentRt = contentGo.AddComponent<RectTransform>();
            contentRt.anchorMin = Vector2.zero;
            contentRt.anchorMax = Vector2.one;
            contentRt.offsetMin = Vector2.zero;
            contentRt.offsetMax = Vector2.zero;

            // 蒙版挂到文字层下面：卡背阶段整层 alpha=0，卡背上就不会压着一块深色板
            maskGo.transform.SetParent(contentGo.transform, false);

            var card = contentGo.transform;

            cardTitles[index] = CreateText(card, "Title", "", 30, TextAnchor.MiddleCenter,
                new Vector2(0.06f, 0.68f), new Vector2(0.94f, 0.94f),
                Vector2.zero, Vector2.zero, Color.white);

            var iconGo = new GameObject("Icon");
            iconGo.transform.SetParent(card, false);

            var icon = iconGo.AddComponent<Image>();
            icon.sprite = SpriteFactory.Diamond;
            icon.raycastTarget = false;

            var iconRt = icon.rectTransform;
            iconRt.anchorMin = new Vector2(0.5f, 0.5f);
            iconRt.anchorMax = new Vector2(0.5f, 0.5f);
            iconRt.sizeDelta = new Vector2(165f, 165f);
            iconRt.anchoredPosition = new Vector2(0f, 60f);

            cardIcons[index] = icon;

            cardPips[index] = CreateText(card, "Pips", "", 30, TextAnchor.MiddleCenter,
                new Vector2(0.06f, 0.30f), new Vector2(0.94f, 0.42f),
                Vector2.zero, Vector2.zero, Color.white);

            cardHints[index] = CreateText(card, "Hint", "", 24, TextAnchor.MiddleCenter,
                new Vector2(0.06f, 0.10f), new Vector2(0.94f, 0.22f),
                Vector2.zero, Vector2.zero, Color.white);

            EnableWrap(cardTitles[index]);
        }

        private static Image CreateFullImage(Transform parent, string name, Sprite sprite)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);

            var img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.raycastTarget = false;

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
    }
}
