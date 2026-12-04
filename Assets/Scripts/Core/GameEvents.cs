using System;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 全局事件总线。
    ///
    /// ════════════════════════════════════════════════════════════
    /// 【为什么用静态 Action 而不是让 UI 直接抓玩家引用】
    ///  1. UI 不需要知道玩家是谁，玩家也不需要知道 UI 存在
    ///  2. 以后加小地图、成就、音效，都只需要再订阅一次，不改任何已有代码
    ///  3. 数据流单向：逻辑层发事件 → 表现层消费
    ///
    /// 【静态事件的坑，必须处理】
    ///  静态字段不会因为「进入播放模式」而自动清空 ——
    ///  如果项目关掉了 Domain Reload（Enter Play Mode Options），
    ///  上一局订阅的委托会残留，导致：
    ///    · 一个事件被调用多次
    ///    · 已销毁的 UI 收到回调 → MissingReferenceException
    ///  所以下面用 SubsystemRegistration 强行清空一次。
    /// ════════════════════════════════════════════════════════════
    /// </summary>
    public static class GameEvents
    {
        /// <summary>玩家血量变化：(当前, 最大)</summary>
        public static event Action<float, float> HealthChanged;

        /// <summary>护盾变化：(当前护盾, 护盾上限)。上限 0 表示没点霜甲</summary>
        public static event Action<float, float> ShieldChanged;

        /// <summary>经验变化：(当前等级内经验, 等级, 升级所需经验)</summary>
        public static event Action<float, int, float> ExperienceChanged;

        /// <summary>
        /// 升级：(新等级, 剩余经验, 所需经验)
        /// </summary>
        public static event Action<int, float, float> LevelUp;

        /// <summary>击杀数 / 当前存活敌人数变化</summary>
        public static event Action<int, int> KillCountChanged;


        /// <summary>武器栏变化：装备了新武器 / 武器升级</summary>
        public static event Action WeaponsChanged;

        /// <summary>这一局的进度文案变化（第几波 / BOSS 倒计时）</summary>
        public static event Action<string> RunStatusChanged;

        /// <summary>击杀 BOSS 通关</summary>
        public static event Action RunCleared;

        /// <summary>玩家死亡</summary>
        public static event Action PlayerDied;

        /// <summary>本局已进行时间（每秒一次，给 HUD 计时用）</summary>
        public static event Action<float> ElapsedTimeChanged;




        // ════════════════════════════════════════════════════
        //  派发
        // ════════════════════════════════════════════════════

        public static void RaiseHealthChanged(float current, float max) => HealthChanged?.Invoke(current, max);

        public static void RaiseShieldChanged(float current, float max) => ShieldChanged?.Invoke(current, max);

        public static void RaiseExperienceChanged(float intoLevel, int level, float xpToNext)
            => ExperienceChanged?.Invoke(intoLevel, level, xpToNext);

        public static void RaiseLevelUp(int newLevel, float intoLevel, float xpToNext)
            => LevelUp?.Invoke(newLevel, intoLevel, xpToNext);

        public static void RaiseKillCountChanged(int kills, int aliveEnemies)
            => KillCountChanged?.Invoke(kills, aliveEnemies);

    
        public static void RaiseWeaponsChanged() => WeaponsChanged?.Invoke();

        public static void RaiseRunStatusChanged(string status) => RunStatusChanged?.Invoke(status);

        public static void RaiseRunCleared() => RunCleared?.Invoke();

        public static void RaisePlayerDied() => PlayerDied?.Invoke();

        public static void RaiseElapsedTimeChanged(float seconds) => ElapsedTimeChanged?.Invoke(seconds);

    
    
    
        // ════════════════════════════════════════════════════
        //  清空
        // ════════════════════════════════════════════════════

        /// <summary>
        /// 清空所有订阅。
        ///
        /// 【什么时候需要手动调用】
        ///  「按 R 重开」是原地销毁再重建，不走场景重载。
        ///  此时旧的 HUD / 升级面板会被销毁，但它们订阅的委托还挂在静态事件上。
        ///  如果不先清空，下一次广播就会调到已销毁的对象 → MissingReferenceException。
        /// </summary>
        public static void ClearAll()
        {
            HealthChanged = null;
            ShieldChanged = null;
            ExperienceChanged = null;
            LevelUp = null;
            KillCountChanged = null;
                WeaponsChanged = null;
            RunStatusChanged = null;
            RunCleared = null;
            PlayerDied = null;
            ElapsedTimeChanged = null;
                    }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetAll()
        {
            ClearAll();
        }
    }
}
