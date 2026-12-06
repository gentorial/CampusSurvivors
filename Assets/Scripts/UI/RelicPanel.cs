using UnityEngine;
using UnityEngine.UI;

namespace Campus
{
    /// <summary>三选一圣遗物面板（橙色华丽版；数据与状态已抽离至 RelicState）。</summary>
    [DefaultExecutionOrder(1800)]
    public sealed class RelicPanel : MonoBehaviour
    {
        private const float InputLockSeconds = 0.35f;

        private static RelicPanel instance;

        public static RelicPanel Instance => instance;

        public bool IsOpen => open;

        private GameObject overlay;
        private Text hintText;
        private readonly RelicState.Relic[] picks = new RelicState.Relic[3];

        private readonly GameObject[] cards = new GameObject[3];
        private readonly Image[] glows = new Image[3];
        private readonly Text[] titles = new Text[3];
        private readonly Text[] descs = new Text[3];
        private readonly Image[] icons = new Image[3];

        private bool open;
        private UiFlatKit.ChoiceInputGuard inputGuard;

        public static bool HasPending { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetStatic()
        {
            HasPending = false;
            if (instance != null && instance.open) instance.Close();
        }

        private void OnDisable()
        {
            if (open) Close();
        }

        private void OnDestroy()
        {
            if (open) Close();
            if (instance == this) instance = null;
        }

        public static void Create(Transform parent)
        {
            if (instance != null) return;

            var go = new GameObject("[RelicPanel]");
            go.transform.SetParent(parent, false);

            instance = go.AddComponent<RelicPanel>();
            instance.Build();
        }

        /// <summary>BOSS 奖励流程结束后要弹一次圣遗物三选一。</summary>
        public static void RequestAfterRewards()
        {
            HasPending = true;
        }

        /// <summary>升级面板收尾时调用：没奖励了就把圣遗物面板顶上来。</summary>
        public static void TryShowPending()
        {
            if (!HasPending || instance == null || instance.open) return;

            HasPending = false;
            instance.Open();
        }

        // ══════════ UI ══════════

        private void Build()
        {
            var canvasRt = UiFlatKit.CreateOverlayCanvas(transform, "RelicCanvas", 160, withSafeArea: false);
            var safeRt = UiFlatKit.CreateChoiceScrim(canvasRt, new Color(0.06f, 0.03f, 0.02f, 0.90f), out overlay);

            UiFlatKit.CreateAnchoredText(
                safeRt, "Title", "圣遗物 · 三选一", 58, new Color(1f, 0.78f, 0.35f), TextAnchor.MiddleCenter,
                new Vector2(0f, 0.86f), new Vector2(1f, 0.96f), Vector2.zero, Vector2.zero);

            hintText = UiFlatKit.CreateAnchoredText(
                safeRt, "Hint", "点击卡片 或 按 1 / 2 / 3 选择", 26, new Color(1f, 0.92f, 0.8f, 0.8f), TextAnchor.MiddleCenter,
                new Vector2(0f, 0.05f), new Vector2(1f, 0.11f), Vector2.zero, Vector2.zero);

            var cardsArea = UiFlatKit.CreateRect(safeRt, "CardsArea");
            UiFlatKit.SetAnchoredRect(cardsArea, new Vector2(0f, 0.12f), new Vector2(1f, 0.85f), Vector2.zero, Vector2.zero);

            var cardsContainer = UiFlatKit.CreateRect(cardsArea, "CardsContainer");
            cardsContainer.anchorMin = new Vector2(0.5f, 0.5f);
            cardsContainer.anchorMax = new Vector2(0.5f, 0.5f);
            cardsContainer.pivot = new Vector2(0.5f, 0.5f);
            cardsContainer.sizeDelta = new Vector2(1420f, 650f);
            cardsContainer.anchoredPosition = Vector2.zero;
            UiFitBox.Attach(cardsContainer, 1420f, 650f, 24f, 12f);

            for (int i = 0; i < 3; i++) BuildCard(cardsContainer, i);

            overlay.SetActive(false);
        }

        private void BuildCard(Transform parent, int index)
        {
            var rect = UiFlatKit.CreateRect(parent, "RelicCard" + index);
            var go = rect.gameObject;
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(430f, 620f);
            rect.anchoredPosition = new Vector2((index - 1) * 480f, -20f);

            // 外发光
            var glow = UiFlatKit.CreateFullImage(go.transform, "Glow", UiArt.Glow(), new Color(1f, 0.62f, 0.2f, 0.55f));
            glow.rectTransform.offsetMin = new Vector2(-70f, -70f);
            glow.rectTransform.offsetMax = new Vector2(70f, 70f);
            glows[index] = glow;

            // 卡底
            var body = UiFlatKit.CreateFullImage(
                go.transform, "Body", UiArt.Rounded(28, 96), new Color(0.14f, 0.09f, 0.05f, 0.95f), raycastTarget: true);
            body.type = Image.Type.Sliced;

            // 图标
            var iconGo = new GameObject("Icon");
            iconGo.transform.SetParent(go.transform, false);
            var icon = iconGo.AddComponent<Image>();
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            var iconRt = icon.rectTransform;
            iconRt.anchorMin = new Vector2(0.5f, 0.55f);
            iconRt.anchorMax = new Vector2(0.5f, 0.55f);
            iconRt.sizeDelta = new Vector2(250f, 250f);
            iconRt.anchoredPosition = Vector2.zero;
            icons[index] = icon;

            titles[index] = UiFlatKit.CreateAnchoredText(
                go.transform, "Title", "", 40, new Color(1f, 0.82f, 0.42f), TextAnchor.MiddleCenter,
                new Vector2(0f, 0.24f), new Vector2(1f, 0.34f), Vector2.zero, Vector2.zero);

            descs[index] = UiFlatKit.CreateAnchoredText(
                go.transform, "Desc", "", 26, new Color(1f, 0.95f, 0.88f, 0.9f), TextAnchor.MiddleCenter,
                new Vector2(0f, 0.08f), new Vector2(1f, 0.24f), Vector2.zero, Vector2.zero);

            var btn = body.gameObject.AddComponent<Button>();
            btn.targetGraphic = body;
            int captured = index;
            btn.onClick.AddListener(() => OnCardClicked(captured));

            UiCardHoverHighlight.Attach(body.gameObject, UiFlatKit.AccentGold, 3f);

            UiFlatKit.CreateAnchoredText(
                go.transform, "Num", $"{index + 1}", 34, new Color(1f, 0.85f, 0.5f, 0.9f), TextAnchor.MiddleCenter,
                new Vector2(0.05f, 0.9f), new Vector2(0.2f, 0.99f), Vector2.zero, Vector2.zero);

            cards[index] = go;
        }

        // ══════════ 逻辑 ══════════

        private void Open()
        {
            if (RelicState.DrawUnowned(picks) == 0) return;

            open = true;
            Sfx.Play(Sfx.RewardShow);

            for (int i = 0; i < cards.Length; i++)
            {
                var r = picks[i];
                cards[i].SetActive(r != null);
                if (r == null) continue;

                titles[i].text = r.name;
                descs[i].text = r.desc;

                var sprite = SpriteLoader.Load("Art/Relics/" + r.icon, 100f);
                icons[i].sprite = sprite;
                icons[i].color = sprite != null ? Color.white : new Color(1f, 0.75f, 0.35f, 0.8f);
            }

            if (hintText != null)
            {
                hintText.text = MobilePlatform.IsTouchMode ? "点击卡片选择" : "点击卡片 或 按 1 / 2 / 3 选择";
            }

            overlay.SetActive(true);
            inputGuard.MarkOpened();
            UiModalStack.Push(this);
        }

        private void Update()
        {
            if (!open) return;

            for (int i = 0; i < glows.Length; i++)
            {
                if (glows[i] == null) continue;

                float pulse = 0.45f + Mathf.Sin(Time.unscaledTime * 3.2f + i * 1.1f) * 0.18f;
                var c = glows[i].color;
                c.a = pulse;
                glows[i].color = c;
                glows[i].rectTransform.localRotation = Quaternion.Euler(0f, 0f, Time.unscaledTime * 22f + i * 40f);

                if (cards[i] != null && cards[i].activeSelf)
                {
                    cards[i].transform.localPosition = new Vector3(
                        (i - 1) * 480f,
                        -20f + Mathf.Sin(Time.unscaledTime * 2.2f + i * 0.9f) * 8f,
                        0f);
                }
            }

            if (!inputGuard.CanClick(InputLockSeconds)) return;

            int keyChoice = UiFlatKit.ChoiceInputGuard.PollNumberKey(3);
            if (keyChoice >= 0) Choose(keyChoice);
        }

        private void OnCardClicked(int index)
        {
            if (!open || !inputGuard.CanClick(InputLockSeconds)) return;
            Choose(index);
        }

        private void Choose(int index)
        {
            if (!open || index < 0 || index >= picks.Length || picks[index] == null) return;

            Sfx.Play(Sfx.Choose);
            RelicState.Acquire(picks[index]);
            Close();
        }

        private void Close()
        {
            open = false;
            overlay.SetActive(false);
            UiModalStack.Pop(this);
        }
    }
}
