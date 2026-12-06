using System.Collections.Generic;
using UnityEngine;

namespace Campus
{
    /// <summary>
    /// 地图 2D 碰撞几何、门洞切割、可行走查询与贴墙滑动计算的纯数学模块。
    /// </summary>
    public static class MapCollision
    {
        private static readonly List<Rect> blockers = new List<Rect>(32);
        private static readonly List<(Vector2 a, Vector2 b, float half)> wallSegments =
            new List<(Vector2, Vector2, float)>(128);

        private static float boundsHalfWidth = 16f;
        private static float boundsHalfHeight = 16f;

        public static IReadOnlyList<Rect> Blockers => blockers;
        public static IReadOnlyList<(Vector2 a, Vector2 b, float half)> WallSegments => wallSegments;
        public static float BoundsHalfWidth => boundsHalfWidth;
        public static float BoundsHalfHeight => boundsHalfHeight;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Clear()
        {
            blockers.Clear();
            wallSegments.Clear();
            boundsHalfWidth = 16f;
            boundsHalfHeight = 16f;
        }

        public static void Rebuild(MapData data, Object logContext = null)
        {
            blockers.Clear();
            wallSegments.Clear();

            if (data == null)
            {
                boundsHalfWidth = 16f;
                boundsHalfHeight = 16f;
                return;
            }

            boundsHalfWidth = Mathf.Max(1f, data.WidthMeters * 0.5f);
            boundsHalfHeight = Mathf.Max(1f, data.HeightMeters * 0.5f);

            var doorRects = CollectPortalRects(data);
            BuildWalls(data, doorRects);
            BuildBlockers(data, doorRects, logContext);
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
        /// 统一安全落点查找器：当目标点落在墙体/图外时，依次沿 fallbackOrigin → mapCenter 回退，
        /// 并进行多圈环形螺旋搜索，保证返回可行走位置。
        /// </summary>
        public static Vector2 FindNearestWalkable(
            Vector2 desired, float radius, Vector2 fallbackOrigin, Vector2 mapCenter,
            bool hasLoadedMap, float baseAngle = 0f)
        {
            if (IsWalkable(desired, radius, hasLoadedMap)) return desired;

            for (int step = 1; step <= 8; step++)
            {
                Vector2 candidate = Vector2.Lerp(desired, fallbackOrigin, step / 8f);
                if (IsWalkable(candidate, radius, hasLoadedMap)) return candidate;
            }

            for (int step = 1; step <= 10; step++)
            {
                Vector2 candidate = Vector2.Lerp(desired, mapCenter, step / 10f);
                if (IsWalkable(candidate, radius, hasLoadedMap)) return candidate;
            }

            float[] radii = { 1.5f, 2.5f, 3.5f, 4.5f, 6f };

            for (int rIdx = 0; rIdx < radii.Length; rIdx++)
            {
                for (int k = 0; k < 16; k++)
                {
                    float a = baseAngle + k * (Mathf.PI * 2f / 16f);
                    Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));

                    Vector2 c1 = fallbackOrigin + dir * radii[rIdx];
                    if (IsWalkable(c1, radius, hasLoadedMap)) return c1;

                    Vector2 c2 = mapCenter + dir * radii[rIdx];
                    if (IsWalkable(c2, radius, hasLoadedMap)) return c2;
                }
            }

            if (IsWalkable(fallbackOrigin, radius, hasLoadedMap)) return fallbackOrigin;

            return mapCenter;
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
