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
    /// - 왼쪽: 제목 띠 + 수집 칸(FishBook 어종 수만큼, 지금 4종). 낚은 물고기는 게임의 물고기 그림(FishArt), 못 낚은 건 실루엣 + ?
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
            placed = false;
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
                    var art = FishArt.Make(e.color, e.striped, false, 128f, 60f);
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

        void ShowDetail(System.Collections.Generic.Dictionary<string, SaveService.FishRecord> recs)
        {
            var e = FishBook.All[Mathf.Clamp(selected, 0, FishBook.All.Length - 1)];
            bool caught = recs.TryGetValue(e.name, out var rec);
            sceneName.text = caught ? $"No.{selected + 1:00}  {e.name}" : $"No.{selected + 1:00}  ???";

            sceneFishHolder.Clear();
            if (caught)
            {
                sceneFish = FishArt.Make(e.color, e.striped, false, 230f, 110f);
            }
            else
            {
                sceneFish = new VisualElement();
                DiaryArt.Fit(sceneFish, "FishCodex/fish_unknown", 210f);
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
