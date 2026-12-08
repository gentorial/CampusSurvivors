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
        private static TrackLapMechanic instance;
        private static TrackZone track;
        private static bool done;

        private PlayerController player;
        private Vector2 smoothDir;
        private float lastAngle;
        private bool hasLast;
        private float accumulated;

        /// <summary>重开一局时把跑圈进度清干净（否则新局还带着上一局的圈数/已触发状态）。</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetAll()
        {
            done = false;
            track = null;

            if (instance != null)
            {
                instance.accumulated = 0f;
                instance.hasLast = false;
                instance.lastLapCount = 0;
                instance.smoothDir = Vector2.zero;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void BindLifecycle()
        {
            RunLifecycle.RegisterReset(ResetAll);
        }

        public static void Build(TrackZone data)
        {
            RunLifecycle.EnsureRunScoped(ref instance, "[TrackLapMechanic]");

            track = data;
            done = false;

            instance.accumulated = 0f;
            instance.hasLast = false;
            instance.lastLapCount = 0;
            instance.smoothDir = Vector2.zero;

            // 只有操场才提示/统计，别的图一律清空
            var mgr = MapManager.Instance;

            if (mgr == null || mgr.CurrentMapId != "sports_field")
            {
                track = null;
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

        /// <summary>把一个点夹到跑道环带内的可行走位置（按精确射线-椭圆交点计算，避开球门柱等障碍）。</summary>
        private static Vector2 ClampToTrack(Vector2 p)
        {
            if (track == null) return p;

            float dx = p.x - track.cx;
            float dy = p.y - track.cy;
            float len = Mathf.Sqrt(dx * dx + dy * dy);

            float ux = len > 0.0001f ? dx / len : 1f;
            float uy = len > 0.0001f ? dy / len : 0f;

            float ix = Mathf.Max(0.1f, track.innerX);
            float iy = Mathf.Max(0.1f, track.innerY);
            float ox = Mathf.Max(ix + 0.1f, track.outerX);
            float oy = Mathf.Max(iy + 0.1f, track.outerY);

            // 精确求解射线 (ux, uy) 与内/外椭圆的交点距离
            float tInner = 1f / Mathf.Sqrt((ux * ux) / (ix * ix) + (uy * uy) / (iy * iy));
            float tOuter = 1f / Mathf.Sqrt((ux * ux) / (ox * ox) + (uy * uy) / (oy * oy));

            float minR = Mathf.Lerp(tInner, tOuter, 0.15f);
            float maxR = Mathf.Lerp(tInner, tOuter, 0.85f);
            float targetR = Mathf.Clamp(len, minR, maxR);

            Vector2 best = new Vector2(track.cx + ux * targetR, track.cy + uy * targetR);

            if (track.Contains(best) && MapManager.IsWalkable(best, 0.35f)) return best;

            float midR = (tInner + tOuter) * 0.5f;
            Vector2 midPt = new Vector2(track.cx + ux * midR, track.cy + uy * midR);
            if (track.Contains(midPt) && MapManager.IsWalkable(midPt, 0.35f)) return midPt;

            // 若径向落点撞墙/球门柱，沿两侧极角搜索最近可行走跑道点
            float baseAng = Mathf.Atan2(uy / oy, ux / ox);
            float[] radFracs = { 0.5f, 0.72f, 0.28f };

            for (int step = 1; step <= 36; step++)
            {
                float dAng = step * (5f * Mathf.Deg2Rad);

                for (int sign = -1; sign <= 1; sign += 2)
                {
                    float a = baseAng + sign * dAng;
                    float ca = Mathf.Cos(a);
                    float sa = Mathf.Sin(a);

                    for (int f = 0; f < radFracs.Length; f++)
                    {
                        float rx = Mathf.Lerp(ix, ox, radFracs[f]);
                        float ry = Mathf.Lerp(iy, oy, radFracs[f]);
                        Vector2 cand = new Vector2(track.cx + ca * rx, track.cy + sa * ry);
                        if (track.Contains(cand) && MapManager.IsWalkable(cand, 0.35f)) return cand;
                    }
                }
            }

            return best;
        }

        private void LateUpdate()
        {
            if (!FitnessMods.TrackLock || track == null)
            {
                smoothDir = Vector2.zero;
                return;
            }

            var player = PlayerController.Instance;

            if (player == null || !player.IsAlive)
            {
                smoothDir = Vector2.zero;
                return;
            }

            Vector2 p = player.Position;

            if (track.Contains(p))
            {
                smoothDir = Vector2.zero;
                return;
            }

            Vector2 target = ClampToTrack(p);
            Vector2 delta = target - p;

            float dist = delta.magnitude;

            // 小偏差不管；大偏差用"限速纠正"，绝不瞬移（瞬移 = 转角抽搐）
            if (dist < 0.45f)
            {
                smoothDir = Vector2.zero;
                return;
            }

            Vector2 dir = delta / dist;

            // 方向平滑：转角处椭圆法线会突变，直接跟随就会左右抖
            if (smoothDir.sqrMagnitude < 0.0001f) smoothDir = dir;

            Vector2 lerped = Vector2.Lerp(smoothDir, dir, 1f - Mathf.Exp(-8f * Time.deltaTime));
            smoothDir = lerped.sqrMagnitude > 0.0001f ? lerped.normalized : dir;

            float maxStep = 6f * Time.deltaTime;

            Vector2 step = smoothDir * Mathf.Min(maxStep, dist);
            Vector2 moved = MapManager.Instance != null
                ? MapManager.Instance.MoveWithSlide(p, step, player.Radius)
                : p + step;

            player.transform.position = new Vector3(moved.x, moved.y, 0f);
        }

        private void Awake()
        {
            instance = this;
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        private void Update()
        {
            if (track == null || done) return;

            var mm = MapManager.Instance;

            if (mm == null || mm.CurrentMapId != "sports_field") return;
            if (RunDirector.IsEndlessMode || RunProgress.IsDefeated("sports_field") || RunDirector.HasAnyAliveBoss()) return;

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

            if (player == null) return;

            int reqLaps = track != null ? Mathf.Max(1, track.laps) : 3;
            Vector2 desired = player.Position + new Vector2(0f, 4.5f);
            var data = MapManager.Instance != null ? MapManager.Instance.CurrentMap : null;
            Vector2 spawnPos = data != null && !MapCollision.IsReachable(desired, 0.6f, true)
                ? MapCollision.FindNearestReachable(desired, 0.6f, player.Position, data.SpawnPoint, true, data, avoidWater: true)
                : desired;

            RunDirector.SummonBossFromMechanic(
                "sports_field",
                spawnPos,
                $"完成{reqLaps}圈校园跑，检测来袭！",
                new Color(1f, 0.45f, 0.3f),
                3.2f);
        }
    }
}
