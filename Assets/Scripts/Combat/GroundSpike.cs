using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 地刺（Enemy_skill_6）：先在玩家位置画一个预警圈，前摇结束后一次性造成范围伤害。
    ///
    /// 【为什么要前摇】
    ///  技能表里 Enemy_skill_6 有 1 秒前摇。没有预警的范围伤害＝躲不掉的惩罚，
    ///  玩家只会觉得"莫名其妙掉血"。预警圈让玩家有机会走出去，这才是可玩的博弈。
    /// </summary>
    public sealed class GroundSpike : MonoBehaviour, IPoolable
    {
        private const int SortingOrder = 310;

        private static readonly List<GroundSpike> Active = new List<GroundSpike>(16);
        private static bool hooksRegistered;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            Active.Clear();
            hooksRegistered = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void BindLifecycle()
        {
            EnsureHooks();
        }

        private static void EnsureHooks()
        {
            if (hooksRegistered) return;
            hooksRegistered = true;
            RunLifecycle.RegisterReset(RecycleAllActive);
            RunLifecycle.RegisterTransientCleaner(RecycleAllActive);
        }

        public static void RecycleAllActive()
        {
            while (Active.Count > 0)
            {
                int last = Active.Count - 1;
                var spike = Active[last];
                if (spike != null) spike.Recycle();
                else Active.RemoveAt(last);
            }
        }

        private bool inActiveList;
        private SpriteRenderer sr;
        private Color baseColor;

        private float radius;
        private float damage;
        private float windup;
        private float activeTime;

        private float timer;
        private bool damaged;

        private GameObject source;

        public static GroundSpike Spawn(
            Vector2 position, float radius, float damage,
            float windup, float activeTime, GameObject source, Color color)
        {
            var pool = ObjectPoolManager.Instance;

            if (pool == null) return null;

            EnsureHooks();

            var spike = pool.Get(() => CreateEmpty(null));

            if (spike == null) return null;

            spike.transform.position = new Vector3(position.x, position.y, 0f);
            spike.transform.localScale = Vector3.one * (Mathf.Max(0.2f, radius) * 2f);

            spike.radius = Mathf.Max(0.2f, radius);
            spike.damage = Mathf.Max(0f, damage);
            spike.windup = Mathf.Max(0f, windup);
            spike.activeTime = Mathf.Max(0.05f, activeTime);
            spike.timer = 0f;
            spike.damaged = false;
            spike.source = source;
            spike.baseColor = color;

            if (spike.sr != null) spike.sr.color = color;

            spike.gameObject.SetActive(true);
            spike.RegisterActive();

            return spike;
        }

        private static GroundSpike CreateEmpty(Transform parent)
        {
            var go = new GameObject("GroundSpike");
            go.transform.SetParent(parent, false);

            var spike = go.AddComponent<GroundSpike>();

            spike.sr = SpriteFactory.CreateVisual("Visual", go.transform, SpriteFactory.Circle,
                new Color(1f, 0.4f, 0.3f, 0.35f), SortingOrder);

            return spike;
        }

        private void RegisterActive()
        {
            if (inActiveList) return;
            inActiveList = true;
            Active.Add(this);
        }

        private void UnregisterActive()
        {
            if (!inActiveList) return;
            inActiveList = false;
            Active.Remove(this);
        }

        public void OnSpawned()
        {
            gameObject.SetActive(true);
            RegisterActive();
        }

        public void OnDespawned()
        {
            UnregisterActive();
            damage = 0f;
            damaged = false;
            source = null;
        }

        private void OnDestroy()
        {
            UnregisterActive();
        }

        private void Update()
        {
            if (GameBootstrap.IsRestarting) return;

            timer += Time.deltaTime;

            if (!damaged && timer >= windup)
            {
                damaged = true;
                ApplyDamage();

                // 伤害瞬间变实心，给一次视觉反馈
                if (sr != null) sr.color = new Color(baseColor.r, baseColor.g, baseColor.b, 0.85f);
            }

            if (damaged)
            {
                float fade = 1f - Mathf.Clamp01((timer - windup) / activeTime);

                if (sr != null)
                {
                    var c = baseColor;
                    c.a = 0.85f * fade;
                    sr.color = c;
                }

                if (timer >= windup + activeTime) Recycle();
            }
            else if (sr != null)
            {
                // 前摇期间闪烁，提示"这里马上要炸"
                float pulse = 0.25f + 0.35f * Mathf.Abs(Mathf.Sin(timer * 12f));

                var c = baseColor;
                c.a = pulse;
                sr.color = c;
            }
        }

        private void ApplyDamage()
        {
            var player = PlayerController.Instance;

            if (player == null || !player.IsAlive) return;

            float limit = radius + player.Radius;

            if ((player.Position - (Vector2)transform.position).sqrMagnitude > limit * limit) return;

            var info = DamageInfo.Create(damage, source, player.Position);

            player.TakeDamage(info);
        }

        public void Recycle()
        {
            var pool = ObjectPoolManager.Instance;

            if (pool != null) pool.Release(this);
            else gameObject.SetActive(false);
        }
    }
}
