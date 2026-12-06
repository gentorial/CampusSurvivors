using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Campus.EditorTools
{
    /// <summary>
    /// 命名体系自检：院系/核心名/分支名/机制标签/节点名，以及覆盖表回写。
    /// </summary>
    public static class NamingProbe
    {
        public static void Run()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var trees = new (string file, TalentCore core)[]
            {
                ("TalentTree_Frost", TalentCore.Frost),
                ("TalentTree_Fire", TalentCore.Fire),
                ("TalentTree_Poison", TalentCore.Poison),
                ("TalentTree_Electric", TalentCore.Electric),
            };

            int totalNodes = 0;
            int nodesWithBranch = 0;
            int branchTagCount = 0;
            int totalBranches = 0;

            foreach (var t in trees)
            {
                var cfg = AssetDatabase.LoadAssetAtPath<TalentTreeConfig>($"Assets/Data/{t.file}.asset");

                if (cfg == null)
                {
                    Debug.LogError($"[命名自检] 缺少 {t.file}");
                    continue;
                }

                totalNodes += cfg.nodes?.Length ?? 0;

                Debug.Log($"[命名自检] {cfg.FullCoreName}（{cfg.coreType}）节点={cfg.nodes?.Length ?? 0}");

                var branchLine = new System.Text.StringBuilder();

                int branchCount = cfg.BranchCount;
                totalBranches += branchCount;

                for (int b = 0; b < branchCount; b++)
                {
                    var head = FindHead(cfg, b);

                    if (head == null) continue;

                    string tag = cfg.BranchTagOf(b);

                    if (!string.IsNullOrEmpty(tag)) branchTagCount++;

                    branchLine.Append($"\n    [{b + 1}] {head.branchName} —— {tag}");
                }

                Debug.Log($"[命名自检]   分支：{branchLine}");

                if (cfg.nodes != null)
                {
                    foreach (var n in cfg.nodes)
                    {
                        if (n != null && !string.IsNullOrEmpty(n.branchName)) nodesWithBranch++;
                    }
                }
            }

            Debug.Log($"[命名自检] 节点总数={totalNodes} 有分支名={nodesWithBranch} 分支标签={branchTagCount}/{totalBranches}");

            // 覆盖表链路
            var naming = AssetDatabase.LoadAssetAtPath<NamingOverride>("Assets/Data/NamingOverride.asset");

            if (naming == null)
            {
                Debug.Log("[命名自检] NamingOverride.asset 还没生成（首次打开「6. 命名总表」时自动创建）");
            }
            else
            {
                Debug.Log($"[命名自检] NamingOverride 条目={naming.entries?.Count ?? 0}");
            }

            // 武器 / 配件
            var weapons = LoadAll<WeaponConfig>("Assets/Data/Weapons");

            var parts = LoadAll<WeaponPartConfig>("Assets/Data/Parts");

            var wsb = new System.Text.StringBuilder();

            foreach (var w in weapons) wsb.Append($"{w.displayName} ");

            Debug.Log($"[命名自检] 武器（{weapons.Count}）：{wsb}");

            var psb = new System.Text.StringBuilder();

            foreach (var p in parts) psb.Append($"{p.displayName}、");

            Debug.Log($"[命名自检] 配件（{parts.Count}）：{psb}");

            Debug.Log("[命名自检] 完成。");
        }

        private static TalentNode FindHead(TalentTreeConfig tree, int branchIndex)
        {
            if (tree?.nodes == null) return null;

            foreach (var n in tree.nodes)
            {
                if (n != null && n.branchIndex == branchIndex && n.tier == 1) return n;
            }

            return null;
        }

        private static List<T> LoadAll<T>(string folder) where T : Object
        {
            var list = new List<T>();

            string abs = System.IO.Path.Combine(
                System.IO.Directory.GetParent(Application.dataPath).FullName, folder);

            if (!System.IO.Directory.Exists(abs)) return list;

            string dataPath = Application.dataPath.Replace('\\', '/');

            foreach (string file in System.IO.Directory.GetFiles(abs, "*.asset"))
            {
                string full = file.Replace('\\', '/');

                if (!full.StartsWith(dataPath)) continue;

                var asset = AssetDatabase.LoadAssetAtPath<T>("Assets" + full.Substring(dataPath.Length));

                if (asset != null) list.Add(asset);
            }

            return list;
        }
    }
}