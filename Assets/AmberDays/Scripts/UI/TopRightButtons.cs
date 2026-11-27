using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace AmberDays.UI
{
    /// <summary>
    /// 우측 상단 버튼. 지금은 시간 버튼(누르면 다음 시간대로)만 있고, 가구 배치 버튼은 6단계에서 추가.
    /// 원목 테두리 + 크림색 바탕(프로토타입 .tbtn 스킨). 아이콘(해/달)은 벡터로 그림.
    /// 글꼴: 아직 Jua/Gaegu 파일이 없어 OS 글꼴(맑은 고딕)을 동적으로 씀 → 8단계에서 교체.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class TopRightButtons : MonoBehaviour
    {
        static readonly Color WoodD = new Color32(0x3e, 0x26, 0x1d, 0xff);
        static readonly Color Cocoa = new Color32(0x5c, 0x3a, 0x2b, 0xff);
        static readonly Color CreamP = new Color32(0xfb, 0xf4, 0xea, 0xff);
        static readonly Color CreamI = new Color32(0xe6, 0xd3, 0xbd, 0xff);

        public TimeOfDay time;
        [Tooltip("비워 두면 OS 글꼴(Malgun Gothic)을 씀")]
        public FontAsset font;

        Label timeLabel;
        VisualElement sunIcon, moonIcon;
        string lastText;

        public static FontAsset ResolveFont(FontAsset preferred)
        {
            if (preferred != null) return preferred;
            foreach (var family in new[] { "Malgun Gothic", "맑은 고딕", "Apple SD Gothic Neo", "Noto Sans CJK KR" })
            {
                var f = FontAsset.CreateFontAsset(family, "Regular");
                if (f != null) return f;
            }
            return null;
        }

        void OnEnable()
        {
            if (time == null) time = TimeOfDay.Instance != null ? TimeOfDay.Instance : FindFirstObjectByType<TimeOfDay>();
            var root = GetComponent<UIDocument>().rootVisualElement;
            root.pickingMode = PickingMode.Ignore;
            var f = ResolveFont(font);
            if (f != null) root.style.unityFontDefinition = FontDefinition.FromSDFFont(f);

            var bar = new VisualElement { name = "tools", pickingMode = PickingMode.Ignore };
            bar.style.position = Position.Absolute;
            bar.style.right = 12;
            bar.style.top = 10;
            bar.style.flexDirection = FlexDirection.Row;
            root.Add(bar);

            var timeButton = MakeButton("bTime", out var icons);
            sunIcon = new VisualElement { name = "icoSun" };
            moonIcon = new VisualElement { name = "icoMoon" };
            foreach (var ico in new[] { sunIcon, moonIcon })
            {
                ico.style.width = 30;
                ico.style.height = 30;
                ico.pickingMode = PickingMode.Ignore;
                icons.Add(ico);
            }
            sunIcon.generateVisualContent += DrawSun;
            moonIcon.generateVisualContent += DrawMoon;
            timeLabel = new Label("낮 3:00") { name = "tTime", pickingMode = PickingMode.Ignore };
            StyleLabel(timeLabel);
            timeButton.Add(timeLabel);
            timeButton.AddManipulator(new Clickable(() => time?.NextPhase()));
            timeButton.tooltip = "다음 시간대로 넘기기";
            bar.Add(timeButton);
        }

        VisualElement MakeButton(string name, out VisualElement iconSlot)
        {
            var b = new VisualElement { name = name };
            b.style.flexDirection = FlexDirection.Column;
            b.style.alignItems = Align.Center;
            b.style.justifyContent = Justify.Center;
            b.style.minWidth = 68;
            b.style.minHeight = 58;
            b.style.paddingLeft = b.style.paddingRight = 8;
            b.style.paddingTop = b.style.paddingBottom = 5;
            b.style.marginLeft = 8;
            b.style.backgroundColor = CreamP;
            b.style.borderTopWidth = b.style.borderLeftWidth = b.style.borderRightWidth = 3;
            b.style.borderBottomWidth = 6; // 프로토타입의 아래쪽 원목 그림자(0 4px 0)를 두꺼운 아래 테두리로
            b.style.borderTopColor = b.style.borderLeftColor = b.style.borderRightColor = b.style.borderBottomColor = WoodD;
            b.style.borderTopLeftRadius = b.style.borderTopRightRadius = b.style.borderBottomLeftRadius = b.style.borderBottomRightRadius = 18;
            iconSlot = new VisualElement { pickingMode = PickingMode.Ignore };
            b.Add(iconSlot);
            b.RegisterCallback<PointerEnterEvent>(_ => b.style.backgroundColor = Color.Lerp(CreamP, CreamI, 0.5f));
            b.RegisterCallback<PointerLeaveEvent>(_ => b.style.backgroundColor = CreamP);
            return b;
        }

        static void StyleLabel(Label l)
        {
            l.style.color = Cocoa;
            l.style.fontSize = 16;
            l.style.unityTextAlign = TextAnchor.MiddleCenter;
            l.style.marginTop = 1;
            l.style.whiteSpace = WhiteSpace.NoWrap;
        }

        void Update()
        {
            if (time == null || timeLabel == null) return;
            var text = time.ClockLabel;
            if (text != lastText)
            {
                lastText = text;
                timeLabel.text = text;
            }
            bool day = time.Up > 0.5f;
            sunIcon.style.display = day ? DisplayStyle.Flex : DisplayStyle.None;
            moonIcon.style.display = day ? DisplayStyle.None : DisplayStyle.Flex;
        }

        // 프로토타입 SVG(viewBox 32)를 그대로 옮김
        static void DrawSun(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D;
            float s = ctx.visualElement.contentRect.width / 32f;
            p.lineWidth = 2f * s;
            p.strokeColor = Cocoa;
            p.lineCap = LineCap.Round;
            var c = new Vector2(16, 16) * s;
            p.BeginPath();
            p.Arc(c, 7 * s, 0, 360);
            p.fillColor = new Color32(0xff, 0xd2, 0x5a, 0xff);
            p.Fill();
            p.Stroke();
            var rays = new[] { (16, 2, 16, 6), (16, 26, 16, 30), (2, 16, 6, 16), (26, 16, 30, 16), (6, 6, 9, 9), (23, 23, 26, 26), (26, 6, 23, 9), (9, 23, 6, 26) };
            foreach (var (x0, y0, x1, y1) in rays)
            {
                p.BeginPath();
                p.MoveTo(new Vector2(x0, y0) * s);
                p.LineTo(new Vector2(x1, y1) * s);
                p.Stroke();
            }
        }

        static void DrawMoon(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D;
            float s = ctx.visualElement.contentRect.width / 32f;
            // 초승달: 큰 원호(반지름 12)와 안쪽 원호(반지름 10)로 이은 모양
            p.BeginPath();
            p.MoveTo(new Vector2(21, 4) * s);
            p.ArcTo(new Vector2(-2, 14) * s, new Vector2(10, 28) * s, 12 * s);
            p.ArcTo(new Vector2(24, 30) * s, new Vector2(28, 23) * s, 12 * s);
            p.ArcTo(new Vector2(14, 20) * s, new Vector2(21, 4) * s, 10 * s);
            p.ClosePath();
            p.fillColor = new Color32(0xf3, 0xe3, 0xa8, 0xff);
            p.strokeColor = Cocoa;
            p.lineWidth = 2f * s;
            p.lineJoin = LineJoin.Round;
            p.Fill();
            p.Stroke();
            p.fillColor = Color.white;
            foreach (var (x, y, r) in new[] { (7f, 7f, 1.3f), (27f, 12f, 1f) })
            {
                p.BeginPath();
                p.Arc(new Vector2(x, y) * s, r * s, 0, 360);
                p.Fill();
            }
        }
    }
}
