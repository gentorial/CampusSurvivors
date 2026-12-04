using UnityEngine;
using UnityEngine.UI;

namespace Campus
{
    /// <summary>
    /// 全屏闪色：进球 / 受击 / 结局用，一次性淡出，不阻挡点击。
    /// </summary>
    [DefaultExecutionOrder(2000)]
    public sealed class ScreenFlash : MonoBehaviour
    {
        public static ScreenFlash Instance { get; private set; }

        private Image image;
        private float life;
        private float age;
        private Color baseColor;

        public static ScreenFlash Create(Transform parent)
        {
            if (Instance != null) return Instance;

            var go = new GameObject("[ScreenFlash]");
            go.transform.SetParent(parent, false);

            var canvasGo = new GameObject("FlashCanvas");
            canvasGo.transform.SetParent(go.transform, false);

            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 500;

            var imgGo = new GameObject("Flash");
            imgGo.transform.SetParent(canvasGo.transform, false);

            var img = imgGo.AddComponent<Image>();
            img.sprite = SpriteFactory.Square;
            img.raycastTarget = false;
            img.color = new Color(1f, 1f, 1f, 0f);

            var rt = img.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var comp = go.AddComponent<ScreenFlash>();
            comp.image = img;

            Instance = comp;

            return comp;
        }

        public void Flash(Color color, float duration = 0.2f)
        {
            if (image == null) return;

            baseColor = color;
            life = Mathf.Max(0.05f, duration);
            age = 0f;

            image.color = color;
        }

        private void Update()
        {
            if (image == null) return;
            if (image.color.a <= 0.001f) return;

            age += Time.unscaledDeltaTime;

            float k = Mathf.Clamp01(age / life);

            var c = baseColor;
            c.a = Mathf.Lerp(baseColor.a, 0f, k);
            image.color = c;
        }
    }
}
