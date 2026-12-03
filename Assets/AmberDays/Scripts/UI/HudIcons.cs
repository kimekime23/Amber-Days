using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace AmberDays.UI
{
    /// <summary>
    /// 화면 위 HUD 아이콘: 배경 없이 하얀 선 아이콘 + 하얀 글자(밝은 배경에서도 보이게 옅은 갈색 그림자).
    /// 마우스를 올리거나 켜진 상태면 반투명한 어두운 동그라미가 뒤에 깔림.
    /// 아이콘 모양은 viewBox 32 기준 경로(Shape)로 그리고, 그림자 → 하양 순으로 두 번 칠함.
    /// </summary>
    public static class HudIcons
    {
        public delegate void Shape(Painter2D p, Func<float, float, Vector2> P, float s);

        static readonly Color Shadow = new Color(0.17f, 0.09f, 0.05f, 0.45f);
        static readonly Color HoverBg = new Color(0.17f, 0.09f, 0.05f, 0.22f);
        static readonly Color OnBg = new Color(0.17f, 0.09f, 0.05f, 0.4f);

        /// <summary>하얀 아이콘 버튼. 아이콘 칸(icon)에 Shape를 여러 개 넣고 켜고 끌 수 있음.</summary>
        public static VisualElement Button(string name, string label, string tooltip, Action onClick, out Label text, params (string name, Shape shape)[] icons)
        {
            if (onClick != null)
            {
                var act = onClick;
                onClick = () => { GameAudio.Play("sfx_ui_click", 0.7f); act(); };
            }
            // 신규 스타일(시험 적용): 원형 아이콘 버튼. 끄면 아래 예전 하얀 선 아이콘
            if (NewUi.On) return NewUi.RoundButton(name, label, tooltip, onClick, out text, icons);
            var b = new VisualElement { name = name, tooltip = tooltip, pickingMode = PickingMode.Position };
            b.style.flexDirection = FlexDirection.Column;
            b.style.alignItems = Align.Center;
            b.style.justifyContent = Justify.Center;
            b.style.minWidth = 64;
            b.style.paddingLeft = b.style.paddingRight = 6;
            b.style.paddingTop = 6;
            b.style.paddingBottom = 4;
            b.style.marginLeft = 4;
            UiKit.Radius(b, 16);
            foreach (var (n, shape) in icons)
            {
                var ico = new VisualElement { name = n, pickingMode = PickingMode.Ignore };
                ico.style.width = ico.style.height = 34;
                ico.generateVisualContent += ctx => Draw(ctx, shape);
                b.Add(ico);
            }
            text = new Label(label) { pickingMode = PickingMode.Ignore };
            text.style.color = Color.white;
            text.style.fontSize = 15;
            text.style.unityTextAlign = TextAnchor.MiddleCenter;
            text.style.whiteSpace = WhiteSpace.NoWrap;
            text.style.marginTop = 1;
            text.style.unityTextOutlineColor = Shadow;
            text.style.unityTextOutlineWidth = 0.18f;
            text.style.textShadow = new TextShadow { offset = new Vector2(0, 1.5f), blurRadius = 3f, color = Shadow };
            b.Add(text);
            b.userData = false;
            b.RegisterCallback<PointerEnterEvent>(_ => b.style.backgroundColor = (bool)b.userData ? OnBg : HoverBg);
            b.RegisterCallback<PointerLeaveEvent>(_ => b.style.backgroundColor = (bool)b.userData ? OnBg : Color.clear);
            if (onClick != null) b.AddManipulator(new Clickable(onClick));
            return b;
        }

        /// <summary>켜짐 표시(가구 배치 중 등): 어두운 반투명 동그라미가 계속 깔림.</summary>
        public static void SetOn(VisualElement b, bool on)
        {
            if (NewUi.On) { NewUi.SetRoundOn(b, on); return; }
            b.userData = on;
            b.style.backgroundColor = on ? OnBg : Color.clear;
        }

        static void Draw(MeshGenerationContext ctx, Shape shape)
        {
            var p = ctx.painter2D;
            float s = ctx.visualElement.contentRect.width / 32f;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            // 그림자(아래로 1.5px, 조금 두껍게)
            p.strokeColor = Shadow;
            p.fillColor = Shadow;
            p.lineWidth = 3.4f * s;
            shape(p, (x, y) => new Vector2(x, y + 1.4f) * s, s);
            // 하얀 선
            p.strokeColor = Color.white;
            p.fillColor = Color.white;
            p.lineWidth = 2.4f * s;
            shape(p, (x, y) => new Vector2(x, y) * s, s);
        }

        // ------------------------------------------------------------ 모양(선 위주, 작은 점만 채움)

        public static void Chair(Painter2D p, Func<float, float, Vector2> P, float s)
        {
            p.BeginPath();
            p.MoveTo(P(9, 15)); p.LineTo(P(9, 9)); p.ArcTo(P(9, 6), P(12, 6), 3 * s); p.LineTo(P(20, 6));
            p.ArcTo(P(23, 6), P(23, 9), 3 * s); p.LineTo(P(23, 15));
            p.Stroke();
            p.BeginPath();
            p.MoveTo(P(6, 14)); p.LineTo(P(6, 22)); p.LineTo(P(26, 22)); p.LineTo(P(26, 14));
            p.Stroke();
            p.BeginPath();
            p.MoveTo(P(9, 18)); p.LineTo(P(23, 18));
            p.Stroke();
            foreach (var x in new[] { 9f, 23f })
            {
                p.BeginPath();
                p.MoveTo(P(x, 22)); p.LineTo(P(x, 27));
                p.Stroke();
            }
        }

        public static void Sun(Painter2D p, Func<float, float, Vector2> P, float s)
        {
            p.BeginPath();
            p.Arc(P(16, 16), 6 * s, 0, 360);
            p.Stroke();
            foreach (var (x0, y0, x1, y1) in new[] { (16, 3, 16, 6), (16, 26, 16, 29), (3, 16, 6, 16), (26, 16, 29, 16), (7, 7, 9, 9), (23, 23, 25, 25), (25, 7, 23, 9), (9, 23, 7, 25) })
            {
                p.BeginPath();
                p.MoveTo(P(x0, y0)); p.LineTo(P(x1, y1));
                p.Stroke();
            }
        }

        public static void Moon(Painter2D p, Func<float, float, Vector2> P, float s)
        {
            p.BeginPath();
            p.MoveTo(P(20, 5));
            p.ArcTo(P(-1, 15), P(11, 27), 11 * s);
            p.ArcTo(P(23, 29), P(27, 22), 11 * s);
            p.ArcTo(P(14, 19), P(20, 5), 9 * s);
            p.ClosePath();
            p.Stroke();
            p.BeginPath();
            p.Arc(P(26, 9), 1.2f * s, 0, 360);
            p.Fill();
        }

        /// <summary>아이콘만 있는 요소(다이어리 탭 등).</summary>
        public static VisualElement Icon(Shape shape, float size)
        {
            var ico = new VisualElement { pickingMode = PickingMode.Ignore };
            ico.style.width = ico.style.height = size;
            ico.generateVisualContent += ctx => Draw(ctx, shape);
            return ico;
        }

        public static void Star(Painter2D p, Func<float, float, Vector2> P, float s)
        {
            p.BeginPath();
            for (int i = 0; i < 10; i++)
            {
                float a = (-90f + i * 36f) * Mathf.Deg2Rad, r = i % 2 == 0 ? 12.5f : 5.5f;
                var v = P(16f + Mathf.Cos(a) * r, 17f + Mathf.Sin(a) * r);
                if (i == 0) p.MoveTo(v); else p.LineTo(v);
            }
            p.ClosePath();
            p.Stroke();
        }

        public static void Brush(Painter2D p, Func<float, float, Vector2> P, float s)
        {
            // 붓대
            p.BeginPath();
            p.MoveTo(P(26, 5)); p.LineTo(P(15, 17));
            p.Stroke();
            // 붓털
            p.BeginPath();
            p.MoveTo(P(15, 15)); p.LineTo(P(18, 18)); p.QuadraticCurveTo(P(14, 27), P(5, 27)); p.QuadraticCurveTo(P(6, 19), P(15, 15));
            p.ClosePath();
            p.Stroke();
        }

        public static void Fish(Painter2D p, Func<float, float, Vector2> P, float s)
        {
            p.BeginPath();
            p.MoveTo(P(22, 16));
            p.QuadraticCurveTo(P(14, 6), P(5, 16));
            p.QuadraticCurveTo(P(14, 26), P(22, 16));
            p.LineTo(P(28, 10));
            p.LineTo(P(28, 22));
            p.LineTo(P(22, 16));
            p.Stroke();
            p.BeginPath();
            p.MoveTo(P(10.4f, 14.5f)); p.Arc(P(9.5f, 14.5f), 0.9f * s, 0, 360);
            p.Fill();
        }

        public static void Pages(Painter2D p, Func<float, float, Vector2> P, float s)
        {
            p.BeginPath();
            p.MoveTo(P(16, 9)); p.QuadraticCurveTo(P(10, 6), P(4, 7)); p.LineTo(P(4, 25)); p.QuadraticCurveTo(P(10, 24), P(16, 27));
            p.QuadraticCurveTo(P(22, 24), P(28, 25)); p.LineTo(P(28, 7)); p.QuadraticCurveTo(P(22, 6), P(16, 9)); p.LineTo(P(16, 27));
            p.Stroke();
        }

        public static void Camera(Painter2D p, Func<float, float, Vector2> P, float s)
        {
            p.BeginPath();
            p.MoveTo(P(7, 10)); p.LineTo(P(11, 10)); p.LineTo(P(13, 7)); p.LineTo(P(19, 7)); p.LineTo(P(21, 10)); p.LineTo(P(25, 10));
            p.ArcTo(P(28, 10), P(28, 13), 3 * s); p.LineTo(P(28, 22)); p.ArcTo(P(28, 25), P(25, 25), 3 * s);
            p.LineTo(P(7, 25)); p.ArcTo(P(4, 25), P(4, 22), 3 * s); p.LineTo(P(4, 13)); p.ArcTo(P(4, 10), P(7, 10), 3 * s);
            p.ClosePath();
            p.Stroke();
            p.BeginPath();
            p.Arc(P(16, 17), 4.5f * s, 0, 360);
            p.Stroke();
            p.BeginPath();
            p.Arc(P(24, 14), 1f * s, 0, 360);
            p.Fill();
        }
    }
}
