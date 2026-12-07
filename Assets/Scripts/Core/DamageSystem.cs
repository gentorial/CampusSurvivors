using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 伤害元素。物理吃防御力，冰/火元素吃元素抗性。
    ///
    /// 【为什么火焰是独立元素而不是复用 Frost】
    ///  敌人表里的「元素抗性」是一列，冰和火共用 —— 这没问题。
    ///  但敌人身上能同时挂「寒冷」和「燃烧」两种状态，
    ///  两者的跳伤、易伤、结束效果完全不同的，
    ///  所以元素类型必须能区分，否则结算时说不清这一下到底在打什么。
    /// </summary>
    public enum ElementType
    {
        Physical = 0,
        Frost = 1,
        Fire = 2,
        Poison = 3,
        Electric = 4,
    }

    /// <summary>伤害来源分类（用于区分手感/特效，不参与减伤计算）</summary>
    public enum DamageType
    {
        Physical = 0,
        Ink = 1,
        Frost = 2,
        Poison = 3,
        Fire = 4,
        Burn = 5,
        Electric = 6,
    }

    /// <summary>
    /// 一次伤害的完整描述。
    ///
    /// 【为什么是 struct】
    ///  同屏上百个敌人、每帧多次命中，用 class 会产生大量 GC 垃圾。
    ///  struct + in 参数 = 零分配。
    ///
    /// 【为什么元素和类型分开】
    ///  设计文档第 10 节：状态伤害不受防御力减伤，但受元素抗性影响。
    ///  所以减伤管线必须知道「这一下是物理还是冰」，光有 Type 不够。
    /// </summary>
    public struct DamageInfo
    {
        public float Amount;

        /// <summary>元素：决定吃防御力还是吃元素抗性</summary>
        public ElementType Element;

        public DamageType Type;
        public GameObject Source;
        public Vector2 HitPoint;
        public Vector2 KnockbackDirection;
        public float KnockbackForce;

        /// <summary>破甲：临时降低目标防御力</summary>
        public float ArmorPierce;

        /// <summary>破甲持续时间（秒）</summary>
        public float ArmorPierceDuration;

        public bool IsCritical;

        /// <summary>是否为地图环境伤害（如电瓶车、脉冲电缆槽），不吃无尽敌人伤害倍率。</summary>
        public bool IsEnvironment;

        /// <summary>持续伤害（毒潭等）：不吃防御力，也不触发暴击</summary>
        public bool IsDot;

        /// <summary>
        /// 触发系数：武器表里的「触发系数」，放大/缩小寒冷、击退等附加效果的概率。
        /// 放在 DamageInfo 里，是因为 TakeDamage 是唯一的伤害入口，
        /// 武器的上下文只能顺着这个 struct 传进来。
        /// </summary>
        public float TriggerFactor;

        public static DamageInfo Create(float amount, GameObject source = null, Vector2 hitPoint = default)
        {
            return new DamageInfo
            {
                Amount = amount,
                Element = ElementType.Physical,
                Type = DamageType.Physical,
                Source = source,
                HitPoint = hitPoint,
                KnockbackDirection = Vector2.zero,
                KnockbackForce = 0f,
                ArmorPierce = 0f,
                ArmorPierceDuration = 0f,
                IsCritical = false,
                IsDot = false,
                TriggerFactor = 1f,
            };
        }

        public static DamageInfo Frost(float amount, GameObject source = null, Vector2 hitPoint = default)
        {
            var info = Create(amount, source, hitPoint);
            info.Element = ElementType.Frost;
            info.Type = DamageType.Frost;
            return info;
        }

        /// <summary>把一个物理伤害按比例拆出冰元素附加部分</summary>
        public static DamageInfo WithFrostPortion(float amount, float frostRatio, GameObject source, Vector2 hitPoint)
        {
            var info = Create(amount, source, hitPoint);
            info.Amount = amount;
            info.FrostPortion = Mathf.Clamp01(frostRatio);
            return info;
        }

        /// <summary>
        /// 冰元素附加比例（0~1）。
        ///
        /// 设计文档根节点：「武器物理伤害的 25% 转为冰元素附加」。
        /// 不是把整下变成冰伤害，而是拆成两段：
        ///   物理部分 = Amount × (1 - FrostPortion)
        ///   冰霜部分 = Amount × FrostPortion
        /// 两段分别按防御力/元素抗性结算，所以「物理抗性」和「元素抗性」都有意义。
        /// </summary>
        public float FrostPortion;

        /// <summary>
        /// 火元素附加比例（0~1）。与 FrostPortion 同一套拆分逻辑。
        ///
        /// 【为什么冰和火是两个独立字段，而不是一个「元素类型 + 比例」】
        ///  冰霜核心和火焰核心可以同时装备，
        ///  一个攻击理论上可以「25% 冰 + 35% 火 + 40% 物理」。
        ///  用单一元素字段就只能二选一，
        ///  而多核心并存是文档明确要求的玩法。
        /// </summary>
        public float FirePortion;

        /// <summary>毒元素附加比例（0~1）。第三个元素通道，规则与冰/火一致。</summary>
        public float PoisonPortion;

        /// <summary>雷元素附加比例（0~1）。第四个元素通道。</summary>
        public float ElectricPortion;

        public static DamageInfo Fire(float amount, GameObject source = null, Vector2 hitPoint = default)
        {
            var info = Create(amount, source, hitPoint);
            info.Element = ElementType.Fire;
            info.Type = DamageType.Fire;
            return info;
        }

        public static DamageInfo Poison(float amount, GameObject source = null, Vector2 hitPoint = default)
        {
            var info = Create(amount, source, hitPoint);
            info.Element = ElementType.Poison;
            info.Type = DamageType.Poison;
            return info;
        }

        public static DamageInfo Electric(float amount, GameObject source = null, Vector2 hitPoint = default)
        {
            var info = Create(amount, source, hitPoint);
            info.Element = ElementType.Electric;
            info.Type = DamageType.Electric;
            return info;
        }

        /// <summary>把一个物理伤害按比例拆出火元素附加部分</summary>
        public static DamageInfo WithFirePortion(float amount, float fireRatio, GameObject source, Vector2 hitPoint)
        {
            var info = Create(amount, source, hitPoint);
            info.Amount = amount;
            info.FirePortion = Mathf.Clamp01(fireRatio);
            return info;
        }
    }

    /// <summary>
    /// 「可受伤」契约。
    ///
    /// 武器只需要知道这个接口，不需要知道打的是敌人还是别的什么。
    /// 这样以后加召唤物、可破坏箱子都不用改武器代码。
    /// </summary>
    public interface IDamageable
    {
        void TakeDamage(in DamageInfo info);
        bool IsAlive { get; }
        Transform Transform { get; }
    }

    /// <summary>
    /// 对象池生命周期回调。
    ///
    /// 【为什么池里的对象不能依赖 OnEnable/OnDisable】
    ///  池会反复 SetActive(true/false)，而 OnEnable 里如果做初始化，
    ///  每次取出都会重跑一遍，容易把状态搞乱（比如计数重复加）。
    ///  显式分成「取出时」和「回收时」两个回调，语义清晰。
    /// </summary>
    public interface IPoolable
    {
        void OnSpawned();
        void OnDespawned();
    }
}
