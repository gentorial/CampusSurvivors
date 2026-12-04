using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Campus.EditorTools
{
    /// <summary>
    /// 双持 / 多武器选择自检。
    ///
    /// 【验两件事】
    ///  1. 双持：一次开火应该产生「1 次立即 + 1 次待执行」，而不是同帧两发。
    ///  2. 多接收者：通用配件在有多把武器时应返回多把候选，
    ///     这样 PartAssignPanel 才会弹窗让玩家选。
    /// </summary>
    public static class DoubleStrikeProbe
    {
        public static void Run()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var weapons = LoadAll<WeaponConfig>("Data/Weapons");
            var parts = LoadAll<WeaponPartConfig>("Data/Parts");

            if (weapons.Length < 2 || parts.Length == 0)
            {
                Debug.LogError("[双持自检] 资产不足");
                return;
            }

            var go = new GameObject("[DoubleProbe]");

            var ctl = go.AddComponent<WeaponController>();

            typeof(WeaponController)
                .GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)
                .SetValue(null, ctl);

            // 装备两把武器，制造「多接收者」场景
            ctl.Equip(weapons[0]);
            ctl.Equip(weapons[1]);

            Debug.Log($"[双持自检] 已装备 {ctl.Count} 把：{weapons[0].displayName} / {weapons[1].displayName}");

            // ── 1. 多接收者统计 ──
            int multi = 0;
            int single = 0;
            int none = 0;

            foreach (var p in parts)
            {
                if (p == null) continue;

                var receivers = ctl.FindReceivers(p);

                if (receivers.Count == 0) none++;
                else if (receivers.Count == 1) single++;
                else multi++;
            }

            Debug.Log($"[双持自检] 配件接收者分布：多把={multi} 单把={single} 无={none}" +
                      $"（多把时才会弹选武器窗口）");

            // ── 2. 双持配件的行为 ──
            WeaponPartConfig doublePart = null;

            foreach (var p in parts)
            {
                if (p != null && p.extraStrike) { doublePart = p; break; }
            }

            if (doublePart == null)
            {
                Debug.LogError("[双持自检] 找不到双持配件");
            }
            else
            {
                var rt = ctl.GetRuntime(weapons[0]);

                string err = rt.TryAddPart(doublePart);

                Debug.Log($"[双持自检] 装 {doublePart.displayName} 到 {weapons[0].displayName}：" +
                          (err == null ? "成功" : err));

                Debug.Log($"[双持自检] ExtraStrike={rt.ExtraStrike}（应为 True）");
            }

            // ── 3. 待执行队列字段存在性 ──
            var field = typeof(WeaponController)
                .GetField("pendingStrikes", BindingFlags.Instance | BindingFlags.NonPublic);

            var queue = field?.GetValue(ctl) as System.Collections.IList;

            Debug.Log($"[双持自检] pendingStrikes 队列={(queue != null ? "存在" : "缺失")}" +
                      $"，当前长度={queue?.Count ?? -1}");

            var delay = typeof(WeaponController)
                .GetField("ExtraStrikeDelay", BindingFlags.Static | BindingFlags.NonPublic);

            float d = delay != null ? (float)delay.GetValue(null) : -1f;

            Debug.Log($"[双持自检] 第二刀延迟={d:0.00}s（应 >0，否则两刀重合看不出效果）");

            Object.DestroyImmediate(go);

            typeof(WeaponController)
                .GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)
                .SetValue(null, null);

            Debug.Log("[双持自检] 完成。");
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

                var asset = AssetDatabase.LoadAssetAtPath<T>("Assets" + full.Substring(dataPath.Length));

                if (asset != null) list.Add(asset);
            }

            return list.ToArray();
        }
    }
}
