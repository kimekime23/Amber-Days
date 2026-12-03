using AmberDays.Interaction;
using AmberDays.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AmberDays.UI
{
    /// <summary>
    /// 물고기 도감(호숫가 전용). 오른쪽 위 하얀 "도감" 아이콘으로 열고, 낚시하는 동안엔 안 열림.
    /// 모양은 제공 PNG(Resources/UI/FishCodex)를 레이어로 쌓음:
    ///   인덱스 탭 → 왼쪽·오른쪽 종이(+ 장식) → 가죽 표지 테(가운데가 빈 그림, 똑딱이 끈 포함) → 닫기
    /// - 왼쪽: 제목 띠 + 수집 칸(FishBook 어종 수만큼, 지금 4종). 낚은 물고기는 수채화 그림(Resources/UI/Fish/fish_N, 없으면 FishArt), 못 낚은 건 실루엣 + ?
    /// - 오른쪽: 고른 물고기 상세(물속 장면에 그림, 정보 판에 크기·장소·처음 낚은 날·마리 수)
    /// 어종·기록은 FishBook과 fish.json(SaveService.LoadFish)만 씀. 칸 수를 늘리거나 없는 어종을 만들지 않음.
    /// 화면 크기에 맞춰 무대(1540×780)를 비율 그대로 줄이거나 키움.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class FishDexPanel : MonoBehaviour
    {
        public static FishDexPanel Instance { get; private set; }
        public static bool IsOpen => Instance != null && Instance.open;

        const float StageW = 1540f, StageH = 780f;
        static readonly Rect PaperL = new Rect(168f, 60f, 568f, 640f);  // 356×401 비율
        static readonly Rect PaperR = new Rect(748f, 60f, 584f, 640f);  // 367×402 비율
        const float SlotW = 168f;                                        // 132×124 비율
        static readonly Color Ink = new Color32(0x6b, 0x45, 0x2c, 0xff);

        VisualElement button, overlay, stage, grid, sceneFish, sceneFishHolder;
        Label summary, sceneName, sceneNote, rowSize, rowPlace, rowDate, rowCount;
        bool placed, open;
        int selected;

        void OnEnable()
        {
            Instance = this;
            var root = GetComponent<UIDocument>().rootVisualElement;
            button = HudIcons.Button("bDex", "도감", "물고기 도감", Toggle, out _, ("icoDex", HudIcons.Fish));

            overlay = UiKit.Overlay("fishdex");
            overlay.RegisterCallback<PointerDownEvent>(e => { if (e.target == overlay) Close(); });
            root.Add(overlay);

            stage = new VisualElement { name = "dexStage", pickingMode = PickingMode.Ignore };
            stage.style.position = Position.Absolute;
            stage.style.width = StageW;
            stage.style.height = StageH;
            stage.style.left = Length.Percent(50);
            stage.style.top = Length.Percent(50);
            stage.style.translate = new Translate(Length.Percent(-50), Length.Percent(-50));
            stage.style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(50));
            overlay.Add(stage);
            overlay.RegisterCallback<GeometryChangedEvent>(_ => FitStage());
            placed = false;
            if (NewUi.On)
            {
                BuildJournal();
                return;
            }

            // 인덱스 탭(표지 오른쪽 밑에서 나옴). 지금 데이터가 있는 건 물고기뿐이라 물고기 탭만 고른 상태로 빠져나와 있음
            AddTab("FishCodex/tab_fish", 95f, 124f, "물고기", true);
            AddTab("FishCodex/tab_plant", 215f, 120f, null, false);
            AddTab("FishCodex/tab_star", 340f, 115f, null, false);
            AddTab("FishCodex/tab_book", 465f, 121f, null, false);

            var left = Paper(PaperL, "FishCodex/paper_left", "dexPageL");
            var right = Paper(PaperR, "FishCodex/paper_right", "dexPageR");
            stage.Add(left);
            stage.Add(right);
            BuildLeft(left);
            BuildRight(right);

            // 가죽 표지 테(가운데 투명) — 종이 가장자리와 똑딱이 끈이 종이 위로 겹치게 맨 위
            stage.Add(DiaryArt.Image("FishCodex/leather_cover", 75f, 10f, 1350f, name: "dexBoard"));

            // 표지 오른쪽 위 모서리 안쪽(화면 오른쪽 위 HUD 아이콘과 안 겹치게)
            var close = DiaryArt.Image("close", 1318f, 26f, 50f, name: "dexClose");
            close.tooltip = "닫기";
            close.pickingMode = PickingMode.Position;
            close.AddManipulator(new Clickable(Close));
            stage.Add(close);
        }

        // ------------------------------------------------------------ 수채화 책(신규 스타일, JournalBook — 다이어리와 같은 틀)

        JournalBook book;
        const float JSlot = 132f;

        void BuildJournal()
        {
            book = new JournalBook(stage, 60f, 8f, 1240f, "dexBoard", Close);
            book.close.name = "dexClose";
            // 탭: 데이터가 있는 건 물고기뿐이라 물고기 탭만 고른 상태(빠져나옴), 나머지는 장식
            var fishTab = book.AddTab("dexTab_fish", "tab_fish", 110f, "물고기", null);
            book.SetTabOpen(fishTab, true);
            book.AddTab("dexTab_leaf", "tab_leaf", 212f, null, null);
            book.AddTab("dexTab_paw", "tab_paw", 314f, null, null);
            book.AddTab("dexTab_star", "tab_star", 416f, null, null);
            book.pageL.name = "dexPageL";
            book.pageR.name = "dexPageR";
            BuildJournalLeft(book.pageL);
            BuildJournalRight(book.pageR);
        }

        static float W(VisualElement e) => e.style.width.value.value;
        static float H(VisualElement e) => e.style.height.value.value;

        void BuildJournalLeft(VisualElement page)
        {
            float pw = W(page), ph = H(page);
            // 제목 띠(둥근 라벨) + 글씨
            var band = DiaryArt.Image(JournalBook.F("panel_pill"), (pw - 330f) * 0.5f, 20f, 330f, name: "dexTitle");
            band.style.justifyContent = Justify.Center;
            var title = JournalBook.Text("물고기 도감", 28f, Ink);
            title.style.unityTextAlign = TextAnchor.MiddleCenter;
            title.style.marginBottom = 4;
            band.Add(title);
            page.Add(band);
            page.Add(DiaryArt.Image(JournalBook.F("sticker_maple"), (pw + 330f) * 0.5f - 40f, 4f, 56f, 18f));

            summary = JournalBook.Text("", 18f, Ink);
            JournalBook.At(summary, 0f, 112f);
            summary.style.right = 0;
            summary.style.unityTextAlign = TextAnchor.MiddleCenter;
            page.Add(summary);

            grid = new VisualElement { name = "dexGrid", pickingMode = PickingMode.Ignore };
            grid.style.position = Position.Absolute;
            grid.style.left = grid.style.top = grid.style.right = grid.style.bottom = 0;
            page.Add(grid);

            // 아래 모서리 장식(왼쪽) + 안내
            page.Add(JournalBook.At(DiaryArt.Image(JournalBook.F("corner_left"), 0f, 0f, 112f), 2f, ph - 108f));
            var hint = JournalBook.Text("부두 끝에서 E로 낚싯대를 던져요\n입질이 오면 A·D로 초록칸을 물고기에 맞춰요", 14f, JournalBook.InkMuted);
            JournalBook.At(hint, 112f, ph - 82f);
            hint.style.right = 30;
            hint.style.whiteSpace = WhiteSpace.Normal;
            hint.style.unityTextAlign = TextAnchor.MiddleCenter;
            page.Add(hint);
        }

        void BuildJournalRight(VisualElement page)
        {
            float pw = W(page);
            // 사진 틀(폴라로이드) 창 뒤에 물속 색 + 물고기 그림
            var frame = JournalBook.At(JournalBook.PhotoFrame(258f, out var water), 34f, 22f);
            frame.name = "dexPhoto";
            frame.style.rotate = new Rotate(-3f);
            water.style.backgroundColor = (Color)new Color32(0xcf, 0xe2, 0xdf, 0xff);
            var waterPng = FishArt.Png("photo_water");
            if (waterPng != null)
            {
                water.style.backgroundImage = Background.FromTexture2D(waterPng);
                water.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
            }
            sceneFishHolder = JournalBook.At(new VisualElement { pickingMode = PickingMode.Ignore }, 0f, 0f);
            sceneFishHolder.style.left = sceneFishHolder.style.right = sceneFishHolder.style.top = sceneFishHolder.style.bottom = 0;
            sceneFishHolder.style.alignItems = Align.Center;
            sceneFishHolder.style.justifyContent = Justify.Center;
            water.Add(sceneFishHolder);
            page.Add(frame);

            // 이름 꼬리표(오른쪽 위, 사진에 살짝 걸침) + 한 줄 소개
            const float TW = 270f;
            var tag = DiaryArt.Image(JournalBook.F("panel_tag"), pw - TW - 18f, 64f, TW, 4f, "dexNameTag");
            tag.style.justifyContent = Justify.Center;
            tag.style.paddingLeft = TW * 52f / 378f;
            sceneName = JournalBook.Text("", 24f, Ink);
            sceneName.style.unityTextAlign = TextAnchor.MiddleCenter;
            sceneName.style.marginBottom = 3;
            tag.Add(sceneName);
            page.Add(tag);
            sceneNote = JournalBook.Text("", 17f, JournalBook.InkMuted);
            JournalBook.At(sceneNote, pw - TW - 6f, 176f, TW - 10f);
            sceneNote.style.whiteSpace = WhiteSpace.Normal;
            sceneNote.style.unityTextAlign = TextAnchor.MiddleCenter;
            page.Add(sceneNote);
            page.Add(DiaryArt.Image(JournalBook.F("sticker_berry"), pw - 92f, 200f, 60f, 12f));

            // 정보 판(왕관 달린 라벨): 줄마다 작은 스티커 + 손글씨
            const float LW = 400f, lk = LW / 408f; // 세로 268: 쪽(565) 안에 들어가게
            var info = DiaryArt.Image(JournalBook.F("panel_label"), (pw - LW) * 0.5f, 288f, LW, name: "dexDetail");
            page.Add(info);
            string[] bullets = { "sticker_leaf", "sticker_maple", "sticker_ginkgo", "sticker_paw" };
            Label Row(int i)
            {
                float y = 80f * lk + i * 42f; // 위 왕관(단풍) 아래부터
                info.Add(DiaryArt.Image(JournalBook.F(bullets[i]), 44f * lk, y + 4f, 26f));
                var l = JournalBook.Text("", 20f, Ink);
                JournalBook.At(l, 44f * lk + 40f, y - 2f, LW - 44f * lk - 80f);
                UiFonts.ApplyHand(l, 26f);
                info.Add(l);
                return l;
            }
            rowSize = Row(0);
            rowPlace = Row(1);
            rowDate = Row(2);
            rowCount = Row(3);
        }

        void FitStage()
        {
            var r = overlay.contentRect;
            if (r.width < 1f || r.height < 1f) return;
            float s = Mathf.Min(r.width / StageW, r.height / StageH);
            stage.style.scale = new Scale(new Vector2(s, s));
        }

        /// <summary>탭: 세로 105에 맞추고 가로는 그림 비율대로(그림 세로는 모두 90).</summary>
        void AddTab(string file, float y, float texW, string tooltip, bool active)
        {
            float w = 105f * texW / 90f;
            var t = DiaryArt.Image(file, 1380f + (active ? 12f : 0f), y, w);
            if (tooltip != null) t.tooltip = tooltip;
            stage.Add(t);
        }

        static VisualElement Paper(Rect r, string file, string name)
        {
            var p = DiaryArt.Image(file, r.x, r.y, r.width, name: name);
            p.pickingMode = PickingMode.Position;
            return p;
        }

        void BuildLeft(VisualElement page)
        {
            // 제목 띠(물고기 그림 오른쪽에 글씨)
            page.Add(DiaryArt.Image("FishCodex/title_banner", 92f, 36f, 380f));
            var title = UiKit.Text("물고기 도감", 30f, Ink);
            title.pickingMode = PickingMode.Ignore;
            title.style.position = Position.Absolute;
            title.style.left = 262;
            title.style.top = 58;
            title.style.rotate = new Rotate(-2f);
            page.Add(title);
            // 띠 오른쪽 끝 장식
            page.Add(DiaryArt.Image("FishCodex/leaf_branch", 432f, 22f, 112f, 8f));
            page.Add(DiaryArt.Image("FishCodex/maple_leaf", 470f, 78f, 62f, 18f));

            summary = UiKit.Text("", 18f, Ink);
            summary.pickingMode = PickingMode.Ignore;
            summary.style.position = Position.Absolute;
            summary.style.left = 0;
            summary.style.right = 0;
            summary.style.top = 134;
            summary.style.unityTextAlign = TextAnchor.MiddleCenter;
            page.Add(summary);

            grid = new VisualElement { name = "dexGrid", pickingMode = PickingMode.Ignore };
            grid.style.position = Position.Absolute;
            grid.style.left = grid.style.top = grid.style.right = grid.style.bottom = 0;
            page.Add(grid);

            var hint = UiKit.Text("부두 끝에서 E로 낚싯대를 던져요 · 입질이 오면 A·D로 초록칸을 물고기에 맞춰요", 14f, UiKit.Muted);
            hint.pickingMode = PickingMode.Ignore;
            hint.style.position = Position.Absolute;
            hint.style.left = 132; // 종이 아래 양쪽 모서리 가지 그림을 피함(두 줄)
            hint.style.right = 132;
            hint.style.top = 530;
            hint.style.whiteSpace = WhiteSpace.Normal;
            hint.style.unityTextAlign = TextAnchor.MiddleCenter;
            page.Add(hint);
        }

        void BuildRight(VisualElement page)
        {
            // 물속 장면: 물풀·물방울·단풍잎(종이에 이미 있는 왼쪽 위 가지는 그대로)
            page.Add(DiaryArt.Image("FishCodex/water_plant", 34f, 168f, 160f));
            page.Add(DiaryArt.Image("FishCodex/water_plant_small", 330f, 228f, 90f));
            page.Add(DiaryArt.Image("FishCodex/bubble", 226f, 150f, 21f));
            page.Add(DiaryArt.Image("FishCodex/bubble_small", 250f, 124f, 13f));
            page.Add(DiaryArt.Image("FishCodex/bubble", 416f, 104f, 21f));
            page.Add(DiaryArt.Image("FishCodex/bubble_small", 440f, 84f, 13f));
            page.Add(DiaryArt.Image("FishCodex/bubble_small", 458f, 132f, 13f));
            page.Add(DiaryArt.Image("FishCodex/maple_leaf", 462f, 160f, 96f));

            sceneName = UiKit.Text("", 30f, Ink);
            sceneName.pickingMode = PickingMode.Ignore;
            sceneName.style.position = Position.Absolute;
            sceneName.style.left = 0;
            sceneName.style.right = 0;
            sceneName.style.top = 38;
            sceneName.style.unityTextAlign = TextAnchor.MiddleCenter;
            page.Add(sceneName);

            // 한 줄 소개(FishBook note): 물고기 그림 아래
            sceneNote = UiKit.Text("", 18f, UiKit.Muted);
            sceneNote.pickingMode = PickingMode.Ignore;
            sceneNote.style.position = Position.Absolute;
            sceneNote.style.left = 0;
            sceneNote.style.right = 0;
            sceneNote.style.top = 218;
            sceneNote.style.unityTextAlign = TextAnchor.MiddleCenter;
            page.Add(sceneNote);

            sceneFishHolder = new VisualElement { pickingMode = PickingMode.Ignore };
            sceneFishHolder.style.position = Position.Absolute;
            sceneFishHolder.style.left = 172;
            sceneFishHolder.style.top = 96;
            sceneFishHolder.style.width = 240;
            sceneFishHolder.style.height = 120;
            sceneFishHolder.style.alignItems = Align.Center;
            sceneFishHolder.style.justifyContent = Justify.Center;
            page.Add(sceneFishHolder);

            // 정보 판(아이콘과 점선은 그림에 있음): 줄마다 글씨만 올림
            page.Add(DiaryArt.Image("FishCodex/detail_panel", 32f, 318f, 520f, name: "dexDetail"));
            float k = 520f / 385f;
            Label Row(float rowY)
            {
                var l = UiKit.Text("", 20f, Ink);
                l.pickingMode = PickingMode.Ignore;
                l.style.position = Position.Absolute;
                l.style.left = 32f + 104f * k;
                l.style.width = 250f * k;
                l.style.top = 318f + rowY * k - 36f; // 글씨 밑선이 점선 바로 위에 오게
                UiFonts.ApplyHand(l, 26f);
                page.Add(l);
                return l;
            }
            rowSize = Row(48f);
            rowPlace = Row(98f);
            rowDate = Row(143f);
            rowCount = Row(182f);
            // 정보 판 아래 모서리 물풀
            page.Add(DiaryArt.Image("FishCodex/water_plant_small", 30f, 566f, 80f));
            page.Add(DiaryArt.Image("FishCodex/water_plant", 470f, 532f, 96f));
        }

        void OnDisable()
        {
            if (open) Close();
            button?.RemoveFromHierarchy();
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            // 사진 아이콘 다음 자리에 끼움(다른 컴포넌트가 OnEnable에서 아이콘 줄을 만든 뒤)
            if (!placed && button != null)
            {
                var bar = TopRightButtons.Bar(GetComponent<UIDocument>().rootVisualElement);
                var photo = bar.Q("bPhoto");
                if (photo != null || Time.frameCount > 3)
                {
                    bar.Insert(photo != null ? bar.IndexOf(photo) + 1 : 0, button);
                    placed = true;
                }
            }
            if (!open) return;
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) Close();
        }

        public void Toggle()
        {
            if (open) Close(); else Open();
        }

        public void Open()
        {
            if (open || PlayerController.InputBlocked) return;
            var spot = FindFirstObjectByType<FishingSpot>();
            if (spot != null && spot.state != FishingSpot.State.Idle) return;
            // 처음엔 가장 최근에 낚은 물고기(없으면 첫 칸)
            var recs = SaveService.LoadFish();
            selected = 0;
            string latest = null;
            for (int i = 0; i < FishBook.All.Length; i++)
                if (recs.TryGetValue(FishBook.All[i].name, out var r) && (latest == null || string.CompareOrdinal(r.first, latest) >= 0)) { latest = r.first ?? ""; selected = i; }
            Fill();
            GameAudio.Play("sfx_page");
            overlay.style.display = DisplayStyle.Flex;
            open = true;
            PlayerController.InputBlocked = true;
            HudIcons.SetOn(button, true);
        }

        public void Close()
        {
            if (!open) return;
            overlay.style.display = DisplayStyle.None;
            open = false;
            PlayerController.InputBlocked = false;
            HudIcons.SetOn(button, false);
        }

        void Fill()
        {
            var recs = SaveService.LoadFish();
            int got = 0;
            foreach (var e in FishBook.All) if (recs.ContainsKey(e.name)) got++;
            summary.text = $"{FishBook.All.Length}종 중 {got}종 낚았어요";

            grid.Clear();
            if (book != null) { FillJournalGrid(recs); ShowDetail(recs); return; }
            int n = FishBook.All.Length, cols = 2;
            float gap = 22f, sh = SlotW * 124f / 132f;
            float x0 = (PaperL.width - (cols * SlotW + (cols - 1) * gap)) * 0.5f, y0 = 176f;
            for (int i = 0; i < n; i++)
            {
                var e = FishBook.All[i];
                bool caught = recs.ContainsKey(e.name);
                bool sel = i == selected;
                float x = x0 + (i % cols) * (SlotW + gap), y = y0 + (i / cols) * (sh + 18f);

                // 칸 그림(고른 칸은 노란 테 그림, 크기가 조금 커서 가운데 맞춤)
                var slot = new VisualElement { name = "dex_" + e.name, pickingMode = PickingMode.Position, tooltip = caught ? e.name : "아직 못 낚은 물고기" };
                slot.style.position = Position.Absolute;
                float sw = sel ? SlotW * 135f / 132f : SlotW;
                DiaryArt.Fit(slot, sel ? "FishCodex/slot_selected" : "FishCodex/slot_empty", sw);
                slot.style.left = x - (sw - SlotW) * 0.5f;
                slot.style.top = y - (sw * 126f / 135f - sh) * (sel ? 0.5f : 0f);
                slot.style.alignItems = Align.Center;
                slot.style.justifyContent = Justify.Center;

                if (caught)
                {
                    var art = FishArt.Make(i, e.color, e.striped, 128f, 60f);
                    art.pickingMode = PickingMode.Ignore;
                    slot.Add(art);
                }
                else
                {
                    var sil = new VisualElement { pickingMode = PickingMode.Ignore };
                    DiaryArt.Fit(sil, "FishCodex/fish_unknown", 118f);
                    sil.style.alignItems = Align.Center;
                    sil.style.justifyContent = Justify.Center;
                    var q = UiKit.Text("?", 30f, new Color32(0xfb, 0xf1, 0xe0, 0xff), true);
                    q.pickingMode = PickingMode.Ignore;
                    sil.Add(q);
                    slot.Add(sil);
                }
                var nm = UiKit.Text(caught ? e.name : "???", 17f, caught ? Ink : UiKit.Muted);
                nm.pickingMode = PickingMode.Ignore;
                nm.style.position = Position.Absolute;
                nm.style.left = nm.style.right = 0;
                nm.style.bottom = 12;
                nm.style.unityTextAlign = TextAnchor.MiddleCenter;
                slot.Add(nm);

                int idx = i;
                slot.AddManipulator(new Clickable(() => { selected = idx; Fill(); }));
                grid.Add(slot);
            }
            ShowDetail(recs);
        }

        /// <summary>수집 칸(공용 슬롯 그림): 고른 칸 slot_selected, 낚은 칸 slot_normal, 못 낚은 칸 slot_empty. 이름은 칸 아래.</summary>
        void FillJournalGrid(System.Collections.Generic.Dictionary<string, SaveService.FishRecord> recs)
        {
            int n = FishBook.All.Length, cols = 2;
            float gap = 44f, rowH = JSlot + 38f;
            float x0 = (W(book.pageL) - (cols * JSlot + (cols - 1) * gap)) * 0.5f, y0 = 146f;
            for (int i = 0; i < n; i++)
            {
                var e = FishBook.All[i];
                bool caught = recs.ContainsKey(e.name), sel = i == selected;
                float x = x0 + (i % cols) * (JSlot + gap), y = y0 + (i / cols) * rowH;
                var slot = new VisualElement { name = "dex_" + e.name, pickingMode = PickingMode.Position, tooltip = caught ? e.name : "아직 못 낚은 물고기" };
                JournalBook.At(slot, x, y, JSlot, JSlot);
                var t = NewUi.Tex(sel ? "slot_selected" : caught ? "slot_normal" : "slot_empty");
                if (t != null)
                {
                    slot.style.backgroundImage = Background.FromTexture2D(t);
                    slot.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                }
                slot.style.alignItems = Align.Center;
                slot.style.justifyContent = Justify.Center;
                VisualElement art;
                if (caught) art = FishArt.Make(i, e.color, e.striped, 100f, 48f);
                else
                {
                    art = new VisualElement();
                    DiaryArt.Fit(art, "FishCodex/fish_unknown", 92f);
                    art.style.opacity = 0.75f;
                    art.style.alignItems = Align.Center;
                    art.style.justifyContent = Justify.Center;
                    var q = UiKit.Text("?", 28f, new Color32(0xfb, 0xf1, 0xe0, 0xff), true);
                    q.pickingMode = PickingMode.Ignore;
                    art.Add(q);
                }
                art.pickingMode = PickingMode.Ignore;
                slot.Add(art);
                var nm = JournalBook.Text(caught ? e.name : "???", 18f, caught ? Ink : JournalBook.InkMuted);
                JournalBook.At(nm, 0f, JSlot + 4f);
                nm.style.left = nm.style.right = 0;
                nm.style.unityTextAlign = TextAnchor.MiddleCenter;
                slot.Add(nm);
                int idx = i;
                slot.AddManipulator(new Clickable(() => { selected = idx; Fill(); }));
                grid.Add(slot);
            }
        }

        void ShowDetail(System.Collections.Generic.Dictionary<string, SaveService.FishRecord> recs)
        {
            var e = FishBook.All[Mathf.Clamp(selected, 0, FishBook.All.Length - 1)];
            bool caught = recs.TryGetValue(e.name, out var rec);
            sceneName.text = caught ? $"No.{selected + 1:00}  {e.name}" : $"No.{selected + 1:00}  ???";

            sceneFishHolder.Clear();
            if (caught)
            {
                int fi = Mathf.Clamp(selected, 0, FishBook.All.Length - 1);
                sceneFish = book != null ? FishArt.Make(fi, e.color, e.striped, 170f, 82f) : FishArt.Make(fi, e.color, e.striped, 230f, 110f);
            }
            else
            {
                sceneFish = new VisualElement();
                DiaryArt.Fit(sceneFish, "FishCodex/fish_unknown", book != null ? 150f : 210f);
            }
            sceneFish.pickingMode = PickingMode.Ignore;
            sceneFishHolder.Add(sceneFish);

            rowSize.text = caught ? $"최대 {rec.maxCm:0} cm" : $"{e.sizeCm.x:0}~{e.sizeCm.y:0} cm 정도";
            rowPlace.text = "호숫가";
            rowDate.text = caught && !string.IsNullOrEmpty(rec.first) ? $"처음 낚은 날 {rec.first.Replace('-', '/')}" : "아직 못 낚았어요";
            rowCount.text = caught ? $"{rec.count}마리 낚았어요" : "???";
            sceneNote.text = caught ? e.note : "";
        }
    }
}
