using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// KTX 实验大厅（难度 Ⅳ）专属机关与环境事件：
    ///   1) 提前召 BOSS：四角 4 座激光/微波诊断台，玩家站入圈内读条 2.0s 完成校准；
    ///      4 座全部校准完毕触发「诊断就绪，兆安培放电启动！」并立即唤醒「KTX · 科大一环」。
    ///   2) 周期环境事件（脉冲电容过载）：每 22s 从左右 25MJ 电容柜沿电缆槽向中央主机放电；
    ///      预警 2.5s → 放电 3.0s，敌我皆受电伤（玩家可拉怪入槽借刀清怪）。
    /// </summary>
    [DefaultExecutionOrder(1500)]
    public sealed class KtxLabMechanic : MonoBehaviour
    {
        private const string MapId = "ktx_lab";
        private const string BossId = "Enemy_F_BOSS_001";

        private const float CalibrateSeconds = 2.0f;
        private const float CableCycle = 22.0f;
        private const float CableWarnSeconds = 2.5f;
        private const float CableActiveSeconds = 3.0f;
        private const float CableTickInterval = 0.35f;
        private const float CablePlayerDamage = 14f;
        private const float CableEnemyDamage = 240f;

        private static readonly Rect LeftCableRect = new Rect(-13.2f, -1.1f, 9.7f, 2.2f);
        private static readonly Rect RightCableRect = new Rect(3.5f, -1.1f, 9.7f, 2.2f);
        private static readonly List<EnemyAI> EnemyBuffer = new List<EnemyAI>(64);

        private static KtxLabMechanic instance;

        private sealed class StationState
        {
            public DiagnosticStation Data;
            public float Progress;
            public bool Done;
            public SpriteRenderer OuterRing;
            public SpriteRenderer FillDisc;
            public GameObject Root;
        }

        private readonly List<StationState> stations = new List<StationState>(4);
        private int doneCount;
        private bool bossTriggered;

        private float cableTimer;
        private float cableStateTimer;
        private float cableTickTimer;
        private int cablePhase; // 0 idle, 1 warn, 2 active
        private GameObject cableRoot;
        private SpriteRenderer leftCableSr;
        private SpriteRenderer rightCableSr;

        public static void ResetAll()
        {
            if (instance == null) return;
            instance.ClearVisuals();
            instance.doneCount = 0;
            instance.bossTriggered = false;
            instance.cablePhase = 0;
            instance.cableTimer = 14f;
            instance.cableStateTimer = 0f;
            instance.cableTickTimer = 0f;
        }

        public static void Build(DiagnosticStation[] data)
        {
            EnsureInstance();
            instance.Rebuild(data);
        }

        private static void EnsureInstance()
        {
            if (instance != null) return;

            var go = new GameObject("[KtxLabMechanic]");
            RunLifecycle.AttachRunScoped(go);
            instance = go.AddComponent<KtxLabMechanic>();
        }

        private void Awake()
        {
            instance = this;
        }

        private void OnDestroy()
        {
            ClearVisuals();
            if (instance == this) instance = null;
        }

        private void ClearVisuals()
        {
            for (int i = 0; i < stations.Count; i++)
            {
                if (stations[i].Root != null) Destroy(stations[i].Root);
            }

            stations.Clear();

            if (cableRoot != null)
            {
                Destroy(cableRoot);
                cableRoot = null;
                leftCableSr = null;
                rightCableSr = null;
            }
        }

        private void Rebuild(DiagnosticStation[] data)
        {
            ClearVisuals();
            doneCount = 0;
            bossTriggered = false;
            cablePhase = 0;
            cableTimer = 14f;
            cableStateTimer = 0f;
            cableTickTimer = 0f;

            var mgr = MapManager.Instance;
            if (mgr == null || mgr.CurrentMapId != MapId) return;

            if (data != null)
            {
                for (int i = 0; i < data.Length; i++)
                {
                    if (data[i] == null) continue;
                    stations.Add(CreateStationVisual(data[i], i));
                }
            }

            BuildCableVisuals();
        }

        private StationState CreateStationVisual(DiagnosticStation data, int index)
        {
            var root = new GameObject("DiagnosticStation_" + index);
            root.transform.SetParent(transform, false);
            root.transform.position = new Vector3(data.x, data.y, 0f);

            float dia = Mathf.Max(0.8f, data.r * 2f);

            var outer = new GameObject("Ring").AddComponent<SpriteRenderer>();
            outer.transform.SetParent(root.transform, false);
            outer.sprite = SpriteFactory.Ring;
            outer.sortingOrder = 120;
            outer.color = new Color(0.28f, 0.88f, 1f, 0.72f);
            ScaleToDiameter(outer, dia);

            var fill = new GameObject("Fill").AddComponent<SpriteRenderer>();
            fill.transform.SetParent(root.transform, false);
            fill.sprite = SpriteFactory.Circle;
            fill.sortingOrder = 115;
            fill.color = new Color(0.25f, 0.95f, 0.78f, 0.28f);
            fill.transform.localScale = Vector3.zero;

            return new StationState
            {
                Data = data,
                Root = root,
                OuterRing = outer,
                FillDisc = fill,
            };
        }

        private void BuildCableVisuals()
        {
            cableRoot = new GameObject("CableArcs");
            cableRoot.transform.SetParent(transform, false);

            leftCableSr = CreateCableBar(cableRoot.transform, "LeftCable", LeftCableRect);
            rightCableSr = CreateCableBar(cableRoot.transform, "RightCable", RightCableRect);
            cableRoot.SetActive(false);
        }

        private static SpriteRenderer CreateCableBar(Transform parent, string name, Rect rect)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(rect.center.x, rect.center.y, 0f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = SpriteFactory.Square;
            sr.sortingOrder = 135;

            var b = sr.sprite.bounds.size;
            float sx = b.x > 0.001f ? rect.width / b.x : rect.width;
            float sy = b.y > 0.001f ? rect.height / b.y : rect.height;
            go.transform.localScale = new Vector3(sx, sy, 1f);
            return sr;
        }

        private static void ScaleToDiameter(SpriteRenderer sr, float diameter)
        {
            if (sr == null || sr.sprite == null) return;
            var b = sr.sprite.bounds.size;
            float maxSide = Mathf.Max(0.001f, Mathf.Max(b.x, b.y));
            sr.transform.localScale = Vector3.one * (diameter / maxSide);
        }

        private void Update()
        {
            var mgr = MapManager.Instance;
            if (mgr == null || mgr.CurrentMapId != MapId) return;

            var player = PlayerController.Instance;
            if (player == null || !player.IsAlive) return;

            float dt = Time.deltaTime;
            TickStations(player, dt);
            TickCableArcs(player, dt);
        }

        private void TickStations(PlayerController player, float dt)
        {
            if (stations.Count == 0) return;

            bool bossUnavailable = bossTriggered
                || RunDirector.HasAnyAliveBoss()
                || RunProgress.IsDefeated(MapId);

            Vector2 pos = player.Position;

            for (int i = 0; i < stations.Count; i++)
            {
                var st = stations[i];
                if (st.Done)
                {
                    if (st.OuterRing != null)
                    {
                        float pulse = 0.75f + 0.20f * Mathf.Sin(Time.time * 3f + i);
                        st.OuterRing.color = new Color(0.32f, 1f, 0.56f, pulse);
                    }
                    continue;
                }

                if (bossUnavailable)
                {
                    if (st.OuterRing != null) st.OuterRing.color = new Color(0.45f, 0.55f, 0.65f, 0.30f);
                    if (st.FillDisc != null) st.FillDisc.transform.localScale = Vector3.zero;
                    continue;
                }

                bool inside = st.Data.Contains(pos);
                st.Progress = inside
                    ? Mathf.Min(CalibrateSeconds, st.Progress + dt)
                    : Mathf.Max(0f, st.Progress - dt * 0.5f);

                float frac = st.Progress / CalibrateSeconds;
                if (st.FillDisc != null)
                {
                    float dia = Mathf.Max(0.8f, st.Data.r * 2f) * frac;
                    ScaleToDiameter(st.FillDisc, dia);
                    st.FillDisc.color = new Color(0.30f, 0.96f, 0.85f, 0.18f + 0.35f * frac);
                }

                if (st.OuterRing != null)
                {
                    float blink = inside ? (0.85f + 0.15f * Mathf.Sin(Time.time * 10f)) : 0.65f;
                    st.OuterRing.color = inside
                        ? new Color(0.45f, 1f, 0.90f, blink)
                        : new Color(0.28f, 0.85f, 1f, blink);
                }

                if (st.Progress >= CalibrateSeconds)
                {
                    st.Done = true;
                    doneCount++;

                    if (st.FillDisc != null)
                    {
                        ScaleToDiameter(st.FillDisc, Mathf.Max(0.8f, st.Data.r * 2f) * 0.88f);
                        st.FillDisc.color = new Color(0.30f, 1f, 0.56f, 0.25f);
                    }

                    FxKit.Ring(st.Data.Center, st.Data.r * 1.4f,
                        new Color(0.35f, 1f, 0.72f), Color.white, 0.55f);
                    Sfx.Play(Sfx.Pickup, 0.75f, 0.05f);

                    if (doneCount >= stations.Count)
                    {
                        TriggerBoss();
                    }
                    else
                    {
                        MapManager.Instance?.ShowToast(
                            $"已完成诊断校准 {doneCount}/{stations.Count}（剩余 {stations.Count - doneCount} 座）",
                            2.4f);
                    }
                }
            }
        }

        private void TriggerBoss()
        {
            bossTriggered = true;
            if (RunDirector.HasAnyAliveBoss() || RunProgress.IsDefeated(MapId)) return;

            MapManager.Instance?.ShowToast("诊断就绪，兆安培放电启动！", 3.2f);

            var spawner = EnemySpawner.Instance;
            if (spawner == null) return;

            if (spawner.SpawnById(BossId, Vector2.zero))
            {
                RunDirector.BossSummonedByMechanic = true;
                MapManager.BossFightActive = true;
                MapManager.Instance?.RefreshPortalLocks();
                FxKit.Ring(Vector2.zero, 5.2f, new Color(0.75f, 0.42f, 1f), Color.white, 1.0f);
            }
        }

        private void TickCableArcs(PlayerController player, float dt)
        {
            if (cableRoot == null) return;

            if (cablePhase == 0)
            {
                cableTimer -= dt;
                if (cableTimer <= 0f)
                {
                    cablePhase = 1;
                    cableStateTimer = CableWarnSeconds;
                    cableRoot.SetActive(true);
                }
                return;
            }

            cableStateTimer -= dt;

            if (cablePhase == 1)
            {
                float flash = 0.22f + 0.24f * Mathf.Abs(Mathf.Sin(Time.time * 12f));
                var warnColor = new Color(0.76f, 0.42f, 1f, flash);
                if (leftCableSr != null) leftCableSr.color = warnColor;
                if (rightCableSr != null) rightCableSr.color = warnColor;

                if (cableStateTimer <= 0f)
                {
                    cablePhase = 2;
                    cableStateTimer = CableActiveSeconds;
                    cableTickTimer = 0f;
                    Sfx.Play(Sfx.BossWave, 0.55f, 0.04f);
                }
                return;
            }

            // 放电激活期：高能蓝紫电弧闪烁 + 周期伤害敌我
            float arcAlpha = 0.55f + 0.35f * Mathf.Abs(Mathf.Sin(Time.time * 28f));
            var arcColor = Color.Lerp(
                new Color(0.35f, 0.85f, 1f, arcAlpha),
                new Color(0.92f, 0.72f, 1f, arcAlpha),
                Mathf.PingPong(Time.time * 9f, 1f));
            if (leftCableSr != null) leftCableSr.color = arcColor;
            if (rightCableSr != null) rightCableSr.color = arcColor;

            cableTickTimer -= dt;
            if (cableTickTimer <= 0f)
            {
                cableTickTimer = CableTickInterval;
                ApplyCableDamage(player);
            }

            if (cableStateTimer <= 0f)
            {
                cablePhase = 0;
                cableTimer = CableCycle;
                cableRoot.SetActive(false);
            }
        }

        private void ApplyCableDamage(PlayerController player)
        {
            Vector2 p = player.Position;
            if (LeftCableRect.Contains(p) || RightCableRect.Contains(p))
            {
                player.TakeDamage(DamageInfo.Create(CablePlayerDamage, gameObject, p));
            }

            EnemyBuffer.Clear();
            EnemyBuffer.AddRange(EnemyAI.Active);

            for (int i = 0; i < EnemyBuffer.Count; i++)
            {
                var e = EnemyBuffer[i];
                if (e == null || !e.IsAlive || e.Rank == EnemyRank.Boss) continue;

                Vector2 ep = e.Position;
                if (!LeftCableRect.Contains(ep) && !RightCableRect.Contains(ep)) continue;

                e.TakeElementalDamage(CableEnemyDamage, gameObject, ElementType.Electric);
                FxKit.Flash(ep, 0.9f, new Color(0.45f, 0.90f, 1f, 0.85f), 0.10f);
            }
        }
    }
}
