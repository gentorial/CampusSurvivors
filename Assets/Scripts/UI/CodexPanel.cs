using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace Campus
{
    /// <summary>
    /// 妮可幸存者图鉴（五分页：武器 / 配件 / 核心 / 圣遗物 / 敌人与地图）。
    ///
    /// 视觉严格对齐 Docs/Design/ui_prototype.html 定稿：
    ///  · 纯直角、零无意义背景大色块、纯留白左右双栏；
    ///  · 左侧纯文字下划线分页/筛选 + 1px 直角图标网格；
    ///  · 右侧复用升级三选一同款 430×660 原画牌面大竖卡（UICardStyle.FaceSprite）。
    /// </summary>
    public sealed class CodexPanel : MonoBehaviour
    {
        private enum Tab { Weapons, Parts, Cores, Relics, Maps }

        private sealed class MapMeta
        {
            public string Id;
            public string Name;
            public string Prefix;
            public string Tier;
            public string BgPath;
            public string Mechanic;
            public string BossTrigger;
        }

        private static readonly MapMeta[] Maps =
        {
            new MapMeta
            {
                Id = "sakura_avenue", Name = "樱花大道", Prefix = "Enemy_A_", Tier = "难度 Ⅰ · 入门",
                BgPath = "Art/Maps/sakura_avenue",
                Mechanic = "电瓶车沿大道上下穿行（撞飞敌我）；从樱花树下经过会掉落回血 5% 的花瓣。",
                BossTrigger = "提前召 BOSS：穿过全部 8 棵樱花树 → 「岁月如流，转眼到了期中」",
            },
            new MapMeta
            {
                Id = "water_hall", Name = "水上报告厅", Prefix = "Enemy_B_", Tier = "难度 Ⅱ · 水域",
                BgPath = "Art/Maps/water_hall",
                Mechanic = "大片水域地形（水禽只游水路，飞鸟无视地形）；两座喷泉每 8 秒喷发，清弹并震浮空 2 秒。",
                BossTrigger = "清理水域守卫并推进波次后迎战「鸽王」",
            },
            new MapMeta
            {
                Id = "guo_moruo_plaza", Name = "郭沫若广场", Prefix = "Enemy_C_", Tier = "难度 Ⅱ · 阵地",
                BgPath = "Art/Maps/guo_moruo_plaza",
                Mechanic = "广场敌群以群体回血、加速、加攻光环见长，需优先集火辅助单位。",
                BossTrigger = "提前召 BOSS：撞击中央郭沫若雕像 3 次（每次 10s 冷却），雕像本体苏醒参战",
            },
            new MapMeta
            {
                Id = "canteen", Name = "食堂", Prefix = "Enemy_D_", Tier = "难度 Ⅲ · 室内高压",
                BgPath = "Art/Maps/canteen",
                Mechanic = "紧凑室内餐桌阵，近战爆发怪密度高，适合绕桌卡位与控场。",
                BossTrigger = "提前召 BOSS：踩遍全部 8 张餐桌 → 「BOSS 已被激怒，提前刷出」",
            },
            new MapMeta
            {
                Id = "sports_field", Name = "操场", Prefix = "Enemy_E_", Tier = "难度 Ⅲ · 极速竞技",
                BgPath = "Art/Maps/sports_field",
                Mechanic = "持续移动每秒 +5% 移速（上限 +50%）；每 10s 随机体测 15s（1000米 / 仰卧起坐 / 立定跳远）。",
                BossTrigger = "提前召 BOSS：沿跑道环带跑满 3 圈校园跑；引诱 BOSS 进球门触发 7 秒超长眩晕",
            },
            new MapMeta
            {
                Id = "ktx_lab", Name = "KTX 实验大厅", Prefix = "Enemy_F_", Tier = "难度 Ⅳ · 聚变终局",
                BgPath = "Art/Maps/ktx_lab",
                Mechanic = "左右 25MJ 脉冲电容柜每 22s 向中央发射高压电缆槽电弧（敌我皆伤，可借刀清怪）。",
                BossTrigger = "提前召 BOSS：在四角 4 座激光/微波诊断台各站立读条 2s 完成校准 → 唤醒「KTX · 科大一环」",
            },
        };

        private GameObject rootGo;
        private Action onClose;

        private readonly UiFlatKit.TabLink[] mainTabs = new UiFlatKit.TabLink[5];
        private RectTransform leftPane;
        private readonly List<GameObject> leftChildren = new List<GameObject>(64);

        // 右侧 430×660 原画竖卡
        private Image cardFace;
        private Text cardTitle;
        private Text cardTag;
        private Image cardIcon;
        private Text cardComment;
        private Image cardDivTop;
        private RectTransform cardStatsRect;
        private Image cardDivBot;
        private RectTransform cardDescScrollRt;
        private RectTransform cardDescContent;
        private Text cardDesc;
        private readonly List<GameObject> cardStatCells = new List<GameObject>(8);

        // 状态
        private Tab currentTab = Tab.Weapons;
        private string weaponFilter = "ALL";
        private string partFilter = "ALL";
        private int selectedCoreIdx;
        private int selectedMapIdx;
        private string selectedKey = "";

        // 数据缓存（仅销毁本地 fallback 创建的临时 SO）
        private WeaponConfig[] weapons;
        private WeaponPartConfig[] parts;
        private TalentTreeConfig[] cores;
        private EnemyConfig[] enemies;
        private readonly List<UnityEngine.Object> tempAssets = new List<UnityEngine.Object>(32);

        public bool IsOpen => rootGo != null && rootGo.activeSelf;

        public static CodexPanel Create(Transform parent, Action onBack)
        {
            var go = new GameObject("CodexPanel");
            go.transform.SetParent(parent, false);

            var panel = go.AddComponent<CodexPanel>();
            panel.onClose = onBack;
            panel.Build();
            panel.Hide();
            return panel;
        }

        private void OnDestroy()
        {
            ClearTempAssets();
        }

        private void ClearTempAssets()
        {
            for (int i = 0; i < tempAssets.Count; i++)
            {
                if (tempAssets[i] != null) Destroy(tempAssets[i]);
            }
            tempAssets.Clear();
        }

        // ════════════════════════════════════════════════════
        //  UI 搭建（居中 1680×920，与背包同源极简直角体系）
        // ════════════════════════════════════════════════════

        private void Build()
        {
            rootGo = gameObject;

            var bg = gameObject.AddComponent<Image>();
            bg.sprite = SpriteFactory.Square;
            bg.color = UiFlatKit.ScrimBg;
            UiFlatKit.Stretch(bg.rectTransform);

            var container = UiFlatKit.CreateRect(transform, "Container");
            container.anchorMin = new Vector2(0.5f, 0.5f);
            container.anchorMax = new Vector2(0.5f, 0.5f);
            container.pivot = new Vector2(0.5f, 0.5f);
            container.sizeDelta = new Vector2(1680f, 920f);
            container.anchoredPosition = Vector2.zero;
            UiFitBox.Attach(container, 1680f, 920f);

            // ── 顶栏 ──
            var header = UiFlatKit.CreateRect(container, "Header");
            SetTopRect(header, 0f, 0f, 1680f, 64f);

            var title = UiFlatKit.CreateText(header, "Title", "图鉴", 42, UiFlatKit.TextMain, TextAnchor.MiddleLeft);
            SetTopRect(title.rectTransform, 0f, 0f, 160f, 52f);

            string[] tabNames = { "武器", "配件", "核心", "圣遗物", "敌人与地图" };
            float[] tabWidths = { 84f, 84f, 84f, 108f, 152f };
            float tx = 966f;

            for (int i = 0; i < tabNames.Length; i++)
            {
                int idx = i;
                var tab = UiFlatKit.CreateTabLink(header, tabNames[i], 24, tabWidths[i], 44f, () => SwitchTab((Tab)idx));
                SetTopRect((RectTransform)tab.Button.transform, tx, -4f, tabWidths[i], 44f);
                mainTabs[i] = tab;
                tx += tabWidths[i] + 18f;
            }

            var backBtn = UiFlatKit.CreateFlatButton(header, "返回", 22, new Vector2(104f, 44f), () => onClose?.Invoke());
            var brt = (RectTransform)backBtn.transform;
            brt.anchorMin = new Vector2(1f, 1f);
            brt.anchorMax = new Vector2(1f, 1f);
            brt.pivot = new Vector2(1f, 1f);
            brt.anchoredPosition = new Vector2(0f, -4f);

            var div = UiFlatKit.CreateDivider(header, "Divider", UiFlatKit.Divider);
            SetTopRect(div.rectTransform, 0f, -63f, 1680f, 1f);

            // ── 左侧浏览区（宽 1176，高 812）──
            leftPane = UiFlatKit.CreateRect(container, "LeftPane");
            SetTopRect(leftPane, 0f, -108f, 1176f, 812f);

            // ── 右侧 430×660 原画竖卡 ──
            BuildDetailCard(container);
        }

        private void BuildDetailCard(RectTransform parent)
        {
            // 对齐左侧网格顶边，严格采用 2:3（1280×1920）原画比例，避免上下顶边或裁切
            var cardRt = UiFlatKit.CreateRect(parent, "DetailCard");
            SetTopRect(cardRt, 1252f, -154f, 420f, 630f);

            var faceGo = new GameObject("Face");
            faceGo.transform.SetParent(cardRt, false);
            cardFace = faceGo.AddComponent<Image>();
            cardFace.preserveAspect = true;
            cardFace.raycastTarget = false;
            UiFlatKit.Stretch(cardFace.rectTransform);

            // 对齐 TalentPanel.cs 内部深色蒙版
            var maskGo = new GameObject("Mask");
            maskGo.transform.SetParent(cardRt, false);
            var maskImg = maskGo.AddComponent<Image>();
            maskImg.sprite = SpriteFactory.Square;
            maskImg.color = new Color(0.02f, 0.04f, 0.09f, 0.80f);
            maskImg.raycastTarget = false;
            var maskRt = maskImg.rectTransform;
            maskRt.anchorMin = Vector2.zero;
            maskRt.anchorMax = Vector2.one;
            maskRt.offsetMin = new Vector2(22f, 20f);
            maskRt.offsetMax = new Vector2(-22f, -26f);

            float innerW = 420f - 44f - 48f; // 328
            const float padX = 24f;

            cardTitle = UiFlatKit.CreateText(maskRt, "Title", "", 28, Color.white, TextAnchor.MiddleCenter, true);
            SetTopRect(cardTitle.rectTransform, padX, -18f, innerW, 40f);

            cardTag = UiFlatKit.CreateText(maskRt, "Tag", "", 17, UiFlatKit.AccentBlue, TextAnchor.MiddleCenter);
            SetTopRect(cardTag.rectTransform, padX, -60f, innerW, 24f);

            var iconGo = new GameObject("Icon");
            iconGo.transform.SetParent(maskRt, false);
            cardIcon = iconGo.AddComponent<Image>();
            cardIcon.preserveAspect = true;
            cardIcon.raycastTarget = false;
            SetTopRect(cardIcon.rectTransform, (376f - 118f) * 0.5f, -96f, 118f, 118f);

            cardComment = UiFlatKit.CreateText(maskRt, "Comment", "", 19, UiFlatKit.AccentGold, TextAnchor.MiddleCenter, true);
            SetTopRect(cardComment.rectTransform, padX, -228f, innerW, 30f);

            cardDivTop = UiFlatKit.CreateDivider(maskRt, "DivTop", UiFlatKit.Divider);
            cardStatsRect = UiFlatKit.CreateRect(maskRt, "Stats");
            cardDivBot = UiFlatKit.CreateDivider(maskRt, "DivBot", UiFlatKit.Divider);

            var descScroll = UiFlatKit.CreateVerticalScroll(maskRt, "DescScroll", out cardDescContent);
            cardDescScrollRt = (RectTransform)descScroll.transform;

            cardDesc = UiFlatKit.CreateText(cardDescContent, "Desc", "", 19, UiFlatKit.TextBody, TextAnchor.UpperLeft, true);
            cardDesc.lineSpacing = 1.28f;
            cardDesc.rectTransform.anchorMin = new Vector2(0f, 1f);
            cardDesc.rectTransform.anchorMax = new Vector2(1f, 1f);
            cardDesc.rectTransform.pivot = new Vector2(0.5f, 1f);
            cardDesc.rectTransform.offsetMin = Vector2.zero;
            cardDesc.rectTransform.offsetMax = Vector2.zero;
        }

        // ════════════════════════════════════════════════════
        //  开关与数据加载
        // ════════════════════════════════════════════════════

        public void Show()
        {
            EnsureData();
            rootGo.SetActive(true);
            RefreshAll();
        }

        public void Hide()
        {
            UiHoverTooltip.Hide();
            if (rootGo != null) rootGo.SetActive(false);
        }

        private void EnsureData()
        {
            var boot = GameBootstrap.Instance;

            weapons = boot != null && boot.WeaponTypes != null && boot.WeaponTypes.Length > 0
                ? boot.WeaponTypes
                : null;
            if (weapons == null)
            {
                weapons = DefaultContent.CreateWeapons();
                tempAssets.AddRange(weapons);
            }

            parts = boot != null && boot.WeaponParts != null && boot.WeaponParts.Length > 0
                ? boot.WeaponParts
                : null;
            if (parts == null)
            {
                parts = DefaultContent.CreateWeaponParts();
                tempAssets.AddRange(parts);
            }

            enemies = boot != null && boot.EnemyTypes != null && boot.EnemyTypes.Length > 0
                ? boot.EnemyTypes
                : null;
            if (enemies == null)
            {
                enemies = DefaultContent.CreateEnemies();
                tempAssets.AddRange(enemies);
            }

            var coreList = new List<TalentTreeConfig>(4);
            AddOrCreateCore(coreList, boot != null ? boot.TalentTree : null, DefaultContent.CreateTalentTree);
            AddOrCreateCore(coreList, boot != null ? boot.FireTalentTree : null, DefaultContent.CreateFireTalentTree);
            AddOrCreateCore(coreList, boot != null ? boot.PoisonTalentTree : null, DefaultContent.CreatePoisonTalentTree);
            AddOrCreateCore(coreList, boot != null ? boot.ElectricTalentTree : null, DefaultContent.CreateElectricTalentTree);
            cores = coreList.ToArray();
        }

        private void AddOrCreateCore(List<TalentTreeConfig> list, TalentTreeConfig existing, Func<TalentTreeConfig> fallback)
        {
            if (existing != null)
            {
                list.Add(existing);
                return;
            }

            var created = fallback();
            if (created != null)
            {
                tempAssets.Add(created);
                list.Add(created);
            }
        }

        private void SwitchTab(Tab tab)
        {
            currentTab = tab;
            selectedKey = "";
            RefreshAll();
        }

        private void RefreshAll()
        {
            for (int i = 0; i < mainTabs.Length; i++)
            {
                mainTabs[i].SetActive(i == (int)currentTab);
            }

            for (int i = 0; i < leftChildren.Count; i++) Destroy(leftChildren[i]);
            leftChildren.Clear();

            switch (currentTab)
            {
                case Tab.Weapons: RenderWeaponsTab(); break;
                case Tab.Parts: RenderPartsTab(); break;
                case Tab.Cores: RenderCoresTab(); break;
                case Tab.Relics: RenderRelicsTab(); break;
                case Tab.Maps: RenderMapsTab(); break;
            }
        }

        // ════════════════════════════════════════════════════
        //  Tab 1: 武器
        // ════════════════════════════════════════════════════

        private void RenderWeaponsTab()
        {
            string[][] filters =
            {
                new[] { "ALL", "全部" }, new[] { "Melee", "挥砍" }, new[] { "Barrage", "弹幕" },
                new[] { "Pierce", "穿刺" }, new[] { "Ground", "地面" }, new[] { "Orbit", "环绕" },
                new[] { "Other", "其他" },
            };
            BuildFilterStrip(filters, weaponFilter, k => { weaponFilter = k; selectedKey = ""; RefreshAll(); });

            var filtered = new List<WeaponConfig>(weapons.Length);
            for (int i = 0; i < weapons.Length; i++)
            {
                var w = weapons[i];
                if (w == null) continue;
                if (weaponFilter == "ALL"
                    || (weaponFilter == "Other" && (w.type == WeaponType.C4 || w.type == WeaponType.Boomerang))
                    || w.type.ToString() == weaponFilter)
                {
                    filtered.Add(w);
                }
            }

            WeaponConfig active = null;
            for (int i = 0; i < filtered.Count; i++)
            {
                if (filtered[i].weaponId == selectedKey) { active = filtered[i]; break; }
            }
            if (active == null && filtered.Count > 0)
            {
                active = filtered[0];
                selectedKey = active.weaponId;
            }

            var scroll = UiFlatKit.CreateVerticalScroll(leftPane, "WeaponScroll", out var content);
            SetTopRect((RectTransform)scroll.transform, 0f, -54f, 1176f, 758f);
            leftChildren.Add(scroll.gameObject);

            const int cols = 4;
            const float gap = 18f;
            float tileW = (1166f - gap * (cols - 1)) / cols;
            const float tileH = 152f;

            for (int i = 0; i < filtered.Count; i++)
            {
                var w = filtered[i];
                int c = i % cols;
                int r = i / cols;
                bool sel = w == active;

                var captured = w;
                CreateTile(
                    content, w.displayName, UiFlatKit.WeaponIcon(w),
                    UiFlatKit.RarityBorderColor(w.cardTier), sel,
                    c * (tileW + gap), -r * (tileH + gap), tileW, tileH, 82f,
                    () => { selectedKey = captured.weaponId; RefreshAll(); });
            }

            int rows = (filtered.Count + cols - 1) / cols;
            content.sizeDelta = new Vector2(0f, Mathf.Max(10f, rows * (tileH + gap)));

            if (active != null) ShowWeaponCard(active);
        }

        private void ShowWeaponCard(WeaponConfig w)
        {
            Color col = UiFlatKit.RarityBorderColor(w.cardTier);
            string cdStr = w.type == WeaponType.Orbit ? "环绕" : $"{w.SafeCooldown:0.##}s";
            string pierceStr = w.IsUnlimitedPierce ? "无限" : w.pierce.ToString();

            var stats = new[]
            {
                new UiTooltipStat("倍率", $"{w.damageMultiplier:0.##}×"),
                new UiTooltipStat("冷却", cdStr),
                new UiTooltipStat("范围", $"{w.SafeRange:0.##}m"),
                new UiTooltipStat("穿透", pierceStr),
            };

            string detail = BuildWeaponDetail(w);
            ApplyDetailCard(
                UICardStyle.FaceSprite(w.cardTier, null),
                w.displayName,
                $"{UiFlatKit.RarityLabel(w.cardTier)} · {UiFlatKit.WeaponTypeLabel(w.type)}",
                col,
                UiFlatKit.WeaponIcon(w),
                w.cardHint,
                stats,
                detail);
        }

        private static string BuildWeaponDetail(WeaponConfig w)
        {
            if (w.weaponId == "B_04")
                return "0.2s 极速发射随机数字与编程符号弹，不同符号对应固定倍率（最低 / 0.25×，最高 @ 5.5×、! 6.0×）。";
            if (w.weaponId == "E_02")
                return "校徽逆时针环绕护身，接触造成伤害并直接摧毁触碰到的敌方子弹。";
            if (w.weaponId == "G_01")
                return "高倍率重型爆炸弹幕，附带强击退与高额破甲，对厚血精英与 BOSS 杀伤极强。";
            if (w.weaponId == "C4_01")
                return "向敌人脚下投掷延迟炸弹，倒计时 3 秒后触发大范围爆破与击飞。";
            if (w.weaponId == "F_01")
                return "飞至射程尽头后自动折返，往返两段皆可穿透并命中路径敌人。";

            var sb = new StringBuilder(96);
            sb.Append($"单次发射 {w.count} 发，触发系数 {w.triggerFactor:0.##}×");
            if (w.knockbackChance > 0f) sb.Append($"，击退概率 {w.knockbackChance * 100f:0}%");
            if (w.armorBreakChance > 0f) sb.Append($"，破甲概率 {w.armorBreakChance * 100f:0}%（−{w.armorBreakValue:0}防）");
            if (w.duration > 0f) sb.Append($"，持续 {w.duration:0.#}s（每 {w.damageInterval:0.##}s 判定一次）");
            sb.Append("。");
            return sb.ToString();
        }

        // ════════════════════════════════════════════════════
        //  Tab 2: 配件
        // ════════════════════════════════════════════════════

        private void RenderPartsTab()
        {
            string[][] filters =
            {
                new[] { "ALL", "全部" }, new[] { "Any", "通用" }, new[] { "Melee", "挥砍" },
                new[] { "Barrage", "弹幕" }, new[] { "Pierce", "穿刺" }, new[] { "Ground", "地面" },
            };
            BuildFilterStrip(filters, partFilter, k => { partFilter = k; selectedKey = ""; RefreshAll(); });

            var filtered = new List<WeaponPartConfig>(parts.Length);
            for (int i = 0; i < parts.Length; i++)
            {
                var p = parts[i];
                if (p == null) continue;
                bool match = partFilter == "ALL"
                    || (partFilter == "Any" && p.anyWeapon)
                    || (!p.anyWeapon && p.weaponType.ToString() == partFilter);
                if (match) filtered.Add(p);
            }

            WeaponPartConfig active = null;
            for (int i = 0; i < filtered.Count; i++)
            {
                if (filtered[i].partId == selectedKey) { active = filtered[i]; break; }
            }
            if (active == null && filtered.Count > 0)
            {
                active = filtered[0];
                selectedKey = active.partId;
            }

            var scroll = UiFlatKit.CreateVerticalScroll(leftPane, "PartScroll", out var content);
            SetTopRect((RectTransform)scroll.transform, 0f, -54f, 1176f, 758f);
            leftChildren.Add(scroll.gameObject);

            const int cols = 5;
            const float gap = 16f;
            float tileW = (1166f - gap * (cols - 1)) / cols;
            const float tileH = 132f;

            for (int i = 0; i < filtered.Count; i++)
            {
                var p = filtered[i];
                int c = i % cols;
                int r = i / cols;
                bool sel = p == active;

                var captured = p;
                var spr = UiFlatKit.PartIcon(p) ?? SpriteFactory.Diamond;
                CreateTile(
                    content, p.displayName, spr,
                    UiFlatKit.RarityBorderColor(p.rarity), sel,
                    c * (tileW + gap), -r * (tileH + gap), tileW, tileH, 66f,
                    () => { selectedKey = captured.partId; RefreshAll(); });
            }

            int rows = (filtered.Count + cols - 1) / cols;
            content.sizeDelta = new Vector2(0f, Mathf.Max(10f, rows * (tileH + gap)));

            if (active != null)
            {
                CardTier tier = UICardStyle.FromShop(active.rarity);
                ApplyDetailCard(
                    UICardStyle.FaceSprite(tier, null),
                    active.displayName,
                    $"{UiFlatKit.RarityLabel(active.rarity)} · {UiFlatKit.PartFitLabel(active)}",
                    UiFlatKit.RarityBorderColor(active.rarity),
                    UiFlatKit.PartIcon(active) ?? SpriteFactory.Diamond,
                    "",
                    null,
                    active.BuildEffectText());
            }
        }

        // ════════════════════════════════════════════════════
        //  Tab 3: 元素核心
        // ════════════════════════════════════════════════════

        private void RenderCoresTab()
        {
            if (cores == null || cores.Length == 0) return;
            if (selectedCoreIdx < 0 || selectedCoreIdx >= cores.Length) selectedCoreIdx = 0;

            float cardGap = 16f;
            float cardW = (1176f - cardGap * 3f) / 4f;

            for (int i = 0; i < cores.Length; i++)
            {
                var c = cores[i];
                bool sel = i == selectedCoreIdx;
                Color accent = UiFlatKit.CoreAccentColor(c.coreType);

                var box = UiFlatKit.CreateBorderedBox(
                    leftPane, "CorePick_" + i,
                    sel ? UiFlatKit.SelectFill : UiFlatKit.ClearFill,
                    sel ? Color.white : new Color(accent.r, accent.g, accent.b, 0.55f),
                    1f, raycastTarget: true);
                SetTopRect(box.Root, i * (cardW + cardGap), 0f, cardW, 84f);
                leftChildren.Add(box.Root.gameObject);

                int capturedIdx = i;
                var btn = box.Root.gameObject.AddComponent<Button>();
                btn.targetGraphic = box.Fill;
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() =>
                {
                    Sfx.Play(Sfx.UiClick, 0.40f);
                    selectedCoreIdx = capturedIdx;
                    selectedKey = "";
                    RefreshAll();
                });

                var imgGo = new GameObject("Icon");
                imgGo.transform.SetParent(box.Root, false);
                var img = imgGo.AddComponent<Image>();
                img.sprite = TalentPanel.CoreEmblem(c.coreType);
                img.preserveAspect = true;
                img.raycastTarget = false;
                SetTopRect(img.rectTransform, 14f, -16f, 52f, 52f);

                var t1 = UiFlatKit.CreateText(
                    box.Root, "Name", $"{c.faculty} · {UiFlatKit.CoreShortLabel(c.coreType)}", 21, Color.white);
                SetTopRect(t1.rectTransform, 78f, -14f, cardW - 88f, 28f);

                var t2 = UiFlatKit.CreateText(box.Root, "Sub", c.coreName, 15, accent);
                SetTopRect(t2.rectTransform, 78f, -44f, cardW - 88f, 24f);
            }

            var activeCore = cores[selectedCoreIdx];
            Color coreCol = UiFlatKit.CoreAccentColor(activeCore.coreType);

            // 按 branchIndex 分组（4 条分支，2×2 排版）
            var branches = new List<TalentNode>[4];
            for (int b = 0; b < 4; b++) branches[b] = new List<TalentNode>(4);

            if (activeCore.nodes != null)
            {
                for (int i = 0; i < activeCore.nodes.Length; i++)
                {
                    var n = activeCore.nodes[i];
                    if (n == null) continue;
                    int bi = Mathf.Clamp(n.branchIndex, 0, 3);
                    branches[bi].Add(n);
                }
            }

            TalentNode activeNode = null;
            if (!string.IsNullOrEmpty(selectedKey) && activeCore.nodes != null)
            {
                for (int i = 0; i < activeCore.nodes.Length; i++)
                {
                    if (activeCore.nodes[i] != null && activeCore.nodes[i].id == selectedKey)
                    {
                        activeNode = activeCore.nodes[i];
                        break;
                    }
                }
            }

            var scroll = UiFlatKit.CreateVerticalScroll(leftPane, "BranchScroll", out var content);
            SetTopRect((RectTransform)scroll.transform, 0f, -112f, 1176f, 700f);
            leftChildren.Add(scroll.gameObject);

            const float colGap = 36f;
            float colW = (1166f - colGap) * 0.5f;
            float[] colY = { 0f, 0f };

            for (int b = 0; b < 4; b++)
            {
                var list = branches[b];
                if (list.Count == 0) continue;

                int col = b % 2;
                float bx = col * (colW + colGap);
                float by = colY[col];

                var first = list[0];
                var bTitle = UiFlatKit.CreateText(content, "BTitle_" + b, first.branchName, 22, coreCol);
                SetTopRect(bTitle.rectTransform, bx, by, colW * 0.55f, 30f);

                if (!string.IsNullOrEmpty(first.branchTag))
                {
                    var bTag = UiFlatKit.CreateText(content, "BTag_" + b, first.branchTag, 15, UiFlatKit.TextDim, TextAnchor.MiddleRight);
                    SetTopRect(bTag.rectTransform, bx + colW * 0.40f, by, colW * 0.60f, 30f);
                }

                var bDiv = UiFlatKit.CreateDivider(content, "BDiv_" + b, UiFlatKit.Divider);
                SetTopRect(bDiv.rectTransform, bx, by - 36f, colW, 1f);

                by -= 48f;

                for (int k = 0; k < list.Count; k++)
                {
                    var node = list[k];
                    bool isSel = node == activeNode;

                    var nBox = UiFlatKit.CreateBorderedBox(
                        content, "NodeBtn_" + node.id,
                        isSel ? UiFlatKit.SelectFill : UiFlatKit.ClearFill,
                        isSel ? Color.white : new Color(1f, 1f, 1f, 0.14f),
                        1f, raycastTarget: true);
                    SetTopRect(nBox.Root, bx, by, colW, 52f);

                    var capturedNode = node;
                    var btn = nBox.Root.gameObject.AddComponent<Button>();
                    btn.targetGraphic = nBox.Fill;
                    btn.transition = Selectable.Transition.None;
                    btn.onClick.AddListener(() =>
                    {
                        Sfx.Play(Sfx.UiClick, 0.40f);
                        selectedKey = capturedNode.id;
                        RefreshAll();
                    });

                    string nName = !string.IsNullOrEmpty(node.displayName) ? node.displayName : $"{node.branchName} {node.tier}";
                    var nameTxt = UiFlatKit.CreateText(nBox.Root, "Name", nName, 19, UiFlatKit.TextMain);
                    SetTopRect(nameTxt.rectTransform, 14f, 0f, colW * 0.56f, 52f);

                    string rangeStr = FormatNodeRange(node);
                    var valTxt = UiFlatKit.CreateText(nBox.Root, "Val", rangeStr, 16, UiFlatKit.AccentGold, TextAnchor.MiddleRight);
                    SetTopRect(valTxt.rectTransform, colW * 0.50f, 0f, colW * 0.50f - 14f, 52f);

                    by -= 62f;
                }

                colY[col] = by - 20f;
            }

            content.sizeDelta = new Vector2(0f, Mathf.Max(10f, Mathf.Max(-colY[0], -colY[1])));

            // 右侧大竖卡
            string theme = ThemeOfCore(activeCore.coreType);
            Sprite face = UICardStyle.FaceSprite(CardTier.Core, theme);
            Sprite emblem = TalentPanel.CoreEmblem(activeCore.coreType);

            if (activeNode != null)
            {
                UiTooltipStat[] stats = null;
                if (activeNode.rankValues != null && activeNode.rankValues.Length > 0)
                {
                    string v1 = TalentPanel.FormatRankValue(activeNode.effect, activeNode.rankValues[0]);
                    string vmax = TalentPanel.FormatRankValue(activeNode.effect, activeNode.rankValues[activeNode.rankValues.Length - 1]);
                    stats = activeNode.rankValues.Length > 1
                        ? new[] { new UiTooltipStat("1 级", v1), new UiTooltipStat("满级", vmax) }
                        : new[] { new UiTooltipStat("数值", v1) };
                }

                string nodeTitle = !string.IsNullOrEmpty(activeNode.displayName) ? activeNode.displayName : activeNode.branchName;
                ApplyDetailCard(
                    face, nodeTitle,
                    $"{activeCore.faculty}·{activeNode.branchName}",
                    coreCol, emblem, activeNode.branchTag, stats, activeNode.description);
            }
            else
            {
                ApplyDetailCard(
                    face, $"{activeCore.faculty} · {activeCore.coreName}",
                    $"{UiFlatKit.CoreShortLabel(activeCore.coreType)}核心",
                    coreCol, emblem, "", null, BackpackPanel.BuildCoreRootSummary(activeCore));
            }
        }

        private static string FormatNodeRange(TalentNode node)
        {
            if (node == null || node.rankValues == null || node.rankValues.Length == 0) return "";
            string first = TalentPanel.FormatRankValue(node.effect, node.rankValues[0]);
            if (node.rankValues.Length == 1) return first;
            string last = TalentPanel.FormatRankValue(node.effect, node.rankValues[node.rankValues.Length - 1]);
            return $"{first} → {last}";
        }

        private static string ThemeOfCore(TalentCore core)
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

        // ════════════════════════════════════════════════════
        //  Tab 4: 圣遗物
        // ════════════════════════════════════════════════════

        private void RenderRelicsTab()
        {
            var all = RelicState.All;
            RelicState.Relic active = null;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].id == selectedKey) { active = all[i]; break; }
            }
            if (active == null && all.Length > 0)
            {
                active = all[0];
                selectedKey = active.id;
            }

            var scroll = UiFlatKit.CreateVerticalScroll(leftPane, "RelicScroll", out var content);
            SetTopRect((RectTransform)scroll.transform, 0f, 0f, 1176f, 812f);
            leftChildren.Add(scroll.gameObject);

            const int cols = 3;
            const float gap = 20f;
            float tileW = (1166f - gap * (cols - 1)) / cols;
            const float tileH = 208f;
            Color goldBorder = new Color(1f, 0.80f, 0.35f, 0.58f);

            for (int i = 0; i < all.Length; i++)
            {
                var r = all[i];
                int c = i % cols;
                int row = i / cols;
                bool sel = r == active;

                var captured = r;
                var spr = SpriteLoader.Load("Art/Relics/" + r.icon, 100f) ?? SpriteFactory.Diamond;
                CreateTile(
                    content, r.name, spr, goldBorder, sel,
                    c * (tileW + gap), -row * (tileH + gap), tileW, tileH, 102f,
                    () => { selectedKey = captured.id; RefreshAll(); });
            }

            int rows = (all.Length + cols - 1) / cols;
            content.sizeDelta = new Vector2(0f, Mathf.Max(10f, rows * (tileH + gap)));

            if (active != null)
            {
                var spr = SpriteLoader.Load("Art/Relics/" + active.icon, 100f) ?? SpriteFactory.Diamond;
                ApplyDetailCard(
                    UICardStyle.FaceSprite(CardTier.Legendary, null),
                    active.name, "传说圣遗物", UiFlatKit.AccentGold, spr, "", null, active.desc);
            }
        }

        // ════════════════════════════════════════════════════
        //  Tab 5: 敌人与地图
        // ════════════════════════════════════════════════════

        private void RenderMapsTab()
        {
            if (selectedMapIdx < 0 || selectedMapIdx >= Maps.Length) selectedMapIdx = 0;

            string[][] mapFilters = new string[Maps.Length][];
            for (int i = 0; i < Maps.Length; i++) mapFilters[i] = new[] { i.ToString(), Maps[i].Name };
            BuildFilterStrip(mapFilters, selectedMapIdx.ToString(), k =>
            {
                selectedMapIdx = int.Parse(k);
                selectedKey = "";
                RefreshAll();
            });

            var map = Maps[selectedMapIdx];

            // 地图机制档案条（零底色块，1px 缩略图框 + 底部分割线）
            var banner = UiFlatKit.CreateRect(leftPane, "MapBanner");
            SetTopRect(banner, 0f, -56f, 1176f, 144f);
            leftChildren.Add(banner.gameObject);

            var thumbBox = UiFlatKit.CreateBorderedBox(banner, "Thumb", UiFlatKit.ClearFill, UiFlatKit.BorderSubtle, 1f);
            SetTopRect(thumbBox.Root, 0f, 0f, 224f, 126f);

            var thumbGo = new GameObject("Img");
            thumbGo.transform.SetParent(thumbBox.Root, false);
            var thumbImg = thumbGo.AddComponent<Image>();
            thumbImg.sprite = SpriteLoader.Load(map.BgPath, 100f);
            thumbImg.preserveAspect = false;
            thumbImg.raycastTarget = false;
            var tRt = thumbImg.rectTransform;
            tRt.anchorMin = Vector2.zero;
            tRt.anchorMax = Vector2.one;
            tRt.offsetMin = new Vector2(1f, 1f);
            tRt.offsetMax = new Vector2(-1f, -1f);
            thumbGo.transform.SetAsFirstSibling();

            var mName = UiFlatKit.CreateText(banner, "Name", map.Name, 26, Color.white);
            SetTopRect(mName.rectTransform, 248f, -2f, 220f, 34f);

            var mTier = UiFlatKit.CreateText(banner, "Tier", map.Tier, 17, UiFlatKit.AccentGold);
            SetTopRect(mTier.rectTransform, 420f, -6f, 240f, 28f);

            var mMech = UiFlatKit.CreateText(banner, "Mech", map.Mechanic, 17, UiFlatKit.TextBody, TextAnchor.UpperLeft, true);
            SetTopRect(mMech.rectTransform, 248f, -40f, 920f, 44f);

            var mBoss = UiFlatKit.CreateText(banner, "Boss", map.BossTrigger, 17, UiFlatKit.BossRed, TextAnchor.UpperLeft, true);
            SetTopRect(mBoss.rectTransform, 248f, -86f, 920f, 40f);

            var bDiv = UiFlatKit.CreateDivider(banner, "Div", UiFlatKit.Divider);
            SetTopRect(bDiv.rectTransform, 0f, -143f, 1176f, 1f);

            // 筛选当前地图敌人（普通 → 精英 → BOSS）
            var list = new List<EnemyConfig>(8);
            for (int i = 0; i < enemies.Length; i++)
            {
                var e = enemies[i];
                if (e != null && !string.IsNullOrEmpty(e.enemyId) && e.enemyId.StartsWith(map.Prefix))
                {
                    list.Add(e);
                }
            }
            list.Sort((a, b) => a.rank.CompareTo(b.rank));

            EnemyConfig active = null;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].enemyId == selectedKey) { active = list[i]; break; }
            }
            if (active == null && list.Count > 0)
            {
                active = list[list.Count - 1]; // 默认优先展示本图 BOSS
                selectedKey = active.enemyId;
            }

            var scroll = UiFlatKit.CreateVerticalScroll(leftPane, "EnemyScroll", out var content);
            SetTopRect((RectTransform)scroll.transform, 0f, -220f, 1176f, 592f);
            leftChildren.Add(scroll.gameObject);

            const int cols = 3;
            const float gap = 18f;
            float tileW = (1166f - gap * (cols - 1)) / cols;
            const float tileH = 178f;

            for (int i = 0; i < list.Count; i++)
            {
                var e = list[i];
                int c = i % cols;
                int r = i / cols;
                bool sel = e == active;

                var captured = e;
                Color rankCol = EnemyRankColor(e.rank);
                CreateTile(
                    content, e.displayName, UiFlatKit.EnemyIcon(e) ?? SpriteFactory.Circle,
                    rankCol, sel,
                    c * (tileW + gap), -r * (tileH + gap), tileW, tileH, 94f,
                    () => { selectedKey = captured.enemyId; RefreshAll(); });
            }

            int rows = (list.Count + cols - 1) / cols;
            content.sizeDelta = new Vector2(0f, Mathf.Max(10f, rows * (tileH + gap)));

            if (active != null) ShowEnemyCard(active, map);
        }

        private void ShowEnemyCard(EnemyConfig e, MapMeta map)
        {
            CardTier faceTier = e.rank == EnemyRank.Boss ? CardTier.Legendary
                : e.rank == EnemyRank.Elite ? CardTier.Epic
                : CardTier.Normal;

            string rankLabel = e.rank == EnemyRank.Boss ? "BOSS"
                : e.rank == EnemyRank.Elite ? "精英"
                : "普通";

            var stats = new[]
            {
                new UiTooltipStat("生命", $"{e.maxHealth:0}"),
                new UiTooltipStat("防御", $"{e.defense:0}"),
                new UiTooltipStat("移速", $"{e.moveSpeed:0.0}m/s"),
                new UiTooltipStat("地图", map.Name),
            };

            ApplyDetailCard(
                UICardStyle.FaceSprite(faceTier, null),
                e.displayName,
                $"{rankLabel} · {map.Name}",
                EnemyRankColor(e.rank),
                UiFlatKit.EnemyIcon(e) ?? SpriteFactory.Circle,
                BuildEnemyTraits(e),
                stats,
                DescribeEnemySkill(e));
        }

        private static Color EnemyRankColor(EnemyRank rank)
        {
            switch (rank)
            {
                case EnemyRank.Boss: return UiFlatKit.BossRed;
                case EnemyRank.Elite: return new Color(0.74f, 0.52f, 1f, 0.85f);
                default: return new Color(0.62f, 0.70f, 0.80f, 0.55f);
            }
        }

        private static string BuildEnemyTraits(EnemyConfig e)
        {
            var partsList = new List<string>(4);
            if (e.flying) partsList.Add("飞行");
            if (e.waterOnly) partsList.Add("仅限水域");
            if (e.physicalResist != 0f) partsList.Add($"物抗 {e.physicalResist:+0;-0}%");
            if (e.elementResist != 0f) partsList.Add($"元抗 {e.elementResist:+0;-0}%");
            if (e.knockbackResistance >= 50f) partsList.Add($"抗击退 {e.knockbackResistance:0}%");
            if (e.controlResist >= 40f) partsList.Add($"抗控 {e.controlResist:0}%");
            return partsList.Count > 0 ? string.Join(" · ", partsList) : "";
        }

        private static string DescribeEnemySkill(EnemyConfig e)
        {
            switch (e.enemyId)
            {
                case "Enemy_A_BOSS_001":
                    return "大型站桩考卷，本体无敌——每击杀 1 只周围小怪扣 1% 血！在场期间刷怪加速 ×0.75，释放 16 发包围弹幕环并给小怪挂加速加攻光环。";
                case "Enemy_B_BOSS_001":
                    return "从左右边缘齐射 3 排横穿全屏的水弹（可被近战或喷泉清除），交替释放三连环形声波并召唤麻雀助战。";
                case "Enemy_C_BOSS_001":
                    return "释放 120° 支援弹幕（打玩家减速，打友军回血 50% 并提速加伤）；每掉 25% 血召唤护盾地砖（2/4/6 块），地砖存在时无敌，需踩碎解除。";
                case "Enemy_D_BOSS_001":
                    return "金色汤勺法阵召唤三只牛肉汤；抛出热汤弹爆炸留下持续 5 秒半径 2m 油渍；近身发动 120° 大范围汤勺斩击。";
                case "Enemy_E_BOSS_001":
                    return "常态减伤 70%（受伤 ×0.3），眩晕时易伤 150%！蓄力后 26 m/s 火焰冲撞，撞墙晕 3s，引诱进球门晕 7s；醒来接 5s 清弹旋风。";
                case "Enemy_F_BOSS_001":
                    return "三阶段聚变终极首领（65% / 30% 锁血转阶段）。P1 发射双束旋转诊断激光与纵场等离子环；P2 沿滑轨裂开成「双 C 检修形态」，外甲减伤 ×0.40、中心等离子核易伤 ×1.40 并周期拉出电弧夹击；P3 合龙触发反场箍缩，每 7s 在向心引力与反场斥力冲击波间翻转并升级三束激光！";
            }

            if (e.skillIds == null || e.skillIds.Length == 0)
                return e.moveMode == MoveMode.Orbit ? "围绕玩家走位压迫，靠高频率碰撞施压。" : "纯近战追击单位。";

            var desc = new List<string>(e.skillIds.Length);
            for (int i = 0; i < e.skillIds.Length; i++)
            {
                switch (e.skillIds[i])
                {
                    case "Enemy_skill_scatter3": desc.Add("发射三连扇形散射弹幕"); break;
                    case "Enemy_skill_shot_heavy": desc.Add("远程发射高伤重型慢弹"); break;
                    case "Enemy_skill_shot_fast": desc.Add("高速点射单发子弹"); break;
                    case "Enemy_skill_cone_wide": desc.Add("近身发动 140° 宽扇形重击"); break;
                    case "Enemy_skill_charge_short": desc.Add("短距离突然突进冲撞"); break;
                    case "Enemy_skill_charge_long": desc.Add("长距离重装蓄力冲锋"); break;
                    case "Enemy_skill_spike_fast": desc.Add("在玩家脚下释放预警地刺"); break;
                    case "Enemy_skill_ally_heal": desc.Add("周期性为周围友军恢复 8% 生命"); break;
                    case "Enemy_skill_ally_haste": desc.Add("周期性给周围友军施加群体加速"); break;
                    case "Enemy_skill_ally_rally": desc.Add("群体激励光环：回血 10% 并加攻 30%"); break;
                    case "Enemy_skill_basketball": desc.Add("向玩家投掷高速篮球"); break;
                    case "Enemy_skill_sonic_ring": desc.Add("以自身为中心释放环形声波冲击"); break;
                    case "Enemy_skill_penguin_kick": desc.Add("极短前摇发动高速飞踢突进"); break;
                    default: desc.Add("拥有专属主动技能"); break;
                }
            }

            return string.Join("；", desc) + "。";
        }

        // ════════════════════════════════════════════════════
        //  通用渲染助手
        // ════════════════════════════════════════════════════

        private void BuildFilterStrip(string[][] items, string currentKey, Action<string> onPick)
        {
            float x = 0f;
            for (int i = 0; i < items.Length; i++)
            {
                string key = items[i][0];
                string label = items[i][1];
                float w = Mathf.Max(56f, label.Length * 24f + 16f);

                var link = UiFlatKit.CreateTabLink(leftPane, label, 20, w, 36f, () => onPick(key));
                link.SetActive(key == currentKey);
                SetTopRect((RectTransform)link.Button.transform, x, 0f, w, 36f);
                leftChildren.Add(link.Button.gameObject);
                x += w + 18f;
            }
        }

        private void CreateTile(
            Transform parent, string name, Sprite icon, Color borderColor, bool selected,
            float x, float y, float w, float h, float iconSize, Action onClick)
        {
            var box = UiFlatKit.CreateBorderedBox(
                parent, "Tile_" + name,
                selected ? UiFlatKit.SelectFill : UiFlatKit.ClearFill,
                selected ? Color.white : borderColor,
                1f, raycastTarget: true);
            SetTopRect(box.Root, x, y, w, h);

            var btn = box.Root.gameObject.AddComponent<Button>();
            btn.targetGraphic = box.Fill;
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() =>
            {
                Sfx.Play(Sfx.UiClick, 0.40f);
                onClick?.Invoke();
            });

            var imgGo = new GameObject("Icon");
            imgGo.transform.SetParent(box.Root, false);
            var img = imgGo.AddComponent<Image>();
            img.sprite = icon;
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.color = icon != null ? Color.white : new Color(1f, 1f, 1f, 0f);
            SetTopRect(img.rectTransform, (w - iconSize) * 0.5f, -18f, iconSize, iconSize);

            var txt = UiFlatKit.CreateText(box.Root, "Name", name, 19, UiFlatKit.TextMain, TextAnchor.MiddleCenter);
            SetTopRect(txt.rectTransform, 8f, -(h - 38f), w - 16f, 28f);
        }

        private void ApplyDetailCard(
            Sprite face, string title, string tag, Color tagColor,
            Sprite icon, string comment, UiTooltipStat[] stats, string desc)
        {
            cardFace.sprite = face;
            cardFace.color = Color.white;

            cardTitle.text = title;
            cardTag.text = tag;
            cardTag.color = tagColor;

            cardIcon.sprite = icon;
            cardIcon.enabled = icon != null;
            cardIcon.color = Color.white;

            bool hasComment = !string.IsNullOrEmpty(comment);
            cardComment.gameObject.SetActive(hasComment);
            cardComment.text = comment ?? "";

            float innerW = 328f;
            const float padX = 24f;
            float y = hasComment ? -270f : -234f;

            for (int i = 0; i < cardStatCells.Count; i++) Destroy(cardStatCells[i]);
            cardStatCells.Clear();

            bool hasStats = stats != null && stats.Length > 0;
            cardDivTop.gameObject.SetActive(hasStats);
            cardStatsRect.gameObject.SetActive(hasStats);
            cardDivBot.gameObject.SetActive(hasStats);

            if (hasStats)
            {
                SetTopRect(cardDivTop.rectTransform, padX, y, innerW, 1f);
                y -= 10f;

                int rows = (stats.Length + 1) / 2;
                float colGap = 32f;
                float colW = (innerW - colGap) * 0.5f;
                const float rowH = 26f;
                const float rowGap = 6f;
                float gridH = rows * rowH + Mathf.Max(0, rows - 1) * rowGap;

                SetTopRect(cardStatsRect, padX, y, innerW, gridH);

                for (int i = 0; i < stats.Length; i++)
                {
                    int col = i % 2;
                    int row = i / 2;
                    var cell = UiFlatKit.CreateRect(cardStatsRect, "S_" + i);
                    SetTopRect(cell, col * (colW + colGap), -row * (rowH + rowGap), colW, rowH);
                    cardStatCells.Add(cell.gameObject);

                    var kTxt = UiFlatKit.CreateText(cell, "K", stats[i].Label, 16, UiFlatKit.TextSub, TextAnchor.MiddleLeft);
                    UiFlatKit.Stretch(kTxt.rectTransform);
                    var vTxt = UiFlatKit.CreateText(cell, "V", stats[i].Value, 18, Color.white, TextAnchor.MiddleRight);
                    UiFlatKit.Stretch(vTxt.rectTransform);
                }

                y -= gridH + 10f;
                SetTopRect(cardDivBot.rectTransform, padX, y, innerW, 1f);
                y -= 14f;
            }

            float availH = Mathf.Max(80f, 584f + y - 16f);
            SetTopRect(cardDescScrollRt, padX, y, innerW, availH);

            cardDesc.text = desc ?? "";
            float descH = MeasureTextHeight(cardDesc, innerW);
            cardDescContent.sizeDelta = new Vector2(0f, descH);
            cardDesc.rectTransform.sizeDelta = new Vector2(0f, descH);
        }

        private static float MeasureTextHeight(Text text, float width)
        {
            if (text == null || string.IsNullOrEmpty(text.text)) return 10f;
            var settings = text.GetGenerationSettings(new Vector2(width, 0f));
            var gen = new TextGenerator();
            float h = gen.GetPreferredHeight(text.text, settings);
            float scale = text.canvas != null && text.canvas.scaleFactor > 0f ? text.canvas.scaleFactor : 1f;
            return Mathf.Max(10f, Mathf.Ceil(h / scale) + 8f);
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
