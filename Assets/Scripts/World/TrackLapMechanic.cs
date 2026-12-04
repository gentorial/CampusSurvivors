using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 操场专属机制：校园跑。
    ///
    ///  · 在跑道环带内跑动时按极角累计进度，跑满一圈 → 提示「已完成 i 圈校园跑」
    ///  · 跑满 3 圈 → 提示「完成3圈校园跑，检测来袭！」，并提前刷 BOSS
    ///
    /// 只在环带内累计；跑进球场或看台不算，倒着跑也认（按绝对值累计）。
    /// </summary>
    [DefaultExecutionOrder(1500)]
    public sealed class TrackLapMechanic : MonoBehaviour
    {
        private const string BossId = "Enemy_E_BOSS_001";

        private static TrackLapMechanic instance;
        private static TrackZone track;
        private static bool done;

        private PlayerController player;
        private Vector2 smoothDir;
        private float lastAngle;
        private bool hasLast;
        private float accumulated;

        /// <summary>重开一局时把跑圈进度清干净（否则新局还带着上一局的圈数/已触发状态）。</summary>
        public static void ResetAll()
        {
            done = false;
            track = null;

            if (instance != null)
            {
                instance.accumulated = 0f;
                instance.hasLast = false;
            }
        }

        public static void Build(TrackZone data)
        {
            EnsureInstance();

            track = data;
            done = false;

            instance.accumulated = 0f;
            instance.hasLast = false;

            // 只有操场才提示/统计，别的图一律清空
            var mgr = MapManager.Instance;

            if (mgr == null || mgr.CurrentMapId != "sports_field")
            {
                track = null;
                return;
            }

            if (track != null && track.laps > 0)
            {
            }
        }

        /// <summary>把玩家吸附到最近的跑道位置（1000 米跑触发时调用）。</summary>
        public static void SnapToTrack()
        {
            if (track == null) return;

            var player = PlayerController.Instance;

            if (player == null) return;

            Vector2 p = player.Position;

            if (track.Contains(p)) return;

            Vector2 snapped = ClampToTrack(p);
            player.transform.position = new Vector3(snapped.x, snapped.y, 0f);

            FxKit.Ring(snapped, 1.4f, new Color(1f, 0.8f, 0.35f), Color.white, 0.4f);
        }

        /// <summary>把一个点夹到跑道环带内（椭圆归一化半径）。</summary>
        private static Vector2 ClampToTrack(Vector2 p)
        {
            float dx = p.x - track.cx;
            float dy = p.y - track.cy;

            // 归一化到外椭圆空间
            float ex = dx / Mathf.Max(0.1f, track.outerX);
            float ey = dy / Mathf.Max(0.1f, track.outerY);
            float q = Mathf.Sqrt(ex * ex + ey * ey);

            if (q < 0.0001f)
            {
                // 正好在中心：直接丢到跑道内侧的正右方
                return new Vector2(track.cx + track.innerX * 1.05f, track.cy);
            }

            // 内圈在外椭圆空间里的"半径比"
            float innerRatio = Mathf.Clamp(
                0.5f * (track.innerX / Mathf.Max(0.1f, track.outerX)
                        + track.innerY / Mathf.Max(0.1f, track.outerY)), 0.1f, 0.97f);

            float targetQ = Mathf.Clamp(q, innerRatio * 1.02f, 0.98f);

            return new Vector2(track.cx + ex / q * targetQ * track.outerX,
                               track.cy + ey / q * targetQ * track.outerY);
        }

        private void LateUpdate()
        {
            if (!FitnessMods.TrackLock) return;

            var player = PlayerController.Instance;

            if (player == null || !player.IsAlive) return;

            Vector2 p = player.Position;

            if (track.Contains(p)) return;

            Vector2 target = ClampToTrack(p);
            Vector2 delta = target - p;

            float dist = delta.magnitude;

            // 小偏差不管；大偏差用"限速纠正"，绝不瞬移（瞬移 = 转角抽搐）
            if (dist < 0.45f) return;

            Vector2 dir = delta / dist;

            // 方向平滑：转角处椭圆法线会突变，直接跟随就会左右抖
            if (smoothDir.sqrMagnitude < 0.0001f) smoothDir = dir;

            smoothDir = Vector2.Lerp(smoothDir, dir, 1f - Mathf.Exp(-8f * Time.deltaTime)).normalized;

            float maxStep = 6f * Time.deltaTime;

            Vector2 step = smoothDir * Mathf.Min(maxStep, dist);

            player.transform.position = (Vector3)(p + step);
        }

        private static void EnsureInstance()
        {
            if (instance != null) return;

            var go = new GameObject("[TrackLapMechanic]");
            Object.DontDestroyOnLoad(go);
            instance = go.AddComponent<TrackLapMechanic>();
        }

        private void Awake()
        {
            instance = this;
        }

        private void Update()
        {
            if (track == null || done) return;

            var mm = MapManager.Instance;

            if (mm == null || mm.CurrentMapId != "sports_field") return;

            if (player == null) player = PlayerController.Instance;

            if (player == null || !player.IsAlive)
            {
                hasLast = false;
                return;
            }

            Vector2 p = player.Position;

            if (!track.Contains(p))
            {
                hasLast = false;
                return;
            }

            float angle = track.AngleOf(p);

            if (!hasLast)
            {
                lastAngle = angle;
                hasLast = true;
                return;
            }

            float delta = Mathf.DeltaAngle(lastAngle, angle);
            lastAngle = angle;

            // 只认顺/逆时针的稳定推进，过滤抖动
            if (Mathf.Abs(delta) < 0.01f) return;

            accumulated += Mathf.Abs(delta);

            float laps = Mathf.Max(1, track.laps) * 360f;
            int current = Mathf.FloorToInt(accumulated / 360f);

            if (current >= 1 && current != lastLapCount)
            {
                lastLapCount = current;

                int total = Mathf.Max(1, track.laps);

                if (current >= total)
                {
                    Fuel();
                    return;
                }

                MapManager.Instance?.ShowToast($"已完成 {current} 圈校园跑", 2.2f);
                FxKit.Ring(p, 1.6f, new Color(0.6f, 1f, 0.7f), new Color(1f, 1f, 0.9f), 0.5f);
            }
        }

        private int lastLapCount;

        /// <summary>跑满圈数：提示 + 提前刷 BOSS。</summary>
        private void Fuel()
        {
            done = true;

            MapManager.Instance?.ShowToast("完成3圈校园跑，检测来袭！", 4f);

            var spawner = EnemySpawner.Instance;

            if (spawner == null || player == null) return;

            Vector2 at = player.Position + new Vector2(0f, 4.5f);

            RunDirector.BossSummonedByMechanic = true;

            if (spawner.SpawnById(BossId, at))
            {
                FxKit.Ring(at, 3.2f, new Color(1f, 0.45f, 0.3f), new Color(1f, 0.9f, 0.6f), 0.8f);
            }
        }
    }
}
