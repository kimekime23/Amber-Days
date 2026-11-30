using System;
using System.Collections.Generic;
using UnityEngine;

namespace AmberDays.EditorTools
{
    /// <summary>
    /// 프로토타입 canvas 2D 텍스처를 C#으로 다시 그리기 위한 작은 래스터라이저.
    /// 좌표는 canvas처럼 왼쪽 위가 (0,0). 알파 블렌딩은 sRGB 값 그대로(canvas와 같음), 가장자리는 1픽셀 안티에일리어싱.
    /// </summary>
    public class ProtoCanvas
    {
        public readonly int W, H;
        readonly Color[] px;
        readonly System.Random rng;

        public ProtoCanvas(int w, int h, int seed = 1)
        {
            W = w;
            H = h;
            px = new Color[w * h];
            rng = new System.Random(seed);
        }

        /// <summary>프로토타입 srand(a,b).</summary>
        public float Rand(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        public static Color Hex(string hex, float alpha = 1f)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            c.a = alpha;
            return c;
        }

        public static Color Rgba(float r, float g, float b, float a) => new Color(r / 255f, g / 255f, b / 255f, a);

        /// <summary>CSS hsl(h, s%, l%).</summary>
        public static Color Hsl(float h, float s, float l)
        {
            s /= 100f;
            l /= 100f;
            float c = (1f - Mathf.Abs(2f * l - 1f)) * s;
            float hp = Mathf.Repeat(h, 360f) / 60f;
            float x = c * (1f - Mathf.Abs(hp % 2f - 1f));
            float r = 0, g = 0, b = 0;
            if (hp < 1) { r = c; g = x; }
            else if (hp < 2) { r = x; g = c; }
            else if (hp < 3) { g = c; b = x; }
            else if (hp < 4) { g = x; b = c; }
            else if (hp < 5) { r = x; b = c; }
            else { r = c; b = x; }
            float m = l - c * 0.5f;
            return new Color(r + m, g + m, b + m, 1f);
        }

        void Blend(int x, int y, Color c, float cover)
        {
            if (x < 0 || y < 0 || x >= W || y >= H || cover <= 0f) return;
            float a = c.a * Mathf.Clamp01(cover);
            int i = y * W + x;
            var d = px[i];
            float oa = a + d.a * (1f - a);
            if (oa <= 1e-5f) return;
            px[i] = new Color(
                (c.r * a + d.r * d.a * (1f - a)) / oa,
                (c.g * a + d.g * d.a * (1f - a)) / oa,
                (c.b * a + d.b * d.a * (1f - a)) / oa,
                oa);
        }

        public void Fill(Color c) => FillRect(0, 0, W, H, c);

