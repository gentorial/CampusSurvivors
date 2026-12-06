using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 体测机制的全局开关。
    ///
    /// 为什么用静态开关而不是逐处传参：
    ///  这三个效果要同时作用在「玩家 + 所有敌人 + 所有贴图」上，
    ///  沿着每个调用点加参数会污染一大片签名；
    ///  而它们只在操场体测期间为真，用静态位反而最清楚、也最不容易漏。
    /// </summary>
    public static class FitnessMods
    {
        /// <summary>玩家的体测移速倍率（1000 米跑时 +50%，与跑道连跑加成独立乘区）</summary>
        public static float PlayerSpeedMul = 1f;

        /// <summary>敌人的移速倍率（1000 米跑时 +20%）</summary>
        public static float EnemySpeedMul = 1f;

        /// <summary>仰卧起坐：贴图上下 q 弹</summary>
        public static bool Squash;

        /// <summary>立定跳远：不走，改成一段一段瞬移</summary>
        public static bool Teleport;

        /// <summary>1000 米跑：玩家被锁在跑道环带内。</summary>
        public static bool TrackLock;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset()
        {
            PlayerSpeedMul = 1f;
            EnemySpeedMul = 1f;
            TrackLock = false;
            Squash = false;
            Teleport = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void BindLifecycle()
        {
            RunLifecycle.RegisterReset(Reset);
        }
    }

    /// <summary>
    /// 贴图 q 弹：以下对齐为基准，在 Y 方向压扁/拉长，1.3 秒一个周期。
    /// 只动 visual 子物体的 localScale，不动 transform，所以不影响碰撞和排序。
    /// </summary>
    public sealed class SquashStretch : MonoBehaviour, IEnemyAttachment
    {
        private const float Period = 0.95f;

        private Transform target;
        private Vector3 baseScale;
        private float amount = 0.16f;

        public void OnEnemyDespawn()
        {
            if (target != null) target.localScale = baseScale;
        }

        public static SquashStretch Attach(Transform target, float amount = 0.30f)
        {
            if (target == null) return null;

            var c = target.gameObject.GetComponent<SquashStretch>();

            if (c == null) c = target.gameObject.AddComponent<SquashStretch>();

            c.target = target;
            c.baseScale = target.localScale;
            c.amount = amount;

            return c;
        }

        public void ResetBase()
        {
            if (target != null) baseScale = target.localScale;
        }

        private void OnDisable()
        {
            if (target != null) target.localScale = baseScale;
        }

        private void Update()
        {
            if (target == null) return;

            if (!FitnessMods.Squash)
            {
                if (target.localScale != baseScale) target.localScale = baseScale;

                return;
            }

            // 用全局时间而不是各自累加：所有单位同起同落，不会前后错开
            float t = Mathf.Sin(Time.time / Period * Mathf.PI * 2f);

            // 压扁时变宽、拉伸时变窄，保持体积感
            // 只做上下：幅度 +25%，横向不变
            float sy = 1f + t * amount;
            float sx = 1f;

            target.localScale = new Vector3(baseScale.x * sx, baseScale.y * sy, baseScale.z);
        }
    }
}
