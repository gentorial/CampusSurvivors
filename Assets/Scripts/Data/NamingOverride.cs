using System;
using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>自定义名字的种类</summary>
    public enum NamingKind
    {
        Core = 0,
        Faculty = 1,
        Node = 2,
        Branch = 3,
        Weapon = 4,
        Part = 5,
    }

    /// <summary>
    /// 命名覆盖表：把玩家改过的显示名单独存一份。
    ///
    /// ════════════════════════════════════════════════════════════
    /// 【为什么不能只改资产里的 displayName】
    ///  「Campus/1. 生成默认数据资产」会按 DefaultContent 重建所有名字。
    ///  如果自定义名字只存在资产里，重新生成一次就被冲掉了 ——
    ///  而这正是之前踩过的坑（改完数值忘了重新生成 / 生成完名字没了）。
    ///
    /// 【怎么用】
    ///  生成器生成完资产后调用 ApplyTo(...)，
    ///  把表里的名字再套一遍 → 自定义名字永远优先于默认名。
    /// ════════════════════════════════════════════════════════════
    /// </summary>
    [CreateAssetMenu(fileName = "NamingOverride", menuName = "Campus/命名覆盖表", order = 90)]
    public sealed class NamingOverride : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            public NamingKind kind;

            [Tooltip("核心用 TalentCore 名（Frost/Fire/Poison/Electric）；节点用节点 id；武器/配件用各自 id")]
            public string id = "";

            public string displayName = "";
        }

        public List<Entry> entries = new List<Entry>();

        private Dictionary<string, string> cache;

        private static string Key(NamingKind kind, string id) => $"{(int)kind}|{id}";

        private void RebuildCache()
        {
            cache = new Dictionary<string, string>(entries.Count);

            foreach (var e in entries)
            {
                if (e == null || string.IsNullOrEmpty(e.id)) continue;

                cache[Key(e.kind, e.id)] = e.displayName;
            }
        }

        /// <summary>取自定义名；没有则返回 null</summary>
        public string Get(NamingKind kind, string id)
        {
            if (cache == null) RebuildCache();

            return cache.TryGetValue(Key(kind, id), out var v) ? v : null;
        }

        /// <summary>写入一条（同 kind+id 会覆盖）</summary>
        public void Set(NamingKind kind, string id, string displayName)
        {
            if (string.IsNullOrEmpty(id)) return;

            foreach (var e in entries)
            {
                if (e == null || e.kind != kind || e.id != id) continue;

                e.displayName = displayName;

                cache = null;

                return;
            }

            entries.Add(new Entry { kind = kind, id = id, displayName = displayName });

            cache = null;
        }

        public void Clear()
        {
            entries.Clear();

            cache = null;
        }

        /// <summary>把覆盖表应用到一套树上（生成器调用）</summary>
        public void ApplyTo(TalentTreeConfig[] trees, WeaponConfig[] weapons, WeaponPartConfig[] parts)
        {
            if (trees != null)
            {
                foreach (var tree in trees)
                {
                    if (tree == null) continue;

                    string coreKey = tree.coreType.ToString();

                    var core = Get(NamingKind.Core, coreKey);

                    if (!string.IsNullOrEmpty(core)) tree.coreName = core;

                    var faculty = Get(NamingKind.Faculty, coreKey);

                    if (faculty != null) tree.faculty = faculty;

                    if (tree.nodes == null) continue;

                    foreach (var node in tree.nodes)
                    {
                        if (node == null) continue;

                        var nodeName = Get(NamingKind.Node, node.id);

                        if (!string.IsNullOrEmpty(nodeName)) node.displayName = nodeName;

                        var branchName = Get(NamingKind.Branch, $"{coreKey}|{node.branchIndex}");

                        if (!string.IsNullOrEmpty(branchName)) node.branchName = branchName;
                    }
                }
            }

            if (weapons != null)
            {
                foreach (var w in weapons)
                {
                    if (w == null) continue;

                    var n = Get(NamingKind.Weapon, w.weaponId);

                    if (!string.IsNullOrEmpty(n)) w.displayName = n;
                }
            }

            if (parts != null)
            {
                foreach (var p in parts)
                {
                    if (p == null) continue;

                    var n = Get(NamingKind.Part, p.partId);

                    if (!string.IsNullOrEmpty(n)) p.displayName = n;
                }
            }
        }
    }
}
