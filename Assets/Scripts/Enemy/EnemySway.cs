using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 敌人贴图的轻微左右摇动（只有书本怪这类"立着的东西"才挂）。
    ///
    /// 为什么不用动画帧：
    ///   · 一本书的"活着"只需要一点点倾角变化，做两帧反而不如数学摆动的连续；
    ///   · 每只怪用不同的相位，成群时才不会像广播体操。
    ///
    /// 只影响 visual 子节点的 localRotation，不动碰撞和位置。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnemySway : MonoBehaviour, IEnemyAttachment
    {
        private Transform target;
        private float amplitude = 5f;
        private float frequency = 1.6f;
        private float phase;

        public void OnEnemyDespawn()
        {
            if (target != null) target.localRotation = Quaternion.identity;
        }

        public static void Attach(Transform visual, float amplitudeDeg, float frequencyHz)
        {
            if (visual == null) return;

            var sway = visual.gameObject.GetComponent<EnemySway>();

            if (sway == null) sway = visual.gameObject.AddComponent<EnemySway>();

            sway.target = visual;
            sway.amplitude = amplitudeDeg;
            sway.frequency = frequencyHz;
            sway.phase = Random.Range(0f, Mathf.PI * 2f);
        }

        private void Update()
        {
            if (target == null) return;

            float t = Time.time * frequency + phase;

            // 双频叠加：主摆动 + 一点点抖动，避免看起来像机械钟摆
            float angle = Mathf.Sin(t) * amplitude + Mathf.Sin(t * 2.7f) * amplitude * 0.18f;

            target.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        private void OnDisable()
        {
            if (target != null) target.localRotation = Quaternion.identity;
        }

        private void OnDestroy()
        {
            if (target != null) target.localRotation = Quaternion.identity;
        }
    }
}
