using System.Collections.Generic;
using UnityEngine;

namespace AmberDays.World
{
    /// <summary>
    /// 방 바닥 격자(0.2m) A* 길찾기. CollisionWorld의 충돌(원·회전 박스)을 피해 경유점을 만듦.
    /// 프로토타입 고양이는 목표로 직선만 걸어서 가구에 막히면 목표를 버렸는데, 높은 잠자리(침대·바구니)에
    /// 닿지 못하는 경우가 많아 추가함. 경로는 보이는 점끼리 건너뛰어 다듬음.
    /// </summary>
    public static class GridPath
    {
        const float Cell = 0.2f;

        /// <summary>a→b 선분이 반경 r로 막히지 않는지(0.1m 간격 샘플).</summary>
        public static bool LineFree(Vector3 a, Vector3 b, float r)
        {
            float d = new Vector2(b.x - a.x, b.z - a.z).magnitude;
            int n = Mathf.Max(1, Mathf.CeilToInt(d / 0.1f));
            for (int i = 1; i <= n; i++)
            {
                float k = i / (float)n;
                if (CollisionWorld.Blocked(Mathf.Lerp(a.x, b.x, k), Mathf.Lerp(a.z, b.z, k), r)) return false;
            }
            return true;
        }

        /// <summary>
        /// from→to 경로를 result에 채움(시작점 제외, 마지막 = 목표 또는 목표에서 가장 가까운 빈 칸).
        /// 길이 없으면 목표 하나만 넣음(직선으로 시도). 반환값: 경로를 찾았는지.
        /// </summary>
        public static bool Find(Vector3 from, Vector3 to, float r, List<Vector3> result)
        {
            result.Clear();
            to.y = 0f;
            if (LineFree(from, to, r))
            {
                result.Add(to);
                return true;
            }

            var b = CollisionWorld.Bounds;
            int w = Mathf.CeilToInt(b.width / Cell), h = Mathf.CeilToInt(b.height / Cell);
            var blocked = new bool[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    blocked[y * w + x] = CollisionWorld.Blocked(b.xMin + (x + 0.5f) * Cell, b.yMin + (y + 0.5f) * Cell, r);

            int start = CellOf(from, b, w, h), goal = CellOf(to, b, w, h);
            bool goalFree = !blocked[goal];
            if (!goalFree) goal = NearestFree(goal, blocked, w, h);
            if (goal < 0)
            {
                result.Add(to);
                return false;
            }
            blocked[start] = false; // 밀려서 살짝 겹친 시작 칸은 허용

            var g = new float[w * h];
            var came = new int[w * h];
            var closed = new bool[w * h];
            for (int i = 0; i < g.Length; i++) { g[i] = float.MaxValue; came[i] = -1; }
            var open = new Heap();
            g[start] = 0f;
            open.Push(start, Heur(start, goal, w));
            bool found = false;
            while (open.Count > 0)
            {
                int c = open.Pop();
                if (closed[c]) continue;
                if (c == goal) { found = true; break; }
                closed[c] = true;
                int cx = c % w, cy = c / w;
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (dx == 0 && dy == 0) continue;
                        int nx = cx + dx, ny = cy + dy;
                        if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                        int n = ny * w + nx;
                        if (blocked[n] || closed[n]) continue;
                        // 대각선은 양옆이 비어 있을 때만(모서리 깎기 방지)
                        if (dx != 0 && dy != 0 && (blocked[cy * w + nx] || blocked[ny * w + cx])) continue;
                        float ng = g[c] + (dx != 0 && dy != 0 ? 1.4142f : 1f);
                        if (ng >= g[n]) continue;
                        g[n] = ng;
                        came[n] = c;
                        open.Push(n, ng + Heur(n, goal, w));
                    }
            }
            if (!found)
            {
                result.Add(to);
                return false;
            }

            var cells = new List<Vector3>();
            for (int c = goal; c != start && c >= 0; c = came[c]) cells.Add(Center(c, b, w));
            cells.Reverse();
            if (cells.Count == 0)
            {
                result.Add(goalFree ? to : Center(goal, b, w));
                return true;
            }
            if (goalFree) cells[cells.Count - 1] = to;

            // 다듬기: 지금 점에서 보이는 가장 먼 경유점으로 건너뜀
            var cur = from;
            int idx = 0;
            while (idx < cells.Count)
            {
                int far = idx;
                for (int j = cells.Count - 1; j > idx; j--)
                    if (LineFree(cur, cells[j], r * 0.9f)) { far = j; break; }
                result.Add(cells[far]);
                cur = cells[far];
                idx = far + 1;
            }
            return true;
        }

        static int CellOf(Vector3 p, Rect b, int w, int h)
        {
            int x = Mathf.Clamp(Mathf.FloorToInt((p.x - b.xMin) / Cell), 0, w - 1);
            int y = Mathf.Clamp(Mathf.FloorToInt((p.z - b.yMin) / Cell), 0, h - 1);
            return y * w + x;
        }

        static Vector3 Center(int c, Rect b, int w) =>
            new Vector3(b.xMin + (c % w + 0.5f) * Cell, 0f, b.yMin + (c / w + 0.5f) * Cell);

        static float Heur(int a, int b, int w)
        {
            int dx = Mathf.Abs(a % w - b % w), dy = Mathf.Abs(a / w - b / w);
            return Mathf.Max(dx, dy) + 0.4142f * Mathf.Min(dx, dy);
        }

        static int NearestFree(int c, bool[] blocked, int w, int h)
        {
            int cx = c % w, cy = c / w;
            for (int rad = 1; rad < Mathf.Max(w, h); rad++)
            {
                int best = -1;
                float bestD = float.MaxValue;
                for (int y = cy - rad; y <= cy + rad; y++)
                    for (int x = cx - rad; x <= cx + rad; x++)
                    {
                        if (x < 0 || y < 0 || x >= w || y >= h || blocked[y * w + x]) continue;
                        if (Mathf.Max(Mathf.Abs(x - cx), Mathf.Abs(y - cy)) != rad) continue;
                        float d = (x - cx) * (x - cx) + (y - cy) * (y - cy);
                        if (d < bestD) { bestD = d; best = y * w + x; }
                    }
                if (best >= 0) return best;
            }
            return -1;
        }

        /// <summary>최소 힙(칸 번호, 우선순위).</summary>
        class Heap
        {
            readonly List<int> items = new List<int>();
            readonly List<float> keys = new List<float>();
            public int Count => items.Count;

            public void Push(int item, float key)
            {
                items.Add(item);
                keys.Add(key);
                int i = items.Count - 1;
                while (i > 0)
                {
                    int p = (i - 1) / 2;
                    if (keys[p] <= keys[i]) break;
                    Swap(i, p);
                    i = p;
                }
            }

            public int Pop()
            {
                int top = items[0];
                int last = items.Count - 1;
                Swap(0, last);
                items.RemoveAt(last);
                keys.RemoveAt(last);
                int i = 0;
                while (true)
                {
                    int l = i * 2 + 1, r = l + 1, m = i;
                    if (l < items.Count && keys[l] < keys[m]) m = l;
                    if (r < items.Count && keys[r] < keys[m]) m = r;
                    if (m == i) break;
                    Swap(i, m);
                    i = m;
                }
                return top;
            }

            void Swap(int a, int b)
            {
                (items[a], items[b]) = (items[b], items[a]);
                (keys[a], keys[b]) = (keys[b], keys[a]);
            }
        }
    }
}
