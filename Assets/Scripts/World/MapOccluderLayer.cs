using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 遮挡层：树冠在背景图上切出来的透明贴图，盖在角色上方。
    /// 玩家或敌人走到树冠底下时，把它淡到 30% 左右，既保留"被树遮住"的层次，
    /// 又能看清自己在哪。走开后再淡回来。
    ///
    /// 判定用矩形（树冠包围盒），因为树冠本身就是一团，矩形够用且零开销。
    /// </summary>
    [DefaultExecutionOrder(1100)]
    public sealed class MapOccluderLayer : MonoBehaviour
    {
        private const float FadedAlpha = 0.30f;
        private const float FadeSpeed = 4.5f;

        private SpriteRenderer sr;
        private Rect area;
        private float alpha = 1f;

        public static MapOccluderLayer Create(Transform parent, MapOccluder data)
        {
            if (data == null || string.IsNullOrEmpty(data.sprite)) return null;

            var go = new GameObject("Occluder");

            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(data.x, data.y, 0f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = SpriteLoader.Load(data.sprite, 32f);
            sr.color = Color.white;
            sr.sortingOrder = 3000;

            if (sr.sprite == null)
            {
                Object.Destroy(go);
                return null;
            }

            // 贴图按数据里的 w/h 缩放：裁出来的图是原分辨率，直接用会铺满屏
            FitToData(go.transform, sr, data);

            var layer = go.AddComponent<MapOccluderLayer>();
            layer.sr = sr;
            layer.area = data.ToRect();

            return layer;
        }

        /// <summary>把遮挡贴图缩放到数据矩形大小。</summary>
        private static void FitToData(Transform tr, SpriteRenderer sr, MapOccluder data)
        {
            if (sr == null || sr.sprite == null) return;

            var size = sr.sprite.bounds.size;

            if (size.x <= 0.0001f || size.y <= 0.0001f) return;

            float sx = Mathf.Abs(data.w) / size.x;
            float sy = Mathf.Abs(data.h) / size.y;

            tr.localScale = new Vector3(sx, sy, 1f);
        }

        private void LateUpdate()
        {
            if (sr == null) return;

            float target = HasActorInside() ? FadedAlpha : 1f;

            alpha = Mathf.MoveTowards(alpha, target, FadeSpeed * Time.deltaTime);

            var c = sr.color;
            c.a = alpha;
            sr.color = c;
        }

        private bool HasActorInside()
        {
            var player = PlayerController.Instance;

            if (player != null && area.Contains(player.Position)) return true;

            var enemies = EnemyAI.Active;

            for (int i = 0; i < enemies.Count; i++)
            {
                var e = enemies[i];

                if (e == null || !e.IsAlive) continue;

                if (area.Contains(e.Position)) return true;
            }

            return false;
        }
    }
}
