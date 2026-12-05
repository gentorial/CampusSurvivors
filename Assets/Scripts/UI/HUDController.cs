using UnityEngine;
using UnityEngine.UI;

namespace Campus
{
    /// <summary>
    /// HUD：全部用代码搭建的 uGUI。
    ///
    /// 【为什么不用 TMP】
    ///  TMP 需要预先导入 Essential Resources 才能用中文字体，
    ///  否则运行时报 "TextMeshPro resources not found"。
    ///  这个 Demo 用 Legacy Text 就够，零配置。
    ///
    /// 【为什么 HUD 不持有玩家引用】
    ///  它只订阅 GameEvents。玩家是谁、在哪、怎么写的，HUD 一概不知道。
    ///  以后要把 HUD 换成 UI Toolkit 或者挪到另一个场景，也不用改玩家代码。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HUDController : MonoBehaviour
    {
        private Text hpText;
        private Text hpTextInvert;
        private Text levelText;
        private Text timeText;
        private Text killText;
        private Text talentText;
        private Text weaponText;
        private Text statusText;
        private Text bannerText;
        private Text shieldText;
        private Image shieldFill;
        private GameObject shieldBarRoot;
        private Text weaponPanelText;

        private int lastKills;
        private float lastElapsed;

        private Image hpFill;
        private RectTransform hpFillMask;
        private Image xpFill;
        private GameObject deathPanel;

        // ════════════════════════════════════════════════════
        //  构建
        // ════════════════════════════════════════════════════

        public static HUDController Create(Transform parent)
        {
            var go = new GameObject("[HUD]");
            go.transform.SetParent(parent, false);

            var hud = go.AddComponent<HUDController>();
            hud.BuildUI();

            return hud;
        }

        private void BuildUI()
        {
            // ── Canvas ──
            var canvasGo = new GameObject("Canvas");
            canvasGo.transform.SetParent(transform, false);

            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);   // 横屏：和实际画面一致
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            var safeRt = UiFlatKit.CreateRect(canvasGo.transform, "SafeArea");
            UiFlatKit.Stretch(safeRt);
            safeRt.gameObject.AddComponent<SafeAreaFitter>();

            var root = safeRt;

            // ── 左上：血条（数值居中嵌在血条内，按填充边界做深浅反色）──
            BuildHpBar(root);

            // ── 血条下方：护盾条（没点霜甲时整条隐藏）──
            shieldText = CreateText(root, "ShieldText", "", 28, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(0.55f, 1f),
                new Vector2(40f, -172f), new Vector2(0f, -146f), new Color(0.62f, 0.88f, 1f));

            shieldFill = CreateBar(root, "ShieldBar", new Color(0.45f, 0.82f, 1f),
                new Vector2(0f, 1f), new Vector2(0.55f, 1f),
                new Vector2(40f, -200f), new Vector2(-40f, -178f));

            // 填充条的父节点是 Inner，祖父节点才是底座 Bg；整条隐藏要连底座一起关
            shieldBarRoot = shieldFill != null && shieldFill.transform.parent != null && shieldFill.transform.parent.parent != null
                ? shieldFill.transform.parent.parent.gameObject
                : (shieldFill != null ? shieldFill.transform.parent.gameObject : null);

            // ── 右上：计时 + 击杀 ──
            timeText = CreateText(root, "TimeText", "00:00", 40, TextAnchor.MiddleRight,
                new Vector2(0.55f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -100f), new Vector2(-40f, -48f), Color.white);

            killText = CreateText(root, "KillText", "击杀 0", 34, TextAnchor.MiddleRight,
                new Vector2(0.55f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -140f), new Vector2(-40f, -96f), new Color(1f, 0.9f, 0.6f));

            // ── 右上第三行：经验 + 天赋 ──
    
            // 蓝图：元素核心信息收进背包，地图上不常驻
            talentText = CreateText(root, "TalentText", "", 26, TextAnchor.MiddleRight,
                new Vector2(0.30f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -214f), new Vector2(-40f, -180f), new Color(0.72f, 0.90f, 1f, 0.85f));

            talentText.gameObject.SetActive(false);

            // ── 右上第四行：武器栏（简版，一行摘要）──
            // 蓝图：收进背包（Tab / B 打开），地图上不再常驻文字
            weaponText = CreateText(root, "WeaponText", "", 26, TextAnchor.MiddleRight,
                new Vector2(0.30f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -248f), new Vector2(-40f, -216f), new Color(1f, 0.85f, 0.50f, 0.90f));

            weaponText.gameObject.SetActive(false);

            // ── 左上（血条下方）：武器 / 配件槽位明细 ──
            // 玩家必须能一眼看出「哪把武器、装了几个配件、装的是什么」，
            // 否则配件系统等于隐形的：买了不知道装哪、满了不知道满。
            // 蓝图：同样收进背包，避免遮挡地图
            weaponPanelText = CreateText(root, "WeaponPanel", "", 24, TextAnchor.UpperLeft,
                new Vector2(0f, 0.28f), new Vector2(0.52f, 0.72f),
                new Vector2(40f, 0f), new Vector2(-10f, -210f), new Color(1f, 0.93f, 0.78f, 0.92f));

            weaponPanelText.gameObject.SetActive(false);

            // ── 顶部正中：这一局的进度（第几波 / BOSS 倒计时）──
            statusText = CreateText(root, "StatusText", "", 32, TextAnchor.MiddleCenter,
                new Vector2(0.20f, 1f), new Vector2(0.80f, 1f),
                new Vector2(0f, -46f), new Vector2(0f, -8f), new Color(1f, 0.62f, 0.62f, 0.95f));

            // ── 底部：经验条 ──
            xpFill = CreateBar(root, "XpBar", new Color(1f, 0.85f, 0.30f),
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(40f, 40f), new Vector2(-40f, 66f));

            levelText = CreateText(root, "LevelText", "Lv.1", 34, TextAnchor.MiddleCenter,
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 72f), new Vector2(0f, 120f), Color.white);

