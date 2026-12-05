using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 跑图进度：打完一张图的 BOSS 才能去更高难度的图。
    ///
    /// 规则（按 tier）：
    ///   · 当前可达的最大 tier = 已通关的最大 tier + 1
    ///   · 第一张图（tier 1）永远可达
    /// </summary>
    public static class RunProgress
    {
        private static readonly HashSet<string> defeated = new HashSet<string>();

        /// <summary>本次跑图已经通关的地图 id。</summary>
        public static IReadOnlyCollection<string> Defeated => defeated;

        public static bool IsDefeated(string mapId) =>
            !string.IsNullOrEmpty(mapId) && defeated.Contains(mapId);

        /// <summary>最高已通关 tier（没通关过返回 0）。</summary>
        public static int MaxDefeatedTier
        {
            get
            {
                int max = 0;

                foreach (var id in defeated)
                {
                    int t = TierOf(id);

                    if (t > max) max = t;
                }

                return max;
            }
        }

        /// <summary>训练场调试：无视难度进度，所有门都能进。</summary>
        public static bool DebugUnlockAll;

        /// <summary>目标地图是否允许进入：tier 不能超过「已通关最高 tier + 1」。</summary>
        public static bool CanEnter(string mapId)
        {
            if (DebugUnlockAll) return true;

            if (string.IsNullOrEmpty(mapId)) return false;

            return TierOf(mapId) <= MaxDefeatedTier + 1;
        }

        public static void MarkDefeated(string mapId)
        {
            if (string.IsNullOrEmpty(mapId)) return;

            defeated.Add(mapId);

            Debug.Log($"[进度] {mapId} 已通关，当前可进入 tier ≤ {MaxDefeatedTier + 1}");
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset()
        {
            defeated.Clear();
            DebugUnlockAll = false;
        }

        /// <summary>按地图 id 前缀取难度 tier（A=1, B/C=2, D/E=3, F=4）。</summary>
        public static int TierOf(string mapId)
        {
            if (string.IsNullOrEmpty(mapId)) return 1;

            switch (mapId)
            {
                case "sakura_avenue": return 1;
                case "water_hall":
                case "guo_moruo_plaza": return 2;
                case "canteen":
                case "sports_field": return 3;
                case "ktx_lab": return 4;
                default: return 1;
            }
        }
    }
}
