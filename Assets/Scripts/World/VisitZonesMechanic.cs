using System;
using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 通用「踩遍/穿过全部区域 → 提前召 BOSS」地图机制（合并原 TablePlateMechanic 与 SakuraTreeMechanic）。
    /// 每张地图通过 ZoneSpec 声明区域数据源、进度播报与 BOSS 触发文案。
    /// </summary>
    [DefaultExecutionOrder(1500)]
    public sealed class VisitZonesMechanic : MonoBehaviour
    {
        private sealed class ZoneSpec
        {
            public string MapId;
            public Func<MapData, TableZone[]> GetZones;
            public string ProgressFormat;
            public string CompleteToast;
            public Vector2 BossSpawnOffset;
            public float ProgressRingRadius;
            public Color ProgressRingColor;
            public Color ProgressRingInnerColor;
            public float ProgressRingDuration;
            public float BossRingRadius;
            public Color BossRingColor;
        }

        private static readonly ZoneSpec[] Specs =
        {
            new ZoneSpec
            {
                MapId = "canteen",
                GetZones = data => data?.tableZones,
                ProgressFormat = "你已经踩了 {0}/{1} 个餐桌",
                CompleteToast = "boss已被激怒，提前刷出！",
                BossSpawnOffset = new Vector2(0f, 5.5f),
                ProgressRingRadius = 1.2f,
                ProgressRingColor = new Color(1f, 0.85f, 0.35f),
                ProgressRingInnerColor = new Color(1f, 1f, 0.8f),
                ProgressRingDuration = 0.4f,
                BossRingRadius = 3.0f,
                BossRingColor = new Color(1f, 0.4f, 0.3f),
            },
            new ZoneSpec
            {
                MapId = "sakura_avenue",
                GetZones = data => data?.treeZones,
                ProgressFormat = "已穿过 {0}/{1} 个樱花树",
                CompleteToast = "岁月如流，转眼到了期中",
                BossSpawnOffset = new Vector2(0f, 5f),
                ProgressRingRadius = 1.4f,
                ProgressRingColor = new Color(1f, 0.85f, 0.4f),
                ProgressRingInnerColor = new Color(1f, 1f, 0.85f),
                ProgressRingDuration = 0.45f,
                BossRingRadius = 3.4f,
                BossRingColor = new Color(1f, 0.5f, 0.35f),
            },
        };

        private static VisitZonesMechanic instance;

        private static readonly List<TableZone> zones = new List<TableZone>(16);
        private static readonly List<bool> visited = new List<bool>(16);

        private static ZoneSpec activeSpec;
        private static int visitedCount;

        private PlayerController player;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetStatic()
        {
            zones.Clear();
            visited.Clear();
            activeSpec = null;
            visitedCount = 0;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void BindLifecycle()
        {
            RunLifecycle.RegisterReset(ResetStatic);
        }

        public static void Build(MapData mapData)
        {
            RunLifecycle.EnsureRunScoped(ref instance, "[VisitZonesMechanic]");

            zones.Clear();
            visited.Clear();
            visitedCount = 0;
            activeSpec = FindSpec(mapData != null ? mapData.id : null);

            if (activeSpec == null || mapData == null) return;

            var data = activeSpec.GetZones(mapData);
            if (data == null) return;

            for (int i = 0; i < data.Length; i++)
            {
                if (data[i] == null) continue;
                zones.Add(data[i]);
                visited.Add(false);
            }
        }

        private static ZoneSpec FindSpec(string mapId)
        {
            if (string.IsNullOrEmpty(mapId)) return null;

            for (int i = 0; i < Specs.Length; i++)
            {
                if (Specs[i].MapId == mapId) return Specs[i];
            }

            return null;
        }

        private void Awake()
        {
            instance = this;
        }

        private void OnDestroy()
        {
            ResetStatic();
            if (instance == this) instance = null;
        }

        private void Update()
        {
            if (activeSpec == null || zones.Count == 0) return;

            var mgr = MapManager.Instance;
            if (mgr == null || mgr.CurrentMapId != activeSpec.MapId) return;
            if (RunDirector.IsEndlessMode || RunProgress.IsDefeated(activeSpec.MapId) || RunDirector.HasAnyAliveBoss()) return;

            if (player == null) player = PlayerController.Instance;
            if (player == null || !player.IsAlive) return;

            Vector2 p = player.Position;

            for (int i = 0; i < zones.Count; i++)
            {
                if (visited[i]) continue;
                if (!zones[i].Contains(p)) continue;

                visited[i] = true;
                visitedCount++;

                if (visitedCount >= zones.Count)
                {
                    Vector2 desired = p + activeSpec.BossSpawnOffset;
                    var data = mgr.CurrentMap;
                    Vector2 spawnPos = data != null && !MapCollision.IsReachable(desired, 0.6f, true)
                        ? MapCollision.FindNearestReachable(desired, 0.6f, p, data.SpawnPoint, true, data, avoidWater: true)
                        : desired;

                    RunDirector.SummonBossFromMechanic(
                        activeSpec.MapId,
                        spawnPos,
                        activeSpec.CompleteToast,
                        activeSpec.BossRingColor,
                        activeSpec.BossRingRadius);
                }
                else
                {
                    ToastOverlay.Show(
                        string.Format(activeSpec.ProgressFormat, visitedCount, zones.Count),
                        2.2f);

                    FxKit.Ring(
                        p,
                        activeSpec.ProgressRingRadius,
                        activeSpec.ProgressRingColor,
                        activeSpec.ProgressRingInnerColor,
                        activeSpec.ProgressRingDuration);
                }
            }
        }
    }
}
