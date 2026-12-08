using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Random = UnityEngine.Random;

namespace Campus
{
    /// <summary>
    /// 结束界面（死亡 / 通关 / 无尽阵亡）：
    ///  · 普通死亡：点击任意位置或按 R 返回主菜单
    ///  · 击败 KTX 通关：提供「继续无尽模式」与「返回主菜单」双按钮
    ///  · 无尽阵亡：展示无尽波次、总时长、无尽存活时长、总击杀与无尽 BOSS 击杀数
    /// </summary>
    public sealed class EndOverlay : MonoBehaviour
    {
        private const float InputGuardSeconds = 0.45f;

        private static EndOverlay instance;

        public static bool IsShowing => instance != null && instance.showing;

        private GameObject root;
        private Text line1;
        private Text line2;
        private Text statsLine;
        private Text line3;
        private Image mask;
        private Button maskButton;
        private GameObject buttonRow;
        private Button continueEndlessBtn;
        private Button returnMenuBtn;
        private GameObject uploadRow;
        private Button uploadBtn;
        private Text uploadBtnLabel;
        private Text uploadStatusText;
        private GameObject nameDialog;
        private Text nameDialogTimeText;
        private InputField nameInput;
        private Text nameDialogHint;
        private Action pendingContinueEndless;
        private Coroutine submitRoutine;
        private long clearMs;
        private bool uploaded;
        private bool submitting;
        private bool webPromptOpen;
        private bool showing;
        private bool isClear;
        private float shownAtUnscaledTime;

        public static void Hide()
        {
            if (instance == null) return;

            instance.CancelUploadInteraction();
            instance.pendingContinueEndless = null;

            if (instance.showing)
            {
                instance.showing = false;
                UiModalStack.Pop(instance);
            }

            if (instance.root != null) instance.root.SetActive(false);
        }

        private void OnDisable()
        {
            CancelUploadInteraction();
            pendingContinueEndless = null;

            if (showing)
            {
                showing = false;
                UiModalStack.Pop(this);
            }
        }

        private void OnDestroy()
        {
            CancelUploadInteraction();
            pendingContinueEndless = null;

            if (showing)
            {
                showing = false;
                UiModalStack.Pop(this);
            }

            if (instance == this) instance = null;
        }

        public static void ShowDeath(string killer, float survivedSeconds, int kills)
        {
            Ensure();

            string clock = FormatClock(survivedSeconds);
            string stats = $"存活时长 {clock}（{Mathf.Max(0f, survivedSeconds):0} 秒）　总击杀 {Mathf.Max(0, kills)}";

            instance.Present(
                "你已死亡",
                $"致命一击：{killer}",
                stats,
                "",
                new Color(0.95f, 0.35f, 0.35f),
                clear: false,
                onContinueEndless: null);
        }

        public static void ShowEndlessDeath(
            string killer, int wave, float totalSeconds, float endlessSeconds, int kills, int bossKills)
        {
            Ensure();

            string totalClock = FormatClock(totalSeconds);
            string endlessClock = FormatClock(endlessSeconds);
            string stats =
                $"无尽第 {Mathf.Max(1, wave)} 波　总时长 {totalClock}　总击杀 {kills}\n" +
                $"无尽存活 {endlessClock}　BOSS 击杀 {Mathf.Max(0, bossKills)}";

            instance.Present(
                "无尽模式结束",
                $"致命一击：{killer}",
                stats,
                "",
                new Color(1f, 0.72f, 0.36f),
                clear: false,
                onContinueEndless: null);
        }

        public static void ShowClear(float seconds, int kills)
        {
            ShowClear(seconds, kills, null);
        }

        public static void ShowClear(float seconds, int kills, Action onContinueEndless)
        {
            Ensure();

            long ms = Math.Max(1L, (long)Math.Round(Mathf.Max(0f, seconds) * 1000d));
            instance.clearMs = ms;
            string clock = LeaderboardClient.FormatTime(ms);

            instance.Present(
                "你已通关",
                $"总用时 {clock}　总击杀 {kills}",
                null,
                "",
                new Color(0.55f, 0.9f, 1f),
                clear: true,
                onContinueEndless: onContinueEndless);
        }

