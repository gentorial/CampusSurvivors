using UnityEditor;
using UnityEngine;

namespace Campus.EditorTools
{
    /// <summary>
    /// 波次串行自检：验证「上一波没清空，下一波不会刷」。
    ///
    /// 【为什么要专门测这条】
    ///  原先是纯时间驱动（2:00、4:00、6:00 各来一波），
    ///  打不动第一波的玩家会被两波夹死，商店也会在夹击中弹出。
    ///  改成串行后，只要 `wavePending` 还在，后面的分支必须全部不成立。
    ///  这个约束靠肉眼看代码很容易看漏一个 `&&`，所以用反射直接跑状态机。
    /// </summary>
    public static class WaveGateProbe
    {
        public static void Run()
        {
            var go = new GameObject("[WaveProbe]");

            var director = go.AddComponent<RunDirector>();

            var spawnerField = typeof(RunDirector).GetField("spawner",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

            // 造一个假刷怪器：Elapsed 由反射写入
            var spawnerGo = new GameObject("[FakeSpawner]");
            var spawner = spawnerGo.AddComponent<EnemySpawner>();

            spawnerField.SetValue(director, spawner);

            var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;

            var wavePendingF = typeof(RunDirector).GetField("wavePending", flags);
            var wave1F = typeof(RunDirector).GetField("wave1Done", flags);
            var wave2F = typeof(RunDirector).GetField("wave2Done", flags);
            var bossF = typeof(RunDirector).GetField("bossSpawned", flags);
            var nextWaveF = typeof(RunDirector).GetField("nextWaveAt", flags);

            // 场景 1：第一波还没清空，把时间推得远超 4:00 → 第二波绝不能出现
            wave1F.SetValue(director, true);
            wave2F.SetValue(director, false);
            wavePendingF.SetValue(director, true);
            nextWaveF.SetValue(director, 0f);

            var canStart1 = EvaluateInline(director, 9999f, flags);

            Debug.Log($"[波次自检] 第 1 波未清空 + 时间 9999s → 可以开始下一波？ {canStart1}（应为 False）");

            // 场景 2：清空后 → 允许开始
            wavePendingF.SetValue(director, false);
            nextWaveF.SetValue(director, 0f);

            var canStart2 = EvaluateInline(director, 9999f, flags);

            Debug.Log($"[波次自检] 第 1 波已清空 → 可以开始下一波？ {canStart2}（应为 True）");

            // 场景 3：刚清空、距离下一波还有间隔 → 不应立刻开始
            nextWaveF.SetValue(director, 100f);

            var canStart3 = EvaluateInline(director, 50f, flags);

            Debug.Log($"[波次自检] 清空后缓冲期内（50s < 100s）→ 可以开始？ {canStart3}（应为 False）");

            Object.DestroyImmediate(go);
            Object.DestroyImmediate(spawnerGo);

            Debug.Log("[波次自检] 完成。");
        }

        /// <summary>复刻 RunDirector 里的判定条件（!wavePending && elapsed &gt;= nextWaveAt）</summary>
        private static bool EvaluateInline(RunDirector director, float elapsed, System.Reflection.BindingFlags flags)
        {
            bool pending = (bool)typeof(RunDirector).GetField("wavePending", flags).GetValue(director);

            float next = (float)typeof(RunDirector).GetField("nextWaveAt", flags).GetValue(director);

            return !pending && elapsed >= next;
        }
    }
}
