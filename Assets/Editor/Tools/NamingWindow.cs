using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Campus.EditorTools
{
    /// <summary>
    /// 命名总表：一个窗口改完所有显示名，不用逐个点开 90 多个资产。
    ///
    /// ════════════════════════════════════════════════════════════
    /// 【为什么需要它】
    ///  现在名字散在 4 棵树（coreName / faculty / 16 个分支名 /
    ///  64 个节点名）+ 5 把武器 + 23 个配件里。
    ///  想统一风格时逐个打开资产改，既慢又容易漏。
    ///
    /// 【为什么不是只改内存】
    ///  改完必须落到资产上，否则一按 Play 就没了。
    ///  但「Campus/1. 生成默认数据资产」会按 DefaultContent 重建名字 ——
    ///  所以这里额外把改动记到 Assets/Data/NamingOverride.asset，
    ///  生成器生成完会再套一次覆盖表，**重新生成也不会丢名字**。
    ///
    /// 【不在这里做的事】
    ///  改数值、改效果、调价格 —— 这个窗口只碰 displayName 类字段，
    ///  避免一个"改名工具"变成半个数据编辑器。
    /// ════════════════════════════════════════════════════════════
    /// </summary>
    public sealed class NamingWindow : EditorWindow
    {
        private const string DataFolder = "Assets/Data";

        private const string OverridePath = DataFolder + "/NamingOverride.asset";

        private Vector2 scroll;

        private bool showTrees = true;
        private bool showWeapons = true;
        private bool showParts = true;

        private readonly List<Object> dirty = new List<Object>();

        // 缓存，避免每帧 FindAssets
        private TalentTreeConfig[] trees = new TalentTreeConfig[0];
        private WeaponConfig[] weapons = new WeaponConfig[0];
        private WeaponPartConfig[] parts = new WeaponPartConfig[0];

        private bool loaded;

        private NamingOverride overrides;

        [MenuItem("Campus/6. 命名总表", priority = 6)]
        public static void Open()
        {
            var window = GetWindow<NamingWindow>("命名总表");

            window.minSize = new Vector2(560f, 480f);

            window.Reload();
        }

        private void Reload()
        {
            trees = LoadAll<TalentTreeConfig>("Data");
            weapons = LoadAll<WeaponConfig>("Data/Weapons");
            parts = LoadAll<WeaponPartConfig>("Data/Parts");

            overrides = AssetDatabase.LoadAssetAtPath<NamingOverride>(OverridePath);

            if (overrides == null)
            {
                overrides = ScriptableObject.CreateInstance<NamingOverride>();

                Directory.CreateDirectory(Path.Combine(Application.dataPath, "Data"));

                AssetDatabase.CreateAsset(overrides, OverridePath);

                AssetDatabase.SaveAssets();
            }

            loaded = true;

            dirty.Clear();
        }

        private void OnGUI()
        {
            if (!loaded) Reload();

            EditorGUILayout.Space(6);

            EditorGUILayout.HelpBox(
                "这里只改显示名，不动数值。改完点「应用」写入资产；\n" +
                "同时会记到 NamingOverride.asset，重新生成数据资产也不会丢。",
                MessageType.Info);

            EditorGUILayout.Space(4);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("重新载入", GUILayout.Height(24))) Reload();

                if (GUILayout.Button("应用并保存", GUILayout.Height(24))) Apply();

                if (GUILayout.Button("撤销未保存改动", GUILayout.Height(24))) Reload();
            }

            EditorGUILayout.Space(6);

            scroll = EditorGUILayout.BeginScrollView(scroll);

            DrawTrees();
            DrawWeapons();
            DrawParts();

            EditorGUILayout.EndScrollView();
        }

        // ── 元素核心 ──
        private void DrawTrees()
        {
            showTrees = EditorGUILayout.Foldout(showTrees, $"元素核心（{trees.Length} 个）", true);

            if (!showTrees) return;

            EditorGUI.indentLevel++;

            foreach (var tree in trees)
            {
                if (tree == null) continue;

                EditorGUILayout.Space(4);

                EditorGUILayout.LabelField($"{tree.coreType} · {tree.FullCoreName}", EditorStyles.boldLabel);

                EditorGUI.indentLevel++;

                EditName(tree, "院系", ref tree.faculty, () => Mark(tree));
                EditName(tree, "核心名", ref tree.coreName, () => Mark(tree));

                // 分支名 + 机制标签（按 branchIndex 0..BranchCount-1 找第一个节点）
                int branchCount = tree.BranchCount;
                for (int b = 0; b < branchCount; b++)
                {
                    var head = FindBranchHead(tree, b);

                    if (head == null) continue;

                    EditName(tree, $"分支{b + 1}名", ref head.branchName, () => Mark(tree));
                    EditName(tree, $"分支{b + 1}标签", ref head.branchTag, () => Mark(tree));
                }

                EditorGUILayout.LabelField("节点短名", EditorStyles.miniBoldLabel);

                if (tree.nodes != null)
                {
                    foreach (var node in tree.nodes)
                    {
                        if (node == null) continue;

                        EditName(tree, $"{node.branchName}｜{node.id}", ref node.displayName, () => Mark(tree));
                    }
                }

                EditorGUI.indentLevel--;
                EditorGUI.indentLevel--;
            }

            EditorGUI.indentLevel--;
        }

        private static TalentNode FindBranchHead(TalentTreeConfig tree, int branchIndex)
        {
            if (tree?.nodes == null) return null;

            foreach (var n in tree.nodes)
            {
                if (n != null && n.branchIndex == branchIndex && n.tier == 1) return n;
            }

            foreach (var n in tree.nodes)
            {
                if (n != null && n.branchIndex == branchIndex) return n;
            }

            return null;
        }

        // ── 武器 ──
        private void DrawWeapons()
        {
            showWeapons = EditorGUILayout.Foldout(showWeapons, $"武器（{weapons.Length} 把）", true);

            if (!showWeapons) return;

            EditorGUI.indentLevel++;

            foreach (var w in weapons)
            {
                if (w == null) continue;

                EditName(w, $"{w.weaponId}（{w.type}）", ref w.displayName, () => Mark(w));
            }

            EditorGUI.indentLevel--;
        }

        // ── 配件 ──
        private void DrawParts()
        {
            showParts = EditorGUILayout.Foldout(showParts, $"武器配件（{parts.Length} 个）", true);

            if (!showParts) return;

            EditorGUI.indentLevel++;

            foreach (var p in parts)
            {
                if (p == null) continue;

                EditName(p, $"{p.partId}（{p.rarity}）", ref p.displayName, () => Mark(p));
            }

            EditorGUI.indentLevel--;
        }

        private void EditName(Object owner, string label, ref string value, System.Action onChange)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(label, GUILayout.Width(240f));

                EditorGUI.BeginChangeCheck();

                string v = EditorGUILayout.TextField(value);

                if (EditorGUI.EndChangeCheck())
                {
                    value = v;

                    onChange?.Invoke();
                }
            }
        }

        private void Mark(Object asset)
        {
            if (asset == null) return;

            EditorUtility.SetDirty(asset);

            if (!dirty.Contains(asset)) dirty.Add(asset);
        }

        // ── 保存 ──
        private void Apply()
        {
            if (overrides == null) Reload();

            overrides.Clear();

            foreach (var tree in trees)
            {
                if (tree == null) continue;

                overrides.Set(NamingKind.Core, tree.coreType.ToString(), tree.coreName);

                overrides.Set(NamingKind.Faculty, tree.coreType.ToString(), tree.faculty);

                if (tree.nodes == null) continue;

                foreach (var node in tree.nodes)
                {
                    if (node == null) continue;

                    overrides.Set(NamingKind.Node, node.id, node.displayName);
                }
            }

            foreach (var w in weapons)
            {
                if (w != null) overrides.Set(NamingKind.Weapon, w.weaponId, w.displayName);
            }

            foreach (var p in parts)
            {
                if (p != null) overrides.Set(NamingKind.Part, p.partId, p.displayName);
            }

            EditorUtility.SetDirty(overrides);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            dirty.Clear();

            Debug.Log($"[命名] 已保存：核心 {trees.Length} 个 / 武器 {weapons.Length} 把 / 配件 {parts.Length} 个" +
                      $"（覆盖表 {OverridePath}）");

            ShowNotification(new GUIContent("已保存"));
        }

        private static T[] LoadAll<T>(string relativeFolder) where T : Object
        {
            var list = new List<T>();

            string abs = Path.Combine(Application.dataPath, relativeFolder);

            if (!Directory.Exists(abs)) return list.ToArray();

            string dataPath = Application.dataPath.Replace('\\', '/');

            foreach (string file in Directory.GetFiles(abs, "*.asset"))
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
