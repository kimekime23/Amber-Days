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
    /// 이젤 그림판(프로토타입 #paint). 640×504 종이에 붓으로 그리고, 그 텍스처가 그대로 이젤 캔버스(CanvasQuad)에 걸림.
    /// 도구: 물감 12색, 굵기 3단계, 지우개, 되돌리기(25단계), 새 종이, 이젤에 걸기.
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
            var frame = UiKit.WoodWindow("이젤", 1000f, 600f, out var body, () => Close(true));
            overlay.Add(frame);
            root.Add(overlay);

            body.style.flexDirection = FlexDirection.Row;
            UiKit.Pad(body, 18f, 18f);

            // 캔버스(원목 액자 안)
            var wrap = new VisualElement();
            wrap.style.backgroundColor = UiKit.Wood;
            UiKit.Border(wrap, 3f, UiKit.WoodD, 10f);
            UiKit.Pad(wrap, 8f, 8f);
            wrap.style.alignSelf = Align.Center;
            canvasEl = new VisualElement { name = "canvas", pickingMode = PickingMode.Position };
            canvasEl.style.width = 640;
            canvasEl.style.height = 504;
            canvasEl.style.backgroundImage = Background.FromTexture2D(tex);
            wrap.Add(canvasEl);
            body.Add(wrap);
            canvasEl.RegisterCallback<PointerDownEvent>(OnDown);
            canvasEl.RegisterCallback<PointerMoveEvent>(OnMove);
            canvasEl.RegisterCallback<PointerUpEvent>(OnUp);
            canvasEl.RegisterCallback<PointerCaptureOutEvent>(_ => EndStroke());

            // 도구
            var tools = new VisualElement();
            tools.style.flexGrow = 1;
            tools.style.marginLeft = 18;
            body.Add(tools);
            tools.Add(UiKit.Caption("물감"));
            var sw = new VisualElement();
            sw.style.flexDirection = FlexDirection.Row;
            sw.style.flexWrap = Wrap.Wrap;
            foreach (var h in Palette)
            {
                var c = Hex(h);
                var b = new VisualElement { pickingMode = PickingMode.Position, tooltip = h };
                b.style.width = b.style.height = 44;
                b.style.marginRight = b.style.marginBottom = 7;
                b.style.backgroundColor = (Color)c;
                UiKit.Border(b, 3f, UiKit.WoodD, 22f);
                b.AddManipulator(new Clickable(() => { color = c; erase = false; RefreshTools(); }));
                swatches.Add((b, c));
                sw.Add(b);
            }
            tools.Add(sw);

            tools.Add(UiKit.Caption("굵기"));
            var sizes = new VisualElement();
            sizes.style.flexDirection = FlexDirection.Row;
            foreach (var z in Sizes)
            {
                var b = new VisualElement { pickingMode = PickingMode.Position };
                b.style.width = b.style.height = 50;
                b.style.marginRight = 8;
                b.style.alignItems = Align.Center;
                b.style.justifyContent = Justify.Center;
                UiKit.PaperTag(b);
                var dot = new VisualElement { pickingMode = PickingMode.Ignore };
                float d = Mathf.Max(6f, z * 0.9f);
                dot.style.width = dot.style.height = d;
                dot.style.backgroundColor = UiKit.Cocoa;
                UiKit.Radius(dot, d * 0.5f);
                b.Add(dot);
                int zz = z;
                b.AddManipulator(new Clickable(() => { size = zz; RefreshTools(); }));
                sizeButtons.Add((b, z));
                sizes.Add(b);
            }
            tools.Add(sizes);

            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.marginTop = 14;
            eraseButton = UiKit.Button("지우개", () => { erase = !erase; RefreshTools(); });
            row.Add(eraseButton);
            row.Add(UiKit.Button("되돌리기", Undo));
            tools.Add(row);
            tools.Add(UiKit.Button("새 종이", () => { Snapshot(); PaperFill(); Upload(); dirty = true; }));
            var spacer = new VisualElement();
            spacer.style.flexGrow = 1;
            tools.Add(spacer);
            tools.Add(UiKit.Button("이젤에 걸기", () => Close(true), primary: true, fontSize: 20f));
            RefreshTools();
        }

        void RefreshTools()
        {
            foreach (var (b, c) in swatches)
            {
                bool on = !erase && c.Equals(color);
                var bc = on ? UiKit.Amber : UiKit.WoodD;
                b.style.borderTopColor = b.style.borderLeftColor = b.style.borderRightColor = b.style.borderBottomColor = bc;
                b.style.borderTopWidth = b.style.borderLeftWidth = b.style.borderRightWidth = b.style.borderBottomWidth = on ? 5f : 3f;
            }
            foreach (var (b, z) in sizeButtons) UiKit.SetPressed(b, z == size);
            if (eraseButton != null) UiKit.SetPressed(eraseButton, erase);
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
