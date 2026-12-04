using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Campus.EditorTools
{
    /// <summary>
    /// 复现「可用配件 0 个」：真实构造 WeaponController 并调用 CanAcquire。
    ///
    /// 【为什么必须这样测】
    ///  离线算过 11 个应该通过，但运行时是 0。
    ///  差别只能出在运行时对象状态上（Instance 是否为空、weapons 列表是否真的填了）。
    ///  所以这里用反射把 WeaponController 的运行时状态摆好，再调真正的方法，
    ///  逐个配件打印「为什么被拒」。
    /// </summary>
    public static class PartAcquireProbe
    {
        public static void Run()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var weapons = LoadAll<WeaponConfig>("Data/Weapons");
            var parts = LoadAll<WeaponPartConfig>("Data/Parts");

            Debug.Log($"[获取自检] 武器 {weapons.Length}，配件 {parts.Length}");

            if (weapons.Length == 0 || parts.Length == 0)
            {
                Debug.LogError("[获取自检] 资产为空");
                return;
            }

            // 造一个 WeaponController（编辑器里 Awake 不会跑，需要手动补 Instance）
            var go = new GameObject("[AcquireProbe]");

            var ctl = go.AddComponent<WeaponController>();

            typeof(WeaponController)
                .GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)
                .SetValue(null, ctl);

            // 装备开局武器
            ctl.Equip(weapons[0]);

            var weaponsField = typeof(WeaponController)
                .GetField("weapons", BindingFlags.Instance | BindingFlags.NonPublic);

            var list = weaponsField.GetValue(ctl) as System.Collections.IList;

            Debug.Log($"[获取自检] 装备后 Weapons.Count={ctl.Weapons.Count}，内部列表={list?.Count}");

            if (ctl.Weapons.Count == 0)
            {
                Debug.LogError("[获取自检] ★武器列表是空的 —— 这就是配件全被拒的根因");
            }
            else
            {
                var rt = ctl.Weapons[0];

                Debug.Log($"[获取自检] 武器={rt.Source.displayName} type={rt.Source.type} " +
                          $"配件数={rt.PartCount} 有空槽={rt.HasFreePartSlot}");
            }

            int can = 0;

            for (int i = 0; i < parts.Length; i++)
            {
                var p = parts[i];

                if (p == null) continue;

                bool ok = ctl.CanAcquire(p);

                if (ok) can++;
                else
                {
                    // 打印被拒原因
                    string why = "?";

                    if (ctl.Weapons.Count > 0)
                    {
                        var rt = ctl.Weapons[0];

                        if (!p.Fits(rt.Source)) why = $"类型不匹配(配件any={p.anyWeapon} type={p.weaponType} / 武器type={rt.Source.type})";
                        else if (rt.HasPart(p)) why = "已装过";
                        else if (!rt.HasFreePartSlot) why = "槽位满";
                    }
                    else why = "没有武器";

                    Debug.Log($"[获取自检]   被拒 {p.partId}：{why}");
                }
            }

            Debug.Log($"[获取自检] CanAcquire=true 的配件：{can} / {parts.Length}");

            Object.DestroyImmediate(go);

            typeof(WeaponController)
                .GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)
                .SetValue(null, null);

            Debug.Log("[获取自检] 完成。");
        }

        private static T[] LoadAll<T>(string relativeFolder) where T : Object
        {
            var outList = new List<T>();

            string projectRoot = System.IO.Directory.GetParent(Application.dataPath).FullName;

            string abs = System.IO.Path.Combine(projectRoot, "Assets", relativeFolder);

            if (!System.IO.Directory.Exists(abs)) return outList.ToArray();

            string dataPath = Application.dataPath.Replace('\\', '/');

            foreach (string file in System.IO.Directory.GetFiles(abs, "*.asset"))
            {
                string full = file.Replace('\\', '/');

                if (!full.StartsWith(dataPath)) continue;

                string relative = "Assets" + full.Substring(dataPath.Length);

                var asset = AssetDatabase.LoadAssetAtPath<T>(relative);

                if (asset != null) outList.Add(asset);
            }

            return outList.ToArray();
        }
    }
}
