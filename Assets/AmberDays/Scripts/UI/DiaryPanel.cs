using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AmberDays.Interaction;
using AmberDays.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AmberDays.UI
{
    /// <summary>
    /// 다이어리(프로토타입 #diary). 펼친 공책 두 쪽:
    /// - 왼쪽: ‹ 날짜 ›, 오늘의 기분 5종, 날씨 4종, 오늘 한 일(스탬프), 지난 기록(최근 8일)
    /// - 오른쪽: 일기 글(쓰는 동안 0.4초 뒤 자동 저장)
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
        };

        VisualElement overlay, moodRow, weatherRow, stampList, pastRow, nextButton;
        Label dateLabel, savedLabel;
        TextField text;
        bool open;
        string cur;
        float saveAt = -1f;

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            overlay = UiKit.Overlay("diary");
            var frame = UiKit.WoodWindow("다이어리", 1040f, 640f, out var body, Close);
            overlay.Add(frame);
            // 덮개 바깥을 누르면 닫힘
            overlay.RegisterCallback<PointerDownEvent>(e => { if (e.target == overlay) Close(); });
            root.Add(overlay);

            body.style.flexDirection = FlexDirection.Row;
            var left = Page(true);
            var right = Page(false);
            body.Add(left);
            // 가운데 공책 고리
            var rings = new VisualElement();
            rings.style.width = 26;
            rings.style.backgroundColor = UiKit.PaperLine;
            rings.style.justifyContent = Justify.SpaceAround;
            rings.style.alignItems = Align.Center;
            for (int i = 0; i < 9; i++)
            {
                var r = new VisualElement();
                r.style.width = 18;
                r.style.height = 10;
                r.style.backgroundColor = UiKit.Wood;
                UiKit.Border(r, 2f, UiKit.WoodD, 5f);
                rings.Add(r);
            }
            body.Add(rings);
            body.Add(right);

            // 왼쪽 쪽: 날짜
            var nav = new VisualElement();
            nav.style.flexDirection = FlexDirection.Row;
            nav.style.alignItems = Align.Center;
            nav.style.justifyContent = Justify.SpaceBetween;
            nav.Add(UiKit.Button("‹", () => Shift(-1), fontSize: 22f));
            dateLabel = UiKit.Text("", 22f, UiKit.Cocoa);
            dateLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            dateLabel.style.flexGrow = 1;
            nav.Add(dateLabel);
            nextButton = UiKit.Button("›", () => Shift(1), fontSize: 22f);
            nav.Add(nextButton);
            left.Add(nav);

            left.Add(UiKit.Caption("오늘의 기분"));
            moodRow = Row();
            left.Add(moodRow);
            left.Add(UiKit.Caption("날씨"));
            weatherRow = Row();
            left.Add(weatherRow);
            left.Add(UiKit.Caption("오늘 한 일"));
            stampList = Row();
            stampList.style.flexWrap = Wrap.Wrap;
            left.Add(stampList);
            left.Add(UiKit.Caption("지난 기록"));
            pastRow = Row();
            pastRow.style.flexWrap = Wrap.Wrap;
            left.Add(pastRow);

            // 오른쪽 쪽: 글
            text = new TextField { multiline = true };
            text.style.flexGrow = 1;
            text.style.whiteSpace = WhiteSpace.Normal;
            text.textEdition.placeholder = "오늘은 어떤 하루였나요?";
            text.RegisterValueChangedCallback(_ =>
            {
                saveAt = Time.unscaledTime + 0.4f;
                savedLabel.text = "쓰는 중…";
            });
            right.Add(text);
            // TextField 안쪽 입력 칸을 공책 줄처럼(투명 바탕, 손글씨 크기)
            text.RegisterCallback<GeometryChangedEvent>(_ => StyleInput());
            savedLabel = UiKit.Text("", 14f, UiKit.Muted);
            savedLabel.style.unityTextAlign = TextAnchor.MiddleRight;
            savedLabel.style.marginTop = 4;
            right.Add(savedLabel);
        }

        static VisualElement Page(bool left)
        {
            var p = new VisualElement();
            p.style.flexGrow = 1;
            p.style.flexBasis = 0;
            UiKit.Pad(p, 22f, 16f);
            if (!left) p.style.backgroundColor = (Color)new Color32(0xfb, 0xf1, 0xe0, 0xff);
            return p;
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
            input.style.fontSize = 21;
            input.style.color = UiKit.Cocoa;
            input.style.unityTextAlign = TextAnchor.UpperLeft;
            input.style.whiteSpace = WhiteSpace.Normal;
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
            dateLabel.text = Format(cur) + (cur == today ? " · 오늘" : "");
            UiKit.SetEnabled(nextButton, string.CompareOrdinal(cur, today) < 0);

            moodRow.Clear();
            foreach (var (id, label, faceColor) in Moods)
            {
                var chip = Chip(label, ctx => DrawFace(ctx, id, faceColor), en.mood == id);
                var pick = id;
                chip.AddManipulator(new Clickable(() => { Edit(e => e.mood = e.mood == pick ? null : pick); Render(); }));
                moodRow.Add(chip);
            }
            weatherRow.Clear();
            foreach (var (id, label) in Weathers)
            {
                var chip = Chip(label, ctx => DrawWeather(ctx, id), en.weather == id);
                var pick = id;
                chip.AddManipulator(new Clickable(() => { Edit(e => e.weather = e.weather == pick ? null : pick); Render(); }));
                weatherRow.Add(chip);
            }

            stampList.Clear();
            var ev = en.ev ?? new Dictionary<string, int>();
            var shown = Stamps.Where(s => ev.TryGetValue(s.key, out var n) && n > 0).ToList();
            if (shown.Count == 0)
            {
                var none = UiKit.Text("아직 기록된 일이 없어요. 집 안을 돌아다녀 보세요.", 15f, UiKit.Muted);
                stampList.Add(none);
            }
            float[] tilt = { -2f, 1.5f, -1f, 2f };
            for (int i = 0; i < shown.Count; i++)
            {
                var (key, msg) = shown[i];
                int n = ev[key];
                var tag = new VisualElement();
                tag.style.backgroundColor = (Color)new Color32(0xff, 0xf3, 0xd6, 0xff);
                UiKit.Border(tag, 2f, UiKit.Ribbon, 8f);
                UiKit.Pad(tag, 10f, 3f);
                tag.style.marginRight = 6;
                tag.style.marginBottom = 6;
                tag.style.rotate = new Rotate(tilt[i % 4]);
                tag.Add(UiKit.Text(msg + (n > 1 ? $" ×{n}" : ""), 15f, UiKit.Ribbon));
                stampList.Add(tag);
            }

            pastRow.Clear();
            var past = all.Where(kv => kv.Key != cur && (!string.IsNullOrEmpty(kv.Value?.text) || !string.IsNullOrEmpty(kv.Value?.mood)))
                .Select(kv => kv.Key).OrderByDescending(k => k, StringComparer.Ordinal).Take(8).ToList();
            if (past.Count == 0) pastRow.Add(UiKit.Text("아직 지난 기록이 없어요.", 15f, UiKit.Muted));
            foreach (var k in past)
            {
                var key = k;
                pastRow.Add(UiKit.Button(Format(k, false), () => { FlushText(); cur = key; Render(); }, fontSize: 15f));
            }

            text.SetValueWithoutNotify(en.text ?? "");
        }

        // ------------------------------------------------------------ 칩(기분·날씨)

        static VisualElement Chip(string label, Action<MeshGenerationContext> draw, bool pressed)
        {
            var b = new VisualElement { pickingMode = PickingMode.Position };
            b.style.alignItems = Align.Center;
            b.style.marginRight = 6;
            b.style.width = 90;
            UiKit.Pad(b, 4f, 5f);
            UiKit.Border(b, 2.5f, UiKit.WoodD, 14f, 4f);
            UiKit.SetPressed(b, pressed);
            var icon = new VisualElement { pickingMode = PickingMode.Ignore };
            icon.style.width = icon.style.height = 34;
            icon.generateVisualContent += draw;
            b.Add(icon);
            var l = UiKit.Text(label, 14f, UiKit.Cocoa);
            l.pickingMode = PickingMode.Ignore;
            l.style.unityTextAlign = TextAnchor.MiddleCenter;
            l.style.whiteSpace = WhiteSpace.NoWrap;
            b.Add(l);
            return b;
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