            // ── 左下：商店入口提示 ──
    
            // ── 死亡提示（全屏黑底放 Canvas 根下，覆盖刘海屏全区域）──
            deathPanel = CreateDeathPanel(canvasGo.transform);
            deathPanel.SetActive(false);
        }

        private void BuildHpBar(Transform parent)
        {
            var barColor = new Color(0.90f, 0.28f, 0.30f, 1f);
            var darkColor = new Color(0.05f, 0.07f, 0.13f, 1f);
            var trackColor = new Color(0.05f, 0.07f, 0.13f, 0.96f);

            var bg = CreateImage(parent, "HpBarBg", new Color(0.05f, 0.07f, 0.13f, 0.88f),
                new Vector2(0f, 1f), new Vector2(0.55f, 1f),
                new Vector2(40f, -140f), new Vector2(-40f, -102f), false);
            bg.raycastTarget = false;

            var edge = CreateImage(bg.transform, "HpBarEdge", new Color(0.45f, 0.62f, 0.85f, 0.55f),
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, false);
            edge.raycastTarget = false;

            // 内缩 2px 的填充区，深色底盖住 Edge，只保留 2px 亮边并确保未填充区为纯深底
            var inner = CreateImage(bg.transform, "HpBarInner", trackColor,
                Vector2.zero, Vector2.one, new Vector2(2f, 2f), new Vector2(-2f, -2f), false);
            inner.raycastTarget = false;

            // 底层白字：在未填充的深色背景上显眼
            hpText = CreateText(inner.transform, "HpText", "100 / 100", 26, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Color.white);
            hpText.raycastTarget = false;

            // 裁切层：按血量比例伸缩，用 RectMask2D 精准切割红条与深色反色字
            var maskGo = new GameObject("HpBarMask", typeof(RectTransform));
            maskGo.transform.SetParent(inner.transform, false);
            maskGo.AddComponent<RectMask2D>();

            hpFillMask = maskGo.GetComponent<RectTransform>();
            hpFillMask.anchorMin = Vector2.zero;
            hpFillMask.anchorMax = Vector2.one;
            hpFillMask.pivot = new Vector2(0f, 0.5f);
            hpFillMask.offsetMin = Vector2.zero;
            hpFillMask.offsetMax = Vector2.zero;

            hpFill = CreateImage(hpFillMask, "HpBarFill", barColor,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, false);
            hpFill.raycastTarget = false;

            var gloss = CreateImage(hpFillMask, "HpBarGloss", new Color(1f, 1f, 1f, 0.18f),
                new Vector2(0f, 0.55f), Vector2.one, Vector2.zero, Vector2.zero, false);
            gloss.raycastTarget = false;

            // 反色层深色字：与底层白字等宽居中，随 Mask 比例反算 anchorMax.x 保持像素级对齐
            hpTextInvert = CreateText(hpFillMask, "HpTextInvert", "100 / 100", 26, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, darkColor);
            hpTextInvert.rectTransform.pivot = new Vector2(0f, 0.5f);
            hpTextInvert.raycastTarget = false;
        }

        private static Image CreateBar(
            Transform parent, string name, Color color,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            // 外框：深色底 + 1px 亮边，像素风但比原来的半透明块精致
            var bg = CreateImage(parent, name + "Bg", new Color(0.05f, 0.07f, 0.13f, 0.88f),
                anchorMin, anchorMax, offsetMin, offsetMax, false);

            var edge = CreateImage(bg.transform, name + "Edge", new Color(0.45f, 0.62f, 0.85f, 0.55f),
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, false);
            edge.raycastTarget = false;

            // 内缩 2px 的填充区
            var inner = CreateImage(bg.transform, name + "Inner", new Color(0f, 0f, 0f, 0f),
                Vector2.zero, Vector2.one, new Vector2(2f, 2f), new Vector2(-2f, -2f), false);
            inner.raycastTarget = false;

            var fill = CreateImage(inner.transform, name + "Fill", color,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, true);

            // 上半部高光，让条子有厚度
            var gloss = CreateImage(fill.transform, name + "Gloss", new Color(1f, 1f, 1f, 0.18f),
                new Vector2(0f, 0.55f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero, false);
            gloss.raycastTarget = false;

            return fill;
        }

        private static Image CreateImage(
            Transform parent, string name, Color color,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, bool filled)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);

            var img = go.AddComponent<Image>();
            img.color = color;

            // 用一张纯白 sprite，避免 Image 默认没有 sprite 时的怪异表现
            img.sprite = SpriteFactory.Square;
            img.type = Image.Type.Simple;
            img.raycastTarget = false;

            if (filled)
            {
                img.type = Image.Type.Filled;
                img.fillMethod = Image.FillMethod.Horizontal;
                img.fillOrigin = (int)Image.OriginHorizontal.Left;
                img.fillAmount = 1f;
            }

            var rt = img.rectTransform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;

            return img;
        }

        private static Text CreateText(
            Transform parent, string name, string content, int fontSize, TextAnchor anchor,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);

            var text = go.AddComponent<Text>();
            text.text = content;
            text.font = UiFonts.Default;
            text.fontSize = fontSize;
            text.alignment = anchor;
            text.color = color;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;

            var rt = text.rectTransform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;

            return text;
        }

        private GameObject CreateDeathPanel(Transform parent)
        {
            var go = new GameObject("BannerPanel");
            go.transform.SetParent(parent, false);

            var img = go.AddComponent<Image>();
            img.color = new Color(0f, 0f, 0f, 0.72f);
            img.sprite = SpriteFactory.Square;

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() => GameBootstrap.Instance?.Restart());

            var rt = img.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            // 死亡和通关共用这一块横幅：换个文案和颜色就行，
            // 没必要为「赢了」再复制一整份 UI。
            bannerText = CreateText(go.transform, "BannerText", "你倒下了\n\n按 R 重新开始",
                56, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Color.white);

            bannerText.color = new Color(1f, 0.85f, 0.85f);

            return go;
        }

        private void ShowBanner(string content, Color color)
        {
            if (bannerText != null)
            {
                bannerText.text = content;
                bannerText.color = color;
            }

            if (deathPanel != null) deathPanel.SetActive(true);
        }

        // ════════════════════════════════════════════════════
        //  事件订阅
        // ════════════════════════════════════════════════════

        private void OnEnable()
        {
            GameEvents.HealthChanged += OnHealthChanged;
            GameEvents.ShieldChanged += OnShieldChanged;
            GameEvents.ExperienceChanged += OnExperienceChanged;
            GameEvents.LevelUp += OnLevelUp;
            GameEvents.KillCountChanged += OnKillCountChanged;
            GameEvents.WeaponsChanged += RefreshWeapons;
            GameEvents.ElapsedTimeChanged += OnElapsedTimeChanged;
            GameEvents.PlayerDied += OnPlayerDied;
            GameEvents.RunStatusChanged += OnRunStatusChanged;
            GameEvents.RunCleared += OnRunCleared;
        }

        private void OnDisable()
        {
            GameEvents.HealthChanged -= OnHealthChanged;
            GameEvents.ShieldChanged -= OnShieldChanged;
            GameEvents.ExperienceChanged -= OnExperienceChanged;
            GameEvents.LevelUp -= OnLevelUp;
            GameEvents.KillCountChanged -= OnKillCountChanged;
            GameEvents.WeaponsChanged -= RefreshWeapons;
            GameEvents.ElapsedTimeChanged -= OnElapsedTimeChanged;
            GameEvents.PlayerDied -= OnPlayerDied;
            GameEvents.RunStatusChanged -= OnRunStatusChanged;
            GameEvents.RunCleared -= OnRunCleared;
        }

        private void Start()
        {
            // 玩家在 Start 里会广播一次初值；这里再主动拉一次，
            // 保证无论谁先 Start，HUD 一开始就显示正确数值。
            var p = PlayerController.Instance;

            if (p != null) p.BroadcastAll();
            else
            {
                SetHpDisplay("-", 0f);
            }


            RefreshTalentSummary();
            RefreshWeapons();
        }

        // ════════════════════════════════════════════════════
        //  回调
        // ════════════════════════════════════════════════════

        private void OnHealthChanged(float current, float max)
        {
            string label = $"{Mathf.CeilToInt(Mathf.Max(0f, current))} / {Mathf.CeilToInt(Mathf.Max(0f, max))}";
            float ratio = max > 0.01f ? Mathf.Clamp01(current / max) : 0f;
            SetHpDisplay(label, ratio);
        }

        private void SetHpDisplay(string label, float ratio)
        {
            if (hpText != null) hpText.text = label;
            if (hpTextInvert != null) hpTextInvert.text = label;

            ratio = Mathf.Clamp01(ratio);
            bool hasFill = ratio > 0.001f;

            if (hpFillMask != null)
            {
                if (hpFillMask.gameObject.activeSelf != hasFill)
                {
                    hpFillMask.gameObject.SetActive(hasFill);
                }

                if (hasFill)
                {
                    hpFillMask.anchorMax = new Vector2(ratio, 1f);
                    hpFillMask.offsetMin = Vector2.zero;
                    hpFillMask.offsetMax = Vector2.zero;
                }
            }

            if (hpTextInvert != null && hasFill)
            {
                var trt = hpTextInvert.rectTransform;
                trt.anchorMax = new Vector2(1f / ratio, 1f);
                trt.offsetMin = Vector2.zero;
                trt.offsetMax = Vector2.zero;
            }
        }


        /// <summary>
        /// 护盾条：上限为 0 表示还没点霜甲，整条隐藏。
        /// 隐藏而不是显示一条空条 —— 一条永远是 0 的蓝条只会让人以为出了 bug。
        /// </summary>
        private void OnShieldChanged(float current, float max)
        {
            bool hasShield = max > 0.01f;

            if (shieldBarRoot != null) shieldBarRoot.SetActive(hasShield);

            if (shieldText != null)
            {
                shieldText.text = hasShield ? $"霜甲 {Mathf.CeilToInt(current)} / {Mathf.CeilToInt(max)}" : "";
            }

            if (shieldFill != null && hasShield)
            {
                shieldFill.fillAmount = Mathf.Clamp01(current / max);
            }
        }

        /// <summary>刷新右上角天赋摘要（升级选项后会变）</summary>
        private void RefreshTalentSummary()
        {
            if (talentText == null) return;

            var talents = TalentState.Current;

            talentText.text = talents != null ? talents.Summary : "";
        }

        /// <summary>刷新武器栏（拿到新武器 / 升级 / 装配件后）</summary>
        private void RefreshWeapons()
        {
            var weapons = WeaponController.Instance;

            if (weaponText != null)
            {
                weaponText.text = weapons != null ? "武器 " + weapons.Describe() : "";
            }

            RefreshWeaponPanel(weapons);
        }

        /// <summary>
        /// 左上角武器明细：每把武器一行 + 5 个配件槽 + 已装配件名。
        ///
        /// 【为什么要画槽位圆点】
        ///  只写「2/5」玩家看不出来"还有 3 个空位"这件事有多重要；
        ///  画成 ●●○○○ 才一眼知道「这把还差 3 个」。
        /// </summary>
        private void RefreshWeaponPanel(WeaponController weapons)
        {
            if (weaponPanelText == null) return;

            if (weapons == null || weapons.Weapons.Count == 0)
            {
                weaponPanelText.text = "";
                return;
            }

            var sb = new System.Text.StringBuilder(256);

            for (int i = 0; i < weapons.Weapons.Count; i++)
            {
                var rt = weapons.Weapons[i];

                if (rt == null || rt.Source == null) continue;

                if (sb.Length > 0) sb.Append('\n');

                // 稀有度着色：传奇/史诗/稀有的配件名一眼可辨
                sb.Append($"<color=#ffd479>{rt.Source.displayName}</color> Lv.{rt.Level}   ");

                for (int s = 0; s < WeaponRuntime.MaxParts; s++)
                {
                    sb.Append(s < rt.PartCount ? "<color=#7fe0a0>●</color>" : "<color=#555555>○</color>");
                }

                sb.Append($" <size=20><color=#999999>{rt.PartCount}/{WeaponRuntime.MaxParts}</color></size>");

                if (rt.PartCount == 0)
                {
                    sb.Append("\n  <size=20><color=#777777>（配件槽全空 · 升级或商店可获得）</color></size>");
                    continue;
                }
                for (int p = 0; p < rt.Parts.Count; p++)
                {
                    var part = rt.Parts[p];

                    if (part == null) continue;

                    sb.Append("\n  <size=20>▸ <color=")
                      .Append(RarityHex(part.rarity))
                      .Append('>')
                      .Append(part.displayName)
                      .Append("</color> ")
                      .Append("<color=#aaaaaa>")
                      .Append(part.BuildEffectText())
                      .Append("</color></size>");
                }
            }

            weaponPanelText.text = sb.ToString();
        }

        private static string RarityHex(ShopRarity rarity)
        {
            switch (rarity)
            {
                case ShopRarity.Legendary: return "#ffb340";
                case ShopRarity.Epic: return "#c08aff";
                case ShopRarity.Rare: return "#8ad0ff";
                default: return "#cccccc";
            }
        }

        private void OnExperienceChanged(float intoLevel, int level, float xpToNext)
        {
            if (xpFill != null)
            {
                xpFill.fillAmount = xpToNext > 0.01f ? Mathf.Clamp01(intoLevel / xpToNext) : 0f;
            }

            if (levelText != null)
            {
                levelText.text = $"Lv.{level}   {Mathf.FloorToInt(intoLevel)} / {Mathf.CeilToInt(xpToNext)}";
            }
        }

        private void OnLevelUp(int newLevel, float intoLevel, float xpToNext)
        {
            // 升级时闪一下颜色，给个正反馈
            if (levelText != null)
            {
                levelText.color = new Color(1f, 0.95f, 0.4f);
                CancelInvoke(nameof(RestoreLevelColor));
                Invoke(nameof(RestoreLevelColor), 0.35f);
            }

            Debug.Log($"[升级] 等级 {newLevel}（下一级需要 {xpToNext:0.#} 经验）");

            RefreshTalentSummary();
        }

        private void RestoreLevelColor()
        {
            if (levelText != null) levelText.color = Color.white;
        }

        private void OnKillCountChanged(int kills, int alive)
        {
            lastKills = kills;

            if (killText != null) killText.text = $"击杀 {kills}   场上 {alive}";
        }

        private void OnElapsedTimeChanged(float seconds)
        {
            lastElapsed = seconds;

            if (timeText == null) return;

            int m = Mathf.FloorToInt(seconds / 60f);
            int s = Mathf.FloorToInt(seconds % 60f);

            timeText.text = $"{m:00}:{s:00}";
        }

        private void OnRunStatusChanged(string status)
        {
            if (statusText != null) statusText.text = status;
        }

        private void OnRunCleared()
        {
            int m = Mathf.FloorToInt(lastElapsed / 60f);
            int s = Mathf.FloorToInt(lastElapsed % 60f);

            ShowBanner(
                $"通关！\n\n用时 {m:00}:{s:00}    击杀 {lastKills}\n\n按 R 再来一局",
                new Color(1f, 0.92f, 0.55f));
        }

        private void OnPlayerDied()
        {
            ShowBanner("你倒下了\n\n按 R 重新开始", new Color(1f, 0.85f, 0.85f));
        }
    }
}
