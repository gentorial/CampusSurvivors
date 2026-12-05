using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Campus
{
    /// <summary>
    /// 局内背包（统一入口：Tab / B / I 与右上角书包按钮，Esc 关闭）。
    ///
    /// 视觉与结构严格对齐 Docs/Design/ui_prototype.html 定稿：
    ///  · 纯直角、零无意义底色块、纯留白两栏分区；
    ///  · 顶栏只留「背包」+ 角色紧凑信息条（悬停展开 8 项实时属性）；
    ///  · 左侧 4 把武器 + 每把 5 个配件图标格，右侧 3 元素核心 + 已点节点 + 圣遗物图标格；
    ///  · 全部详细数值与效果通过全局 UiHoverTooltip 悬停展示，不重复已显示信息。
    /// </summary>
    [DefaultExecutionOrder(1600)]
    public sealed class BackpackPanel : MonoBehaviour
    {
        private const int WeaponSlotCount = 4;
        private const int CoreSlotCount = 3;
        private const int RelicDisplaySlots = 10;

        public static BackpackPanel Instance { get; private set; }

        public bool IsOpen => open;

        private GameObject overlay;
        private bool open;
        private int selectedCoreIndex;

        // 顶栏角色条
        private Image heroAvatarImg;
        private Text heroLevelText;
        private RectTransform heroHpFillRt;
        private Text heroHpText;
        private Text heroMapText;
        private UiHoverTrigger heroHover;

        // 左侧武器行
        private sealed class WeaponRowView
        {
            public GameObject RowGo;
            public Image RowHit;
            public UiHoverTrigger RowHover;
            public UiFlatKit.BorderedBox WeaponBox;
            public Image WeaponIcon;
            public Text WeaponName;
            public Text WeaponLevel;
            public readonly UiFlatKit.BorderedBox[] PartBoxes = new UiFlatKit.BorderedBox[WeaponRuntime.MaxParts];
            public readonly Image[] PartIcons = new Image[WeaponRuntime.MaxParts];
            public readonly UiHoverTrigger[] PartHovers = new UiHoverTrigger[WeaponRuntime.MaxParts];
        }

        private readonly WeaponRowView[] weaponRows = new WeaponRowView[WeaponSlotCount];

        // 右上核心槽 + 节点列表
        private sealed class CoreSlotView
        {
            public UiFlatKit.BorderedBox Box;
            public Image Icon;
            public Text Label;
            public Button Button;
            public UiHoverTrigger Hover;
        }

        private readonly CoreSlotView[] coreSlots = new CoreSlotView[CoreSlotCount];
        private RectTransform nodeScrollContent;
        private readonly List<GameObject> spawnedNodes = new List<GameObject>(16);

        // 右下圣遗物格
        private sealed class RelicSlotView
        {
            public UiFlatKit.BorderedBox Box;
            public Image Icon;
            public UiHoverTrigger Hover;
        }

        private readonly RelicSlotView[] relicSlots = new RelicSlotView[RelicDisplaySlots];

        public static BackpackPanel Create(Transform parent)
        {
            var go = new GameObject("[BackpackPanel]");
            go.transform.SetParent(parent, false);

            var panel = go.AddComponent<BackpackPanel>();
            panel.Build();

            Instance = panel;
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

        // ════════════════════════════════════════════════════
        //  UI 搭建（1920×1080，居中 1680×920 无框安全区）
        // ════════════════════════════════════════════════════

        private void Build()
        {
            var canvasGo = new GameObject("BackpackCanvas");
            canvasGo.transform.SetParent(transform, false);

            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 110;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            var safeRt = UiFlatKit.CreateRect(canvasGo.transform, "SafeArea");
            UiFlatKit.Stretch(safeRt);
            safeRt.gameObject.AddComponent<SafeAreaFitter>();

            // 全屏暗幕
            var bgGo = new GameObject("Overlay");
            bgGo.transform.SetParent(safeRt, false);

            var scrim = bgGo.AddComponent<Image>();
            scrim.sprite = SpriteFactory.Square;
            scrim.color = UiFlatKit.ScrimBg;
            UiFlatKit.Stretch(scrim.rectTransform);
            overlay = bgGo;

            // 居中内容区 1680×920
            var container = UiFlatKit.CreateRect(bgGo.transform, "Container");
            container.anchorMin = new Vector2(0.5f, 0.5f);
            container.anchorMax = new Vector2(0.5f, 0.5f);
            container.pivot = new Vector2(0.5f, 0.5f);
            container.sizeDelta = new Vector2(1680f, 920f);
            container.anchoredPosition = Vector2.zero;
            UiFitBox.Attach(container, 1680f, 920f);

            BuildHeader(container);
            BuildBody(container);

            overlay.SetActive(false);
        }

        private void BuildHeader(RectTransform parent)
        {
            var header = UiFlatKit.CreateRect(parent, "Header");
            SetTopRect(header, 0f, 0f, 1680f, 64f);

            // 左侧标题：只留「背包」二字
            var title = UiFlatKit.CreateText(header, "Title", "背包", 42, UiFlatKit.TextMain, TextAnchor.MiddleLeft);
            SetTopRect(title.rectTransform, 0f, 0f, 120f, 52f);

            // 紧凑角色条（无底色块，悬停展开 8 项实时属性）
            var heroHitGo = new GameObject("HeroStrip");
            heroHitGo.transform.SetParent(header, false);
            var heroHit = heroHitGo.AddComponent<Image>();
            heroHit.sprite = SpriteFactory.Square;
            heroHit.color = UiFlatKit.ClearFill;
            heroHit.raycastTarget = true;
            SetTopRect(heroHit.rectTransform, 148f, 0f, 560f, 54f);
            heroHover = UiHoverTrigger.Attach(heroHitGo, null);

            var avatarBox = UiFlatKit.CreateBorderedBox(
                heroHitGo.transform, "Avatar", UiFlatKit.ClearFill, UiFlatKit.BorderSubtle, 1f);
            SetTopRect(avatarBox.Root, 0f, -1f, 52f, 52f);

            var avGo = new GameObject("Img");
            avGo.transform.SetParent(avatarBox.Root, false);
            heroAvatarImg = avGo.AddComponent<Image>();
            heroAvatarImg.sprite = UiFlatKit.PlayerAvatarSprite();
            heroAvatarImg.preserveAspect = true;
            heroAvatarImg.raycastTarget = false;
            var avRt = heroAvatarImg.rectTransform;
            avRt.anchorMin = new Vector2(0.5f, 0.5f);
            avRt.anchorMax = new Vector2(0.5f, 0.5f);
            avRt.sizeDelta = new Vector2(40f, 40f);

            heroLevelText = UiFlatKit.CreateText(heroHitGo.transform, "Lv", "Lv.1", 24, Color.white, TextAnchor.MiddleLeft);
            SetTopRect(heroLevelText.rectTransform, 68f, 0f, 92f, 52f);

            // 直角红血条
            var hpBox = UiFlatKit.CreateBorderedBox(
                heroHitGo.transform, "HpBar", new Color(0f, 0f, 0f, 0.48f), new Color(1f, 1f, 1f, 0.25f), 1f);
            SetTopRect(hpBox.Root, 166f, -15f, 184f, 24f);

            var fillGo = new GameObject("FillBar");
            fillGo.transform.SetParent(hpBox.Root, false);
            var fillImg = fillGo.AddComponent<Image>();
            fillImg.sprite = SpriteFactory.Square;
            fillImg.color = new Color(0.85f, 0.275f, 0.30f, 1f);
            fillImg.raycastTarget = false;
            heroHpFillRt = fillImg.rectTransform;
            heroHpFillRt.anchorMin = Vector2.zero;
            heroHpFillRt.anchorMax = Vector2.one;
            heroHpFillRt.offsetMin = new Vector2(1f, 1f);
            heroHpFillRt.offsetMax = new Vector2(-1f, -1f);
            fillGo.transform.SetAsFirstSibling();

            heroHpText = UiFlatKit.CreateText(hpBox.Root, "HpTxt", "100 / 100", 14, Color.white, TextAnchor.MiddleCenter);
            UiFlatKit.Stretch(heroHpText.rectTransform);

            heroMapText = UiFlatKit.CreateText(heroHitGo.transform, "Map", "", 19, UiFlatKit.AccentGold, TextAnchor.MiddleLeft);
            SetTopRect(heroMapText.rectTransform, 368f, 0f, 190f, 52f);

            // 右侧返回按钮
            var backBtn = UiFlatKit.CreateFlatButton(header, "返回", 22, new Vector2(104f, 44f), Close);
            var brt = (RectTransform)backBtn.transform;
            brt.anchorMin = new Vector2(1f, 1f);
            brt.anchorMax = new Vector2(1f, 1f);
            brt.pivot = new Vector2(1f, 1f);
            brt.anchoredPosition = new Vector2(0f, -4f);

            // 顶栏底部分割线
            var div = UiFlatKit.CreateDivider(header, "Divider", UiFlatKit.Divider);
            SetTopRect(div.rectTransform, 0f, -63f, 1680f, 1f);
        }

        private void BuildBody(RectTransform parent)
        {
            const float bodyTop = -108f; // 64px header + 44px 留白

            // ── 左栏：武器（宽 890）──
            var leftCol = UiFlatKit.CreateRect(parent, "WeaponsCol");
            SetTopRect(leftCol, 0f, bodyTop, 890f, 812f);

            var wHeading = UiFlatKit.CreateText(leftCol, "Heading", "武器", 21, UiFlatKit.TextSub);
            SetTopRect(wHeading.rectTransform, 0f, 0f, 200f, 28f);

            for (int i = 0; i < WeaponSlotCount; i++)
            {
                weaponRows[i] = BuildWeaponRow(leftCol, i, -50f - i * 144f);
            }

            // ── 右栏：核心（上）+ 圣遗物（下），间距 96px ──
            const float rightX = 986f;
            const float rightW = 694f;

            var coreCol = UiFlatKit.CreateRect(parent, "CoresCol");
            SetTopRect(coreCol, rightX, bodyTop, rightW, 360f);

            var cHeading = UiFlatKit.CreateText(coreCol, "Heading", "核心", 21, UiFlatKit.TextSub);
            SetTopRect(cHeading.rectTransform, 0f, 0f, 200f, 28f);

            for (int i = 0; i < CoreSlotCount; i++)
            {
                coreSlots[i] = BuildCoreSlot(coreCol, i, i * 214f, -50f);
            }

            var nodeScroll = UiFlatKit.CreateVerticalScroll(coreCol, "NodeScroll", out nodeScrollContent);
            SetTopRect((RectTransform)nodeScroll.transform, 0f, -150f, rightW, 210f);

            // 右下：圣遗物
            var relicCol = UiFlatKit.CreateRect(parent, "RelicsCol");
            SetTopRect(relicCol, rightX, bodyTop - 416f, rightW, 396f);

            var rHeading = UiFlatKit.CreateText(relicCol, "Heading", "圣遗物", 21, UiFlatKit.AccentGold);
            SetTopRect(rHeading.rectTransform, 0f, 0f, 200f, 28f);

            for (int i = 0; i < RelicDisplaySlots; i++)
            {
                int col = i % 5;
                int row = i / 5;
                relicSlots[i] = BuildRelicSlot(relicCol, i, col * 112f, -50f - row * 112f);
            }
        }

        private WeaponRowView BuildWeaponRow(RectTransform parent, int index, float y)
        {
            var view = new WeaponRowView();

            var rowRt = UiFlatKit.CreateRect(parent, "WeaponRow_" + index);
            SetTopRect(rowRt, 0f, y, 890f, 112f);
            view.RowGo = rowRt.gameObject;

            // 武器悬停热区仅覆盖左侧 0..410，与右侧配件格互不重叠，避免父子 Hover 抢焦点
            var hitGo = new GameObject("WeaponHit");
            hitGo.transform.SetParent(rowRt, false);
            var hit = hitGo.AddComponent<Image>();
            hit.sprite = SpriteFactory.Square;
            hit.color = UiFlatKit.ClearFill;
            hit.raycastTarget = true;
            SetTopRect(hit.rectTransform, 0f, 0f, 410f, 112f);
            view.RowHit = hit;
            view.RowHover = UiHoverTrigger.Attach(hitGo, null);

            // 96×96 武器图标格
            var iconBox = UiFlatKit.CreateBorderedBox(rowRt, "IconBox", UiFlatKit.ClearFill, UiFlatKit.BorderEmpty, 1f);
            SetTopRect(iconBox.Root, 0f, -8f, 96f, 96f);
            view.WeaponBox = iconBox;

            var imgGo = new GameObject("Icon");
            imgGo.transform.SetParent(iconBox.Root, false);
            var icon = imgGo.AddComponent<Image>();
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            var irt = icon.rectTransform;
            irt.anchorMin = new Vector2(0.5f, 0.5f);
            irt.anchorMax = new Vector2(0.5f, 0.5f);
            irt.sizeDelta = new Vector2(72f, 72f);
            view.WeaponIcon = icon;

            // 武器名 + 等级
            view.WeaponName = UiFlatKit.CreateText(rowRt, "Name", "", 26, Color.white, TextAnchor.MiddleLeft);
            SetTopRect(view.WeaponName.rectTransform, 116f, -18f, 280f, 36f);

            view.WeaponLevel = UiFlatKit.CreateText(rowRt, "Lv", "", 17, UiFlatKit.AccentGold, TextAnchor.MiddleLeft);
            SetTopRect(view.WeaponLevel.rectTransform, 116f, -58f, 160f, 26f);

            // 右侧 5 个 82×82 配件槽（起始 x = 424，5*82 + 4*14 = 466 → 424+466 = 890）
            for (int p = 0; p < WeaponRuntime.MaxParts; p++)
            {
                float px = 424f + p * 96f;
                var pBox = UiFlatKit.CreateBorderedBox(
                    rowRt, "Part_" + p, UiFlatKit.ClearFill, UiFlatKit.BorderEmpty, 1f, raycastTarget: true);
                SetTopRect(pBox.Root, px, -15f, 82f, 82f);

                view.PartBoxes[p] = pBox;

                var pImgGo = new GameObject("Img");
                pImgGo.transform.SetParent(pBox.Root, false);
                var pImg = pImgGo.AddComponent<Image>();
                pImg.preserveAspect = true;
                pImg.raycastTarget = false;
                var prt = pImg.rectTransform;
                prt.anchorMin = new Vector2(0.5f, 0.5f);
                prt.anchorMax = new Vector2(0.5f, 0.5f);
                prt.sizeDelta = new Vector2(60f, 60f);
                view.PartIcons[p] = pImg;

                view.PartHovers[p] = UiHoverTrigger.Attach(pBox.Root.gameObject, null);
            }

            return view;
        }

        private CoreSlotView BuildCoreSlot(RectTransform parent, int index, float x, float y)
        {
            var box = UiFlatKit.CreateBorderedBox(
                parent, "CoreSlot_" + index, UiFlatKit.ClearFill, UiFlatKit.BorderEmpty, 1f, raycastTarget: true);
            SetTopRect(box.Root, x, y, 196f, 76f);

            var btn = box.Root.gameObject.AddComponent<Button>();
            btn.targetGraphic = box.Fill;
            btn.transition = Selectable.Transition.None;

            int captured = index;
            btn.onClick.AddListener(() => SelectCore(captured));

            var imgGo = new GameObject("Icon");
            imgGo.transform.SetParent(box.Root, false);
            var img = imgGo.AddComponent<Image>();
            img.preserveAspect = true;
            img.raycastTarget = false;
            SetTopRect(img.rectTransform, 14f, -12f, 52f, 52f);

            var label = UiFlatKit.CreateText(box.Root, "Label", "", 20, Color.white, TextAnchor.MiddleLeft);
            SetTopRect(label.rectTransform, 78f, 0f, 110f, 76f);

            return new CoreSlotView
            {
                Box = box,
                Icon = img,
                Label = label,
                Button = btn,
                Hover = UiHoverTrigger.Attach(box.Root.gameObject, null),
            };
        }

        private RelicSlotView BuildRelicSlot(RectTransform parent, int index, float x, float y)
        {
            var box = UiFlatKit.CreateBorderedBox(
                parent, "RelicSlot_" + index, UiFlatKit.ClearFill, UiFlatKit.BorderEmpty, 1f, raycastTarget: true);
            SetTopRect(box.Root, x, y, 96f, 96f);

            var imgGo = new GameObject("Icon");
            imgGo.transform.SetParent(box.Root, false);
            var img = imgGo.AddComponent<Image>();
            img.preserveAspect = true;
            img.raycastTarget = false;
            var irt = img.rectTransform;
            irt.anchorMin = new Vector2(0.5f, 0.5f);
            irt.anchorMax = new Vector2(0.5f, 0.5f);
            irt.sizeDelta = new Vector2(70f, 70f);

            return new RelicSlotView
            {
                Box = box,
                Icon = img,
                Hover = UiHoverTrigger.Attach(box.Root.gameObject, null),
            };
        }

        // ════════════════════════════════════════════════════
        //  输入与开关
        // ════════════════════════════════════════════════════

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.I) || Input.GetKeyDown(KeyCode.B) || Input.GetKeyDown(KeyCode.Tab))
            {
                if (open) Close();
                else if (CanOpen()) Open();
                return;
            }

            if (open && UiModalStack.TryConsumeEscape(this))
            {
                Close();
            }
        }

        private static bool CanOpen()
        {
            return !GameMenu.IsTitleOpen && !UiModalStack.IsAnyOpen && !GamePause.IsPaused;
        }

        public void Toggle()
        {
            if (open) Close();
            else if (CanOpen()) Open();
        }

        private void Open()
        {
            open = true;
            overlay.SetActive(true);
            UiModalStack.Push(this);
            Refresh();
        }

        private void Close()
        {
            if (!open) return;

            open = false;
            UiHoverTooltip.Hide();
            if (overlay != null) overlay.SetActive(false);
            UiModalStack.Pop(this);
        }

        private void SelectCore(int index)
        {
            var talents = TalentState.Current;
            if (talents == null || talents.Trees == null || index < 0 || index >= talents.Trees.Count) return;

            Sfx.Play(Sfx.UiClick, 0.40f);
            selectedCoreIndex = index;
            RefreshCores();
        }

        // ════════════════════════════════════════════════════
        //  数据刷新（全部读真实运行时状态）
        // ════════════════════════════════════════════════════

        private void Refresh()
        {
            RefreshHero();
            RefreshWeapons();
            RefreshCores();
            RefreshRelics();
        }

        private void RefreshHero()
        {
            var player = PlayerController.Instance;
            int lv = player != null ? player.Level : 1;
            float hp = player != null ? player.Health : 100f;
            float maxHp = player != null ? Mathf.Max(1f, player.MaxHealth) : 100f;
            float ratio = Mathf.Clamp01(hp / maxHp);

            heroLevelText.text = $"Lv.{lv}";
            heroHpFillRt.anchorMax = new Vector2(ratio, 1f);
            heroHpText.text = $"{Mathf.CeilToInt(hp)} / {Mathf.CeilToInt(maxHp)}";
            heroMapText.text = MapManager.Instance != null ? MapManager.Instance.CurrentDisplayName : "";

            // 悬停角色条只展示 8 项属性，不重复顶栏头像/等级/地图
            heroHover.SetProvider(() =>
            {
                var p = PlayerController.Instance;
                if (p == null) return null;

                float baseAtk = GameBootstrap.Instance != null && GameBootstrap.Instance.Config != null
                    ? GameBootstrap.Instance.Config.playerBaseAttack : 10f;
                float baseSpd = GameBootstrap.Instance != null && GameBootstrap.Instance.Config != null
                    ? GameBootstrap.Instance.Config.playerMoveSpeed : DefaultContent.PlayerBaseSpeed;
                float baseCrit = GameBootstrap.Instance != null && GameBootstrap.Instance.Config != null
                    ? GameBootstrap.Instance.Config.playerCritChance : 0.05f;
                float baseCritMul = GameBootstrap.Instance != null && GameBootstrap.Instance.Config != null
                    ? GameBootstrap.Instance.Config.playerCritMultiplier : 1.5f;

                float atk = p.AttackPower;
                float armor = p.Armor;
                float spd = p.CurrentMoveSpeed;
                float crit = p.CritChance;
                float critMul = p.CritMultiplier;
                float cdScale = RelicState.EffectiveCooldownScale(p) * (1f - p.TrinketCooldownReduction);
                float cdrPct = Mathf.Clamp01(1f - cdScale);
                float elemDmg = p.ElementalDamageBonus;
                float elemApply = RelicState.ElementalApplyPct + p.StatusTriggerBonus;

                return new UiTooltipData
                {
                    Stats = new[]
                    {
                        new UiTooltipStat("攻击力", $"{atk:0}", atk > baseAtk + 0.5f),
                        new UiTooltipStat("护甲", $"{armor:0}", armor > 0.1f),
                        new UiTooltipStat("移动速度", $"{spd:0.0} m/s", spd > baseSpd + 0.05f),
                        new UiTooltipStat("暴击率", $"{crit * 100f:0}%", crit > baseCrit + 0.005f),
                        new UiTooltipStat("暴击伤害", $"{critMul * 100f:0}%", critMul > baseCritMul + 0.01f),
                        new UiTooltipStat("冷却缩减", cdrPct > 0.005f ? $"−{cdrPct * 100f:0}%" : "0%", cdrPct > 0.005f),
                        new UiTooltipStat("元素增伤", $"+{elemDmg * 100f:0}%", elemDmg > 0.005f),
                        new UiTooltipStat("元素附加", $"+{elemApply * 100f:0}%", elemApply > 0.005f),
                    },
                };
            });
        }

        private void RefreshWeapons()
        {
            var ctl = WeaponController.Instance;
            int count = ctl != null && ctl.Weapons != null ? ctl.Weapons.Count : 0;

            for (int i = 0; i < WeaponSlotCount; i++)
            {
                var row = weaponRows[i];
                var wp = i < count ? ctl.Weapons[i] : null;
                bool hasWeapon = wp != null && wp.Source != null;

                if (!hasWeapon)
                {
                    row.WeaponBox.SetBorderColor(UiFlatKit.BorderEmpty);
                    row.WeaponIcon.enabled = false;
                    row.WeaponName.text = "";
                    row.WeaponLevel.text = "";
                    row.RowHover.SetProvider(null);

                    for (int p = 0; p < WeaponRuntime.MaxParts; p++)
                    {
                        row.PartBoxes[p].SetBorderColor(UiFlatKit.BorderEmpty);
                        row.PartIcons[p].enabled = false;
                        row.PartHovers[p].SetProvider(null);
                    }

                    continue;
                }

                var src = wp.Source;
                var eff = wp.Effective ?? src;
                Color tierCol = UiFlatKit.RarityBorderColor(src.cardTier);

                row.WeaponBox.SetBorderColor(tierCol);
                var wSprite = UiFlatKit.WeaponIcon(src);
                row.WeaponIcon.sprite = wSprite;
                row.WeaponIcon.enabled = wSprite != null;
                row.WeaponIcon.color = Color.white;

                row.WeaponName.text = src.displayName;
                row.WeaponLevel.text = $"Lv.{wp.Level}";

                var capturedWp = wp;
                row.RowHover.SetProvider(() => BuildWeaponTooltip(capturedWp));

                var parts = wp.Parts;
                int pCount = parts != null ? parts.Count : 0;

                for (int p = 0; p < WeaponRuntime.MaxParts; p++)
                {
                    var part = p < pCount ? parts[p] : null;
                    if (part == null)
                    {
                        row.PartBoxes[p].SetBorderColor(UiFlatKit.BorderEmpty);
                        row.PartIcons[p].enabled = false;
                        row.PartHovers[p].SetProvider(null);
                        continue;
                    }

                    row.PartBoxes[p].SetBorderColor(UiFlatKit.RarityBorderColor(part.rarity));
                    var pSprite = UiFlatKit.PartIcon(part);
                    row.PartIcons[p].sprite = pSprite != null ? pSprite : SpriteFactory.Diamond;
                    row.PartIcons[p].color = pSprite != null ? Color.white : UiFlatKit.RarityBorderColor(part.rarity);
                    row.PartIcons[p].enabled = true;

                    var capturedPart = part;
                    row.PartHovers[p].SetProvider(() => new UiTooltipData
                    {
                        Title = capturedPart.displayName,
                        Tag = $"{UiFlatKit.RarityLabel(capturedPart.rarity)} · {UiFlatKit.PartFitLabel(capturedPart)}",
                        TagColor = UiFlatKit.RarityBorderColor(capturedPart.rarity),
                        Description = capturedPart.BuildEffectText(),
                    });
                }
            }
        }

        private static UiTooltipData BuildWeaponTooltip(WeaponRuntime wp)
        {
            if (wp == null || wp.Source == null) return null;

            var src = wp.Source;
            var eff = wp.Effective ?? src;
            float dmgScale = WeaponController.DamageScaleOf(wp.Level);
            float cdScale = WeaponController.CooldownScaleOf(wp.Level)
                * RelicState.EffectiveCooldownScale(PlayerController.Instance);

            string cdText = eff.type == WeaponType.Orbit
                ? "环绕"
                : $"{eff.SafeCooldown * cdScale:0.##}s";

            string pierceText = eff.IsUnlimitedPierce ? "无限" : eff.pierce.ToString();

            return new UiTooltipData
            {
                Tag = $"{UiFlatKit.RarityLabel(src.cardTier)} · {UiFlatKit.WeaponTypeLabel(src.type)}",
                TagColor = UiFlatKit.RarityBorderColor(src.cardTier),
                Stats = new[]
                {
                    new UiTooltipStat("倍率", $"{eff.damageMultiplier:0.##}× (×{dmgScale:0.##})"),
                    new UiTooltipStat("冷却", cdText),
                    new UiTooltipStat("范围", $"{eff.SafeRange:0.##}m"),
                    new UiTooltipStat("穿透", pierceText),
                },
                Description = src.cardHint,
            };
        }

        private void RefreshCores()
        {
            var talents = TalentState.Current;
            var trees = talents != null ? talents.Trees : null;
            int count = trees != null ? trees.Count : 0;

            if (count == 0) selectedCoreIndex = 0;
            else if (selectedCoreIndex >= count) selectedCoreIndex = count - 1;

            for (int i = 0; i < CoreSlotCount; i++)
            {
                var slot = coreSlots[i];
                var tree = i < count ? trees[i] : null;

                if (tree == null)
                {
                    slot.Box.SetBorderColor(UiFlatKit.BorderEmpty);
                    slot.Box.Fill.color = UiFlatKit.ClearFill;
                    slot.Icon.enabled = false;
                    slot.Label.text = "";
                    slot.Button.interactable = false;
                    slot.Hover.SetProvider(null);
                    continue;
                }

                Color accent = UiFlatKit.CoreAccentColor(tree.coreType);
                bool selected = i == selectedCoreIndex;

                slot.Box.SetBorderColor(selected ? Color.white : accent);
                slot.Box.Fill.color = selected ? UiFlatKit.SelectFill : UiFlatKit.ClearFill;
                slot.Button.interactable = true;

                var emblem = TalentPanel.CoreEmblem(tree.coreType);
                slot.Icon.sprite = emblem;
                slot.Icon.enabled = emblem != null;
                slot.Icon.color = Color.white;

                string faculty = string.IsNullOrEmpty(tree.faculty) ? "" : $" · {tree.faculty}";
                slot.Label.text = UiFlatKit.CoreShortLabel(tree.coreType) + faculty;

                var capturedTree = tree;
                slot.Hover.SetProvider(() => new UiTooltipData
                {
                    Title = capturedTree.coreName,
                    Tag = $"{capturedTree.faculty} · {UiFlatKit.CoreShortLabel(capturedTree.coreType)}核心",
                    TagColor = UiFlatKit.CoreAccentColor(capturedTree.coreType),
                    Description = BuildCoreRootSummary(capturedTree),
                });
            }

            // 刷新选中核心的已点节点清单
            for (int i = 0; i < spawnedNodes.Count; i++) Destroy(spawnedNodes[i]);
            spawnedNodes.Clear();

            if (count == 0 || selectedCoreIndex >= count)
            {
                nodeScrollContent.sizeDelta = new Vector2(0f, 10f);
                return;
            }

            var activeTree = trees[selectedCoreIndex];
            if (activeTree == null || activeTree.nodes == null)
            {
                nodeScrollContent.sizeDelta = new Vector2(0f, 10f);
                return;
            }

            Color coreColor = UiFlatKit.CoreAccentColor(activeTree.coreType);
            int placed = 0;
            const int cols = 2;
            const float colW = 326f;
            const float colGap = 24f;
            const float rowH = 38f;
            const float rowGap = 6f;

            for (int i = 0; i < activeTree.nodes.Length; i++)
            {
                var node = activeTree.nodes[i];
                if (node == null) continue;

                int rank = talents.GetRank(node);
                if (rank <= 0) continue;

                int col = placed % cols;
                int row = placed / cols;
                placed++;

                var itemGo = new GameObject("Node_" + node.id);
                itemGo.transform.SetParent(nodeScrollContent, false);
                spawnedNodes.Add(itemGo);

                var hit = itemGo.AddComponent<Image>();
                hit.sprite = SpriteFactory.Square;
                hit.color = UiFlatKit.ClearFill;
                hit.raycastTarget = true;
                SetTopRect(hit.rectTransform, col * (colW + colGap), -row * (rowH + rowGap), colW, rowH);

                string labelName = !string.IsNullOrEmpty(node.displayName) ? node.displayName : node.branchName;
                var txt = UiFlatKit.CreateText(
                    itemGo.transform, "Txt",
                    $"{labelName}   <color=#ffd479>{rank}/{node.MaxRank}</color>",
                    20, UiFlatKit.TextBody, TextAnchor.MiddleLeft);
                UiFlatKit.Stretch(txt.rectTransform);

                var capturedNode = node;
                UiHoverTrigger.Attach(itemGo, () => BuildNodeTooltip(capturedNode, coreColor));
            }

            int totalRows = (placed + cols - 1) / cols;
            float contentH = Mathf.Max(10f, totalRows * (rowH + rowGap));
            nodeScrollContent.sizeDelta = new Vector2(0f, contentH);
        }

        private static UiTooltipData BuildNodeTooltip(TalentNode node, Color accent)
        {
            if (node == null) return null;

            string tag = string.IsNullOrEmpty(node.branchTag)
                ? node.branchName
                : $"{node.branchName} · {node.branchTag}";

            UiTooltipStat[] stats = null;
            if (node.rankValues != null && node.rankValues.Length > 0)
            {
                string v1 = TalentPanel.FormatRankValue(node.effect, node.rankValues[0]);
                string vMax = TalentPanel.FormatRankValue(node.effect, node.rankValues[node.rankValues.Length - 1]);
                stats = node.rankValues.Length > 1
                    ? new[] { new UiTooltipStat("1 级", v1), new UiTooltipStat("满级", vMax) }
                    : new[] { new UiTooltipStat("效果", v1) };
            }

            return new UiTooltipData
            {
                Tag = tag,
                TagColor = accent,
                Stats = stats,
                Description = node.description,
            };
        }

        private void RefreshRelics()
        {
            var owned = new List<RelicState.Relic>(RelicState.All.Length);
            for (int i = 0; i < RelicState.All.Length; i++)
            {
                var r = RelicState.All[i];
                if (r != null && RelicState.Has(r.id)) owned.Add(r);
            }

            Color goldBorder = new Color(1f, 0.80f, 0.35f, 0.62f);

            for (int i = 0; i < RelicDisplaySlots; i++)
            {
                var slot = relicSlots[i];
                var r = i < owned.Count ? owned[i] : null;

                if (r == null)
                {
                    slot.Box.SetBorderColor(UiFlatKit.BorderEmpty);
                    slot.Icon.enabled = false;
                    slot.Hover.SetProvider(null);
                    continue;
                }

                slot.Box.SetBorderColor(goldBorder);
                var sprite = SpriteLoader.Load("Art/Relics/" + r.icon, 100f);
                slot.Icon.sprite = sprite != null ? sprite : SpriteFactory.Diamond;
                slot.Icon.color = sprite != null ? Color.white : UiFlatKit.AccentGold;
                slot.Icon.enabled = true;

                var capturedRelic = r;
                slot.Hover.SetProvider(() => new UiTooltipData
                {
                    Title = capturedRelic.name,
                    Tag = "圣遗物",
                    TagColor = UiFlatKit.AccentGold,
                    Description = capturedRelic.desc,
                });
            }
        }

        internal static string BuildCoreRootSummary(TalentTreeConfig tree)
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

        private static void SetTopRect(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }
    }
}
