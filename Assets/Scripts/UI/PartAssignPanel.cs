using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Campus
{
    /// <summary>
    /// 配件安装选择：一件配件能装到多把武器上时，弹出 1~4 张竖卡供玩家选择目标武器。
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

        private readonly int[] slotToCandidate = { 0, 1, 2, 3 };
        private readonly List<WeaponRuntime> candidates = new List<WeaponRuntime>(8);

        private Action<WeaponConfig> onChosen;
        private WeaponPartConfig currentPart;

        private bool open;
        private int openedAtFrame = -1;
        private UiFlatKit.ChoiceInputGuard inputGuard;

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

        /// <summary>请求选择武器。候选为空或只有一把时立即回调，不弹窗。</summary>
        public static void Request(
            WeaponPartConfig part, List<WeaponRuntime> weapons, Action<WeaponConfig> callback)
        {
            if (callback == null) return;

            if (part == null || weapons == null || weapons.Count == 0)
            {
                callback(null);
                return;
            }

            if (weapons.Count == 1 || Instance == null)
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
            inputGuard.MarkOpened();
            openedAtFrame = inputGuard.OpenedAtFrame;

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
                    cardBgs[slot].color = UiFlatKit.ClearFill;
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
                    cardPips[slot].text = new string('●', rt.PartCount) + new string('○', Mathf.Max(0, WeaponRuntime.MaxParts - rt.PartCount));
                }

                if (cardHints[slot] != null)
                {
                    cardHints[slot].color = bodyCol;
                    cardHints[slot].text = MobilePlatform.IsTouchMode
                        ? (slot == 0 ? "点击装备（主武器）" : "点击装备")
                        : (slot == 0 ? "点击 / 按 1（主武器）" : $"点击 / 按 {slot + 1}");
                }

                if (cardIcons[slot] != null)
                {
                    Sprite icon = UiFlatKit.WeaponIcon(rt.Source);
                    cardIcons[slot].sprite = icon != null ? icon : SpriteFactory.Diamond;
                    cardIcons[slot].color = icon != null ? Color.white : UICardStyle.EdgeColor(tier);
                }
            }

            for (int slot = 0; slot < cardRects.Length; slot++)
            {
                if (cardBgs[slot] == null || !cardBgs[slot].gameObject.activeSelf) continue;
                UiFlatKit.PlayCardFlip(cardRects[slot], cardBacks[slot], cardFaces[slot], cardContents[slot], cardGroups[slot], slot * 0.045f);
            }
        }

        private void Update()
        {
            if (!open || Time.frameCount == openedAtFrame) return;

            if (UiModalStack.TryConsumeEscape(this))
            {
                Chosen(null);
                return;
            }

            int keyChoice = UiFlatKit.ChoiceInputGuard.PollNumberKey(cardRects.Length);
            if (keyChoice >= 0) SelectSlot(keyChoice);
        }

        private void OnCardClicked(int slot)
        {
            if (!open || !inputGuard.CanClick(0.20f)) return;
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
            var canvasRt = UiFlatKit.CreateOverlayCanvas(transform, "PartAssignCanvas", 120, withSafeArea: false);
            var safeRt = UiFlatKit.CreateChoiceScrim(canvasRt, new Color(0.04f, 0.06f, 0.12f, 0.90f), out overlay);

            titleText = UiFlatKit.CreateAnchoredText(
                safeRt, "Title", "装到哪把武器？", 44, new Color(0.78f, 0.93f, 1f), TextAnchor.MiddleCenter,
                new Vector2(0f, 0.86f), new Vector2(1f, 0.95f),
                new Vector2(30f, 0f), new Vector2(-30f, 0f));

            var cardsArea = UiFlatKit.CreateRect(safeRt, "CardsArea");
            UiFlatKit.SetAnchoredRect(cardsArea, new Vector2(0f, 0.16f), new Vector2(1f, 0.85f), Vector2.zero, Vector2.zero);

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
                BuildCard(cardsContainer, i, cardW, cardH, (i - 1.5f) * (cardW + gap));
            }

            hintText = UiFlatKit.CreateAnchoredText(
                safeRt, "Hint", "点击武器卡片 或 按 1~4 选择    Esc 取消", 24, new Color(1f, 1f, 1f, 0.65f),
                TextAnchor.MiddleCenter, new Vector2(0f, 0.105f), new Vector2(1f, 0.15f),
                new Vector2(20f, 0f), new Vector2(-20f, 0f));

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
            int captured = index;
            var parts = UiFlatKit.CreateFlipCard(
                parent, $"WeaponCard{index + 1}", width, height, offsetX,
                () => OnCardClicked(captured), UiFlatKit.AccentBlue, Color.white);

            cardBgs[index] = parts.Bg;
            cardRects[index] = parts.Rect;
            cardGroups[index] = parts.Group;
            cardBacks[index] = parts.Back;
            cardFaces[index] = parts.Face;
            cardContents[index] = parts.ContentGroup;

            var card = parts.ContentRoot;

            cardTitles[index] = UiFlatKit.CreateAnchoredText(
                card, "Title", "", 30, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.06f, 0.68f), new Vector2(0.94f, 0.94f),
                Vector2.zero, Vector2.zero, wrap: true, truncateVertical: true);

            var iconGo = new GameObject("Icon");
            iconGo.transform.SetParent(card, false);
            var icon = iconGo.AddComponent<Image>();
            icon.sprite = SpriteFactory.Diamond;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            var iconRt = icon.rectTransform;
            iconRt.anchorMin = new Vector2(0.5f, 0.5f);
            iconRt.anchorMax = new Vector2(0.5f, 0.5f);
            iconRt.sizeDelta = new Vector2(165f, 165f);
            iconRt.anchoredPosition = new Vector2(0f, 60f);
            cardIcons[index] = icon;

            cardPips[index] = UiFlatKit.CreateAnchoredText(
                card, "Pips", "", 30, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.06f, 0.30f), new Vector2(0.94f, 0.42f), Vector2.zero, Vector2.zero);

            cardHints[index] = UiFlatKit.CreateAnchoredText(
                card, "Hint", "", 24, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.06f, 0.10f), new Vector2(0.94f, 0.22f), Vector2.zero, Vector2.zero);
        }
    }
}
