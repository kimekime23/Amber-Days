using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace AmberDays.UI
{
    /// <summary>
    /// 원목·크림 UI 조각(프로토타입 .ov/.wood/.ph/.xbtn/.tb/.btn 스킨): 화면 덮개, 원목 테 + 크림 종이 창,
    /// 리본 제목, 둥근 원목 닫기 버튼, 작은 버튼, 주황 버튼, 눌림 표시.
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

            // 둥근 원목 닫기 버튼
            var x = new VisualElement { name = "close", pickingMode = PickingMode.Position, tooltip = "닫기" };
            x.style.position = Position.Absolute;
            x.style.right = -16;
            x.style.top = -16;
            x.style.width = x.style.height = 46;
            x.style.backgroundColor = Wood;
            Border(x, 3f, WoodD, 23f, 5f);
            x.style.alignItems = Align.Center;
            x.style.justifyContent = Justify.Center;
            var xl = Text("×", 30f, CreamP);
            xl.pickingMode = PickingMode.Ignore;
            xl.style.unityTextAlign = TextAnchor.MiddleCenter;
            xl.style.marginTop = -4;
            x.Add(xl);
            x.RegisterCallback<PointerEnterEvent>(_ => x.style.backgroundColor = Color.Lerp(Wood, Ribbon, 0.5f));
            x.RegisterCallback<PointerLeaveEvent>(_ => x.style.backgroundColor = Wood);
            x.AddManipulator(new Clickable(() => onClose?.Invoke()));
            frame.Add(x);
            return frame;
        }

        /// <summary>작은 크림 버튼(.tb). primary면 주황 버튼(.btn.pri).</summary>
        public static VisualElement Button(string text, Action onClick, bool primary = false, float fontSize = 17f)
        {
            var b = new VisualElement { pickingMode = PickingMode.Position };
            Color bg = primary ? Amber : CreamP;
            b.style.backgroundColor = bg;
            Border(b, 2.5f, WoodD, 14f, 5f);
            Pad(b, primary ? 22f : 14f, 6f);
            b.style.marginTop = b.style.marginBottom = 3;
            b.style.marginLeft = b.style.marginRight = 3;
            b.style.alignItems = Align.Center;
            b.style.justifyContent = Justify.Center;
            var l = Text(text, fontSize, primary ? Color.white : Cocoa);
            l.name = "label";
            l.pickingMode = PickingMode.Ignore;
            l.style.unityTextAlign = TextAnchor.MiddleCenter;
            l.style.whiteSpace = WhiteSpace.NoWrap;
            if (primary)
            {
                l.style.unityTextOutlineColor = WoodD;
                l.style.unityTextOutlineWidth = 0.15f;
            }
            b.Add(l);
            b.userData = bg;
            b.RegisterCallback<PointerEnterEvent>(_ => { if (b.enabledSelf) b.style.backgroundColor = Color.Lerp((Color)b.userData, primary ? Ribbon : CreamI, 0.45f); });
            b.RegisterCallback<PointerLeaveEvent>(_ => b.style.backgroundColor = (Color)b.userData);
            b.AddManipulator(new Clickable(() => { if (b.enabledSelf) onClick?.Invoke(); }));
            return b;
        }

        /// <summary>눌림(선택) 표시: 밝은 주황 바탕 + 주황 테.</summary>
        public static void SetPressed(VisualElement b, bool on)
        {
            var bg = on ? AmberL : CreamP;
            b.userData = bg;
            b.style.backgroundColor = bg;
            var c = on ? Amber : WoodD;
            b.style.borderTopColor = b.style.borderLeftColor = b.style.borderRightColor = b.style.borderBottomColor = c;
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
