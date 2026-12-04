using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Campus
{
    /// <summary>
    /// 游戏外壳 UI：主菜单 + 图鉴 + 设置 + 背包（Tab）。
    ///
    /// 主菜单在开局时弹出（游戏暂停），四个选项：
    ///   1 开始游戏 → 关闭菜单、继续
    ///   2 图鉴     → 武器 / 配件 / 核心一览
    ///   3 设置     → 音量、显示帧率
    ///   4 退出     → 退出游戏（编辑器里停止播放）
    ///
    /// 键盘 1~4 和鼠标点击都能用：项目里原本没有 EventSystem，
    /// 这里顺手建一个，否则 Button 点了没反应（uGUI 最常见的坑）。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GameMenu : MonoBehaviour
    {
        public static GameMenu Instance { get; private set; }

        public static bool IsTitleOpen => Instance != null && Instance.menuOpen;
        public static bool IsLoadoutOpen => Instance != null && Instance.loadoutOpen;

        private GameObject titlePanel;
        private CanvasGroup titleGroup;

        private RectTransform titleRect;
        private Vector2 titleBasePos;
        private GameObject codexPanel;
        private GameObject settingsPanel;
        private GameObject loadoutPanel;

        private Text codexText;
        private Text loadoutText;
        private Text fpsText;

        private bool settingsOpen;
        private bool menuOpen;
        private bool startingGame;
        private bool loadoutOpen;

        private float fpsTimer;

        public static GameMenu Create(Transform parent)
        {
            if (Instance != null) return Instance;

            var go = new GameObject("[GameMenu]");
            go.transform.SetParent(parent, false);

            var menu = go.AddComponent<GameMenu>();
            menu.Build();

            Instance = menu;

            return menu;
        }

        private void Build()
        {
            EnsureEventSystem();

            var canvasGo = new GameObject("MenuCanvas");
            canvasGo.transform.SetParent(transform, false);

            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 300;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // 没有 GraphicRaycaster 的 Canvas 收不到点击 —— 之前"返回点不动"就是这个原因
            canvasGo.AddComponent<GraphicRaycaster>();

            // 手机：安全区只挂在子容器上，不动 Canvas 根 RectTransform
            var safeGo = new GameObject("SafeArea");
            safeGo.transform.SetParent(canvasGo.transform, false);
            var safeRt = safeGo.AddComponent<RectTransform>();
            Stretch(safeRt);
            safeGo.AddComponent<SafeAreaFitter>();

            // 循环视频 + BGM（在菜单面板下面）
            MenuBackdrop.Create(transform);

            titlePanel = BuildTitle(safeGo.transform);
            titleGroup = titlePanel.AddComponent<CanvasGroup>();
            codexPanel = BuildInfo(safeGo.transform, "图鉴", out codexText, CloseCodex);
            settingsPanel = BuildSettings(safeGo.transform);
            loadoutPanel = BuildInfo(safeGo.transform, "背包 · 已装备", out loadoutText, CloseLoadout);

            codexPanel.SetActive(false);
            settingsPanel.SetActive(false);
            loadoutPanel.SetActive(false);

            OpenTitle();
        }

        private void OnDisable()
        {
            UiModalStack.Pop(this);
        }

        private void OnDestroy()
        {
            UiModalStack.Pop(this);
            if (Instance == this) Instance = null;
        }

        private static void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;

            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }

        // ── 主菜单 ────────────────────────────────────────────

        private GameObject BuildTitle(Transform parent)
        {
            var panel = new GameObject("Title");
            panel.transform.SetParent(parent, false);

            // 不再铺全屏黑底：让循环视频露出来，只加一层很淡的压暗
            var tint = panel.AddComponent<Image>();
            tint.sprite = SpriteFactory.Square;
            tint.color = new Color(0f, 0f, 0f, 0f);
            tint.raycastTarget = false;

            Stretch(tint.rectTransform);

            // ── 左上角：设置 ──
            var settingsBtn = MakeRoundButton(panel.transform, "设置",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(64f, -64f), new Vector2(184f, 64f));

            settingsBtn.onClick.AddListener(OpenSettings);

            // ── 右下角：开始 / 图鉴 / 退出 ──
            string[] labels = { "开始游戏", "图鉴", "退出游戏" };
            System.Action[] actions =
            {
                StartGameFromMenu,
                OpenCodex,
                QuitGame,
            };

            for (int i = 0; i < labels.Length; i++)
            {
                var btn = MakeRoundButton(panel.transform, labels[i],
                    new Vector2(1f, 0f), new Vector2(1f, 0f),
                    new Vector2(-72f, 76f + (labels.Length - 1 - i) * 96f),
                    new Vector2(300f, 76f));

                int index = i;
                btn.onClick.AddListener(() => actions[index]());
            }

            // ── 标题艺术字（右对齐右下角按钮，位置略高一点）──
            var titleSprite = Resources.Load<Sprite>("Art/UI/title_ustc");

            if (titleSprite == null)
            {
                Debug.LogWarning("[菜单] 标题图缺失：Resources/Art/UI/title_ustc（检查导入类型是否为 Sprite）");
            }

            if (titleSprite != null)
            {
                var titleGo = new GameObject("Title_USTC");
                titleGo.transform.SetParent(panel.transform, false);

                var title = titleGo.AddComponent<Image>();
                title.sprite = titleSprite;
                title.raycastTarget = false;
                title.preserveAspect = true;

                var tr = title.rectTransform;
                tr.anchorMin = new Vector2(1f, 1f);
                tr.anchorMax = new Vector2(1f, 1f);
                tr.pivot = new Vector2(1f, 1f);

                // 右上角；右边缘与右下角按钮列对齐，高度 = 原 54 × 1.3 ≈ 70
                float h = 294f;   // 196 × 1.5（再 +50%）
                float w = h * titleSprite.rect.width / Mathf.Max(1f, titleSprite.rect.height);

                tr.sizeDelta = new Vector2(w, h);
                tr.anchoredPosition = new Vector2(-150f, -160f);   // 往左下挪一点

                // 记录基准位置：撕裂缝的时候标题跟着一起平移
                titleRect = tr;
                titleBasePos = tr.anchoredPosition;
            }

            return panel;
        }

        /// <summary>圆润的半透明按钮（深色玻璃 + 细描边）。</summary>
        private static Button MakeRoundButton(Transform parent, string text,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 offset, Vector2 size)
        {
            var go = new GameObject("Btn_" + text);
            go.transform.SetParent(parent, false);

            var img = go.AddComponent<Image>();
            img.sprite = UiArt.Rounded(26, 96);
            img.type = Image.Type.Sliced;
            img.color = new Color(0.10f, 0.14f, 0.20f, 0.62f);

            var rt = img.rectTransform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(anchorMin == anchorMax ? anchorMin.x : 0.5f,
                anchorMin == anchorMax ? anchorMin.y : 0.5f);
            rt.anchoredPosition = offset;
            rt.sizeDelta = size;

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;

            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.15f, 1.18f, 1.25f, 1f);
            colors.pressedColor = new Color(0.8f, 0.85f, 0.95f, 1f);
            btn.colors = colors;

            var textGo = new GameObject("Text");
            textGo.transform.SetParent(go.transform, false);

            var label = textGo.AddComponent<Text>();
            label.text = text;
            label.fontSize = 34;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = new Color(0.95f, 0.97f, 1f);
            label.font = UiFonts.Default;
            label.raycastTarget = false;

            var tr = label.rectTransform;
            tr.anchorMin = Vector2.zero;
            tr.anchorMax = Vector2.one;
            tr.offsetMin = Vector2.zero;
            tr.offsetMax = Vector2.zero;

            btn.onClick.AddListener(() => Sfx.Play(Sfx.UiClick, 0.45f));

            return btn;
        }

        /// <summary>开始游戏：先播撕裂转场，再进地图。</summary>
        private void StartGameFromMenu()
        {
            if (startingGame) return;

            startingGame = true;

            if (titleGroup != null)
            {
                titleGroup.interactable = false;
                titleGroup.blocksRaycasts = false;
            }

            MenuBackdrop.PlayTear(() => CloseTitle());
        }

        private void OnTitleChoice(int index)
        {
            switch (index)
            {
                case 0: StartGameFromMenu(); break;
                case 1: OpenCodex(); break;
                case 2: OpenSettings(); break;
                case 3: QuitGame(); break;
            }
        }

        private void OpenTitle()
        {
            menuOpen = true;
            startingGame = false;
            settingsOpen = false;

            if (titleGroup != null)
            {
                titleGroup.interactable = true;
                titleGroup.blocksRaycasts = true;
            }

            titlePanel.SetActive(true);
            codexPanel.SetActive(false);
            settingsPanel.SetActive(false);
            loadoutPanel.SetActive(false);

            UiModalStack.Push(this);
        }

        private void CloseTitle()
        {
            menuOpen = false;
            startingGame = false;
            settingsOpen = false;

            // 菜单 BGM 交棒给地图 BGM，若未经过撕裂动画也立刻隐藏视频背景
            MenuBackdrop.StopMenuBgm();
            MenuBackdrop.HideImmediate();

            titlePanel.SetActive(false);
            codexPanel.SetActive(false);
            settingsPanel.SetActive(false);
            UiModalStack.Pop(this);
        }

        private static void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#elif UNITY_WEBGL
            MapManager.Instance?.ShowToast("网页版可直接关闭浏览器标签页", 2f);
