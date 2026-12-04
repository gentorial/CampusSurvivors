using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 霜甲护盾：分支 4-2 / 4-3 的承载体。
    ///
    /// ════════════════════════════════════════════════════════════
    /// 【为什么单独一个组件，不塞进 PlayerController】
    ///  PlayerController 已经有移动/受伤/经验/升级/经验/天赋 tick，
    ///  再加护盾的「吸收—破裂—再生」三段状态机，那个类就彻底读不动了。
    ///  护盾的职责边界很清楚：抢在扣血之前吸掉伤害，吸干了就爆一次。
    ///  它不需要知道经验、武器、敌人表。
    ///
    /// 【数值来自天赋，不来自代码】
    ///  capacity / 破裂层数 / 破裂伤害 / 破裂半径 全部读 TalentState，
    ///  代码里只保留「怎么运作」，不保留「多强」。
    ///
    /// 【平衡红线】
    ///  护盾不能无限续。
    ///    · 4-2 前两级只给一次性护盾，破了就没有
    ///    · 只有满级才允许再生，且间隔不短
    ///  不给这条限制，「护盾 + 回复 + 冻结回血」叠起来会变成站着不动也打不死，
    ///  那这局就没有失败的可能了。
    /// ════════════════════════════════════════════════════════════
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class IceShield : MonoBehaviour
    {
        /// <summary>护盾视觉排序：压在玩家身上，但不挡 UI</summary>
        private const int VisualSortingOrder = 260;

        /// <summary>当前护盾量</summary>
        public float Current { get; private set; }

        private float flashUntil;

        /// <summary>护盾上限（每次实时读天赋，天赋升级立刻生效）</summary>
        public float Capacity
        {
            get
            {
                var talents = TalentState.Current;

                return talents != null ? Mathf.Max(0f, talents.ShieldCapacity) : 0f;
            }
        }

        public bool HasShield => Current > 0.01f;

        /// <summary>护盾占满的比例 0–1（HUD 用）</summary>
        public float Ratio
        {
            get
            {
                float capacity = Capacity;

                return capacity > 0f ? Mathf.Clamp01(Current / capacity) : 0f;
            }
        }

        private PlayerController player;
        private SpriteRenderer visual;

        /// <summary>下一次可以再生的时间</summary>
        private float nextRechargeTime;

        /// <summary>上次看到的护盾上限：用来判断「刚点出护盾」要立刻给满</summary>
        private float lastCapacity;

        /// <summary>破裂伤害的临时列表，复用避免每次破裂都分配</summary>
        private readonly List<EnemyAI> burstBuffer = new List<EnemyAI>(32);

        /// <summary>上次广播给 HUD 的数值，用来避免每帧重发</summary>
        private float broadcastCurrent = -1f;
        private float broadcastCapacity = -1f;

        public static IceShield Create(PlayerController owner, Transform parent)
        {
            var go = new GameObject("[IceShield]");
            go.transform.SetParent(parent, false);

            var shield = go.AddComponent<IceShield>();
            shield.player = owner;

            return shield;
        }

        private void Update()
        {
            var talents = TalentState.Current;

            float capacity = Capacity;

            if (talents == null || capacity <= 0f)
            {
                if (Current != 0f) Current = 0f;

                lastCapacity = 0f;

                UpdateVisual();

                return;
            }

            // 刚点出护盾（或天赋升级抬高了上限）：立刻补满，
            // 让玩家选完升级面板就能看见盾出现，而不是等一个再生周期。
            if (capacity > lastCapacity + 0.001f)
            {
                Current = capacity;
            }

            lastCapacity = capacity;

            if (Current > capacity) Current = capacity;

            // 再生：只有满级（4-2 第三级）才开
            if (talents.ShieldRecharges && Current < capacity && Time.time >= nextRechargeTime)
            {
                Current = capacity;

                nextRechargeTime = Time.time + Mathf.Max(1f, talents.ShieldRechargeInterval);
            }

            UpdateVisual();
        }

        /// <summary>
        /// 尝试吸收伤害，返回真正被吸掉的数值。
        /// 调用方拿「原伤害 − 返回值」去扣血。
        /// </summary>
        public float Absorb(float damage)
        {
            flashUntil = Time.time + 0.4f;
            return AbsorbInternal(damage);
        }

        private float AbsorbInternal(float damage)
        {
            if (damage <= 0f) return 0f;

            float capacity = Capacity;

            if (capacity <= 0f || Current <= 0f) return 0f;

            float absorbed = Mathf.Min(Current, damage);

            Current -= absorbed;

            UpdateVisual();

            var talents = TalentState.Current;
            float rechargeCd = talents != null ? Mathf.Max(1f, talents.ShieldRechargeInterval) : 6f;

            // 无论是否破盾，受击后都重新开始再生倒计时，防止轻伤后下一帧瞬间回满
            nextRechargeTime = Time.time + rechargeCd;

            if (Current <= 0.01f)
            {
                Current = 0f;

                Break();
            }

            return absorbed;
        }

        /// <summary>护盾破裂：范围寒冷 + 范围冰伤（分支 4-3）</summary>
        private void Break()
        {
            var talents = TalentState.Current;

            if (talents == null) return;

            int coldStacks = talents.ShieldBurstColdStacks;

            float damageRatio = talents.ShieldBurstDamageRatio;

            float radius = Mathf.Max(0.5f, talents.ShieldBurstRadius);

            if (coldStacks <= 0 && damageRatio <= 0f) return;

            var owner = player != null ? player : PlayerController.Instance;

            if (owner == null) return;

            Vector2 center = owner.Position;

            // 视觉：一圈扩散的冰环。玩家得能看懂「刚才发生了什么」，
            // 否则护盾破裂只是个数字变化。
            Vfx.FrostBurst(center, radius);

            EnemyAI.CollectInRadius(center, radius, burstBuffer);

            float power = owner.AttackPower;

            for (int i = 0; i < burstBuffer.Count; i++)
            {
                var enemy = burstBuffer[i];

                if (enemy == null || !enemy.IsAlive) continue;

                if (coldStacks > 0)
                {
                    // canFreeze: true —— 破裂是强控，该冻就冻
                    FrostSystem.AddCold(enemy, coldStacks, true);
                }

                if (damageRatio > 0f)
                {
                    // 冰伤：无视防御、只吃元素抗性，和冰爆走同一条通道
                    enemy.TakeFrostDamage(power * damageRatio, owner.gameObject);
                }
            }
        }

        private void UpdateVisual()
        {
            float capacity = Capacity;

            // HUD 只在数值真的变了才刷新：每帧广播会让 UI 每帧重建字符串，
            // 这条路径在战斗里每帧都会走到，白白产生垃圾。
            if (!Mathf.Approximately(capacity, broadcastCapacity)
                || !Mathf.Approximately(Current, broadcastCurrent))
            {
                broadcastCapacity = capacity;
                broadcastCurrent = Current;

                GameEvents.RaiseShieldChanged(Current, capacity);
            }

            // 平时完全不画圈：只在刚吸收伤害的 0.4 秒内闪一下。
            // 否则玩家脚下会一直挂一圈蓝环，看上去就像"地图中心的圆圈"。
            bool flashing = Time.time < flashUntil;

            if (!flashing || capacity <= 0f || Current <= 0.01f)
            {
                if (visual != null) visual.enabled = false;

                return;
            }

            if (visual == null) CreateVisual();

            if (visual == null) return;

            visual.enabled = true;

            if (player != null) transform.position = new Vector3(player.Position.x, player.Position.y, 0f);

            float ratio = Ratio;

            // 越薄越透明；快破的时候闪，提醒玩家该躲了
            float alpha = Mathf.Lerp(0.10f, 0.50f, ratio);

            if (ratio < 0.3f && ratio > 0f)
            {
                alpha *= 0.6f + 0.4f * Mathf.Abs(Mathf.Sin(Time.time * 12f));
            }

            visual.color = new Color(0.58f, 0.86f, 1f, alpha);
        }

        private void CreateVisual()
        {
            var tree = GameBootstrap.Instance != null ? GameBootstrap.Instance.TalentTree : null;

            float scale = tree != null ? Mathf.Max(0.5f, tree.shieldVisualScale) : 1.9f;

            float radius = player != null ? player.Radius : 0.32f;

            // Ring 精灵是 1 米见方，所以直径 = 半径 × 2 × 倍率
            visual = SpriteFactory.CreateVisual(
                "ShieldRing", transform, SpriteFactory.Ring,
                new Color(0.58f, 0.86f, 1f, 0.35f), VisualSortingOrder);

            if (visual != null)
            {
                visual.transform.localScale = Vector3.one * (radius * 2f * scale);
            }
        }
    }
}
