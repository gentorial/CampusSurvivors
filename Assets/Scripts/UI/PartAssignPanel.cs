using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Campus
{
    /// <summary>
    /// 配件安装与满槽替换选择：
    ///   · 多把可用武器时，先弹出 1~4 张武器竖卡选择目标武器；
    ///   · 若目标武器已满（5/5）或唯一可用武器已满，则展示该武器的 5 个已有配件供选择替换；
    ///   · 从武器列表进入替换页时，按 Esc / 点击「返回」退回武器列表；直接进入替换页时取消返回三选一。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PartAssignPanel : MonoBehaviour
    {
        private enum PanelMode
        {
            PickWeapon = 0,
            PickReplaceSlot = 1,
        }

        private const int MaxWeaponCards = 4;
        private const float WeaponCardW = 360f;
        private const float WeaponCardH = 600f;
        private const float WeaponCardGap = 46f;

        private const float SlotCardW = 320f;
        private const float SlotCardH = 540f;
        private const float SlotCardGap = 30f;

        public static PartAssignPanel Instance { get; private set; }

        private GameObject overlay;
        private GameObject weaponContainerGo;
        private GameObject slotContainerGo;
        private Text titleText;
        private Text subtitleText;
        private Text hintText;
        private Text cancelLabel;

        private readonly Image[] cardBgs = new Image[MaxWeaponCards];
        private readonly CanvasGroup[] cardGroups = new CanvasGroup[MaxWeaponCards];
        private readonly RectTransform[] cardRects = new RectTransform[MaxWeaponCards];
        private readonly Text[] cardTitles = new Text[MaxWeaponCards];
        private readonly Text[] cardPips = new Text[MaxWeaponCards];
        private readonly Text[] cardHints = new Text[MaxWeaponCards];
        private readonly Image[] cardIcons = new Image[MaxWeaponCards];
        private readonly Image[] cardBacks = new Image[MaxWeaponCards];
        private readonly Image[] cardFaces = new Image[MaxWeaponCards];
        private readonly CanvasGroup[] cardContents = new CanvasGroup[MaxWeaponCards];

        private readonly Image[] slotBgs = new Image[WeaponRuntime.MaxParts];
        private readonly CanvasGroup[] slotGroups = new CanvasGroup[WeaponRuntime.MaxParts];
        private readonly RectTransform[] slotRects = new RectTransform[WeaponRuntime.MaxParts];
        private readonly Text[] slotTitles = new Text[WeaponRuntime.MaxParts];
        private readonly Text[] slotTags = new Text[WeaponRuntime.MaxParts];
        private readonly Text[] slotEffects = new Text[WeaponRuntime.MaxParts];
        private readonly Text[] slotHints = new Text[WeaponRuntime.MaxParts];
        private readonly Image[] slotIcons = new Image[WeaponRuntime.MaxParts];
        private readonly Image[] slotBacks = new Image[WeaponRuntime.MaxParts];
        private readonly Image[] slotFaces = new Image[WeaponRuntime.MaxParts];
        private readonly CanvasGroup[] slotContents = new CanvasGroup[WeaponRuntime.MaxParts];

        private readonly int[] slotToCandidate = { 0, 1, 2, 3 };
        private readonly List<WeaponRuntime> candidates = new List<WeaponRuntime>(8);

        private Action<WeaponConfig, int> onChosen;
        private WeaponPartConfig currentPart;
        private WeaponRuntime targetWeapon;
        private PanelMode mode = PanelMode.PickWeapon;
        private bool cameFromWeaponPick;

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

        /// <summary>
        /// 请求安装或替换配件。回调参数 (weapon, replaceSlotIndex)：
        ///   · weapon == null：取消；
        ///   · replaceSlotIndex &lt; 0：直接装入空槽；
        ///   · replaceSlotIndex &gt;= 0：替换该槽位的旧配件。
        /// 仅有一把可用武器且有空槽时立即回调，不弹窗。
        /// </summary>
        public static void Request(
            WeaponPartConfig part, List<WeaponRuntime> weapons, Action<WeaponConfig, int> callback)
        {
            if (callback == null) return;

            if (part == null || weapons == null || weapons.Count == 0)
            {
                callback(null, -1);
                return;
            }

            if (weapons.Count == 1)
            {
                var only = weapons[0];
                if (only == null || only.Source == null)
                {
                    callback(null, -1);
                    return;
                }

                if (only.HasFreePartSlot)
                {
                    callback(only.Source, -1);
                    return;
                }

                if (Instance == null)
                {
                    callback(null, -1);
                    return;
                }

                Instance.ShowReplaceDirect(part, only, callback);
                return;
            }

            if (Instance == null)
            {
                for (int i = 0; i < weapons.Count; i++)
                {
                    if (weapons[i] != null && weapons[i].Source != null && weapons[i].HasFreePartSlot)
                    {
                        callback(weapons[i].Source, -1);
                        return;
                    }
                }

                callback(null, -1);
                return;
            }

            Instance.Show(part, weapons, callback);
        }

        private void Show(WeaponPartConfig part, List<WeaponRuntime> weapons, Action<WeaponConfig, int> callback)
        {
            if (open) return;

            currentPart = part;
            onChosen = callback;
            targetWeapon = null;
            mode = PanelMode.PickWeapon;
            cameFromWeaponPick = true;
            candidates.Clear();

            for (int i = 0; i < weapons.Count; i++)
            {
                if (weapons[i] != null && weapons[i].Source != null) candidates.Add(weapons[i]);
            }

            if (candidates.Count == 0)
            {
                callback?.Invoke(null, -1);
                return;
            }

            open = true;
            MarkTransitionOpened();
            UiModalStack.Push(this, isSubModal: true);
            if (overlay != null) overlay.SetActive(true);
            Refresh();
        }

        private void ShowReplaceDirect(WeaponPartConfig part, WeaponRuntime weapon, Action<WeaponConfig, int> callback)
        {
            if (open) return;

            currentPart = part;
            onChosen = callback;
            targetWeapon = weapon;
            mode = PanelMode.PickReplaceSlot;
            cameFromWeaponPick = false;
            candidates.Clear();
            candidates.Add(weapon);

            open = true;
            MarkTransitionOpened();
            UiModalStack.Push(this, isSubModal: true);
            if (overlay != null) overlay.SetActive(true);
            Refresh();
        }

        private void MarkTransitionOpened()
        {
            inputGuard.MarkOpened();
            openedAtFrame = inputGuard.OpenedAtFrame;
        }

        private void EnterReplaceMode(WeaponRuntime weapon)
        {
            targetWeapon = weapon;
            mode = PanelMode.PickReplaceSlot;
            MarkTransitionOpened();
            Refresh();
        }

        private void ReturnToWeaponPick()
        {
            targetWeapon = null;
            mode = PanelMode.PickWeapon;
            MarkTransitionOpened();
            Refresh();
        }

        private void Refresh()
        {
            if (subtitleText != null) subtitleText.text = BuildIncomingSummary();

            if (mode == PanelMode.PickReplaceSlot) RefreshReplaceSlots();
            else RefreshWeaponCards();
        }

        private void RefreshWeaponCards()
        {
            if (weaponContainerGo != null) weaponContainerGo.SetActive(true);
            if (slotContainerGo != null) slotContainerGo.SetActive(false);

            CardTier tier = UICardStyle.FromShop(currentPart != null ? currentPart.rarity : ShopRarity.Common);

            if (titleText != null)
            {
                titleText.text = $"把「{currentPart?.displayName}」装到哪把武器？";
            }

            if (hintText != null)
            {
                hintText.text = MobilePlatform.IsTouchMode
                    ? "点击武器卡片装入或替换配件"
                    : "点击武器卡片 或 按 1~4 选择    Esc 取消";
            }

            if (cancelLabel != null) cancelLabel.text = "取消";

            int activeCount = Mathf.Min(candidates.Count, cardRects.Length);
            var ctl = WeaponController.Instance;
            var primary = ctl != null && ctl.Weapons.Count > 0 ? ctl.Weapons[0] : null;

            for (int slot = 0; slot < cardRects.Length; slot++)
            {
                int cand = slotToCandidate[slot];
                bool has = cand < activeCount;

                var cardGo = cardBgs[slot] != null ? cardBgs[slot].gameObject : null;
                if (cardGo != null) cardGo.SetActive(has);
                if (!has) continue;

                if (cardRects[slot] != null)
                {
                    float x = (slot - (activeCount - 1) * 0.5f) * (WeaponCardW + WeaponCardGap);
                    cardRects[slot].anchoredPosition = new Vector2(x, 0f);
                }

                var rt = candidates[cand];
                bool isFull = !rt.HasFreePartSlot;
                bool isPrimary = rt == primary;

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
                    string pips = new string('●', rt.PartCount) + new string('○', Mathf.Max(0, WeaponRuntime.MaxParts - rt.PartCount));
                    cardPips[slot].text = isFull
                        ? $"<color=#ffd479>{pips}\n<size=20>已满 ({rt.PartCount}/{WeaponRuntime.MaxParts})</size></color>"
                        : pips;
                }

                if (cardHints[slot] != null)
                {
                    cardHints[slot].color = bodyCol;
                    if (isFull)
                    {
                        cardHints[slot].text = MobilePlatform.IsTouchMode
                            ? "<color=#ffd479>点击替换配件</color>"
                            : $"<color=#ffd479>点击 / 按 {slot + 1}（替换配件）</color>";
                    }
                    else
                    {
                        cardHints[slot].text = MobilePlatform.IsTouchMode
                            ? (isPrimary ? "点击装备（主武器）" : "点击装备")
                            : (isPrimary ? $"点击 / 按 {slot + 1}（主武器）" : $"点击 / 按 {slot + 1}");
                    }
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

        private void RefreshReplaceSlots()
        {
            if (weaponContainerGo != null) weaponContainerGo.SetActive(false);
            if (slotContainerGo != null) slotContainerGo.SetActive(true);

            string weaponName = targetWeapon?.Source != null ? targetWeapon.Source.displayName : "武器";

            if (titleText != null)
            {
                titleText.text = $"替换「{weaponName}」的哪个配件？";
            }

            if (hintText != null)
            {
                string escAction = cameFromWeaponPick ? "Esc 返回上一步" : "Esc 取消";
                hintText.text = MobilePlatform.IsTouchMode
                    ? "点击要被替换掉的旧配件"
                    : $"点击要替换的旧配件 或 按 1~{WeaponRuntime.MaxParts} 选择    {escAction}";
            }

            if (cancelLabel != null) cancelLabel.text = cameFromWeaponPick ? "返回" : "取消";

            var equippedParts = targetWeapon != null ? targetWeapon.Parts : null;
            int activeCount = equippedParts != null ? Mathf.Min(equippedParts.Count, slotRects.Length) : 0;

            for (int i = 0; i < slotRects.Length; i++)
            {
                var oldPart = i < activeCount ? equippedParts[i] : null;
                bool has = oldPart != null;

                var cardGo = slotBgs[i] != null ? slotBgs[i].gameObject : null;
                if (cardGo != null) cardGo.SetActive(has);
                if (!has) continue;

                if (slotRects[i] != null)
                {
                    float x = (i - (activeCount - 1) * 0.5f) * (SlotCardW + SlotCardGap);
                    slotRects[i].anchoredPosition = new Vector2(x, 0f);
                }

                CardTier slotTier = UICardStyle.FromShop(oldPart.rarity);

                if (slotBgs[i] != null)
                {
                    slotBgs[i].sprite = SpriteFactory.Square;
                    slotBgs[i].color = UiFlatKit.ClearFill;
                }

                if (slotFaces[i] != null)
                {
                    slotFaces[i].sprite = UICardStyle.FaceSprite(slotTier, null);
                    slotFaces[i].color = Color.white;
                }

                if (slotBacks[i] != null)
                {
                    slotBacks[i].sprite = UICardStyle.BackSpriteFor(slotTier, null);
                    slotBacks[i].color = Color.white;
                }

                Color bodyCol = UICardStyle.BodyColor(slotTier);

                if (slotTitles[i] != null)
                {
                    slotTitles[i].color = UICardStyle.TitleColor(slotTier);
                    slotTitles[i].text = $"<color=#8fe0ff>{i + 1}</color>   {oldPart.displayName}";
                }

                if (slotIcons[i] != null)
                {
                    Sprite icon = UiFlatKit.PartIcon(oldPart);
                    slotIcons[i].sprite = icon != null ? icon : SpriteFactory.Diamond;
                    slotIcons[i].color = icon != null ? Color.white : UiFlatKit.RarityIconColor(oldPart.rarity);
                }

                if (slotTags[i] != null)
                {
                    slotTags[i].color = bodyCol;
                    string hex = UiFlatKit.RarityHex(oldPart.rarity);
                    slotTags[i].text = $"<color={hex}>[{UiFlatKit.RarityLabel(oldPart.rarity)} · {UiFlatKit.PartFitLabel(oldPart)}]</color>";
                }

                if (slotEffects[i] != null)
                {
                    slotEffects[i].color = bodyCol;
                    slotEffects[i].text = oldPart.BuildEffectText();
                }

                if (slotHints[i] != null)
                {
                    slotHints[i].color = new Color(1f, 0.85f, 0.50f, 0.95f);
                    slotHints[i].text = MobilePlatform.IsTouchMode ? "点击替换" : $"点击 / 按 {i + 1} 替换";
                }
            }

            for (int i = 0; i < slotRects.Length; i++)
            {
                if (slotBgs[i] == null || !slotBgs[i].gameObject.activeSelf) continue;
                UiFlatKit.PlayCardFlip(slotRects[i], slotBacks[i], slotFaces[i], slotContents[i], slotGroups[i], i * 0.035f);
            }
        }

        private string BuildIncomingSummary()
        {
            if (currentPart == null) return "";

            string hex = UiFlatKit.RarityHex(currentPart.rarity);
            string rarity = UiFlatKit.RarityLabel(currentPart.rarity);
            string fit = UiFlatKit.PartFitLabel(currentPart);
            string effect = currentPart.BuildEffectText();

            return string.IsNullOrEmpty(effect)
                ? $"新配件：<color={hex}>[{rarity} · {fit}] {currentPart.displayName}</color>"
                : $"新配件：<color={hex}>[{rarity} · {fit}] {currentPart.displayName}</color>    {effect}";
        }

        private void Update()
        {
            if (!open || Time.frameCount == openedAtFrame) return;

            if (UiModalStack.TryConsumeEscape(this))
            {
                HandleBackOrCancel();
                return;
            }

            if (mode == PanelMode.PickReplaceSlot)
            {
                int slotCount = targetWeapon != null ? Mathf.Min(targetWeapon.PartCount, slotRects.Length) : 0;
                int keyChoice = UiFlatKit.ChoiceInputGuard.PollNumberKey(slotCount);
                if (keyChoice >= 0) SelectReplaceSlot(keyChoice);
                return;
            }

            int weaponChoice = UiFlatKit.ChoiceInputGuard.PollNumberKey(cardRects.Length);
            if (weaponChoice >= 0) SelectSlot(weaponChoice);
        }

        private void OnCardClicked(int slot)
        {
            if (!open || mode != PanelMode.PickWeapon || !inputGuard.CanClick(0.20f)) return;
            SelectSlot(slot);
        }

        private void OnReplaceSlotClicked(int slotIndex)
        {
            if (!open || mode != PanelMode.PickReplaceSlot || !inputGuard.CanClick(0.20f)) return;
            SelectReplaceSlot(slotIndex);
        }

        private void OnCancelButtonClicked()
        {
            if (!open || !inputGuard.CanClick(0.15f)) return;
            HandleBackOrCancel();
        }

        private void HandleBackOrCancel()
        {
            if (mode == PanelMode.PickReplaceSlot && cameFromWeaponPick)
            {
                ReturnToWeaponPick();
                return;
            }

            Chosen(null, -1);
        }

        private void SelectSlot(int slot)
        {
            if (!open || mode != PanelMode.PickWeapon || Time.frameCount == openedAtFrame) return;
            if (slot < 0 || slot >= slotToCandidate.Length) return;

            int cand = slotToCandidate[slot];
            if (cand >= candidates.Count) return;

            var rt = candidates[cand];
            if (rt == null || rt.Source == null) return;

            if (rt.HasFreePartSlot)
            {
                Chosen(rt.Source, -1);
                return;
            }

            EnterReplaceMode(rt);
        }

        private void SelectReplaceSlot(int slotIndex)
        {
            if (!open || mode != PanelMode.PickReplaceSlot || Time.frameCount == openedAtFrame) return;
            if (targetWeapon == null || targetWeapon.Source == null) return;
            if (slotIndex < 0 || slotIndex >= targetWeapon.PartCount) return;

            Chosen(targetWeapon.Source, slotIndex);
        }

        private void Chosen(WeaponConfig weapon, int replaceSlotIndex)
        {
            var callback = onChosen;
            onChosen = null;
            currentPart = null;
            targetWeapon = null;
            cameFromWeaponPick = false;
            mode = PanelMode.PickWeapon;
            candidates.Clear();

            Close();
            callback?.Invoke(weapon, replaceSlotIndex);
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
                safeRt, "Title", "装到哪把武器？", 42, new Color(0.78f, 0.93f, 1f), TextAnchor.MiddleCenter,
                new Vector2(0f, 0.89f), new Vector2(1f, 0.965f),
                new Vector2(30f, 0f), new Vector2(-30f, 0f));

            subtitleText = UiFlatKit.CreateAnchoredText(
                safeRt, "IncomingSummary", "", 24, new Color(0.88f, 0.94f, 1f, 0.92f), TextAnchor.MiddleCenter,
                new Vector2(0.04f, 0.825f), new Vector2(0.96f, 0.888f),
                Vector2.zero, Vector2.zero, wrap: true, truncateVertical: true);

            var cardsArea = UiFlatKit.CreateRect(safeRt, "CardsArea");
            UiFlatKit.SetAnchoredRect(cardsArea, new Vector2(0f, 0.16f), new Vector2(1f, 0.815f), Vector2.zero, Vector2.zero);

            var cardsContainer = UiFlatKit.CreateRect(cardsArea, "CardsContainer");
            cardsContainer.anchorMin = new Vector2(0.5f, 0.5f);
            cardsContainer.anchorMax = new Vector2(0.5f, 0.5f);
            cardsContainer.pivot = new Vector2(0.5f, 0.5f);
            cardsContainer.sizeDelta = new Vector2(1600f, 620f);
            cardsContainer.anchoredPosition = Vector2.zero;
            UiFitBox.Attach(cardsContainer, 1600f, 620f, 24f, 12f);
            weaponContainerGo = cardsContainer.gameObject;

            for (int i = 0; i < MaxWeaponCards; i++)
            {
                BuildCard(cardsContainer, i, WeaponCardW, WeaponCardH, (i - 1.5f) * (WeaponCardW + WeaponCardGap));
            }

            var replaceContainer = UiFlatKit.CreateRect(cardsArea, "ReplaceSlotsContainer");
            replaceContainer.anchorMin = new Vector2(0.5f, 0.5f);
            replaceContainer.anchorMax = new Vector2(0.5f, 0.5f);
            replaceContainer.pivot = new Vector2(0.5f, 0.5f);
            replaceContainer.sizeDelta = new Vector2(1760f, 560f);
            replaceContainer.anchoredPosition = Vector2.zero;
            UiFitBox.Attach(replaceContainer, 1760f, 560f, 24f, 12f);
            slotContainerGo = replaceContainer.gameObject;

            for (int i = 0; i < WeaponRuntime.MaxParts; i++)
            {
                BuildReplaceSlotCard(replaceContainer, i, SlotCardW, SlotCardH, (i - 2f) * (SlotCardW + SlotCardGap));
            }

            slotContainerGo.SetActive(false);

            hintText = UiFlatKit.CreateAnchoredText(
                safeRt, "Hint", "点击武器卡片 或 按 1~4 选择    Esc 取消", 24, new Color(1f, 1f, 1f, 0.65f),
                TextAnchor.MiddleCenter, new Vector2(0f, 0.105f), new Vector2(1f, 0.15f),
                new Vector2(20f, 0f), new Vector2(-20f, 0f));

            var cancelBtn = UiFlatKit.CreateFlatButton(
                safeRt, "取消", 28, new Vector2(210f, 58f), OnCancelButtonClicked,
                UiFlatKit.BorderSubtle, new Color(0.08f, 0.12f, 0.20f, 0.88f));
            cancelLabel = cancelBtn.GetComponentInChildren<Text>();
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
                card, "Pips", "", 28, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.06f, 0.25f), new Vector2(0.94f, 0.42f), Vector2.zero, Vector2.zero, wrap: true);

            cardHints[index] = UiFlatKit.CreateAnchoredText(
                card, "Hint", "", 23, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.06f, 0.08f), new Vector2(0.94f, 0.22f), Vector2.zero, Vector2.zero, wrap: true);
        }

        private void BuildReplaceSlotCard(Transform parent, int index, float width, float height, float offsetX)
        {
            int captured = index;
            var parts = UiFlatKit.CreateFlipCard(
                parent, $"PartSlotCard{index + 1}", width, height, offsetX,
                () => OnReplaceSlotClicked(captured), UiFlatKit.AccentBlue, Color.white);

            slotBgs[index] = parts.Bg;
            slotRects[index] = parts.Rect;
            slotGroups[index] = parts.Group;
            slotBacks[index] = parts.Back;
            slotFaces[index] = parts.Face;
            slotContents[index] = parts.ContentGroup;

            var card = parts.ContentRoot;

            slotTitles[index] = UiFlatKit.CreateAnchoredText(
                card, "Title", "", 24, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.05f, 0.78f), new Vector2(0.95f, 0.96f),
                Vector2.zero, Vector2.zero, wrap: true, truncateVertical: true);

            var iconGo = new GameObject("Icon");
            iconGo.transform.SetParent(card, false);
            var icon = iconGo.AddComponent<Image>();
            icon.sprite = SpriteFactory.Diamond;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            var iconRt = icon.rectTransform;
            iconRt.anchorMin = new Vector2(0.5f, 0.64f);
            iconRt.anchorMax = new Vector2(0.5f, 0.64f);
            iconRt.pivot = new Vector2(0.5f, 0.5f);
            iconRt.sizeDelta = new Vector2(110f, 110f);
            iconRt.anchoredPosition = Vector2.zero;
            slotIcons[index] = icon;

            slotTags[index] = UiFlatKit.CreateAnchoredText(
                card, "Tag", "", 19, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.06f, 0.45f), new Vector2(0.94f, 0.53f),
                Vector2.zero, Vector2.zero, wrap: true, truncateVertical: true);

            slotEffects[index] = UiFlatKit.CreateAnchoredText(
                card, "Effect", "", 19, Color.white, TextAnchor.UpperCenter,
                new Vector2(0.06f, 0.14f), new Vector2(0.94f, 0.44f),
                Vector2.zero, Vector2.zero, wrap: true, truncateVertical: true);

            slotHints[index] = UiFlatKit.CreateAnchoredText(
                card, "Hint", "", 19, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.06f, 0.03f), new Vector2(0.94f, 0.12f),
                Vector2.zero, Vector2.zero);
        }
    }
}
