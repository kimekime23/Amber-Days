using AmberDays.Interaction;
using AmberDays.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AmberDays.UI
{
    /// <summary>
    /// 물고기 도감(호숫가 전용). 오른쪽 위 하얀 "도감" 아이콘으로 열고, 모눈 크라프트 판 위에 4종 카드(못 잡은 건 그림자 + ???).
    /// HudView가 낚시 지점이 있는 씬에서만 붙여 줌. 낚시하는 동안엔 안 열림.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class FishDexPanel : MonoBehaviour
    {
        public static FishDexPanel Instance { get; private set; }
        public static bool IsOpen => Instance != null && Instance.open;

        VisualElement button, overlay, grid;
        Label summary;
        bool placed, open;

        void OnEnable()
        {
            Instance = this;
            var root = GetComponent<UIDocument>().rootVisualElement;
            button = HudIcons.Button("bDex", "도감", "물고기 도감", Toggle, out _, ("icoDex", HudIcons.Fish));

            overlay = UiKit.Overlay("fishdex");
            overlay.RegisterCallback<PointerDownEvent>(e => { if (e.target == overlay) Close(); });
            root.Add(overlay);

            var board = new VisualElement { name = "dexBoard", pickingMode = PickingMode.Position };
            board.style.width = 780;
            board.style.backgroundColor = UiKit.Kraft;
            UiKit.Border(board, 2f, UiKit.KraftEdge, 8f, 5f);
            UiKit.Pad(board, 28f, 20f);
            board.style.paddingTop = 26;
            board.style.rotate = new Rotate(-1f);
            board.generateVisualContent += Grid;
            overlay.Add(board);

            var clip = new VisualElement { pickingMode = PickingMode.Ignore };
            clip.style.position = Position.Absolute;
            clip.style.left = 36;
            clip.style.top = -22;
            clip.style.width = 24;
            clip.style.height = 57;
            clip.style.rotate = new Rotate(-6f);
            clip.generateVisualContent += DiaryPanel.DrawClip;
            board.Add(clip);

            var head = new VisualElement();
            head.style.flexDirection = FlexDirection.Row;
            head.style.alignItems = Align.FlexEnd;
            head.style.marginLeft = 40;
            var title = UiKit.Text("물고기 도감", 38f, UiKit.TagOrange, true);
            title.style.unityTextOutlineColor = UiKit.WoodD;
            title.style.unityTextOutlineWidth = 0.28f;
            title.style.rotate = new Rotate(-2f);
            head.Add(title);
            summary = UiKit.Text("", 16f, UiKit.Muted);
            summary.style.marginLeft = 14;
            summary.style.marginBottom = 6;
            head.Add(summary);
            board.Add(head);

            grid = new VisualElement();
            grid.style.flexDirection = FlexDirection.Row;
            grid.style.flexWrap = Wrap.Wrap;
            grid.style.justifyContent = Justify.SpaceBetween;
            grid.style.marginTop = 14;
            board.Add(grid);

            var hint = UiKit.Text("부두 끝에서 E로 낚싯대를 던져요 · 입질이 오면 초록칸에 맞춰 E", 13f, UiKit.Muted);
            hint.style.unityTextAlign = TextAnchor.MiddleCenter;
            hint.style.marginTop = 6;
            board.Add(hint);

            board.Add(UiKit.CloseButton(Close));
            placed = false;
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
            for (int i = 0; i < FishBook.All.Length; i++)
            {
                var e = FishBook.All[i];
                bool caught = recs.TryGetValue(e.name, out var rec);
                var c = new VisualElement { name = "dex_" + e.name };
                c.style.width = 350;
                c.style.marginBottom = 14;
                c.style.backgroundColor = caught ? UiKit.Paper : new Color(0.98f, 0.95f, 0.9f, 0.6f);
                UiKit.Border(c, 1.5f, UiKit.KraftEdge, 5f, 3f);
                UiKit.Pad(c, 14f, 8f);
                c.style.rotate = new Rotate(new[] { -1.2f, 0.8f, 1f, -0.7f }[i % 4]);

                var row = new VisualElement();
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.FlexEnd;
                row.Add(UiKit.Text($"No.{i + 1:00}", 12f, UiKit.Muted));
                var nm = UiKit.Text(caught ? e.name : "???", 22f, caught ? UiKit.TagOrange : UiKit.Muted, true);
                nm.style.marginLeft = 8;
                if (caught) { nm.style.unityTextOutlineColor = UiKit.WoodD; nm.style.unityTextOutlineWidth = 0.2f; }
                row.Add(nm);
                c.Add(row);

                var art = FishArt.Make(e.color, e.striped, !caught, 210, 92);
                art.style.alignSelf = Align.Center;
                c.Add(art);

                string line = caught
                    ? $"{rec.count}마리 · 최대 {rec.maxCm:0} cm" + (string.IsNullOrEmpty(rec.first) ? "" : $" · 처음 {rec.first.Replace('-', '/')}")
                    : $"아직 못 낚았어요 · {e.sizeCm.x:0}~{e.sizeCm.y:0} cm";
                var l = UiKit.Text(line, 14f, caught ? UiKit.Cocoa : UiKit.Muted);
                l.style.unityTextAlign = TextAnchor.MiddleCenter;
                c.Add(l);
                if (caught)
                {
                    var note = UiKit.Text(e.note, 13f, UiKit.Muted);
                    note.style.unityTextAlign = TextAnchor.MiddleCenter;
                    c.Add(note);
                }
                grid.Add(c);
            }
        }

        static void Grid(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D;
            var r = ctx.visualElement.layout;
            p.strokeColor = new Color(0.62f, 0.45f, 0.26f, 0.16f);
            p.lineWidth = 1f;
            for (float x = 22f; x < r.width; x += 22f) { p.BeginPath(); p.MoveTo(new Vector2(x, 0)); p.LineTo(new Vector2(x, r.height)); p.Stroke(); }
            for (float y = 22f; y < r.height; y += 22f) { p.BeginPath(); p.MoveTo(new Vector2(0, y)); p.LineTo(new Vector2(r.width, y)); p.Stroke(); }
        }
    }
}
