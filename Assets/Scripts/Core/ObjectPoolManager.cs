using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 全局对象池。
    ///
    /// ════════════════════════════════════════════════════════════
    /// 【为什么不用 Instantiate / Destroy】
    ///  1. Instantiate 会产生一次性分配，Destroy 会触发 GC
    ///     —— 同屏几百发子弹时，这两件事加起来就是周期性卡顿
    ///  2. 池化之后对象的 C# 对象和组件都复用，热路径上零分配
    ///
    /// 【为什么 key 用类型的 FullName】
    ///  本工程所有实体都是代码构建的，没有 Prefab 可以当 key。
    ///  按类型分池天然对应「一种东西一个池」，不需要额外约定。
    ///  如果以后同一类型要分多个池（比如子弹分敌我），
    ///  用带字符串 key 的重载即可。
    ///
    /// 【池对象必须自己收拾干净】
    ///  取出时 OnSpawned、回收时 OnDespawned。
    ///  不要在 OnEnable/OnDisable 里做初始化 —— 池会反复触发它们，
    ///  每次取出都重跑一遍初始化，很容易把计数、计时器搞乱。
    /// ════════════════════════════════════════════════════════════
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ObjectPoolManager : MonoBehaviour
    {
        public static ObjectPoolManager Instance { get; private set; }

        /// <summary>归还的对象都挂到这个节点下，Hierarchy 里保持干净</summary>
        private Transform poolRoot;

        private readonly Dictionary<string, Stack<GameObject>> pools =
            new Dictionary<string, Stack<GameObject>>(16);

        /// <summary>统计：每个池总共造过多少个（诊断用）</summary>
        private readonly Dictionary<string, int> createdCounts =
            new Dictionary<string, int>(16);

        /// <summary>记录每个池化实例所属的 key（弱引用表，对象销毁后自动释放），供 Release(null/empty, go) 回退匹配。</summary>
        private readonly ConditionalWeakTable<GameObject, string> instanceKeys =
            new ConditionalWeakTable<GameObject, string>();

        private void TrackInstanceKey(GameObject go, string key)
        {
            instanceKeys.Remove(go);
            instanceKeys.Add(go, key);
        }

        // ════════════════════════════════════════════════════
        //  生命周期
        // ════════════════════════════════════════════════════

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                // 场景里意外出现了第二个池管理器：销毁整个重复节点，避免两个池各管一半
                Destroy(gameObject);
                return;
            }

            Instance = this;

            var rootGo = new GameObject("[Pool]");
            rootGo.transform.SetParent(transform, false);
            poolRoot = rootGo.transform;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>确保场景里有且只有一个池管理器。Bootstrap 会调用。</summary>
        public static ObjectPoolManager Ensure(Transform parent = null)
        {
            if (Instance != null) return Instance;

            var existing = FindAnyObjectByType<ObjectPoolManager>();

            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            var go = new GameObject("[ObjectPoolManager]");

            if (parent != null) go.transform.SetParent(parent, false);

            return go.AddComponent<ObjectPoolManager>();
        }

        // ════════════════════════════════════════════════════
        //  按类型取用
        // ════════════════════════════════════════════════════

        /// <summary>从池里取一个 T。池空则用 factory 造一个新的。</summary>
        public T Get<T>(Func<T> factory) where T : Component
        {
            return Get(typeof(T).FullName, factory);
        }

        /// <summary>把 T 还回池里</summary>
        public void Release<T>(T component) where T : Component
        {
            if (component == null) return;

            Release(typeof(T).FullName, component.gameObject);
        }

        // ════════════════════════════════════════════════════
        //  按字符串 key 取用（需要细分池时用）
        // ════════════════════════════════════════════════════

        public T Get<T>(string key, Func<T> factory) where T : Component
        {
            if (string.IsNullOrEmpty(key)) key = typeof(T).FullName;
            if (factory == null)
            {
                Debug.LogError($"[Pool] 取用 {key} 时 factory 为 null");
                return null;
            }

            if (!pools.TryGetValue(key, out var stack))
            {
                stack = new Stack<GameObject>(16);
                pools[key] = stack;
            }

            T result = null;

            // 循环而不是 if：池里可能混进已被外部销毁的对象（比如场景切换）
            while (stack.Count > 0 && result == null)
            {
                var go = stack.Pop();

                if (go == null) continue;   // 已被销毁，丢掉继续找

                result = go.GetComponent<T>();
            }

            if (result == null)
            {
                result = factory();

                if (result == null)
                {
                    Debug.LogError($"[Pool] {key} 的 factory 返回了 null");
                    return null;
                }

                if (result.transform.parent != poolRoot)
                {
                    result.transform.SetParent(poolRoot, false);
                }

                createdCounts.TryGetValue(key, out int c);
                createdCounts[key] = c + 1;
            }

            var obj = result.gameObject;
            TrackInstanceKey(obj, key);

            obj.SetActive(true);

            // 与 Release 对称：通知挂载在同一物体上的所有 IPoolable 组件
            var poolables = obj.GetComponents<IPoolable>();

            for (int i = 0; i < poolables.Length; i++)
            {
                try
                {
                    poolables[i].OnSpawned();
                }
                catch (Exception e)
                {
                    Debug.LogError($"[Pool] {obj.name} 的 OnSpawned 抛异常：{e}");
                }
            }

            return result;
        }

        public void Release(string key, GameObject go)
        {
            if (go == null) return;

            if (string.IsNullOrEmpty(key))
            {
                if (!instanceKeys.TryGetValue(go, out key) || string.IsNullOrEmpty(key))
                {
                    key = go.GetType().FullName;
                    Debug.LogWarning($"[Pool] {go.name} 归还时缺少 key 且未登记来源池，已回退到 {key}");
                }
            }

            if (!pools.TryGetValue(key, out var stack))
            {
                stack = new Stack<GameObject>(16);
                pools[key] = stack;
            }

            // 先查重再执行 OnDespawned，避免重复归还触发两次回收副作用
            if (stack.Contains(go))
            {
                Debug.LogWarning($"[Pool] {go.name} 被重复归还，已忽略");
                return;
            }

            // 回收回调让对象自己把状态收干净
            var poolables = go.GetComponents<IPoolable>();

            for (int i = 0; i < poolables.Length; i++)
            {
                try
                {
                    poolables[i].OnDespawned();
                }
                catch (Exception e)
                {
                    // 单个对象的回收回调出错，不能连累整个池
                    Debug.LogError($"[Pool] {go.name} 的 OnDespawned 抛异常：{e}");
                }
            }

            go.SetActive(false);

            if (poolRoot != null) go.transform.SetParent(poolRoot, false);

            stack.Push(go);
        }

        // ════════════════════════════════════════════════════
        //  预热
        // ════════════════════════════════════════════════════

        /// <summary>
        /// 预先生成若干对象放进池里，避免游戏中途第一次使用时的卡顿。
        /// </summary>
        public void Prewarm<T>(Func<T> factory, int count) where T : Component
        {
            if (count <= 0 || factory == null) return;

            string key = typeof(T).FullName;

            if (!pools.TryGetValue(key, out var stack))
            {
                stack = new Stack<GameObject>(count);
                pools[key] = stack;
            }

            // 池里已有多少算多少，只补差额（直接构造独立实例入栈，避免反复 Get/Release 同一个对象）
            int need = count - stack.Count;
            if (need <= 0) return;

            for (int i = 0; i < need; i++)
            {
                var item = factory();

                if (item == null)
                {
                    Debug.LogError($"[Pool] 预热 {key} 时 factory 返回了 null");
                    break;
                }

                var go = item.gameObject;
                TrackInstanceKey(go, key);
                go.SetActive(false);

                if (poolRoot != null && go.transform.parent != poolRoot)
                {
                    go.transform.SetParent(poolRoot, false);
                }

                createdCounts.TryGetValue(key, out int c);
                createdCounts[key] = c + 1;

                stack.Push(go);
            }
        }

        // ════════════════════════════════════════════════════
        //  诊断
        // ════════════════════════════════════════════════════

        /// <summary>打印每个池的现存 / 曾造数量</summary>
        public string GetStatus()
        {
            var sb = new System.Text.StringBuilder();
            sb.Append("[Pool] ");

            foreach (var pair in pools)
            {
                createdCounts.TryGetValue(pair.Key, out int created);

                // 类型全名太长，只取最后一段（Projectile / EnemyAI ...）
                string shortName = pair.Key;
                int dot = shortName.LastIndexOf('.');
                if (dot >= 0 && dot + 1 < shortName.Length) shortName = shortName.Substring(dot + 1);

                sb.Append($"{shortName}:{pair.Value.Count}/{created}  ");
            }

            return sb.ToString();
        }
    }
}
