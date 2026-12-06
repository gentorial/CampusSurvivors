using System;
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
    /// Boss 行为组件公共基类：
    ///   · 集中注册表（AttachForId）：按 enemyId 自动挂载对应 Boss 组件
    ///   · 统一生命周期清理（OnBossCleanup + 重入保护）：子类无需同时重写 OnEnemyDespawn 和 OnDestroy
    ///   · 控场检查（CanAct）、危害体与池化地面追踪（TrackHazard / TrackHazardZone）
    ///   · 通用视觉与伤害脚手架（SpawnTrackedSprite / MakeBar / PlaceBar / DamagePlayerInRadius / DamagePlayerInCone）
    /// 只清理显式登记的危害体，绝不破坏 EnemyAI 自身的 Visual/Shadow 子节点。
    /// </summary>
    public abstract class BossAttachmentBase : MonoBehaviour, IEnemyAttachment
    {
        private struct TrackedZone
        {
            public GroundZone Zone;
            public uint SpawnId;
        }

        private static readonly Dictionary<string, Action<EnemyAI>> BossRegistry =
            new Dictionary<string, Action<EnemyAI>>(6)
            {
                { "Enemy_A_BOSS_001", ReviewBoss.Attach },
                { "Enemy_B_BOSS_001", PigeonBoss.Attach },
                { "Enemy_C_BOSS_001", StatueBoss.Attach },
                { "Enemy_D_BOSS_001", CanteenBoss.Attach },
                { "Enemy_E_BOSS_001", SoccerBoss.Attach },
                { "Enemy_F_BOSS_001", KtxBoss.Attach },
            };

        /// <summary>根据敌人的 enemyId 自动挂载对应的 Boss 行为组件。</summary>
        public static void AttachForId(EnemyAI enemy)
        {
            if (enemy == null || enemy.Config == null || string.IsNullOrEmpty(enemy.Config.enemyId)) return;

            if (BossRegistry.TryGetValue(enemy.Config.enemyId, out var attach))
            {
                attach(enemy);
            }
        }

        protected EnemyAI boss;
        private readonly List<GameObject> trackedHazards = new List<GameObject>(16);
        private readonly List<TrackedZone> trackedZones = new List<TrackedZone>(16);
        private bool cleanedUp;

        protected void BindBoss(EnemyAI target)
        {
            boss = target;
            cleanedUp = false;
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

        // ══════════════════ 危害体追踪 ══════════════════

        /// <summary>登记 Boss 生成的非池化危害体/视觉节点，自动挂入 TransientRoot 并随 Boss 回池销毁。</summary>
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

        /// <summary>登记 Boss 生成的池化 GroundZone（带生成代号，回池时绝不误收已被复用给他人的区域）。</summary>
        protected GroundZone TrackHazardZone(GroundZone zone)
        {
            if (zone == null) return null;

            trackedZones.Add(new TrackedZone { Zone = zone, SpawnId = zone.SpawnId });
            return zone;
        }

        /// <summary>清理已经自行销毁或已归还对象池的引用。</summary>
        protected void PruneHazards()
        {
            for (int i = trackedHazards.Count - 1; i >= 0; i--)
            {
                if (trackedHazards[i] == null) trackedHazards.RemoveAt(i);
            }

            for (int i = trackedZones.Count - 1; i >= 0; i--)
            {
                var tz = trackedZones[i];
                if (tz.Zone == null || !tz.Zone.gameObject.activeInHierarchy || tz.Zone.SpawnId != tz.SpawnId)
                {
                    trackedZones.RemoveAt(i);
                }
            }
        }

        /// <summary>立刻停用并销毁非池化危害体，回收仍属于本 Boss 的池化地面区域。</summary>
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

            for (int i = trackedZones.Count - 1; i >= 0; i--)
            {
                var tz = trackedZones[i];
                if (tz.Zone != null && tz.Zone.gameObject.activeInHierarchy && tz.Zone.SpawnId == tz.SpawnId)
                {
                    tz.Zone.Recycle();
                }
            }

            trackedZones.Clear();
        }

        // ══════════════════ 通用视觉脚手架 ══════════════════

        /// <summary>生成一个按米数缩放（ArtResolver.FitToSize）的追踪精灵对象。</summary>
        protected SpriteRenderer SpawnTrackedSprite(
            string name, Sprite sprite, Vector2 position, float sizeMeters,
            Color color, int sortingOrder, float rotationDeg = 0f)
        {
            if (sprite == null) return null;

            var go = new GameObject(name);
            go.transform.position = new Vector3(position.x, position.y, 0f);
            if (rotationDeg != 0f) go.transform.rotation = Quaternion.Euler(0f, 0f, rotationDeg);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = sortingOrder;

            if (sizeMeters > 0f) ArtResolver.FitToSize(sr, sizeMeters);

            TrackHazard(go);
            return sr;
        }

        /// <summary>创建一条程序化矩形条（激光束 / 瞄准线 / 预警带 / 电弧墙），并纳入清理追踪。</summary>
        protected SpriteRenderer MakeBar(
            string name, int sortingOrder, Color color, Transform parent = null, bool startActive = false)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = SpriteFactory.Square;
            sr.color = color;
            sr.sortingOrder = sortingOrder;

            go.SetActive(startActive);
            TrackHazard(go, attachToTransientRoot: parent == null);
            return sr;
        }

        /// <summary>把矩形条摆放到 center、朝向 dir、长 length 宽 width 并着色。</summary>
        protected static void PlaceBar(
            SpriteRenderer sr, Vector2 center, Vector2 dir, float length, float width, Color color)
        {
            if (sr == null) return;

            sr.transform.position = new Vector3(center.x, center.y, 0f);
            sr.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
            ScaleBox(sr, length, width);
            sr.color = color;
        }

        /// <summary>按世界单位宽/高缩放任意 SpriteRenderer。</summary>
        protected static void ScaleBox(SpriteRenderer sr, float width, float height)
        {
            if (sr == null || sr.sprite == null) return;

            var b = sr.sprite.bounds.size;
            float sx = b.x > 0.001f ? width / b.x : width;
            float sy = b.y > 0.001f ? height / b.y : height;
            sr.transform.localScale = new Vector3(sx, sy, 1f);
        }

        // ══════════════════ 通用伤害判定 ══════════════════

        /// <summary>圆形范围伤害判定：玩家在 radius（可选叠加玩家半径）内时造成伤害。</summary>
        protected bool DamagePlayerInRadius(Vector2 center, float radius, float damage, bool includePlayerRadius = false)
        {
            return TryDamagePlayerInRadius(center, radius, damage,
                boss != null ? boss.gameObject : gameObject, includePlayerRadius);
        }

        /// <summary>静态圆形伤害判定（供 ShockWave 等独立附属脚本共用）。</summary>
        public static bool TryDamagePlayerInRadius(
            Vector2 center, float radius, float damage, GameObject source, bool includePlayerRadius = false)
        {
            var player = PlayerController.Instance;
            if (player == null || !player.IsAlive) return false;

            float limit = includePlayerRadius ? radius + player.Radius : radius;
            if ((player.Position - center).sqrMagnitude > limit * limit) return false;

            player.TakeDamage(DamageInfo.Create(damage, source, center));
            return true;
        }

        /// <summary>扇形范围伤害判定：玩家距离 ≤ radius 且夹角 ≤ halfAngleDeg 时造成伤害。</summary>
        protected bool DamagePlayerInCone(
            Vector2 origin, Vector2 direction, float radius, float halfAngleDeg, float damage)
        {
            var player = PlayerController.Instance;
            if (player == null || !player.IsAlive) return false;

            Vector2 d = player.Position - origin;
            if (d.sqrMagnitude > radius * radius) return false;
            if (d.sqrMagnitude > 0.0001f && Vector2.Angle(direction, d) > halfAngleDeg) return false;

            player.TakeDamage(DamageInfo.Create(damage, boss != null ? boss.gameObject : gameObject, origin));
            return true;
        }

        // ══════════════════ 统一生命周期清理 ══════════════════

        /// <summary>子类覆写此钩子即可同时响应回池与销毁（自动防重入、自动停协程与清危害体）。</summary>
        protected virtual void OnBossCleanup() { }

        private void RunCleanup()
        {
            if (cleanedUp) return;
            cleanedUp = true;

            StopAllCoroutines();
            OnBossCleanup();
            ClearHazards();
        }

        public virtual void OnEnemyDespawn() => RunCleanup();

        protected virtual void OnDestroy() => RunCleanup();
    }
}
