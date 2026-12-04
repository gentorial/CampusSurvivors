using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 全局 UI 模态面板焦点栈 + 暂停同步 + Esc 唯一消费仲裁。
    ///
    /// 【根因消除】
    ///  旧代码中 HudButtons / BackpackPanel / TalentPanel / PartAssignPanel /
    ///  WeaponSwapPanel / RelicPanel / GameMenu / EndOverlay 各自维护一套互不相同的
    ///  OtherPanelOpen() / CanOpen() / IsAnyModalOpen() / EscConsumedFrame 补丁，
    ///  导致新增面板遗漏检查、同帧按 Esc 既关子面板又弹暂停、以及主菜单子页不响应 Esc。
    ///
    ///  现在所有模态面板统一在打开时 Push、关闭时 Pop：
    ///   · 自动同步 GamePause（并自动清理已销毁的 Unity Object）；
    ///   · IsAnyOpen / IsAnySubModalOpen 作为唯一真相来源；
    ///   · TryConsumeEscape(owner) 保证同一帧只有栈顶面板能消费 Esc。
    /// </summary>
    public static class UiModalStack
    {
        private struct Entry
        {
            public Object Owner;
            public bool IsSubModal;
            public bool PausesGame;
        }

        private static readonly List<Entry> stack = new List<Entry>(8);
        private static int escConsumedFrame = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            stack.Clear();
            escConsumedFrame = -1;
        }

        /// <summary>当前栈中是否有任意打开的模态面板。</summary>
        public static bool IsAnyOpen
        {
            get
            {
                PruneDestroyed();
                return stack.Count > 0;
            }
        }

        /// <summary>当前栈中是否有二级选择面板（装配件 / 换武器等，供升级流程让位）。</summary>
        public static bool IsAnySubModalOpen
        {
            get
            {
                PruneDestroyed();

                for (int i = 0; i < stack.Count; i++)
                {
                    if (stack[i].IsSubModal) return true;
                }

                return false;
            }
        }

        /// <summary>当前栈顶面板对象（无面板时为 null）。</summary>
        public static Object TopOwner
        {
            get
            {
                PruneDestroyed();
                return stack.Count > 0 ? stack[stack.Count - 1].Owner : null;
            }
        }

        /// <summary>本帧是否已有面板消费了 Esc。</summary>
        public static bool WasEscapeConsumedThisFrame => escConsumedFrame == Time.frameCount;

        /// <summary>登记模态面板入栈（若已在栈中则刷新参数并移至栈顶）。</summary>
        public static void Push(Object owner, bool isSubModal = false, bool pausesGame = true)
        {
            PruneDestroyed();

            if (owner == null) return;

            bool hadPause = false;

            for (int i = stack.Count - 1; i >= 0; i--)
            {
                if (ReferenceEquals(stack[i].Owner, owner))
                {
                    hadPause = stack[i].PausesGame;
                    stack.RemoveAt(i);
                }
            }

            stack.Add(new Entry
            {
                Owner = owner,
                IsSubModal = isSubModal,
                PausesGame = pausesGame,
            });

            if (pausesGame) GamePause.Push(owner);
            else if (hadPause) GamePause.Pop(owner);
        }

        /// <summary>模态面板关闭时出栈，并自动撤销它对应的暂停请求。</summary>
        public static void Pop(Object owner)
        {
            PruneDestroyed();

            if (ReferenceEquals(owner, null)) return;

            bool hadPause = false;

            for (int i = stack.Count - 1; i >= 0; i--)
            {
                if (ReferenceEquals(stack[i].Owner, owner))
                {
                    if (stack[i].PausesGame) hadPause = true;
                    stack.RemoveAt(i);
                }
            }

            if (hadPause) GamePause.Pop(owner);
        }

        /// <summary>指定面板当前是否在模态栈中。</summary>
        public static bool IsOpen(Object owner)
        {
            PruneDestroyed();

            if (owner == null) return false;

            for (int i = 0; i < stack.Count; i++)
            {
                if (ReferenceEquals(stack[i].Owner, owner)) return true;
            }

            return false;
        }

        /// <summary>除了指定 owner 之外，是否还有其它模态面板打开。</summary>
        public static bool HasOtherOpen(Object excludedOwner)
        {
            PruneDestroyed();

            for (int i = 0; i < stack.Count; i++)
            {
                if (!ReferenceEquals(stack[i].Owner, excludedOwner)) return true;
            }

            return false;
        }

        /// <summary>指定面板是否是当前模态栈顶（拥有 Esc 响应权）。</summary>
        public static bool IsTop(Object owner)
        {
            PruneDestroyed();
            return owner != null && stack.Count > 0 && ReferenceEquals(stack[stack.Count - 1].Owner, owner);
        }

        /// <summary>标记本帧 Esc 已被消费（同一帧内后续组件不再重复响应 Esc）。</summary>
        public static void ConsumeEscape()
        {
            escConsumedFrame = Time.frameCount;
        }

        /// <summary>
        /// 尝试为栈顶面板消费一次 Esc 按键：
        /// 只有当 owner 是当前栈顶且本帧尚未消费过 Esc 时返回 true。
        /// </summary>
        public static bool TryConsumeEscape(Object owner)
        {
            if (WasEscapeConsumedThisFrame) return false;
            if (!IsTop(owner)) return false;
            if (!Input.GetKeyDown(KeyCode.Escape)) return false;

            ConsumeEscape();
            return true;
        }

        /// <summary>
        /// 无任何模态面板打开时，尝试消费 Esc（用于打开暂停菜单）。
        /// </summary>
        public static bool TryConsumeEscapeWhenIdle()
        {
            if (WasEscapeConsumedThisFrame) return false;
            if (IsAnyOpen) return false;
            if (!Input.GetKeyDown(KeyCode.Escape)) return false;

            ConsumeEscape();
            return true;
        }

        /// <summary>重开/切场景时强制清空模态栈。</summary>
        public static void Clear()
        {
            for (int i = stack.Count - 1; i >= 0; i--)
            {
                if (stack[i].PausesGame && !ReferenceEquals(stack[i].Owner, null))
                {
                    GamePause.Pop(stack[i].Owner);
                }
            }

            stack.Clear();
            escConsumedFrame = -1;
        }

        /// <summary>由 GamePause.Clear() 同步清空栈条目（不回环调用 GamePause.Pop）。</summary>
        internal static void ResetStackOnly()
        {
            stack.Clear();
            escConsumedFrame = -1;
        }

        private static void PruneDestroyed()
        {
            for (int i = stack.Count - 1; i >= 0; i--)
            {
                if (stack[i].Owner == null)
                {
                    stack.RemoveAt(i);
                }
            }
        }
    }
}