        private static string FormatClock(float seconds)
        {
            float clamped = Mathf.Max(0f, seconds);
            int m = Mathf.FloorToInt(clamped / 60f);
            int s = Mathf.FloorToInt(clamped % 60f);
            return $"{m:00}:{s:00}";
        }

        private static void Ensure()
        {
            if (instance != null) return;

            var go = new GameObject("[EndOverlay]");
            RunLifecycle.AttachRunScoped(go);

            instance = go.AddComponent<EndOverlay>();
            instance.Build();
        }

        private void Build()
        {
            var canvasRt = UiFlatKit.CreateOverlayCanvas(transform, "Canvas", 5000, out var canvas, withSafeArea: false);
            root = canvas.gameObject;

            mask = UiFlatKit.CreateFullImage(canvasRt, "Mask", SpriteFactory.Square, new Color(0.02f, 0.03f, 0.05f, 0.82f), raycastTarget: true);
            maskButton = mask.gameObject.AddComponent<Button>();
            maskButton.targetGraphic = mask;
            maskButton.transition = Selectable.Transition.None;
            maskButton.onClick.AddListener(OnClick);

            var safeRt = UiFlatKit.CreateRect(canvasRt, "SafeArea");
            UiFlatKit.Stretch(safeRt);
            safeRt.gameObject.AddComponent<SafeAreaFitter>();

            line1 = UiFlatKit.CreateAnchoredText(
                safeRt, "Line1", "", 84, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.04f, 0.62f), new Vector2(0.96f, 0.74f), Vector2.zero, Vector2.zero);
            line1.resizeTextForBestFit = true;
            line1.resizeTextMinSize = 40;
            line1.resizeTextMaxSize = 84;

            line2 = UiFlatKit.CreateAnchoredText(
                safeRt, "Line2", "", 44, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.05f, 0.51f), new Vector2(0.95f, 0.60f), Vector2.zero, Vector2.zero, wrap: true);
            line2.resizeTextForBestFit = true;
            line2.resizeTextMinSize = 22;
            line2.resizeTextMaxSize = 44;

            statsLine = UiFlatKit.CreateAnchoredText(
                safeRt, "StatsLine", "", 34, new Color(0.92f, 0.96f, 1f, 0.94f), TextAnchor.MiddleCenter,
                new Vector2(0.06f, 0.36f), new Vector2(0.94f, 0.49f), Vector2.zero, Vector2.zero, wrap: true);
            statsLine.resizeTextForBestFit = true;
            statsLine.resizeTextMinSize = 18;
            statsLine.resizeTextMaxSize = 34;
            statsLine.lineSpacing = 1.25f;
            statsLine.gameObject.SetActive(false);

            var rowRt = UiFlatKit.CreateRect(safeRt, "ClearButtons");
            rowRt.anchorMin = new Vector2(0.5f, 0.39f);
            rowRt.anchorMax = new Vector2(0.5f, 0.39f);
            rowRt.pivot = new Vector2(0.5f, 0.5f);
            rowRt.sizeDelta = new Vector2(720f, 80f);
            rowRt.anchoredPosition = Vector2.zero;
            UiFitBox.Attach(rowRt, 720f, 80f, 24f, 0f);
            buttonRow = rowRt.gameObject;

            continueEndlessBtn = UiFlatKit.CreateFlatButton(
                rowRt, "继续无尽模式", 32, new Vector2(336f, 74f), OnContinueEndlessClicked,
                UiFlatKit.AccentGold, new Color(0.18f, 0.13f, 0.05f, 0.92f));
            var contRt = (RectTransform)continueEndlessBtn.transform;
            contRt.anchorMin = new Vector2(0.5f, 0.5f);
            contRt.anchorMax = new Vector2(0.5f, 0.5f);
            contRt.pivot = new Vector2(0.5f, 0.5f);
            contRt.anchoredPosition = new Vector2(-180f, 0f);

