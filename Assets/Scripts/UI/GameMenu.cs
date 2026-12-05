using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Campus
{
    /// <summary>
    /// 游戏外壳 UI：主菜单 + 五分页图鉴 + 设置 + 关于/GitHub。
    ///
    /// 主菜单在开局时弹出（游戏暂停），四个快捷键（1~4）与按钮均可用：
    ///   1 开始游戏 → 播放撕裂转场、进入游戏
    ///   2 图鉴     → 武器 / 配件 / 核心 / 圣遗物 / 敌人与地图五分页图鉴
    ///   3 设置     → 音量、显示帧率
    ///   4 退出     → 退出游戏（WebGL 提示关闭标签页）
    ///   左下角     → GitHub / 关于弹窗
    ///
    /// 局内背包（Tab / B / I）已统一收束到 BackpackPanel。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GameMenu : MonoBehaviour
    {
        public const string RepoUrl = "https://github.com/gentorial/CampusSurvivors";
        public const string IssuesUrl = "https://github.com/gentorial/CampusSurvivors/issues";
        public const string WikiUrl = "https://gentorial.github.io/CampusSurvivors/wiki/";

        public static GameMenu Instance { get; private set; }

        public static bool IsTitleOpen => Instance != null && Instance.menuOpen;
        public static bool IsLoadoutOpen => BackpackPanel.Instance != null && BackpackPanel.Instance.IsOpen;

        private GameObject titlePanel;
        private CanvasGroup titleGroup;

        private RectTransform titleRect;
        private Vector2 titleBasePos;
        private CodexPanel codexPanel;
        private GameObject settingsPanel;
        private GameObject aboutPanel;

        private Text volumeLabel;
        private Text fpsToggleLabel;
        private Text fpsStatusText;

        private bool settingsOpen;
        private bool aboutOpen;
        private bool menuOpen;
        private bool startingGame;
        private bool showFps;

        private float fpsTimer;
#if UNITY_ANDROID && !UNITY_EDITOR
        private float lastBackPressTime = -10f;
#endif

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

            // 没有 GraphicRaycaster 的 Canvas 收不到点击
            canvasGo.AddComponent<GraphicRaycaster>();

            var safeRt = UiFlatKit.CreateRect(canvasGo.transform, "SafeArea");
            UiFlatKit.Stretch(safeRt);
            safeRt.gameObject.AddComponent<SafeAreaFitter>();

            // 循环视频 + BGM（在菜单面板下面）
            MenuBackdrop.Create(transform);

            titlePanel = BuildTitle(safeRt);
            titleGroup = titlePanel.AddComponent<CanvasGroup>();
            codexPanel = CodexPanel.Create(safeRt, CloseCodex);
            settingsPanel = BuildSettings(safeRt);
            aboutPanel = BuildAbout(safeRt);

            settingsPanel.SetActive(false);
            aboutPanel.SetActive(false);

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

            var tint = panel.AddComponent<Image>();
            tint.sprite = SpriteFactory.Square;
            tint.color = new Color(0f, 0f, 0f, 0f);
            tint.raycastTarget = false;
            UiFlatKit.Stretch(tint.rectTransform);

            // ── 左上角：设置 ──
            MakeMenuButton(panel.transform, "设置", 32,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(64f, -64f), new Vector2(184f, 64f),
                OpenSettings);

            // ── 左下角：关于 ──
            MakeMenuButton(panel.transform, "关于", 32,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(64f, 64f), new Vector2(184f, 64f),
                OpenAbout);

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
                int index = i;
                MakeMenuButton(panel.transform, labels[i], 34,
                    new Vector2(1f, 0f), new Vector2(1f, 0f),
                    new Vector2(-72f, 76f + (labels.Length - 1 - i) * 96f),
                    new Vector2(300f, 76f),
                    () => actions[index]());
            }

            // ── 标题艺术字 ──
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

                float h = 294f;
                float w = h * titleSprite.rect.width / Mathf.Max(1f, titleSprite.rect.height);

                tr.sizeDelta = new Vector2(w, h);
                tr.anchoredPosition = new Vector2(-150f, -160f);

                titleRect = tr;
                titleBasePos = tr.anchoredPosition;
            }

            return panel;
        }

        /// <summary>极简像素直角按钮（半透明深底 + 1px 直角细框）。</summary>
        private static Button MakeMenuButton(Transform parent, string text, int fontSize,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 offset, Vector2 size, System.Action onClick)
        {
            var btn = UiFlatKit.CreateFlatButton(
                parent, text, fontSize, size, onClick,
                UiFlatKit.BorderSubtle, new Color(0.055f, 0.08f, 0.125f, 0.72f));

            var rt = (RectTransform)btn.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(anchorMin == anchorMax ? anchorMin.x : 0.5f,
                anchorMin == anchorMax ? anchorMin.y : 0.5f);
            rt.anchoredPosition = offset;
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
            aboutOpen = false;

            if (titleGroup != null)
            {
                titleGroup.interactable = true;
                titleGroup.blocksRaycasts = true;
            }

            titlePanel.SetActive(true);
            codexPanel.Hide();
            settingsPanel.SetActive(false);
            aboutPanel.SetActive(false);

            UiModalStack.Push(this);
        }

        private void CloseTitle()
        {
            menuOpen = false;
            startingGame = false;
            settingsOpen = false;
            aboutOpen = false;

            MenuBackdrop.StopMenuBgm();
            MenuBackdrop.HideImmediate();

            titlePanel.SetActive(false);
            codexPanel.Hide();
            settingsPanel.SetActive(false);
            aboutPanel.SetActive(false);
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

        // ── 图鉴 ──────────────────────────────────────────────

        private void OpenCodex()
        {
            titlePanel.SetActive(false);
            codexPanel.Show();
        }

        private void CloseCodex()
        {
            codexPanel.Hide();
            titlePanel.SetActive(true);
        }

        // ── 设置（极简直角居中窗）─────────────────────────────

        private GameObject BuildSettings(Transform parent)
        {
            var panel = new GameObject("SettingsPanel");
            panel.transform.SetParent(parent, false);

            var bg = panel.AddComponent<Image>();
            bg.sprite = SpriteFactory.Square;
            bg.color = UiFlatKit.ScrimBg;
            UiFlatKit.Stretch(bg.rectTransform);

            var box = UiFlatKit.CreateBorderedBox(
                panel.transform, "Dialog", UiFlatKit.DialogBg, UiFlatKit.BorderSubtle, 1f);
            box.Root.anchorMin = new Vector2(0.5f, 0.5f);
            box.Root.anchorMax = new Vector2(0.5f, 0.5f);
            box.Root.pivot = new Vector2(0.5f, 0.5f);
            box.Root.sizeDelta = new Vector2(680f, 380f);
            box.Root.anchoredPosition = Vector2.zero;

            var title = UiFlatKit.CreateText(box.Root, "Title", "设置", 34, UiFlatKit.TextMain, TextAnchor.MiddleCenter);
            SetTop(title.rectTransform, 42f, -32f, 596f, 44f);

            // 行 1：音量
            volumeLabel = UiFlatKit.CreateText(box.Root, "VolLabel", "音量 · 100%", 22, UiFlatKit.TextBody);
            SetTop(volumeLabel.rectTransform, 42f, -106f, 300f, 44f);

            var volMinus = UiFlatKit.CreateFlatButton(box.Root, "−", 24, new Vector2(64f, 44f), () => ChangeVolume(-0.1f));
            SetTop((RectTransform)volMinus.transform, 496f, -106f, 64f, 44f);

            var volPlus = UiFlatKit.CreateFlatButton(box.Root, "+", 24, new Vector2(64f, 44f), () => ChangeVolume(0.1f));
            SetTop((RectTransform)volPlus.transform, 574f, -106f, 64f, 44f);

            var div1 = UiFlatKit.CreateDivider(box.Root, "Div1", UiFlatKit.Divider);
            SetTop(div1.rectTransform, 42f, -166f, 596f, 1f);

            // 行 2：帧率
            var fpsTitle = UiFlatKit.CreateText(box.Root, "FpsTitle", "显示帧率", 22, UiFlatKit.TextBody);
            SetTop(fpsTitle.rectTransform, 42f, -184f, 300f, 44f);

            var fpsBtn = UiFlatKit.CreateFlatButton(box.Root, "关", 22, new Vector2(104f, 44f), ToggleFps);
            SetTop((RectTransform)fpsBtn.transform, 534f, -184f, 104f, 44f);
            fpsToggleLabel = fpsBtn.GetComponentInChildren<Text>();

            fpsStatusText = UiFlatKit.CreateText(box.Root, "FpsStatus", "", 18, UiFlatKit.BonusGreen, TextAnchor.MiddleCenter);
            SetTop(fpsStatusText.rectTransform, 42f, -244f, 596f, 28f);

            var backBtn = UiFlatKit.CreateFlatButton(box.Root, "返回", 22, new Vector2(132f, 46f), CloseSettings);
            SetTop((RectTransform)backBtn.transform, (680f - 132f) * 0.5f, -298f, 132f, 46f);

            return panel;
        }

        private void OpenSettings()
        {
            titlePanel.SetActive(false);
            settingsPanel.SetActive(true);
            settingsOpen = true;
            RefreshSettingsLabels();
        }

        private void CloseSettings()
        {
            settingsPanel.SetActive(false);
            titlePanel.SetActive(true);
            settingsOpen = false;
        }

        private void ChangeVolume(float delta)
        {
            AudioListener.volume = Mathf.Clamp01(AudioListener.volume + delta);
            RefreshSettingsLabels();
        }

        private void ToggleFps()
        {
            showFps = !showFps;
            RefreshSettingsLabels();
        }

        private void RefreshSettingsLabels()
        {
            if (volumeLabel != null)
            {
                volumeLabel.text = $"音量 · {Mathf.RoundToInt(AudioListener.volume * 100f)}%";
            }

            if (fpsToggleLabel != null)
            {
                fpsToggleLabel.text = showFps ? "开" : "关";
            }

            if (fpsStatusText != null && !showFps)
            {
                fpsStatusText.text = "";
            }
        }

        // ── 关于 / GitHub（极简直角居中窗）────────────────────

        private GameObject BuildAbout(Transform parent)
        {
            var panel = new GameObject("AboutPanel");
            panel.transform.SetParent(parent, false);

            var bg = panel.AddComponent<Image>();
            bg.sprite = SpriteFactory.Square;
            bg.color = UiFlatKit.ScrimBg;
            UiFlatKit.Stretch(bg.rectTransform);

            var box = UiFlatKit.CreateBorderedBox(
                panel.transform, "Dialog", UiFlatKit.DialogBg, UiFlatKit.BorderSubtle, 1f);
            box.Root.anchorMin = new Vector2(0.5f, 0.5f);
            box.Root.anchorMax = new Vector2(0.5f, 0.5f);
            box.Root.pivot = new Vector2(0.5f, 0.5f);
            box.Root.sizeDelta = new Vector2(680f, 360f);
            box.Root.anchoredPosition = Vector2.zero;

            var title = UiFlatKit.CreateText(box.Root, "Title", "关于", 34, UiFlatKit.TextMain, TextAnchor.MiddleCenter);
            SetTop(title.rectTransform, 42f, -32f, 596f, 44f);

            var info = UiFlatKit.CreateText(
                box.Root, "Info",
                "妮可幸存者 · CampusSurvivors · MIT License\n<color=#8fd0ff>WASD / 触屏摇杆移动 · 背包(Tab/B) · 暂停(P/Esc) · 点击或 1~4 选卡</color>",
                20, UiFlatKit.TextBody, TextAnchor.MiddleCenter, true);
            info.lineSpacing = 1.45f;
            SetTop(info.rectTransform, 42f, -96f, 596f, 76f);

            var urlBox = UiFlatKit.CreateBorderedBox(
                box.Root, "UrlBox", UiFlatKit.ClearFill, new Color(0.56f, 0.82f, 1f, 0.28f), 1f);
            SetTop(urlBox.Root, 42f, -188f, 596f, 48f);

            var urlText = UiFlatKit.CreateText(urlBox.Root, "Url", RepoUrl, 19, UiFlatKit.AccentBlue, TextAnchor.MiddleCenter);
            UiFlatKit.Stretch(urlText.rectTransform);

            // 按钮行：Wiki 百科 / GitHub / 反馈 / 返回（Application.OpenURL 必须在 onClick 同步调用以兼容 WebGL）
            var wikiBtn = UiFlatKit.CreateFlatButton(
                box.Root, "Wiki 百科", 22, new Vector2(148f, 46f),
                () => Application.OpenURL(WikiUrl),
                UiFlatKit.AccentGold, new Color(1f, 0.80f, 0.35f, 0.14f));
            SetTop((RectTransform)wikiBtn.transform, 45f, -276f, 148f, 46f);

            var ghBtn = UiFlatKit.CreateFlatButton(
                box.Root, "GitHub", 22, new Vector2(138f, 46f),
                () => Application.OpenURL(RepoUrl),
                UiFlatKit.AccentBlue, new Color(0.56f, 0.82f, 1f, 0.12f));
            SetTop((RectTransform)ghBtn.transform, 213f, -276f, 138f, 46f);

            var issueBtn = UiFlatKit.CreateFlatButton(
                box.Root, "反馈", 22, new Vector2(122f, 46f),
                () => Application.OpenURL(IssuesUrl));
            SetTop((RectTransform)issueBtn.transform, 371f, -276f, 122f, 46f);

            var backBtn = UiFlatKit.CreateFlatButton(box.Root, "返回", 22, new Vector2(122f, 46f), CloseAbout);
            SetTop((RectTransform)backBtn.transform, 513f, -276f, 122f, 46f);

            return panel;
        }

        private void OpenAbout()
        {
            titlePanel.SetActive(false);
            aboutPanel.SetActive(true);
            aboutOpen = true;
        }

        private void CloseAbout()
        {
            aboutPanel.SetActive(false);
            titlePanel.SetActive(true);
            aboutOpen = false;
        }

        // ── 每帧 ──────────────────────────────────────────────

        private void Update()
        {
            if (titleRect != null)
            {
                float p2 = MenuBackdrop.TearProgress;
                titleRect.anchoredPosition = titleBasePos + new Vector2(-26f, 26f) * p2;
            }

            if (settingsOpen && showFps && fpsStatusText != null)
            {
                fpsTimer += Time.unscaledDeltaTime;

                if (fpsTimer > 0.25f)
                {
                    fpsTimer = 0f;
                    fpsStatusText.text = $"FPS {1f / Mathf.Max(0.0001f, Time.unscaledDeltaTime):0}";
                }
            }

            if (!menuOpen || startingGame) return;

            if (codexPanel != null && codexPanel.IsOpen)
            {
                if (UiModalStack.TryConsumeEscape(this)) CloseCodex();
            }
            else if (settingsOpen)
            {
                if (UiModalStack.TryConsumeEscape(this)) CloseSettings();
            }
            else if (aboutOpen)
            {
                if (UiModalStack.TryConsumeEscape(this)) CloseAbout();
            }
            else if (titlePanel.activeSelf)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1)) OnTitleChoice(0);
                else if (Input.GetKeyDown(KeyCode.Alpha2)) OnTitleChoice(1);
                else if (Input.GetKeyDown(KeyCode.Alpha3)) OnTitleChoice(2);
                else if (Input.GetKeyDown(KeyCode.Alpha4)) OnTitleChoice(3);
#if UNITY_ANDROID && !UNITY_EDITOR
                else if (UiModalStack.TryConsumeEscape(this))
                {
                    if (Time.unscaledTime - lastBackPressTime <= 2f)
                    {
                        QuitGame();
                    }
                    else
                    {
                        lastBackPressTime = Time.unscaledTime;
                        MapManager.Instance?.ShowToast("再按一次返回键退出游戏", 2f);
                    }
                }
#endif
            }
        }

        private static void SetTop(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }
    }
}
