using System.Collections.Generic;
using UnityEngine;

namespace Campus.EditorTools.SpeedrunBot
{
    /// <summary>
    /// 0.5m 轻量网格 BFS 寻路、视线平滑与精确分支限界 TSP（用于樱花树 / 餐桌 / 诊断台 / 雕像地砖）。
    /// </summary>
    internal sealed class BotNavigation
    {
        private const float CellStep = 0.5f;

        private string gridMapId;
        private int gridW;
        private int gridH;
        private float gridMinX;
        private float gridMinY;
        private bool[] walkable;
        private int[] bfsDist;
        private int[] bfsPrev;
        private int[] bfsQueue;

        private readonly List<Vector2> currentPath = new List<Vector2>(64);
        private Vector2 cachedGoal;
        private float nextPathAt;

        private readonly int[] tspBestOrder = new int[16];
        private readonly int[] tspWorkOrder = new int[16];
        private readonly bool[] tspUsed = new bool[16];
        private float tspBestLen;

        public void Reset()
        {
            gridMapId = null;
            InvalidatePath();
        }

        public void InvalidatePath()
        {
            currentPath.Clear();
            nextPathAt = 0f;
        }

        public void EnsureGrid(string mapId, float radius)
        {
            if (mapId == gridMapId || string.IsNullOrEmpty(mapId)) return;

            gridMapId = mapId;
            float hw = MapCollision.BoundsHalfWidth;
            float hh = MapCollision.BoundsHalfHeight;
            gridMinX = -hw;
            gridMinY = -hh;
            gridW = Mathf.Clamp(Mathf.CeilToInt((hw * 2f) / CellStep), 8, 160);
            gridH = Mathf.Clamp(Mathf.CeilToInt((hh * 2f) / CellStep), 8, 160);
            int total = gridW * gridH;

            walkable = new bool[total];
            bfsDist = new int[total];
            bfsPrev = new int[total];
            bfsQueue = new int[total];

            for (int y = 0; y < gridH; y++)
            {
                float wy = gridMinY + (y + 0.5f) * CellStep;
                int row = y * gridW;
                for (int x = 0; x < gridW; x++)
                {
                    float wx = gridMinX + (x + 0.5f) * CellStep;
                    walkable[row + x] = MapCollision.IsWalkable(new Vector2(wx, wy), radius, true);
                }
            }
            InvalidatePath();
        }

        public Vector2 ResolveWaypoint(Vector2 start, Vector2 goal)
        {
            if (HasClearLine(start, goal, 0.36f)) return goal;
            if (walkable == null || gridW == 0) return goal;

            if (Time.time >= nextPathAt || (goal - cachedGoal).sqrMagnitude > 0.64f || currentPath.Count == 0)
            {
                cachedGoal = goal;
                nextPathAt = Time.time + 0.25f;
                ComputeBfsPath(start, goal);
            }

            while (currentPath.Count > 1 && (currentPath[0] - start).sqrMagnitude < 0.75f * 0.75f)
            {
                currentPath.RemoveAt(0);
            }

            int farthest = 0;
            int maxLook = Mathf.Min(currentPath.Count - 1, 8);
            for (int i = maxLook; i >= 1; i--)
            {
                if (HasClearLine(start, currentPath[i], 0.36f))
                {
                    farthest = i;
                    break;
                }
            }
            return currentPath.Count > 0 ? currentPath[farthest] : goal;
        }

        /// <summary>精确分支限界 TSP（n &lt;= 10；超出时回退最近邻），支持轻微终点偏好。</summary>
        public bool SolveTspFirst(List<Vector2> points, Vector2 start, Vector2? endHint, float endWeight, out Vector2 first)
        {
            int n = points.Count;
            if (n == 0) { first = start; return false; }
            if (n == 1) { first = points[0]; return true; }

            if (n > 10)
            {
                int bi = 0;
                float bd = float.MaxValue;
                for (int i = 0; i < n; i++)
                {
                    float d = (points[i] - start).sqrMagnitude;
                    if (d < bd) { bd = d; bi = i; }
                }
                first = points[bi];
                return true;
            }

            for (int i = 0; i < n; i++) tspUsed[i] = false;
            tspBestLen = float.MaxValue;
            tspBestOrder[0] = 0;
            TspDfs(points, 0, n, start, 0f, endHint, endWeight);
            first = points[tspBestOrder[0]];
            return true;
        }

