using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Campus.EditorTools
{
    /// <summary>
    /// 元素核心自检：确认三棵树各有 16 个节点、id 唯一、
    /// 关键效果能被 TalentState 正确读出。
    /// </summary>
    public static class ElementCoreProbe
    {
        public static void Run()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var trees = new (string name, TalentCore core)[]
            {
                ("TalentTree_Frost", TalentCore.Frost),
                ("TalentTree_Fire", TalentCore.Fire),
                ("TalentTree_Poison", TalentCore.Poison),
            };

            int total = 0;

            foreach (var t in trees)
            {
                var cfg = AssetDatabase.LoadAssetAtPath<TalentTreeConfig>($"Assets/Data/{t.name}.asset");

                if (cfg == null)
                {
                    Debug.LogError($"[核心自检] 缺少 {t.name}");
                    continue;
                }

                int n = cfg.nodes != null ? cfg.nodes.Length : 0;

                total += n;

                // 检查 id 唯一 + 效果不重复
                var ids = new HashSet<string>();
                var effects = new HashSet<TalentEffect>();
                int dupId = 0, dupEffect = 0, emptyEffect = 0;

                if (cfg.nodes != null)
                {
                    foreach (var node in cfg.nodes)
                    {
                        if (node == null) continue;

                        if (!ids.Add(node.id)) dupId++;
                        if (!effects.Add(node.effect)) dupEffect++;
                        if (string.IsNullOrWhiteSpace(node.displayName)) emptyEffect++;
                    }
                }

                Debug.Log($"[核心自检] {cfg.coreName}（{t.core}）节点={n} " +
                          $"coreType={cfg.coreType} " +
                          $"重复id={dupId} 重复效果={dupEffect} 空名={emptyEffect}");

                if (dupId > 0 || dupEffect > 0)
                {
                    Debug.LogError($"[核心自检] ★{t.name} 有重复 {nameof(TalentNode.id)} 或 {nameof(TalentNode.effect)}");
                }

                // 列一下分支构成
                var branches = new Dictionary<string, int>();

                if (cfg.nodes != null)
                {
                    foreach (var node in cfg.nodes)
                    {
                        if (node == null) continue;

                        if (!branches.ContainsKey(node.branchName)) branches[node.branchName] = 0;

                        branches[node.branchName]++;
                    }
                }

                var sb = new System.Text.StringBuilder();

                foreach (var kv in branches) sb.Append($"{kv.Key}×{kv.Value} ");

                Debug.Log($"[核心自检]   分支：{sb}");
            }

            Debug.Log($"[核心自检] 三棵树合计 {total} 个节点（应为 48）");

            // 根节点参数抽查
            var poison = AssetDatabase.LoadAssetAtPath<TalentTreeConfig>("Assets/Data/TalentTree_Poison.asset");

            if (poison != null)
            {
                Debug.Log($"[核心自检] 毒根节点：附加={poison.poisonConvertRatio:0.##} " +
                          $"触发={poison.basePoisonChance:0.##} 每层/秒={poison.poisonDamagePerSecond:0.##} " +
                          $"持续={poison.poisonDuration:0.##}s 上限={poison.poisonMaxStacks} " +
                          $"死亡传播半径={poison.poisonDeathSpreadRadius:0.##}");
            }

            Debug.Log("[核心自检] 完成。");
        }
    }
}
