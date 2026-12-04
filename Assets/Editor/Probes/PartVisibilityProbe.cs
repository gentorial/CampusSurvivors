using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Campus.EditorTools
{
    /// <summary>
    /// 配件可见性自检：为什么商店 / 三选一里看不到配件。
    ///
    /// 【思路】
    ///  两个入口都靠同一组条件过滤：
    ///    1. 有武器能装（类型匹配 / 通用）
    ///    2. 那把武器还有空槽
    ///    3. 没装过同名配件
    ///  如果这组条件在任何一把武器上都返回 false，配件就不会出现在候选里。
    ///  所以这里直接把 WeaponRuntime 造出来，逐个配件跑一遍条件，数出「可见数量」。
    /// </summary>
    public static class PartVisibilityProbe
    {
        public static void Run()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var weapons = LoadAll<WeaponConfig>("Data/Weapons");
            var parts = LoadAll<WeaponPartConfig>("Data/Parts");

            Debug.Log($"[可见性自检] 武器 {weapons.Length} 把，配件 {parts.Length} 个");

            if (weapons.Length == 0 || parts.Length == 0)
            {
                Debug.LogError("[可见性自检] 资产为空，先运行 GenerateData");
                return;
            }

            // 模拟开局：只装备第一把武器（A_01 墨水挥砍）
            var runtime = new WeaponRuntime(weapons[0]);

            var visible = new List<string>();
            var rejected = new Dictionary<string, int>();

            for (int i = 0; i < parts.Length; i++)
            {
                var p = parts[i];

                if (p == null) continue;

                string reason = null;

                if (!p.Fits(weapons[0])) reason = "类型不匹配";
                else if (runtime.HasPart(p)) reason = "已装过";
                else if (!runtime.HasFreePartSlot) reason = "槽位已满";

                if (reason == null)
                {
                    visible.Add(p.partId);
                }
                else
                {
                    if (!rejected.ContainsKey(reason)) rejected[reason] = 0;

                    rejected[reason]++;
                }
            }

            Debug.Log($"[可见性自检] 装备 {weapons[0].displayName}(type={weapons[0].type}) 时，" +
                      $"可获得的配件数 = {visible.Count} / {parts.Length}");

            foreach (var kv in rejected)
            {
                Debug.Log($"[可见性自检]   被拒 {kv.Key}：{kv.Value} 个");
            }

            Debug.Log($"[可见性自检] 可见清单：{string.Join(", ", visible)}");

            // 商店侧：PickPart 的候选数量与三选一一致
            Debug.Log(
                visible.Count > 0
                    ? "[可见性自检] 结论：配件应该在商店和三选一里出现。若游戏里没有，说明运行的不是最新代码或场景未重新绑定。"
                    : "[可见性自检] ★结论：条件把配件全滤掉了，这才是看不到的原因。");

            runtime.Dispose();
        }

        private static T[] LoadAll<T>(string relativeFolder) where T : Object
        {
            var list = new List<T>();

            string projectRoot = System.IO.Directory.GetParent(Application.dataPath).FullName;

            string abs = System.IO.Path.Combine(projectRoot, "Assets", relativeFolder);

            if (!System.IO.Directory.Exists(abs))
            {
                Debug.LogError($"[可见性自检] 目录不存在：{abs}");
                return list.ToArray();
            }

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
