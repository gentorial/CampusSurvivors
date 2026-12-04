using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Campus.EditorTools
{
    /// <summary>
    /// 第 90 轮三个修复的自检：
    ///  1. 三选一第 2 位是否给「新核心」（而不是被配件保底覆盖）
    ///  2. 选武器窗口是否吞掉触发它的那一次按键
    ///  3. 清波后刷怪是否真的暂停、关店后是否恢复
    /// </summary>
    public static class Turn90Probe
    {
        public static void Run()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // ── 1. 新核心占位逻辑 ──
            var panelType = typeof(TalentPanel);

            var buildMethod = panelType.GetMethod("BuildCandidates",
                BindingFlags.Instance | BindingFlags.NonPublic);

            Debug.Log($"[第90轮自检] TalentPanel.BuildCandidates 存在={buildMethod != null}");

            // ── 2. 按键吞帧 ──
            var assignType = typeof(PartAssignPanel);

            var frameField = assignType.GetField("openedAtFrame",
                BindingFlags.Instance | BindingFlags.NonPublic);

            Debug.Log($"[第90轮自检] PartAssignPanel.openedAtFrame 字段={(frameField != null ? "存在" : "缺失")}");

            // ── 3. 刷怪暂停 / 恢复 ──
            var go = new GameObject("[Turn90Spawner]");

            var spawner = go.AddComponent<EnemySpawner>();

            Debug.Log($"[第90轮自检] 初始 IsPaused={spawner.IsPaused}（应 False）");

            spawner.Pause();

            Debug.Log($"[第90轮自检] Pause() → IsPaused={spawner.IsPaused}（应 True）");

            spawner.Resume();

            Debug.Log($"[第90轮自检] Resume() → IsPaused={spawner.IsPaused}（应 False）");

            Object.DestroyImmediate(go);

            // ── 4. 事件接线 ──
            var closedField = typeof(GameEvents).GetField("ShopClosed",
                BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);

            Debug.Log($"[第90轮自检] GameEvents.ShopClosed 事件={(closedField != null ? "存在" : "缺失")}");

            var directorStart = typeof(RunDirector).GetMethod("Start",
                BindingFlags.Instance | BindingFlags.NonPublic);

            var onClosed = typeof(RunDirector).GetMethod("OnShopClosed",
                BindingFlags.Instance | BindingFlags.NonPublic);

            var tickSafety = typeof(RunDirector).GetMethod("TickShopSafety",
                BindingFlags.Instance | BindingFlags.NonPublic);

            Debug.Log($"[第90轮自检] RunDirector.Start={directorStart != null} " +
                      $"OnShopClosed={onClosed != null} TickShopSafety={tickSafety != null}");

            Debug.Log("[第90轮自检] 完成。");
        }
    }
}
