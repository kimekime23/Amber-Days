using System;
using AmberDays.Interaction;
using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace AmberDays.UI
{
    /// <summary>
    /// 화면 안내(프로토타입 HUD). 상단 바·하단 메뉴 바 없이:
    /// - 하단 중앙: 상호작용 안내(주황 E 키 + 문구, 들고 있으면 "Q 내려놓기"), 실행 안 되는 안내는 회색
    /// - 좌측 하단: 조작 안내
    /// - 대상 위: 위아래로 까딱이는 주황 마름모
    /// - 잠깐 뜨는 안내(토스트), 잠잘 때 화면 페이드
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class HudView : MonoBehaviour
    {
        static readonly Color WoodD = new Color32(0x3e, 0x26, 0x1d, 0xff);
        static readonly Color Cocoa = new Color32(0x5c, 0x3a, 0x2b, 0xff);
        static readonly Color CreamP = new Color32(0xfb, 0xf4, 0xea, 0xff);
        static readonly Color Amber = new Color32(0xf0, 0x80, 0x22, 0xff);
        static readonly Color Muted = new Color32(0x8a, 0x6a, 0x58, 0xff);
        static readonly Color OffKey = new Color32(0xd9, 0xc2, 0xad, 0xff);

        static HudView instance;

        public FontAsset font;

        VisualElement promptBox, keyCircle, marker, fade, toastBox;
        Label promptText, promptSub, toast;
        InteractionPoint markerTarget;
        float promptAlpha, toastUntil, fadeAlpha, fadeTarget;
        Action fadeMid, fadeAfter;
        int fadeStage;

        void OnEnable()
        {
            instance = this;
            // 사진 찍기(카메라 아이콘 · P)는 HUD가 있는 모든 씬에서
            if (GetComponent<PhotoCamera>() == null) gameObject.AddComponent<PhotoCamera>();
            var root = GetComponent<UIDocument>().rootVisualElement;
            root.pickingMode = PickingMode.Ignore;
            var f = TopRightButtons.ResolveFont(font);
            if (f != null) root.style.unityFontDefinition = FontDefinition.FromSDFFont(f);

            // 조작 안내
            var help = new Label("WASD 이동 · E 상호작용 · Q 내려놓기 · P 사진 · 드래그로 시점 회전 · 휠 확대") { pickingMode = PickingMode.Ignore };
            help.style.position = Position.Absolute;
            help.style.left = 16;
            help.style.bottom = 12;
            help.style.fontSize = 15;
            help.style.color = Color.white;
            help.style.unityTextOutlineColor = Cocoa;
            help.style.unityTextOutlineWidth = 0.25f;
            root.Add(help);

            // 상호작용 안내
            promptBox = new VisualElement { pickingMode = PickingMode.Ignore };
            promptBox.style.position = Position.Absolute;
            promptBox.style.bottom = 34;
            promptBox.style.left = Length.Percent(50);
            promptBox.style.translate = new Translate(Length.Percent(-50), 0);
            promptBox.style.flexDirection = FlexDirection.Row;
            promptBox.style.alignItems = Align.Center;
            promptBox.style.backgroundColor = CreamP;
            promptBox.style.borderTopWidth = promptBox.style.borderLeftWidth = promptBox.style.borderRightWidth = 3;
            promptBox.style.borderBottomWidth = 6;
            promptBox.style.borderTopColor = promptBox.style.borderLeftColor = promptBox.style.borderRightColor = promptBox.style.borderBottomColor = WoodD;
            promptBox.style.borderTopLeftRadius = promptBox.style.borderTopRightRadius = promptBox.style.borderBottomLeftRadius = promptBox.style.borderBottomRightRadius = 999;
            promptBox.style.paddingLeft = 6;
            promptBox.style.paddingRight = 18;
            promptBox.style.paddingTop = promptBox.style.paddingBottom = 6;
            promptBox.style.opacity = 0f;
            root.Add(promptBox);

            keyCircle = new VisualElement { pickingMode = PickingMode.Ignore };
            keyCircle.style.width = keyCircle.style.height = 34;
            keyCircle.style.borderTopLeftRadius = keyCircle.style.borderTopRightRadius = keyCircle.style.borderBottomLeftRadius = keyCircle.style.borderBottomRightRadius = 17;
            keyCircle.style.backgroundColor = Amber;
            keyCircle.style.borderTopWidth = keyCircle.style.borderLeftWidth = keyCircle.style.borderRightWidth = keyCircle.style.borderBottomWidth = 2.5f;
            keyCircle.style.borderTopColor = keyCircle.style.borderLeftColor = keyCircle.style.borderRightColor = keyCircle.style.borderBottomColor = WoodD;
            keyCircle.style.justifyContent = Justify.Center;
            keyCircle.style.alignItems = Align.Center;
            keyCircle.style.marginRight = 10;
            var key = new Label("E") { pickingMode = PickingMode.Ignore };
            key.style.color = Color.white;
            key.style.fontSize = 19;
            key.style.unityTextAlign = TextAnchor.MiddleCenter;
            keyCircle.Add(key);
            promptBox.Add(keyCircle);

            promptText = new Label { pickingMode = PickingMode.Ignore };
            promptText.style.fontSize = 20;
            promptText.style.color = Cocoa;
            promptText.style.whiteSpace = WhiteSpace.NoWrap;
            promptBox.Add(promptText);
            promptSub = new Label { pickingMode = PickingMode.Ignore };
            promptSub.style.fontSize = 13;
            promptSub.style.color = Muted;
            promptSub.style.marginLeft = 6;
            promptBox.Add(promptSub);

            // 대상 위 마름모
            marker = new VisualElement { pickingMode = PickingMode.Ignore };
            marker.style.position = Position.Absolute;
            marker.style.width = 26;
            marker.style.height = 34;
            marker.generateVisualContent += DrawMarker;
            marker.style.display = DisplayStyle.None;
            root.Add(marker);

            // 토스트
            // 마스킹테이프 조각(양 끝 찢긴 모양). 테이프는 바깥 상자에 그려서 글씨 뒤에 깔림
            toastBox = new VisualElement { pickingMode = PickingMode.Ignore };
            toastBox.style.position = Position.Absolute;
            toastBox.style.top = 22;
            toastBox.style.left = Length.Percent(50);
            toastBox.style.translate = new Translate(Length.Percent(-50), 0);
            toastBox.style.paddingLeft = toastBox.style.paddingRight = 34;
            toastBox.style.paddingTop = toastBox.style.paddingBottom = 9;
            toastBox.style.rotate = new Rotate(-1.5f);
            toastBox.generateVisualContent += DrawTape;
            toastBox.style.opacity = 0f;
            toast = new Label { pickingMode = PickingMode.Ignore };
            toast.style.color = Cocoa;
            toast.style.fontSize = 20;
            toast.style.whiteSpace = WhiteSpace.NoWrap;
            toastBox.Add(toast);
            root.Add(toastBox);

            // 페이드
            fade = new VisualElement { pickingMode = PickingMode.Ignore };
            fade.style.position = Position.Absolute;
            fade.style.left = fade.style.right = fade.style.top = fade.style.bottom = 0;
            fade.style.backgroundColor = (Color)new Color32(0x12, 0x0e, 0x1c, 0xff);
            fade.style.opacity = 0f;
            root.Add(fade);

            // 다른 씬에서 페이드아웃하고 넘어왔으면 어두운 화면에서 시작해 밝아짐
            if (World.SceneTravel.ConsumeArrivalFade())
            {
                fadeAlpha = 1f;
                fadeTarget = 0f;
                fade.style.opacity = 1f;
            }
        }

        void OnDisable()
        {
            if (instance == this) instance = null;
        }

        // ------------------------------------------------------------ 정적 API

        public static void SetPrompt(Prompt? prompt, bool holding, InteractionPoint markerOn)
        {
            var v = instance;
            if (v == null || v.promptBox == null) return;
            v.markerTarget = markerOn;
            bool show = prompt.HasValue;
            v.promptAlpha = show ? 1f : 0f;
            if (!show) return;
            var p = prompt.Value;
            if (v.promptText.text != p.text) v.promptText.text = p.text;
            v.promptSub.text = holding ? "Q 내려놓기" : "";
            v.keyCircle.style.backgroundColor = p.disabled ? OffKey : Amber;
            v.promptText.style.color = p.disabled ? Muted : Cocoa;
        }

        public static void Toast(string msg, float seconds = 2.2f)
        {
            var v = instance;
            if (v == null) return;
            v.toast.text = msg;
            v.toastUntil = Time.time + seconds;
        }

        /// <summary>화면을 어둡게(1.1초) → mid 실행 → 다시 밝게 → after 실행.</summary>
        public static void Fade(Action mid, Action after = null)
        {
            var v = instance;
            if (v == null) { mid?.Invoke(); after?.Invoke(); return; }
            v.fadeMid = mid;
            v.fadeAfter = after;
            v.fadeTarget = 1f;
            v.fadeStage = 1;
        }

        // ------------------------------------------------------------ 갱신

        void Update()
        {
            float dt = Time.deltaTime;
            if (promptBox == null) return;
            float a = Mathf.MoveTowards(promptBox.resolvedStyle.opacity, promptAlpha, dt / 0.2f);
            promptBox.style.opacity = a;
            promptBox.style.translate = new Translate(Length.Percent(-50), (1f - a) * 16f);

            toastBox.style.opacity = Mathf.MoveTowards(toastBox.resolvedStyle.opacity, Time.time < toastUntil ? 1f : 0f, dt / 0.4f);

            fadeAlpha = Mathf.MoveTowards(fadeAlpha, fadeTarget, dt / 1.1f);
            fade.style.opacity = fadeAlpha;
            if (fadeStage == 1 && fadeAlpha >= 1f)
            {
                fadeStage = 2;
                fadeMid?.Invoke();
                fadeTarget = 0f;
            }
            else if (fadeStage == 2 && fadeAlpha <= 0f)
            {
                fadeStage = 0;
                fadeAfter?.Invoke();
            }

            var cam = Camera.main;
            if (markerTarget != null && cam != null && marker.panel != null)
            {
                var wp = markerTarget.MarkerPosition + Vector3.up * Mathf.Sin(Time.time * 4f) * 0.05f;
                var pp = RuntimePanelUtils.CameraTransformWorldToPanel(marker.panel, wp, cam);
                marker.style.left = pp.x - 13f;
                marker.style.top = pp.y - 17f;
                marker.style.display = DisplayStyle.Flex;
            }
            else marker.style.display = DisplayStyle.None;
        }

        /// <summary>토스트 바탕: 반투명 주황빛 마스킹테이프, 양 끝은 지그재그로 찢긴 모양 + 옅은 결 무늬.</summary>
        static void DrawTape(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D;
            var r = ctx.visualElement.layout;
            float w = r.width, h = r.height;
            const float tooth = 7f;
            int n = Mathf.Max(3, Mathf.RoundToInt(h / 7f));
            p.BeginPath();
            p.MoveTo(new Vector2(tooth, 0));
            p.LineTo(new Vector2(w - tooth, 0));
            for (int i = 1; i <= n; i++) // 오른쪽 끝 지그재그
                p.LineTo(new Vector2(w - (i % 2 == 1 ? 0f : tooth), h * i / n));
            p.LineTo(new Vector2(tooth, h));
            for (int i = n - 1; i >= 0; i--) // 왼쪽 끝 지그재그
                p.LineTo(new Vector2(i % 2 == 1 ? 0f : tooth, h * i / n));
            p.ClosePath();
            p.fillColor = new Color(0.95f, 0.78f, 0.5f, 0.9f);
            p.Fill();
            // 테이프 결
            p.strokeColor = new Color(1f, 1f, 1f, 0.22f);
            p.lineWidth = 1f;
            for (float y = 5f; y < h - 3f; y += 6f)
            {
                p.BeginPath();
                p.MoveTo(new Vector2(tooth + 2f, y));
                p.LineTo(new Vector2(w - tooth - 2f, y));
                p.Stroke();
            }
        }

        // 프로토타입 texMark: 주황 마름모 + 안쪽 밝은 하이라이트
        static void DrawMarker(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D;
            var r = ctx.visualElement.contentRect;
            float cx = r.width / 2f, cy = r.height / 2f, sx = r.width / 32f * 1.2f, sy = r.height / 44f * 1.2f;
            Vector2 P(float x, float y) => new Vector2(cx + x * sx, cy + y * sy);
            p.BeginPath();
            p.MoveTo(P(0, -18)); p.LineTo(P(13, 0)); p.LineTo(P(0, 18)); p.LineTo(P(-13, 0)); p.ClosePath();
            p.fillColor = new Color32(0xff, 0x85, 0x1c, 0xff);
            p.strokeColor = Cocoa;
            p.lineWidth = 3f;
            p.lineJoin = LineJoin.Round;
            p.Fill();
            p.Stroke();
            p.BeginPath();
            p.MoveTo(P(0, -10)); p.LineTo(P(6, 0)); p.LineTo(P(0, 3)); p.LineTo(P(-6, 0)); p.ClosePath();
            p.fillColor = new Color32(0xff, 0xe2, 0xa8, 0xff);
            p.Fill();
        }
    }
}
