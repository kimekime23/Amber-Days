using UnityEngine;
using UnityEngine.UIElements;

namespace AmberDays.UI
{
    /// <summary>물고기 그림(왼쪽을 봄). 도감 카드와 다이어리 도감 탭에서 씀. silhouette면 못 잡은 물고기(흐린 그림자).</summary>
    public static class FishArt
    {
        static readonly System.Collections.Generic.Dictionary<string, Texture2D> pngs = new System.Collections.Generic.Dictionary<string, Texture2D>();

        /// <summary>Resources/UI/Fish/{file}.png(도감용 수채화 그림). 없으면 null(경고 없음).</summary>
        public static Texture2D Png(string file)
        {
            if (!pngs.TryGetValue(file, out var t)) pngs[file] = t = Resources.Load<Texture2D>("UI/Fish/" + file);
            return t;
        }

        /// <summary>도감 순서 index의 물고기. 수채화 PNG(fish_{index})가 있으면 그 그림, 없으면 painter2D 그림.</summary>
        public static VisualElement Make(int index, Color color, bool striped, float w, float h)
        {
            var t = Png("fish_" + index);
            if (t == null) return Make(color, striped, false, w, h);
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            e.style.width = w;
            e.style.height = h;
            e.style.backgroundImage = Background.FromTexture2D(t);
            e.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            return e;
        }

        public static VisualElement Make(Color color, bool striped, bool silhouette, float w, float h)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            e.style.width = w;
            e.style.height = h;
            e.generateVisualContent += ctx => Draw(ctx, color, striped, silhouette);
            return e;
        }

        public static void Draw(MeshGenerationContext ctx, Color color, bool striped, bool silhouette)
        {
            var p = ctx.painter2D;
            var r = ctx.visualElement.layout;
            float w = r.width, h = r.height;
            Vector2 V(float x, float y) => new Vector2(x * w, y * h);
            var ink = silhouette ? new Color(0.36f, 0.24f, 0.16f, 0.35f) : (Color)UiKit.WoodD;
            var fill = silhouette ? new Color(0.36f, 0.24f, 0.16f, 0.18f) : color;
            p.lineJoin = LineJoin.Round;
            p.lineCap = LineCap.Round;

            // 꼬리
            p.BeginPath();
            p.MoveTo(V(0.74f, 0.5f));
            p.LineTo(V(0.97f, 0.2f));
            p.QuadraticCurveTo(V(0.9f, 0.5f), V(0.97f, 0.8f));
            p.LineTo(V(0.74f, 0.5f));
            p.fillColor = silhouette ? fill : Color.Lerp(color, Color.black, 0.15f);
            p.Fill();
            p.strokeColor = ink; p.lineWidth = 2.5f; p.Stroke();

            // 등지느러미
            p.BeginPath();
            p.MoveTo(V(0.36f, 0.24f));
            p.QuadraticCurveTo(V(0.48f, 0.04f), V(0.62f, 0.26f));
            p.LineTo(V(0.36f, 0.24f));
            p.fillColor = silhouette ? fill : Color.Lerp(color, Color.black, 0.2f);
            p.Fill();
            p.strokeColor = ink; p.Stroke();

            // 몸통(타원)
            float cx = 0.44f, cy = 0.5f, rx = 0.36f, ry = 0.28f;
            const float k = 0.5523f;
            p.BeginPath();
            p.MoveTo(V(cx + rx, cy));
            p.BezierCurveTo(V(cx + rx, cy + k * ry), V(cx + k * rx, cy + ry), V(cx, cy + ry));
            p.BezierCurveTo(V(cx - k * rx, cy + ry), V(cx - rx, cy + k * ry), V(cx - rx, cy));
            p.BezierCurveTo(V(cx - rx, cy - k * ry), V(cx - k * rx, cy - ry), V(cx, cy - ry));
            p.BezierCurveTo(V(cx + k * rx, cy - ry), V(cx + rx, cy - k * ry), V(cx + rx, cy));
            p.fillColor = fill;
            p.Fill();
            p.strokeColor = ink; p.lineWidth = 2.5f; p.Stroke();
            if (silhouette) return;

            // 배(밝게)
            p.BeginPath();
            p.MoveTo(V(0.16f, 0.58f));
            p.QuadraticCurveTo(V(0.44f, 0.86f), V(0.72f, 0.58f));
            p.QuadraticCurveTo(V(0.44f, 0.7f), V(0.16f, 0.58f));
            p.fillColor = new Color(1f, 0.97f, 0.9f, 0.45f);
            p.Fill();
            if (striped)
            {
                p.BeginPath();
                p.MoveTo(V(0.16f, 0.5f));
                p.QuadraticCurveTo(V(0.44f, 0.42f), V(0.74f, 0.5f));
                p.strokeColor = new Color(0.9f, 0.5f, 0.55f, 0.9f);
                p.lineWidth = Mathf.Max(3f, h * 0.07f);
                p.Stroke();
            }
            // 아가미
            p.BeginPath();
            p.MoveTo(V(0.26f, 0.32f));
            p.QuadraticCurveTo(V(0.32f, 0.5f), V(0.26f, 0.68f));
            p.strokeColor = ink; p.lineWidth = 1.8f; p.Stroke();
            // 눈
            var eye = V(0.17f, 0.44f);
            float er = Mathf.Max(2.5f, h * 0.06f);
            p.BeginPath(); p.MoveTo(eye + new Vector2(er, 0)); p.Arc(eye, er, 0, 360);
            p.fillColor = UiKit.WoodD; p.Fill();
            p.BeginPath(); p.MoveTo(eye + new Vector2(-er * 0.3f + er * 0.35f, -er * 0.3f)); p.Arc(eye + new Vector2(-er * 0.3f, -er * 0.3f), er * 0.35f, 0, 360);
            p.fillColor = Color.white; p.Fill();
        }
    }
}
