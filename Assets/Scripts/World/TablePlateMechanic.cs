using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 食堂专属机制：踩餐桌。
    ///
    ///  · 每踩上一张没踩过的桌子 → 左上角提示「你已经踩了 i/8 个餐桌」
    ///  · 8 张全部踩过 → 提示「boss已被激怒，提前刷出！」，并立刻在玩家附近刷一只 BOSS
    ///
    /// 判定用的是玩家脚下的**椭圆/矩形**区域（来自地图 JSON 的 tableZones），
    /// 不是碰撞体，所以桌子本身仍然可以站上去。
    /// </summary>
    [DefaultExecutionOrder(1500)]
    public sealed class TablePlateMechanic : MonoBehaviour
    {
        /// <summary>需要踩的桌子总数。</summary>
        public const int Required = 8;

        private const string BossId = "Enemy_D_BOSS_001";

        private static TablePlateMechanic instance;

        private static readonly List<TableZone> zones = new List<TableZone>(16);
        private static readonly List<bool> stepped = new List<bool>(16);

        private static int steppedCount;

        private PlayerController player;

        public static void Build(TableZone[] data)
        {
            EnsureInstance();

            zones.Clear();
            stepped.Clear();
            steppedCount = 0;

            if (data != null)
            {
                for (int i = 0; i < data.Length; i++)
                {
                    if (data[i] == null) continue;

                    zones.Add(data[i]);
                    stepped.Add(false);
                }
            }

            if (zones.Count > 0)
            {
            }
        }

        private static void EnsureInstance()
        {
            if (instance != null) return;

            var go = new GameObject("[TablePlateMechanic]");
            RunLifecycle.AttachRunScoped(go);
            instance = go.AddComponent<TablePlateMechanic>();
        }

        private void Awake()
        {
            instance = this;
        }

        private void OnDestroy()
        {
            zones.Clear();
            stepped.Clear();
            if (instance == this) instance = null;
        }

        private void Update()
        {
            if (zones.Count == 0) return;

            var mgr = MapManager.Instance;
            if (mgr == null || mgr.CurrentMapId != "canteen") return;

            if (player == null) player = PlayerController.Instance;

            if (player == null || !player.IsAlive) return;

            Vector2 p = player.Position;

            for (int i = 0; i < zones.Count; i++)
            {
                if (stepped[i]) continue;

                if (!zones[i].Contains(p)) continue;

                stepped[i] = true;
                steppedCount++;

                if (steppedCount >= zones.Count)
                {
                    Announce();
                }
                else
                {
                    MapManager.Instance?.ShowToast(
                        $"你已经踩了 {steppedCount}/{zones.Count} 个餐桌", 2.2f);

                    FxKit.Ring(p, 1.2f, new Color(1f, 0.85f, 0.35f), new Color(1f, 1f, 0.8f), 0.4f);
                }
            }
        }

        /// <summary>全部踩完：提示 + 提前刷 BOSS。</summary>
        private void Announce()
        {
            if (RunDirector.HasAnyAliveBoss() || RunProgress.IsDefeated("canteen")) return;

            MapManager.Instance?.ShowToast("boss已被激怒，提前刷出！", 4f);

            var spawner = EnemySpawner.Instance;

            if (spawner == null || player == null) return;

            Vector2 at = player.Position + new Vector2(0f, 5.5f);

            if (spawner.SpawnById(BossId, at))
            {
                RunDirector.BossSummonedByMechanic = true;
                MapManager.BossFightActive = true;
                MapManager.Instance?.RefreshPortalLocks();

                FxKit.Ring(at, 3f, new Color(1f, 0.4f, 0.3f), new Color(1f, 0.9f, 0.6f), 0.8f);
            }
            else
            {
                Debug.LogWarning("[食堂] BOSS 生成失败：" + BossId);
            }
        }
    }
}
