using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace AmberDays.UI
{
    /// <summary>
    /// 신규 UI 스타일(시험 적용). 시트에서 분리한 PNG(Resources/UI/Common)를 9-slice로 써서 버튼·알림·패널을 만듦.
    /// 글자는 모두 Unity 텍스트. 기존 스타일 코드는 그대로 두고 On이 꺼지면 예전 모양으로 돌아감(디버그 창 "UI 스타일" 버튼).
    /// 적용 범위: 오른쪽 위 HUD 아이콘, 하단 상호작용 안내, 알림(토스트), 가구 배치 바, 낚시 결과 팝업,
    /// 다이어리·물고기 도감(수채화 책 틀 JournalBook, Resources/UI/Journal).
    /// </summary>
    public static class NewUi
    {
        const string Pref = "AmberDays.NewUiStyle";

        /// <summary>신규 스타일 사용 여부(기본 켬, PlayerPrefs). 바꾸면 다음 Play부터 반영.</summary>
        public static bool On
        {
            get => PlayerPrefs.GetInt(Pref, 1) == 1;
            set { PlayerPrefs.SetInt(Pref, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public static readonly Color Ink = new Color32(0x5c, 0x3a, 0x2b, 0xff);
        public static readonly Color InkMuted = new Color32(0x8a, 0x6a, 0x58, 0xff);
        static readonly Color LabelShadow = new Color(0.17f, 0.09f, 0.05f, 0.55f);

        /// <summary>9-slice 값(그림 px): 왼쪽·오른쪽 고정 폭, textX = 아이콘 있는 버튼에서 글자 시작 위치.</summary>
        public readonly struct Slice
        {
            public readonly int w, h, left, right, textX;
            public Slice(int w, int h, int left, int right, int textX) { this.w = w; this.h = h; this.left = left; this.right = right; this.textX = textX; }
        }

        // process.py가 만든 slices.json에서 옮김(버튼은 가운데 열만 늘어나고, 왼쪽 아이콘·오른쪽 둥근 끝은 그대로)
        static readonly Dictionary<string, Slice> Slices = new Dictionary<string, Slice>
        {
            { "btn_confirm_normal", new Slice(190, 82, 78, 36, 81) },
            { "pill_confirm_normal", new Slice(96, 82, 36, 36, 0) },
            { "btn_confirm_hover", new Slice(183, 83, 75, 32, 78) },
            { "pill_confirm_hover", new Slice(88, 83, 32, 32, 0) },
            { "btn_confirm_selected", new Slice(189, 84, 78, 32, 81) },
            { "pill_confirm_selected", new Slice(88, 84, 32, 32, 0) },
            { "btn_confirm_disabled", new Slice(187, 82, 77, 30, 80) },
            { "pill_confirm_disabled", new Slice(84, 82, 30, 30, 0) },
            { "btn_cancel_normal", new Slice(189, 80, 78, 29, 81) },
            { "pill_cancel_normal", new Slice(82, 80, 29, 29, 0) },
            { "btn_cancel_hover", new Slice(183, 81, 75, 29, 78) },
            { "pill_cancel_hover", new Slice(82, 81, 29, 29, 0) },
            { "btn_cancel_selected", new Slice(190, 83, 78, 29, 81) },
            { "pill_cancel_selected", new Slice(82, 83, 29, 29, 0) },
            { "btn_cancel_disabled", new Slice(184, 80, 76, 29, 79) },
            { "pill_cancel_disabled", new Slice(82, 80, 29, 29, 0) },
            { "btn_use_normal", new Slice(188, 81, 77, 29, 80) },
            { "pill_use_normal", new Slice(82, 81, 29, 29, 0) },
            { "btn_use_hover", new Slice(183, 82, 75, 29, 78) },
            { "pill_use_hover", new Slice(82, 82, 29, 29, 0) },
            { "btn_use_selected", new Slice(189, 81, 78, 29, 81) },
            { "pill_use_selected", new Slice(82, 81, 29, 29, 0) },
            { "btn_use_disabled", new Slice(183, 81, 75, 29, 78) },
            { "pill_use_disabled", new Slice(82, 81, 29, 29, 0) },
            { "banner_notice", new Slice(332, 109, 84, 36, 84) },
        };

        public static Texture2D Tex(string file) => DiaryArt.Tex("Common/" + file);

        /// <summary>요소 배경을 9-slice 그림으로. 화면 높이 height에 맞춰 고정 폭도 같은 비율로 줄임.</summary>
        public static void SetSliced(VisualElement e, string file, float height)
        {
            var t = Tex(file);
            if (t == null) return;
            var s = Slices.TryGetValue(file, out var v) ? v : new Slice(t.width, t.height, t.width / 3, t.width / 3, 0);
            e.style.backgroundImage = Background.FromTexture2D(t);
            e.style.unitySliceLeft = s.left;
            e.style.unitySliceRight = s.right;
            e.style.unitySliceTop = 0;
            e.style.unitySliceBottom = 0;
            e.style.unitySliceScale = height / s.h;
            e.style.height = height;
            e.style.minWidth = (s.left + s.right) * height / s.h + 4f;
        }

        public static float TextStart(string file, float height) =>
            Slices.TryGetValue(file, out var v) ? v.textX * height / v.h : height * 0.4f;

        // ------------------------------------------------------------ 버튼

        /// <summary>
        /// 둥근 버튼. kind = confirm(단풍)/cancel(X)/use(손), icon=false면 아이콘 없는 같은 색 버튼.
        /// 상태: 보통 → 마우스 올림(hover) → 누름(selected) / 꺼짐(disabled). 글자는 Unity 텍스트.
        /// </summary>
        public static VisualElement Button(string text, Action onClick, string kind = "confirm", bool icon = false, float height = 44f, float fontSize = 19f)
        {
            string prefix = (icon ? "btn_" : "pill_") + kind + "_";
            var b = new VisualElement { name = "nbtn", pickingMode = PickingMode.Position };
            b.style.flexDirection = FlexDirection.Row;
            b.style.alignItems = Align.Center;
            b.style.justifyContent = icon ? Justify.FlexStart : Justify.Center;
            b.style.marginLeft = b.style.marginRight = 4;
            var l = new Label(text) { name = "label", pickingMode = PickingMode.Ignore };
            l.style.fontSize = fontSize;
            l.style.color = Ink;
            l.style.unityTextAlign = TextAnchor.MiddleCenter;
            l.style.whiteSpace = WhiteSpace.NoWrap;
            l.style.marginBottom = 3; // 그림의 아래 그림자만큼 위로
            b.Add(l);
            float textStart = icon ? TextStart(prefix + "normal", height) : height * 0.42f;
            b.style.paddingLeft = textStart;
            b.style.paddingRight = height * 0.42f;

            void Look(string state)
            {
                SetSliced(b, prefix + state, height);
                bool light = state == "selected"; // 누른 상태는 진한 바탕 → 흰 글자
                l.style.color = state == "disabled" ? InkMuted : light ? Color.white : Ink;
                l.style.unityTextOutlineColor = light ? new Color(0.35f, 0.18f, 0.08f, 0.8f) : Color.clear;
                l.style.unityTextOutlineWidth = light ? 0.15f : 0f;
            }
            b.userData = (Action<string>)Look;
            Look("normal");
            // 고른 상태(SetSelected)면 마우스를 올리거나 떼도 눌린 모양 유지
            bool Sel() => b.ClassListContains(SelectedClass);
            b.RegisterCallback<PointerEnterEvent>(_ => { if (b.enabledSelf && !Sel()) Look("hover"); });
            b.RegisterCallback<PointerLeaveEvent>(_ => { if (b.enabledSelf && !Sel()) Look("normal"); });
            b.RegisterCallback<PointerDownEvent>(_ => { if (b.enabledSelf) Look("selected"); }, TrickleDown.TrickleDown);
            b.RegisterCallback<PointerUpEvent>(_ => { if (b.enabledSelf && !Sel()) Look("hover"); });
            b.AddManipulator(new Clickable(() => { if (b.enabledSelf) { GameAudio.Play("sfx_ui_click", 0.7f); onClick?.Invoke(); } }));
            return b;
        }

        const string SelectedClass = "nbtn-selected";

        /// <summary>여러 개 중 고른 것 표시(눌린 모양 유지).</summary>
        public static void SetSelected(VisualElement b, bool on)
        {
            b.EnableInClassList(SelectedClass, on);
            if (b.userData is Action<string> look) look(on ? "selected" : "normal");
        }

        public static void SetEnabled(VisualElement b, bool on)
        {
            b.SetEnabled(on);
            if (b.userData is Action<string> look) look(on ? "normal" : "disabled");
        }

        // ------------------------------------------------------------ 오른쪽 위 HUD 원형 버튼

        /// <summary>
        /// 원형 아이콘 버튼 + 아래 하얀 글자. 시트에 있는 아이콘(사진·물고기 등)은 그 그림, 없는 것(의자·해/달)은 빈 원형 바탕 위에 기존 모양을 갈색으로.
        /// icons의 name은 기존과 같게 유지(TopRightButtons가 해/달을 켜고 끔).
        /// </summary>
        public static VisualElement RoundButton(string name, string label, string tooltip, Action onClick, out Label text, params (string name, HudIcons.Shape shape)[] icons)
        {
            const float Size = 50f;
            var b = new VisualElement { name = name, tooltip = tooltip, pickingMode = PickingMode.Position };
            b.style.flexDirection = FlexDirection.Column;
            b.style.alignItems = Align.Center;
            b.style.minWidth = 66;
            b.style.marginLeft = 6; // 글자("가구 배치"·"낮 3:00")끼리 붙지 않게
            b.style.paddingTop = 2;
            var holder = new VisualElement { pickingMode = PickingMode.Ignore };
            holder.style.width = holder.style.height = Size;
            b.Add(holder);
            foreach (var (n, shape) in icons)
            {
                var file = SheetIcon(shape);
                var ico = new VisualElement { name = n, pickingMode = PickingMode.Ignore };
                ico.style.position = Position.Absolute;
                ico.style.left = ico.style.top = 0;
                ico.style.width = ico.style.height = Size;
                var t = Tex(file ?? "icon_blank");
                if (t != null)
                {
                    ico.style.backgroundImage = Background.FromTexture2D(t);
                    ico.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                }
                if (file == null)
                {
                    // 시트에 없는 아이콘: 빈 바탕 가운데에 기존 모양을 갈색으로
                    var v = new VisualElement { pickingMode = PickingMode.Ignore };
                    v.style.position = Position.Absolute;
                    v.style.left = v.style.top = Size * 0.22f;
                    v.style.width = v.style.height = Size * 0.56f;
                    var sh = shape;
                    v.generateVisualContent += ctx => DrawShape(ctx, sh, Ink);
                    ico.Add(v);
                }
                holder.Add(ico);
            }
            text = new Label(label) { pickingMode = PickingMode.Ignore };
            text.style.color = Color.white;
            text.style.fontSize = 14;
            text.style.marginTop = -2;
            text.style.unityTextAlign = TextAnchor.MiddleCenter;
            text.style.whiteSpace = WhiteSpace.NoWrap;
            text.style.unityTextOutlineColor = LabelShadow;
            text.style.unityTextOutlineWidth = 0.2f;
            text.style.textShadow = new TextShadow { offset = new Vector2(0, 1.5f), blurRadius = 3f, color = LabelShadow };
            b.Add(text);
            b.RegisterCallback<PointerEnterEvent>(_ => holder.style.scale = new Scale(Vector2.one * 1.08f));
            b.RegisterCallback<PointerLeaveEvent>(_ => holder.style.scale = new Scale(Vector2.one * ((b.userData is bool on && on) ? 1.08f : 1f)));
            b.userData = false;
            if (onClick != null) b.AddManipulator(new Clickable(onClick));
            return b;
        }

        /// <summary>켜짐(가구 배치 중 등): 아이콘이 조금 커지고 글자가 주황빛.</summary>
        public static void SetRoundOn(VisualElement b, bool on)
        {
            b.userData = on;
            var holder = b.childCount > 0 ? b[0] : null;
            if (holder != null) holder.style.scale = new Scale(Vector2.one * (on ? 1.08f : 1f));
            var l = b.Q<Label>();
            if (l != null) l.style.color = on ? (Color)new Color32(0xff, 0xd2, 0x8a, 0xff) : Color.white;
        }

        /// <summary>HudIcons 모양 → 시트 아이콘 파일(없으면 null).</summary>
        static string SheetIcon(HudIcons.Shape s)
        {
            if (s == (HudIcons.Shape)HudIcons.Camera) return "icon_camera";
            if (s == (HudIcons.Shape)HudIcons.Fish) return "icon_fish";
            if (s == (HudIcons.Shape)HudIcons.Pages) return "icon_book";
            return null;
        }

        static void DrawShape(MeshGenerationContext ctx, HudIcons.Shape shape, Color c)
        {
            var p = ctx.painter2D;
            float s = ctx.visualElement.contentRect.width / 32f;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            p.strokeColor = c;
            p.fillColor = c;
            p.lineWidth = 3f * s;
            shape(p, (x, y) => new Vector2(x, y) * s, s);
        }

        // ------------------------------------------------------------ 그림 한 장(비율 유지)

        public static VisualElement Image(string file, float width)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            var t = Tex(file);
            e.style.width = width;
            e.style.height = t != null ? width * t.height / t.width : width;
            if (t != null) e.style.backgroundImage = Background.FromTexture2D(t);
            return e;
        }
    }
}
