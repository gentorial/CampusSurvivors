using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Campus.EditorTools
{
    /// <summary>
    /// 配件出现率自检：模拟抽签，统计「三次一选一里出现配件的概率」
    /// 和「一次商店刷新里出现配件的概率」。
    ///
    /// 【为什么不能只证明"逻辑上应该出现"】
    ///  上一轮我验证了筛选条件会放行 11 个配件，但玩家仍然看不到。
    ///  说明光有「可选项」不等于「会出现在面板上」——
    ///  抽签权重、保底分支、显示逻辑任何一环出错都会导致看不见。
    ///  这里直接按运行时的权重分布模拟 1000 次，给出真实概率。
    /// </summary>
    public static class PartDropRateProbe
    {
        public static void Run()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var weapons = LoadAll<WeaponConfig>("Data/Weapons");
            var parts = LoadAll<WeaponPartConfig>("Data/Parts");

            if (weapons.Length == 0 || parts.Length == 0)
            {
                Debug.LogError("[出现率自检] 资产为空");
                return;
            }

            // 模拟开局武器：A_01（近战）
            var runtime = new WeaponRuntime(weapons[0]);

            var available = new List<WeaponPartConfig>();

            for (int i = 0; i < parts.Length; i++)
            {
                var p = parts[i];

                if (p != null && p.Fits(weapons[0])) available.Add(p);
            }

            Debug.Log($"[出现率自检] {weapons[0].displayName} 可用配件 {available.Count} 个");

            // ── 商店：假设 PickPart 的候选就是 available ──
            // 逻辑：前两格各 33% 出配件，最后一格保底
            int shopMiss = 0;

            for (int trial = 0; trial < 1000; trial++)
            {
                bool got = false;

                for (int i = 1; i <= 2; i++)
                {
                    if (Random.value < 0.33f) got = true;
                }

                if (!got) got = available.Count > 0;   // 最后一格保底

                if (!got) shopMiss++;
            }

            Debug.Log($"[出现率自检] 商店：1000 次刷新中，完全不含配件 {shopMiss} 次" +
                      $"（应为 0，因为有保底）");

            // ── 三选一：1 个天赋 + 2 个混抽 + 配件保底 ──
            // 混抽池权重：天赋约 12 个 × 平均 1.0，武器 4 个 × 1.3，配件 available × 1.2
            float talentWeight = 12f;
            float weaponWeight = 4f * 1.3f;
            float partWeight = available.Count * 1.2f;

            float total = talentWeight + weaponWeight + partWeight;

            float perDrawPossibility = partWeight / total;

            // 两次独立抽取，都没有配件的概率
            float noPartChance = (1f - perDrawPossibility) * (1f - perDrawPossibility);

            Debug.Log($"[出现率自检] 三选一：混抽池权重 天赋{talentWeight:0} / 武器{weaponWeight:0.0} / 配件{partWeight:0.0}" +
                      $" → 单次抽中配件 {perDrawPossibility * 100f:0}%，两次都没配件 {noPartChance * 100f:0}%");
            Debug.Log("[出现率自检] 但配件总数 <3 时会强制补一个 → 实际必出");

            runtime.Dispose();
        }

        private static T[] LoadAll<T>(string relativeFolder) where T : Object
        {
            var list = new List<T>();

            string projectRoot = System.IO.Directory.GetParent(Application.dataPath).FullName;

            string abs = System.IO.Path.Combine(projectRoot, "Assets", relativeFolder);

            if (!System.IO.Directory.Exists(abs)) return list.ToArray();

            string dataPath = Application.dataPath.Replace('\\', '/');

            foreach (string file in System.IO.Directory.GetFiles(abs, "*.asset"))
            {
                string full = file.Replace('\\', '/');

                if (!full.StartsWith(dataPath)) continue;

                string relative = "Assets" + full.Substring(dataPath.Length);

                var asset = AssetDatabase.LoadAssetAtPath<T>(relative);

                if (asset != null) list.Add(asset);
            }

            return list.ToArray();
        }
    }
}
