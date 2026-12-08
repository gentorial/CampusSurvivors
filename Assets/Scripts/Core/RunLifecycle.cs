using System;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 一局游戏的生命周期与临时物体容器（唯一权威来源）。
    ///
    /// 【根因消除】
    ///  旧代码把特效、Boss 技能残留、回旋镖、C4 散落到场景根节点（parent = null），
    ///  再在 GameBootstrap / MapManager / StatueMechanic 里用 FindObjectsByType&lt;Transform&gt;()
    ///  按硬编码名字前缀扫描删除；同时 6 个局部机制单例错误使用 DontDestroyOnLoad，
    ///  在原地重开（无 LoadScene）时变成僵尸物体。
    ///
    ///  本类统一提供：
    ///   1. TransientRoot：所有局内临时投射物/区域/Boss 技能残留/VFX 挂在同一个父节点下，
    ///      换图或重开时 ClearTransients() 一行禁用并销毁整棵子树，O(1) 且永不漏删；
    ///   2. AttachRunScoped：局内单例挂到 GameBootstrap 下（仅无 Bootstrap 时才回退 DontDestroyOnLoad），
    ///      重开时自动随子树清理，彻底消灭僵尸单例；
    ///   3. OnRunReset：统一静态状态复位事件，避免到处复制静态清理清单。
    /// </summary>
    public static class RunLifecycle
    {
        private static Transform transientRoot;

        /// <summary>重开一局时广播，供有静态缓存的系统自行归零。</summary>
        public static event Action OnRunReset;

        /// <summary>换图/进无尽/重开清理瞬态物体时广播，供挂在 ObjectPoolManager 下的池化弹幕/地面/特效统一回收。</summary>
        public static event Action OnClearTransients;

        /// <summary>幂等登记单局静态复位回调（避免重复订阅）。</summary>
        public static void RegisterReset(Action handler)
        {
            if (handler == null) return;
            OnRunReset -= handler;
            OnRunReset += handler;
        }

        /// <summary>幂等登记瞬态池化对象清理回调（换图、进无尽与重开均会触发）。</summary>
        public static void RegisterTransientCleaner(Action handler)
        {
            if (handler == null) return;
            OnClearTransients -= handler;
            OnClearTransients += handler;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            transientRoot = null;
            OnRunReset = null;
            OnClearTransients = null;
        }

        /// <summary>
        /// 当前局的临时物体根节点（懒创建，自动挂在 MapManager 或 GameBootstrap 下）。
        /// </summary>
        public static Transform TransientRoot
        {
            get
            {
                if (transientRoot != null) return transientRoot;

                var go = new GameObject("[Transients]");

                if (MapManager.Instance != null)
                {
                    go.transform.SetParent(MapManager.Instance.transform, false);
                }
                else if (GameBootstrap.Instance != null)
                {
                    go.transform.SetParent(GameBootstrap.Instance.transform, false);
                }

                transientRoot = go.transform;
                return transientRoot;
            }
        }

        /// <summary>把临时危害体/特效/投影挂到 TransientRoot 下，换图和重开时统一回收。</summary>
        public static GameObject AttachTransient(GameObject go, bool worldPositionStays = true)
        {
            if (go == null) return null;

            go.transform.SetParent(TransientRoot, worldPositionStays);
            return go;
        }

        /// <summary>把组件所在 GameObject 挂到 TransientRoot 下。</summary>
        public static T AttachTransient<T>(T component, bool worldPositionStays = true) where T : Component
        {
            if (component == null) return null;

            component.transform.SetParent(TransientRoot, worldPositionStays);
            return component;
        }

        /// <summary>
        /// 立刻停用并销毁当前所有临时物体，并重置容器引用。
        /// 先 SetActive(false) 确保同一帧内不会再执行任何 Update / 伤害判定。
        /// </summary>
        public static void ClearTransients()
        {
            OnClearTransients?.Invoke();

            var old = transientRoot;
            transientRoot = null;

            if (old == null) return;

            old.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(old.gameObject);
        }

        /// <summary>
        /// 标记为跨局常驻对象（仅限平台桥接等与对局生命周期无关的底层对象）。
        /// 集中收口在 RunLifecycle 内，避免业务代码散落 DontDestroyOnLoad。
        /// </summary>
        public static void MarkPersistent(GameObject go)
        {
            if (go != null && Application.isPlaying)
            {
                UnityEngine.Object.DontDestroyOnLoad(go);
            }
        }

        /// <summary>
        /// 挂载「随单局生命周期存在」的系统单例（跑圈 / 雕像 / 樱花树 / 餐桌 / 遮挡淡出 / 结算覆盖）。
        /// 只要存在 GameBootstrap，就挂在它下面随重开自动销毁；
        /// 仅在孤立单元测试（无 Bootstrap）时才回退为 DontDestroyOnLoad。
        /// </summary>
        public static void AttachRunScoped(GameObject go)
        {
            if (go == null) return;

            if (GameBootstrap.Instance != null)
            {
                go.transform.SetParent(GameBootstrap.Instance.transform, false);
            }
            else
            {
                UnityEngine.Object.DontDestroyOnLoad(go);
            }
        }

        /// <summary>懒创建随单局生命周期存在的组件单例，消灭各机制类重复的 EnsureInstance 样板。</summary>
        public static T EnsureRunScoped<T>(ref T instance, string objectName = null) where T : Component
        {
            if (instance != null) return instance;

            var go = new GameObject(string.IsNullOrEmpty(objectName) ? $"[{typeof(T).Name}]" : objectName);
            AttachRunScoped(go);
            instance = go.AddComponent<T>();
            return instance;
        }

        /// <summary>广播单局复位，清理临时物体、UI 模态栈与已注册的静态缓存。</summary>
        public static void ResetRun()
        {
            ClearTransients();
            UiModalStack.Clear();
            OnRunReset?.Invoke();
        }
    }
}
