using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 技能注册表：id → SkillConfig。
    ///
    /// 【为什么需要它】
    ///  敌人表里只写了 "Enemy_skill_1" 这样的字符串 id，
    ///  敌人自己不知道该去哪找资产。启动时把所有技能资产注册进来，
    ///  运行时按 id 查一次就够（查表比 Resources.Load 快几个数量级）。
    ///
    /// 找不到时返回 null，敌人会安静地跳过这个技能 ——
    /// 比起抛异常把整个 Update 打断，缺一个技能应该只是"这个敌人变笨了"。
    /// </summary>
    public static class SkillLibrary
    {
        private static readonly Dictionary<string, SkillConfig> Map =
            new Dictionary<string, SkillConfig>(32);

        public static int Count => Map.Count;

        public static void Register(SkillConfig skill)
        {
            if (skill == null || string.IsNullOrEmpty(skill.skillId)) return;

            Map[skill.skillId] = skill;
        }

        public static void RegisterAll(SkillConfig[] skills)
        {
            if (skills == null) return;

            for (int i = 0; i < skills.Length; i++) Register(skills[i]);
        }

        public static SkillConfig Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;

            return Map.TryGetValue(id, out var skill) ? skill : null;
        }

        public static void Clear()
        {
            Map.Clear();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            Map.Clear();
        }
    }
}
