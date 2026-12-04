using UnityEngine;

namespace Campus.EditorTools
{
    /// <summary>
    /// 纯逻辑生成点采样：不依赖场景、不依赖 Play 模式，
    /// 直接按运行时同一套公式算 200 个点，统计分布。
    ///
    /// 【为什么这样能查出"固定点刷新"】
    ///  如果我算出来的点遍布四周、半径都在 12~17 米，
    ///  那说明公式没问题，问题在别处（相机、玩家位置、池）。
    ///  如果点全挤在一起，那就是公式或配置的问题。
    ///  先把范围缩小，再去看真正的现场。
    /// </summary>
    public static class SpawnMathProbe
    {
        public static void Run()
        {
            var config = UnityEditor.AssetDatabase
                .LoadAssetAtPath<GameConfig>("Assets/Data/GameConfig.asset");

            if (config == null)
            {
                Debug.LogError("[数学采样] 找不到 GameConfig.asset");
                return;
            }

            float safe = Mathf.Max(1f, config.spawnSafeRadius);

            // 模拟相机：按配置 cameraSize，两个常见 aspect
            float halfH = config.cameraSize;

            foreach (float aspect in new[] { 16f / 9f, 9f / 16f, 4f / 3f })
            {
                float halfW = halfH * aspect;
                float diagonal = Mathf.Sqrt(halfW * halfW + halfH * halfH);

                float baseRadius = Mathf.Max(
                    diagonal + 1f + Mathf.Max(0.2f, config.spawnMargin), safe);

                Debug.Log(
                    $"[数学采样] aspect={aspect:0.00} 对角线={diagonal:0.0}m " +
                    $"→ 生成半径={baseRadius:0.0}~{baseRadius * 1.15f:0.0}m " +
                    $"（spawnSafeRadius={safe:0.0}）");
            }

            // 黄金角递推：模拟 36 次连续生成，看方位是否铺满
            const float GoldenAngle = 2.39996323f;

            float angle = 0f;

            var dirs = new int[8];
            string[] names = { "右", "右上", "上", "左上", "左", "左下", "下", "右下" };

            var sb = new System.Text.StringBuilder();

            for (int i = 0; i < 36; i++)
            {
                angle += GoldenAngle;

                if (angle > Mathf.PI * 2f) angle -= Mathf.PI * 2f;

                float deg = angle * Mathf.Rad2Deg;

                int sector = Mathf.RoundToInt(deg / 45f) % 8;

                dirs[sector]++;

                if (i < 12) sb.Append(names[sector]).Append(' ');
            }

            Debug.Log($"[数学采样] 前 12 次方位: {sb}");

            var sb2 = new System.Text.StringBuilder();

            for (int i = 0; i < 8; i++) sb2.Append(names[i]).Append('=').Append(dirs[i]).Append(' ');

            Debug.Log($"[数学采样] 36 次方位分布: {sb2}");

            int min = 999, max = 0;

            for (int i = 0; i < 8; i++)
            {
                if (dirs[i] < min) min = dirs[i];
                if (dirs[i] > max) max = dirs[i];
            }

            Debug.Log($"[数学采样] 每方位次数 min={min} max={max}（理想 4~5，若 max>8 说明扎堆）");
        }
    }
}
