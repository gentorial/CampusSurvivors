using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 地图 2D 碰撞几何、门洞切割、可行走查询与贴墙滑动计算的纯数学模块。
    /// </summary>
    public static class MapCollision
    {
        private const byte CellBlocked = 0;
        private const byte CellWalkable = 1;
        private const byte CellReachable = 2;

        public const float DefaultReachRadius = 0.32f;
        private const float BaseReachCellStep = 0.25f;
        private const int MaxReachGridCells = 65536;

        private static readonly List<Rect> blockers = new List<Rect>(32);
        private static readonly List<(Vector2 a, Vector2 b, float half)> wallSegments =
            new List<(Vector2, Vector2, float)>(128);

        private static float boundsHalfWidth = 16f;
        private static float boundsHalfHeight = 16f;

        private static byte[] reachGrid;
        private static int[] bfsQueue;
        private static int reachGridW;
        private static int reachGridH;
        private static float reachCellStep = BaseReachCellStep;
        private static bool reachGridBuilt;

        public static IReadOnlyList<Rect> Blockers => blockers;
        public static IReadOnlyList<(Vector2 a, Vector2 b, float half)> WallSegments => wallSegments;
        public static float BoundsHalfWidth => boundsHalfWidth;
        public static float BoundsHalfHeight => boundsHalfHeight;
        public static bool HasReachabilityGrid => reachGridBuilt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Clear()
        {
            blockers.Clear();
            wallSegments.Clear();
            boundsHalfWidth = 16f;
            boundsHalfHeight = 16f;
            reachGrid = null;
            bfsQueue = null;
            reachGridW = 0;
            reachGridH = 0;
            reachCellStep = BaseReachCellStep;
            reachGridBuilt = false;
        }

        public static void Rebuild(MapData data, Object logContext = null)
        {
            Rebuild(data, DefaultReachRadius, logContext);
        }

        public static void Rebuild(MapData data, float reachRadius, Object logContext = null)
        {
            blockers.Clear();
            wallSegments.Clear();
            reachGridBuilt = false;

            if (data == null)
            {
                boundsHalfWidth = 16f;
                boundsHalfHeight = 16f;
                reachGrid = null;
                reachGridW = 0;
                reachGridH = 0;
                return;
            }

            boundsHalfWidth = Mathf.Max(1f, data.WidthMeters * 0.5f);
            boundsHalfHeight = Mathf.Max(1f, data.HeightMeters * 0.5f);

            var doorRects = CollectPortalRects(data);
            BuildWalls(data, doorRects);
            BuildBlockers(data, doorRects, logContext);
            RebuildReachability(data.SpawnPoint, Mathf.Max(0.05f, reachRadius));
        }

        public static bool IsWater(MapData map, Vector2 worldPos)
        {
            if (map == null || map.water == null) return false;

            for (int i = 0; i < map.water.Length; i++)
            {
                var w = map.water[i];
                if (w == null) continue;

                if (worldPos.x >= w.x && worldPos.x <= w.x + w.w &&
                    worldPos.y >= w.y && worldPos.y <= w.y + w.h)
                {
                    return true;
                }
            }

            return false;
        }

        public static bool IsWalkable(Vector2 worldPos, float radius, bool hasLoadedMap)
        {
            if (!hasLoadedMap) return true;

            radius = Mathf.Max(0f, radius);

            if (worldPos.x - radius < -boundsHalfWidth ||
                worldPos.x + radius > boundsHalfWidth ||
                worldPos.y - radius < -boundsHalfHeight ||
                worldPos.y + radius > boundsHalfHeight)
            {
                return false;
            }

            for (int i = 0; i < blockers.Count; i++)
            {
                var r = blockers[i];

                if (worldPos.x > r.xMin - radius && worldPos.x < r.xMax + radius &&
                    worldPos.y > r.yMin - radius && worldPos.y < r.yMax + radius)
                {
                    return false;
                }
            }

            for (int i = 0; i < wallSegments.Count; i++)
            {
                var seg = wallSegments[i];

                if (DistanceToSegment(worldPos, seg.a, seg.b) < seg.half + radius) return false;
            }

            return true;
        }

        /// <summary>
        /// 判断目标点不仅局部无碰撞，而且从地图出生点沿玩家可行走区 BFS 连通可达，
        /// 过滤掉中空障碍内部（如郭沫若广场花坛后灌木）及墙段外侧的孤立空洞。
        /// </summary>
        public static bool IsReachable(Vector2 worldPos, float radius, bool hasLoadedMap)
        {
            if (!hasLoadedMap) return true;
            if (!IsWalkable(worldPos, radius, true)) return false;
            if (!reachGridBuilt || reachGrid == null || reachGridW <= 0 || reachGridH <= 0) return true;

            int gx = WorldToCellX(worldPos.x);
            int gy = WorldToCellY(worldPos.y);
            if (reachGrid[gy * reachGridW + gx] == CellReachable) return true;

            // 贴近墙边时 worldPos 本身可行走，但所在格子中心可能略微压墙：
            // 仅当相邻可达格中心与 worldPos 之间的连线中段也可行走时才视为可达，绝不跨墙。
            for (int dy = -1; dy <= 1; dy++)
            {
                int ny = gy + dy;
                if (ny < 0 || ny >= reachGridH) continue;

                int row = ny * reachGridW;
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0) continue;
                    int nx = gx + dx;
                    if (nx < 0 || nx >= reachGridW) continue;
                    if (reachGrid[row + nx] != CellReachable) continue;

                    Vector2 nc = CellCenter(nx, ny);
                    Vector2 mid = (worldPos + nc) * 0.5f;
                    if (IsWalkable(mid, radius, true)
                        && IsWalkable(Vector2.Lerp(worldPos, nc, 0.25f), radius, true)
                        && IsWalkable(Vector2.Lerp(worldPos, nc, 0.75f), radius, true))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static int WorldToCellX(float x)
        {
            return Mathf.Clamp(Mathf.FloorToInt((x + boundsHalfWidth) / reachCellStep), 0, reachGridW - 1);
        }

        private static int WorldToCellY(float y)
        {
            return Mathf.Clamp(Mathf.FloorToInt((y + boundsHalfHeight) / reachCellStep), 0, reachGridH - 1);
        }

        private static Vector2 CellCenter(int ix, int iy)
        {
            return new Vector2(
                -boundsHalfWidth + (ix + 0.5f) * reachCellStep,
                -boundsHalfHeight + (iy + 0.5f) * reachCellStep);
        }

        private static void RebuildReachability(Vector2 spawnPoint, float radius)
        {
            float width = boundsHalfWidth * 2f;
            float height = boundsHalfHeight * 2f;
            float step = BaseReachCellStep;

            float estCells = (width / step) * (height / step);
            if (estCells > MaxReachGridCells)
            {
                step = Mathf.Sqrt((width * height) / MaxReachGridCells);
            }

            reachCellStep = step;
            reachGridW = Mathf.Max(1, Mathf.CeilToInt(width / step));
            reachGridH = Mathf.Max(1, Mathf.CeilToInt(height / step));

            int total = reachGridW * reachGridH;
            if (reachGrid == null || reachGrid.Length < total)
            {
                reachGrid = new byte[total];
            }

            if (bfsQueue == null || bfsQueue.Length < total)
            {
                bfsQueue = new int[total];
            }

            for (int iy = 0; iy < reachGridH; iy++)
            {
                float cy = -boundsHalfHeight + (iy + 0.5f) * step;
                bool yOk = cy - radius >= -boundsHalfHeight && cy + radius <= boundsHalfHeight;
                int row = iy * reachGridW;

                for (int ix = 0; ix < reachGridW; ix++)
                {
                    if (!yOk)
                    {
                        reachGrid[row + ix] = CellBlocked;
                        continue;
                    }

                    float cx = -boundsHalfWidth + (ix + 0.5f) * step;
                    reachGrid[row + ix] = (cx - radius >= -boundsHalfWidth && cx + radius <= boundsHalfWidth)
                        ? CellWalkable
                        : CellBlocked;
                }
            }

            // 按包围盒光栅化矩形障碍（比逐格全量遍历快两个数量级）
            for (int i = 0; i < blockers.Count; i++)
            {
                Rect r = blockers[i];
                float minX = r.xMin - radius;
                float maxX = r.xMax + radius;
                float minY = r.yMin - radius;
                float maxY = r.yMax + radius;

                int ix0 = Mathf.Clamp(Mathf.FloorToInt((minX + boundsHalfWidth) / step), 0, reachGridW - 1);
                int ix1 = Mathf.Clamp(Mathf.FloorToInt((maxX + boundsHalfWidth) / step), 0, reachGridW - 1);
                int iy0 = Mathf.Clamp(Mathf.FloorToInt((minY + boundsHalfHeight) / step), 0, reachGridH - 1);
                int iy1 = Mathf.Clamp(Mathf.FloorToInt((maxY + boundsHalfHeight) / step), 0, reachGridH - 1);

                for (int iy = iy0; iy <= iy1; iy++)
                {
                    float cy = -boundsHalfHeight + (iy + 0.5f) * step;
                    if (cy <= minY || cy >= maxY) continue;

                    int row = iy * reachGridW;
                    for (int ix = ix0; ix <= ix1; ix++)
                    {
                        float cx = -boundsHalfWidth + (ix + 0.5f) * step;
                        if (cx > minX && cx < maxX)
                        {
                            reachGrid[row + ix] = CellBlocked;
                        }
                    }
                }
            }

            // 按包围盒光栅化线段墙
            for (int i = 0; i < wallSegments.Count; i++)
            {
                var seg = wallSegments[i];
                float pad = seg.half + radius;
                float padSqr = pad * pad;

                float minX = Mathf.Min(seg.a.x, seg.b.x) - pad;
                float maxX = Mathf.Max(seg.a.x, seg.b.x) + pad;
                float minY = Mathf.Min(seg.a.y, seg.b.y) - pad;
                float maxY = Mathf.Max(seg.a.y, seg.b.y) + pad;

                int ix0 = Mathf.Clamp(Mathf.FloorToInt((minX + boundsHalfWidth) / step), 0, reachGridW - 1);
                int ix1 = Mathf.Clamp(Mathf.FloorToInt((maxX + boundsHalfWidth) / step), 0, reachGridW - 1);
                int iy0 = Mathf.Clamp(Mathf.FloorToInt((minY + boundsHalfHeight) / step), 0, reachGridH - 1);
                int iy1 = Mathf.Clamp(Mathf.FloorToInt((maxY + boundsHalfHeight) / step), 0, reachGridH - 1);

                Vector2 ab = seg.b - seg.a;
                float len2 = ab.sqrMagnitude;

                for (int iy = iy0; iy <= iy1; iy++)
                {
                    float cy = -boundsHalfHeight + (iy + 0.5f) * step;
                    int row = iy * reachGridW;

                    for (int ix = ix0; ix <= ix1; ix++)
                    {
                        if (reachGrid[row + ix] == CellBlocked) continue;

                        float cx = -boundsHalfWidth + (ix + 0.5f) * step;
                        float dx;
                        float dy;

                        if (len2 <= 0.000001f)
                        {
                            dx = cx - seg.a.x;
                            dy = cy - seg.a.y;
                        }
                        else
                        {
                            float t = Mathf.Clamp01(((cx - seg.a.x) * ab.x + (cy - seg.a.y) * ab.y) / len2);
                            dx = cx - (seg.a.x + ab.x * t);
                            dy = cy - (seg.a.y + ab.y * t);
                        }

                        if (dx * dx + dy * dy < padSqr)
                        {
                            reachGrid[row + ix] = CellBlocked;
                        }
                    }
                }
            }

            int sx = WorldToCellX(spawnPoint.x);
            int sy = WorldToCellY(spawnPoint.y);
            int seedIdx = FindSeedCell(sx, sy);
            if (seedIdx < 0)
            {
                reachGridBuilt = false;
                return;
            }

            int head = 0;
            int tail = 0;
            reachGrid[seedIdx] = CellReachable;
            bfsQueue[tail++] = seedIdx;

            while (head < tail)
            {
                int cur = bfsQueue[head++];
                int cx = cur % reachGridW;
                int cy = cur / reachGridW;

                if (cx + 1 < reachGridW)
                {
                    int ni = cur + 1;
                    if (reachGrid[ni] == CellWalkable)
                    {
                        reachGrid[ni] = CellReachable;
                        bfsQueue[tail++] = ni;
                    }
                }

                if (cx > 0)
                {
                    int ni = cur - 1;
                    if (reachGrid[ni] == CellWalkable)
                    {
                        reachGrid[ni] = CellReachable;
                        bfsQueue[tail++] = ni;
                    }
                }

                if (cy + 1 < reachGridH)
                {
                    int ni = cur + reachGridW;
                    if (reachGrid[ni] == CellWalkable)
                    {
                        reachGrid[ni] = CellReachable;
                        bfsQueue[tail++] = ni;
                    }
                }

                if (cy > 0)
                {
                    int ni = cur - reachGridW;
                    if (reachGrid[ni] == CellWalkable)
                    {
                        reachGrid[ni] = CellReachable;
                        bfsQueue[tail++] = ni;
                    }
                }
            }

            reachGridBuilt = tail > 0;
        }

        private static int FindSeedCell(int sx, int sy)
        {
            int start = sy * reachGridW + sx;
            if (reachGrid[start] == CellWalkable) return start;

            int maxRing = Mathf.Max(reachGridW, reachGridH);
            for (int ring = 1; ring < maxRing; ring++)
            {
                int x0 = sx - ring;
                int x1 = sx + ring;
                int y0 = sy - ring;
                int y1 = sy + ring;

                for (int ix = Mathf.Max(0, x0); ix <= Mathf.Min(reachGridW - 1, x1); ix++)
                {
                    if (y0 >= 0 && reachGrid[y0 * reachGridW + ix] == CellWalkable)
                        return y0 * reachGridW + ix;
                    if (y1 < reachGridH && reachGrid[y1 * reachGridW + ix] == CellWalkable)
                        return y1 * reachGridW + ix;
                }

                for (int iy = Mathf.Max(0, y0 + 1); iy <= Mathf.Min(reachGridH - 1, y1 - 1); iy++)
                {
                    int row = iy * reachGridW;
                    if (x0 >= 0 && reachGrid[row + x0] == CellWalkable)
                        return row + x0;
                    if (x1 < reachGridW && reachGrid[row + x1] == CellWalkable)
                        return row + x1;
                }
            }

            return -1;
        }

        /// <summary>
        /// 统一贴墙滑动位移：先尝试完整位移，受阻后依次沿 X/Y 单轴滑动；
        /// waterOnly=true 时按水域范围约束。
        /// </summary>
        public static Vector2 MoveWithSlide(
            Vector2 pos, Vector2 delta, float radius, bool waterOnly, MapData currentMap)
        {
            if (delta.sqrMagnitude < 0.000001f) return pos;

            bool hasMap = currentMap != null;

            bool CanStand(Vector2 p) => waterOnly
                ? IsWater(currentMap, p)
                : IsWalkable(p, radius, hasMap);

            Vector2 next = pos + delta;
            if (CanStand(next)) return next;

            if (Mathf.Abs(delta.x) > 0.0001f)
            {
                Vector2 slideX = new Vector2(pos.x + delta.x, pos.y);
                if (CanStand(slideX)) return slideX;
            }

            if (Mathf.Abs(delta.y) > 0.0001f)
            {
                Vector2 slideY = new Vector2(pos.x, pos.y + delta.y);
                if (CanStand(slideY)) return slideY;
            }

            return pos;
        }

        /// <summary>
        /// 统一安全落点查找器：优先保证返回从出生点 BFS 连通可达的可行走位置。
        /// </summary>
        public static Vector2 FindNearestWalkable(
            Vector2 desired, float radius, Vector2 fallbackOrigin, Vector2 mapCenter,
            bool hasLoadedMap, float baseAngle = 0f)
        {
            return FindNearestReachable(
                desired, radius, fallbackOrigin, mapCenter, hasLoadedMap,
                waterMap: null, avoidWater: false, baseAngle: baseAngle);
        }

        /// <summary>
        /// 查找距离 desired 最近且玩家实际连通可达的落点；可选避开水域（用于经验球挤出与 BOSS 地砖）。
        /// 当沿 desired → fallbackOrigin（通常是玩家）方向上的首个可达岸边与绝对最近岸边距离接近时，
        /// 优先弹向玩家一侧，避免把掉落物挤到湖对岸。
        /// </summary>
        public static Vector2 FindNearestReachable(
            Vector2 desired, float radius, Vector2 fallbackOrigin, Vector2 mapCenter,
            bool hasLoadedMap, MapData waterMap = null, bool avoidWater = false, float baseAngle = 0f)
        {
            if (!hasLoadedMap) return desired;

            bool checkWater = avoidWater && waterMap != null && waterMap.water != null && waterMap.water.Length > 0;

            if (IsValidSpot(desired, radius, true, waterMap, checkWater)) return desired;

            if (TryFindNearestValidSpot(desired, radius, fallbackOrigin, mapCenter, waterMap, checkWater, baseAngle, out Vector2 spot))
            {
                return spot;
            }

            // 极端兜底（例如整张测试图全是水域）：退回仅保证玩家连通可达
            if (checkWater
                && TryFindNearestValidSpot(desired, radius, fallbackOrigin, mapCenter, waterMap, false, baseAngle, out spot))
            {
                return spot;
            }

            if (IsReachable(fallbackOrigin, radius, true)) return fallbackOrigin;
            if (IsReachable(mapCenter, radius, true)) return mapCenter;
            if (IsWalkable(fallbackOrigin, radius, true)) return fallbackOrigin;

            return mapCenter;
        }

        private static bool IsValidSpot(Vector2 p, float radius, bool hasLoadedMap, MapData waterMap, bool checkWater)
        {
            if (checkWater && IsWater(waterMap, p)) return false;
            return IsReachable(p, radius, hasLoadedMap);
        }

        private static bool TryFindNearestValidSpot(
            Vector2 desired, float radius, Vector2 fallbackOrigin, Vector2 mapCenter,
            MapData waterMap, bool checkWater, float baseAngle, out Vector2 result)
        {
            // 1) 沿 desired → fallbackOrigin 采样首个合法落点（面向玩家一侧的岸边）
            bool hasSeg = false;
            Vector2 segHit = desired;
            float segDist = float.MaxValue;

            float toOriginDist = Vector2.Distance(desired, fallbackOrigin);
            if (toOriginDist > 0.001f)
            {
                int steps = Mathf.Clamp(Mathf.CeilToInt(toOriginDist / 0.25f), 8, 96);
                for (int step = 1; step <= steps; step++)
                {
                    Vector2 candidate = Vector2.Lerp(desired, fallbackOrigin, step / (float)steps);
                    if (IsValidSpot(candidate, radius, true, waterMap, checkWater))
                    {
                        hasSeg = true;
                        segHit = candidate;
                        segDist = Vector2.Distance(desired, candidate);
                        break;
                    }
                }
            }

            // 2) 在 BFS 可达网格上做切比雪夫扩环，求全局欧氏最近可达点（同距离优先靠向 fallbackOrigin）
            bool hasRing = false;
            Vector2 ringHit = desired;
            float ringDistSqr = float.MaxValue;
            float ringDist = float.MaxValue;
            float ringOriginSqr = float.MaxValue;

            if (reachGridBuilt && reachGrid != null && reachGridW > 0 && reachGridH > 0)
            {
                int gx = WorldToCellX(desired.x);
                int gy = WorldToCellY(desired.y);
                float clampOffset = Vector2.Distance(desired, CellCenter(gx, gy));
                int maxRing = Mathf.Max(
                    Mathf.Max(gx, reachGridW - 1 - gx),
                    Mathf.Max(gy, reachGridH - 1 - gy));

                void ConsiderCell(int ix, int iy)
                {
                    if (reachGrid[iy * reachGridW + ix] != CellReachable) return;

                    Vector2 c = CellCenter(ix, iy);
                    float dSqr = (c - desired).sqrMagnitude;
                    if (dSqr > ringDistSqr + 0.0001f) return;

                    if (checkWater && IsWater(waterMap, c)) return;
                    if (!IsWalkable(c, radius, true)) return;

                    float oSqr = (c - fallbackOrigin).sqrMagnitude;
                    if (!hasRing || dSqr < ringDistSqr - 0.0001f || oSqr < ringOriginSqr)
                    {
                        hasRing = true;
                        ringHit = c;
                        ringDistSqr = dSqr;
                        ringDist = Mathf.Sqrt(dSqr);
                        ringOriginSqr = oSqr;
                    }
                }

                for (int ring = 0; ring <= maxRing; ring++)
                {
                    if (hasRing && ring * reachCellStep - clampOffset > ringDist) break;

                    if (ring == 0)
                    {
                        ConsiderCell(gx, gy);
                        continue;
                    }

                    int x0 = gx - ring;
                    int x1 = gx + ring;
                    int y0 = gy - ring;
                    int y1 = gy + ring;

                    int ixStart = Mathf.Max(0, x0);
                    int ixEnd = Mathf.Min(reachGridW - 1, x1);
                    if (y0 >= 0)
                    {
                        for (int ix = ixStart; ix <= ixEnd; ix++) ConsiderCell(ix, y0);
                    }
                    if (y1 < reachGridH)
                    {
                        for (int ix = ixStart; ix <= ixEnd; ix++) ConsiderCell(ix, y1);
                    }

                    int iyStart = Mathf.Max(0, y0 + 1);
                    int iyEnd = Mathf.Min(reachGridH - 1, y1 - 1);
                    if (x0 >= 0)
                    {
                        for (int iy = iyStart; iy <= iyEnd; iy++) ConsiderCell(x0, iy);
                    }
                    if (x1 < reachGridW)
                    {
                        for (int iy = iyStart; iy <= iyEnd; iy++) ConsiderCell(x1, iy);
                    }
                }
            }

            if (hasSeg && (!hasRing || segDist <= ringDist * 1.35f + 0.5f))
            {
                result = segHit;
                return true;
            }

            if (hasRing)
            {
                result = ringHit;
                return true;
            }

            // 3) 无可达网格时的传统回退
            for (int step = 1; step <= 10; step++)
            {
                Vector2 candidate = Vector2.Lerp(desired, mapCenter, step / 10f);
                if (IsValidSpot(candidate, radius, true, waterMap, checkWater))
                {
                    result = candidate;
                    return true;
                }
            }

            float[] radii = { 1.5f, 2.5f, 3.5f, 4.5f, 6f };

            for (int rIdx = 0; rIdx < radii.Length; rIdx++)
            {
                for (int k = 0; k < 16; k++)
                {
                    float a = baseAngle + k * (Mathf.PI * 2f / 16f);
                    Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));

                    Vector2 c1 = fallbackOrigin + dir * radii[rIdx];
                    if (IsValidSpot(c1, radius, true, waterMap, checkWater))
                    {
                        result = c1;
                        return true;
                    }

                    Vector2 c2 = mapCenter + dir * radii[rIdx];
                    if (IsValidSpot(c2, radius, true, waterMap, checkWater))
                    {
                        result = c2;
                        return true;
                    }
                }
            }

            result = default;
            return false;
        }

        public static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float len2 = ab.sqrMagnitude;

            if (len2 <= 0.000001f) return Vector2.Distance(p, a);

            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);

            return Vector2.Distance(p, a + ab * t);
        }

        public static List<Rect> CollectPortalRects(MapData data)
        {
            var doorRects = new List<Rect>(4);

            if (data == null || data.portals == null) return doorRects;

            for (int i = 0; i < data.portals.Length; i++)
            {
                var p = data.portals[i];
                if (p == null || p.rect == null) continue;

                var door = p.rect.ToRect();
                if (door.width > 0.001f && door.height > 0.001f) doorRects.Add(door);
            }

            return doorRects;
        }

        /// <summary>Liang-Barsky 线段-矩形裁剪：从线段墙中切掉穿过门洞的那一段。</summary>
        public static void CarveWallByDoor(Vector2 a, Vector2 b, Rect door, List<(Vector2 a, Vector2 b)> into)
        {
            Vector2 d = b - a;
            float t0 = 0f;
            float t1 = 1f;

            if (!ClipEdge(-d.x, a.x - door.xMin, ref t0, ref t1)
                || !ClipEdge(d.x, door.xMax - a.x, ref t0, ref t1)
                || !ClipEdge(-d.y, a.y - door.yMin, ref t0, ref t1)
                || !ClipEdge(d.y, door.yMax - a.y, ref t0, ref t1)
                || t1 <= t0 + 0.001f)
            {
                into.Add((a, b));
                return;
            }

            if (t0 > 0.001f)
            {
                into.Add((a, Vector2.Lerp(a, b, t0)));
            }

            if (t1 < 0.999f)
            {
                into.Add((Vector2.Lerp(a, b, t1), b));
            }
        }

        private static bool ClipEdge(float p, float q, ref float t0, ref float t1)
        {
            if (Mathf.Abs(p) < 0.000001f) return q >= 0f;

            float r = q / p;

            if (p < 0f)
            {
                if (r > t1) return false;
                if (r > t0) t0 = r;
            }
            else
            {
                if (r < t0) return false;
                if (r < t1) t1 = r;
            }

            return true;
        }

        private static void BuildWalls(MapData data, List<Rect> doorRects)
        {
            if (data.walls == null) return;

            for (int i = 0; i < data.walls.Length; i++)
            {
                var w = data.walls[i];
                if (w == null) continue;

                float half = Mathf.Max(0.05f, w.thickness * 0.5f);
                var pieces = new List<(Vector2 a, Vector2 b)>(4) { (w.A, w.B) };

                for (int d = 0; d < doorRects.Count; d++)
                {
                    if (pieces.Count == 0) break;

                    var next = new List<(Vector2 a, Vector2 b)>(pieces.Count + 2);

                    for (int k = 0; k < pieces.Count; k++)
                    {
                        CarveWallByDoor(pieces[k].a, pieces[k].b, doorRects[d], next);
                    }

                    pieces = next;
                }

                for (int k = 0; k < pieces.Count; k++)
                {
                    wallSegments.Add((pieces[k].a, pieces[k].b, half));
                }
            }
        }

        private static void BuildBlockers(MapData data, List<Rect> doorRects, Object logContext)
        {
            if (data.colliders == null) return;

            var raw = new List<Rect>(data.colliders.Length);

            for (int i = 0; i < data.colliders.Length; i++)
            {
                var c = data.colliders[i];
                if (c == null) continue;

                var rect = c.ToRect();

                if (rect.width <= 0.001f || rect.height <= 0.001f)
                {
                    Debug.LogWarning(
                        $"[地图] {data.id} 第 {i} 个 collider 宽或高为 0，已忽略。", logContext);
                    continue;
                }

                raw.Add(rect);
            }

            if (UsesCenterPivot(raw))
            {
                for (int i = 0; i < raw.Count; i++)
                {
                    var r = raw[i];
                    raw[i] = new Rect(
                        r.x - r.width * 0.5f,
                        r.y - r.height * 0.5f,
                        r.width,
                        r.height);
                }

                Debug.LogWarning(
                    $"[地图] {data.id} 的 colliders 是「中心点 + 宽高」格式，已自动换算成左下角。" +
                    "建议把生成器改成输出左下角，避免依赖这条兼容逻辑。", logContext);
            }

            for (int i = 0; i < raw.Count; i++)
            {
                var pieces = new List<Rect>(4) { raw[i] };

                for (int d = 0; d < doorRects.Count; d++)
                {
                    if (pieces.Count == 0) break;

                    var next = new List<Rect>(pieces.Count + 2);

                    for (int k = 0; k < pieces.Count; k++)
                    {
                        CarveDoor(pieces[k], doorRects[d], next);
                    }

                    pieces = next;
                }

                for (int k = 0; k < pieces.Count; k++) blockers.Add(pieces[k]);
            }
        }

        private static bool UsesCenterPivot(List<Rect> rects)
        {
            if (rects.Count == 0) return false;

            const float eps = 0.01f;
            bool foundOutOfBounds = false;

            for (int i = 0; i < rects.Count; i++)
            {
                var r = rects[i];

                bool outside =
                    r.xMin < -boundsHalfWidth - eps || r.xMax > boundsHalfWidth + eps ||
                    r.yMin < -boundsHalfHeight - eps || r.yMax > boundsHalfHeight + eps;

                if (!outside) continue;

                foundOutOfBounds = true;

                float centeredX = r.x - r.width * 0.5f;
                float centeredY = r.y - r.height * 0.5f;

                bool fitsWhenCentered =
                    centeredX >= -boundsHalfWidth - eps &&
                    centeredX + r.width <= boundsHalfWidth + eps &&
                    centeredY >= -boundsHalfHeight - eps &&
                    centeredY + r.height <= boundsHalfHeight + eps;

                if (!fitsWhenCentered) return false;
            }

            return foundOutOfBounds;
        }

        /// <summary>从一堵墙里切掉门所在的条带（横墙切左右，竖墙切上下）。</summary>
        public static void CarveDoor(Rect wall, Rect door, List<Rect> into)
        {
            if (!wall.Overlaps(door))
            {
                into.Add(wall);
                return;
            }

            if (wall.width >= wall.height)
            {
                float leftWidth = door.xMin - wall.xMin;
                if (leftWidth > 0.001f)
                {
                    into.Add(new Rect(wall.xMin, wall.yMin, leftWidth, wall.height));
                }

                float rightWidth = wall.xMax - door.xMax;
                if (rightWidth > 0.001f)
                {
                    into.Add(new Rect(door.xMax, wall.yMin, rightWidth, wall.height));
                }
            }
            else
            {
                float bottomHeight = door.yMin - wall.yMin;
                if (bottomHeight > 0.001f)
                {
                    into.Add(new Rect(wall.xMin, wall.yMin, wall.width, bottomHeight));
                }

                float topHeight = wall.yMax - door.yMax;
                if (topHeight > 0.001f)
                {
                    into.Add(new Rect(wall.xMin, door.yMax, wall.width, topHeight));
                }
            }
        }
    }
}
