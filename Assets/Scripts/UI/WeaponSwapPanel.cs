using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Campus
{
    /// <summary>
    /// 武器栏满了之后，获得新武器时弹出的「替换哪一个」面板。
    ///
    /// 规则（按需求）：
    ///   · 只替换，不扩容；
    ///   · 被替换掉的武器连同它身上的配件**一起消失**，不返还；
    ///   · 选取消则不获得这把新武器。
    ///
    /// 为什么单独做一层 WeaponSwap 而不是直接塞进 TalentPanel：
    ///  发武器的地方有两处（升级三选一、商店），
    ///  面板只应该负责“问一句”，发武器的流程不该各写一份。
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
        private System.Action onDone;
        private System.Action onCancel;
        private int openedAtFrame = -1;
        private float openedAtUnscaledTime;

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
            var canvasGo = new GameObject("Canvas");
            canvasGo.transform.SetParent(transform, false);

            canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 320;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            var bg = NewImage(canvasGo.transform, "Backdrop", new Color(0.02f, 0.03f, 0.06f, 0.86f));
            Stretch(bg.rectTransform);

            var safeRt = UiFlatKit.CreateRect(canvasGo.transform, "SafeArea");
            UiFlatKit.Stretch(safeRt);
            safeRt.gameObject.AddComponent<SafeAreaFitter>();

            titleText = NewText(safeRt, "武器栏已满", 46, new Color(0.92f, 0.96f, 1f));
            var tr = titleText.rectTransform;
            tr.anchorMin = new Vector2(0f, 0.76f);
            tr.anchorMax = new Vector2(1f, 0.90f);
            tr.offsetMin = Vector2.zero;
            tr.offsetMax = Vector2.zero;

            var rowGo = new GameObject("Cards");
            rowGo.transform.SetParent(safeRt, false);

            cardRow = rowGo.AddComponent<RectTransform>();
            cardRow.anchorMin = new Vector2(0f, 0.24f);
            cardRow.anchorMax = new Vector2(1f, 0.72f);
            cardRow.offsetMin = Vector2.zero;
            cardRow.offsetMax = Vector2.zero;

            hintText = NewText(safeRt, "点击要替换的武器 或 按 1~4 选择", 24, new Color(0.85f, 0.92f, 1f, 0.7f));
            var hrt = hintText.rectTransform;
            hrt.anchorMin = new Vector2(0f, 0.16f);
            hrt.anchorMax = new Vector2(1f, 0.22f);
            hrt.offsetMin = Vector2.zero;
            hrt.offsetMax = Vector2.zero;

            var cancel = NewButton(safeRt, "取消",
                new Vector2(0.41f, 0.05f), new Vector2(0.59f, 0.14f), Cancel);

            cancel.GetComponentInChildren<Text>().fontSize = 30;

            canvasGo.SetActive(false);
        }

        /// <summary>入口：有空格就直接装，没有就弹面板问一句。</summary>
        public static void Acquire(WeaponConfig weapon, System.Action onDone = null, System.Action onCancel = null)
        {
            if (weapon == null) return;

            var ctl = WeaponController.Instance;

            if (ctl == null) return;

            if (ctl.Has(weapon))
            {
                onDone?.Invoke();
                return;
            }

            if (ctl.HasFreeSlot)
            {
                ctl.Equip(weapon);
                onDone?.Invoke();
                return;
            }

            if (Instance == null)
            {
                // 没有面板（老场景）时退回“装不上就算了”
                ctl.Equip(weapon);
                onDone?.Invoke();
                return;
            }

            Instance.Open(weapon, onDone, onCancel);
        }

        private void Open(WeaponConfig weapon, System.Action onDone, System.Action onCancel)
        {
            pending = weapon;
            this.onDone = onDone;
            this.onCancel = onCancel;
            openedAtFrame = Time.frameCount;
            openedAtUnscaledTime = Time.unscaledTime;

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
            if (!IsOpen || Time.frameCount == openedAtFrame) return;

            if (UiModalStack.TryConsumeEscape(this))
            {
                Cancel();
                return;
            }

            var ctl = WeaponController.Instance;
            int count = ctl != null ? Mathf.Min(ctl.Weapons.Count, 4) : 0;
            for (int i = 0; i < count; i++)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1 + i))
                {
                    Choose(i);
                    return;
                }
            }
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

        private void Cancel()
        {
            Close(true);
        }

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

            for (int i = 0; i < ctl.Weapons.Count; i++)
            {
                var w = ctl.Weapons[i];

                if (w == null || w.Source == null) continue;

                int index = i;
                int count = ctl.Weapons.Count;

                float slotW = 1f / Mathf.Max(1, count);
                float left = i * slotW + slotW * 0.10f;
                float right = (i + 1) * slotW - slotW * 0.10f;

                var card = new GameObject("Card" + i);
                card.transform.SetParent(cardRow, false);

                var rt = card.AddComponent<RectTransform>();
                rt.anchorMin = new Vector2(left, 0.04f);
                rt.anchorMax = new Vector2(right, 0.96f);
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;

                var img = card.AddComponent<Image>();
                img.color = new Color(0.10f, 0.16f, 0.26f, 0.94f);

                var btn = card.AddComponent<Button>();
                btn.targetGraphic = img;
                btn.onClick.AddListener(() =>
                {
                    if (Time.frameCount == openedAtFrame || Time.unscaledTime - openedAtUnscaledTime < 0.20f) return;
                    Choose(index);
                });

                UiCardHoverHighlight.Attach(card, UiFlatKit.AccentBlue, 3f);

                // 图标
                var iconGo = new GameObject("Icon");
                iconGo.transform.SetParent(card.transform, false);

                var icon = iconGo.AddComponent<Image>();
                icon.sprite = w.Source.icon;
                icon.preserveAspect = true;
                icon.raycastTarget = false;

                var irt = icon.rectTransform;
                irt.anchorMin = new Vector2(0.14f, 0.42f);
                irt.anchorMax = new Vector2(0.86f, 0.94f);
                irt.offsetMin = Vector2.zero;
                irt.offsetMax = Vector2.zero;

                // 名字 + 等级 + 配件数
                var label = NewText(card.transform,
                    w.Source.displayName + "\nLv." + w.Level + " · 配件 " + w.PartCount,
                    24, new Color(0.90f, 0.95f, 1f));

                var lrt = label.rectTransform;
                lrt.anchorMin = new Vector2(0.02f, 0.06f);
                lrt.anchorMax = new Vector2(0.98f, 0.40f);
                lrt.offsetMin = Vector2.zero;
                lrt.offsetMax = Vector2.zero;

                label.alignment = TextAnchor.MiddleCenter;
            }
        }

        private static Image NewImage(Transform parent, string name, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);

            var img = go.AddComponent<Image>();
            img.color = color;

            return img;
        }

        private static Text NewText(Transform parent, string text, int size, Color color)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(parent, false);

            var t = go.AddComponent<Text>();
            t.text = text;
            t.font = UiFonts.Default;
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;

            return t;
        }

        private static GameObject NewButton(Transform parent, string label,
            Vector2 anchorMin, Vector2 anchorMax, System.Action onClick)
        {
            var go = new GameObject("Btn");
            go.transform.SetParent(parent, false);

            var img = go.AddComponent<Image>();
            img.color = new Color(0.14f, 0.22f, 0.34f, 0.95f);

            var rt = img.rectTransform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() => onClick?.Invoke());

            var t = NewText(go.transform, label, 30, new Color(0.92f, 0.97f, 1f));
            Stretch(t.rectTransform);

            return go;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
