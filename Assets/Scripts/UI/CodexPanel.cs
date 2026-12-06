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
    ///  · 右侧复用升级三选一同款原画牌面大竖卡（UICardStyle.FaceSprite）。
    /// </summary>
    public sealed class CodexPanel : MonoBehaviour
    {
        private enum Tab { Weapons, Parts, Cores, Relics, Maps }

        private GameObject rootGo;
        private Action onClose;

        private readonly UiFlatKit.TabLink[] mainTabs = new UiFlatKit.TabLink[5];
        private RectTransform leftPane;
        private readonly List<GameObject> leftChildren = new List<GameObject>(64);

        // 右侧原画竖卡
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
            UiFlatKit.SetTopRect(header, 0f, 0f, 1680f, 64f);

            var title = UiFlatKit.CreateText(header, "Title", "图鉴", 42, UiFlatKit.TextMain, TextAnchor.MiddleLeft);
            UiFlatKit.SetTopRect(title.rectTransform, 0f, 0f, 160f, 52f);

            string[] tabNames = { "武器", "配件", "核心", "圣遗物", "敌人与地图" };
            float[] tabWidths = { 84f, 84f, 84f, 108f, 152f };
            float tx = 966f;

            for (int i = 0; i < tabNames.Length; i++)
            {
                int idx = i;
                var tab = UiFlatKit.CreateTabLink(header, tabNames[i], 24, tabWidths[i], 44f, () => SwitchTab((Tab)idx));
                UiFlatKit.SetTopRect((RectTransform)tab.Button.transform, tx, -4f, tabWidths[i], 44f);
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
            UiFlatKit.SetTopRect(div.rectTransform, 0f, -63f, 1680f, 1f);

            // ── 左侧浏览区（宽 1176，高 812）──
            leftPane = UiFlatKit.CreateRect(container, "LeftPane");
            UiFlatKit.SetTopRect(leftPane, 0f, -108f, 1176f, 812f);

            // ── 右侧原画竖卡 ──
            BuildDetailCard(container);
        }

        private void BuildDetailCard(RectTransform parent)
        {
            var cardRt = UiFlatKit.CreateRect(parent, "DetailCard");
            UiFlatKit.SetTopRect(cardRt, 1252f, -154f, 420f, 630f);

            cardFace = UiFlatKit.CreateFullImage(cardRt, "Face", null);
            cardFace.preserveAspect = true;

            var maskImg = UiFlatKit.CreateFullImage(cardRt, "Mask", SpriteFactory.Square, new Color(0.02f, 0.04f, 0.09f, 0.80f));
            var maskRt = maskImg.rectTransform;
            maskRt.offsetMin = new Vector2(22f, 20f);
            maskRt.offsetMax = new Vector2(-22f, -26f);

            const float innerW = 328f;
            const float padX = 24f;

            cardTitle = UiFlatKit.CreateText(maskRt, "Title", "", 28, Color.white, TextAnchor.MiddleCenter, true);
            UiFlatKit.SetTopRect(cardTitle.rectTransform, padX, -18f, innerW, 40f);

            cardTag = UiFlatKit.CreateText(maskRt, "Tag", "", 17, UiFlatKit.AccentBlue, TextAnchor.MiddleCenter);
            UiFlatKit.SetTopRect(cardTag.rectTransform, padX, -60f, innerW, 24f);

            var iconGo = new GameObject("Icon");
            iconGo.transform.SetParent(maskRt, false);
            cardIcon = iconGo.AddComponent<Image>();
            cardIcon.preserveAspect = true;
            cardIcon.raycastTarget = false;
            UiFlatKit.SetTopRect(cardIcon.rectTransform, (376f - 118f) * 0.5f, -96f, 118f, 118f);

            cardComment = UiFlatKit.CreateText(maskRt, "Comment", "", 19, UiFlatKit.AccentGold, TextAnchor.MiddleCenter, true);
            UiFlatKit.SetTopRect(cardComment.rectTransform, padX, -228f, innerW, 30f);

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
                ? boot.WeaponTypes : null;
            if (weapons == null)
            {
                weapons = DefaultContent.CreateWeapons();
                tempAssets.AddRange(weapons);
            }

            parts = boot != null && boot.WeaponParts != null && boot.WeaponParts.Length > 0
                ? boot.WeaponParts : null;
            if (parts == null)
            {
                parts = DefaultContent.CreateWeaponParts();
                tempAssets.AddRange(parts);
            }

            enemies = boot != null && boot.EnemyTypes != null && boot.EnemyTypes.Length > 0
                ? boot.EnemyTypes : null;
            if (enemies == null)
            {
                enemies = DefaultContent.CreateEnemies();
                tempAssets.AddRange(enemies);
            }

            if (boot != null && boot.TalentTrees != null && boot.TalentTrees.Length > 0)
            {
                cores = boot.TalentTrees;
            }
            else
            {
                cores = new[]
                {
                    DefaultContent.CreateTalentTree(),
                    DefaultContent.CreateFireTalentTree(),
                    DefaultContent.CreatePoisonTalentTree(),
                    DefaultContent.CreateElectricTalentTree(),
                };
                tempAssets.AddRange(cores);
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

            var active = RenderGridTab(
                filtered, "WeaponScroll", -54f, 758f, cols: 4, gap: 18f, tileH: 152f, iconSize: 82f,
                w => w.weaponId,
                w => w.displayName,
                UiFlatKit.WeaponIcon,
                w => UiFlatKit.RarityBorderColor(w.cardTier));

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

            ApplyDetailCard(
                UICardStyle.FaceSprite(w.cardTier, null),
                w.displayName,
                $"{UiFlatKit.RarityLabel(w.cardTier)} · {UiFlatKit.WeaponTypeLabel(w.type)}",
                col,
                UiFlatKit.WeaponIcon(w),
                w.cardHint,
                stats,
                BuildWeaponDetail(w));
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

            var active = RenderGridTab(
                filtered, "PartScroll", -54f, 758f, cols: 5, gap: 16f, tileH: 132f, iconSize: 66f,
                p => p.partId,
                p => p.displayName,
                p => UiFlatKit.PartIcon(p) ?? SpriteFactory.Diamond,
                p => UiFlatKit.RarityBorderColor(p.rarity));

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

            const float cardGap = 16f;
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
                UiFlatKit.SetTopRect(box.Root, i * (cardW + cardGap), 0f, cardW, 84f);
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
                img.sprite = UiFlatKit.CoreEmblem(c.coreType);
                img.preserveAspect = true;
                img.raycastTarget = false;
                UiFlatKit.SetTopRect(img.rectTransform, 14f, -16f, 52f, 52f);

                var t1 = UiFlatKit.CreateText(
                    box.Root, "Name", $"{c.faculty} · {UiFlatKit.CoreShortLabel(c.coreType)}", 21, Color.white);
                UiFlatKit.SetTopRect(t1.rectTransform, 78f, -14f, cardW - 88f, 28f);

                var t2 = UiFlatKit.CreateText(box.Root, "Sub", c.coreName, 15, accent);
                UiFlatKit.SetTopRect(t2.rectTransform, 78f, -44f, cardW - 88f, 24f);
            }

            var activeCore = cores[selectedCoreIdx];
            Color coreCol = UiFlatKit.CoreAccentColor(activeCore.coreType);

            // 按 branchIndex 动态分组（支持 4/5+ 条分支，2 列向下延展滚动）
            int branchCount = Mathf.Max(4, activeCore.BranchCount);
            var branches = new List<TalentNode>[branchCount];
            for (int b = 0; b < branchCount; b++) branches[b] = new List<TalentNode>(4);

            if (activeCore.nodes != null)
            {
                for (int i = 0; i < activeCore.nodes.Length; i++)
                {
                    var n = activeCore.nodes[i];
                    if (n == null) continue;
                    int bi = Mathf.Clamp(n.branchIndex, 0, branchCount - 1);
                    branches[bi].Add(n);
                }
            }

            for (int b = 0; b < branchCount; b++)
            {
                branches[b].Sort((a, bNode) => a.tier.CompareTo(bNode.tier));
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
            UiFlatKit.SetTopRect((RectTransform)scroll.transform, 0f, -112f, 1176f, 700f);
            leftChildren.Add(scroll.gameObject);

            const float colGap = 36f;
            float colW = (1166f - colGap) * 0.5f;
            float[] colY = { 0f, 0f };

            for (int b = 0; b < branchCount; b++)
            {
                var list = branches[b];
                if (list.Count == 0) continue;

                int col = b % 2;
                float bx = col * (colW + colGap);
                float by = colY[col];

                var first = list[0];
                var bTitle = UiFlatKit.CreateText(content, "BTitle_" + b, first.branchName, 22, coreCol);
                UiFlatKit.SetTopRect(bTitle.rectTransform, bx, by, colW * 0.55f, 30f);

                if (!string.IsNullOrEmpty(first.branchTag))
                {
                    var bTag = UiFlatKit.CreateText(content, "BTag_" + b, first.branchTag, 15, UiFlatKit.TextDim, TextAnchor.MiddleRight);
                    UiFlatKit.SetTopRect(bTag.rectTransform, bx + colW * 0.40f, by, colW * 0.60f, 30f);
                }

                var bDiv = UiFlatKit.CreateDivider(content, "BDiv_" + b, UiFlatKit.Divider);
                UiFlatKit.SetTopRect(bDiv.rectTransform, bx, by - 36f, colW, 1f);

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
                    UiFlatKit.SetTopRect(nBox.Root, bx, by, colW, 52f);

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
                    UiFlatKit.SetTopRect(nameTxt.rectTransform, 14f, 0f, colW * 0.56f, 52f);

                    var valTxt = UiFlatKit.CreateText(nBox.Root, "Val", FormatNodeRange(node), 16, UiFlatKit.AccentGold, TextAnchor.MiddleRight);
                    UiFlatKit.SetTopRect(valTxt.rectTransform, colW * 0.50f, 0f, colW * 0.50f - 14f, 52f);

                    by -= 62f;
                }

                colY[col] = by - 20f;
            }

            content.sizeDelta = new Vector2(0f, Mathf.Max(10f, Mathf.Max(-colY[0], -colY[1])));

            // 右侧大竖卡
            Sprite face = UICardStyle.FaceSprite(CardTier.Core, UiFlatKit.CoreTheme(activeCore.coreType));
            Sprite emblem = UiFlatKit.CoreEmblem(activeCore.coreType);

            if (activeNode != null)
            {
                UiTooltipStat[] stats = null;
                if (activeNode.rankValues != null && activeNode.rankValues.Length > 0)
                {
                    string v1 = UiFlatKit.FormatRankValue(activeNode.effect, activeNode.rankValues[0]);
                    string vmax = UiFlatKit.FormatRankValue(activeNode.effect, activeNode.rankValues[activeNode.rankValues.Length - 1]);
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
                    coreCol, emblem, "", null, UiFlatKit.BuildCoreRootSummary(activeCore));
            }
        }

        private static string FormatNodeRange(TalentNode node)
        {
            if (node == null || node.rankValues == null || node.rankValues.Length == 0) return "";
            string first = UiFlatKit.FormatRankValue(node.effect, node.rankValues[0]);
            if (node.rankValues.Length == 1) return first;
            string last = UiFlatKit.FormatRankValue(node.effect, node.rankValues[node.rankValues.Length - 1]);
            return $"{first} → {last}";
        }

        // ════════════════════════════════════════════════════
        //  Tab 4: 圣遗物
        // ════════════════════════════════════════════════════

        private void RenderRelicsTab()
        {
            Color goldBorder = new Color(1f, 0.80f, 0.35f, 0.58f);
            var active = RenderGridTab(
                RelicState.All, "RelicScroll", 0f, 812f, cols: 3, gap: 20f, tileH: 208f, iconSize: 102f,
                r => r.id,
                r => r.name,
                r => SpriteLoader.Load("Art/Relics/" + r.icon, 100f) ?? SpriteFactory.Diamond,
                _ => goldBorder);

            if (active != null)
            {
                var spr = SpriteLoader.Load("Art/Relics/" + active.icon, 100f) ?? SpriteFactory.Diamond;
                ApplyDetailCard(
                    UICardStyle.FaceSprite(CardTier.Legendary, null),
                    active.name, "传说圣遗物", UiFlatKit.AccentGold, spr, "", null, active.desc);
            }
        }

        // ════════════════════════════════════════════════════
        //  Tab 5: 敌人与地图（唯一数据源：MapCatalog.All）
        // ════════════════════════════════════════════════════

        private void RenderMapsTab()
        {
            var maps = MapCatalog.All;
            if (maps == null || maps.Length == 0) return;
            if (selectedMapIdx < 0 || selectedMapIdx >= maps.Length) selectedMapIdx = 0;

            string[][] mapFilters = new string[maps.Length][];
            for (int i = 0; i < maps.Length; i++) mapFilters[i] = new[] { i.ToString(), maps[i].Name };
            BuildFilterStrip(mapFilters, selectedMapIdx.ToString(), k =>
            {
                selectedMapIdx = int.Parse(k);
                selectedKey = "";
                RefreshAll();
            });

            var map = maps[selectedMapIdx];

            // 地图机制档案条
            var banner = UiFlatKit.CreateRect(leftPane, "MapBanner");
            UiFlatKit.SetTopRect(banner, 0f, -56f, 1176f, 144f);
            leftChildren.Add(banner.gameObject);

            var thumbBox = UiFlatKit.CreateBorderedBox(banner, "Thumb", UiFlatKit.ClearFill, UiFlatKit.BorderSubtle, 1f);
            UiFlatKit.SetTopRect(thumbBox.Root, 0f, 0f, 224f, 126f);

            var thumbImg = UiFlatKit.CreateFullImage(thumbBox.Root, "Img", SpriteLoader.Load("Art/Maps/" + map.Id, 100f));
            thumbImg.rectTransform.offsetMin = new Vector2(1f, 1f);
            thumbImg.rectTransform.offsetMax = new Vector2(-1f, -1f);
            thumbImg.transform.SetAsFirstSibling();

            var mName = UiFlatKit.CreateText(banner, "Name", map.Name, 26, Color.white);
            UiFlatKit.SetTopRect(mName.rectTransform, 248f, -2f, 220f, 34f);

            var mTier = UiFlatKit.CreateText(banner, "Tier", $"难度 {UiFlatKit.TierMark(map.Tier)}", 17, UiFlatKit.AccentGold);
            UiFlatKit.SetTopRect(mTier.rectTransform, 420f, -6f, 240f, 28f);

            var mMech = UiFlatKit.CreateText(banner, "Mech", map.CodexMechanic ?? "", 17, UiFlatKit.TextBody, TextAnchor.UpperLeft, true);
            UiFlatKit.SetTopRect(mMech.rectTransform, 248f, -40f, 920f, 44f);

            var mBoss = UiFlatKit.CreateText(banner, "Boss", map.CodexBossTrigger ?? "", 17, UiFlatKit.BossRed, TextAnchor.UpperLeft, true);
            UiFlatKit.SetTopRect(mBoss.rectTransform, 248f, -86f, 920f, 40f);

            var bDiv = UiFlatKit.CreateDivider(banner, "Div", UiFlatKit.Divider);
            UiFlatKit.SetTopRect(bDiv.rectTransform, 0f, -143f, 1176f, 1f);

            // 筛选当前地图敌人（普通 → 精英 → BOSS）
            string prefix = "Enemy_" + map.Region + "_";
            var list = new List<EnemyConfig>(8);
            for (int i = 0; i < enemies.Length; i++)
            {
                var e = enemies[i];
                if (e != null && !string.IsNullOrEmpty(e.enemyId) && e.enemyId.StartsWith(prefix))
                {
                    list.Add(e);
                }
            }
            list.Sort((a, b) => a.rank.CompareTo(b.rank));

            var active = RenderGridTab(
                list, "EnemyScroll", -220f, 592f, cols: 3, gap: 18f, tileH: 178f, iconSize: 94f,
                e => e.enemyId,
                e => e.displayName,
                e => UiFlatKit.EnemyIcon(e) ?? SpriteFactory.Circle,
                e => EnemyRankColor(e.rank),
                defaultLast: true);

            if (active != null) ShowEnemyCard(active, map.Name);
        }

        private void ShowEnemyCard(EnemyConfig e, string mapName)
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
                new UiTooltipStat("地图", mapName),
            };

            ApplyDetailCard(
                UICardStyle.FaceSprite(faceTier, null),
                e.displayName,
                $"{rankLabel} · {mapName}",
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
        //  通用渲染助手（含四分页共享的泛型网格渲染器）
        // ════════════════════════════════════════════════════

        private T RenderGridTab<T>(
            IReadOnlyList<T> items,
            string scrollName,
            float scrollTopY,
            float scrollHeight,
            int cols,
            float gap,
            float tileH,
            float iconSize,
            Func<T, string> getKey,
            Func<T, string> getLabel,
            Func<T, Sprite> getIcon,
            Func<T, Color> getBorderColor,
            bool defaultLast = false) where T : class
        {
            T active = null;
            for (int i = 0; i < items.Count; i++)
            {
                if (getKey(items[i]) == selectedKey) { active = items[i]; break; }
            }

            if (active == null && items.Count > 0)
            {
                active = defaultLast ? items[items.Count - 1] : items[0];
                selectedKey = getKey(active);
            }

            var scroll = UiFlatKit.CreateVerticalScroll(leftPane, scrollName, out var content);
            UiFlatKit.SetTopRect((RectTransform)scroll.transform, 0f, scrollTopY, 1176f, scrollHeight);
            leftChildren.Add(scroll.gameObject);

            float tileW = (1166f - gap * (cols - 1)) / cols;
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                int c = i % cols;
                int r = i / cols;
                string key = getKey(item);
                CreateTile(
                    content, getLabel(item), getIcon(item), getBorderColor(item), item == active,
                    c * (tileW + gap), -r * (tileH + gap), tileW, tileH, iconSize,
                    () => { selectedKey = key; RefreshAll(); });
            }

            int rows = (items.Count + cols - 1) / cols;
            content.sizeDelta = new Vector2(0f, Mathf.Max(10f, rows * (tileH + gap)));
            return active;
        }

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
                UiFlatKit.SetTopRect((RectTransform)link.Button.transform, x, 0f, w, 36f);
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
            UiFlatKit.SetTopRect(box.Root, x, y, w, h);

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
            UiFlatKit.SetTopRect(img.rectTransform, (w - iconSize) * 0.5f, -18f, iconSize, iconSize);

            var txt = UiFlatKit.CreateText(box.Root, "Name", name, 19, UiFlatKit.TextMain, TextAnchor.MiddleCenter);
            UiFlatKit.SetTopRect(txt.rectTransform, 8f, -(h - 38f), w - 16f, 28f);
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

            const float innerW = 328f;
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
                UiFlatKit.SetTopRect(cardDivTop.rectTransform, padX, y, innerW, 1f);
                y -= 10f;

                float gridH = UiFlatKit.RenderStatGrid(
                    cardStatsRect, stats, innerW, 32f, cardStatCells, allowHighlight: false);
                UiFlatKit.SetTopRect(cardStatsRect, padX, y, innerW, gridH);

                y -= gridH + 10f;
                UiFlatKit.SetTopRect(cardDivBot.rectTransform, padX, y, innerW, 1f);
                y -= 14f;
            }

            float availH = Mathf.Max(80f, 584f + y - 16f);
            UiFlatKit.SetTopRect(cardDescScrollRt, padX, y, innerW, availH);

            cardDesc.text = desc ?? "";
            float descH = UiFlatKit.MeasureTextHeight(cardDesc, innerW, pad: 8f, minHeight: 10f);
            cardDescContent.sizeDelta = new Vector2(0f, descH);
            cardDesc.rectTransform.sizeDelta = new Vector2(0f, descH);
        }
    }
}
