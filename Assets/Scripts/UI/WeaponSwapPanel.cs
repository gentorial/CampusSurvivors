using System;
using UnityEngine;
using UnityEngine.UI;

namespace Campus
{
    /// <summary>
    /// 武器栏满了之后，获得新武器时弹出的「替换哪一个」面板。
    /// </summary>
    public sealed class WeaponSwapPanel : MonoBehaviour
    {
        public static WeaponSwapPanel Instance { get; private set; }

        /// <summary>面板是否正在显示（供升级面板判断"要不要让位"）。</summary>
        public bool IsOpen => canvas != null && canvas.gameObject.activeSelf;

        private Canvas canvas;
        private RectTransform cardRow;
        private Text titleText;
        private Text hintText;

        private WeaponConfig pending;
        private Action onDone;
        private Action onCancel;
        private UiFlatKit.ChoiceInputGuard inputGuard;

        public static WeaponSwapPanel Create(Transform parent)
        {
            if (Instance != null) return Instance;

            var go = new GameObject("[WeaponSwapPanel]");
            go.transform.SetParent(parent, false);

            var panel = go.AddComponent<WeaponSwapPanel>();
            panel.Build();

            Instance = panel;
            return panel;
        }

        private void Build()
        {
            var canvasRt = UiFlatKit.CreateOverlayCanvas(transform, "Canvas", 320, out canvas, withSafeArea: false);
            var safeRt = UiFlatKit.CreateChoiceScrim(canvasRt, new Color(0.02f, 0.03f, 0.06f, 0.86f), out _);

            titleText = UiFlatKit.CreateAnchoredText(
                safeRt, "Title", "武器栏已满", 46, new Color(0.92f, 0.96f, 1f), TextAnchor.MiddleCenter,
                new Vector2(0f, 0.76f), new Vector2(1f, 0.90f), Vector2.zero, Vector2.zero, wrap: true);

            cardRow = UiFlatKit.CreateRect(safeRt, "Cards");
            UiFlatKit.SetAnchoredRect(cardRow, new Vector2(0f, 0.24f), new Vector2(1f, 0.72f), Vector2.zero, Vector2.zero);

            hintText = UiFlatKit.CreateAnchoredText(
                safeRt, "Hint", "点击要替换的武器 或 按 1~4 选择", 24, new Color(0.85f, 0.92f, 1f, 0.7f),
                TextAnchor.MiddleCenter, new Vector2(0f, 0.16f), new Vector2(1f, 0.22f), Vector2.zero, Vector2.zero, wrap: true);

            var cancelBtn = UiFlatKit.CreateFlatButton(
                safeRt, "取消", 30, new Vector2(220f, 64f), Cancel,
                UiFlatKit.BorderSubtle, new Color(0.14f, 0.22f, 0.34f, 0.95f));
            var cancelRt = (RectTransform)cancelBtn.transform;
            UiFlatKit.SetAnchoredRect(cancelRt, new Vector2(0.41f, 0.05f), new Vector2(0.59f, 0.14f), Vector2.zero, Vector2.zero);

            canvas.gameObject.SetActive(false);
        }

        /// <summary>入口：有空格就直接装，没有就弹面板问一句。</summary>
        public static void Acquire(WeaponConfig weapon, Action onDone = null, Action onCancel = null)
        {
            if (weapon == null) return;

            var ctl = WeaponController.Instance;
            if (ctl == null) return;

            if (ctl.Has(weapon))
            {
                onDone?.Invoke();
                return;
            }

            if (ctl.HasFreeSlot || Instance == null)
            {
                ctl.Equip(weapon);
                onDone?.Invoke();
                return;
            }

            Instance.Open(weapon, onDone, onCancel);
        }

        private void Open(WeaponConfig weapon, Action onDone, Action onCancel)
        {
            pending = weapon;
            this.onDone = onDone;
            this.onCancel = onCancel;
            inputGuard.MarkOpened();

            if (hintText != null)
            {
                hintText.text = MobilePlatform.IsTouchMode
                    ? "点击要替换的武器卡片"
                    : "点击要替换的武器 或 按 1~4 选择    Esc 取消";
            }

            RebuildCards();
            canvas.gameObject.SetActive(true);
            UiModalStack.Push(this, isSubModal: true);
        }

        private void Update()
        {
            if (!IsOpen || inputGuard.IsSameFrame) return;

            if (UiModalStack.TryConsumeEscape(this))
            {
                Cancel();
                return;
            }

            var ctl = WeaponController.Instance;
            int count = ctl != null ? Mathf.Min(ctl.Weapons.Count, 4) : 0;
            int keyChoice = UiFlatKit.ChoiceInputGuard.PollNumberKey(count);
            if (keyChoice >= 0) Choose(keyChoice);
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

        private void Cancel() => Close(true);

        private void Close(bool cancelled)
        {
            if (canvas != null) canvas.gameObject.SetActive(false);
            UiModalStack.Pop(this);

            pending = null;
            var cb = cancelled ? (onCancel ?? onDone) : onDone;
            onDone = null;
            onCancel = null;
            cb?.Invoke();
        }

        private void Choose(int index)
        {
            var ctl = WeaponController.Instance;
            if (ctl != null && pending != null)
            {
                ctl.ReplaceWeaponAt(index, pending);
            }
            Close(false);
        }

        private void RebuildCards()
        {
            for (int i = cardRow.childCount - 1; i >= 0; i--)
            {
                Destroy(cardRow.GetChild(i).gameObject);
            }

            var ctl = WeaponController.Instance;
            if (ctl == null) return;

            int count = ctl.Weapons.Count;
            float slotW = 1f / Mathf.Max(1, count);

            for (int i = 0; i < count; i++)
            {
                var w = ctl.Weapons[i];
                if (w == null || w.Source == null) continue;

                int index = i;
                float left = i * slotW + slotW * 0.10f;
                float right = (i + 1) * slotW - slotW * 0.10f;

                var card = new GameObject("Card" + i);
                card.transform.SetParent(cardRow, false);

                var img = card.AddComponent<Image>();
                img.sprite = SpriteFactory.Square;
                img.color = new Color(0.10f, 0.16f, 0.26f, 0.94f);
                UiFlatKit.SetAnchoredRect(img.rectTransform, new Vector2(left, 0.04f), new Vector2(right, 0.96f), Vector2.zero, Vector2.zero);

                var btn = card.AddComponent<Button>();
                btn.targetGraphic = img;
                btn.onClick.AddListener(() =>
                {
                    if (!inputGuard.CanClick(0.20f)) return;
                    Choose(index);
                });

                UiCardHoverHighlight.Attach(card, UiFlatKit.AccentBlue, 3f);

                var iconGo = new GameObject("Icon");
                iconGo.transform.SetParent(card.transform, false);
                var icon = iconGo.AddComponent<Image>();
                icon.sprite = UiFlatKit.WeaponIcon(w.Source);
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                UiFlatKit.SetAnchoredRect(icon.rectTransform, new Vector2(0.14f, 0.42f), new Vector2(0.86f, 0.94f), Vector2.zero, Vector2.zero);

                UiFlatKit.CreateAnchoredText(
                    card.transform, "Label",
                    $"{w.Source.displayName}\nLv.{w.Level} · 配件 {w.PartCount}",
                    24, new Color(0.90f, 0.95f, 1f), TextAnchor.MiddleCenter,
                    new Vector2(0.02f, 0.06f), new Vector2(0.98f, 0.40f), Vector2.zero, Vector2.zero, wrap: true);
            }
        }
    }
}