            returnMenuBtn = UiFlatKit.CreateFlatButton(
                rowRt, "返回主菜单", 32, new Vector2(304f, 74f), OnReturnMenuClicked,
                UiFlatKit.BorderSubtle, new Color(0.06f, 0.09f, 0.14f, 0.90f));
            var retRt = (RectTransform)returnMenuBtn.transform;
            retRt.anchorMin = new Vector2(0.5f, 0.5f);
            retRt.anchorMax = new Vector2(0.5f, 0.5f);
            retRt.pivot = new Vector2(0.5f, 0.5f);
            retRt.anchoredPosition = new Vector2(180f, 0f);

            buttonRow.SetActive(false);

            var uploadRt = UiFlatKit.CreateRect(safeRt, "UploadRow");
            uploadRt.anchorMin = new Vector2(0.5f, 0.25f);
            uploadRt.anchorMax = new Vector2(0.5f, 0.25f);
            uploadRt.pivot = new Vector2(0.5f, 0.5f);
            uploadRt.sizeDelta = new Vector2(720f, 102f);
            uploadRt.anchoredPosition = Vector2.zero;
            UiFitBox.Attach(uploadRt, 720f, 102f, 24f, 0f);
            uploadRow = uploadRt.gameObject;

            uploadBtn = UiFlatKit.CreateFlatButton(
                uploadRt, "上传速通成绩", 26, new Vector2(280f, 56f), OnUploadClicked,
                UiFlatKit.AccentBlue, new Color(0.56f, 0.82f, 1f, 0.14f));
            var upBtnRt = (RectTransform)uploadBtn.transform;
            upBtnRt.anchorMin = new Vector2(0.5f, 1f);
            upBtnRt.anchorMax = new Vector2(0.5f, 1f);
            upBtnRt.pivot = new Vector2(0.5f, 1f);
            upBtnRt.anchoredPosition = Vector2.zero;
            uploadBtnLabel = uploadBtn.GetComponentInChildren<Text>();

            uploadStatusText = UiFlatKit.CreateText(
                uploadRt, "UploadStatus", "", 22, UiFlatKit.TextSub, TextAnchor.MiddleCenter);
            uploadStatusText.supportRichText = false;
            UiFlatKit.SetTopRect(uploadStatusText.rectTransform, 0f, -66f, 720f, 32f);

            uploadRow.SetActive(false);

            line3 = UiFlatKit.CreateAnchoredText(
                safeRt, "Line3", "", 30, new Color(0.85f, 0.92f, 1f, 0.72f), TextAnchor.MiddleCenter,
                new Vector2(0.05f, 0.24f), new Vector2(0.95f, 0.32f), Vector2.zero, Vector2.zero, wrap: true);
            line3.resizeTextForBestFit = true;
            line3.resizeTextMinSize = 16;
            line3.resizeTextMaxSize = 30;

            BuildNameDialog(safeRt);

