using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 暂停管理：多个面板可能同时要求暂停，谁也不能擅自恢复。
    ///
    /// ════════════════════════════════════════════════════════════
    /// 【为什么不能各自记一个 previousTimeScale】
    ///  每个面板「打开时记住当前值、关闭时还原」的写法在**嵌套**时必崩：
    ///
    ///    升级面板打开   previous=1，设为 0
    ///    选武器窗口打开  previous=0，设为 0     ← 它记下的是 0
    ///    升级面板关闭   还原 1                 ← 以为自己是最后一层
    ///    选武器窗口关闭 还原 0                 ← 游戏永久卡住
    ///
    ///  两个面板对「谁是最外层」的判断都错了。
    ///  改成引用计数：谁要求暂停谁登记，全部撤销后才恢复。
    ///  这样打开/关闭顺序完全不影响结果。
    ///
    /// 【为什么用 HashSet 而不是计数】
    ///  同一个面板可能被重复 Push（比如异常路径），
    ///  用计数会泄露；按 owner 去重能保证一个面板只占一票。
    /// ════════════════════════════════════════════════════════════
    /// </summary>
    public static class GamePause
    {
        private static readonly HashSet<Object> owners = new HashSet<Object>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            owners.Clear();
        }

        /// <summary>当前是否有面板在要求暂停（自动剔除已销毁的 Unity Object）</summary>
        public static bool IsPaused
        {
            get
            {
                PruneDestroyed();
                return owners.Count > 0;
            }
        }

        /// <summary>请求暂停。owner 传面板自己（MonoBehaviour）。</summary>
        public static void Push(Object owner)
        {
            PruneDestroyed();

            if (owner == null) return;

            if (!owners.Add(owner)) return;

            Apply();
        }

        /// <summary>撤销暂停请求。</summary>
        public static void Pop(Object owner)
        {
            bool pruned = PruneDestroyed();
            bool removed = !ReferenceEquals(owner, null) && owners.Remove(owner);

            if (!pruned && !removed) return;

            Apply();
        }

        private static bool PruneDestroyed()
        {
            if (owners.Count == 0) return false;

            int before = owners.Count;
            owners.RemoveWhere(o => o == null);
            return owners.Count != before;
        }

        /// <summary>强制清空（重开一局时用，避免残留的 owner 把新局卡住）</summary>
        public static void Clear()
        {
            owners.Clear();
            UiModalStack.ResetStackOnly();

            Time.timeScale = 1f;
        }

        private static void Apply()
        {
            Time.timeScale = owners.Count > 0 ? 0f : 1f;
        }
    }
}
