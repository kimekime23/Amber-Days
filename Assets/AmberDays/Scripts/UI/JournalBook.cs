using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace AmberDays.UI
{
    /// <summary>
    /// 다이어리·물고기 도감이 함께 쓰는 수채화 책 틀(Resources/UI/Journal, Tools/DiarySheet에서 시트를 잘라 만든 PNG).
    /// 레이어(아래→위): 탭(책 오른쪽 밑에 깔림) → 펼친 책 그림 → 왼쪽·오른쪽 쪽(내용) → 장식 → 닫기.
    /// 탭·장식은 각각 따로 된 요소라 위치·크기·회전을 하나씩 바꿀 수 있음(AddTab·Decor의 인자, 또는 UI Builder/디버거에서 이름으로 찾아 조정).
    /// 좌표는 모두 책 왼쪽 위 기준 화면 px(디자인 크기). 종이 위치는 책 그림 px(887×537)에서 잰 값 × Scale.
    /// </summary>
    public sealed class JournalBook
    {
        public const string Dir = "Journal/";

        // 책 그림(diary_open.png, 887×537)에서 잰 종이 영역(px). 안쪽 점선은 종이 가장자리에서 약 16px
        static readonly Rect PaperLpx = new Rect(36f, 78f, 409f, 410f);
        static readonly Rect PaperRpx = new Rect(447f, 84f, 404f, 404f);
        const float BookTexW = 887f;

        public static readonly Color Ink = new Color32(0x6b, 0x45, 0x2c, 0xff);
        public static readonly Color InkMuted = new Color32(0x9a, 0x7a, 0x62, 0xff);

        /// <summary>책 틀 전체(탭 포함). 부모 무대에 절대 위치로 붙음.</summary>
        public readonly VisualElement root;
        /// <summary>펼친 책 그림(이름은 만든 쪽에서 지정, 다이어리는 "binder").</summary>
        public readonly VisualElement book;
        public readonly VisualElement pageL, pageR, tabs, decor, close;
        /// <summary>책 그림 1px → 화면 px.</summary>
        public readonly float Scale;
        public float Width => BookTexW * Scale;

        public static string F(string file) => Dir + file;

        /// <summary>x·y = 부모 기준 책 왼쪽 위, width = 책 그림 가로(화면 px).</summary>
        public JournalBook(VisualElement parent, float x, float y, float width, string bookName, Action onClose)
        {
            Scale = width / BookTexW;
            root = new VisualElement { name = "journal", pickingMode = PickingMode.Ignore };
            root.style.position = Position.Absolute;
            root.style.left = x;
            root.style.top = y;
            root.style.width = width;
            root.style.height = width / DiaryArt.Aspect(F("diary_open"));
            parent.Add(root);

            tabs = Layer("journalTabs");
            book = DiaryArt.Image(F("diary_open"), 0f, 0f, width, name: bookName);
            book.pickingMode = PickingMode.Position;
            root.Add(book);
            pageL = Page("pageL", PaperLpx);
            pageR = Page("pageR", PaperRpx);
            decor = Layer("journalDecor");

            close = new VisualElement { name = "close", tooltip = "닫기", pickingMode = PickingMode.Position };
            close.style.position = Position.Absolute;
            close.style.width = close.style.height = 58f;
            close.style.left = width - 52f;
            close.style.top = 8f * Scale - 18f;
            var t = NewUi.Tex("icon_close");
            if (t != null)
            {
                close.style.backgroundImage = Background.FromTexture2D(t);
                close.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            }
            close.AddManipulator(new Clickable(() => { GameAudio.Play("sfx_ui_click", 0.7f); onClose?.Invoke(); }));
            close.RegisterCallback<PointerEnterEvent>(_ => close.style.scale = new Scale(new Vector2(1.08f, 1.08f)));
            close.RegisterCallback<PointerLeaveEvent>(_ => close.style.scale = new Scale(Vector2.one));
            root.Add(close);
        }

        VisualElement Layer(string name)
        {
            var e = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            e.style.position = Position.Absolute;
            e.style.left = e.style.top = e.style.right = e.style.bottom = 0;
            e.style.overflow = Overflow.Visible;
            root.Add(e);
            return e;
        }

        VisualElement Page(string name, Rect px)
        {
            var p = new VisualElement { name = name, pickingMode = PickingMode.Position };
            p.style.position = Position.Absolute;
            p.style.left = px.x * Scale;
            p.style.top = px.y * Scale;
            p.style.width = px.width * Scale;
            p.style.height = px.height * Scale;
            root.Add(p);
            return p;
        }

        /// <summary>
        /// 인덱스 탭 하나(책 오른쪽 가장자리 밑에서 삐져나옴). file = 탭 그림(아이콘 있는 tab_* 또는 빈 tab_*_blank),
        /// icon이 있으면 빈 탭 위에 흰 선 아이콘(기존 HUD 아이콘 모양)을 얹음. 반환한 요소의 style로 하나씩 옮기거나 키울 수 있음.
        /// </summary>
        public VisualElement AddTab(string name, string file, float y, string tooltip, Action onClick, HudIcons.Shape icon = null, float width = 92f)
        {
            var tab = DiaryArt.Image(F(file), TabX, y, width, name: name);
            tab.tooltip = tooltip;
            if (icon != null)
            {
                // 깃발 몸통(오른쪽 갈라진 홈 앞까지) 가운데
                var v = new VisualElement { pickingMode = PickingMode.Ignore };
                v.style.position = Position.Absolute;
                float s = width * 0.36f;
                v.style.width = v.style.height = s;
                v.style.left = width * 0.40f - s * 0.5f + 4f;
                v.style.top = (width / DiaryArt.Aspect(F(file))) * 0.46f - s * 0.5f;
                v.generateVisualContent += ctx => DrawIcon(ctx, icon);
                tab.Add(v);
            }
            if (onClick != null)
            {
                tab.pickingMode = PickingMode.Position;
                tab.AddManipulator(new Clickable(() => { GameAudio.Play("sfx_page", 0.6f); onClick(); }));
            }
            tabs.Add(tab);
            return tab;
        }

        /// <summary>책 오른쪽 가장자리(그림 877px)에서 10px 안쪽: 탭 왼쪽 끝만 책 밑에 깔리고 아이콘은 보임.</summary>
        public float TabX => 867f * Scale;

        /// <summary>고른 탭은 바깥으로 조금 빠져나옴.</summary>
        public void SetTabOpen(VisualElement tab, bool on) => tab.style.left = TabX + (on ? 14f : 0f);

        /// <summary>장식 그림 하나(책 위 레이어). 좌표는 책 왼쪽 위 기준.</summary>
        public VisualElement Decor(string file, float x, float y, float w, float rot = 0f, string name = null)
        {
            var e = DiaryArt.Image(F(file), x, y, w, rot, name);
            decor.Add(e);
            return e;
        }

        /// <summary>쪽 안의 장식(쪽 좌표 기준, 쪽 레이어 맨 아래에 깔려 내용이 위로 옴).</summary>
        public static VisualElement PageDecor(VisualElement page, string file, float x, float y, float w, float rot = 0f, string name = null)
        {
            var e = DiaryArt.Image(F(file), x, y, w, rot, name);
            page.Insert(0, e);
            return e;
        }

        static void DrawIcon(MeshGenerationContext ctx, HudIcons.Shape shape)
        {
            var p = ctx.painter2D;
            float s = ctx.visualElement.contentRect.width / 32f;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            var c = new Color32(0xff, 0xf8, 0xec, 0xff);
            p.strokeColor = c;
            p.fillColor = c;
            p.lineWidth = 3.2f * s;
            shape(p, (x, y) => new Vector2(x, y) * s, s);
        }

        // ------------------------------------------------------------ 공용 조각

        /// <summary>
        /// 사진 틀(창이 뚫린 photo_frame_open, 테이프 포함): 반환한 요소 = 틀 크기, photo = 창 자리(틀 뒤에 깔림)에 내용(사진·물고기)을 넣음.
        /// 창은 그림에서 살짝 기울어 있어 사진을 틀 뒤에 깔고 틀이 덮게 함. 창 상자 = 그림 px (33,34) 204×159 (Tools/DiarySheet/process.py)
        /// </summary>
        public static VisualElement PhotoFrame(float width, out VisualElement photo)
        {
            float k = width / 253f;
            var root = new VisualElement { pickingMode = PickingMode.Ignore };
            root.style.width = width;
            root.style.height = width / DiaryArt.Aspect(F("photo_frame_open"));
            photo = At(new VisualElement { name = "window", pickingMode = PickingMode.Ignore }, 33f * k, 33f * k, 201f * k, 160f * k);
            root.Add(photo);
            var frame = At(new VisualElement { name = "frame", pickingMode = PickingMode.Ignore }, 0f, 0f);
            frame.style.right = frame.style.bottom = 0;
            var t = DiaryArt.Tex(F("photo_frame_open"));
            if (t != null) frame.style.backgroundImage = Background.FromTexture2D(t);
            root.Add(frame);
            return root;
        }

        /// <summary>글씨 라벨(손글씨 글꼴 있으면 손글씨).</summary>
        public static Label Text(string s, float size, Color color, bool hand = false)
        {
            var l = UiKit.Text(s, size, color);
            l.pickingMode = PickingMode.Ignore;
            if (hand) UiFonts.ApplyHand(l, size * 1.3f);
            return l;
        }

        /// <summary>절대 위치 요소로.</summary>
        public static T At<T>(T e, float x, float y, float w = -1f, float h = -1f) where T : VisualElement
        {
            e.style.position = Position.Absolute;
            e.style.left = x;
            e.style.top = y;
            if (w >= 0f) e.style.width = w;
            if (h >= 0f) e.style.height = h;
            return e;
        }
    }
}