            root.SetActive(false);
        }

        private void BuildNameDialog(Transform parent)
        {
            nameDialog = new GameObject("NameDialog");
            nameDialog.transform.SetParent(parent, false);

            var scrim = nameDialog.AddComponent<Image>();
            scrim.sprite = SpriteFactory.Square;
            scrim.color = new Color(0.02f, 0.03f, 0.06f, 0.78f);
            scrim.raycastTarget = true;
            UiFlatKit.Stretch(scrim.rectTransform);

            var scrimBtn = nameDialog.AddComponent<Button>();
            scrimBtn.targetGraphic = scrim;
            scrimBtn.transition = Selectable.Transition.None;
            scrimBtn.onClick.AddListener(CloseNameDialog);

            var box = UiFlatKit.CreateBorderedBox(
                nameDialog.transform, "Box", UiFlatKit.DialogBg, UiFlatKit.BorderSubtle, 1f, raycastTarget: true);
            box.Root.anchorMin = new Vector2(0.5f, 0.5f);
            box.Root.anchorMax = new Vector2(0.5f, 0.5f);
            box.Root.pivot = new Vector2(0.5f, 0.5f);
            box.Root.sizeDelta = new Vector2(560f, 290f);
            box.Root.anchoredPosition = Vector2.zero;
            UiFitBox.Attach(box.Root, 560f, 290f, 24f, 24f);

            var title = UiFlatKit.CreateText(
                box.Root, "Title", "上传 Any% 速通成绩", 28, UiFlatKit.TextMain, TextAnchor.MiddleCenter);
            UiFlatKit.SetTopRect(title.rectTransform, 32f, -26f, 496f, 38f);

            nameDialogTimeText = UiFlatKit.CreateText(
                box.Root, "Time", "", 22, UiFlatKit.AccentBlue, TextAnchor.MiddleCenter);
            UiFlatKit.SetTopRect(nameDialogTimeText.rectTransform, 32f, -68f, 496f, 28f);

            var fieldBox = UiFlatKit.CreateBorderedBox(
                box.Root, "InputBox", new Color(1f, 1f, 1f, 0.06f), new Color(0.56f, 0.82f, 1f, 0.48f), 1f, raycastTarget: true);
            UiFlatKit.SetTopRect(fieldBox.Root, 42f, -112f, 476f, 54f);

            var textArea = UiFlatKit.CreateRect(fieldBox.Root, "TextArea");
            UiFlatKit.SetAnchoredRect(textArea, Vector2.zero, Vector2.one, new Vector2(14f, 4f), new Vector2(-14f, -4f));
            textArea.gameObject.AddComponent<RectMask2D>();

            var placeholder = UiFlatKit.CreateText(
                textArea, "Placeholder", "输入用户名", 24, UiFlatKit.TextDim, TextAnchor.MiddleLeft);
            UiFlatKit.Stretch(placeholder.rectTransform);

            var inputText = UiFlatKit.CreateText(
                textArea, "Text", "", 24, UiFlatKit.TextMain, TextAnchor.MiddleLeft);
            inputText.supportRichText = false;
            UiFlatKit.Stretch(inputText.rectTransform);

            nameInput = fieldBox.Root.gameObject.AddComponent<InputField>();
            nameInput.targetGraphic = fieldBox.Fill;
            nameInput.textComponent = inputText;
            nameInput.placeholder = placeholder;
            nameInput.lineType = InputField.LineType.SingleLine;
            nameInput.customCaretColor = true;
            nameInput.caretColor = UiFlatKit.AccentBlue;
            nameInput.selectionColor = new Color(0.56f, 0.816f, 1f, 0.28f);
            nameInput.onSubmit.AddListener(_ => ConfirmNameDialog());

            nameDialogHint = UiFlatKit.CreateText(
                box.Root, "Hint", "", 18, UiFlatKit.BossRed, TextAnchor.MiddleCenter);
            UiFlatKit.SetTopRect(nameDialogHint.rectTransform, 42f, -172f, 476f, 24f);

            var okBtn = UiFlatKit.CreateFlatButton(
                box.Root, "提交", 22, new Vector2(144f, 46f), ConfirmNameDialog,
                UiFlatKit.AccentBlue, new Color(0.56f, 0.82f, 1f, 0.16f));
            UiFlatKit.SetTopRect((RectTransform)okBtn.transform, 280f - 156f, -214f, 144f, 46f);

            var cancelBtn = UiFlatKit.CreateFlatButton(
                box.Root, "取消", 22, new Vector2(144f, 46f), CloseNameDialog);
            UiFlatKit.SetTopRect((RectTransform)cancelBtn.transform, 280f + 12f, -214f, 144f, 46f);

            nameDialog.SetActive(false);
        }

        private void Present(string a, string b, string stats, string c, Color accent, bool clear, Action onContinueEndless)
        {
            CancelUploadInteraction();
            uploaded = false;

            showing = true;
            isClear = clear;
            pendingContinueEndless = clear ? onContinueEndless : null;
            shownAtUnscaledTime = Time.unscaledTime;

            Sfx.Play(isClear ? Sfx.Victory : Sfx.Defeat);

            line1.text = a;
            line1.color = accent;

            line2.text = b;

            bool hasStats = !string.IsNullOrEmpty(stats);
            if (statsLine != null)
            {
                statsLine.text = hasStats ? stats : "";
                statsLine.gameObject.SetActive(hasStats);
            }

            bool hasClearButtons = clear && pendingContinueEndless != null;
            if (buttonRow != null) buttonRow.SetActive(hasClearButtons);
            if (maskButton != null) maskButton.interactable = !hasClearButtons;

            if (uploadRow != null)
            {
                uploadRow.SetActive(clear);
                if (uploadBtn != null) uploadBtn.interactable = true;
                if (uploadBtnLabel != null) uploadBtnLabel.text = "上传速通成绩";
                if (uploadStatusText != null) uploadStatusText.text = "";
            }

            if (line3 != null)
            {
                var rt3 = line3.rectTransform;
                rt3.anchorMin = new Vector2(0.05f, clear ? 0.12f : 0.24f);
                rt3.anchorMax = new Vector2(0.95f, clear ? 0.19f : 0.32f);
            }

            if (hasClearButtons && string.IsNullOrEmpty(c))
            {
                line3.text = "";
            }
            else
            {
                line3.text = string.IsNullOrEmpty(c)
                    ? (MobilePlatform.IsTouchMode ? "点击任意位置返回主菜单" : "点击任意位置 或 按 R 返回主菜单")
                    : c;
            }

            root.SetActive(true);

            UiModalStack.Push(this);

            PlayEndFx(clear);
        }

        /// <summary>死亡：整屏泛红 + 收缩；通关：金色礼花从底部喷出。</summary>
        private void PlayEndFx(bool clear)
        {
            if (mask != null)
            {
                mask.color = clear
                    ? new Color(0.06f, 0.10f, 0.16f, 0.86f)
                    : new Color(0.42f, 0.05f, 0.05f, 0.90f);
            }

            bool prevUnscaled = SpriteTweenFx.SpawnWithUnscaledTime;
            SpriteTweenFx.SpawnWithUnscaledTime = true;
            try
            {
                if (clear)
                {
                    for (int i = 0; i < 26; i++)
                    {
                        var at = new Vector2(Random.Range(-0.4f, 0.4f) * Screen.width, -Screen.height * 0.1f);

                        FxKit.Sparks(
                            Camera.main != null
                                ? (Vector2)Camera.main.ScreenToWorldPoint(new Vector3(at.x + Screen.width * 0.5f, 0f, 10f))
                                : Vector2.zero,
                            6, 6f,
                            new Color(1f, 0.85f, 0.35f), new Color(1f, 0.55f, 0.2f),
                            0.18f, 0.9f, new Vector2(0f, 1f), 35f);
                    }
                }
                else
                {
                    var p0 = Camera.main != null
                        ? (Vector2)Camera.main.ScreenToWorldPoint(new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 10f))
                        : Vector2.zero;

                    FxKit.Explosion(p0, 2.4f, new Color(0.9f, 0.2f, 0.2f), new Color(0.4f, 0.05f, 0.05f));
                }
            }
            finally
            {
                SpriteTweenFx.SpawnWithUnscaledTime = prevUnscaled;
            }
        }

        private void Update()
        {
            if (!showing) return;

            if (nameDialog != null && nameDialog.activeSelf)
            {
                if (UiModalStack.TryConsumeEscape(this))
                {
                    CloseNameDialog();
                }
            }
        }

        private bool IsUploadBusy =>
            submitting || webPromptOpen || (nameDialog != null && nameDialog.activeSelf);

        private void CancelUploadInteraction()
        {
            if (submitRoutine != null)
            {
                StopCoroutine(submitRoutine);
                submitRoutine = null;
            }
            submitting = false;
            if (webPromptOpen)
            {
                webPromptOpen = false;
                LeaderboardClient.CancelPendingWebPrompt();
            }
            if (nameDialog != null) nameDialog.SetActive(false);
        }

        private void OnUploadClicked()
        {
            if (!CanAcceptInput() || !isClear || uploaded || IsUploadBusy) return;

            string savedName = LeaderboardClient.LoadSavedName();
            if (LeaderboardClient.TryOpenWebNamePrompt(savedName, OnWebPromptConfirmed, OnWebPromptCancelled))
            {
                webPromptOpen = true;
                return;
            }

            OpenNameDialog(savedName);
        }

        private void OnWebPromptConfirmed(string enteredName)
        {
            webPromptOpen = false;
            BeginSubmit(enteredName);
        }

        private void OnWebPromptCancelled()
        {
            webPromptOpen = false;
        }

        private void OpenNameDialog(string initialName)
        {
            if (nameDialog == null) return;

            nameDialogTimeText.text = $"用时 {LeaderboardClient.FormatTime(clearMs)}";
            nameDialogHint.text = "";
            nameInput.text = initialName ?? string.Empty;
            nameDialog.SetActive(true);

            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(nameInput.gameObject);
            }
            nameInput.ActivateInputField();
            nameInput.MoveTextEnd(false);
        }

        private void CloseNameDialog()
        {
            if (nameDialog != null) nameDialog.SetActive(false);
        }

        private void ConfirmNameDialog()
        {
            if (nameInput == null) return;

            string trimmed = nameInput.text != null ? nameInput.text.Trim() : string.Empty;
            if (string.IsNullOrEmpty(trimmed))
            {
                if (nameDialogHint != null) nameDialogHint.text = "请输入用户名";
                nameInput.ActivateInputField();
                return;
            }

            CloseNameDialog();
            BeginSubmit(trimmed);
        }

        private void BeginSubmit(string playerName)
        {
            string trimmed = playerName != null ? playerName.Trim() : string.Empty;
            if (string.IsNullOrEmpty(trimmed) || uploaded || submitting) return;

            submitting = true;
            if (uploadBtn != null) uploadBtn.interactable = false;
            if (uploadBtnLabel != null) uploadBtnLabel.text = "上传中…";
            if (uploadStatusText != null)
            {
                uploadStatusText.color = UiFlatKit.TextSub;
                uploadStatusText.text = "";
            }

            submitRoutine = StartCoroutine(LeaderboardClient.Submit(trimmed, clearMs, OnSubmitDone));
        }

        private void OnSubmitDone(LeaderboardClient.SubmitResponse resp, string error)
        {
            submitRoutine = null;
            submitting = false;

            if (!string.IsNullOrEmpty(error) || resp == null)
            {
                if (uploadBtn != null) uploadBtn.interactable = true;
                if (uploadBtnLabel != null) uploadBtnLabel.text = "重试上传";
                if (uploadStatusText != null)
                {
                    uploadStatusText.color = UiFlatKit.BossRed;
                    uploadStatusText.text = "上传失败，可点击重试";
                }
                return;
            }

            uploaded = true;
            if (uploadBtn != null) uploadBtn.interactable = false;
            if (uploadBtnLabel != null) uploadBtnLabel.text = "已上传";
            if (uploadStatusText != null)
            {
                uploadStatusText.color = UiFlatKit.BonusGreen;
                uploadStatusText.text = resp.rank > 0
                    ? $"已上榜 · 当前第 {resp.rank} 名（{resp.name}）"
                    : $"已上榜（{resp.name}）";
            }
        }

        private bool CanAcceptInput()
        {
            return showing && Time.unscaledTime - shownAtUnscaledTime >= InputGuardSeconds;
        }

        private void OnClick()
        {
            if (IsUploadBusy) return;
            if (isClear && pendingContinueEndless != null) return;
            OnReturnMenuClicked();
        }

        private void OnContinueEndlessClicked()
        {
            if (!CanAcceptInput() || IsUploadBusy) return;

            CancelUploadInteraction();
            var callback = pendingContinueEndless;
            pendingContinueEndless = null;

            showing = false;
            root.SetActive(false);
            SpriteTweenFx.RecycleAllActive();
            UiModalStack.Pop(this);

            callback?.Invoke();
        }

        private void OnReturnMenuClicked()
        {
            if (!CanAcceptInput() || IsUploadBusy) return;

            CancelUploadInteraction();
            pendingContinueEndless = null;
            showing = false;
            root.SetActive(false);
            UiModalStack.Pop(this);

            // 回到初始界面 = 重开一局（菜单会重新弹出来）
            GameBootstrap.Instance?.Restart();
        }
    }
}
