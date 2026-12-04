using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 挂在池化 EnemyAI（或其子节点）上的动态行为/视觉扩展契约。
    ///
    /// 【根因消除】
    ///  旧代码中 EnemyAI.ClearBossComponents() 硬编码了 9 个具体类型名，
    ///  每新增一个 Boss/特殊小怪脚本，一旦漏加进清单就会在对象池复用时静默串台。
    ///  现在 EnemyAI.OnDespawned() 统一扫描并清理所有 IEnemyAttachment，
    ///  任何新挂件只要实现本接口就能在回池瞬间同步回调并卸载。
    /// </summary>
    public interface IEnemyAttachment
    {
        /// <summary>敌人回池或死亡卸载前同步调用，用于停止协程并清理自建危害体。</summary>
        void OnEnemyDespawn();
    }

    /// <summary>
    /// Boss 行为组件公共基类：统一持有 EnemyAI 引用、控场检查（冻结/沉默/晕眩）与危害体追踪清理。
    /// 只清理通过 TrackHazard 注册的外部危害体，绝不破坏 EnemyAI 自身的 Visual/Shadow 子节点。
    /// </summary>
    public abstract class BossAttachmentBase : MonoBehaviour, IEnemyAttachment
    {
        protected EnemyAI boss;
        private readonly List<GameObject> trackedHazards = new List<GameObject>(16);

        protected void BindBoss(EnemyAI target)
        {
            boss = target;
        }

        /// <summary>Boss 当前是否允许执行技能推进（存活、未控场且玩家存活）。</summary>
        protected bool CanAct(bool ignoreStunned = false)
        {
            if (boss == null || !boss.IsAlive) return false;
            if (boss.IsFrozen || boss.IsSilenced) return false;
            if (!ignoreStunned && boss.Stunned) return false;

            var player = PlayerController.Instance;
            return player != null && player.IsAlive;
        }

        /// <summary>登记 Boss 生成的临时危害体/特效，自动挂入 RunLifecycle.TransientRoot 并随 Boss 回池销毁。</summary>
        protected GameObject TrackHazard(GameObject go, bool attachToTransientRoot = true)
        {
            if (go == null) return null;

            if (attachToTransientRoot && go.transform.parent == null)
            {
                RunLifecycle.AttachTransient(go, true);
            }

            trackedHazards.Add(go);
            return go;
        }

        /// <summary>清理已经自行销毁的危害体空引用。</summary>
        protected void PruneHazards()
        {
            for (int i = trackedHazards.Count - 1; i >= 0; i--)
            {
                if (trackedHazards[i] == null) trackedHazards.RemoveAt(i);
            }
        }

        /// <summary>立刻停用并销毁所有登记的危害体。</summary>
        protected void ClearHazards()
        {
            for (int i = trackedHazards.Count - 1; i >= 0; i--)
            {
                var h = trackedHazards[i];
                if (h == null) continue;

                h.SetActive(false);
                Destroy(h);
            }

            trackedHazards.Clear();
        }

        public virtual void OnEnemyDespawn()
        {
            StopAllCoroutines();
            ClearHazards();
        }

        protected virtual void OnDestroy()
        {
            StopAllCoroutines();
            ClearHazards();
        }
    }
}
