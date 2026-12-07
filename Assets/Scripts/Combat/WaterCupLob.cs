using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 水杯投手（D_02）抛投体：
    /// 沿抛物线自转飞向目标落点，落地瞬间造成一段范围直接伤害（可暴击并触发四元素核心），
    /// 随后铺开一大滩滚烫水渍（敌减速 + 持续烧血，己方踩水加速）。
    /// </summary>
    public sealed class WaterCupLob : MonoBehaviour
    {
        public const float MaxThrowRange = 9f;
        public const float FlightDuration = 0.36f;
        public const float ImpactRadiusRatio = 0.6f;
        public const float PuddleTickRatio = 0.32f;
        public const float EnemySlow = 0.60f;
        public const float PlayerHaste = 0.60f;

        private const int BottleSortingOrder = 1005;
        private const int ShadowSortingOrder = 125;
        private const float SpinSpeedDeg = 680f;

        private static readonly List<WaterCupLob> active = new List<WaterCupLob>(16);
        private static readonly List<EnemyAI> enemySnapshot = new List<EnemyAI>(64);

        private Transform bottleVisual;
        private SpriteRenderer bottleSr;
        private SpriteRenderer landingRing;
        private float baseVisualScale = 1f;

        private Vector2 startPos;
        private Vector2 landPos;
        private float arcHeight;
        private float elapsed;
        private float flightTime = FlightDuration;
        private float spinAngle;

        private float impactDamage;
        private float puddleRadius;
        private float puddleDuration;
        private float puddleInterval;
        private Sprite puddleSprite;
        private GameObject owner;
        private WeaponConfig weapon;
        private WeaponRuntime runtime;
        private bool impacted;

        public static int ActiveCount => active.Count;

        public static void ClearAll()
        {
            for (int i = active.Count - 1; i >= 0; i--)
            {
                if (active[i] != null) Destroy(active[i].gameObject);
            }

            active.Clear();
        }

        public static WaterCupLob Spawn(
            Vector2 from,
            Vector2 to,
            Sprite cupSprite,
            Sprite puddleSprite,
            float impactDamage,
            float puddleRadius,
            float puddleDuration,
            float puddleInterval,
            GameObject owner,
            WeaponConfig weapon,
            WeaponRuntime runtime)
        {
            var go = new GameObject("WaterCupLob");
            RunLifecycle.AttachTransient(go, false);
            go.transform.position = new Vector3(to.x, to.y, 0f);

            var lob = go.AddComponent<WaterCupLob>();
            lob.startPos = from;
            lob.landPos = to;
            float dist = Vector2.Distance(from, to);
            lob.arcHeight = Mathf.Clamp(dist * 0.28f, 1.0f, 2.4f);
            lob.flightTime = FlightDuration;
            lob.impactDamage = Mathf.Max(0f, impactDamage);
            lob.puddleRadius = Mathf.Max(0.4f, puddleRadius);
            lob.puddleDuration = Mathf.Max(0.3f, puddleDuration);
            lob.puddleInterval = puddleInterval > 0f ? puddleInterval : 0.5f;
            lob.puddleSprite = puddleSprite;
            lob.owner = owner;
            lob.weapon = weapon;
            lob.runtime = runtime;

            // 落点水圈预告
            var ringGo = new GameObject("LandingRing");
            ringGo.transform.SetParent(go.transform, false);
            ringGo.transform.localPosition = Vector3.zero;
            lob.landingRing = ringGo.AddComponent<SpriteRenderer>();
            lob.landingRing.sprite = SpriteFactory.Ring;
            lob.landingRing.color = new Color(0.45f, 0.88f, 1f, 0.22f);
            lob.landingRing.sortingOrder = ShadowSortingOrder;
            ringGo.transform.localScale = Vector3.one * (lob.puddleRadius * 2f);

            // 空中自转水杯本体
            var cupGo = new GameObject("Cup");
            cupGo.transform.SetParent(go.transform, false);
            lob.bottleVisual = cupGo.transform;
            lob.bottleSr = cupGo.AddComponent<SpriteRenderer>();
            lob.bottleSr.sprite = cupSprite != null ? cupSprite : SpriteFactory.Square;
            lob.bottleSr.color = Color.white;
            lob.bottleSr.sortingOrder = BottleSortingOrder;

            float biggest = lob.bottleSr.sprite != null
                ? Mathf.Max(lob.bottleSr.sprite.bounds.size.x, lob.bottleSr.sprite.bounds.size.y)
                : 1f;
            lob.baseVisualScale = biggest > 0.001f ? 1.05f / biggest : 1f;
            cupGo.transform.position = new Vector3(from.x, from.y, 0f);
            cupGo.transform.localScale = Vector3.one * lob.baseVisualScale;

            active.Add(lob);
            return lob;
        }

        private void OnDestroy()
        {
            active.Remove(this);
        }

        private void Update()
        {
            if (impacted) return;

            float dt = Time.deltaTime;
            elapsed += dt;
            float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, flightTime));
            float height = 4f * t * (1f - t) * arcHeight;

            if (bottleVisual != null)
            {
                Vector2 groundPos = Vector2.Lerp(startPos, landPos, t);
                bottleVisual.position = new Vector3(groundPos.x, groundPos.y + height, 0f);

                spinAngle -= SpinSpeedDeg * dt;
                bottleVisual.rotation = Quaternion.Euler(0f, 0f, spinAngle);

                float liftScale = 1f + 0.24f * (4f * t * (1f - t));
                bottleVisual.localScale = Vector3.one * (baseVisualScale * liftScale);
            }

            if (landingRing != null)
            {
                var c = landingRing.color;
                c.a = Mathf.Lerp(0.14f, 0.36f, t);
                landingRing.color = c;
            }

            if (t >= 1f) Impact();
        }

        /// <summary>砸地结算：范围直伤 + 泼水特效 + 生成滚烫水渍。</summary>
        public void Impact()
        {
            if (impacted) return;
            impacted = true;
            active.Remove(this);

            Vector2 center = landPos;
            float impactRadius = Mathf.Max(0.5f, puddleRadius * ImpactRadiusRatio);

            enemySnapshot.Clear();
            enemySnapshot.AddRange(EnemyAI.Active);

            var player = PlayerController.Instance;
            GameObject sourceGo = owner != null ? owner : (player != null ? player.gameObject : gameObject);

            int hits = 0;
            for (int i = 0; i < enemySnapshot.Count; i++)
            {
                var e = enemySnapshot[i];
                if (e == null || !e.IsAlive) continue;

                float limit = impactRadius + e.Radius;
                if ((e.Position - center).sqrMagnitude > limit * limit) continue;

                Vector2 kbDir = e.Position - center;
                if (kbDir.sqrMagnitude <= 0.0001f) kbDir = landPos - startPos;

                if (WeaponDamage.ApplyDirectHit(e, impactDamage, sourceGo, center, weapon, runtime, kbDir))
                {
                    hits++;
                }
            }

            if (hits > 0) runtime?.ReportCrowdHit(hits);

            // 落地泼水 + 蒸汽闪光特效
            FxKit.Ring(center, puddleRadius, new Color(0.50f, 0.90f, 1f, 0.80f), new Color(0.92f, 0.98f, 1f, 0.45f), 0.38f);
            FxKit.Flash(center, impactRadius * 0.95f, new Color(0.86f, 0.97f, 1f, 0.55f), 0.20f);
            FxKit.Sparks(center, 14, 4.6f, new Color(0.38f, 0.84f, 1f), new Color(0.95f, 0.99f, 1f), 0.14f, 0.36f);

            float perTick = impactDamage * PuddleTickRatio;
            GroundZone.SpawnScaldingWater(
                center,
                puddleRadius,
                puddleDuration,
                perTick,
                puddleInterval,
                EnemySlow,
                PlayerHaste,
                sourceGo,
                runtime,
                puddleSprite);

            if (Application.isPlaying) Destroy(gameObject);
            else DestroyImmediate(gameObject);
        }
    }
}
