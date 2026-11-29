using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace AmberDays.UI
{
    /// <summary>
    /// 다이어리 스티커(벡터, viewBox 48). 세 번 칠해서 다이컷 스티커처럼 보임:
    /// 그림자(아래로 살짝) → 하얀 테두리(두껍게) → 색 + 갈색 선 + 디테일.
    /// </summary>
    public static class DiaryStickers
    {
        public sealed class Pen
        {
            public Painter2D p;
            public float s;
            public int pass; // 0 그림자, 1 하얀 테두리, 2 색
            Vector2 off;

            static readonly Color ShadowC = new Color(0.24f, 0.14f, 0.08f, 0.28f);
            static readonly Color Ink = new Color32(0x5c, 0x3a, 0x2b, 0xff);
            const float Cut = 6.5f;

            public bool Detail => pass == 2;
            public void SetPass(int i) { pass = i; off = i == 0 ? new Vector2(0.6f, 1.6f) : Vector2.zero; }
            public Vector2 P(float x, float y) => (new Vector2(x, y) + off) * s;

            /// <summary>지금 그린 경로를 채움(테두리 단계에선 하얗게 두껍게).</summary>
            public void Fill(Color c)
            {
                if (pass < 2)
                {
                    var w = pass == 0 ? ShadowC : Color.white;
                    p.fillColor = p.strokeColor = w;
                    p.lineWidth = Cut * s;
                    p.Fill();
                    p.Stroke();
                    return;
                }
                p.fillColor = c;
                p.Fill();
                p.strokeColor = Ink;
                p.lineWidth = 1.5f * s;
                p.Stroke();
            }

            /// <summary>선(줄기 등). 테두리 단계에선 하얗게 두껍게.</summary>
            public void Line(Color c, float w)
            {
                if (pass < 2)
                {
                    p.strokeColor = pass == 0 ? ShadowC : Color.white;
                    p.lineWidth = (w + Cut) * s;
                }
                else
                {
                    p.strokeColor = c;
                    p.lineWidth = w * s;
                }
                p.Stroke();
            }

            /// <summary>디테일 채우기(색 단계에서만, 테두리 없이).</summary>
            public void Dot(Color c)
            {
                if (!Detail) return;
                p.fillColor = c;
                p.Fill();
            }

            public void Ellipse(float cx, float cy, float rx, float ry)
            {
                const float k = 0.5523f;
                p.BeginPath();
                p.MoveTo(P(cx + rx, cy));
                p.BezierCurveTo(P(cx + rx, cy + k * ry), P(cx + k * rx, cy + ry), P(cx, cy + ry));
                p.BezierCurveTo(P(cx - k * rx, cy + ry), P(cx - rx, cy + k * ry), P(cx - rx, cy));
                p.BezierCurveTo(P(cx - rx, cy - k * ry), P(cx - k * rx, cy - ry), P(cx, cy - ry));
                p.BezierCurveTo(P(cx + k * rx, cy - ry), P(cx + rx, cy - k * ry), P(cx + rx, cy));
                p.ClosePath();
            }

            public void Poly(params float[] xy)
            {
                p.BeginPath();
                p.MoveTo(P(xy[0], xy[1]));
                for (int i = 2; i < xy.Length; i += 2) p.LineTo(P(xy[i], xy[i + 1]));
                p.ClosePath();
            }

            public void Seg(float x0, float y0, float x1, float y1)
            {
                p.BeginPath();
                p.MoveTo(P(x0, y0));
                p.LineTo(P(x1, y1));
            }
        }

        public static readonly (string id, string name, Action<Pen> draw)[] All =
        {
            ("maple", "단풍잎", Maple),
            ("pumpkin", "호박", Pumpkin),
            ("cat", "고양이", Cat),
            ("paw", "발자국", Paw),
            ("heart", "하트", Heart),
            ("mushroom", "버섯", Mushroom),
            ("tea", "찻잔", Tea),
            ("acorn", "도토리", Acorn),
            ("star", "별", Star),
            ("flower", "꽃", Flower),
            ("fish", "물고기", Fish),
            ("house", "오두막", House),
            ("leaf", "잎사귀", Leaf),
        };

        public static Action<Pen> Find(string id)
        {
            foreach (var s in All) if (s.id == id) return s.draw;
            return null;
        }

        /// <summary>스티커 하나를 그리는 요소(크기는 호출하는 쪽에서).</summary>
        public static VisualElement Make(string id)
        {
            var e = new VisualElement();
            var draw = Find(id);
            if (draw != null)
                e.generateVisualContent += ctx =>
                {
                    var pen = new Pen { p = ctx.painter2D, s = ctx.visualElement.contentRect.width / 48f };
                    pen.p.lineJoin = LineJoin.Round;
                    pen.p.lineCap = LineCap.Round;
                    for (int i = 0; i < 3; i++)
                    {
                        pen.SetPass(i);
                        draw(pen);
                    }
                };
            return e;
        }

        static Color C(uint rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 0xff);
        static readonly Color Ink = C(0x5c3a2b);

        // ------------------------------------------------------------ 모양

        static void Maple(Pen k)
        {
            k.Seg(24, 33, 25, 44);
            k.Line(C(0x8e3f25), 2.2f);
            k.Poly(24, 4, 28, 13, 34, 9, 32, 19, 41, 15, 38, 24, 45, 26, 36, 31, 38, 37, 27, 33, 24, 35,
                   21, 33, 10, 37, 12, 31, 3, 26, 10, 24, 7, 15, 16, 19, 14, 9, 20, 13);
            k.Fill(C(0xd9542b));
            if (k.Detail)
            {
                foreach (var (x, y) in new[] { (24f, 10f), (36f, 18f), (12f, 18f), (38f, 28f), (10f, 28f) })
                {
                    k.Seg(24, 32, x, y);
                    k.Line(C(0xa33c1f), 1.1f);
                }
            }
        }

        static void Pumpkin(Pen k)
        {
            var o = C(0xe9783a);
            k.Seg(24, 15, 26, 8);
            k.Line(C(0x5c3a2b), 3f);
            k.Ellipse(15, 29, 9, 11); k.Fill(o);
            k.Ellipse(33, 29, 9, 11); k.Fill(o);
            k.Ellipse(24, 29, 8, 12.5f); k.Fill(C(0xf08f45));
            if (k.Detail)
            {
                k.p.BeginPath();
                k.p.MoveTo(k.P(26, 12));
                k.p.BezierCurveTo(k.P(30, 8), k.P(36, 9), k.P(37, 13));
                k.p.BezierCurveTo(k.P(33, 15), k.P(29, 14), k.P(26, 12));
                k.Fill(C(0x7d7b43));
            }
        }

        static void Cat(Pen k)
        {
            var fur = C(0xe39a52);
            k.Poly(9, 24, 12, 6, 22, 15); k.Fill(fur);
            k.Poly(39, 24, 36, 6, 26, 15); k.Fill(fur);
            k.Ellipse(24, 28, 16, 13); k.Fill(fur);
            if (!k.Detail) return;
            k.Poly(12.5f, 19, 13.5f, 10, 19, 15); k.Dot(C(0xf2b9a8));
            k.Poly(35.5f, 19, 34.5f, 10, 29, 15); k.Dot(C(0xf2b9a8));
            k.Ellipse(18, 27, 2, 2.4f); k.Dot(Ink);
            k.Ellipse(30, 27, 2, 2.4f); k.Dot(Ink);
            k.Poly(22.5f, 31, 25.5f, 31, 24, 33); k.Dot(C(0xd9707a));
            k.p.BeginPath();
            k.p.MoveTo(k.P(20, 34)); k.p.QuadraticCurveTo(k.P(22, 36.5f), k.P(24, 33.5f)); k.p.QuadraticCurveTo(k.P(26, 36.5f), k.P(28, 34));
            k.Line(Ink, 1.3f);
            k.Ellipse(14, 32, 3, 1.8f); k.Dot(new Color(1f, 0.55f, 0.5f, 0.45f));
            k.Ellipse(34, 32, 3, 1.8f); k.Dot(new Color(1f, 0.55f, 0.5f, 0.45f));
        }

        static void Paw(Pen k)
        {
            var c = C(0x8a5a3c);
            k.Ellipse(24, 32, 10, 8); k.Fill(c);
            k.Ellipse(12.5f, 21, 3.8f, 4.8f); k.Fill(c);
            k.Ellipse(19.5f, 13.5f, 3.8f, 4.8f); k.Fill(c);
            k.Ellipse(28.5f, 13.5f, 3.8f, 4.8f); k.Fill(c);
            k.Ellipse(35.5f, 21, 3.8f, 4.8f); k.Fill(c);
        }

        static void Heart(Pen k)
        {
            k.p.BeginPath();
            k.p.MoveTo(k.P(24, 41));
            k.p.BezierCurveTo(k.P(4, 28), k.P(9, 5), k.P(24, 15));
            k.p.BezierCurveTo(k.P(39, 5), k.P(44, 28), k.P(24, 41));
            k.p.ClosePath();
            k.Fill(C(0xe0675a));
            if (k.Detail) { k.Ellipse(15, 17, 3, 2); k.Dot(new Color(1f, 1f, 1f, 0.7f)); }
        }

        static void Mushroom(Pen k)
        {
            k.p.BeginPath();
            k.p.MoveTo(k.P(19, 24)); k.p.LineTo(k.P(18, 38)); k.p.QuadraticCurveTo(k.P(24, 42), k.P(30, 38)); k.p.LineTo(k.P(29, 24)); k.p.ClosePath();
            k.Fill(C(0xf3e6cc));
            k.p.BeginPath();
            k.p.MoveTo(k.P(6, 26)); k.p.BezierCurveTo(k.P(6, 7), k.P(42, 7), k.P(42, 26)); k.p.QuadraticCurveTo(k.P(24, 30), k.P(6, 26)); k.p.ClosePath();
            k.Fill(C(0xc8553a));
            if (!k.Detail) return;
            foreach (var (x, y, r) in new[] { (15f, 19f, 2.6f), (26f, 14f, 3.2f), (34f, 21f, 2.2f), (22f, 23f, 1.8f) })
            {
                k.Ellipse(x, y, r, r);
                k.Dot(C(0xfbf4ea));
            }
        }

        static void Tea(Pen k)
        {
            k.p.BeginPath();
            k.p.Arc(k.P(36, 26), 5 * k.s, -90, 90);
            k.Line(C(0x5c3a2b), 2.4f);
            k.Ellipse(24, 38, 16, 3.6f); k.Fill(C(0xe6d3bd));
            k.p.BeginPath();
            k.p.MoveTo(k.P(10, 19)); k.p.LineTo(k.P(38, 19));
            k.p.BezierCurveTo(k.P(38, 31), k.P(32, 37), k.P(24, 37)); k.p.BezierCurveTo(k.P(16, 37), k.P(10, 31), k.P(10, 19)); k.p.ClosePath();
            k.Fill(C(0xfbf4ea));
            if (!k.Detail) return;
            k.Poly(11, 23, 37, 23, 36, 27, 12, 27); k.Dot(C(0xe9783a));
            foreach (var x in new[] { 19f, 25f })
            {
                k.p.BeginPath();
                k.p.MoveTo(k.P(x, 15)); k.p.QuadraticCurveTo(k.P(x - 2, 12), k.P(x, 9)); k.p.QuadraticCurveTo(k.P(x + 2, 6), k.P(x, 4));
                k.Line(C(0xb9a28c), 1.4f);
            }
        }

        static void Acorn(Pen k)
        {
            k.Seg(24, 13, 27, 7);
            k.Line(C(0x5c3a2b), 2.4f);
            k.p.BeginPath();
            k.p.MoveTo(k.P(13, 21)); k.p.BezierCurveTo(k.P(13, 34), k.P(20, 41), k.P(24, 43)); k.p.BezierCurveTo(k.P(28, 41), k.P(35, 34), k.P(35, 21)); k.p.ClosePath();
            k.Fill(C(0xd3a148));
            k.p.BeginPath();
            k.p.MoveTo(k.P(9, 23)); k.p.BezierCurveTo(k.P(9, 11), k.P(39, 11), k.P(39, 23)); k.p.ClosePath();
            k.Fill(C(0x6e4630));
            if (k.Detail) { k.Ellipse(19, 30, 1.6f, 4f); k.Dot(new Color(1f, 1f, 1f, 0.45f)); }
        }

        static void Star(Pen k)
        {
            var pts = new float[20];
            for (int i = 0; i < 10; i++)
            {
                float a = (-90f + i * 36f) * Mathf.Deg2Rad, r = i % 2 == 0 ? 19f : 8.5f;
                pts[i * 2] = 24f + Mathf.Cos(a) * r;
                pts[i * 2 + 1] = 25.5f + Mathf.Sin(a) * r;
            }
            k.Poly(pts);
            k.Fill(C(0xf0c02f));
            if (k.Detail) { k.Ellipse(19, 22, 1.5f, 1.8f); k.Dot(Ink); k.Ellipse(29, 22, 1.5f, 1.8f); k.Dot(Ink); }
        }

        static void Flower(Pen k)
        {
            for (int i = 0; i < 5; i++)
            {
                float a = (-90f + i * 72f) * Mathf.Deg2Rad;
                k.Ellipse(24 + Mathf.Cos(a) * 10f, 24 + Mathf.Sin(a) * 10f, 7.5f, 7.5f);
                k.Fill(C(0xe39d95));
            }
            k.Ellipse(24, 24, 6, 6);
            k.Fill(C(0xf0c02f));
        }

        static void Fish(Pen k)
        {
            k.Poly(32, 24, 44, 14, 42, 24, 44, 34);
            k.Fill(C(0x4b6a88));
            k.Ellipse(21, 24, 15, 9.5f);
            k.Fill(C(0x5c7a9a));
            if (!k.Detail) return;
            k.Ellipse(13, 22, 2, 2); k.Dot(Ink);
            k.p.BeginPath();
            k.p.MoveTo(k.P(19, 17)); k.p.QuadraticCurveTo(k.P(22, 24), k.P(19, 31));
            k.Line(C(0x3f5b78), 1.2f);
            k.Ellipse(26, 21, 2.2f, 1.4f); k.Dot(new Color(1f, 1f, 1f, 0.5f));
        }

        static void House(Pen k)
        {
            k.Poly(12, 22, 36, 22, 36, 41, 12, 41);
            k.Fill(C(0xb8572f));
            k.Poly(31, 15, 35, 15, 35, 22, 31, 22);
            k.Fill(C(0x5c3a2b));
            k.Poly(7, 24, 24, 9, 41, 24);
            k.Fill(C(0x5c3a2b));
            if (!k.Detail) return;
            k.Poly(21, 31, 27, 31, 27, 41, 21, 41); k.Dot(C(0x2f2a27));
            k.Poly(14, 27, 19, 27, 19, 32, 14, 32); k.Dot(C(0xf6d58a));
            k.Poly(29, 27, 34, 27, 34, 32, 29, 32); k.Dot(C(0xf6d58a));
        }

        static void Leaf(Pen k)
        {
            k.p.BeginPath();
            k.p.MoveTo(k.P(8, 40)); k.p.BezierCurveTo(k.P(8, 19), k.P(22, 8), k.P(41, 7)); k.p.BezierCurveTo(k.P(41, 27), k.P(29, 40), k.P(8, 40)); k.p.ClosePath();
            k.Fill(C(0x8c8a4b));
            if (!k.Detail) return;
            k.Seg(9, 39, 33, 15);
            k.Line(C(0x5e5c2f), 1.3f);
        }
    }
}
