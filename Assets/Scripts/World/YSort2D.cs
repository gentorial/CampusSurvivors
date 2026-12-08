using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 2.5D 表现层的两块地基：Y 排序 + 贴地阴影。
    ///
    /// 【Y 排序】
    ///   斜俯视画面里，"谁挡谁"不取决于离相机多远，而取决于谁在画面更下方。
    ///   把 sortingOrder 写成 1000 - y * 16：y 越小（越靠下）order 越大，
    ///   后画、盖住上方的东西。1 米 ≈ 16 个 order，32 米的地图刚好用满 ±256。
    ///
    /// 【为什么乘 16 而不是乘 100】
    ///   一个角色大约 0.8 米高，跨 16 个 order 已经足够细分；
    ///   乘太大容易和别的层级（特效/UI）撞上。
    /// </summary>
    /// <summary>标记子特效 SpriteRenderer 跳过 YSort2D 排序覆写（保留自身固定 sortingOrder）。</summary>
    public sealed class YSortIgnore : MonoBehaviour { }

    public sealed class YSort2D : MonoBehaviour
    {
        private const int BaseOrder = 1000;

        private const float OrderPerMeter = 16f;

        private static readonly List<YSort2D> all = new List<YSort2D>(512);

        [Tooltip("层级偏移：数值大的画在上面（玩家 4 / 掉落 2 / 敌人 0）")]
        public int bias;

        private SpriteRenderer[] renderers;
        private int lastChildCount = -1;

        private void OnEnable()
        {
            all.Add(this);

            CollectRenderers();
        }

        private void CollectRenderers()
        {
            var allSr = GetComponentsInChildren<SpriteRenderer>(true);
            int keep = 0;
            for (int i = 0; i < allSr.Length; i++)
            {
                if (allSr[i] != null && allSr[i].GetComponent<YSortIgnore>() == null) keep++;
            }

            if (keep == allSr.Length)
            {
                renderers = allSr;
            }
            else
            {
                renderers = new SpriteRenderer[keep];
                int idx = 0;
                for (int i = 0; i < allSr.Length; i++)
                {
                    if (allSr[i] != null && allSr[i].GetComponent<YSortIgnore>() == null)
                    {
                        renderers[idx++] = allSr[i];
                    }
                }
            }

            lastChildCount = transform.childCount;
        }

        private void OnDisable()
        {
            all.Remove(this);
        }

        private void LateUpdate()
        {
            if (renderers == null || renderers.Length == 0 || transform.childCount != lastChildCount)
            {
                CollectRenderers();
            }

            int order = BaseOrder + bias - Mathf.RoundToInt(transform.position.y * OrderPerMeter);

            for (int i = 0; i < renderers.Length; i++)
            {
                var sr = renderers[i];

                if (sr == null) continue;

                // 阴影永远比本体低一层，不然会盖住脚
                // 阴影压在本体下面两档，但比地面高，避免和大体型敌人的身体抢层级
                sr.sortingOrder = (sr.gameObject.name == "Shadow" || sr.gameObject.name == "Hair")
                    ? order - 2 : order;
            }
        }

        /// <summary>
        /// 幂等挂载：同一个物体重复调用不会叠加组件/阴影。
        /// </summary>
        public static void Ensure(GameObject go, int bias, float radius, bool withShadow)
        {
            if (go == null) return;

            var ys = go.GetComponent<YSort2D>();

            if (ys == null) ys = go.AddComponent<YSort2D>();

            if (bias > ys.bias) ys.bias = bias;

            // 强制下一帧重新收集子渲染器（新挂的 Body/Hair 才会被排进去）
            ys.renderers = null;

            if (withShadow && go.transform.Find("Shadow") == null)
            {
                CreateShadow(go.transform, radius);
            }
        }

        private static void CreateShadow(Transform parent, float radius)
        {
            var sr = SpriteFactory.CreateVisual(
                "Shadow", parent, SpriteFactory.Circle, new Color(0f, 0f, 0f, 0.26f), 0);

            if (sr == null) return;

            // 贴地：略往脚后方压，读感更接近斜俯视
            sr.transform.localPosition = new Vector3(0f, -radius * 0.62f, 0f);

            // 压成"扁椭圆"并且比本体更宽：
            // 大体型敌人的身体会把正下方的圆盖住，椭圆的两端露出来才看得出贴地
            sr.transform.localScale = new Vector3(radius * 2.7f, radius * 1.15f, 1f);
        }
    }
}
