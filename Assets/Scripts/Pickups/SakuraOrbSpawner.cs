using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 樱花球刷新器：只在樱花大道生成，约每分钟 4 个，落在樱花树附近。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SakuraOrbSpawner : MonoBehaviour
    {
        private const string MapId = "sakura_avenue";
        private const float Interval = 15f;      // 60s / 4 = 15s 一个

        private float nextAt;
        private string mapId;

        private void Update()
        {
            if (GameBootstrap.IsRestarting) return;

            var player = PlayerController.Instance;
            if (player == null || !player.IsAlive) return;

            var mgr = MapManager.Instance;

            if (mgr == null || mgr.CurrentMap == null) return;

            if (mgr.CurrentMapId != MapId)
            {
                mapId = mgr.CurrentMapId;
                nextAt = Time.time + 3f;
                return;
            }

            if (mapId != MapId)
            {
                mapId = MapId;
                nextAt = Time.time + 3f;
                return;
            }

            if (Time.time < nextAt) return;

            nextAt = Time.time + Interval;

            SakuraOrb.Spawn(PickSpot(mgr.CurrentMap));
        }

        /// <summary>优先落在樱花树下的随机位置。</summary>
        private static Vector2 PickSpot(MapData map)
        {
            var trees = map.treeZones;
            var player = PlayerController.Instance;

            if (trees != null && trees.Length > 0)
            {
                for (int tries = 0; tries < 8; tries++)
                {
                    var t = trees[Random.Range(0, trees.Length)];

                    Vector2 at = new Vector2(
                        t.x + Random.Range(-t.w * 0.35f, t.w * 0.35f),
                        t.y + Random.Range(-t.h * 0.35f, t.h * 0.35f));

                    if (player != null && (player.Position - at).sqrMagnitude < 9f) continue;

                    if (!MapManager.IsReachable(at, 0.32f)) continue;

                    return at;
                }
            }

            // 兜底：玩家附近可行走随机点
            Vector2 basePos = player != null ? player.Position : Vector2.zero;
            for (int tries = 0; tries < 8; tries++)
            {
                float ang = Random.Range(0f, Mathf.PI * 2f);
                Vector2 pt = basePos + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * Random.Range(4f, 8f);
                if (MapManager.IsReachable(pt, 0.32f)) return pt;
            }

            return basePos;
        }
    }
}
