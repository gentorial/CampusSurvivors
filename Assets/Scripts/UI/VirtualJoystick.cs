using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Campus
{
    /// <summary>
    /// 浮动虚拟摇杆（纯代码 uGUI，适配 Android 与手机端 WebGL）：
    ///  · 仅响应触屏指针（pointerId >= 0）或手机 WebGL 触控，桌面端鼠标左键点击不会误弹出；
    ///  · 局内任意非按钮空白区域按下即可在落点生成摇杆底盘，单手左右拇指均可操作；
    ///  · 弹窗、暂停、主菜单或结束界面开启时自动隐藏并归零输出，防止松手丢失导致持续跑动。
    /// </summary>
    [DefaultExecutionOrder(1150)]
    [DisallowMultipleComponent]
    public sealed class VirtualJoystick : MonoBehaviour,
        IPointerDownHandler, IDragHandler, IPointerUpHandler, IEndDragHandler
    {
        private const float RingSize = 216f;
        private const float KnobSize = 86f;
        private const float MaxRadius = 82f;
        private const float Deadzone = 0.12f;
        private const float FullSpeedTilt = 0.72f;
        private const float EdgeMargin = 128f;

        private static VirtualJoystick instance;

        /// <summary>当前帧摇杆方向向量（长度 0~1，已过滤死区）。</summary>
        public static Vector2 MoveVector { get; private set; }

        /// <summary>是否正在按住拖动摇杆。</summary>
        public static bool IsDragging => instance != null && instance.dragging;

        private Canvas canvas;
        private RectTransform canvasRect;
        private Image touchCatcher;
        private RectTransform ringRt;
        private RectTransform knobRt;
        private CanvasGroup ringGroup;
        private GameObject idleHintGo;

        private bool dragging;
        private int activePointerId = int.MinValue;
        private Vector2 originLocal;
        private bool everDragged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            instance = null;
            MoveVector = Vector2.zero;
        }

        public static VirtualJoystick Create(Transform parent)
        {
            if (instance != null) return instance;

            var go = new GameObject("[VirtualJoystick]");
            go.transform.SetParent(parent, false);

            var joy = go.AddComponent<VirtualJoystick>();
            joy.Build();

            instance = joy;
            return joy;
        }

        private void Build()
        {
            var canvasGo = new GameObject("JoystickCanvas");
            canvasGo.transform.SetParent(transform, false);

            canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            // 位于 HUD(0) 之上，低于 HudButtons(95) 与所有模态面板(100+)，不抢右上角按钮与弹窗事件
            canvas.sortingOrder = 40;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();
            canvasRect = canvasGo.GetComponent<RectTransform>();

            // 全屏透明触控捕获层（挂在自身组件上可直接收 IPointer*，此处将事件转发器挂在捕获层上）
            var catchGo = new GameObject("TouchZone");
            catchGo.transform.SetParent(canvasGo.transform, false);

            touchCatcher = catchGo.AddComponent<Image>();
            touchCatcher.sprite = SpriteFactory.Square;
            touchCatcher.color = new Color(0f, 0f, 0f, 0f);
            touchCatcher.raycastTarget = true;
            UiFlatKit.Stretch(touchCatcher.rectTransform);

            var relay = catchGo.AddComponent<JoystickPointerRelay>();
            relay.Owner = this;

            // 浮动摇杆底盘
            var ringGo = new GameObject("Ring");
            ringGo.transform.SetParent(canvasGo.transform, false);

            ringGroup = ringGo.AddComponent<CanvasGroup>();
            ringGroup.blocksRaycasts = false;
            ringGroup.interactable = false;

            var outer = ringGo.AddComponent<Image>();
            outer.sprite = SpriteFactory.Circle;
            outer.color = new Color(0.56f, 0.82f, 1f, 0.34f);
            outer.raycastTarget = false;

            ringRt = outer.rectTransform;
            ringRt.anchorMin = new Vector2(0.5f, 0.5f);
            ringRt.anchorMax = new Vector2(0.5f, 0.5f);
            ringRt.pivot = new Vector2(0.5f, 0.5f);
            ringRt.sizeDelta = new Vector2(RingSize, RingSize);

            var innerGo = new GameObject("InnerFill");
            innerGo.transform.SetParent(ringGo.transform, false);

            var inner = innerGo.AddComponent<Image>();
            inner.sprite = SpriteFactory.Circle;
            inner.color = new Color(0.03f, 0.05f, 0.09f, 0.42f);
            inner.raycastTarget = false;

            var innerRt = inner.rectTransform;
            innerRt.anchorMin = new Vector2(0.5f, 0.5f);
            innerRt.anchorMax = new Vector2(0.5f, 0.5f);
            innerRt.pivot = new Vector2(0.5f, 0.5f);
            innerRt.sizeDelta = new Vector2(RingSize - 8f, RingSize - 8f);

            // 摇杆中心拇指球
            var knobGo = new GameObject("Knob");
            knobGo.transform.SetParent(ringGo.transform, false);

            var knob = knobGo.AddComponent<Image>();
            knob.sprite = SpriteFactory.Circle;
            knob.color = new Color(0.78f, 0.92f, 1f, 0.82f);
            knob.raycastTarget = false;

            knobRt = knob.rectTransform;
            knobRt.anchorMin = new Vector2(0.5f, 0.5f);
            knobRt.anchorMax = new Vector2(0.5f, 0.5f);
            knobRt.pivot = new Vector2(0.5f, 0.5f);
            knobRt.sizeDelta = new Vector2(KnobSize, KnobSize);
            knobRt.anchoredPosition = Vector2.zero;

            ringGo.SetActive(false);

            // 移动端首次进图前的左下角淡色引导圈，拖动一次后消失
            var safeRt = UiFlatKit.CreateRect(canvasGo.transform, "SafeHintRoot");
            UiFlatKit.Stretch(safeRt);
            safeRt.gameObject.AddComponent<SafeAreaFitter>();

            idleHintGo = new GameObject("IdleHint");
            idleHintGo.transform.SetParent(safeRt, false);

            var hintCircle = idleHintGo.AddComponent<Image>();
            hintCircle.sprite = SpriteFactory.Circle;
            hintCircle.color = new Color(0.56f, 0.82f, 1f, 0.16f);
            hintCircle.raycastTarget = false;

            var hintRt = hintCircle.rectTransform;
            hintRt.anchorMin = new Vector2(0f, 0f);
            hintRt.anchorMax = new Vector2(0f, 0f);
            hintRt.pivot = new Vector2(0.5f, 0.5f);
            hintRt.sizeDelta = new Vector2(180f, 180f);
            hintRt.anchoredPosition = new Vector2(210f, 210f);

            var hintText = UiFlatKit.CreateText(
                idleHintGo.transform, "Label", "滑动移动", 22,
                new Color(0.85f, 0.94f, 1f, 0.72f), TextAnchor.MiddleCenter);
            UiFlatKit.Stretch(hintText.rectTransform);

            idleHintGo.SetActive(false);
        }

        private void OnDisable()
        {
            ResetState();
        }

        private void OnDestroy()
        {
            ResetState();
            if (instance == this) instance = null;
        }

        private bool CanAcceptInput()
        {
            if (GameBootstrap.IsRestarting) return false;
            if (GameMenu.IsTitleOpen || EndOverlay.IsShowing) return false;
            if (UiModalStack.IsAnyOpen || GamePause.IsPaused) return false;

            var player = PlayerController.Instance;
            return player != null && player.IsAlive;
        }

        private void Update()
        {
            bool playable = CanAcceptInput();

            if (touchCatcher != null)
            {
                // 仅在可操作局内且是移动/触控环境（或随时接收真实 touch）时启用捕获层
                bool allowCatch = playable && (MobilePlatform.IsTouchMode || Input.touchSupported);
                if (touchCatcher.raycastTarget != allowCatch) touchCatcher.raycastTarget = allowCatch;
            }

            if (!playable)
            {
                if (dragging || MoveVector != Vector2.zero) ResetState();
                if (idleHintGo != null && idleHintGo.activeSelf) idleHintGo.SetActive(false);
                return;
            }

            if (idleHintGo != null)
            {
                bool showHint = MobilePlatform.IsTouchMode && !everDragged && !dragging;
                if (idleHintGo.activeSelf != showHint) idleHintGo.SetActive(showHint);
            }

            // 兜底：若按住的手指因系统手势中断未收到 OnPointerUp，在 touchCount == 0 时释放
            if (dragging && activePointerId >= 0 && Input.touchCount == 0)
            {
                ResetState();
            }
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!CanAcceptInput()) return;

            // 桌面端鼠标左/右键（pointerId < 0）不弹出摇杆；仅触屏手指或手机端 WebGL 允许
            bool isTouchPointer = eventData.pointerId >= 0;
            if (!isTouchPointer && !MobilePlatform.IsMobileWeb) return;

            if (isTouchPointer) MobilePlatform.NotifyTouchSeen();

            if (dragging) return;

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    canvasRect, eventData.position, eventData.pressEventCamera, out Vector2 local))
            {
                return;
            }

            Rect bounds = canvasRect.rect;
            local.x = Mathf.Clamp(local.x, bounds.xMin + EdgeMargin, bounds.xMax - EdgeMargin);
            local.y = Mathf.Clamp(local.y, bounds.yMin + EdgeMargin, bounds.yMax - EdgeMargin);

            dragging = true;
            everDragged = true;
            activePointerId = eventData.pointerId;
            originLocal = local;
            MoveVector = Vector2.zero;

            if (idleHintGo != null) idleHintGo.SetActive(false);

            if (ringRt != null)
            {
                ringRt.anchoredPosition = originLocal;
                ringRt.gameObject.SetActive(true);
            }

            if (knobRt != null) knobRt.anchoredPosition = Vector2.zero;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!dragging || eventData.pointerId != activePointerId) return;

            if (!CanAcceptInput())
            {
                ResetState();
                return;
            }

            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    canvasRect, eventData.position, eventData.pressEventCamera, out Vector2 local))
            {
                return;
            }

            Vector2 delta = local - originLocal;
            float dist = delta.magnitude;

            if (dist > MaxRadius)
            {
                delta = delta / dist * MaxRadius;
                dist = MaxRadius;
            }

            if (knobRt != null) knobRt.anchoredPosition = delta;

            float norm = dist / MaxRadius;
            if (norm <= Deadzone)
            {
                MoveVector = Vector2.zero;
                return;
            }

            float strength = Mathf.Clamp01((norm - Deadzone) / Mathf.Max(0.01f, FullSpeedTilt - Deadzone));
            MoveVector = (delta / dist) * strength;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (dragging && eventData.pointerId == activePointerId) ResetState();
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (dragging && eventData.pointerId == activePointerId) ResetState();
        }

        private void ResetState()
        {
            dragging = false;
            activePointerId = int.MinValue;
            MoveVector = Vector2.zero;

            if (knobRt != null) knobRt.anchoredPosition = Vector2.zero;
            if (ringRt != null) ringRt.gameObject.SetActive(false);
        }

        private sealed class JoystickPointerRelay : MonoBehaviour,
            IPointerDownHandler, IDragHandler, IPointerUpHandler, IEndDragHandler
        {
            public VirtualJoystick Owner;

            public void OnPointerDown(PointerEventData eventData) => Owner?.OnPointerDown(eventData);
            public void OnDrag(PointerEventData eventData) => Owner?.OnDrag(eventData);
            public void OnPointerUp(PointerEventData eventData) => Owner?.OnPointerUp(eventData);
            public void OnEndDrag(PointerEventData eventData) => Owner?.OnEndDrag(eventData);
        }
    }
}
