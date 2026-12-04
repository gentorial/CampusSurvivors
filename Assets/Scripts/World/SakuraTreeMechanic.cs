using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 樱花大道专属：穿过 8 棵樱花树。
    /// 每穿过一棵 → 提示「已穿过 i/8 个樱花树」；
    /// 8 棵全过 → 「岁月如流，转眼到了期中」，并提前刷出期中考试 BOSS。
    /// </summary>
    [DefaultExecutionOrder(1500)]
    public sealed class SakuraTreeMechanic : MonoBehaviour
    {
        private const string BossId = "Enemy_A_BOSS_001";

        private static SakuraTreeMechanic instance;

        private static readonly List<TableZone> zones = new List<TableZone>(12);
        private static readonly List<bool> passed = new List<bool>(12);

        private PlayerController player;
        private int passedCount;

        public static void Build(TableZone[] data)
        {
            EnsureInstance();

            zones.Clear();
            passed.Clear();
            instance.passedCount = 0;

            if (data != null)
            {
                for (int i = 0; i < data.Length; i++)
                {
                    if (data[i] == null) continue;

                    zones.Add(data[i]);
                    passed.Add(false);
                }
            }

            var mgr = MapManager.Instance;

            if (mgr != null && mgr.CurrentMapId != "sakura_avenue")
            {
                zones.Clear();
                passed.Clear();
                return;
            }

            if (zones.Count > 0)
            {
            }
        }

        private static void EnsureInstance()
        {
            if (instance != null) return;

            var go = new GameObject("[SakuraTreeMechanic]");
            RunLifecycle.AttachRunScoped(go);
            instance = go.AddComponent<SakuraTreeMechanic>();
        }

        private void Awake()
        {
            instance = this;
        }

        private void OnDestroy()
        {
            zones.Clear();
            passed.Clear();
            if (instance == this) instance = null;
        }

        private void Update()
        {
            if (zones.Count == 0) return;

            var mgr = MapManager.Instance;

            if (mgr != null && mgr.CurrentMapId != "sakura_avenue") return;

            if (player == null) player = PlayerController.Instance;

            if (player == null || !player.IsAlive) return;

            Vector2 p = player.Position;

            for (int i = 0; i < zones.Count; i++)
            {
                if (passed[i]) continue;

                if (!zones[i].Contains(p)) continue;

                passed[i] = true;
                passedCount++;

                if (passedCount >= zones.Count)
                {
                    Trigger();
                }
                else
                {
                    MapManager.Instance?.ShowToast($"已穿过 {passedCount}/{zones.Count} 个樱花树", 2.2f);

                    FxKit.Ring(p, 1.4f, new Color(1f, 0.85f, 0.4f), new Color(1f, 1f, 0.85f), 0.45f);
                }
            }
        }

        private void Trigger()
        {
            if (RunDirector.HasAnyAliveBoss() || RunProgress.IsDefeated("sakura_avenue")) return;

            MapManager.Instance?.ShowToast("岁月如流，转眼到了期中", 4f);

            var spawner = EnemySpawner.Instance;

            if (spawner == null || player == null) return;

            Vector2 at = player.Position + new Vector2(0f, 5f);

            if (spawner.SpawnById(BossId, at))
            {
                RunDirector.BossSummonedByMechanic = true;
                MapManager.BossFightActive = true;
                MapManager.Instance?.RefreshPortalLocks();

                FxKit.Ring(at, 3.4f, new Color(1f, 0.5f, 0.35f), new Color(1f, 0.92f, 0.7f), 0.9f);
            }
        }
    }
}
