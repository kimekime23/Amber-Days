using System.Collections.Generic;
using System.IO;
using AmberDays.Player;
using AmberDays.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AmberDays.UI
{
    /// <summary>
    /// 이젤 그림판. 나무 이젤 위 캔버스(텍스처 640×504, 화면엔 576×454)에 그리고, 그 텍스처가 그대로 이젤 캔버스(CanvasQuad)에 걸림.
    /// 도구: 나무 팔레트 위 물감 덩어리 12색, 받침대 위 붓 3자루(굵기), 지우개, 되돌리기(25단계), 새 종이, 이젤에 걸기.
    /// 닫으면 painting.png로 저장하고, 그렸을 때만 스탬프 paint + 반짝임 + paintings/에 한 장 모으기(다이어리 그림 서랍).
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class PaintPanel : MonoBehaviour
    {
        public const int W = 640, H = 504;
        static readonly Color32 PaperColor = new Color32(0xf6, 0xec, 0xd8, 0xff);
        static readonly string[] Palette =
        {
            "#2f2a27", "#5c3a2b", "#8e3f25", "#b8572f", "#e9783a", "#d3a148",
            "#f0c02f", "#7d7b43", "#a9ab7c", "#5c7a9a", "#e39d95", "#fdf6ea",
        };
        static readonly int[] Sizes = { 4, 10, 22 };

        public static PaintPanel Instance { get; private set; }
        public static bool IsOpen => Instance != null && Instance.open;

        Texture2D tex;
        Color32[] px;
        readonly List<Color32[]> undo = new List<Color32[]>();
        Color32 color;
        int size = 10;
        bool erase, stroking, dirty, open, texChanged;
        Vector2 last;
        Vector2? lastMid;

        VisualElement overlay, canvasEl, eraseButton;
        readonly List<(VisualElement b, Color32 c)> swatches = new List<(VisualElement, Color32)>();
        readonly List<(VisualElement b, int z)> sizeButtons = new List<(VisualElement, int)>();
        Material easelMat;

        void Awake()
        {
            Instance = this;
            color = Hex(Palette[1]);
            tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { name = "EaselPainting", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            px = new Color32[W * H];
            if (!LoadSaved()) DefaultPainting();
            Upload();
        }

        void Start() => HangOnEasel();

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (tex != null) Destroy(tex);
        }

        static Color32 Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? (Color32)c : new Color32(0, 0, 0, 255);

        // ------------------------------------------------------------ UI

        void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            overlay = UiKit.Overlay("paint");
            root.Add(overlay);

            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            overlay.Add(row);

            // ---- 나무 이젤(다리·받침대는 뒤에 그리고, 캔버스를 올림)
            var easel = new VisualElement { name = "easel", pickingMode = PickingMode.Ignore };
            easel.style.width = EaselW;
            easel.style.height = EaselH;
            easel.generateVisualContent += DrawEaselBack;
            row.Add(easel);

            var wrap = new VisualElement { pickingMode = PickingMode.Ignore };
            wrap.style.position = Position.Absolute;
            wrap.style.left = (EaselW - CanvasW - 16) / 2f;
            wrap.style.top = CanvasTop;
            wrap.style.backgroundColor = (Color)new Color32(0xe2, 0xd3, 0xb8, 0xff); // 캔버스 옆면
            UiKit.Border(wrap, 2f, UiKit.WoodD, 3f);
            wrap.style.paddingLeft = wrap.style.paddingTop = 4;
            wrap.style.paddingRight = 10;
            wrap.style.paddingBottom = 10;
            canvasEl = new VisualElement { name = "canvas", pickingMode = PickingMode.Position };
            canvasEl.style.width = CanvasW;
            canvasEl.style.height = CanvasH;
            canvasEl.style.backgroundImage = Background.FromTexture2D(tex);
            wrap.Add(canvasEl);
            easel.Add(wrap);
            canvasEl.RegisterCallback<PointerDownEvent>(OnDown);
            canvasEl.RegisterCallback<PointerMoveEvent>(OnMove);
            canvasEl.RegisterCallback<PointerUpEvent>(OnUp);
            canvasEl.RegisterCallback<PointerCaptureOutEvent>(_ => EndStroke());

            // 위 집게·받침대 앞판(캔버스 위로 겹침)
            var front = new VisualElement { pickingMode = PickingMode.Ignore };
            front.style.position = Position.Absolute;
            front.style.left = front.style.top = front.style.right = front.style.bottom = 0;
            front.generateVisualContent += DrawEaselFront;
            easel.Add(front);

            // 받침대 위 붓 3자루 = 굵기
            string[] brushNames = { "가는 붓", "중간 붓", "굵은 붓" };
            for (int i = 0; i < Sizes.Length; i++)
            {
                int idx = i, z = Sizes[i];
                var b = new VisualElement { name = "brush" + i, pickingMode = PickingMode.Position, tooltip = brushNames[i] };
                b.style.position = Position.Absolute;
                b.style.width = 230;
                b.style.height = 44;
                b.style.left = 60 + i * 175;
                b.style.top = TrayY - 40;
                b.style.rotate = new Rotate(new[] { -5f, 2f, -2.5f }[i]);
                b.generateVisualContent += ctx => DrawBrush(ctx, idx, z == size, erase ? PaperColor : color);
                b.AddManipulator(new Clickable(() => { size = z; RefreshTools(); }));
                sizeButtons.Add((b, z));
                easel.Add(b);
            }

            // ---- 오른쪽: 나무 팔레트 + 도구
            var side = new VisualElement();
            side.style.marginLeft = 30;
            side.style.alignItems = Align.Center;
            row.Add(side);

            var palette = new VisualElement { name = "palette", pickingMode = PickingMode.Ignore };
            palette.style.width = 380;
            palette.style.height = 290;
            palette.generateVisualContent += DrawPalette;
            side.Add(palette);
            for (int i = 0; i < Palette.Length && i < BlobSpots.Length; i++)
            {
                var c = Hex(Palette[i]);
                int seed = i;
                var b = new VisualElement { pickingMode = PickingMode.Position, tooltip = Palette[i] };
                b.style.position = Position.Absolute;
                b.style.width = b.style.height = 48;
                b.style.left = BlobSpots[i].x - 24;
                b.style.top = BlobSpots[i].y - 24;
                b.generateVisualContent += ctx => DrawBlob(ctx, c, seed, !erase && c.Equals(color));
                b.AddManipulator(new Clickable(() => { color = c; erase = false; RefreshTools(); }));
                swatches.Add((b, c));
                palette.Add(b);
            }

            var tools = new VisualElement();
            tools.style.flexDirection = FlexDirection.Row;
            tools.style.marginTop = 18;
            eraseButton = UiKit.Button("지우개", () => { erase = !erase; RefreshTools(); });
            tools.Add(eraseButton);
            tools.Add(UiKit.Button("되돌리기", Undo));
            tools.Add(UiKit.Button("새 종이", () => { Snapshot(); PaperFill(); Upload(); dirty = true; }));
            side.Add(tools);
            var hang = UiKit.Button("이젤에 걸기", () => Close(true), primary: true, fontSize: 22f);
            hang.style.marginTop = 14;
            hang.style.width = 260;
            side.Add(hang);

            var close = UiKit.CloseButton(() => Close(true));
            close.style.right = -10;
            close.style.top = 0;
            row.Add(close);
            RefreshTools();
        }

        // 이젤 배치(이젤 요소 안 좌표)
        const float EaselW = 680f, EaselH = 790f, CanvasW = 576f, CanvasH = 454f, CanvasTop = 40f, TrayY = 560f;
        // 팔레트 위 물감 자리(380×290 안)
        static readonly Vector2[] BlobSpots =
        {
            new Vector2(72, 98), new Vector2(122, 60), new Vector2(180, 44), new Vector2(240, 48),
            new Vector2(294, 72), new Vector2(332, 114), new Vector2(338, 164), new Vector2(306, 210),
            new Vector2(252, 240), new Vector2(192, 250), new Vector2(160, 190), new Vector2(232, 156),
        };

        void RefreshTools()
        {
            foreach (var (b, _) in swatches) b.MarkDirtyRepaint();
            foreach (var (b, z) in sizeButtons)
            {
                b.style.translate = new Translate(0, z == size ? -14f : 0f);
                b.MarkDirtyRepaint();
            }
            if (eraseButton != null) UiKit.SetPressed(eraseButton, erase);
        }

        // ------------------------------------------------------------ 그리기(이젤·팔레트·물감·붓)

        static readonly Color EaselWood = new Color32(0xb0, 0x76, 0x42, 0xff);
        static readonly Color EaselWoodD = new Color32(0x7a, 0x4a, 0x2e, 0xff);

        /// <summary>원 경로(Arc만 쓰면 원점에서 선이 이어지므로 시작점으로 먼저 옮김).</summary>
        static void Circle(Painter2D p, Vector2 c, float r)
        {
            p.BeginPath();
            p.MoveTo(c + new Vector2(r, 0f));
            p.Arc(c, r, 0, 360);
            p.ClosePath();
        }

        static void WoodLine(Painter2D p, Vector2 a, Vector2 b, float w, Color c)
        {
            p.lineCap = LineCap.Round;
            p.BeginPath(); p.MoveTo(a); p.LineTo(b);
            p.strokeColor = UiKit.WoodD; p.lineWidth = w + 5f; p.Stroke();
            p.BeginPath(); p.MoveTo(a); p.LineTo(b);
            p.strokeColor = c; p.lineWidth = w; p.Stroke();
        }

        static void WoodRect(Painter2D p, float x0, float y0, float x1, float y1, Color c, float r = 4f)
        {
            p.BeginPath();
            p.MoveTo(new Vector2(x0 + r, y0)); p.LineTo(new Vector2(x1 - r, y0)); p.ArcTo(new Vector2(x1, y0), new Vector2(x1, y0 + r), r);
            p.LineTo(new Vector2(x1, y1 - r)); p.ArcTo(new Vector2(x1, y1), new Vector2(x1 - r, y1), r);
            p.LineTo(new Vector2(x0 + r, y1)); p.ArcTo(new Vector2(x0, y1), new Vector2(x0, y1 - r), r);
            p.LineTo(new Vector2(x0, y0 + r)); p.ArcTo(new Vector2(x0, y0), new Vector2(x0 + r, y0), r);
            p.ClosePath();
            p.fillColor = c; p.Fill();
            p.strokeColor = UiKit.WoodD; p.lineWidth = 2.5f; p.Stroke();
        }

        static void DrawEaselBack(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D;
            float cx = EaselW / 2f;
            WoodLine(p, new Vector2(cx, 4), new Vector2(cx, EaselH - 30), 16f, EaselWoodD);           // 뒷다리
            WoodLine(p, new Vector2(cx - 90, 8), new Vector2(70, EaselH - 6), 20f, EaselWood);         // 앞 왼다리
            WoodLine(p, new Vector2(cx + 90, 8), new Vector2(EaselW - 70, EaselH - 6), 20f, EaselWood); // 앞 오른다리
            WoodLine(p, new Vector2(118, EaselH - 110), new Vector2(EaselW - 118, EaselH - 110), 12f, EaselWood); // 아래 가로대
        }

        static void DrawEaselFront(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D;
            float cx = EaselW / 2f;
            // 위 집게
            WoodRect(p, cx - 58, CanvasTop - 30, cx + 58, CanvasTop + 10, EaselWood, 6f);
            Circle(p, new Vector2(cx, CanvasTop - 10), 6f);
            p.fillColor = new Color32(0xc7, 0x9b, 0x55, 0xff); p.Fill();
            p.strokeColor = UiKit.WoodD; p.lineWidth = 2f; p.Stroke();
            // 받침대(앞판 + 위 턱)
            WoodRect(p, 30, TrayY, EaselW - 30, TrayY + 26, EaselWood, 5f);
            WoodRect(p, 30, TrayY - 8, EaselW - 30, TrayY + 2, EaselWoodD, 3f);
        }

        static void DrawPalette(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D;
            Vector2 V(float x, float y) => new Vector2(x, y);
            void Shape(float dy)
            {
                p.BeginPath();
                p.MoveTo(V(28, 150 + dy));
                p.BezierCurveTo(V(20, 60 + dy), V(110, 12 + dy), V(200, 14 + dy));
                p.BezierCurveTo(V(300, 16 + dy), V(372, 70 + dy), V(370, 150 + dy));
                p.BezierCurveTo(V(368, 230 + dy), V(300, 282 + dy), V(210, 280 + dy));
                p.BezierCurveTo(V(140, 278 + dy), V(90, 262 + dy), V(70, 238 + dy));
                p.BezierCurveTo(V(52, 222 + dy), V(64, 196 + dy), V(44, 180 + dy));
                p.BezierCurveTo(V(32, 170 + dy), V(28, 162 + dy), V(28, 150 + dy));
                p.ClosePath();
            }
            // 두께(아래로 한 번 더)
            Shape(8f);
            p.fillColor = EaselWoodD; p.Fill();
            p.strokeColor = UiKit.WoodD; p.lineWidth = 3f; p.Stroke();
            Shape(0f);
            p.fillColor = new Color32(0xd6, 0xa4, 0x6c, 0xff); p.Fill();
            p.strokeColor = UiKit.WoodD; p.lineWidth = 3f; p.Stroke();
            // 나뭇결
            p.strokeColor = new Color(0.55f, 0.33f, 0.17f, 0.28f);
            p.lineWidth = 1.5f;
            foreach (var (y, k) in new[] { (70f, 0.8f), (120f, 1f), (175f, 0.9f), (225f, 0.7f) })
            {
                p.BeginPath();
                p.MoveTo(V(200 - 140 * k, y));
                p.BezierCurveTo(V(200 - 60 * k, y - 14), V(200 + 60 * k, y + 12), V(200 + 150 * k, y - 4));
                p.Stroke();
            }
            // 엄지 구멍
            Circle(p, V(98, 208), 22f);
            p.fillColor = new Color(0.12f, 0.07f, 0.04f, 0.6f); p.Fill();
            p.strokeColor = UiKit.WoodD; p.lineWidth = 3f; p.Stroke();
        }

        /// <summary>물감 덩어리: 울퉁불퉁한 원 + 짙은 테 + 반짝임. 고르면 크고 하얀 테.</summary>
        static void DrawBlob(MeshGenerationContext ctx, Color32 c, int seed, bool on)
        {
            var p = ctx.painter2D;
            var r = ctx.visualElement.layout;
            var center = new Vector2(r.width / 2f, r.height / 2f);
            float rad = on ? 20f : 15f;
            var rng = new System.Random(seed * 7919 + 3);
            const int n = 9;
            var pts = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                float a = (i / (float)n) * Mathf.PI * 2f, rr = rad * (0.82f + 0.3f * (float)rng.NextDouble());
                pts[i] = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rr;
            }
            p.BeginPath();
            var m0 = (pts[n - 1] + pts[0]) * 0.5f;
            p.MoveTo(m0);
            for (int i = 0; i < n; i++)
            {
                var m = (pts[i] + pts[(i + 1) % n]) * 0.5f;
                p.QuadraticCurveTo(pts[i], m);
            }
            // ClosePath는 쓰지 않음(곡선이 이미 시작점으로 돌아오고, 닫으면 요소 모서리로 선이 튐)
            Color cc = c;
            p.fillColor = cc;
            p.Fill();
            p.strokeColor = on ? Color.white : Color.Lerp(cc, Color.black, 0.45f);
            p.lineWidth = on ? 3.5f : 2f;
            p.Stroke();
            Circle(p, center + new Vector2(-rad * 0.35f, -rad * 0.35f), rad * 0.22f);
            p.fillColor = new Color(1f, 1f, 1f, 0.5f);
            p.Fill();
        }

        /// <summary>붓(가로, 붓끝 오른쪽). 붓끝은 지금 물감 색, 굵기마다 털이 두꺼움.</summary>
        static void DrawBrush(MeshGenerationContext ctx, int idx, bool on, Color32 tip)
        {
            var p = ctx.painter2D;
            float cy = 22f;
            float bw = new[] { 8f, 13f, 20f }[idx];
            var handle = new Color[] { new Color32(0x7d, 0x4a, 0x2a, 0xff), new Color32(0xb8, 0x57, 0x2f, 0xff), new Color32(0x5c, 0x7a, 0x9a, 0xff) }[idx];
            p.lineCap = LineCap.Round;
            // 손잡이
            p.BeginPath(); p.MoveTo(new Vector2(10, cy)); p.LineTo(new Vector2(140, cy));
            p.strokeColor = UiKit.WoodD; p.lineWidth = 11f; p.Stroke();
            p.BeginPath(); p.MoveTo(new Vector2(10, cy)); p.LineTo(new Vector2(140, cy));
            p.strokeColor = handle; p.lineWidth = 7f; p.Stroke();
            // 쇠테
            p.BeginPath();
            p.MoveTo(new Vector2(138, cy - bw / 2f - 1)); p.LineTo(new Vector2(170, cy - bw / 2f - 1));
            p.LineTo(new Vector2(170, cy + bw / 2f + 1)); p.LineTo(new Vector2(138, cy + bw / 2f + 1)); p.ClosePath();
            p.fillColor = new Color32(0xc9, 0xc4, 0xbb, 0xff); p.Fill();
            p.strokeColor = UiKit.WoodD; p.lineWidth = 2f; p.Stroke();
            // 붓털
            p.BeginPath();
            p.MoveTo(new Vector2(170, cy - bw / 2f));
            p.BezierCurveTo(new Vector2(196, cy - bw * 0.62f), new Vector2(214, cy - 2), new Vector2(226, cy));
            p.BezierCurveTo(new Vector2(214, cy + 2), new Vector2(196, cy + bw * 0.62f), new Vector2(170, cy + bw / 2f));
            p.ClosePath();
            Color t = tip;
            p.fillColor = t; p.Fill();
            p.strokeColor = UiKit.WoodD; p.lineWidth = 2f; p.Stroke();
            if (on)
            {
                // 고른 붓: 손잡이 아래 작은 주황 표시
                Circle(p, new Vector2(24, cy), 4f);
                p.fillColor = UiKit.TagOrange; p.Fill();
            }
        }

        // ------------------------------------------------------------ 열기·닫기

        public void Open()
        {
            undo.Clear();
            dirty = false;
            overlay.style.display = DisplayStyle.Flex;
            open = true;
            PlayerController.InputBlocked = true;
        }

        public void Close(bool save)
        {
            if (!open) return;
            EndStroke();
            if (save) Save();
            overlay.style.display = DisplayStyle.None;
            open = false;
            PlayerController.InputBlocked = false;
            var p = PlayerController.Instance;
            if (p != null && p.Painting)
            {
                p.Painting = false;
                if (dirty)
                {
                    p.Happy(1.6f);
                    SaveService.LogEvent("paint");
                    var q = CanvasQuad();
                    if (q != null) Vfx.Sparkle(q.transform.position + q.transform.forward * -0.12f);
                }
            }
        }

        void Update()
        {
            if (texChanged)
            {
                texChanged = false;
                tex.SetPixels32(px);
                tex.Apply(false);
                canvasEl?.MarkDirtyRepaint();
            }
            if (!open) return;
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.escapeKey.wasPressedThisFrame) Close(true);
            else if ((kb.ctrlKey.isPressed || kb.leftCommandKey.isPressed) && kb.zKey.wasPressedThisFrame) Undo();
        }

        // ------------------------------------------------------------ 붓

        Vector2 ToPixel(Vector2 local)
        {
            var r = canvasEl.contentRect;
            return new Vector2(local.x / Mathf.Max(1f, r.width) * W, (1f - local.y / Mathf.Max(1f, r.height)) * H);
        }

        void OnDown(PointerDownEvent e)
        {
            if (e.button != 0) return;
            canvasEl.CapturePointer(e.pointerId);
            Snapshot();
            stroking = true;
            last = ToPixel(e.localPosition);
            lastMid = null;
            Dab(last);
            e.StopPropagation();
        }

        void OnMove(PointerMoveEvent e)
        {
            if (!stroking || !canvasEl.HasPointerCapture(e.pointerId)) return;
            var p = ToPixel(e.localPosition);
            // 프로토타입처럼 중간점을 잇는 2차 곡선으로 부드럽게
            var mid = (last + p) * 0.5f;
            var from = lastMid ?? last;
            const int steps = 8;
            var prev = from;
            for (int i = 1; i <= steps; i++)
            {
                float t = i / (float)steps;
                var q = (1 - t) * (1 - t) * from + 2 * (1 - t) * t * last + t * t * mid;
                Line(prev, q);
                prev = q;
            }
            lastMid = mid;
            last = p;
        }

        void OnUp(PointerUpEvent e)
        {
            if (canvasEl.HasPointerCapture(e.pointerId))
            {
                if (stroking) Line(lastMid ?? last, last);
                canvasEl.ReleasePointer(e.pointerId);
            }
            EndStroke();
        }

        void EndStroke() => stroking = false;

        float Radius => (erase ? size * 2f : size) * 0.5f;
        Color32 Ink => erase ? PaperColor : color;

        void Line(Vector2 a, Vector2 b)
        {
            float step = Mathf.Max(1f, Radius * 0.35f);
            int n = Mathf.CeilToInt(Vector2.Distance(a, b) / step);
            for (int i = 1; i <= n; i++) Dab(Vector2.Lerp(a, b, i / (float)n));
            if (n == 0) Dab(b);
        }

        /// <summary>둥근 붓 자국 하나(가장자리 1px 부드럽게).</summary>
        void Dab(Vector2 c)
        {
            float r = Radius;
            var ink = Ink;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(c.x - r - 1)), x1 = Mathf.Min(W - 1, Mathf.CeilToInt(c.x + r + 1));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(c.y - r - 1)), y1 = Mathf.Min(H - 1, Mathf.CeilToInt(c.y + r + 1));
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), c);
                    float a = Mathf.Clamp01(r + 0.5f - d);
                    if (a <= 0f) continue;
                    int i = y * W + x;
                    px[i] = a >= 1f ? ink : Color32.Lerp(px[i], ink, a);
                }
            dirty = true;
            texChanged = true;
        }

        void Snapshot()
        {
            undo.Add((Color32[])px.Clone());
            if (undo.Count > 25) undo.RemoveAt(0);
        }

        void Undo()
        {
            if (undo.Count == 0) return;
            px = undo[undo.Count - 1];
            undo.RemoveAt(undo.Count - 1);
            texChanged = true;
        }

        void Upload() => texChanged = true;

        // ------------------------------------------------------------ 종이·기본 그림

        void PaperFill()
        {
            for (int i = 0; i < px.Length; i++) px[i] = PaperColor;
            var rng = new System.Random(5);
            var fleck = new Color32(120, 90, 60, 255);
            for (int k = 0; k < 900; k++)
            {
                int x = rng.Next(W - 2), y = rng.Next(H - 2);
                float a = (float)rng.NextDouble() * 0.05f;
                for (int dy = 0; dy < 2; dy++)
                    for (int dx = 0; dx < 2; dx++)
                    {
                        int i = (y + dy) * W + x + dx;
                        px[i] = Color32.Lerp(px[i], fleck, a);
                    }
            }
        }

        /// <summary>처음 이젤에 걸린 그림: 언덕 위 작은 오두막과 해.</summary>
        void DefaultPainting()
        {
            PaperFill();
            void Rect(int x0, int y0, int x1, int y1, string h)
            {
                var c = Hex(h);
                for (int y = Mathf.Max(0, y0); y < Mathf.Min(H, y1); y++)
                    for (int x = Mathf.Max(0, x0); x < Mathf.Min(W, x1); x++) px[y * W + x] = c;
            }
            void Disc(float cx, float cy, float r, string h)
            {
                var c = Hex(h);
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                        if ((x - cx) * (x - cx) + (y - cy) * (y - cy) < r * r) px[y * W + x] = c;
            }
            // 아래가 y=0(텍스처 좌표)
            Disc(320, -520, 700, "#a9ab7c");          // 언덕
            Disc(500, 400, 44, "#f0c02f");            // 해
            Rect(210, 150, 400, 290, "#b8572f");      // 벽
            for (int y = 290; y < 380; y++)           // 지붕
            {
                float k = (y - 290) / 90f;
                Rect(Mathf.RoundToInt(190 + k * 115), y, Mathf.RoundToInt(420 - k * 115), y + 1, "#5c3a2b");
            }
            Rect(285, 150, 330, 230, "#2f2a27");      // 문
            Rect(345, 205, 385, 245, "#f6d58a");      // 창
            Rect(230, 205, 268, 245, "#f6d58a");
            Rect(355, 330, 375, 390, "#5c3a2b");      // 굴뚝
            Disc(120, 200, 50, "#7d7b43");            // 나무
            Rect(114, 120, 126, 170, "#5c3a2b");
        }

        bool LoadSaved()
        {
            try
            {
                if (!File.Exists(SaveService.PaintingPath)) return false;
                var tmp = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                bool ok = tmp.LoadImage(File.ReadAllBytes(SaveService.PaintingPath)) && tmp.width == W && tmp.height == H;
                if (ok) px = tmp.GetPixels32();
                Destroy(tmp);
                return ok;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[AmberDays] 그림 읽기 실패: {e.Message}");
                return false;
            }
        }

        void Save()
        {
            try
            {
                tex.SetPixels32(px);
                tex.Apply(false);
                var png = tex.EncodeToPNG();
                File.WriteAllBytes(SaveService.PaintingPath, png);
                // 그린 그림은 다이어리 그림 서랍에도 한 장씩 모아 둠
                if (dirty) File.WriteAllBytes(Path.Combine(SaveService.PaintingsDir, SaveService.NewImageName("painting")), png);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[AmberDays] 그림 저장 실패: {e.Message}");
            }
        }

        // ------------------------------------------------------------ 이젤 캔버스

        static Renderer CanvasQuad()
        {
            var easel = FurnitureRegistry.Get("easel");
            if (easel == null) return null;
            foreach (var r in easel.GetComponentsInChildren<Renderer>(true))
                if (r.name == "CanvasQuad") return r;
            return null;
        }

        void HangOnEasel()
        {
            var r = CanvasQuad();
            if (r == null) return;
            easelMat = r.material; // 인스턴스(공유 PH_canvas 머티리얼은 그대로)
            easelMat.SetTexture("_BaseMap", tex);
            easelMat.SetColor("_BaseColor", Color.white);
        }
    }
}
