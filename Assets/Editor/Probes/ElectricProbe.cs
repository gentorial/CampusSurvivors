using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Campus.EditorTools
{
    /// <summary>
    /// 电核心自检：根节点参数、16 节点、连锁跳跃公式。
    ///
    /// 【重点验证跳跃次数】
    ///  「每层感电使连锁最大跳跃次数 +0.5（向下取整）」这句有多种读法，
    ///  我实现成：总跳数 = 1 + floor(层数 × 每层增量)，
    ///  这里把 4 个档位 × 5 种层数的结果全打出来，方便对照表逐格核对。
    /// </summary>
    public static class ElectricProbe
    {
        public static void Run()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var cfg = AssetDatabase.LoadAssetAtPath<TalentTreeConfig>(
                "Assets/Data/TalentTree_Electric.asset");

            if (cfg == null)
            {
                Debug.LogError("[电自检] 找不到 TalentTree_Electric.asset");
                return;
            }

            int n = cfg.nodes != null ? cfg.nodes.Length : 0;

            Debug.Log($"[电自检] {cfg.coreName} 节点={n} coreType={cfg.coreType}");

            // 分支构成
            var branches = new Dictionary<string, int>();

            if (cfg.nodes != null)
            {
                foreach (var node in cfg.nodes)
                {
                    if (node == null) continue;

                    if (!branches.ContainsKey(node.branchName)) branches[node.branchName] = 0;

                    branches[node.branchName] = branches[node.branchName] + 1;
                }
            }

            var sb = new System.Text.StringBuilder();

            foreach (var kv in branches) sb.Append($"{kv.Key}x{kv.Value} ");

            Debug.Log($"[电自检] 分支：{sb}");

            // 根节点
            Debug.Log($"[电自检] 根：雷附加={cfg.electricConvertRatio:0.##} " +
                      $"感电触发={cfg.baseShockChance:0.##} 持续={cfg.shockDuration:0.##}s " +
                      $"上限={cfg.shockMaxStacks}");

            Debug.Log($"[电自检] 连锁：半径={cfg.shockChainRadius:0.##} " +
                      $"初始比例={cfg.shockChainRatio:0.##} " +
                      $"递减={cfg.shockChainFalloff:0.##} CD={cfg.shockChainCooldown:0.##}s");

            Debug.Log($"[电自检] 电球：充能={cfg.orbChargeMax} " +
                      $"伤害比例={cfg.orbBaseDamageRatio:0.##} " +
                      $"弹射={cfg.orbBounces} 递减={cfg.orbBounceFalloff:0.##} " +
                      $"打断={cfg.orbInterrupt:0.##}s 打断CD={cfg.orbInterruptCooldown:0.##}s " +
                      $"释放CD={cfg.orbReleaseCooldown:0.##}s");

            // ── 跳跃次数公式 ──
            float[] perStack = { 0f, 0.5f, 0.75f, 1.0f };
            string[] names = { "无2-2", "2-2一级", "2-2二级", "2-2三级" };

            for (int p = 0; p < perStack.Length; p++)
            {
                var row = new System.Text.StringBuilder();

                for (int stacks = 1; stacks <= 5; stacks++)
                {
                    int jumps = perStack[p] <= 0f
                        ? 1
                        : 1 + Mathf.FloorToInt(stacks * perStack[p]);

                    row.Append($"{stacks}层={jumps}跳  ");
                }

                Debug.Log($"[电自检] 跳跃次数 {names[p]}（每层+{perStack[p]:0.##}）：{row}");
            }

            // ── 伤害总量估算（4 层、2-2 三级、2-1 满级）──
            float ratio = cfg.shockChainRatio + 0.30f;   // 2-1 满级
            float falloff = 0.15f;                       // 2-2 满级
            int totalJumps = 1 + Mathf.FloorToInt(4 * 1.0f);

            float sum = 0f;

            for (int i = 0; i < totalJumps; i++) sum += Mathf.Pow(1f - falloff, i);

            Debug.Log($"[电自检] 满配连锁：{totalJumps} 跳，初始 {ratio * 100f:0}%，递减 {falloff * 100f:0}% " +
                      $"→ 总伤害 ≈ 雷附加的 {ratio * sum:0.00} 倍");

            Debug.Log("[电自检] 完成。");
        }
    }
}
