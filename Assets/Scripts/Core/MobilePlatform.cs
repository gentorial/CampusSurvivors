using System;
using System.Globalization;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 跨平台移动端辅助层（Android + 手机端 WebGL）：
    ///  · 统一判断触控模式（同时覆盖 Android APK 与手机浏览器 WebGL，不硬编码 UNITY_ANDROID）；
    ///  · 接收 WebGL 模板通过 SendMessage 传入的 safe-area-inset、移动端标记、页面切后台事件；
    ///  · 监听 OnApplicationPause / 切标签页自动暂停局内战斗；
    ///  · 监听首次用户手势，协助 WebGL 浏览器解锁被 Autoplay Policy 挂起的 BGM。
    /// </summary>
    public static class MobilePlatform
    {
        public const string BridgeObjectName = "[MobileBridge]";

        private static MobileBridge bridge;
        private static bool touchDetected;
        private static bool mobileWebFlag;
        private static bool audioUnlocked;
        private static Vector4 webSafeInsets; // x=left, y=right, z=top, w=bottom (screen pixels)

        public static event Action TouchModeChanged;
        public static event Action AudioUnlocked;

        /// <summary>当前是否处于触控/移动交互模式（手机端、Android、或检测到真实触屏输入）。</summary>
        public static bool IsTouchMode =>
            Application.isMobilePlatform || mobileWebFlag || touchDetected;

        /// <summary>是否运行在手机端浏览器 WebGL 中。</summary>
        public static bool IsMobileWeb
        {
            get
            {
#if UNITY_WEBGL && !UNITY_EDITOR
                return Application.isMobilePlatform || mobileWebFlag;
#else
                return mobileWebFlag;
#endif
            }
        }

        /// <summary>当前是否为需要移动端适配的环境（Android 原生或手机端 WebGL）。</summary>
        public static bool IsMobileRuntime
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                return true;
#else
                return IsMobileWeb || Application.isMobilePlatform;
#endif
            }
        }

        public static bool HasUserGestureUnlockedAudio => audioUnlocked;

        /// <summary>
        /// 结合 Unity 原生 Screen.safeArea 与 WebGL CSS env(safe-area-inset-*) 的有效安全区（屏幕像素）。
        /// </summary>
        public static Rect EffectiveSafeArea
        {
            get
            {
                Rect safe = Screen.safeArea;
                if (Screen.width <= 0 || Screen.height <= 0) return safe;

                if (webSafeInsets.sqrMagnitude <= 0.0001f) return safe;

                float xMin = Mathf.Max(safe.xMin, webSafeInsets.x);
                float xMax = Mathf.Min(safe.xMax, Screen.width - webSafeInsets.y);
                float yMin = Mathf.Max(safe.yMin, webSafeInsets.w);
                float yMax = Mathf.Min(safe.yMax, Screen.height - webSafeInsets.z);

                if (xMax <= xMin + 32f || yMax <= yMin + 32f) return safe;
                return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            bridge = null;
            touchDetected = false;
            mobileWebFlag = false;
            audioUnlocked = false;
            webSafeInsets = Vector4.zero;
            TouchModeChanged = null;
            AudioUnlocked = null;
        }

        /// <summary>确保常驻桥接节点存在（供 WebGL JS SendMessage 与生命周期回调使用）。</summary>
        public static void EnsureBridge()
        {
            if (bridge != null) return;

            var existing = GameObject.Find(BridgeObjectName);
            if (existing != null)
            {
                bridge = existing.GetComponent<MobileBridge>() ?? existing.AddComponent<MobileBridge>();
                return;
            }

            var go = new GameObject(BridgeObjectName);
            RunLifecycle.MarkPersistent(go);
            bridge = go.AddComponent<MobileBridge>();
        }

        public static void NotifyTouchSeen()
        {
            if (touchDetected) return;

            touchDetected = true;
            TouchModeChanged?.Invoke();
        }

        internal static void SetMobileWebInternal(bool isMobile)
        {
            if (mobileWebFlag == isMobile) return;

            mobileWebFlag = isMobile;
            if (isMobile) TouchModeChanged?.Invoke();
        }

        internal static void SetWebSafeInsetsInternal(float left, float right, float top, float bottom)
        {
            webSafeInsets = new Vector4(
                Mathf.Max(0f, left),
                Mathf.Max(0f, right),
                Mathf.Max(0f, top),
                Mathf.Max(0f, bottom));
        }

        internal static void NotifyAudioGestureInternal(bool forceNotify = false)
        {
            if (audioUnlocked && !forceNotify) return;

            audioUnlocked = true;
            AudioUnlocked?.Invoke();
        }
    }

    /// <summary>
    /// 挂在根级 [MobileBridge] 上的常驻生命周期与 WebGL JS 通信接收器。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MobileBridge : MonoBehaviour
    {
        private void Update()
        {
            if (Input.touchCount > 0)
            {
                MobilePlatform.NotifyTouchSeen();
                MobilePlatform.NotifyAudioGestureInternal();
            }
            else if (!MobilePlatform.HasUserGestureUnlockedAudio &&
                     (Input.GetMouseButtonDown(0) || Input.anyKeyDown))
            {
                MobilePlatform.NotifyAudioGestureInternal();
            }
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus) TryAutoPauseGameplay();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus && MobilePlatform.IsMobileRuntime)
            {
                TryAutoPauseGameplay();
            }
        }

        /// <summary>WebGL JS 回调：标记当前为手机端浏览器（"1" / "true"）。</summary>
        public void SetMobileWeb(string flag)
        {
            bool on = flag == "1" || string.Equals(flag, "true", StringComparison.OrdinalIgnoreCase);
            MobilePlatform.SetMobileWebInternal(on);
        }

        /// <summary>WebGL JS 回调：传入 CSS safe-area-inset 像素值 "left,right,top,bottom"。</summary>
        public void SetSafeAreaInsets(string csv)
        {
            if (string.IsNullOrEmpty(csv)) return;

            var parts = csv.Split(',');
            if (parts.Length < 4) return;

            float Parse(string s) =>
                float.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : 0f;

            MobilePlatform.SetWebSafeInsetsInternal(
                Parse(parts[0]), Parse(parts[1]), Parse(parts[2]), Parse(parts[3]));
        }

        /// <summary>WebGL JS 回调：页面切后台（visibilitychange: hidden）时自动暂停局内战斗。</summary>
        public void OnBrowserHidden(string _)
        {
            TryAutoPauseGameplay();
        }

        /// <summary>WebGL JS 回调：用户交互并恢复 AudioContext 后解锁/补播音频。</summary>
        public void OnUserGestureUnlockAudio(string _)
        {
            MobilePlatform.NotifyAudioGestureInternal(forceNotify: true);
        }

        /// <summary>WebGL JS 回调：回传原生昵称输入框结果（"ok:昵称" 或 "cancel"）。</summary>
        public void OnWebNamePromptResult(string payload)
        {
            LeaderboardClient.HandleWebNamePromptResult(payload);
        }

        private static void TryAutoPauseGameplay()
        {
            if (GameBootstrap.IsRestarting) return;
            if (GameMenu.IsTitleOpen || EndOverlay.IsShowing) return;
            if (UiModalStack.IsAnyOpen || GamePause.IsPaused) return;

            HudButtons.RequestPause();
        }
    }
}
