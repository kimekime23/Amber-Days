using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace AmberDays.UI
{
    /// <summary>
    /// 원목·크림 UI 조각: 화면 덮개, 원목 테 + 크림 종이 창, 리본 제목, 둥근 원목 닫기 버튼,
    /// 종이 태그 버튼(크라프트지 + 마스킹테이프, 주황 태그), 눌림 표시.
    /// </summary>
    public static class UiKit
    {
        public static readonly Color WoodD = new Color32(0x3e, 0x26, 0x1d, 0xff);
        public static readonly Color Wood = new Color32(0x6e, 0x46, 0x30, 0xff);
        public static readonly Color Cocoa = new Color32(0x5c, 0x3a, 0x2b, 0xff);
        public static readonly Color CreamP = new Color32(0xfb, 0xf4, 0xea, 0xff);
        public static readonly Color CreamI = new Color32(0xe6, 0xd3, 0xbd, 0xff);
        public static readonly Color Paper = new Color32(0xfd, 0xf6, 0xea, 0xff);
        public static readonly Color PaperLine = new Color32(0xe9, 0xd9, 0xc2, 0xff);
        public static readonly Color Amber = new Color32(0xf0, 0x80, 0x22, 0xff);
        public static readonly Color AmberL = new Color32(0xff, 0xe2, 0xa8, 0xff);
        public static readonly Color Muted = new Color32(0x8a, 0x6a, 0x58, 0xff);
        public static readonly Color Ribbon = new Color32(0xb8, 0x57, 0x2f, 0xff);
        public static readonly Color Olive = new Color32(0x7d, 0x7b, 0x43, 0xff);

        public static void Border(VisualElement e, float w, Color c, float radius = -1f, float bottom = -1f)
        {
            e.style.borderTopWidth = e.style.borderLeftWidth = e.style.borderRightWidth = w;
            e.style.borderBottomWidth = bottom >= 0f ? bottom : w;
            e.style.borderTopColor = e.style.borderLeftColor = e.style.borderRightColor = e.style.borderBottomColor = c;
            if (radius >= 0f) Radius(e, radius);
        }

        public static void Radius(VisualElement e, float r) =>
            e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = r;

        public static void Pad(VisualElement e, float x, float y)
        {
            e.style.paddingLeft = e.style.paddingRight = x;
            e.style.paddingTop = e.style.paddingBottom = y;
        }

        public static Label Text(string text, float size, Color color, bool bold = false)
        {
            var l = new Label(text);
            l.style.fontSize = size;
            l.style.color = color;
            if (bold) l.style.unityFontStyleAndWeight = FontStyle.Bold;
            l.style.whiteSpace = WhiteSpace.Normal;
            return l;
        }

        /// <summary>화면 전체를 덮는 반투명 덮개(가운데 정렬). 처음엔 숨김.</summary>
        public static VisualElement Overlay(string name)
        {
            var ov = new VisualElement { name = name, pickingMode = PickingMode.Position };
            ov.style.position = Position.Absolute;
            ov.style.left = ov.style.right = ov.style.top = ov.style.bottom = 0;
            ov.style.backgroundColor = new Color(0.12f, 0.07f, 0.04f, 0.45f);
            ov.style.alignItems = Align.Center;
            ov.style.justifyContent = Justify.Center;
            ov.style.display = DisplayStyle.None;
            return ov;
        }

        /// <summary>원목 테두리 창. 반환값은 바깥 원목 틀, body는 크림 종이 안쪽.</summary>
        public static VisualElement WoodWindow(string title, float width, float height, out VisualElement body, Action onClose)
        {
            var frame = new VisualElement { pickingMode = PickingMode.Position };
            frame.style.width = width;
            frame.style.height = height;
            frame.style.backgroundColor = Wood;
            Border(frame, 4f, WoodD, 26f, 8f);
            Pad(frame, 14f, 14f);
            frame.style.paddingTop = 26f;

            body = new VisualElement();
            body.style.flexGrow = 1;
            body.style.backgroundColor = Paper;
            Border(body, 3f, WoodD, 16f);
            body.style.overflow = Overflow.Hidden;
            frame.Add(body);

            // 리본 제목
            var ribbon = new VisualElement { pickingMode = PickingMode.Ignore };
            ribbon.style.position = Position.Absolute;
            ribbon.style.top = -20;
            ribbon.style.left = Length.Percent(50);
            ribbon.style.translate = new Translate(Length.Percent(-50), 0);
            ribbon.style.backgroundColor = Ribbon;
            Border(ribbon, 3f, WoodD, 10f, 5f);
            Pad(ribbon, 30f, 4f);
            var t = Text(title, 24f, Color.white);
            t.style.unityTextAlign = TextAnchor.MiddleCenter;
            t.style.unityTextOutlineColor = WoodD;
            t.style.unityTextOutlineWidth = 0.2f;
            ribbon.Add(t);
            // 리본 꼬리
            foreach (var side in new[] { -1, 1 })
            {
                var tail = new VisualElement { pickingMode = PickingMode.Ignore };
                tail.style.position = Position.Absolute;
                tail.style.width = 18;
                tail.style.height = 26;
                tail.style.top = 10;
                if (side < 0) tail.style.left = -14; else tail.style.right = -14;
                tail.style.backgroundColor = new Color(0.55f, 0.25f, 0.13f);
                Border(tail, 3f, WoodD, 3f);
                tail.style.rotate = new Rotate(side * 10f);
                ribbon.Insert(0, tail);
            }
            frame.Add(ribbon);

            frame.Add(CloseButton(onClose));
            return frame;
        }

        /// <summary>원형 고무도장(두 겹 테두리 + 글자). 붉은 잉크, 살짝 기울임.</summary>
        public static VisualElement InkStamp(string text, float size, float fontSize, float rotate = -12f)
        {
            var s = new VisualElement { pickingMode = PickingMode.Ignore };
            s.style.width = s.style.height = size;
            s.style.alignItems = Align.Center;
            s.style.justifyContent = Justify.Center;
            s.style.rotate = new Rotate(rotate);
            s.style.opacity = 0.85f;
            s.generateVisualContent += ctx =>
            {
                var p = ctx.painter2D;
                var r = ctx.visualElement.layout;
                var c = new Vector2(r.width / 2f, r.height / 2f);
                p.strokeColor = Ribbon;
                foreach (var (inset, w) in new[] { (3f, 3f), (9f, 1.4f) })
                {
                    float rad = r.width / 2f - inset;
                    p.lineWidth = w;
                    p.BeginPath();
                    p.MoveTo(c + new Vector2(rad, 0f));
                    p.Arc(c, rad, 0, 360);
                    p.Stroke();
                }
            };
            var t = Text(text, fontSize, Ribbon, true);
            t.pickingMode = PickingMode.Ignore;
            t.style.unityTextAlign = TextAnchor.MiddleCenter;
            s.Add(t);
            return s;
        }

        /// <summary>창 오른쪽 위 모서리에 걸치는 종이 태그 닫기 버튼(부모 기준 absolute).</summary>
        public static VisualElement CloseButton(Action onClose)
        {
            var x = Button("닫기 ×", onClose, fontSize: 16f);
            x.name = "close";
            x.tooltip = "닫기 (Esc)";
            x.style.position = Position.Absolute;
            x.style.right = -22;
            x.style.top = -22;
            x.style.marginTop = x.style.marginBottom = x.style.marginLeft = x.style.marginRight = 0;
            x.style.rotate = new Rotate(5f);
            return x;
        }

        // 종이 태그 버튼(B안): 크라프트지 + 마스킹테이프 + 살짝 기울임
        public static readonly Color Kraft = new Color32(0xf3, 0xe3, 0xc3, 0xff);
        public static readonly Color KraftEdge = new Color32(0xd6, 0xbd, 0x94, 0xff);
        public static readonly Color KraftOn = new Color32(0xff, 0xf3, 0xd6, 0xff);
        public static readonly Color TagOrange = new Color32(0xe9, 0x78, 0x3a, 0xff);
        public static readonly Color TagOrangeEdge = new Color32(0xb8, 0x57, 0x2f, 0xff);
        public static readonly Color[] TapeColors =
        {
            new Color(0.94f, 0.75f, 0.45f, 0.72f), new Color(0.66f, 0.67f, 0.45f, 0.72f),
            new Color(0.89f, 0.62f, 0.58f, 0.72f), new Color(0.55f, 0.66f, 0.76f, 0.72f),
        };
        static readonly float[] Tilts = { -1.5f, 1f, -0.6f, 1.4f, -1f };

        static int Hash(string s)
        {
            int h = 17;
            foreach (var c in s ?? "") h = h * 31 + c;
            return h & 0x7fffffff;
        }

        /// <summary>종이 태그 바탕(테이프 없이): 칩·굵기 버튼 등 모양이 따로 있는 버튼에.</summary>
        public static void PaperTag(VisualElement b, float radius = 4f)
        {
            b.style.backgroundColor = Kraft;
            Border(b, 1.5f, KraftEdge, radius, 2.5f);
            b.userData = Kraft;
        }

        /// <summary>종이 태그 버튼. primary면 주황 태그. 위에 마스킹테이프 조각, 글자마다 정해진 만큼 기울어짐.</summary>
        public static VisualElement Button(string text, Action onClick, bool primary = false, float fontSize = 17f)
        {
            var b = new VisualElement { pickingMode = PickingMode.Position };
            Color bg = primary ? TagOrange : Kraft;
            b.style.backgroundColor = bg;
            Border(b, 1.5f, primary ? TagOrangeEdge : KraftEdge, 3f, 2.5f);
            Pad(b, primary ? 22f : 14f, 6f);
            b.style.paddingTop = 8;
            b.style.marginTop = 8;
            b.style.marginBottom = 4;
            b.style.marginLeft = b.style.marginRight = 4;
            b.style.alignItems = Align.Center;
            b.style.justifyContent = Justify.Center;
            int h = Hash(text);
            b.style.rotate = new Rotate(Tilts[h % Tilts.Length]);
            var l = Text(text, fontSize, primary ? Color.white : Cocoa);
            l.name = "label";
            l.pickingMode = PickingMode.Ignore;
            l.style.unityTextAlign = TextAnchor.MiddleCenter;
            l.style.whiteSpace = WhiteSpace.NoWrap;
            if (primary)
            {
                l.style.unityTextOutlineColor = TagOrangeEdge;
                l.style.unityTextOutlineWidth = 0.12f;
            }
            b.Add(l);
            var tape = new VisualElement { name = "tape", pickingMode = PickingMode.Ignore };
            tape.style.position = Position.Absolute;
            tape.style.top = -8;
            tape.style.left = Length.Percent(50);
            tape.style.width = 32;
            tape.style.height = 13;
            tape.style.translate = new Translate(Length.Percent(-50), 0);
            tape.style.rotate = new Rotate((h / 7 % 2 == 0) ? -5f : 4f);
            tape.style.backgroundColor = TapeColors[h / 3 % TapeColors.Length];
            b.Add(tape);
            b.userData = bg;
            b.RegisterCallback<PointerEnterEvent>(_ => { if (b.enabledSelf) b.style.backgroundColor = Color.Lerp((Color)b.userData, primary ? TagOrangeEdge : KraftEdge, 0.35f); });
            b.RegisterCallback<PointerLeaveEvent>(_ => b.style.backgroundColor = (Color)b.userData);
            b.AddManipulator(new Clickable(() => { if (b.enabledSelf) onClick?.Invoke(); }));
            return b;
        }

        /// <summary>눌림(선택) 표시: 밝은 종이 + 주황 테.</summary>
        public static void SetPressed(VisualElement b, bool on)
        {
            var bg = on ? KraftOn : Kraft;
            b.userData = bg;
            b.style.backgroundColor = bg;
            var c = on ? TagOrange : KraftEdge;
            b.style.borderTopColor = b.style.borderLeftColor = b.style.borderRightColor = b.style.borderBottomColor = c;
            float w = on ? 2.5f : 1.5f;
            b.style.borderTopWidth = b.style.borderLeftWidth = b.style.borderRightWidth = w;
            b.style.borderBottomWidth = w + 1f;
        }

        public static void SetEnabled(VisualElement b, bool on)
        {
            b.SetEnabled(on);
            b.style.opacity = on ? 1f : 0.45f;
        }

        /// <summary>작은 제목(.lab).</summary>
        public static Label Caption(string text)
        {
            var l = Text(text, 15f, Muted);
            l.style.marginTop = 10;
            l.style.marginBottom = 4;
            return l;
        }
    }
}
