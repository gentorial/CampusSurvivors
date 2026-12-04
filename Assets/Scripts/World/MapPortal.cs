using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 单个传送门。
    ///
    /// 平时由 MapManager 按 JSON 在运行时生成并调用 Init，
    /// 不需要在场景/预制体里手动摆。
    /// target / spawnAt 保持 public，方便以后在 Inspector 里手工重绑。
    ///
    /// 【坐标约定】
    ///  target  = 目标地图 id（对应 Resources/Maps/&lt;id&gt;.json）
    ///  spawnAt = 到达目标地图后的落点，已经是目标地图的世界坐标
    ///  area    = 本传送门的触发矩形（世界坐标）
    ///
    /// 【为什么实际检测在 MapManager 里】
    ///  本工程的玩家是纯 Transform 移动，没有 Collider2D / Rigidbody2D，
    ///  OnTriggerEnter2D 正常不会触发。这里保留触发器入口兼容以后加碰撞体的情况，
    ///  真正稳定的检测是 MapManager.Update 里按「玩家中心点是否在 rect 内」判定。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MapPortal : MonoBehaviour
    {
        [Tooltip("目标地图 id")]
        public string target;

        [Tooltip("到达目标地图后的落点（目标地图世界坐标）")]
        public Vector2 spawnAt;

        [Tooltip("传送门名称（提示文字/调试用）")]
        public string label;

        /// <summary>触发区域（世界坐标）。由 MapManager 按 JSON 的 rect 写入</summary>
        [HideInInspector]
        public Rect area;

        public string Label => label;

        /// <summary>初始化（运行时生成时调用）</summary>
        public void Init(string targetMapId, Vector2 targetSpawn, string portalLabel, Rect triggerArea)
        {
            target = targetMapId;
            spawnAt = targetSpawn;
            label = portalLabel;
            area = triggerArea;
        }

        /// <summary>某个世界坐标是否落在触发区域内</summary>
        public bool Contains(Vector2 worldPosition)
        {
            return area.width > 0f && area.height > 0f && area.Contains(worldPosition);
        }

        /// <summary>
        /// 物理触发器入口。
        /// 玩家没有 Collider2D 时不会触发；真正检测见 MapManager.Update。
        /// </summary>
        private bool blockedByProgress;

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other == null) return;

            var player = other.GetComponentInParent<PlayerController>();

            if (player == null) return;

            if (MapManager.Instance != null)
            {
                if (!RunProgress.CanEnter(target))
                {
                    MapManager.Instance.ShowToast("先击败当前地图的 BOSS，才能进入更高难度的区域", 2.5f);
                    return;
                }

                MapManager.Instance.TryWarp(this);
            }
        }

        /// <summary>Scene 视图里画出触发区域，方便核对 JSON 坐标</summary>
        private void OnDrawGizmos()
        {
            if (area.width <= 0f || area.height <= 0f) return;

            Gizmos.color = new Color(0.35f, 0.9f, 1f, 0.7f);
            Gizmos.DrawWireCube(
                new Vector3(area.center.x, area.center.y, 0f),
                new Vector3(area.width, area.height, 0.05f));
        }
    }
}
