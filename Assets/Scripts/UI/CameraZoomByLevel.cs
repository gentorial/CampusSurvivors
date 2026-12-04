using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 相机远近随等级推进：1 级时视野 = 基础 80%，满级（默认 20 级）= 基础 140%。
    /// 只改 orthographicSize，不影响跟随/边界夹取逻辑。
    /// </summary>
    [DefaultExecutionOrder(1200)]
    public sealed class CameraZoomByLevel : MonoBehaviour
    {
        private const float MinScale = 0.8f;
        private const float MaxScale = 1.4f;
        private const int MaxLevel = 15;   // 15 级后视野不再变

        private Camera cam;
        private float baseSize;

        public static void Attach(Camera camera, float baseCameraSize)
        {
            if (camera == null) return;

            var zoom = camera.gameObject.GetComponent<CameraZoomByLevel>();

            if (zoom == null) zoom = camera.gameObject.AddComponent<CameraZoomByLevel>();

            zoom.cam = camera;
            zoom.baseSize = baseCameraSize;
        }

        private void Update()
        {
            if (cam == null)
            {
                cam = Camera.main;
                if (cam == null) return;
            }

            var player = PlayerController.Instance;

            if (player == null) return;

            int level = Mathf.Max(1, player.Level);

            // 等级 → 视野倍率（1 级 80%，满级 140%，满级后不再涨）
            float t = Mathf.Clamp01((level - 1) / (float)Mathf.Max(1, MaxLevel - 1));
            float target = baseSize * Mathf.Lerp(MinScale, MaxScale, t);

            var mgr = MapManager.Instance;

            if (mgr != null && mgr.CurrentMap != null)
            {
                // 视野不要被地图尺寸卡死在比基础视野还小
                float maxFit = Mathf.Max(baseSize, Mathf.Min(mgr.CurrentMap.WidthMeters,
                    mgr.CurrentMap.HeightMeters) * 0.5f);

                target = Mathf.Min(target, maxFit);
            }

            // 每帧平滑逼近：之前只在"等级变化的那一帧"插值一次，
            // 结果永远只走了 35%，看起来就是"到某个等级后视野不再变化"。
            float k = 1f - Mathf.Exp(-4.5f * Time.deltaTime);

            cam.orthographicSize = Mathf.Lerp(cam.orthographicSize, target, k);
        }
    }
}
