using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Campus.EditorTools
{
    /// <summary>
    /// 运行时生成点采样：进入 Play，跑几秒，把敌人真实落点打出来。
    ///
    /// 【为什么非要跑起来】
    ///  ComputeSpawnPosition 是纯数学，静态推断没问题；
    ///  但「敌人从固定点刷出」是**运行时**现象，
    ///  涉及相机 aspect、PlayerController.Instance 时序、池的复用，
    ///  光看代码猜不出来。直接在 Play 模式里采真实坐标才是唯一可靠的办法。
    /// </summary>
    public static class SpawnRuntimeProbe
    {
        [MenuItem("Campus/6. 运行时采样生成点", priority = 6)]
        public static void Probe()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            EditorSceneManager.OpenScene("Assets/Scenes/Main.unity", OpenSceneMode.Single);

            EditorApplication.isPlaying = true;

            // 进入 Play 后延迟采样
            EditorApplication.delayCall += ScheduleSamples;
        }

        private static void ScheduleSamples()
        {
            if (!EditorApplication.isPlaying)
            {
                EditorApplication.delayCall += ScheduleSamples;
                return;
            }

            EditorApplication.update += Tick;
        }

        private static float startTime = -1f;
        private static Vector2 firstPlayerPos;
        private static int samples;

        private static void Tick()
        {
            if (!EditorApplication.isPlaying)
            {
                EditorApplication.update -= Tick;
                return;
            }

            if (startTime < 0f) startTime = Time.time;

            var player = PlayerController.Instance;

            if (player == null) return;

            // 1.5 秒后开始采样，避开初始化
            if (Time.time - startTime < 1.5f) return;

            if (samples == 0) firstPlayerPos = player.Position;

            samples++;

            if (samples <= 12)
            {
                var list = EnemyAI.Active;

                if (list.Count > 0)
                {
                    var e = list[list.Count - 1];

                    Vector2 rel = e.Position - player.Position;

                    Debug.Log(
                        $"[采样{samples}] 玩家=({player.Position.x:0.0},{player.Position.y:0.0}) " +
                        $"敌人=({e.Position.x:0.0},{e.Position.y:0.0}) " +
                        $"相对玩家距离={rel.magnitude:0.0}m 方位角={Mathf.Atan2(rel.y, rel.x) * Mathf.Rad2Deg:0}°");
                }
            }

            if (samples >= 12)
            {
                Debug.Log($"[采样] 完成。玩家起始={firstPlayerPos.x:0.0},{firstPlayerPos.y:0.0} " +
                          $"当前={player.Position.x:0.0},{player.Position.y:0.0}");

                EditorApplication.update -= Tick;
                EditorApplication.isPlaying = false;
            }
        }
    }
}
