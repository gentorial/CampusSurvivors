using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Campus.EditorTools
{
    /// <summary>
    /// 配件生效自检：验证「每个配件装上后，武器参数真的变了」。
    ///
    /// 【为什么要测这个】
    ///  配件表里有 23 件，其中特殊机制类的（给经验、命中多敌增伤）
    ///  在实现时很容易只接了一两种武器 —— 买回来"看起来装上了"但毫无效果。
    ///  这里直接构造 WeaponRuntime，装上配件，比对生效副本的字段。
    /// </summary>
    public static class PartEffectProbe
    {
        public static void Run()
        {
            // 全新 Library 时，-executeMethod 可能早于资产导入完成，
            // FindAssets 会返回空。强制同步导入一次再查。
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var weapons = LoadAll<WeaponConfig>("Assets/Data/Weapons");
            var parts = LoadAll<WeaponPartConfig>("Assets/Data/Parts");

            if (weapons.Length == 0 || parts.Length == 0)
            {
                Debug.LogError("[配件自检] 缺少武器或配件资产");
                return;
            }

            int tested = 0;
            int changed = 0;

            foreach (var part in parts)
            {
                // 找一把能装它的武器
                WeaponConfig host = null;

                foreach (var w in weapons)
                {
                    if (part.Fits(w)) { host = w; break; }
                }

                if (host == null)
                {
                    Debug.Log($"[配件自检] {part.partId} 没有任何武器能装（适用类型可能写错）");
                    continue;
                }

                var runtime = new WeaponRuntime(host);

                float dmgBefore = runtime.Effective.damageMultiplier;
                float cdBefore = runtime.Effective.cooldown;
                int countBefore = runtime.Effective.count;
                int pierceBefore = runtime.Effective.pierce;
                float rangeBefore = runtime.Effective.range;
                float angleBefore = runtime.Effective.angle;
                float durBefore = runtime.Effective.duration;
                float intervalBefore = runtime.Effective.damageInterval;
                float kbBefore = runtime.Effective.knockbackChance;
                float abBefore = runtime.Effective.armorBreakChance;
                float trigBefore = runtime.Effective.triggerFactor;

                string error = runtime.TryAddPart(part);

                if (error != null)
                {
                    Debug.Log($"[配件自检] {part.partId} 装配失败：{error}");
                    continue;
                }

                tested++;

                bool statChanged =
                    !Mathf.Approximately(dmgBefore, runtime.Effective.damageMultiplier)
                    || !Mathf.Approximately(cdBefore, runtime.Effective.cooldown)
                    || countBefore != runtime.Effective.count
                    || pierceBefore != runtime.Effective.pierce
                    || !Mathf.Approximately(rangeBefore, runtime.Effective.range)
                    || !Mathf.Approximately(angleBefore, runtime.Effective.angle)
                    || !Mathf.Approximately(durBefore, runtime.Effective.duration)
                    || !Mathf.Approximately(intervalBefore, runtime.Effective.damageInterval)
                    || !Mathf.Approximately(kbBefore, runtime.Effective.knockbackChance)
                    || !Mathf.Approximately(abBefore, runtime.Effective.armorBreakChance)
                    || !Mathf.Approximately(trigBefore, runtime.Effective.triggerFactor);

                bool special =
                    runtime.ReverseShot || runtime.ExtraStrike || runtime.RandomDirection
                    || runtime.XpPerHit > 0f || runtime.XpOnKillPct > 0f;

                bool crowd = false;

                // 命中多敌增伤：用反射触发一次，确认增益真的挂上了
                var report = typeof(WeaponRuntime).GetMethod("ReportCrowdHit");

                report?.Invoke(runtime, new object[] { 99 });

                crowd = runtime.ActiveCrowdBuff > 0f;

                if (statChanged || special || crowd) changed++;
                else Debug.Log($"[配件自检] ★{part.partId}（{part.displayName}）装上后没有任何数值变化");

                Debug.Log(
                    $"[配件自检] {part.partId,-18} {part.displayName,-10} " +
                    $"装到 {host.displayName,-8} 数值={statChanged} 特殊={special} 群体增益={crowd}");

                runtime.Dispose();
            }

            Debug.Log($"[配件自检] 完成：测了 {tested} 件，{changed} 件确实生效。");
        }

        private static T[] LoadAll<T>(string folder) where T : Object
        {
            var list = new System.Collections.Generic.List<T>();

            // 批处理模式下当前工作目录未必是工程根，
            // 所以用 Application.dataPath 拼绝对路径，再转回 "Assets/..." 给 AssetDatabase。
            string projectRoot = System.IO.Directory.GetParent(Application.dataPath).FullName;

            string abs = System.IO.Path.Combine(projectRoot, folder);

            if (!System.IO.Directory.Exists(abs))
            {
                Debug.Log($"[配件自检] 目录不存在：{abs}");
                return list.ToArray();
            }

            string[] files = System.IO.Directory.GetFiles(abs, "*.asset",
                System.IO.SearchOption.TopDirectoryOnly);

            // AssetDatabase 只认 "Assets/..." 形式的相对路径，
            // 传绝对路径会静默返回 null（这就是刚才一直"缺少资产"的原因）。
            string dataPath = Application.dataPath.Replace('\\', '/');

            for (int i = 0; i < files.Length; i++)
            {
                string full = files[i].Replace('\\', '/');

                if (!full.StartsWith(dataPath)) continue;

                string relative = "Assets" + full.Substring(dataPath.Length);

                var asset = AssetDatabase.LoadAssetAtPath<T>(relative);

                if (asset != null) list.Add(asset);
                else
                {
                    var mainType = AssetDatabase.GetMainAssetTypeAtPath(relative);

                    var main = AssetDatabase.LoadMainAssetAtPath(relative);

                    Debug.Log($"[配件自检] 加载失败：{relative}  主类型={mainType}  " +
                              $"主资源={(main != null ? main.GetType().Name : "null")}");
                }
            }

            return list.ToArray();
        }
    }
}