#else
            Application.Quit();
#endif
        }

        // ── 图鉴 / 背包（同一个模板） ─────────────────────────

        private GameObject BuildInfo(Transform parent, string title, out Text body, System.Action onBack)
        {
            var panel = new GameObject(title + "Panel");
            panel.transform.SetParent(parent, false);

            var bg = panel.AddComponent<Image>();
            bg.sprite = SpriteFactory.Square;
            bg.color = new Color(0.04f, 0.06f, 0.11f, 0.94f);

            Stretch(bg.rectTransform);

            CreateLabel(panel.transform, title, 54, new Vector2(0f, 0.86f), new Vector2(1f, 0.96f),
                new Color(0.86f, 0.95f, 1f));

            // 滚动区：Viewport(裁剪) + Content(正文)
            var scrollGo = new GameObject("Scroll");
            scrollGo.transform.SetParent(panel.transform, false);

            var scroll = scrollGo.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;

            var scrollRt = scrollGo.GetComponent<RectTransform>();
            scrollRt.anchorMin = new Vector2(0.06f, 0.145f);
            scrollRt.anchorMax = new Vector2(0.94f, 0.85f);
            scrollRt.offsetMin = Vector2.zero;
            scrollRt.offsetMax = Vector2.zero;

            var viewportGo = new GameObject("Viewport");
            viewportGo.transform.SetParent(scrollGo.transform, false);

            // 新建的 GameObject 只有普通 Transform，这里必须先挂 RectTransform
            var viewport = viewportGo.AddComponent<RectTransform>();
            viewport.anchorMin = Vector2.zero;
            viewport.anchorMax = Vector2.one;
            viewport.offsetMin = Vector2.zero;
            viewport.offsetMax = Vector2.zero;

            viewportGo.AddComponent<RectMask2D>();

            var contentGo = new GameObject("Content");
            contentGo.transform.SetParent(viewportGo.transform, false);

            var contentRt = contentGo.AddComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.offsetMin = Vector2.zero;
            contentRt.offsetMax = Vector2.zero;

            scroll.viewport = viewport;
            scroll.content = contentRt;

            var bodyGo = new GameObject("Body");
            bodyGo.transform.SetParent(contentGo.transform, false);

            body = bodyGo.AddComponent<Text>();
            body.font = UiFonts.Default;
            body.fontSize = 26;
            body.lineSpacing = 1.25f;
            body.color = new Color(0.90f, 0.94f, 1f);
            body.alignment = TextAnchor.UpperLeft;
            body.horizontalOverflow = HorizontalWrapMode.Wrap;
            body.verticalOverflow = VerticalWrapMode.Overflow;

            var bodyRt = body.rectTransform;
            bodyRt.anchorMin = new Vector2(0f, 1f);
            bodyRt.anchorMax = new Vector2(1f, 1f);
            bodyRt.pivot = new Vector2(0.5f, 1f);
            bodyRt.offsetMin = Vector2.zero;
            bodyRt.offsetMax = Vector2.zero;

            CreateButton(panel.transform, "返回", new Vector2(0.40f, 0.04f), new Vector2(0.60f, 0.11f), onBack);

            return panel;
        }

        private void OpenCodex()
        {
            titlePanel.SetActive(false);
            codexPanel.SetActive(true);

            if (codexText != null)
            {
                codexText.text = BuildCodexText();
                FitContent(codexText);
            }
        }

        private void CloseCodex()
        {
            codexPanel.SetActive(false);
            titlePanel.SetActive(true);
        }

        private string BuildCodexText()
        {
            var sb = new StringBuilder(4096);

            var boot = GameBootstrap.Instance;
            bool tempWeapons = false;
            bool tempParts = false;

            var weapons = boot != null && boot.WeaponTypes != null && boot.WeaponTypes.Length > 0
                ? boot.WeaponTypes
                : null;

            if (weapons == null)
            {
                weapons = DefaultContent.CreateWeapons();
                tempWeapons = true;
            }

            sb.AppendLine("<color=#ffd479>■ 武器</color>");

            for (int i = 0; i < weapons.Length; i++)
            {
                var w = weapons[i];
                if (w == null) continue;
                sb.AppendLine($"  {w.weaponId}  {w.displayName}   " +
                    $"倍率 {w.damageMultiplier:0.##} · CD {w.cooldown:0.##}s · {w.type}");
            }

            var parts = boot != null && boot.WeaponParts != null && boot.WeaponParts.Length > 0
                ? boot.WeaponParts
                : null;

            if (parts == null)
            {
                parts = DefaultContent.CreateWeaponParts();
                tempParts = true;
            }

            sb.AppendLine();
            sb.AppendLine("<color=#8fd0ff>■ 配件</color>");

            for (int i = 0; i < parts.Length; i++)
            {
                var p = parts[i];
                if (p == null) continue;
                sb.AppendLine($"  {p.partId}  {p.displayName}   [{p.rarity}]   {p.basePrice:0} 金");
            }

            sb.AppendLine();
            sb.AppendLine("<color=#c08aff>■ 核心</color>");
            sb.AppendLine("  冰·信息 / 火·化学 / 电·物理 / 毒·生命，每个 16 个天赋节点");

            if (tempWeapons)
            {
                for (int i = 0; i < weapons.Length; i++) if (weapons[i] != null) Destroy(weapons[i]);
            }

            if (tempParts)
            {
                for (int i = 0; i < parts.Length; i++) if (parts[i] != null) Destroy(parts[i]);
            }

            return sb.ToString();
        }

        // ── 设置 ──────────────────────────────────────────────

        private GameObject BuildSettings(Transform parent)
        {
            var panel = new GameObject("SettingsPanel");
            panel.transform.SetParent(parent, false);

            var bg = panel.AddComponent<Image>();
            bg.sprite = SpriteFactory.Square;
            bg.color = new Color(0.04f, 0.06f, 0.11f, 0.94f);

            Stretch(bg.rectTransform);

            CreateLabel(panel.transform, "设置", 54, new Vector2(0f, 0.80f), new Vector2(1f, 0.90f),
                new Color(0.86f, 0.95f, 1f));

            CreateButton(panel.transform, "音量 - ", new Vector2(0.28f, 0.56f), new Vector2(0.45f, 0.64f),
                () => ChangeVolume(-0.1f));

            CreateButton(panel.transform, "音量 + ", new Vector2(0.55f, 0.56f), new Vector2(0.72f, 0.64f),
                () => ChangeVolume(0.1f));

            CreateButton(panel.transform, "显示 / 隐藏 帧率", new Vector2(0.36f, 0.44f), new Vector2(0.64f, 0.52f),
                ToggleFps);

            CreateButton(panel.transform, "返回", new Vector2(0.40f, 0.12f), new Vector2(0.60f, 0.20f),
                CloseSettings);

            fpsText = CreateLabel(panel.transform, "", 26, new Vector2(0f, 0.24f), new Vector2(1f, 0.32f),
                new Color(0.7f, 0.95f, 0.8f));

            return panel;
        }

        private void OpenSettings()
        {
            titlePanel.SetActive(false);
            settingsPanel.SetActive(true);
            settingsOpen = true;
        }

        private void CloseSettings()
        {
            settingsPanel.SetActive(false);
            titlePanel.SetActive(true);
            settingsOpen = false;
        }

        private static void ChangeVolume(float delta)
        {
            AudioListener.volume = Mathf.Clamp01(AudioListener.volume + delta);
        }

        private void ToggleFps()
        {
            showFps = !showFps;
        }

        private bool showFps;

        // ── 背包（Tab） ───────────────────────────────────────

        private void OpenLoadout()
        {
            loadoutOpen = true;
            loadoutPanel.SetActive(true);
            UiModalStack.Push(this);

            if (loadoutText != null)
            {
                loadoutText.text = BuildLoadoutText();
                FitContent(loadoutText);
            }
        }

        private void CloseLoadout()
        {
            loadoutOpen = false;
            loadoutPanel.SetActive(false);
            UiModalStack.Pop(this);
        }

        private string BuildLoadoutText()
        {
            var sb = new StringBuilder(2048);

            var ctl = WeaponController.Instance;

            sb.AppendLine("<color=#ffd479>■ 武器</color>");

            if (ctl != null && ctl.Weapons != null && ctl.Weapons.Count > 0)
            {
                for (int i = 0; i < ctl.Weapons.Count; i++)
                {
                    var w = ctl.Weapons[i];

                    if (w == null || w.Source == null) continue;

                    sb.AppendLine($"  {i + 1}. {w.Source.displayName}  Lv.{w.Level}   " +
                        $"配件 {w.PartCount}/{WeaponRuntime.MaxParts}");

                    for (int p = 0; p < w.PartCount; p++)
                    {
                        var part = w.Parts[p];

                        if (part != null) sb.AppendLine($"      · {part.displayName}");
                    }
                }
            }
            else
            {
                sb.AppendLine("  （还没装备武器）");
            }

            var player = PlayerController.Instance;

            sb.AppendLine();
            sb.AppendLine("<color=#c08aff>■ 核心</color>");

            if (player != null && player.Talents != null)
            {
                string summary = player.Talents.Summary;

                sb.AppendLine(string.IsNullOrEmpty(summary) ? "  （还没有核心）" : "  " + summary);
            }

            sb.AppendLine();

            return sb.ToString();
        }

        // ── 每帧 ──────────────────────────────────────────────

        private void Update()
        {
            // 标题跟随裂缝：撕开动画在 menuOpen 期间播放，必须在 return 之前更新
            if (titleRect != null)
            {
                float p2 = MenuBackdrop.TearProgress;

                titleRect.anchoredPosition = titleBasePos + new Vector2(-26f, 26f) * p2;
            }

            // 设置页在主菜单期间打开，音量/FPS 提示同样必须在 menuOpen 返回之前更新
            if (settingsOpen && fpsText != null)
            {
                fpsTimer += Time.unscaledDeltaTime;

                if (fpsTimer > 0.25f)
                {
                    fpsTimer = 0f;
                    fpsText.text = showFps
                        ? $"FPS {1f / Mathf.Max(0.0001f, Time.unscaledDeltaTime):0}   音量 {AudioListener.volume:0.0}"
                        : $"音量 {AudioListener.volume:0.0}";
                }
            }

            if (menuOpen)
            {
                if (!startingGame)
                {
                    if (codexPanel != null && codexPanel.activeSelf)
                    {
                        if (UiModalStack.TryConsumeEscape(this)) CloseCodex();
                    }
                    else if (settingsOpen)
                    {
                        if (UiModalStack.TryConsumeEscape(this)) CloseSettings();
                    }
                    else if (titlePanel.activeSelf)
                    {
                        if (Input.GetKeyDown(KeyCode.Alpha1)) OnTitleChoice(0);
                        else if (Input.GetKeyDown(KeyCode.Alpha2)) OnTitleChoice(1);
                        else if (Input.GetKeyDown(KeyCode.Alpha3)) OnTitleChoice(2);
                        else if (Input.GetKeyDown(KeyCode.Alpha4)) OnTitleChoice(3);
                    }
                }

                return;
            }

            if (loadoutOpen && UiModalStack.TryConsumeEscape(this))
            {
                CloseLoadout();
                return;
            }

            // 其它模态面板开着时不抢 Tab
            if (Input.GetKeyDown(KeyCode.Tab) && (loadoutOpen || (!UiModalStack.IsAnyOpen && !GamePause.IsPaused)))
            {
                if (loadoutOpen) CloseLoadout();
                else OpenLoadout();
            }
        }

        // ── 小工具 ────────────────────────────────────────────

        /// <summary>按文字实际高度设置滚动内容尺寸。</summary>
        private static void FitContent(Text body)
        {
            if (body == null) return;

            var content = body.transform.parent as RectTransform;

            if (content == null) return;

            float h = Mathf.Max(10f, body.preferredHeight);
            content.sizeDelta = new Vector2(0f, h);
            body.rectTransform.sizeDelta = new Vector2(0f, h);
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static Text CreateLabel(Transform parent, string text, int size,
            Vector2 anchorMin, Vector2 anchorMax, Color color)
        {
            var go = new GameObject("Label");
            go.transform.SetParent(parent, false);

            var t = go.AddComponent<Text>();
            t.text = text;
            t.font = UiFonts.Default;
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;

            var rt = t.rectTransform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            return t;
        }

        private static GameObject CreateButton(Transform parent, string label,
            Vector2 anchorMin, Vector2 anchorMax, System.Action onClick)
        {
            var go = new GameObject("Btn_" + label);
            go.transform.SetParent(parent, false);

            var bg = go.AddComponent<Image>();
            bg.sprite = SpriteFactory.Square;
            bg.color = new Color(0.12f, 0.20f, 0.32f, 0.92f);

            var rt = bg.rectTransform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = bg;
            btn.onClick.AddListener(() => onClick?.Invoke());

            var textGo = new GameObject("Text");
            textGo.transform.SetParent(go.transform, false);

            var t = textGo.AddComponent<Text>();
            t.text = label;
            t.font = UiFonts.Default;
            t.fontSize = 32;
            t.color = new Color(0.92f, 0.97f, 1f);
            t.alignment = TextAnchor.MiddleCenter;

            Stretch(t.rectTransform);

            return go;
        }
    }
}
