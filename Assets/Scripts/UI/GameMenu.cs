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
        private LeaderboardPanel leaderboardPanel;
        private GameObject settingsPanel;
        private GameObject aboutPanel;

        private Text volumeLabel;
        private Text fpsToggleLabel;
        private Text fpsStatusText;
        private Text vfxToggleLabel;
        private Image muteIcon;
        private UiFlatKit.BorderedBox muteBox;

        private static float savedVolume = 1f;
        private static Sprite speakerOnSprite;
        private static Sprite speakerOffSprite;

        private static bool IsMuted => AudioListener.volume <= 0.001f;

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

            var safeRt = UiFlatKit.CreateOverlayCanvas(transform, "MenuCanvas", 300);

            // 循环视频 + BGM（在菜单面板下面）
            MenuBackdrop.Create(transform);

            titlePanel = BuildTitle(safeRt);
            titleGroup = titlePanel.AddComponent<CanvasGroup>();
            codexPanel = CodexPanel.Create(safeRt, CloseCodex);
            leaderboardPanel = LeaderboardPanel.Create(safeRt, CloseLeaderboard);
            settingsPanel = BuildSettings(safeRt);
            aboutPanel = BuildAbout(safeRt);

            settingsPanel.SetActive(false);
            aboutPanel.SetActive(false);

            // 常驻角落 FPS 指示器（挂在 MenuCanvas 顶层 safeRt，关闭设置与进入战斗后仍可见）
            fpsOverlayText = UiFlatKit.CreateText(safeRt, "FpsOverlay", "", 20, UiFlatKit.BonusGreen, TextAnchor.UpperLeft);
            fpsOverlayText.raycastTarget = false;
            UiFlatKit.SetTopRect(fpsOverlayText.rectTransform, 18f, -14f, 160f, 30f);
            fpsOverlayText.gameObject.SetActive(showFps);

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

            // ── 左上角：设置 + 静音图标 ──
            MakeMenuButton(panel.transform, "设置", 32,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(64f, -64f), new Vector2(184f, 64f),
                OpenSettings);
            BuildMuteButton(panel.transform, new Vector2(264f, -64f), 64f);

            // ── 左下角：关于 + 速通榜 ──
            MakeMenuButton(panel.transform, "关于", 32,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(64f, 64f), new Vector2(184f, 64f),
                OpenAbout);
            MakeMenuButton(panel.transform, "速通榜", 32,
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(264f, 64f), new Vector2(184f, 64f),
                OpenLeaderboard);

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

        private void BuildMuteButton(Transform parent, Vector2 offset, float size)
        {
            muteBox = UiFlatKit.CreateBorderedBox(
                parent, "Btn_Mute", new Color(0.055f, 0.08f, 0.125f, 0.72f),
                UiFlatKit.BorderSubtle, 1f, raycastTarget: true);

            var rt = muteBox.Root;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(size, size);
            rt.anchoredPosition = offset;

            var btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = muteBox.Fill;

            var colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.55f, 1.65f, 1.85f, 1f);
            colors.pressedColor = new Color(0.85f, 0.90f, 1f, 1f);
            colors.fadeDuration = 0.06f;
            btn.colors = colors;
            btn.onClick.AddListener(ToggleMute);

            var iconGo = new GameObject("Icon");
            iconGo.transform.SetParent(rt, false);
            muteIcon = iconGo.AddComponent<Image>();
            muteIcon.preserveAspect = true;
            muteIcon.raycastTarget = false;

            var irt = muteIcon.rectTransform;
            irt.anchorMin = new Vector2(0.5f, 0.5f);
            irt.anchorMax = new Vector2(0.5f, 0.5f);
            irt.pivot = new Vector2(0.5f, 0.5f);
            irt.sizeDelta = new Vector2(34f, 34f);
            irt.anchoredPosition = Vector2.zero;

            if (AudioListener.volume > 0.01f) savedVolume = AudioListener.volume;
            RefreshMuteIcon();
        }

        private void ToggleMute()
        {
            if (IsMuted)
            {
                AudioListener.volume = savedVolume > 0.01f ? savedVolume : 1f;
                Sfx.Play(Sfx.UiClick, 0.45f);
            }
            else
            {
                savedVolume = AudioListener.volume;
                AudioListener.volume = 0f;
            }

            RefreshMuteIcon();
            RefreshSettingsLabels();
        }

        private void RefreshMuteIcon()
        {
            if (muteIcon == null) return;

            bool muted = IsMuted;
            muteIcon.sprite = GetSpeakerSprite(muted);
            muteIcon.color = muted ? new Color(1f, 0.62f, 0.56f, 0.92f) : UiFlatKit.TextMain;
            muteBox.SetBorderColor(muted ? new Color(1f, 0.47f, 0.38f, 0.45f) : UiFlatKit.BorderSubtle);
        }

        private static Sprite GetSpeakerSprite(bool muted)
        {
            if (muted)
            {
                if (speakerOffSprite == null) speakerOffSprite = BuildSpeakerSprite(true);
                return speakerOffSprite;
            }

            if (speakerOnSprite == null) speakerOnSprite = BuildSpeakerSprite(false);
            return speakerOnSprite;
        }

        private static Sprite BuildSpeakerSprite(bool muted)
        {
            const int size = 64;
            const float half = size * 0.5f;
            const float coneLen = 18.768324f; // sqrt(14^2 + 12.5^2)
            float halfAngle = 44f * Mathf.Deg2Rad;
            float ca = Mathf.Cos(halfAngle);
            float sa = Mathf.Sin(halfAngle);

            var pixels = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                float dy = Mathf.Abs(y + 0.5f - half);
                int row = y * size;

                for (int x = 0; x < size; x++)
                {
                    float px = x + 0.5f;

                    // 扬声器矩形底座 [10, 21] x [-8.5, 8.5]
                    float bx = Mathf.Max(10f - px, px - 21f);
                    float by = dy - 8.5f;
                    float sdBox = Mathf.Sqrt(Mathf.Max(bx, 0f) * Mathf.Max(bx, 0f) + Mathf.Max(by, 0f) * Mathf.Max(by, 0f))
                                  + Mathf.Min(Mathf.Max(bx, by), 0f);

                    // 扬声器梯形喇叭口 [20, 34]，半高 8.5 -> 21.0
                    float dSlope = ((px - 20f) * -12.5f + (dy - 8.5f) * 14f) / coneLen;
                    float sdCone = Mathf.Max(dSlope, Mathf.Max(20f - px, px - 34f));
                    float sd = Mathf.Min(sdBox, sdCone);

                    if (muted)
                    {
                        // 右侧 × 号，中心 (48, 32)，半臂长 7.5
                        float cx = Mathf.Abs(px - 48f);
                        float t = Mathf.Clamp((cx + dy) * 0.5f, 0f, 7.5f);
                        float sx = cx - t;
                        float sy = dy - t;
                        float sdCross = Mathf.Sqrt(sx * sx + sy * sy) - 2.3f;
                        sd = Mathf.Min(sd, sdCross);
                    }
                    else
                    {
                        // 右侧双层弧形声波，圆心 (32, 32)
                        float ax = px - 32f;
                        float sdArc1 = SdArc(ax, dy, 10.5f, ca, sa) - 2.2f;
                        float sdArc2 = SdArc(ax, dy, 19.5f, ca, sa) - 2.2f;
                        sd = Mathf.Min(sd, Mathf.Min(sdArc1, sdArc2));
                    }

                    float alpha = Mathf.Clamp01(0.55f - sd);
                    pixels[row + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = muted ? "UI_SpeakerOff" : "UI_SpeakerOn",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
            tex.SetPixels(pixels);
            tex.Apply(false, true);

            var sprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
            sprite.name = tex.name;
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

        private static float SdArc(float ax, float ay, float radius, float ca, float sa)
        {
            if (ay * ca > ax * sa)
            {
                float ex = ax - radius * ca;
                float ey = ay - radius * sa;
                return Mathf.Sqrt(ex * ex + ey * ey);
            }

            return Mathf.Abs(Mathf.Sqrt(ax * ax + ay * ay) - radius);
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
            RefreshMuteIcon();
            codexPanel.Hide();
            leaderboardPanel.Hide();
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
            leaderboardPanel.Hide();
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

        // ── 速通榜 ────────────────────────────────────────────

        private void OpenLeaderboard()
        {
            titlePanel.SetActive(false);
            leaderboardPanel.Show();
        }

        private void CloseLeaderboard()
        {
            leaderboardPanel.Hide();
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
            box.Root.sizeDelta = new Vector2(680f, 456f);
            box.Root.anchoredPosition = Vector2.zero;

            var title = UiFlatKit.CreateText(box.Root, "Title", "设置", 34, UiFlatKit.TextMain, TextAnchor.MiddleCenter);
            UiFlatKit.SetTopRect(title.rectTransform, 42f, -32f, 596f, 44f);

            // 行 1：音量
            volumeLabel = UiFlatKit.CreateText(box.Root, "VolLabel", "音量 · 100%", 22, UiFlatKit.TextBody);
            UiFlatKit.SetTopRect(volumeLabel.rectTransform, 42f, -106f, 300f, 44f);

            var volMinus = UiFlatKit.CreateFlatButton(box.Root, "−", 24, new Vector2(64f, 44f), () => ChangeVolume(-0.1f));
            UiFlatKit.SetTopRect((RectTransform)volMinus.transform, 496f, -106f, 64f, 44f);

            var volPlus = UiFlatKit.CreateFlatButton(box.Root, "+", 24, new Vector2(64f, 44f), () => ChangeVolume(0.1f));
            UiFlatKit.SetTopRect((RectTransform)volPlus.transform, 574f, -106f, 64f, 44f);

            var div1 = UiFlatKit.CreateDivider(box.Root, "Div1", UiFlatKit.Divider);
            UiFlatKit.SetTopRect(div1.rectTransform, 42f, -166f, 596f, 1f);

            // 行 2：帧率
            var fpsTitle = UiFlatKit.CreateText(box.Root, "FpsTitle", "显示帧率", 22, UiFlatKit.TextBody);
            UiFlatKit.SetTopRect(fpsTitle.rectTransform, 42f, -184f, 300f, 44f);

            var fpsBtn = UiFlatKit.CreateFlatButton(box.Root, "关", 22, new Vector2(104f, 44f), ToggleFps);
            UiFlatKit.SetTopRect((RectTransform)fpsBtn.transform, 534f, -184f, 104f, 44f);
            fpsToggleLabel = fpsBtn.GetComponentInChildren<Text>();

            var div2 = UiFlatKit.CreateDivider(box.Root, "Div2", UiFlatKit.Divider);
            UiFlatKit.SetTopRect(div2.rectTransform, 42f, -244f, 596f, 1f);

            // 行 3：特效等级（完整 / 精简 / 极简；默认无尽自动精简）
            var vfxTitle = UiFlatKit.CreateText(box.Root, "VfxTitle", "特效等级（无尽默认精简）", 22, UiFlatKit.TextBody);
            UiFlatKit.SetTopRect(vfxTitle.rectTransform, 42f, -262f, 420f, 44f);

            var vfxBtn = UiFlatKit.CreateFlatButton(box.Root, "完整", 22, new Vector2(124f, 44f), CycleVfxQuality);
            UiFlatKit.SetTopRect((RectTransform)vfxBtn.transform, 514f, -262f, 124f, 44f);
            vfxToggleLabel = vfxBtn.GetComponentInChildren<Text>();

            fpsStatusText = UiFlatKit.CreateText(box.Root, "FpsStatus", "", 18, UiFlatKit.BonusGreen, TextAnchor.MiddleCenter);
            UiFlatKit.SetTopRect(fpsStatusText.rectTransform, 42f, -322f, 596f, 28f);

            var backBtn = UiFlatKit.CreateFlatButton(box.Root, "返回", 22, new Vector2(132f, 46f), CloseSettings);
            UiFlatKit.SetTopRect((RectTransform)backBtn.transform, (680f - 132f) * 0.5f, -374f, 132f, 46f);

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
            float next = Mathf.Clamp01(Mathf.Round((AudioListener.volume + delta) * 10f) * 0.1f);
            AudioListener.volume = next;
            if (next > 0.01f) savedVolume = next;
            RefreshMuteIcon();
            RefreshSettingsLabels();
        }

        private void ToggleFps()
        {
            showFps = !showFps;
            RefreshSettingsLabels();
        }

        private void CycleVfxQuality()
        {
            FxKit.CycleQuality();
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

            if (vfxToggleLabel != null)
            {
                vfxToggleLabel.text = FxKit.EffectiveQualityLabel();
            }

            if (fpsStatusText != null && !showFps)
            {
                fpsStatusText.text = "";
            }

            if (fpsOverlayText != null)
            {
                fpsOverlayText.gameObject.SetActive(showFps);
                if (!showFps) fpsOverlayText.text = "";
            }
        }

        private Text fpsOverlayText;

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
            UiFlatKit.SetTopRect(title.rectTransform, 42f, -32f, 596f, 44f);

            var info = UiFlatKit.CreateText(
                box.Root, "Info",
                "妮可幸存者 · CampusSurvivors · MIT License\n<color=#8fd0ff>WASD / 触屏摇杆移动 · 背包(Tab/B) · 暂停(P/Esc) · 点击或 1~4 选卡</color>",
                20, UiFlatKit.TextBody, TextAnchor.MiddleCenter, true);
            info.lineSpacing = 1.45f;
            UiFlatKit.SetTopRect(info.rectTransform, 42f, -96f, 596f, 76f);

            var urlBox = UiFlatKit.CreateBorderedBox(
                box.Root, "UrlBox", UiFlatKit.ClearFill, new Color(0.56f, 0.82f, 1f, 0.28f), 1f);
            UiFlatKit.SetTopRect(urlBox.Root, 42f, -188f, 596f, 48f);

            var urlText = UiFlatKit.CreateText(urlBox.Root, "Url", RepoUrl, 19, UiFlatKit.AccentBlue, TextAnchor.MiddleCenter);
            UiFlatKit.Stretch(urlText.rectTransform);

            // 按钮行：Wiki 百科 / GitHub / 反馈 / 返回（Application.OpenURL 必须在 onClick 同步调用以兼容 WebGL）
            var wikiBtn = UiFlatKit.CreateFlatButton(
                box.Root, "Wiki 百科", 22, new Vector2(148f, 46f),
                () => Application.OpenURL(WikiUrl),
                UiFlatKit.AccentGold, new Color(1f, 0.80f, 0.35f, 0.14f));
            UiFlatKit.SetTopRect((RectTransform)wikiBtn.transform, 45f, -276f, 148f, 46f);

            var ghBtn = UiFlatKit.CreateFlatButton(
                box.Root, "GitHub", 22, new Vector2(138f, 46f),
                () => Application.OpenURL(RepoUrl),
                UiFlatKit.AccentBlue, new Color(0.56f, 0.82f, 1f, 0.12f));
            UiFlatKit.SetTopRect((RectTransform)ghBtn.transform, 213f, -276f, 138f, 46f);

            var issueBtn = UiFlatKit.CreateFlatButton(
                box.Root, "反馈", 22, new Vector2(122f, 46f),
                () => Application.OpenURL(IssuesUrl));
            UiFlatKit.SetTopRect((RectTransform)issueBtn.transform, 371f, -276f, 122f, 46f);

            var backBtn = UiFlatKit.CreateFlatButton(box.Root, "返回", 22, new Vector2(122f, 46f), CloseAbout);
            UiFlatKit.SetTopRect((RectTransform)backBtn.transform, 513f, -276f, 122f, 46f);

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

            if (showFps && (fpsStatusText != null || fpsOverlayText != null))
            {
                fpsTimer += Time.unscaledDeltaTime;

                if (fpsTimer > 0.25f)
                {
                    fpsTimer = 0f;
                    string label = $"FPS {1f / Mathf.Max(0.0001f, Time.unscaledDeltaTime):0}";
                    if (fpsOverlayText != null) fpsOverlayText.text = label;
                    if (settingsOpen && fpsStatusText != null) fpsStatusText.text = label;
                }
            }

            if (!menuOpen || startingGame) return;

            if (codexPanel != null && codexPanel.IsOpen)
            {
                if (UiModalStack.TryConsumeEscape(this)) CloseCodex();
            }
            else if (leaderboardPanel != null && leaderboardPanel.IsOpen)
            {
                if (UiModalStack.TryConsumeEscape(this)) CloseLeaderboard();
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
    }
}