        private void TspDfs(List<Vector2> pts, int depth, int n, Vector2 cur, float acc, Vector2? endHint, float endWeight)
        {
            if (acc >= tspBestLen) return;
            if (depth == n)
            {
                float total = acc + (endHint.HasValue ? Vector2.Distance(cur, endHint.Value) * endWeight : 0f);
                if (total < tspBestLen)
                {
                    tspBestLen = total;
                    for (int i = 0; i < n; i++) tspBestOrder[i] = tspWorkOrder[i];
                }
                return;
            }

            for (int i = 0; i < n; i++)
            {
                if (tspUsed[i]) continue;
                float step = Vector2.Distance(cur, pts[i]);
                if (acc + step >= tspBestLen) continue;
                tspUsed[i] = true;
                tspWorkOrder[depth] = i;
                TspDfs(pts, depth + 1, n, pts[i], acc + step, endHint, endWeight);
                tspUsed[i] = false;
            }
        }

        private void ComputeBfsPath(Vector2 start, Vector2 goal)
        {
            currentPath.Clear();
            int total = gridW * gridH;
            int sIdx = FindNearestWalkableCell(WorldToCell(start));
            int gIdx = FindNearestWalkableCell(WorldToCell(goal));
            if (sIdx < 0 || gIdx < 0 || sIdx == gIdx)
            {
                currentPath.Add(goal);
                return;
            }

            for (int i = 0; i < total; i++)
            {
                bfsDist[i] = -1;
                bfsPrev[i] = -1;
            }

            int head = 0, tail = 0;
            bfsQueue[tail++] = sIdx;
            bfsDist[sIdx] = 0;

            int[] dx = { 1, -1, 0, 0, 1, 1, -1, -1 };
            int[] dy = { 0, 0, 1, -1, 1, -1, 1, -1 };

            bool reached = false;
            while (head < tail)
            {
                int cur = bfsQueue[head++];
                if (cur == gIdx) { reached = true; break; }
                int cx = cur % gridW;
                int cy = cur / gridW;
                int nd = bfsDist[cur] + 1;

                for (int k = 0; k < 8; k++)
                {
                    int nx = cx + dx[k];
                    int ny = cy + dy[k];
                    if (nx < 0 || nx >= gridW || ny < 0 || ny >= gridH) continue;
                    int ni = ny * gridW + nx;
                    if (!walkable[ni] || bfsDist[ni] >= 0) continue;
                    if (k >= 4 && (!walkable[cy * gridW + nx] || !walkable[ny * gridW + cx])) continue;

                    bfsDist[ni] = nd;
                    bfsPrev[ni] = cur;
                    bfsQueue[tail++] = ni;
                }
            }

            if (!reached)
            {
                currentPath.Add(goal);
                return;
            }

            int p = gIdx;
            int guard = 0;
            while (p != -1 && p != sIdx && guard++ < total)
            {
                currentPath.Add(CellToWorld(p));
                p = bfsPrev[p];
            }
            currentPath.Reverse();
            currentPath.Add(goal);
        }

        private int WorldToCell(Vector2 w)
        {
            int x = Mathf.Clamp(Mathf.FloorToInt((w.x - gridMinX) / CellStep), 0, gridW - 1);
            int y = Mathf.Clamp(Mathf.FloorToInt((w.y - gridMinY) / CellStep), 0, gridH - 1);
            return y * gridW + x;
        }

        private Vector2 CellToWorld(int idx)
        {
            int x = idx % gridW;
            int y = idx / gridW;
            return new Vector2(gridMinX + (x + 0.5f) * CellStep, gridMinY + (y + 0.5f) * CellStep);
        }

        private int FindNearestWalkableCell(int idx)
        {
            if (walkable[idx]) return idx;
            int cx = idx % gridW;
            int cy = idx / gridW;
            for (int r = 1; r <= 12; r++)
            {
                for (int dy = -r; dy <= r; dy++)
                {
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Mathf.Abs(dx) != r && Mathf.Abs(dy) != r) continue;
                        int nx = cx + dx;
                        int ny = cy + dy;
                        if (nx < 0 || nx >= gridW || ny < 0 || ny >= gridH) continue;
                        int ni = ny * gridW + nx;
                        if (walkable[ni]) return ni;
                    }
                }
            }
            return -1;
        }

        private static bool HasClearLine(Vector2 a, Vector2 b, float radius)
        {
            float dist = Vector2.Distance(a, b);
            if (dist < 0.2f) return true;
            int steps = Mathf.CeilToInt(dist / 0.35f);
            for (int i = 1; i < steps; i++)
            {
                if (!MapCollision.IsWalkable(Vector2.Lerp(a, b, i / (float)steps), radius, true)) return false;
            }
            return true;
        }
    }
}
