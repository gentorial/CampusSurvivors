using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 局内屏幕上方 OnGUI 轻量提示横幅（独立于 MapManager，随单局生命周期回收）。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ToastOverlay : MonoBehaviour
    {
        private static ToastOverlay instance;

        private string toastText;
        private float toastUntil;
        private float toastSize = 34f;
        private bool toastBold;
        private GUIStyle toastStyle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetStatic()
        {
            if (instance != null)
            {
                instance.toastText = null;
                instance.toastUntil = 0f;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void BindLifecycle()
        {
            RunLifecycle.RegisterReset(ResetStatic);
        }

        public static void Show(string message, float duration = 2.6f, float size = 34f)
        {
            if (string.IsNullOrEmpty(message)) return;

            var overlay = RunLifecycle.EnsureRunScoped(ref instance, "[ToastOverlay]");
            overlay.toastText = message;
            overlay.toastUntil = Time.time + Mathf.Max(0.1f, duration);
            overlay.toastSize = Mathf.Max(16f, size);
            overlay.toastBold = size >= 40f;
        }

        public static void Clear() => ResetStatic();

        private void Awake()
        {
            instance = this;
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        private void OnGUI()
        {
            if (string.IsNullOrEmpty(toastText) || Time.time >= toastUntil) return;

            if (toastStyle == null)
            {
                toastStyle = new GUIStyle(GUI.skin.label)
                {
                    font = UiFonts.Default,
                    alignment = TextAnchor.MiddleCenter,
                    fontStyle = FontStyle.Bold,
                };

                toastStyle.normal.textColor = Color.white;
            }
            else if (toastStyle.font == null)
            {
                toastStyle.font = UiFonts.Default;
            }

            toastStyle.fontSize = Mathf.Max(
                14, Mathf.RoundToInt(Screen.height * 0.035f * (toastSize / 34f)));

            // BOSS 提示往上一点、给足高度，不和计数提示挤在一起
            float top = toastBold ? 0.30f : 0.18f;
            var rect = new Rect(0f, Screen.height * top, Screen.width, toastStyle.fontSize * 1.8f);

            var oldColor = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.85f);
            GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), toastText, toastStyle);
            GUI.color = oldColor;

            GUI.Label(rect, toastText, toastStyle);
        }
    }
}
