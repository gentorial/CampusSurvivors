using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Campus.EditorTools
{
    /// <summary>
    /// 第 101 轮自检：
    ///  1. 开局 TalentState 里没有任何核心
    ///  2. 第一次升级恰好给出 3 个「核心」候选
    ///  3. 三张竖向卡片的尺寸都是正数、三层文本都建好了
    /// </summary>
    public static class TalentCardProbe
    {
        public static void Run()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // ── 1. 空状态 ──
            var empty = new TalentState(null);

            Debug.Log($"[卡片自检] 空 TalentState 的核心数={empty.Trees.Count}（应为 0）");

            if (empty.Trees.Count != 0)
            {
                Debug.LogError("[卡片自检] ★开局居然自带核心");
            }

            Debug.Log($"[卡片自检] 空状态下 PickableNodes 数量={empty.PickableNodes().Count}（应为 0）");

            // ── 2. 起始核心候选 ──
            var bootGo = new GameObject("[CardProbeBoot]");

            var boot = bootGo.AddComponent<GameBootstrap>();

            var frost = AssetDatabase.LoadAssetAtPath<TalentTreeConfig>("Assets/Data/TalentTree_Frost.asset");
            var fire = AssetDatabase.LoadAssetAtPath<TalentTreeConfig>("Assets/Data/TalentTree_Fire.asset");
            var poison = AssetDatabase.LoadAssetAtPath<TalentTreeConfig>("Assets/Data/TalentTree_Poison.asset");
            var electric = AssetDatabase.LoadAssetAtPath<TalentTreeConfig>("Assets/Data/TalentTree_Electric.asset");

            SetField(boot, "talentTree", frost);
            SetField(boot, "fireTalentTree", fire);
            SetField(boot, "poisonTalentTree", poison);
            SetField(boot, "electricTalentTree", electric);

            typeof(GameBootstrap)
                .GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)
                .SetValue(null, boot);

            var panelGo = new GameObject("[CardProbePanel]");

            var panel = panelGo.AddComponent<TalentPanel>();

            typeof(TalentPanel)
                .GetMethod("BuildUI", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(panel, null);

            // 卡片尺寸
            CheckRects(panel);

            // 起始核心：反复跑几次，确认都是 3 个且互不重复。
            // 注意先把 TalentState.Current 清空 —— 上面的格式测试把它指向了
            // 某棵具体的树，不清空的话面板会以为玩家已经有核心了。
            TalentState.Current = null;

            var build = typeof(TalentPanel).GetMethod("BuildCandidates",
                BindingFlags.Instance | BindingFlags.NonPublic);
            var currentField = typeof(TalentPanel).GetField("current",
                BindingFlags.Instance | BindingFlags.NonPublic);

            var flagField = typeof(TalentPanel).GetField("startingCorePick",
                BindingFlags.Instance | BindingFlags.NonPublic);

            for (int trial = 0; trial < 5; trial++)
            {
                build.Invoke(panel, null);

                var list = currentField.GetValue(panel) as IList;

                bool isStarter = (bool)flagField.GetValue(panel);

                var ids = new List<string>();

                foreach (var o in list)
                {
                    var title = o.GetType().GetField("title").GetValue(o) as string;

                    ids.Add(title);
                }

                Debug.Log($"[卡片自检] 第{trial + 1}次起始候选：数量={list.Count} " +
                          $"是起始选择={isStarter} → {string.Join(" | ", ids)}");
            }

            Object.DestroyImmediate(panelGo);
            Object.DestroyImmediate(bootGo);

            typeof(GameBootstrap)
                .GetProperty("Instance", BindingFlags.Static | BindingFlags.Public)
                .SetValue(null, null);

            Debug.Log("[卡片自检] 完成。");
        }

        private static void CheckRects(TalentPanel panel)
        {
            var bgField = typeof(TalentPanel).GetField("cardBgs",
                BindingFlags.Instance | BindingFlags.NonPublic);

            var titleField = typeof(TalentPanel).GetField("optionTitles",
                BindingFlags.Instance | BindingFlags.NonPublic);

            var commentField = typeof(TalentPanel).GetField("optionComments",
                BindingFlags.Instance | BindingFlags.NonPublic);

            var effectField = typeof(TalentPanel).GetField("optionEffects",
                BindingFlags.Instance | BindingFlags.NonPublic);

            var iconField = typeof(TalentPanel).GetField("optionIcons",
                BindingFlags.Instance | BindingFlags.NonPublic);

            var bgs = bgField.GetValue(panel) as Image[];
            var titles = titleField.GetValue(panel) as Text[];
            var comments = commentField.GetValue(panel) as Text[];
            var effects = effectField.GetValue(panel) as Text[];
            var icons = iconField.GetValue(panel) as Image[];

            int okCount = 0;

            for (int i = 0; i < 3; i++)
            {
                bool built = bgs?[i] != null && titles?[i] != null
                             && comments?[i] != null && effects?[i] != null
                             && icons?[i] != null;

                if (!built)
                {
                    Debug.LogError($"[卡片自检] ★第{i + 1}张卡片组件缺失");
                    continue;
                }

                var bgRect = bgs[i].rectTransform.rect;
                var iconRect = icons[i].rectTransform.rect;

                bool pos = bgRect.width > 0f && bgRect.height > 0f
                           && iconRect.width > 0f && iconRect.height > 0f;

                if (pos) okCount++;
                else Debug.LogError($"[卡片自检] ★第{i + 1}张卡片出现负尺寸");

                Debug.Log($"[卡片自检] 卡片{i + 1}：底板 {bgRect.width:0.#}x{bgRect.height:0.#} " +
                          $"图片位 {iconRect.width:0.#}x{iconRect.height:0.#}");
            }

            Debug.Log($"[卡片自检] 三张卡片全部建立且尺寸正常：{okCount}/3");

            // ── 数值格式：比例型显示成百分比，计数型保持原样 ──
            CheckFormatting(panel);
        }

        /// <summary>
        /// 验证「逐级数值」的格式化：
        ///   寒冷触发率 0.05/0.10/0.15 → 5% / 10% / 15%
        ///   每层感电跳跃 0.5/0.75/1.0 → 0.5 / 0.75 / 1（不能显示成 50%）
        /// </summary>
        private static void CheckFormatting(TalentPanel panel)
        {
            var frost = AssetDatabase.LoadAssetAtPath<TalentTreeConfig>("Assets/Data/TalentTree_Frost.asset");
            var electric = AssetDatabase.LoadAssetAtPath<TalentTreeConfig>("Assets/Data/TalentTree_Electric.asset");

            var make = typeof(TalentPanel).GetMethod("MakeTalentOption",
                BindingFlags.Instance | BindingFlags.NonPublic);

            DumpOption(make, panel, frost, "frost_1_1", "寒冷触发率（比例）");
            DumpOption(make, panel, electric, "electric_2_2", "连锁跳跃增量（计数）");
            DumpOption(make, panel, electric, "electric_3_1", "感应充能概率（比例）");
        }

        private static void DumpOption(
            MethodInfo make, TalentPanel panel, TalentTreeConfig tree, string nodeId, string label)
        {
            if (tree?.nodes == null) return;

            TalentNode target = null;

            foreach (var n in tree.nodes)
            {
                if (n != null && n.id == nodeId) { target = n; break; }
            }

            if (target == null)
            {
                Debug.LogWarning($"[卡片自检] 找不到节点 {nodeId}");
                return;
            }

            // 让 TalentState.Current 指向这棵树，MakeTalentOption 才能读到分支标签
            var state = new TalentState(tree);

            TalentState.Current = state;

            var option = make.Invoke(panel, new object[] { target });

            if (option == null) return;

            var title = option.GetType().GetField("title").GetValue(option) as string;
            var effect = option.GetType().GetField("effect").GetValue(option) as string;

            string plainEffect = RegexReplace(effect, "<[^>]+>", "");
            string plainTitle = RegexReplace(title, "<[^>]+>", "");

            Debug.Log($"[卡片自检] {label} {nodeId}\n" +
                      $"    标题：{plainTitle}\n" +
                      $"    效果：{plainEffect.Replace("\n", " / ")}");
        }

        private static string RegexReplace(string input, string pattern, string replacement)
        {
            if (string.IsNullOrEmpty(input)) return "";

            return System.Text.RegularExpressions.Regex.Replace(input, pattern, replacement);
        }

        private static void SetField(object target, string name, object value)
        {
            var f = target.GetType().GetField(name,
                BindingFlags.Instance | BindingFlags.NonPublic);

            if (f != null) f.SetValue(target, value);
            else Debug.LogWarning($"[卡片自检] 找不到字段 {name}");
        }
    }
}