        public void FillRect(float x, float y, float w, float h, Color c)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(x)), x1 = Mathf.Min(W, Mathf.CeilToInt(x + w));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(y)), y1 = Mathf.Min(H, Mathf.CeilToInt(y + h));
            for (int j = y0; j < y1; j++)
            {
                float cy = Mathf.Clamp01(Mathf.Min(j + 1, y + h) - Mathf.Max(j, y));
                for (int i = x0; i < x1; i++)
                {
                    float cx = Mathf.Clamp01(Mathf.Min(i + 1, x + w) - Mathf.Max(i, x));
                    Blend(i, j, c, cx * cy);
                }
            }
        }

        /// <summary>부호 거리 함수(안쪽 음수)로 채우기.</summary>
        void FillSdf(float bx0, float by0, float bx1, float by1, Func<float, float, float> sdf, Color c)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(bx0) - 1), x1 = Mathf.Min(W, Mathf.CeilToInt(bx1) + 1);
            int y0 = Mathf.Max(0, Mathf.FloorToInt(by0) - 1), y1 = Mathf.Min(H, Mathf.CeilToInt(by1) + 1);
            for (int j = y0; j < y1; j++)
                for (int i = x0; i < x1; i++)
                    Blend(i, j, c, 0.5f - sdf(i + 0.5f, j + 0.5f));
        }

        public void FillCircle(float cx, float cy, float r, Color c) =>
            FillSdf(cx - r, cy - r, cx + r, cy + r, (x, y) => Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - r, c);

        /// <summary>canvas ellipse(cx, cy, rx, ry, rotation).</summary>
        public void FillEllipse(float cx, float cy, float rx, float ry, float rot, Color c)
        {
            float cs = Mathf.Cos(rot), sn = Mathf.Sin(rot), m = Mathf.Max(rx, ry);
            FillSdf(cx - m, cy - m, cx + m, cy + m, (x, y) =>
            {
                float dx = x - cx, dy = y - cy;
                float u = (dx * cs + dy * sn) / rx, v = (-dx * sn + dy * cs) / ry;
                return (Mathf.Sqrt(u * u + v * v) - 1f) * Mathf.Min(rx, ry);
            }, c);
        }

        public void FillRoundRect(float x, float y, float w, float h, float r, Color c)
        {
            float hx = w * 0.5f, hy = h * 0.5f, cx = x + hx, cy = y + hy;
            FillSdf(x, y, x + w, y + h, (px_, py_) =>
            {
                float qx = Mathf.Abs(px_ - cx) - (hx - r), qy = Mathf.Abs(py_ - cy) - (hy - r);
                float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
                return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
            }, c);
        }

        /// <summary>볼록·오목 상관없는 다각형 채우기(짝홀 규칙, 2×2 표본).</summary>
        public void FillPolygon(IList<Vector2> pts, Color c)
        {
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            foreach (var p in pts) { minX = Mathf.Min(minX, p.x); minY = Mathf.Min(minY, p.y); maxX = Mathf.Max(maxX, p.x); maxY = Mathf.Max(maxY, p.y); }
            int x0 = Mathf.Max(0, Mathf.FloorToInt(minX)), x1 = Mathf.Min(W, Mathf.CeilToInt(maxX));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(minY)), y1 = Mathf.Min(H, Mathf.CeilToInt(maxY));
            for (int j = y0; j < y1; j++)
                for (int i = x0; i < x1; i++)
                {
                    int hit = 0;
                    for (int s = 0; s < 4; s++)
                        if (Inside(pts, i + 0.25f + (s % 2) * 0.5f, j + 0.25f + (s / 2) * 0.5f)) hit++;
                    Blend(i, j, c, hit / 4f);
                }
        }

        static bool Inside(IList<Vector2> pts, float x, float y)
        {
            bool inside = false;
            for (int i = 0, k = pts.Count - 1; i < pts.Count; k = i++)
                if ((pts[i].y > y) != (pts[k].y > y) && x < (pts[k].x - pts[i].x) * (y - pts[i].y) / (pts[k].y - pts[i].y) + pts[i].x)
                    inside = !inside;
            return inside;
        }

        /// <summary>꺾은선 긋기. dash = (그음, 쉼) 픽셀, null이면 실선. 한 번에 덮개 마스크를 만들어 겹친 곳이 진해지지 않게 함.</summary>
        public void Stroke(IList<Vector2> pts, float width, Color c, Vector2? dash = null)
        {
            if (pts.Count < 2) return;
            var segs = new List<(Vector2 a, Vector2 b)>();
            if (dash == null)
                for (int i = 0; i < pts.Count - 1; i++) segs.Add((pts[i], pts[i + 1]));
            else
            {
                float on = dash.Value.x, off = dash.Value.y, phase = 0f;
                bool drawing = true;
                for (int i = 0; i < pts.Count - 1; i++)
                {
                    var a = pts[i];
                    var b = pts[i + 1];
                    float len = Vector2.Distance(a, b), t = 0f;
                    while (t < len)
                    {
                        float left = (drawing ? on : off) - phase;
                        float step = Mathf.Min(left, len - t);
                        if (drawing) segs.Add((Vector2.Lerp(a, b, t / len), Vector2.Lerp(a, b, (t + step) / len)));
                        t += step;
                        phase += step;
                        if (phase >= (drawing ? on : off) - 1e-4f) { phase = 0f; drawing = !drawing; }
                    }
                }
            }

            float hw = width * 0.5f;
            var mask = new Dictionary<int, float>();
            foreach (var (a, b) in segs)
            {
                int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x) - hw - 1)), x1 = Mathf.Min(W, Mathf.CeilToInt(Mathf.Max(a.x, b.x) + hw + 1));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y) - hw - 1)), y1 = Mathf.Min(H, Mathf.CeilToInt(Mathf.Max(a.y, b.y) + hw + 1));
                var ab = b - a;
                float l2 = Mathf.Max(1e-6f, ab.sqrMagnitude);
                for (int j = y0; j < y1; j++)
                    for (int i = x0; i < x1; i++)
                    {
                        var p = new Vector2(i + 0.5f, j + 0.5f);
                        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / l2);
                        float d = Vector2.Distance(p, a + ab * t);
                        // 1픽셀보다 가는 선은 진하기로 표현(canvas처럼)
                        float cover = width < 1f ? Mathf.Clamp01(1f - d) * width : Mathf.Clamp01(hw - d + 0.5f);
                        int k = j * W + i;
                        if (cover > 0f && (!mask.TryGetValue(k, out var m) || cover > m)) mask[k] = cover;
                    }
            }
            foreach (var kv in mask) Blend(kv.Key % W, kv.Key / W, c, kv.Value);
        }

        public void Line(float x0, float y0, float x1, float y1, float width, Color c) =>
            Stroke(new[] { new Vector2(x0, y0), new Vector2(x1, y1) }, width, c);

        public static List<Vector2> Quadratic(Vector2 p0, Vector2 p1, Vector2 p2, int n = 16)
        {
            var r = new List<Vector2>();
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n, u = 1f - t;
                r.Add(u * u * p0 + 2f * u * t * p1 + t * t * p2);
            }
            return r;
        }

        public static List<Vector2> Cubic(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, int n = 24)
        {
            var r = new List<Vector2>();
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n, u = 1f - t;
                r.Add(u * u * u * p0 + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * p3);
            }
            return r;
        }

        public static List<Vector2> Circle(float cx, float cy, float r, int n = 96)
        {
            var pts = new List<Vector2>();
            for (int i = 0; i <= n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2f;
                pts.Add(new Vector2(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r));
            }
            return pts;
        }

        /// <summary>둥근 사각형 둘레(시계 방향, 닫힘).</summary>
        public static List<Vector2> RoundRectPath(float x, float y, float w, float h, float r, int arcN = 10)
        {
            var pts = new List<Vector2>();
            void Arc(float cx, float cy, float a0)
            {
                for (int i = 0; i <= arcN; i++)
                {
                    float a = a0 + i / (float)arcN * Mathf.PI * 0.5f;
                    pts.Add(new Vector2(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r));
                }
            }
            Arc(x + w - r, y + r, -Mathf.PI * 0.5f);
            Arc(x + w - r, y + h - r, 0f);
            Arc(x + r, y + h - r, Mathf.PI * 0.5f);
            Arc(x + r, y + r, Mathf.PI);
            pts.Add(pts[0]);
            return pts;
        }

        /// <summary>Texture2D 픽셀(아래가 0인 줄 순서로 뒤집음).</summary>
        public Color[] Pixels()
        {
            var o = new Color[W * H];
            for (int y = 0; y < H; y++)
                Array.Copy(px, y * W, o, (H - 1 - y) * W, W);
            return o;
        }
    }
}
