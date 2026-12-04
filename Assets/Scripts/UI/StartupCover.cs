using UnityEngine;
using UnityEngine.UI;

namespace Campus
{
    /// <summary>
    /// 开局遮挡：游戏世界构建需要几帧，这段时间先盖一层纯黑，
    /// 等主菜单准备好再淡出，避免"先闪一下地图再出现主页"。
    /// </summary>
    public sealed class StartupCover : MonoBehaviour
    {
        private Image cover;
        private float life;
        private float age;
        private bool fading;

        public static StartupCover Show(Transform parent)
        {
            var go = new GameObject("[StartupCover]");
            go.transform.SetParent(parent, false);

            var cover = go.AddComponent<StartupCover>();
            cover.Build();

            return cover;
        }

        private void Build()
        {
            var canvasGo = new GameObject("Canvas");
            canvasGo.transform.SetParent(transform, false);

            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 900;         // 压在菜单(300)和 HUD 之上

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);

            var go = new GameObject("Black");
            go.transform.SetParent(canvasGo.transform, false);

            cover = go.AddComponent<Image>();
            cover.color = Color.black;
            cover.raycastTarget = false;

            var rt = cover.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        /// <summary>开始淡出（菜单已经建好时调用）。</summary>
        public void FadeOut(float duration = 0.45f)
        {
            fading = true;
            life = Mathf.Max(0.05f, duration);
            age = 0f;
        }

        private void Update()
        {
            if (!fading || cover == null) return;

            age += Time.unscaledDeltaTime;

            float t = Mathf.Clamp01(age / life);

            var c = cover.color;
            c.a = 1f - t;
            cover.color = c;

            if (t >= 1f) Destroy(gameObject);
        }
    }
}
