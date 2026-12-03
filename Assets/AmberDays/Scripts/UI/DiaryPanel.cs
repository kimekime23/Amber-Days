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
    /// 다이어리: 가죽 바인더 스크랩북. 모양은 전부 사용자 제공 PNG(Resources/UI/Diary, DiaryArt)를 레이어로 쌓아 만듦.
    /// 레이어(아래→위): 가죽 표지 → 아래 리본 → 인덱스 탭 → 왼쪽·오른쪽 종이(+ 가장자리 장식, 붙인 것) → 바인더 링 → 표지 모서리 → 똑딱이 끈 → 닫기
    ///                  + 오른쪽 스티커 패널(탭 서랍)
    /// - 왼쪽 쪽: 일기 글(손글씨, 0.4초 뒤 자동 저장). 날짜 머리·오늘 한 일·도장 같은 고정 장식 없음
    /// - 양쪽 쪽 가운데는 비워 두고, 탭(스티커·사진·그림·지난 기록) 서랍에서 끌어다 어디에나 붙임.
    ///   붙인 것: 끌어서 옮기기, 휠 돌리기, Shift+휠 크기, 우클릭(또는 밖으로 끌기) 떼기. 날짜별로 diary.json items에 저장.
    /// - 지난 날짜는 "지난 기록" 탭에서 고르고, 지난 날을 보는 중이면 왼쪽 아래 작은 꼬리표로 오늘로 돌아옴.
    /// 화면 크기에 맞춰 레퍼런스 크기(1672×941) 무대를 비율 그대로 줄이거나 키움.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class DiaryPanel : MonoBehaviour
    {
        public static DiaryPanel Instance { get; private set; }
        public static bool IsOpen => Instance != null && Instance.open;

        // 무대(디자인 레퍼런스 좌표, px)
        const float StageW = 1720f, StageH = 941f; // 레퍼런스 1672×941 + 스티커 패널이 들어갈 오른쪽 여유
        const float MarginL = 40f;                  // 똑딱이 끈(x -6부터)이 잘리지 않게 왼쪽 여백
        static readonly Rect PaperL = new Rect(84f, 112f, 601f, 650f);
        static readonly Rect PaperR = new Rect(701f, 112f, 616f, 650f);
        static readonly Color[] TapeColors = UiKit.TapeColors;

        static readonly (string id, string title, string file, string hint)[] Tabs =
        {
            ("sticker", "스티커", "tab_star", "끌어서 다이어리에 붙여요"),
            ("photo", "사진", "tab_camera", "끌어서 다이어리에 붙여요"),
            ("painting", "그림", "tab_paint", "끌어서 다이어리에 붙여요"),
            ("past", "지난 기록", "tab_book", "날짜를 누르면 그날로 가요"),
        };
        static readonly float[] TabY = { 200f, 315f, 430f, 545f };
        static readonly string[] PanelIcons = { "panel_star", null, null, null }; // Tabs 순서
        const float TabX = 1290f;

        VisualElement overlay, frame, stage, binder, drawer, drawerIcon, dragLayer, pastTag;
        readonly VisualElement[] decos = new VisualElement[2];
        readonly List<VisualElement> tabEls = new List<VisualElement>();
        ScrollView drawerBody;
        Label drawerTitle, drawerHint, pastLabel;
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

            // 무대: 레퍼런스 크기 그대로 배치하고 화면에 맞춰 통째로 비율 유지 확대·축소
            // 바깥 틀(frame)이 화면 맞춤을 맡고, 안쪽 stage는 왼쪽 여백만큼 밀어서 똑딱이 끈이 화면 밖으로 잘리지 않게 함
            frame = new VisualElement { name = "stageFrame", pickingMode = PickingMode.Ignore };
            frame.style.position = Position.Absolute;
            frame.style.width = StageW + MarginL;
            frame.style.height = StageH;
            frame.style.left = Length.Percent(50);
            frame.style.top = Length.Percent(50);
            frame.style.translate = new Translate(Length.Percent(-50), Length.Percent(-50));
            frame.style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(50));
            overlay.Add(frame);
            stage = new VisualElement { name = "stage", pickingMode = PickingMode.Ignore };
            stage.style.position = Position.Absolute;
            stage.style.left = MarginL;
            stage.style.top = 0;
            stage.style.width = StageW;
            stage.style.height = StageH;
            frame.Add(stage);
            overlay.RegisterCallback<GeometryChangedEvent>(_ => FitStage());

            if (NewUi.On)
            {
                BuildJournal();
                BuildJournalDrawer();
            }
            else
            {
                BuildBinder();
                BuildDrawer();
            }

            // 끌고 있는 것은 무대 안(같은 배율)에서 움직여 놓았을 때와 크기가 같게
            dragLayer = new VisualElement { name = "drag", pickingMode = PickingMode.Ignore };
            dragLayer.style.position = Position.Absolute;
            dragLayer.style.left = dragLayer.style.right = dragLayer.style.top = dragLayer.style.bottom = 0;
            stage.Add(dragLayer);
        }

        void FitStage()
        {
            var r = overlay.contentRect;
            if (r.width < 1f || r.height < 1f) return;
            float s = Mathf.Min(r.width / (StageW + MarginL), r.height / StageH);
            frame.style.scale = new Scale(new Vector2(s, s));
        }

        // ------------------------------------------------------------ 바인더

        void BuildBinder()
        {
            // 바인더 영역(테스트·드롭 판정용 이름). 표지 그림 자체가 배경
            binder = DiaryArt.Image("diary_cover", 20f, 88f, 1340f, name: "binder");
            binder.pickingMode = PickingMode.Position;
            stage.Add(binder);

            // 아래로 늘어진 리본 두 개(종이 아래에서 나옴)
            stage.Add(DiaryArt.Image("ribbon_red", 470f, 752f, 66f));
            stage.Add(DiaryArt.Image("ribbon_green", 552f, 752f, 70f));

            // 인덱스 탭: 표지 오른쪽 밖으로, 왼쪽 끝은 오른쪽 종이 밑에 깔림
            for (int i = 0; i < Tabs.Length; i++)
            {
                var (id, title, file, _) = Tabs[i];
                var tab = DiaryArt.Image(file, TabX, TabY[i], 100f, name: "tab_" + id);
                tab.tooltip = title;
                tab.pickingMode = PickingMode.Position;
                int idx = i;
                tab.AddManipulator(new Clickable(() => ToggleTab(idx)));
                tabEls.Add(tab);
                stage.Add(tab);
            }

            var left = Page(0, PaperL, "paper_left");
            var right = Page(1, PaperR, "paper_right");
            stage.Add(left);
            stage.Add(right);
            BuildLeftPage(left);
            BuildRightPage(right);

            // 가운데 바인더 링(양쪽 종이 위)
            // 링(70×349 그림)을 가로 112로: 세로 558, 종이 가운데(세로 112~762)에 맞춤
            stage.Add(DiaryArt.Image("binder_rings", 693f - 56f, 437f - 279f, 112f));

            // 표지 황동 모서리
            stage.Add(DiaryArt.Image("corner_tl", 12f, 80f, 70f));
            stage.Add(DiaryArt.Image("corner_tr", 1296f, 80f, 70f));
            stage.Add(DiaryArt.Image("corner_bl", 12f, 760f, 70f));
            stage.Add(DiaryArt.Image("corner_br", 1296f, 760f, 70f));

            // 왼쪽 똑딱이 끈
            stage.Add(DiaryArt.Image("clasp", -6f, 418f, 150f));

            // 닫기(둥근 원목 단추)
            var close = DiaryArt.Image("close", 1262f, 70f, 54f, name: "close");
            close.tooltip = "닫기";
            close.pickingMode = PickingMode.Position;
            close.AddManipulator(new Clickable(Close));
            close.RegisterCallback<PointerEnterEvent>(_ => close.style.scale = new Scale(new Vector2(1.08f, 1.08f)));
            close.RegisterCallback<PointerLeaveEvent>(_ => close.style.scale = new Scale(Vector2.one));
            stage.Add(close);
        }

        /// <summary>종이 한 장: 종이 그림이 배경, 그 위에 내용(글) → 가장자리 장식 → 붙인 것(deco) 순.</summary>
        VisualElement Page(int index, Rect r, string file)
        {
            var p = new VisualElement { name = index == 0 ? "pageL" : "pageR", pickingMode = PickingMode.Position };
            p.style.position = Position.Absolute;
            p.style.left = r.x;
            p.style.top = r.y;
            p.style.width = r.width;
            p.style.height = r.height; // r은 종이 그림 비율(322:348, 330:348)에 맞춘 크기
            var t = DiaryArt.Tex(file);
            if (t != null) p.style.backgroundImage = Background.FromTexture2D(t);
            return PageLayers(p, index);
        }

        /// <summary>쪽 요소에 내용(content) → 가장자리 장식(ornaments) → 붙인 것(deco) 레이어를 붙임.</summary>
        VisualElement PageLayers(VisualElement p, int index)
        {
            var content = new VisualElement { name = "content", pickingMode = PickingMode.Ignore };
            content.style.position = Position.Absolute;
            content.style.left = content.style.right = content.style.top = content.style.bottom = 0;
            p.Add(content);

            var ornaments = new VisualElement { name = "ornaments", pickingMode = PickingMode.Ignore };
            ornaments.style.position = Position.Absolute;
            ornaments.style.left = ornaments.style.right = ornaments.style.top = ornaments.style.bottom = 0;
            p.Add(ornaments);

            var deco = new VisualElement { name = "deco", pickingMode = PickingMode.Ignore };
            deco.style.position = Position.Absolute;
            deco.style.left = deco.style.right = deco.style.top = deco.style.bottom = 0;
            p.Add(deco);
            decos[index] = deco;
            return p;
        }

        void BuildLeftPage(VisualElement page)
        {
            // 일기 글: 종이 가장자리 장식을 피해 안쪽에, 바탕 없이 모눈 위에 손글씨로
            text = new TextField { multiline = true, name = "diaryText" };
            text.style.position = Position.Absolute;
            text.style.left = 70;
            text.style.right = 46;
            text.style.top = 64;
            text.style.bottom = 64;
            text.style.whiteSpace = WhiteSpace.Normal;
            text.style.marginLeft = text.style.marginRight = text.style.marginTop = text.style.marginBottom = 0;
            text.RegisterValueChangedCallback(_ => saveAt = Time.unscaledTime + 0.4f);
            page.Q("content").Add(text);
            UiFonts.ApplyHand(text);
            text.RegisterCallback<GeometryChangedEvent>(_ => StyleInput());

            // 가장자리 장식(종이 그림에 없는 것만): 위 단풍잎, 아래 소녀와 고양이
            var orn = page.Q("ornaments");
            orn.Add(DiaryArt.Image("maple_leaf", 50f, -62f, 130f, -14f));
            orn.Add(DiaryArt.Image("chibi_cat", 96f, 452f, 250f));

            // 지난 날을 보는 중이면: 왼쪽 아래 마스킹테이프 꼬리표(누르면 오늘로)
            pastTag = new VisualElement { name = "pastTag", pickingMode = PickingMode.Position };
            pastTag.style.position = Position.Absolute;
            pastTag.style.right = 40;
            pastTag.style.bottom = 26;
            pastTag.style.backgroundColor = TapeColors[0];
            UiKit.Pad(pastTag, 12f, 4f);
            pastTag.style.rotate = new Rotate(-2f);
            pastLabel = UiKit.Text("", 15f, UiKit.Cocoa);
            pastLabel.pickingMode = PickingMode.Ignore;
            UiFonts.ApplyHand(pastLabel, 22f);
            pastTag.Add(pastLabel);
            pastTag.AddManipulator(new Clickable(() => { FlushText(); cur = SaveService.TodayKey; Render(); }));
            page.Add(pastTag);
        }

        void BuildRightPage(VisualElement page)
        {
            // 가운데는 비워 둠(점선 상자·사진 아이콘이 지워진 종이 그림). 붙이는 방법은 서랍 아래 안내로

            // 가장자리 장식: 위 레이스·책갈피 리본, 아래 열매 가지·레이스 받침·단풍잎·마스킹테이프
            var orn = page.Q("ornaments");
            orn.Add(DiaryArt.Image("lace_strip", 404f, -34f, 128f, 8f));
            orn.Add(DiaryArt.Image("ribbon_flag", 486f, -44f, 70f));
            orn.Add(DiaryArt.Image("berry_branch", 54f, 548f, 124f));
            orn.Add(DiaryArt.Image("lace_corner", 352f, 420f, 262f));
            orn.Add(DiaryArt.Image("maple_leaf", 428f, 486f, 152f, 12f));
            orn.Add(DiaryArt.Image("masking_tape", 500f, 436f, 72f, 8f)); // 인덱스 탭과 겹치지 않게 종이 안쪽
        }

        // ------------------------------------------------------------ 수채화 책(신규 스타일, JournalBook — 물고기 도감과 같은 틀)

        JournalBook book;
        static readonly HudIcons.Shape[] TabIcons = { HudIcons.Star, HudIcons.Camera, HudIcons.Brush, HudIcons.Pages };
        // 스티커는 시트의 별 탭 그대로, 나머지는 빈 탭 + 기존 HUD 아이콘 모양(흰 선)
        static readonly (string file, bool icon)[] TabArt = { ("tab_star", false), ("tab_leaf_blank", true), ("tab_paw_blank", true), ("tab_fish_blank", true) };
        static readonly float[] JournalTabY = { 120f, 222f, 324f, 426f };

        void BuildJournal()
        {
            book = new JournalBook(stage, 20f, 76f, 1300f, "binder", Close);
            for (int i = 0; i < Tabs.Length; i++)
            {
                var (id, title, _, _) = Tabs[i];
                int idx = i;
                tabEls.Add(book.AddTab("tab_" + id, TabArt[i].file, JournalTabY[i], title, () => ToggleTab(idx), TabArt[i].icon ? TabIcons[i] : null));
            }
            var left = PageLayers(book.pageL, 0);
            var right = PageLayers(book.pageR, 1);

            // 왼쪽: 일기 글(점선 안쪽, 아래 모서리 장식을 피함)
            text = new TextField { multiline = true, name = "diaryText" };
            text.style.position = Position.Absolute;
            text.style.left = 50;
            text.style.right = 40;
            text.style.top = 46;
            text.style.bottom = 120;
            text.style.whiteSpace = WhiteSpace.Normal;
            text.style.marginLeft = text.style.marginRight = text.style.marginTop = text.style.marginBottom = 0;
            text.RegisterValueChangedCallback(_ => saveAt = Time.unscaledTime + 0.4f);
            left.Q("content").Add(text);
            UiFonts.ApplyHand(text);
            text.RegisterCallback<GeometryChangedEvent>(_ => StyleInput());

            // 가장자리 장식: 각 쪽의 바깥 아래 모서리 + 위쪽 마스킹테이프(가운데는 붙이는 자리로 비워 둠)
            float pw = book.pageL.style.width.value.value, ph = book.pageL.style.height.value.value;
            var ornL = left.Q("ornaments");
            ornL.Add(JournalBook.At(DiaryArt.Image(JournalBook.F("corner_left"), 0f, 0f, 150f, name: "cornerL"), 4f, ph - 146f));
            ornL.Add(DiaryArt.Image(JournalBook.F("tape_gingham_yellow"), 8f, 2f, 118f, -32f, "tapeL"));
            float rw = book.pageR.style.width.value.value, rh = book.pageR.style.height.value.value;
            var ornR = right.Q("ornaments");
            ornR.Add(JournalBook.At(DiaryArt.Image(JournalBook.F("corner_right"), 0f, 0f, 150f, name: "cornerR"), rw - 154f, rh - 144f));
            ornR.Add(DiaryArt.Image(JournalBook.F("tape_plain_green"), rw - 122f, 4f, 110f, 34f, "tapeR"));
            ornR.Add(DiaryArt.Image(JournalBook.F("sticker_berry"), 26f, 22f, 60f, -12f, "berryR"));

            // 지난 날을 보는 중이면: 왼쪽 쪽 아래 오른쪽에 꼬리표(누르면 오늘로)
            const float TagW = 300f;
            pastTag = DiaryArt.Image(JournalBook.F("panel_tag"), 0f, 0f, TagW, -3f, "pastTag");
            pastTag.style.left = StyleKeyword.Auto;
            pastTag.style.top = StyleKeyword.Auto;
            pastTag.style.right = 18;
            pastTag.style.bottom = 30;
            pastTag.pickingMode = PickingMode.Position;
            pastTag.style.justifyContent = Justify.Center;
            pastTag.style.paddingLeft = TagW * 62f / 378f; // 끈 구멍 오른쪽부터
            pastTag.style.paddingRight = 12;
            pastLabel = JournalBook.Text("", 15f, JournalBook.Ink);
            UiFonts.ApplyHand(pastLabel, 17f);
            pastLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            pastLabel.style.whiteSpace = WhiteSpace.NoWrap;
            pastTag.Add(pastLabel);
            pastTag.AddManipulator(new Clickable(() => { FlushText(); cur = SaveService.TodayKey; Render(); }));
            left.Add(pastTag);
        }

        void BuildJournalDrawer()
        {
            // 서랍: 라벨 판을 세로로 늘인 그림(점선 주기대로 늘려 찌그러지지 않음). 위 왕관(단풍) 아래에 제목
            const float W = 300f;
            drawer = DiaryArt.Image(JournalBook.F("panel_label_tall"), 1394f, 118f, W, name: "drawer");
            drawer.pickingMode = PickingMode.Position;
            drawer.style.display = DisplayStyle.None;
            stage.Add(drawer);

            drawerIcon = new VisualElement { name = "drawerIcon", pickingMode = PickingMode.Ignore };
            JournalBook.At(drawerIcon, 0f, 54f, 26f, 26f);
            drawer.Add(drawerIcon);
            drawerTitle = JournalBook.Text("", 23f, JournalBook.Ink);
            drawerTitle.style.position = Position.Absolute;
            drawerTitle.style.top = 50;
            drawer.Add(drawerTitle);

            var x = new VisualElement { name = "drawerClose", tooltip = "닫기", pickingMode = PickingMode.Position };
            JournalBook.At(x, W - 58f, 40f, 36f, 36f);
            var xt = NewUi.Tex("icon_close");
            if (xt != null) { x.style.backgroundImage = Background.FromTexture2D(xt); x.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain); }
            x.AddManipulator(new Clickable(() => { if (openTab >= 0) ToggleTab(openTab); }));
            drawer.Add(x);

            drawerBody = new ScrollView(ScrollViewMode.Vertical) { name = "drawerBody" };
            drawerBody.style.position = Position.Absolute;
            drawerBody.style.left = 22;
            drawerBody.style.right = 22;
            drawerBody.style.top = 98;
            drawerBody.style.bottom = 64;
            drawerBody.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            drawerBody.verticalScrollerVisibility = ScrollerVisibility.Auto;
            var cc = drawerBody.contentContainer;
            cc.style.flexDirection = FlexDirection.Row;
            cc.style.flexWrap = Wrap.Wrap;
            cc.style.justifyContent = Justify.FlexStart;
            cc.style.paddingLeft = 2;
            drawer.Add(drawerBody);

            drawerHint = JournalBook.Text("", 15f, JournalBook.InkMuted);
            drawerHint.style.position = Position.Absolute;
            drawerHint.style.left = drawerHint.style.right = 0;
            drawerHint.style.bottom = 30;
            drawerHint.style.unityTextAlign = TextAnchor.MiddleCenter;
            drawer.Add(drawerHint);
        }

        /// <summary>서랍 머리: 탭 아이콘(갈색 선) + 제목을 가운데에.</summary>
        void JournalDrawerHead(int tab)
        {
            var shape = TabIcons[tab];
            drawerIcon.generateVisualContent = ctx =>
            {
                var p = ctx.painter2D;
                float s = ctx.visualElement.contentRect.width / 32f;
                p.lineCap = LineCap.Round;
                p.lineJoin = LineJoin.Round;
                p.strokeColor = p.fillColor = JournalBook.Ink;
                p.lineWidth = 3f * s;
                shape(p, (x, y) => new Vector2(x, y) * s, s);
            };
            drawerIcon.MarkDirtyRepaint();
            drawerTitle.text = Tabs[tab].title;
            // 제목 폭에 맞춰 아이콘+글씨 묶음을 가운데로(글씨 폭은 대략 글자 수 × 크기)
            float tw = Tabs[tab].title.Length * 23f, total = 26f + 8f + tw;
            float x0 = (300f - total) * 0.5f;
            drawerIcon.style.left = x0;
            drawerTitle.style.left = x0 + 34f;
        }

        void StyleInput()
        {
            var input = text.Q(className: TextField.inputUssClassName);
            if (input == null) return;
            input.style.backgroundColor = Color.clear;
            UiKit.Border(input, 0f, Color.clear);
            // Gaegu는 같은 크기에서 글자가 작아 보여 키움
            input.style.fontSize = UiFonts.HasHand ? 28 : 19;
            if (UiFonts.HasHand) input.style.letterSpacing = UiFonts.HandSpacing(28f);
            input.style.color = UiKit.Cocoa;
            input.style.unityTextAlign = TextAnchor.UpperLeft;
            input.style.whiteSpace = WhiteSpace.Normal;
            UiKit.Pad(input, 2f, 4f);
        }

        // ------------------------------------------------------------ 서랍(스티커 패널)

        // 패널 그림(184×327) 비율 그대로 가로 306 → 세로 544: 스티커 14개가 3열 5줄로 스크롤 없이 들어감
        const float PanelX = 1404f, PanelY = 128f, PanelW = 306f;

        void BuildDrawer()
        {
            drawer = DiaryArt.Image("sticker_panel", PanelX, PanelY, PanelW, name: "drawer");
            drawer.pickingMode = PickingMode.Position;
            drawer.style.display = DisplayStyle.None;
            stage.Add(drawer);

            // 머리 아이콘(고른 탭에 맞춤) + 글씨. 패널 그림에서 별이 빠져 아이콘은 따로 올림
            drawerIcon = DiaryArt.Image("panel_star", 20f, 17f, 38f, name: "drawerIcon");
            drawer.Add(drawerIcon);
            drawerTitle = UiKit.Text("", 24f, Color.white);
            drawerTitle.pickingMode = PickingMode.Ignore;
            drawerTitle.style.position = Position.Absolute;
            drawerTitle.style.left = 66;
            drawerTitle.style.top = 15;
            drawerTitle.style.unityTextOutlineColor = UiKit.WoodD;
            drawerTitle.style.unityTextOutlineWidth = 0.18f;
            drawer.Add(drawerTitle);

            var x = DiaryArt.Image("close", PanelW - 50f, 12f, 34f, name: "drawerClose");
            x.tooltip = "닫기";
            x.pickingMode = PickingMode.Position;
            x.AddManipulator(new Clickable(() => { if (openTab >= 0) ToggleTab(openTab); }));
            drawer.Add(x);

            drawerBody = new ScrollView(ScrollViewMode.Vertical) { name = "drawerBody" };
            drawerBody.style.position = Position.Absolute;
            drawerBody.style.left = 18;
            drawerBody.style.right = 18;
            drawerBody.style.top = 118;
            drawerBody.style.bottom = 62;
            drawerBody.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            drawerBody.verticalScrollerVisibility = ScrollerVisibility.Auto; // 넘칠 때만(사진·지난 기록이 많을 때)
            var cc = drawerBody.contentContainer;
            cc.style.flexDirection = FlexDirection.Row;
            cc.style.flexWrap = Wrap.Wrap;
            cc.style.justifyContent = Justify.FlexStart; // 레퍼런스처럼 마지막 줄도 왼쪽부터
            cc.style.paddingLeft = 9; // 칸 3개(84×3)를 패널 가운데에
            drawer.Add(drawerBody);

            drawerHint = UiKit.Text("", 15f, UiKit.Muted);
            drawerHint.pickingMode = PickingMode.Ignore;
            drawerHint.style.position = Position.Absolute;
            drawerHint.style.left = drawerHint.style.right = 0;
            drawerHint.style.bottom = 30;
            drawerHint.style.unityTextAlign = TextAnchor.MiddleCenter;
            drawer.Add(drawerHint);
        }

        void ToggleTab(int i)
        {
            openTab = openTab == i ? -1 : i;
            // 고른 탭은 바깥으로 살짝 빠져나옴
            for (int k = 0; k < tabEls.Count; k++)
            {
                if (book != null) book.SetTabOpen(tabEls[k], k == openTab);
                else tabEls[k].style.left = TabX + (k == openTab ? 9f : 0f);
            }
            drawer.style.display = openTab >= 0 ? DisplayStyle.Flex : DisplayStyle.None;
            if (openTab >= 0) FillDrawer();
        }

        void FillDrawer()
        {
            if (openTab < 0) return;
            var (id, title, _, hint) = Tabs[openTab];
            // 탭별 패널 아이콘: 받은 에셋에는 별(panel_star)만 있음 → 사진·그림·지난 기록은 아이콘 없이 글씨만(에셋 오면 PanelIcons에 추가)
            if (book != null) JournalDrawerHead(openTab);
            else
            {
                var icon = PanelIcons[openTab];
                drawerIcon.style.display = icon != null ? DisplayStyle.Flex : DisplayStyle.None;
                if (icon != null) DiaryArt.Fit(drawerIcon, icon, 38f);
                drawerTitle.style.left = icon != null ? 66 : 24;
                drawerTitle.text = title;
            }
            drawerHint.text = hint;
            drawerBody.Clear();
            drawerBody.scrollOffset = Vector2.zero;

            switch (id)
            {
                case "sticker":
                    foreach (var (sid, name, _) in DiaryArt.Stickers)
                    {
                        var cell = Cell(84, 72, name);
                        var st = DiaryArt.Sticker(sid, 64f);
                        st.pickingMode = PickingMode.Ignore;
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
                        var none = UiKit.Text(photo ? "아직 사진이 없어요.\n오른쪽 위 카메라 아이콘이나\nP 키로 찍어 보세요." : "아직 모은 그림이 없어요.\n이젤에서 그림을 그리고\n'이젤에 걸기'를 누르면\n여기 모여요.", 15f, UiKit.Muted);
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
                    if (cur != SaveService.TodayKey) past.Insert(0, SaveService.TodayKey);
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
                        var label = key == SaveService.TodayKey ? "오늘로" : Format(k);
                        Action go = () => { FlushText(); cur = key; Render(); };
                        var b = book != null ? NewUi.Button(label, go, "confirm", false, 40f, 16f) : UiKit.Button(label, go, fontSize: 15f);
                        b.style.width = book != null ? 230 : 200;
                        if (book != null) b.style.marginBottom = 4;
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
            string kind = book != null && (item.kind == "photo" || item.kind == "painting") ? "j_" + item.kind : item.kind;
            switch (kind)
            {
                case "j_photo":
                {
                    // 수채화 사진 틀(테이프 포함) 창 뒤에 사진
                    el = JournalBook.PhotoFrame(190f, out var win);
                    SetImage(win, "photo", item.id);
                    break;
                }
                case "j_painting":
                {
                    // 테이프 붙은 메모지 안쪽 점선 칸에 그림. 종이 = 그림 px (9,30) 182×166, 점선 안쪽 14px
                    const float W = 184f, k = W / 200f;
                    el = new VisualElement();
                    DiaryArt.Fit(el, JournalBook.F("note_taped"), W);
                    var img = JournalBook.At(new VisualElement { pickingMode = PickingMode.Ignore }, 23f * k, 44f * k, 154f * k, 138f * k);
                    SetImage(img, "painting", item.id);
                    el.Add(img);
                    break;
                }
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
                    UiKit.Border(el, 2f, UiKit.KraftEdge, 4f, 4f);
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
                    // PNG 스티커(흰 테두리·손그림 질감 그대로, 비율 유지). 예전 벡터 스티커 id는 벡터로
                    el = DiaryArt.Sticker(item.id, 96f);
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
                Place(el, it); // 돌리거나 키워서 종이 밖으로 나가면 안쪽으로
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
            GameAudio.Play("sfx_sticker", 0.8f);
        }

        void Place(VisualElement el, SaveService.DiaryItem item)
        {
            decos[Mathf.Clamp(item.page, 0, 1)].Add(el);
            ClampToPage(el, item);
            el.style.left = Length.Percent(item.x * 100f);
            el.style.top = Length.Percent(item.y * 100f);
        }

        const float PageMargin = 16f; // 종이 가장자리 테두리 안쪽

        /// <summary>붙인 것(회전·크기 반영한 외곽 상자)이 종이 밖으로 나가지 않게 중심(item.x·y)을 당겨 넣음.</summary>
        void ClampToPage(VisualElement el, SaveService.DiaryItem item)
        {
            var deco = decos[Mathf.Clamp(item.page, 0, 1)];
            float W = deco.layout.width, H = deco.layout.height;
            if (float.IsNaN(W) || W < 1f || H < 1f) return; // 아직 배치 전(처음 열 때)
            float w = el.style.width.value.value, h = el.style.height.value.value;
            if (w <= 0f || h <= 0f) return;
            float a = item.rot * Mathf.Deg2Rad, c = Mathf.Abs(Mathf.Cos(a)), s = Mathf.Abs(Mathf.Sin(a));
            float hw = (c * w + s * h) * 0.5f * item.scale, hh = (s * w + c * h) * 0.5f * item.scale;
            float Fit(float v, float half, float size)
            {
                float lo = PageMargin + half, hi = size - PageMargin - half;
                return lo > hi ? size * 0.5f : Mathf.Clamp(v, lo, hi);
            }
            item.x = Fit(item.x * W, hw, W) / W;
            item.y = Fit(item.y * H, hh, H) / H;
        }

        void Remove(VisualElement el)
        {
            el.RemoveFromHierarchy();
            if (items.Remove((SaveService.DiaryItem)el.userData)) SaveItems();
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
            Render();
            GameAudio.Play("sfx_page");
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
            GameAudio.Play("sfx_page", 0.8f);
            overlay.style.display = DisplayStyle.None;
            open = false;
            PlayerController.InputBlocked = false;
            var p = PlayerController.Instance;
            if (p != null && p.Reading && !p.Busy) RoomInteractions.CloseBook(p);
        }

        void Update()
        {
            if (!open) return;
            if (saveAt > 0f && Time.unscaledTime >= saveAt) FlushText();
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
            // 날짜 머리·활동 기록은 화면에서 뺌(기록 데이터 ev는 그대로 저장됨). 지난 날을 볼 때만 꼬리표
            bool past = cur != SaveService.TodayKey;
            pastTag.style.display = past ? DisplayStyle.Flex : DisplayStyle.None;
            if (past) pastLabel.text = $"{Format(cur)} · 오늘로";

            text.SetValueWithoutNotify(en.text ?? "");

            items = en.items != null ? new List<SaveService.DiaryItem>(en.items.Where(i => i != null)) : new List<SaveService.DiaryItem>();
            RenderItems();
            if (openTab >= 0 && Tabs[openTab].id == "past") FillDrawer();
        }

        // ------------------------------------------------------------ 그리기(클립)

        /// <summary>종이 클립(요소 너비 22 기준, 높이 52). 물고기 도감 카드에서도 씀.</summary>
        public static void DrawClip(MeshGenerationContext ctx)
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
    }
}
