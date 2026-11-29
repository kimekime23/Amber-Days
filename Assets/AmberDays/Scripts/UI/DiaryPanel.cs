using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using AmberDays.Interaction;
using AmberDays.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AmberDays.UI
{
    /// <summary>
    /// 다이어리: 가죽 바인더 스크랩북.
    /// - 겉: 가죽 표지(바느질 선, 모서리 덧가죽, 왼쪽 똑딱이 끈), 가운데 황동 링, 오른쪽 색 인덱스 탭
    /// - 왼쪽 쪽(모눈 크라프트지): ‹ 날짜 ›, 오늘의 기분 5종, 날씨 4종, 오늘 한 일(스탬프), 일기 글(0.4초 뒤 자동 저장)
    /// - 오른쪽 쪽: 자유롭게 꾸미는 스크랩 장
    /// - 탭(스티커·사진·그림·지난 기록)을 누르면 바인더 옆에 서랍이 열리고, 서랍에서 끌어다 양쪽 쪽 어디에나 붙임.
    ///   붙인 것: 끌어서 옮기기, 휠 돌리기, Shift+휠 크기, 우클릭(또는 밖으로 끌기) 떼기. 날짜별로 diary.json items에 저장.
    /// 다이어리 펼치기 행동이 끝나면 열리고, 닫으면(× · Esc) 책을 덮는 동작으로 이어짐.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class DiaryPanel : MonoBehaviour
    {
        public static DiaryPanel Instance { get; private set; }
        public static bool IsOpen => Instance != null && Instance.open;

        static readonly (string id, string label, Color face)[] Moods =
        {
            ("happy", "신나요", new Color32(0xff, 0xd2, 0x5a, 0xff)),
            ("calm", "포근해요", new Color32(0xd7, 0xe2, 0xa6, 0xff)),
            ("meh", "그저 그래요", new Color32(0xe9, 0xd6, 0xb2, 0xff)),
            ("tired", "졸려요", new Color32(0xd6, 0xc8, 0xe0, 0xff)),
            ("sad", "울적해요", new Color32(0xb6, 0xcd, 0xe4, 0xff)),
        };

        static readonly (string id, string label)[] Weathers =
        {
            ("sun", "맑음"), ("cloud", "흐림"), ("rain", "비"), ("wind", "낙엽 바람"),
        };

        // interactions.json diaryStamps (프로토타입 STAMP 문구)
        static readonly (string key, string text)[] Stamps =
        {
            ("pet", "고양이를 쓰다듬었어요"), ("treat", "고양이에게 간식을 줬어요"), ("drink", "따뜻한 음료를 마셨어요"),
            ("kettle", "주전자로 차를 끓였어요"), ("cook", "간식을 구웠어요"), ("eat", "구운 간식을 먹었어요"),
            ("fire", "벽난로에 불을 피웠어요"), ("paint", "그림을 그렸어요"), ("book", "책을 읽었어요"),
            ("rest", "침대에서 쉬었어요"), ("sleep", "푹 자고 일어났어요"), ("fish", "호숫가에서 물고기를 낚았어요"),
            ("photo", "사진을 찍었어요"),
        };

        // 바인더 색
        static readonly Color Leather = new Color32(0x7a, 0x4a, 0x2e, 0xff);
        static readonly Color LeatherD = new Color32(0x5b, 0x35, 0x20, 0xff);
        static readonly Color Thread = new Color(0.88f, 0.72f, 0.53f, 0.85f);
        static readonly Color Kraft = new Color32(0xf3, 0xe3, 0xc3, 0xff);
        static readonly Color KraftEdge = new Color32(0xd6, 0xbd, 0x94, 0xff);
        static readonly Color Grid = new Color(0.62f, 0.45f, 0.26f, 0.16f);
        static readonly Color Brass = new Color32(0xc7, 0x9b, 0x55, 0xff);
        static readonly Color BrassD = new Color32(0x6b, 0x4a, 0x26, 0xff);
        static readonly Color BrassL = new Color32(0xf0, 0xd9, 0xa0, 0xff);
        static readonly Color[] TapeColors = UiKit.TapeColors;

        static readonly (string id, string title, Color color, HudIcons.Shape icon, string hint)[] Tabs =
        {
            ("sticker", "스티커", new Color32(0xe0, 0x6e, 0x32, 0xff), HudIcons.Star, "끌어서 다이어리에 붙여요"),
            ("photo", "사진", new Color32(0xd3, 0x9b, 0x22, 0xff), HudIcons.Camera, "끌어서 다이어리에 붙여요"),
            ("painting", "그림", new Color32(0x7d, 0x7b, 0x43, 0xff), HudIcons.Brush, "끌어서 다이어리에 붙여요"),
            ("past", "지난 기록", new Color32(0x5c, 0x7a, 0x9a, 0xff), HudIcons.Pages, "날짜를 누르면 그날로 가요"),
        };

        VisualElement overlay, binder, drawer, drawerHead, drawerIcon, dragLayer, emptyHint;
        VisualElement moodRow, weatherRow, stampList, nextButton;
        readonly VisualElement[] decos = new VisualElement[2];
        readonly List<VisualElement> tabEls = new List<VisualElement>();
        ScrollView drawerBody;
        Label dateLabel, dayLabel, moodLabel, weatherLabel, dateTag, serialLabel, savedLabel, drawerTitle, drawerHint;
        TextField text;
        bool open;
        string cur;
        float saveAt = -1f;
        int openTab = -1;

        List<SaveService.DiaryItem> items = new List<SaveService.DiaryItem>();
        readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        VisualElement dragEl;
        bool dragNew;
        Vector2 grabOff;
        readonly System.Random rng = new System.Random();

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            foreach (var t in textures.Values) if (t != null) Destroy(t);
            textures.Clear();
        }

        void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            overlay = UiKit.Overlay("diary");
            // 덮개 바깥을 누르면 닫힘
            overlay.RegisterCallback<PointerDownEvent>(e => { if (e.target == overlay) Close(); });
            root.Add(overlay);

            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            overlay.Add(row);

            BuildBinder(row);
            BuildDrawer(row);

            dragLayer = new VisualElement { name = "drag", pickingMode = PickingMode.Ignore };
            dragLayer.style.position = Position.Absolute;
            dragLayer.style.left = dragLayer.style.right = dragLayer.style.top = dragLayer.style.bottom = 0;
            overlay.Add(dragLayer);
        }

        // ------------------------------------------------------------ 바인더

        void BuildBinder(VisualElement row)
        {
            binder = new VisualElement { name = "binder", pickingMode = PickingMode.Position };
            binder.style.width = 1120;
            binder.style.height = 660;
            binder.style.backgroundColor = Leather;
            UiKit.Border(binder, 3f, UiKit.WoodD, 26f, 8f);
            UiKit.Pad(binder, 22f, 20f);
            row.Add(binder);

            // 왼쪽 똑딱이 끈(표지 위로 넘어옴)
            var strap = new VisualElement { pickingMode = PickingMode.Ignore };
            strap.style.position = Position.Absolute;
            strap.style.left = -34;
            strap.style.top = Length.Percent(50);
            strap.style.translate = new Translate(0, Length.Percent(-50));
            strap.style.width = 58;
            strap.style.height = 96;
            strap.style.backgroundColor = LeatherD;
            UiKit.Border(strap, 3f, UiKit.WoodD, 16f);
            strap.style.justifyContent = Justify.Center;
            var snap = new VisualElement { pickingMode = PickingMode.Ignore };
            snap.style.width = snap.style.height = 24;
            snap.style.marginLeft = 9;
            snap.style.backgroundColor = Brass;
            UiKit.Border(snap, 3f, BrassD, 12f);
            strap.Add(snap);
            binder.Add(strap);

            var pagesRow = new VisualElement();
            pagesRow.style.flexGrow = 1;
            pagesRow.style.flexDirection = FlexDirection.Row;
            binder.Add(pagesRow);

            var left = Page(0);
            var spine = new VisualElement();
            spine.style.width = 46;
            var right = Page(1);
            pagesRow.Add(left);
            pagesRow.Add(spine);
            pagesRow.Add(right);

            // 표지 바느질 선 + 모서리 덧가죽(쪽 모서리 위로 덮임)
            var deco = new VisualElement { pickingMode = PickingMode.Ignore };
            deco.style.position = Position.Absolute;
            deco.style.left = deco.style.top = deco.style.right = -3;
            deco.style.bottom = -8;
            deco.generateVisualContent += DrawCover;
            binder.Add(deco);

            // 가운데 링
            var rings = new VisualElement { pickingMode = PickingMode.Ignore };
            rings.style.position = Position.Absolute;
            rings.style.top = 20;
            rings.style.bottom = 20;
            rings.style.width = 110;
            rings.style.left = Length.Percent(50);
            rings.style.translate = new Translate(Length.Percent(-50), 0);
            rings.generateVisualContent += DrawRings;
            binder.Add(rings);

            // 인덱스 탭(표지 오른쪽 밖으로)
            var tabCol = new VisualElement { pickingMode = PickingMode.Ignore };
            tabCol.style.position = Position.Absolute;
            tabCol.style.left = Length.Percent(100);
            tabCol.style.top = 70;
            for (int i = 0; i < Tabs.Length; i++)
            {
                var (id, title, color, icon, _) = Tabs[i];
                var tab = new VisualElement { name = "tab_" + id, tooltip = title, pickingMode = PickingMode.Position };
                tab.style.width = 48;
                tab.style.height = 78;
                tab.style.marginBottom = 10;
                tab.style.backgroundColor = color;
                tab.style.borderTopWidth = tab.style.borderRightWidth = 3;
                tab.style.borderBottomWidth = 5;
                tab.style.borderLeftWidth = 0;
                tab.style.borderTopColor = tab.style.borderRightColor = tab.style.borderBottomColor = UiKit.WoodD;
                tab.style.borderTopRightRadius = tab.style.borderBottomRightRadius = 14;
                tab.style.alignItems = Align.Center;
                tab.style.justifyContent = Justify.Center;
                tab.style.paddingLeft = 4;
                tab.Add(HudIcons.Icon(icon, 28));
                int idx = i;
                tab.AddManipulator(new Clickable(() => ToggleTab(idx)));
                tabEls.Add(tab);
                tabCol.Add(tab);
            }
            binder.Add(tabCol);

            var close = UiKit.CloseButton(Close);
            close.style.right = -18;
            close.style.top = -18;
            binder.Add(close);

            BuildLeftPage(left);
            BuildRightPage(right);
        }

        VisualElement Page(int index)
        {
            var p = new VisualElement { name = index == 0 ? "pageL" : "pageR" };
            p.style.flexGrow = 1;
            p.style.flexBasis = 0;
            p.style.backgroundColor = Kraft;
            UiKit.Border(p, 2f, KraftEdge, 10f);
            p.style.overflow = Overflow.Hidden;
            bool spineRight = index == 0;
            p.generateVisualContent += ctx => DrawPaper(ctx, spineRight);

            var content = new VisualElement { name = "content" };
            content.style.flexGrow = 1;
            UiKit.Pad(content, 26f, 16f);
            if (spineRight) content.style.paddingRight = 34; else content.style.paddingLeft = 34;
            p.Add(content);

            var deco = new VisualElement { name = "deco", pickingMode = PickingMode.Ignore };
            deco.style.position = Position.Absolute;
            deco.style.left = deco.style.right = deco.style.top = deco.style.bottom = 0;
            p.Add(deco);
            decos[index] = deco;
            return p;
        }

        void BuildLeftPage(VisualElement page)
        {
            var left = page.Q("content");

            // 클립(왼쪽 위 모서리에 끼운 것처럼)
            var clip = new VisualElement { pickingMode = PickingMode.Ignore };
            clip.style.position = Position.Absolute;
            clip.style.left = 40;
            clip.style.top = -6;
            clip.style.width = 26;
            clip.style.height = 62;
            clip.style.rotate = new Rotate(6f);
            clip.generateVisualContent += DrawClip;
            page.Add(clip);

            // 날짜: ‹  11.29  › + 요일 / 오른쪽에 원형 고무도장
            var head = new VisualElement();
            head.style.flexDirection = FlexDirection.Row;
            head.style.alignItems = Align.Center;
            head.style.marginTop = 18;
            head.Add(UiKit.Button("‹", () => Shift(-1), fontSize: 20f));
            var dateBox = new VisualElement();
            dateBox.style.marginLeft = 8;
            dateBox.style.marginRight = 8;
            dateLabel = UiKit.Text("", 40f, UiKit.Ribbon, true);
            dateLabel.style.unityTextOutlineColor = UiKit.WoodD;
            dateLabel.style.unityTextOutlineWidth = 0.12f;
            dateLabel.style.marginBottom = -6;
            dateBox.Add(dateLabel);
            dayLabel = UiKit.Text("", 15f, UiKit.Muted);
            dateBox.Add(dayLabel);
            head.Add(dateBox);
            nextButton = UiKit.Button("›", () => Shift(1), fontSize: 20f);
            head.Add(nextButton);
            var grow = new VisualElement();
            grow.style.flexGrow = 1;
            head.Add(grow);
            head.Add(RubberStamp());
            left.Add(head);

            // 기분·날씨: 작은 도장 아이콘 줄(고른 것만 진하게 + 잉크 동그라미)
            var stamps = new VisualElement();
            stamps.style.marginTop = 10;
            moodRow = Row();
            moodLabel = UiKit.Text("", 14f, UiKit.Muted);
            stamps.Add(StampLine("기분", moodRow, moodLabel));
            weatherRow = Row();
            weatherLabel = UiKit.Text("", 14f, UiKit.Muted);
            stamps.Add(StampLine("날씨", weatherRow, weatherLabel));
            left.Add(stamps);

            stampList = Row();
            stampList.style.flexWrap = Wrap.Wrap;
            stampList.style.marginTop = 12;
            left.Add(stampList);

            // 글은 모눈 종이 위에 바로(칸 없이)
            text = new TextField { multiline = true, name = "diaryText" };
            text.style.flexGrow = 1;
            text.style.minHeight = 90;
            text.style.marginTop = 6;
            text.style.whiteSpace = WhiteSpace.Normal;
            text.style.marginLeft = text.style.marginRight = 0;
            text.textEdition.placeholder = "오늘은 어떤 하루였나요?";
            text.RegisterValueChangedCallback(_ =>
            {
                saveAt = Time.unscaledTime + 0.4f;
                savedLabel.text = "쓰는 중…";
            });
            left.Add(text);
            // TextField 안쪽 입력 칸을 종이처럼(투명 바탕)
            text.RegisterCallback<GeometryChangedEvent>(_ => StyleInput());
            savedLabel = UiKit.Text("", 13f, UiKit.Muted);
            savedLabel.style.unityTextAlign = TextAnchor.MiddleRight;
            left.Add(savedLabel);
        }

        void BuildRightPage(VisualElement page)
        {
            var right = page.Q("content");
            // 도감 같은 머리: 작은 일련번호 줄 + 큰 제목 로고, 오른쪽 위 DATE 꼬리표
            var top = new VisualElement { pickingMode = PickingMode.Ignore };
            top.style.flexDirection = FlexDirection.Row;
            top.style.justifyContent = Justify.SpaceBetween;
            top.style.alignItems = Align.FlexStart;
            var titleBox = new VisualElement { pickingMode = PickingMode.Ignore };
            serialLabel = UiKit.Text("", 12f, UiKit.Muted);
            titleBox.Add(serialLabel);
            var title = UiKit.Text("오늘의 조각들", 36f, UiKit.TagOrange, true);
            title.style.unityTextOutlineColor = UiKit.WoodD;
            title.style.unityTextOutlineWidth = 0.28f;
            title.style.rotate = new Rotate(-3f);
            title.style.marginTop = 2;
            title.style.whiteSpace = WhiteSpace.NoWrap;
            titleBox.Add(title);
            top.Add(titleBox);

            var tag = new VisualElement { pickingMode = PickingMode.Ignore };
            tag.style.backgroundColor = UiKit.Paper;
            UiKit.Border(tag, 2f, UiKit.WoodD, 4f, 3f);
            UiKit.Pad(tag, 10f, 4f);
            tag.style.rotate = new Rotate(4f);
            tag.style.marginTop = 6;
            tag.style.alignItems = Align.FlexEnd;
            var dl = UiKit.Text("DATE", 11f, UiKit.Muted, true);
            tag.Add(dl);
            dateTag = UiKit.Text("", 16f, UiKit.Cocoa, true);
            tag.Add(dateTag);
            top.Add(tag);
            right.Add(top);
            emptyHint = new VisualElement { pickingMode = PickingMode.Ignore };
            emptyHint.style.flexGrow = 1;
            emptyHint.style.alignItems = Align.Center;
            emptyHint.style.justifyContent = Justify.Center;
            var eh = UiKit.Text("오른쪽 탭에서 스티커 · 사진 · 그림을 골라\n이 공책 어디에든 끌어다 붙여 보세요", 17f, UiKit.Muted);
            eh.style.unityTextAlign = TextAnchor.MiddleCenter;
            eh.style.opacity = 0.8f;
            emptyHint.Add(eh);
            right.Add(emptyHint);
            var spacer = new VisualElement { pickingMode = PickingMode.Ignore };
            spacer.style.flexGrow = 1;
            right.Add(spacer);
            var hint = UiKit.Text("끌어서 옮기기 · 휠 돌리기 · Shift+휠 크기 · 우클릭이나 밖으로 끌면 떼기", 13f, UiKit.Muted);
            hint.style.unityTextAlign = TextAnchor.MiddleRight;
            right.Add(hint);
        }

        static VisualElement Row()
        {
            var r = new VisualElement();
            r.style.flexDirection = FlexDirection.Row;
            r.style.alignItems = Align.Center;
            return r;
        }

        void StyleInput()
        {
            var input = text.Q(className: TextField.inputUssClassName);
            if (input == null) return;
            input.style.backgroundColor = Color.clear;
            UiKit.Border(input, 0f, Color.clear);
            input.style.fontSize = 19;
            input.style.color = UiKit.Cocoa;
            input.style.unityTextAlign = TextAnchor.UpperLeft;
            input.style.whiteSpace = WhiteSpace.Normal;
            UiKit.Pad(input, 2f, 4f);
        }

        /// <summary>"기분 ○○○○○  포근해요" 한 줄.</summary>
        static VisualElement StampLine(string name, VisualElement icons, Label picked)
        {
            var line = Row();
            line.style.marginBottom = 2;
            var l = UiKit.Text(name, 14f, UiKit.Muted);
            l.style.width = 40;
            line.Add(l);
            line.Add(icons);
            picked.style.marginLeft = 8;
            line.Add(picked);
            return line;
        }

        /// <summary>기분·날씨 도장 하나: 아이콘만, 고르면 진하게 + 잉크 동그라미, 안 고르면 흐리게.</summary>
        VisualElement StampIcon(string tooltip, Action<MeshGenerationContext> draw, bool on)
        {
            var b = new VisualElement { pickingMode = PickingMode.Position, tooltip = tooltip };
            b.style.width = b.style.height = 44;
            b.style.alignItems = Align.Center;
            b.style.justifyContent = Justify.Center;
            b.style.marginRight = 2;
            b.style.opacity = on ? 1f : 0.42f;
            if (on)
            {
                b.style.rotate = new Rotate(Rand(-10f, 10f));
                b.generateVisualContent += DrawInkRing;
            }
            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.style.width = icon.style.height = 32;
            icon.generateVisualContent += draw;
            b.Add(icon);
            b.RegisterCallback<PointerEnterEvent>(_ => { if (!on) b.style.opacity = 0.75f; });
            b.RegisterCallback<PointerLeaveEvent>(_ => { if (!on) b.style.opacity = 0.42f; });
            return b;
        }

        /// <summary>원형 고무도장 "AMBER DAYS".</summary>
        static VisualElement RubberStamp()
        {
            var s = new VisualElement { pickingMode = PickingMode.Ignore };
            s.style.width = s.style.height = 76;
            s.style.alignItems = Align.Center;
            s.style.justifyContent = Justify.Center;
            s.style.rotate = new Rotate(-14f);
            s.style.opacity = 0.78f;
            s.generateVisualContent += ctx =>
            {
                var p = ctx.painter2D;
                var r = ctx.visualElement.layout;
                var c = new Vector2(r.width / 2f, r.height / 2f);
                p.strokeColor = UiKit.Ribbon;
                p.lineWidth = 3f;
                p.BeginPath(); p.Arc(c, r.width / 2f - 3f, 0, 360); p.Stroke();
                p.lineWidth = 1.4f;
                p.BeginPath(); p.Arc(c, r.width / 2f - 9f, 0, 360); p.Stroke();
                // 별 두 개
                p.fillColor = UiKit.Ribbon;
                foreach (var sx in new[] { -1f, 1f })
                {
                    var sc = c + new Vector2(sx * (r.width / 2f - 16f), 0f);
                    p.BeginPath();
                    for (int i = 0; i < 10; i++)
                    {
                        float a = (-90f + i * 36f) * Mathf.Deg2Rad, rr = i % 2 == 0 ? 4f : 1.8f;
                        var v = sc + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rr;
                        if (i == 0) p.MoveTo(v); else p.LineTo(v);
                    }
                    p.ClosePath();
                    p.Fill();
                }
            };
            var t = UiKit.Text("AMBER\nDAYS", 12f, UiKit.Ribbon, true);
            t.pickingMode = PickingMode.Ignore;
            t.style.unityTextAlign = TextAnchor.MiddleCenter;
            s.Add(t);
            return s;
        }

        static void DrawInkRing(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D;
            var r = ctx.visualElement.layout;
            var c = new Vector2(r.width / 2f, r.height / 2f);
            float rad = r.width / 2f - 2f;
            p.strokeColor = new Color(0.72f, 0.34f, 0.18f, 0.85f);
            p.lineWidth = 2.4f;
            p.lineCap = LineCap.Round;
            // 손으로 그린 듯 한 바퀴 조금 넘게, 반지름이 살짝 변함
            p.BeginPath();
            for (int i = 0; i <= 40; i++)
            {
                float t = i / 40f, a = (-60f + t * 380f) * Mathf.Deg2Rad;
                float rr = rad * (1f + 0.06f * Mathf.Sin(t * 9f));
                var v = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rr;
                if (i == 0) p.MoveTo(v); else p.LineTo(v);
            }
            p.Stroke();
        }

        // ------------------------------------------------------------ 서랍

        void BuildDrawer(VisualElement row)
        {
            drawer = new VisualElement { name = "drawer", pickingMode = PickingMode.Position };
            drawer.style.width = 256;
            drawer.style.height = 600;
            drawer.style.marginLeft = 62;
            drawer.style.backgroundColor = UiKit.Paper;
            UiKit.Border(drawer, 3f, UiKit.WoodD, 18f, 6f);
            drawer.style.overflow = Overflow.Hidden;
            drawer.style.display = DisplayStyle.None;
            row.Add(drawer);

            drawerHead = new VisualElement();
            drawerHead.style.flexDirection = FlexDirection.Row;
            drawerHead.style.alignItems = Align.Center;
            drawerHead.style.height = 50;
            drawerHead.style.paddingLeft = 14;
            drawerHead.style.borderBottomWidth = 3;
            drawerHead.style.borderBottomColor = UiKit.WoodD;
            drawer.Add(drawerHead);
            drawerIcon = new VisualElement();
            drawerHead.Add(drawerIcon);
            drawerTitle = UiKit.Text("", 20f, Color.white);
            drawerTitle.style.marginLeft = 8;
            drawerTitle.style.unityTextOutlineColor = UiKit.WoodD;
            drawerTitle.style.unityTextOutlineWidth = 0.15f;
            drawerHead.Add(drawerTitle);

            drawerBody = new ScrollView(ScrollViewMode.Vertical) { name = "drawerBody" };
            drawerBody.style.flexGrow = 1;
            drawerBody.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            var cc = drawerBody.contentContainer;
            cc.style.flexDirection = FlexDirection.Row;
            cc.style.flexWrap = Wrap.Wrap;
            UiKit.Pad(cc, 8f, 10f);
            drawer.Add(drawerBody);

            drawerHint = UiKit.Text("", 13f, UiKit.Muted);
            drawerHint.style.unityTextAlign = TextAnchor.MiddleCenter;
            UiKit.Pad(drawerHint, 8f, 8f);
            drawer.Add(drawerHint);
        }

        void ToggleTab(int i)
        {
            openTab = openTab == i ? -1 : i;
            for (int k = 0; k < tabEls.Count; k++) tabEls[k].style.width = k == openTab ? 62 : 48;
            drawer.style.display = openTab >= 0 ? DisplayStyle.Flex : DisplayStyle.None;
            if (openTab >= 0) FillDrawer();
        }

        void FillDrawer()
        {
            if (openTab < 0) return;
            var (id, title, color, icon, hint) = Tabs[openTab];
            drawerHead.style.backgroundColor = color;
            drawerIcon.Clear();
            drawerIcon.Add(HudIcons.Icon(icon, 26));
            drawerTitle.text = title;
            drawerHint.text = hint;
            drawerBody.Clear();
            drawerBody.scrollOffset = Vector2.zero;

            switch (id)
            {
                case "sticker":
                    foreach (var (sid, name, _) in DiaryStickers.All)
                    {
                        var cell = Cell(72, 72, name);
                        var st = DiaryStickers.Make(sid);
                        st.pickingMode = PickingMode.Ignore;
                        st.style.width = st.style.height = 62;
                        cell.Add(st);
                        HookThumb(cell, () => new SaveService.DiaryItem { kind = "sticker", id = sid, rot = Rand(-12f, 12f) });
                        drawerBody.Add(cell);
                    }
                    break;
                case "photo":
                case "painting":
                    bool photo = id == "photo";
                    var files = SaveService.ListPngs(photo ? SaveService.PhotosDir : SaveService.PaintingsDir);
                    if (files.Count == 0)
                    {
                        var none = UiKit.Text(photo ? "아직 사진이 없어요.\n오른쪽 위 카메라 아이콘이나\nP 키로 찍어 보세요." : "아직 모은 그림이 없어요.\n이젤에서 그림을 그리고\n'이젤에 걸기'를 누르면 여기 모여요.", 15f, UiKit.Muted);
                        none.style.unityTextAlign = TextAnchor.MiddleCenter;
                        none.style.width = 220;
                        none.style.marginTop = 30;
                        drawerBody.Add(none);
                    }
                    foreach (var f in files)
                    {
                        var file = f;
                        var cell = Cell(110, photo ? 88 : 92, null);
                        var img = new VisualElement { pickingMode = PickingMode.Ignore };
                        img.style.width = 96;
                        img.style.height = photo ? 72 : 76;
                        UiKit.Border(img, 3f, Color.white, 3f);
                        SetImage(img, id, file);
                        cell.Add(img);
                        var kind = id;
                        HookThumb(cell, () => new SaveService.DiaryItem { kind = kind, id = file, rot = Rand(-7f, 7f) });
                        drawerBody.Add(cell);
                    }
                    break;
                default: // 지난 기록
                    var all = SaveService.LoadDiary();
                    var past = all.Where(kv => kv.Key != cur && kv.Value != null &&
                                               (!string.IsNullOrEmpty(kv.Value.text) || !string.IsNullOrEmpty(kv.Value.mood) || (kv.Value.items?.Count ?? 0) > 0))
                        .Select(kv => kv.Key).OrderByDescending(k => k, StringComparer.Ordinal).Take(40).ToList();
                    if (past.Count == 0)
                    {
                        var none = UiKit.Text("아직 지난 기록이 없어요.", 15f, UiKit.Muted);
                        none.style.width = 220;
                        none.style.unityTextAlign = TextAnchor.MiddleCenter;
                        none.style.marginTop = 30;
                        drawerBody.Add(none);
                    }
                    foreach (var k in past)
                    {
                        var key = k;
                        var b = UiKit.Button(Format(k), () => { FlushText(); cur = key; Render(); }, fontSize: 15f);
                        b.style.width = 220;
                        drawerBody.Add(b);
                    }
                    break;
            }
        }

        static VisualElement Cell(float w, float h, string tooltip)
        {
            var c = new VisualElement { pickingMode = PickingMode.Position, tooltip = tooltip };
            c.style.width = w;
            c.style.height = h;
            c.style.alignItems = Align.Center;
            c.style.justifyContent = Justify.Center;
            UiKit.Radius(c, 10);
            c.RegisterCallback<PointerEnterEvent>(_ => c.style.backgroundColor = new Color(0.9f, 0.83f, 0.74f, 0.6f));
            c.RegisterCallback<PointerLeaveEvent>(_ => c.style.backgroundColor = Color.clear);
            return c;
        }

        void HookThumb(VisualElement cell, Func<SaveService.DiaryItem> make)
        {
            cell.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != 0 || dragEl != null) return;
                var item = make();
                var el = MakeItem(item);
                dragNew = true;
                grabOff = Vector2.zero;
                BeginDrag(el, e.pointerId, e.position);
                e.StopPropagation();
            });
        }

        float Rand(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        // ------------------------------------------------------------ 붙인 것(스티커·사진·그림)

        VisualElement MakeItem(SaveService.DiaryItem item)
        {
            VisualElement el;
            switch (item.kind)
            {
                case "photo":
                {
                    el = new VisualElement();
                    el.style.width = 180;
                    el.style.height = 166;
                    el.style.backgroundColor = (Color)new Color32(0xff, 0xfd, 0xf8, 0xff);
                    UiKit.Border(el, 1f, new Color(0.36f, 0.22f, 0.13f, 0.3f), 3f, 3f);
                    el.style.paddingLeft = el.style.paddingRight = el.style.paddingTop = 9;
                    el.style.paddingBottom = 28;
                    var img = new VisualElement { pickingMode = PickingMode.Ignore };
                    img.style.flexGrow = 1;
                    SetImage(img, "photo", item.id);
                    el.Add(img);
                    var tape = new VisualElement { pickingMode = PickingMode.Ignore };
                    tape.style.position = Position.Absolute;
                    tape.style.top = -11;
                    tape.style.left = Length.Percent(50);
                    tape.style.width = 74;
                    tape.style.height = 22;
                    tape.style.translate = new Translate(Length.Percent(-50), 0);
                    tape.style.rotate = new Rotate(-4f);
                    tape.style.backgroundColor = TapeColors[Mathf.Abs(item.id.GetHashCode()) % TapeColors.Length];
                    el.Add(tape);
                    break;
                }
                case "painting":
                {
                    el = new VisualElement();
                    el.style.width = 176;
                    el.style.height = 144;
                    el.style.backgroundColor = (Color)new Color32(0xfb, 0xf4, 0xea, 0xff);
                    UiKit.Border(el, 2f, KraftEdge, 4f, 4f);
                    UiKit.Pad(el, 8f, 8f);
                    var img = new VisualElement { pickingMode = PickingMode.Ignore };
                    img.style.flexGrow = 1;
                    SetImage(img, "painting", item.id);
                    el.Add(img);
                    var clip = new VisualElement { pickingMode = PickingMode.Ignore };
                    clip.style.position = Position.Absolute;
                    clip.style.left = 14;
                    clip.style.top = -18;
                    clip.style.width = 22;
                    clip.style.height = 52;
                    clip.style.rotate = new Rotate(-8f);
                    clip.generateVisualContent += DrawClip;
                    el.Add(clip);
                    break;
                }
                default:
                    el = DiaryStickers.Make(item.id);
                    el.style.width = el.style.height = 80;
                    break;
            }
            el.name = "item";
            el.pickingMode = PickingMode.Position;
            el.userData = item;
            el.style.position = Position.Absolute;
            el.style.translate = new Translate(Length.Percent(-50), Length.Percent(-50));
            ApplyTransform(el, item);

            el.RegisterCallback<PointerDownEvent>(e =>
            {
                if (dragEl != null) return;
                if (e.button == 1)
                {
                    Remove(el);
                    e.StopPropagation();
                    return;
                }
                if (e.button != 0) return;
                dragNew = false;
                grabOff = (Vector2)e.position - el.worldBound.center;
                BeginDrag(el, e.pointerId, e.position);
                e.StopPropagation();
            });
            el.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (dragEl != el || !el.HasPointerCapture(e.pointerId)) return;
                MoveDrag(e.position);
            });
            el.RegisterCallback<PointerUpEvent>(e =>
            {
                if (dragEl != el) return;
                if (el.HasPointerCapture(e.pointerId)) el.ReleasePointer(e.pointerId);
                Drop();
            });
            el.RegisterCallback<PointerCaptureOutEvent>(_ => { if (dragEl == el) Drop(); });
            el.RegisterCallback<WheelEvent>(e =>
            {
                if (dragEl != null) return;
                var it = (SaveService.DiaryItem)el.userData;
                float dir = e.delta.y > 0 ? 1f : -1f;
                if (e.shiftKey) it.scale = Mathf.Clamp(it.scale * (dir > 0 ? 0.9f : 1.1f), 0.45f, 2.2f);
                else it.rot = Mathf.Repeat(it.rot + dir * 8f + 180f, 360f) - 180f;
                ApplyTransform(el, it);
                SaveItems();
                e.StopPropagation();
            });
            return el;
        }

        static void ApplyTransform(VisualElement el, SaveService.DiaryItem item)
        {
            el.style.rotate = new Rotate(item.rot);
            el.style.scale = new Scale(new Vector2(item.scale, item.scale));
        }

        void BeginDrag(VisualElement el, int pointerId, Vector2 pointer)
        {
            dragEl = el;
            dragLayer.Add(el);
            el.style.opacity = 0.9f;
            MoveDrag(pointer);
            el.CapturePointer(pointerId);
        }

        void MoveDrag(Vector2 pointer)
        {
            var p = dragLayer.WorldToLocal(pointer - grabOff);
            dragEl.style.left = p.x;
            dragEl.style.top = p.y;
        }

        void Drop()
        {
            var el = dragEl;
            if (el == null) return;
            dragEl = null;
            el.style.opacity = 1f;
            var item = (SaveService.DiaryItem)el.userData;
            var center = el.worldBound.center;
            int page = -1;
            for (int i = 0; i < 2; i++)
                if (decos[i].worldBound.Contains(center)) page = i;
            if (page < 0)
            {
                // 공책 밖으로 끌어내면 떼어 냄
                el.RemoveFromHierarchy();
                if (!dragNew && items.Remove(item)) SaveItems();
                UpdateEmptyHint();
                return;
            }
            var deco = decos[page];
            var local = deco.WorldToLocal(center);
            item.page = page;
            item.x = Mathf.Clamp01(local.x / Mathf.Max(1f, deco.layout.width));
            item.y = Mathf.Clamp01(local.y / Mathf.Max(1f, deco.layout.height));
            if (dragNew) items.Add(item);
            else
            {
                // 맨 위로(나중에 붙인 것처럼)
                items.Remove(item);
                items.Add(item);
            }
            Place(el, item);
            SaveItems();
            UpdateEmptyHint();
        }

        void Place(VisualElement el, SaveService.DiaryItem item)
        {
            decos[Mathf.Clamp(item.page, 0, 1)].Add(el);
            el.style.left = Length.Percent(item.x * 100f);
            el.style.top = Length.Percent(item.y * 100f);
        }

        void Remove(VisualElement el)
        {
            el.RemoveFromHierarchy();
            if (items.Remove((SaveService.DiaryItem)el.userData)) SaveItems();
            UpdateEmptyHint();
        }

        void SaveItems()
        {
            var copy = new List<SaveService.DiaryItem>(items);
            Edit(e => e.items = copy);
        }

        void RenderItems()
        {
            foreach (var d in decos) d.Clear();
            foreach (var it in items) Place(MakeItem(it), it);
            UpdateEmptyHint();
        }

        void UpdateEmptyHint()
        {
            if (emptyHint != null) emptyHint.style.display = items.Count == 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        void SetImage(VisualElement img, string kind, string file)
        {
            var tex = LoadTex(kind, file);
            if (tex != null)
            {
                img.style.backgroundImage = Background.FromTexture2D(tex);
                img.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
            }
            else
            {
                img.style.backgroundColor = UiKit.CreamI;
                img.style.alignItems = Align.Center;
                img.style.justifyContent = Justify.Center;
                var l = UiKit.Text("파일이 없어요", 12f, UiKit.Muted);
                l.pickingMode = PickingMode.Ignore;
                img.Add(l);
            }
        }

        Texture2D LoadTex(string kind, string file)
        {
            var key = kind + "/" + file;
            if (textures.TryGetValue(key, out var t)) return t;
            try
            {
                var path = Path.Combine(kind == "photo" ? SaveService.PhotosDir : SaveService.PaintingsDir, file);
                if (File.Exists(path))
                {
                    t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = key, wrapMode = TextureWrapMode.Clamp };
                    if (!t.LoadImage(File.ReadAllBytes(path))) { Destroy(t); t = null; }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[AmberDays] 다이어리 이미지 읽기 실패: {e.Message}");
                t = null;
            }
            textures[key] = t;
            return t;
        }

        // ------------------------------------------------------------ 열기·닫기

        public void Open()
        {
            cur = SaveService.TodayKey;
            savedLabel.text = "";
            Render();
            overlay.style.display = DisplayStyle.Flex;
            open = true;
            PlayerController.InputBlocked = true;
            text.schedule.Execute(() => text.Focus()).StartingIn(60);
        }

        public void Close()
        {
            if (!open) return;
            if (dragEl != null)
            {
                var el = dragEl;
                dragEl = null;
                if (dragNew) el.RemoveFromHierarchy(); else Place(el, (SaveService.DiaryItem)el.userData);
            }
            FlushText();
            overlay.style.display = DisplayStyle.None;
            open = false;
            PlayerController.InputBlocked = false;
            var p = PlayerController.Instance;
            if (p != null && p.Reading && !p.Busy) RoomInteractions.CloseBook(p);
        }

        void Update()
        {
            if (!open) return;
            if (saveAt > 0f && Time.unscaledTime >= saveAt)
            {
                FlushText();
                savedLabel.text = "저장했어요";
            }
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) Close();
        }

        void FlushText()
        {
            if (saveAt < 0f) return;
            saveAt = -1f;
            Edit(e => e.text = text.value);
        }

        // ------------------------------------------------------------ 데이터

        void Edit(Action<SaveService.DiaryEntry> change)
        {
            var all = SaveService.LoadDiary();
            if (!all.TryGetValue(cur, out var e)) all[cur] = e = new SaveService.DiaryEntry();
            change(e);
            SaveService.SaveDiary(all);
        }

        void Shift(int days)
        {
            FlushText();
            var d = Parse(cur).AddDays(days);
            var key = d.ToString("yyyy-MM-dd");
            if (string.CompareOrdinal(key, SaveService.TodayKey) > 0) return;
            cur = key;
            Render();
        }

        static DateTime Parse(string key) =>
            DateTime.TryParseExact(key, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : DateTime.Now.Date;

        static string Format(string key, bool withDay = true)
        {
            var d = Parse(key);
            var s = $"{d.Month}월 {d.Day}일";
            return withDay ? $"{s} {"일월화수목금토"[(int)d.DayOfWeek]}요일" : s;
        }

        void Render()
        {
            var all = SaveService.LoadDiary();
            all.TryGetValue(cur, out var en);
            en ??= new SaveService.DiaryEntry();
            var today = SaveService.TodayKey;
            var d = Parse(cur);
            dateLabel.text = $"{d.Month}.{d.Day:00}";
            dayLabel.text = $"{"일월화수목금토"[(int)d.DayOfWeek]}요일" + (cur == today ? " · 오늘" : "");
            dateTag.text = d.ToString("yyyy'/'MM'/'dd", CultureInfo.InvariantCulture);
            serialLabel.text = $"AMBER DAYS · No.{d.DayOfYear:000}";
            UiKit.SetEnabled(nextButton, string.CompareOrdinal(cur, today) < 0);

            moodRow.Clear();
            moodLabel.text = "";
            foreach (var (id, label, faceColor) in Moods)
            {
                bool on = en.mood == id;
                if (on) moodLabel.text = label;
                var st = StampIcon(label, ctx => DrawFace(ctx, id, faceColor), on);
                var pick = id;
                st.AddManipulator(new Clickable(() => { Edit(e => e.mood = e.mood == pick ? null : pick); Render(); }));
                moodRow.Add(st);
            }
            weatherRow.Clear();
            weatherLabel.text = "";
            foreach (var (id, label) in Weathers)
            {
                bool on = en.weather == id;
                if (on) weatherLabel.text = label;
                var st = StampIcon(label, ctx => DrawWeather(ctx, id), on);
                var pick = id;
                st.AddManipulator(new Clickable(() => { Edit(e => e.weather = e.weather == pick ? null : pick); Render(); }));
                weatherRow.Add(st);
            }

            stampList.Clear();
            var ev = en.ev ?? new Dictionary<string, int>();
            var shown = Stamps.Where(s => ev.TryGetValue(s.key, out var n) && n > 0).ToList();
            if (shown.Count == 0)
                stampList.Add(UiKit.Text("아직 기록된 일이 없어요. 집 안을 돌아다녀 보세요.", 14f, UiKit.Muted));
            float[] tilt = { -2f, 1.5f, -1f, 2f };
            for (int i = 0; i < shown.Count; i++)
            {
                var (key, msg) = shown[i];
                int n = ev[key];
                // 마스킹테이프 조각처럼
                var tag = new VisualElement();
                tag.style.backgroundColor = TapeColors[i % TapeColors.Length];
                UiKit.Radius(tag, 2f);
                UiKit.Pad(tag, 10f, 3f);
                tag.style.marginRight = 6;
                tag.style.marginBottom = 6;
                tag.style.rotate = new Rotate(tilt[i % 4]);
                tag.Add(UiKit.Text(msg + (n > 1 ? $" ×{n}" : ""), 14f, UiKit.Cocoa));
                stampList.Add(tag);
            }

            text.SetValueWithoutNotify(en.text ?? "");

            items = en.items != null ? new List<SaveService.DiaryItem>(en.items.Where(i => i != null)) : new List<SaveService.DiaryItem>();
            RenderItems();
            if (openTab >= 0 && Tabs[openTab].id == "past") FillDrawer();
        }

        // ------------------------------------------------------------ 그리기(표지·종이·링·클립)

        static void DrawCover(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D;
            var r = ctx.visualElement.layout;
            float w = r.width, h = r.height;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;

            // 모서리 덧가죽
            for (int c = 0; c < 4; c++)
            {
                bool rx = c == 1 || c == 2, by = c >= 2;
                Vector2 Q(float x, float y) => new Vector2(rx ? w - x : x, by ? h - y : y);
                p.BeginPath();
                p.MoveTo(Q(3, 84));
                p.LineTo(Q(3, 26));
                p.ArcTo(Q(3, 3), Q(26, 3), 23);
                p.LineTo(Q(84, 3));
                p.ClosePath();
                p.fillColor = LeatherD;
                p.Fill();
                p.strokeColor = UiKit.WoodD;
                p.lineWidth = 2.5f;
                p.Stroke();
                // 덧가죽 바느질
                p.strokeColor = Thread;
                p.lineWidth = 1.6f;
                var a = Q(12, 66);
                var b = Q(66, 12);
                int n = 8;
                for (int i = 0; i < n; i++)
                {
                    p.BeginPath();
                    p.MoveTo(Vector2.Lerp(a, b, i / (float)n));
                    p.LineTo(Vector2.Lerp(a, b, (i + 0.55f) / n));
                    p.Stroke();
                }
            }

            // 표지 가장자리 바느질(모서리 덧가죽 사이)
            p.strokeColor = Thread;
            p.lineWidth = 1.6f;
            const float inset = 10f, dash = 7f, gap = 6f;
            void Dashes(Vector2 a, Vector2 b)
            {
                float len = Vector2.Distance(a, b);
                var dir = (b - a) / Mathf.Max(1f, len);
                for (float t = 0; t + dash <= len; t += dash + gap)
                {
                    p.BeginPath();
                    p.MoveTo(a + dir * t);
                    p.LineTo(a + dir * (t + dash));
                    p.Stroke();
                }
            }
            Dashes(new Vector2(92, inset), new Vector2(w - 92, inset));
            Dashes(new Vector2(92, h - inset - 5), new Vector2(w - 92, h - inset - 5));
            Dashes(new Vector2(inset, 92), new Vector2(inset, h - 92));
            Dashes(new Vector2(w - inset, 92), new Vector2(w - inset, h - 92));
        }

        static void DrawPaper(MeshGenerationContext ctx, bool spineRight)
        {
            var p = ctx.painter2D;
            var r = ctx.visualElement.contentRect;
            float w = r.width, h = r.height;
            // 모눈
            p.strokeColor = Grid;
            p.lineWidth = 1f;
            const float step = 22f;
            for (float x = step; x < w; x += step)
            {
                p.BeginPath(); p.MoveTo(new Vector2(x, 0)); p.LineTo(new Vector2(x, h)); p.Stroke();
            }
            for (float y = step; y < h; y += step)
            {
                p.BeginPath(); p.MoveTo(new Vector2(0, y)); p.LineTo(new Vector2(w, y)); p.Stroke();
            }
            // 링 쪽 그늘
            for (int i = 0; i < 6; i++)
            {
                float x0 = spineRight ? w - (i + 1) * 5f : i * 5f;
                p.fillColor = new Color(0.36f, 0.22f, 0.12f, 0.07f * (6 - i) / 6f);
                p.BeginPath();
                p.MoveTo(new Vector2(x0, 0)); p.LineTo(new Vector2(x0 + 5f, 0)); p.LineTo(new Vector2(x0 + 5f, h)); p.LineTo(new Vector2(x0, h));
                p.ClosePath();
                p.Fill();
            }
        }

        static void DrawRings(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D;
            var r = ctx.visualElement.layout;
            float cx = r.width / 2f, h = r.height;
            const int n = 6;
            p.lineCap = LineCap.Round;
            for (int i = 0; i < n; i++)
            {
                float y = h * (i + 0.5f) / n;
                // 구멍
                p.fillColor = new Color(0.24f, 0.15f, 0.09f, 0.75f);
                foreach (var hx in new[] { cx - 36f, cx + 36f })
                {
                    p.BeginPath();
                    p.Arc(new Vector2(hx, y + 2f), 5f, 0, 360);
                    p.Fill();
                }
                // 링(위에서 본 납작한 고리)
                void Oval(float rx, float ry)
                {
                    const float k = 0.5523f;
                    p.BeginPath();
                    p.MoveTo(new Vector2(cx + rx, y));
                    p.BezierCurveTo(new Vector2(cx + rx, y + k * ry), new Vector2(cx + k * rx, y + ry), new Vector2(cx, y + ry));
                    p.BezierCurveTo(new Vector2(cx - k * rx, y + ry), new Vector2(cx - rx, y + k * ry), new Vector2(cx - rx, y));
                    p.BezierCurveTo(new Vector2(cx - rx, y - k * ry), new Vector2(cx - k * rx, y - ry), new Vector2(cx, y - ry));
                    p.BezierCurveTo(new Vector2(cx + k * rx, y - ry), new Vector2(cx + rx, y - k * ry), new Vector2(cx + rx, y));
                    p.ClosePath();
                }
                Oval(38f, 11f);
                p.strokeColor = BrassD;
                p.lineWidth = 8f;
                p.Stroke();
                p.strokeColor = Brass;
                p.lineWidth = 5f;
                p.Stroke();
                p.BeginPath();
                p.Arc(new Vector2(cx, y + 2f), 30f, 205f, 335f);
                p.strokeColor = BrassL;
                p.lineWidth = 1.6f;
                p.Stroke();
            }
        }

        static void DrawClip(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D;
            float s = ctx.visualElement.layout.width / 22f;
            Vector2 P(float x, float y) => new Vector2(x, y) * s;
            void Path()
            {
                p.BeginPath();
                p.MoveTo(P(11, 16));
                p.LineTo(P(11, 40));
                p.Arc(P(8, 40), 3f * s, 0, 180);
                p.LineTo(P(5, 9));
                p.Arc(P(11, 9), 6f * s, 180, 360);
                p.LineTo(P(17, 46));
            }
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            Path();
            p.strokeColor = new Color32(0x5a, 0x55, 0x50, 0xff);
            p.lineWidth = 4.2f * s;
            p.Stroke();
            Path();
            p.strokeColor = new Color32(0xc9, 0xc4, 0xbb, 0xff);
            p.lineWidth = 2.2f * s;
            p.Stroke();
        }

        /// <summary>프로토타입 얼굴 SVG(viewBox 32): 원 + 눈 + 입.</summary>
        static void DrawFace(MeshGenerationContext ctx, string id, Color fill)
        {
            var p = ctx.painter2D;
            float s = ctx.visualElement.contentRect.width / 32f;
            Vector2 P(float x, float y) => new Vector2(x, y) * s;
            p.lineWidth = 2f * s;
            p.strokeColor = UiKit.Cocoa;
            p.lineCap = LineCap.Round;
            p.BeginPath();
            p.Arc(P(16, 16), 13 * s, 0, 360);
            p.fillColor = fill;
            p.Fill();
            p.Stroke();
            if (id == "tired")
            {
                p.lineWidth = 1.8f * s;
                foreach (var x in new[] { 9f, 18f })
                {
                    p.BeginPath();
                    p.MoveTo(P(x, 14));
                    p.QuadraticCurveTo(P(x + 2.5f, 16), P(x + 5, 14));
                    p.Stroke();
                }
                p.lineWidth = 2f * s;
            }
            else
            {
                p.fillColor = UiKit.Cocoa;
                foreach (var x in new[] { 11.5f, 20.5f })
                {
                    p.BeginPath();
                    p.Arc(P(x, 14), 1.8f * s, 0, 360);
                    p.Fill();
                }
            }
            p.BeginPath();
            switch (id)
            {
                case "happy": p.MoveTo(P(10, 18)); p.QuadraticCurveTo(P(16, 25), P(22, 18)); break;
                case "calm": p.MoveTo(P(11, 19)); p.QuadraticCurveTo(P(16, 22), P(21, 19)); break;
                case "meh": p.MoveTo(P(11, 20)); p.LineTo(P(21, 20)); break;
                case "tired": p.MoveTo(P(12, 21)); p.QuadraticCurveTo(P(16, 20), P(20, 21)); break;
                default: p.MoveTo(P(10, 22)); p.QuadraticCurveTo(P(16, 17), P(22, 22)); break;
            }
            p.Stroke();
        }

        /// <summary>날씨 아이콘(프로토타입 SVG를 단순화).</summary>
        static void DrawWeather(MeshGenerationContext ctx, string id)
        {
            var p = ctx.painter2D;
            float s = ctx.visualElement.contentRect.width / 32f;
            Vector2 P(float x, float y) => new Vector2(x, y) * s;
            p.lineWidth = 2f * s;
            p.strokeColor = UiKit.Cocoa;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;

            void Cloud(float y, Color fill)
            {
                p.BeginPath();
                p.MoveTo(P(9, y + 5));
                p.LineTo(P(24, y + 5));
                p.ArcTo(P(29, y + 5), P(29, y), 5 * s);
                p.ArcTo(P(29, y - 5), P(24, y - 5), 5 * s);
                p.ArcTo(P(22, y - 12), P(14, y - 9), 6 * s);
                p.ArcTo(P(11, y - 7), P(9, y - 6), 4 * s);
                p.ArcTo(P(4, y - 4), P(4, y), 5 * s);
                p.ArcTo(P(4, y + 5), P(9, y + 5), 5 * s);
                p.ClosePath();
                p.fillColor = fill;
                p.Fill();
                p.Stroke();
            }

            switch (id)
            {
                case "sun":
                    p.BeginPath();
                    p.Arc(P(16, 16), 7 * s, 0, 360);
                    p.fillColor = new Color32(0xff, 0xd2, 0x5a, 0xff);
                    p.Fill();
                    p.Stroke();
                    foreach (var (x0, y0, x1, y1) in new[] { (16, 3, 16, 6), (16, 26, 16, 29), (3, 16, 6, 16), (26, 16, 29, 16), (7, 7, 9, 9), (23, 23, 25, 25), (25, 7, 23, 9), (9, 23, 7, 25) })
                    {
                        p.BeginPath();
                        p.MoveTo(P(x0, y0));
                        p.LineTo(P(x1, y1));
                        p.Stroke();
                    }
                    break;
                case "cloud":
                    Cloud(18, new Color32(0xef, 0xe7, 0xda, 0xff));
                    break;
                case "rain":
                    Cloud(13, new Color32(0xd9, 0xe2, 0xea, 0xff));
                    p.strokeColor = new Color32(0x5c, 0x7a, 0x9a, 0xff);
                    foreach (var x in new[] { 11f, 17f, 23f })
                    {
                        p.BeginPath();
                        p.MoveTo(P(x, 22));
                        p.LineTo(P(x - 2, 26));
                        p.Stroke();
                    }
                    break;
                default: // 낙엽 바람
                    p.BeginPath();
                    p.MoveTo(P(4, 12)); p.LineTo(P(19, 12)); p.ArcTo(P(22, 12), P(22, 9), 3 * s); p.ArcTo(P(22, 6), P(19, 6), 3 * s);
                    p.Stroke();
                    p.BeginPath();
                    p.MoveTo(P(4, 18)); p.LineTo(P(24, 18)); p.ArcTo(P(27, 18), P(27, 21), 3 * s); p.ArcTo(P(27, 24), P(24, 24), 3 * s);
                    p.Stroke();
                    p.BeginPath();
                    p.Arc(P(25, 8), 3 * s, 0, 360);
                    p.fillColor = new Color32(0xb8, 0x57, 0x2f, 0xff);
                    p.Fill();
                    break;
            }
        }
    }
}
