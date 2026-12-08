using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Campus
{
    /// <summary>
    /// 升级三选一面板：负责展示 RewardDraftService 生成的 3 张竖卡、处理点击/1-2-3 快捷键、
    /// 二级模态窗（换武器 / 装配件）协作与排队续接。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TalentPanel : MonoBehaviour
    {
        private PlayerController player;

        private GameObject overlay;
        private Text titleText;
        private Text summaryText;
        private Text hintText;
        private Button skipButton;
        private UiFlatKit.ChoiceInputGuard inputGuard;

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

        private readonly List<RewardOption> current = new List<RewardOption>(3);

        private int pendingLevelUps;
        private bool open;
        private bool startingCorePick;
        private int drawGeneration;
        private int stuckFrames;

        private static TalentPanel Current;

        /// <summary>升级面板是否正在显示（给暂停菜单判断用）。</summary>
        public static bool IsOpen => Current != null && Current.open;

        /// <summary>BOSS 奖励加成透传（真实状态归属 RewardDraftService）。</summary>
        public static bool BossRewardBoost
        {
            get => RewardDraftService.BossRewardBoost;
            set => RewardDraftService.BossRewardBoost = value;
        }

        private TalentState Talents => player != null ? player.Talents : TalentState.Current;

        private bool CanSkip => !startingCorePick;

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
            var canvasRt = UiFlatKit.CreateOverlayCanvas(transform, "TalentCanvas", 100, withSafeArea: false);
            var safeRt = UiFlatKit.CreateChoiceScrim(canvasRt, new Color(0.04f, 0.06f, 0.12f, 0.86f), out overlay);

            titleText = UiFlatKit.CreateAnchoredText(
                safeRt, "TitleText", "升级 · 选择一项", 48, new Color(0.70f, 0.92f, 1f), TextAnchor.MiddleCenter,
                new Vector2(0f, 0.89f), new Vector2(1f, 0.965f),
                new Vector2(40f, 0f), new Vector2(-40f, 0f));

            // 三张竖卡装入等比防裁切容器（UiFitBox）
            var cardsArea = UiFlatKit.CreateRect(safeRt, "CardsArea");
            UiFlatKit.SetAnchoredRect(cardsArea, new Vector2(0f, 0.195f), new Vector2(1f, 0.885f), Vector2.zero, Vector2.zero);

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
                BuildCard(cardsContainer, i, cardW, cardH, (i - 1) * (cardW + gap));
            }

            summaryText = UiFlatKit.CreateAnchoredText(
                safeRt, "SummaryText", "", 24, new Color(0.8f, 0.9f, 1f, 0.65f), TextAnchor.MiddleCenter,
                new Vector2(0f, 0.14f), new Vector2(1f, 0.19f),
                new Vector2(20f, 0f), new Vector2(-20f, 0f));

            hintText = UiFlatKit.CreateAnchoredText(
                safeRt, "HintText", "点击卡片 或 按 1 / 2 / 3 选择", 24, new Color(1f, 1f, 1f, 0.55f), TextAnchor.MiddleCenter,
                new Vector2(0f, 0.095f), new Vector2(1f, 0.138f),
                new Vector2(20f, 0f), new Vector2(-20f, 0f));

            skipButton = UiFlatKit.CreateFlatButton(
                safeRt, "跳过", 28, new Vector2(210f, 56f), OnSkipClicked,
                UiFlatKit.BorderSubtle, new Color(0.08f, 0.12f, 0.20f, 0.88f));
            var skipRt = (RectTransform)skipButton.transform;
            skipRt.anchorMin = new Vector2(0.5f, 0.052f);
            skipRt.anchorMax = new Vector2(0.5f, 0.052f);
            skipRt.pivot = new Vector2(0.5f, 0.5f);
            skipRt.anchoredPosition = Vector2.zero;

            overlay.SetActive(false);
        }

        private void BuildCard(Transform parent, int index, float width, float height, float offsetX)
        {
            int captured = index;
            var parts = UiFlatKit.CreateFlipCard(
                parent, $"Card{index + 1}", width, height, offsetX,
                () => OnCardClicked(captured), UiFlatKit.AccentBlue, new Color(1f, 1f, 1f, 0.05f));

            cardBgs[index] = parts.Bg;
            cardGroups[index] = parts.Group;
            cardRects[index] = parts.Rect;
            cardBacks[index] = parts.Back;
            cardFaces[index] = parts.Face;
            cardContents[index] = parts.ContentGroup;

            var card = parts.ContentRoot;

            optionTitles[index] = UiFlatKit.CreateAnchoredText(
                card, "Title", "", 26, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.05f, 0.835f), new Vector2(0.95f, 0.99f),
                Vector2.zero, Vector2.zero, wrap: true, truncateVertical: true);

            optionIcons[index] = CreateIcon(card, "Icon", 0.70f, 120f);

            optionComments[index] = UiFlatKit.CreateAnchoredText(
                card, "Comment", "", 21, new Color(0.75f, 0.80f, 0.88f, 0.9f), TextAnchor.MiddleCenter,
                new Vector2(0.06f, 0.50f), new Vector2(0.94f, 0.62f),
                Vector2.zero, Vector2.zero, wrap: true, truncateVertical: true);

            optionEffects[index] = UiFlatKit.CreateAnchoredText(
                card, "Effect", "", 21, new Color(0.72f, 0.88f, 1f), TextAnchor.UpperCenter,
                new Vector2(0.06f, 0.02f), new Vector2(0.94f, 0.49f),
                Vector2.zero, Vector2.zero, wrap: true, truncateVertical: true);
        }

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

        // ════════════════════════════════════════════════════
        //  事件与对外入口
        // ════════════════════════════════════════════════════

        private void OnEnable()
        {
            GameEvents.LevelUp += OnLevelUp;
        }

        private void OnDisable()
        {
            GameEvents.LevelUp -= OnLevelUp;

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
            RewardDraftService.ResetStatic();
        }

        private void OnLevelUp(int newLevel, float intoLevel, float xpToNext)
        {
            pendingLevelUps++;
            if (TrainingGround.SuppressAutoLevelUp) return;
            if (!open) ShowNext();
        }

        /// <summary>BOSS 掉落：武器权重更高、更容易出高稀有度。</summary>
        public static void GrantBossChoice()
        {
            RewardDraftService.GrantBossBoost();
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

        /// <summary>保持兼容转发：实际实现已统一收归 UiFlatKit。</summary>
        internal static string FormatRankValue(TalentEffect effect, float value)
            => UiFlatKit.FormatRankValue(effect, value);

        /// <summary>保持兼容转发：实际实现已统一收归 UiFlatKit。</summary>
        internal static Sprite CoreEmblem(TalentCore core)
            => UiFlatKit.CoreEmblem(core);

        // ════════════════════════════════════════════════════
        //  候选构建（薄转发至 RewardDraftService，保留探针与测试反射契约）
        // ════════════════════════════════════════════════════

        private void BuildCandidates()
        {
            int level = PlayerController.Instance != null ? PlayerController.Instance.Level : 1;
            startingCorePick = RewardDraftService.BuildCandidates(
                Talents, level, current, () => Talents, AcquireWeapon, AcquirePart);
        }

        private RewardOption MakeNewCoreOption(TalentState talents)
            => RewardDraftService.MakeNewCoreOption(talents, () => Talents);

        private RewardOption MakeTalentOption(TalentNode node)
            => RewardDraftService.MakeTalentOption(node, Talents, () => Talents);

        private void AcquireWeapon(WeaponConfig weapon)
        {
            WeaponSwapPanel.Acquire(weapon, ContinueAfterModal, ReopenCurrentChoice);
        }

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

            PartAssignPanel.Request(part, receivers, (weapon, replaceIndex) =>
            {
                if (weapon != null)
                {
                    var currentCtl = WeaponController.Instance;
                    string err = replaceIndex >= 0
                        ? currentCtl?.ReplacePart(weapon, replaceIndex, part)
                        : currentCtl?.AddPart(weapon, part);

                    if (err != null)
                    {
                        Debug.LogWarning($"[配件] 安装/替换失败：{err}");
                        if (self != null) self.ReopenCurrentChoice();
                        return;
                    }

                    if (self != null) self.ContinueAfterModal();
                }
                else
                {
                    if (self != null) self.ReopenCurrentChoice();
                }
            });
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
            catch (Exception ex)
            {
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

                if (optionTitles[i] != null) optionTitles[i].text = $"<color=#8fe0ff>{i + 1}</color>   {option.title}";
                if (optionComments[i] != null) optionComments[i].text = string.IsNullOrEmpty(option.comment) ? "" : option.comment;
                if (optionEffects[i] != null) optionEffects[i].text = option.effect;

                RefreshOptionIcon(i, option);
            }

            if (summaryText != null) summaryText.text = BuildSummary();

            OpenPanel();
            PlayIntro();
        }

        private void ApplyCardLook(int i, RewardOption option)
        {
            CardTier tier = option != null ? option.tier : CardTier.Normal;
            string theme = option != null ? option.theme : null;

            if (cardBgs[i] != null)
            {
                cardBgs[i].sprite = SpriteFactory.Square;
                cardBgs[i].color = UiFlatKit.ClearFill;
            }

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

        private void PlayIntro()
        {
            for (int i = 0; i < 3; i++)
            {
                UiFlatKit.PlayCardFlip(cardRects[i], cardBacks[i], cardFaces[i], cardContents[i], cardGroups[i], i * 0.045f);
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

        private void RefreshOptionIcon(int index, RewardOption option)
        {
            var image = optionIcons[index];
            if (image == null) return;

            if (option != null && option.icon != null)
            {
                image.sprite = option.icon;
                image.color = Color.white;
                return;
            }

            image.sprite = SpriteFactory.Diamond;
            image.color = option != null ? option.iconColor : new Color(1f, 1f, 1f, 0f);
        }

        private void HideOptionIcon(int index)
        {
            var image = optionIcons[index];
            if (image != null) image.color = new Color(1f, 1f, 1f, 0f);
        }

        // ════════════════════════════════════════════════════
        //  开关 / 选择 / 看门狗
        // ════════════════════════════════════════════════════

        private void OpenPanel()
        {
            Sfx.Play(Sfx.RewardShow);

            if (hintText != null)
            {
                hintText.text = MobilePlatform.IsTouchMode ? "点击卡片选择" : "点击卡片 或 按 1 / 2 / 3 选择";
            }

            if (skipButton != null)
            {
                skipButton.gameObject.SetActive(CanSkip);
            }

            inputGuard.MarkOpened();
            if (open) return;

            open = true;
            UiModalStack.Push(this);

            if (overlay != null)
            {
                overlay.SetActive(true);
                var cg = overlay.GetComponent<CanvasGroup>();
                if (cg == null) cg = overlay.AddComponent<CanvasGroup>();
                if (cg != null) cg.alpha = 1f;
            }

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
            if (!open || inputGuard.IsSameFrame || !UiModalStack.IsTop(this)) return;

            int keyChoice = UiFlatKit.ChoiceInputGuard.PollNumberKey(3);
            if (keyChoice >= 0) Choose(keyChoice);
        }

        private void OnCardClicked(int index)
        {
            if (!open || !inputGuard.CanClick(0.22f)) return;
            Choose(index);
        }

        private void OnSkipClicked()
        {
            if (!open || !CanSkip || !inputGuard.CanClick(0.22f)) return;
            CloseAndContinue();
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

            bool modalPending = option != null && option.opensModal;
            int genBefore = drawGeneration;

            try
            {
                option?.apply?.Invoke();
            }
            catch (Exception ex)
            {
                Debug.LogError("[奖励] 选项执行异常：" + ex);
                ContinueAfterModal();
                return;
            }

            if (modalPending)
            {
                if (UiModalStack.IsAnySubModalOpen)
                {
                    HideForModal();
                    return;
                }

                if (drawGeneration != genBefore || !open) return;
                CloseAndContinue();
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

        private void HideForModal()
        {
            if (overlay != null) overlay.SetActive(false);
            open = false;
        }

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

            RelicPanel.TryShowPending();
        }

        private void WatchdogTick()
        {
            if (open)
            {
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

            if (TrainingGround.SuppressAutoLevelUp || pendingLevelUps <= 0 || GamePause.IsPaused) return;

            stuckFrames++;
            if (stuckFrames < 30) return;

            stuckFrames = 0;
            Debug.LogWarning("[兜底] 升级面板已隐藏但奖励未发完，自动续接。");
            ShowNext();
        }

        private void CloseAndContinue()
        {
            RestoreTimeScale();

            if (pendingLevelUps > 0)
            {
                ShowNext();
                return;
            }

            RelicPanel.TryShowPending();
        }
    }
}
