using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 刘海屏/圆角屏适配：把 Canvas 的根 RectTransform 收进 Screen.safeArea。
    ///
    /// 手机上顶部状态栏、底部手势条会挡住 UI，不做这个的话
    /// "返回"按钮很容易压在系统手势区里点不到。
    /// 桌面端 safeArea 等于全屏，逻辑上等于没动。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SafeAreaFitter : MonoBehaviour
    {
        private RectTransform rt;
        private Rect lastSafe;
        private Vector2Int lastScreen;

        private void Awake()
        {
            rt = GetComponent<RectTransform>();
            Apply();
        }

        private void Update()
        {
            if (rt == null) return;

            var safe = MobilePlatform.EffectiveSafeArea;

            if (safe != lastSafe ||
                lastScreen.x != Screen.width ||
                lastScreen.y != Screen.height)
            {
                Apply();
            }
        }

        private void Apply()
        {
            if (rt == null) return;

            var safe = MobilePlatform.EffectiveSafeArea;

            lastSafe = safe;
            lastScreen = new Vector2Int(Screen.width, Screen.height);

            if (Screen.width <= 0 || Screen.height <= 0) return;

            Vector2 min = safe.position;
            Vector2 max = safe.position + safe.size;

            min.x /= Screen.width;
            min.y /= Screen.height;
            max.x /= Screen.width;
            max.y /= Screen.height;

            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
