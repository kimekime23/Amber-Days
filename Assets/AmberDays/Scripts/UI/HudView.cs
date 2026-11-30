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
        static readonly Color Amber = new Color32(0xf0, 0x80, 0x22, 0xff);
        static readonly Color Muted = new Color32(0x8a, 0x6a, 0x58, 0xff);
        static readonly Color OffKey = new Color32(0xd9, 0xc2, 0xad, 0xff);

        static HudView instance;

        public FontAsset font;

        VisualElement promptBox, keyCircle, marker, fade, toastBox, reelBox, reelZone, reelNeedle, alert;
        Vector3? alertWorld;
        float alertT;
        Label promptText, promptSub, toast, reelTitle;
        InteractionPoint markerTarget;
        float promptAlpha, toastUntil, fadeAlpha, fadeTarget;
        Action fadeMid, fadeAfter;
        int fadeStage;

        void OnEnable()
        {
            instance = this;
            // 사진 찍기(카메라 아이콘 · P)는 HUD가 있는 모든 씬에서
            if (GetComponent<PhotoCamera>() == null) gameObject.AddComponent<PhotoCamera>();
            // 계절 모습(가을/겨울: 하늘·땅 색)도 모든 씬에서
            if (GetComponent<World.SeasonLook>() == null) gameObject.AddComponent<World.SeasonLook>();
            if (GetComponent<ThemePanel>() == null) gameObject.AddComponent<ThemePanel>();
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

            // 상호작용 안내: 크라프트지 종이 태그 + 위에 마스킹테이프 조각(타원 알약 대신, 버튼과 같은 B안)
            promptBox = new VisualElement { pickingMode = PickingMode.Ignore };
            promptBox.style.position = Position.Absolute;
            promptBox.style.bottom = 30;
            promptBox.style.left = Length.Percent(50);
            promptBox.style.translate = new Translate(Length.Percent(-50), 0);
            promptBox.style.rotate = new Rotate(-1f);
            promptBox.style.flexDirection = FlexDirection.Row;
            promptBox.style.alignItems = Align.Center;
            promptBox.style.backgroundColor = UiKit.Kraft;
            UiKit.Border(promptBox, 1.5f, UiKit.KraftEdge, 3f, 3f);
            promptBox.style.paddingLeft = 8;
            promptBox.style.paddingRight = 18;
            promptBox.style.paddingTop = 9;
            promptBox.style.paddingBottom = 7;
            promptBox.style.opacity = 0f;
            root.Add(promptBox);
            var tape = new VisualElement { pickingMode = PickingMode.Ignore };
            tape.style.position = Position.Absolute;
            tape.style.top = -9;
            tape.style.left = Length.Percent(50);
            tape.style.width = 46;
            tape.style.height = 15;
            tape.style.translate = new Translate(Length.Percent(-50), 0);
            tape.style.rotate = new Rotate(4f);
            tape.style.backgroundColor = UiKit.TapeColors[0];
            promptBox.Add(tape);

            // E 키: 주황 종이 태그 조각(살짝 반대로 기울임)
            keyCircle = new VisualElement { pickingMode = PickingMode.Ignore };
            keyCircle.style.width = 30;
            keyCircle.style.height = 30;
            keyCircle.style.backgroundColor = UiKit.TagOrange;
            UiKit.Border(keyCircle, 1.5f, UiKit.TagOrangeEdge, 4f, 3f);
            keyCircle.style.rotate = new Rotate(3f);
            keyCircle.style.justifyContent = Justify.Center;
            keyCircle.style.alignItems = Align.Center;
            keyCircle.style.marginRight = 10;
            var key = new Label("E") { pickingMode = PickingMode.Ignore };
            key.style.color = Color.white;
            key.style.fontSize = 18;
            key.style.unityTextAlign = TextAnchor.MiddleCenter;
            key.style.unityTextOutlineColor = UiKit.TagOrangeEdge;
            key.style.unityTextOutlineWidth = 0.12f;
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

            if (NewUi.On) ApplyNewStyle(tape);

            BuildReel(root);
            BuildAlert(root);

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

        const float PromptH = 46f, ToastH = 52f;

        /// <summary>
        /// 신규 스타일(시험 적용): 상호작용 안내 = 크림 둥근 버튼 그림(9-slice) + 빈 원형 바탕 위 "E",
        /// 알림 = 알림 배너 그림(왼쪽 ! 고정, 가운데만 늘어남). 글자는 그대로 Unity 텍스트.
        /// </summary>
        void ApplyNewStyle(VisualElement tape)
        {
            tape.style.display = DisplayStyle.None;
            promptBox.style.rotate = new Rotate(0f);
            promptBox.style.backgroundColor = Color.clear;
            UiKit.Border(promptBox, 0f, Color.clear);
            NewUi.SetSliced(promptBox, "pill_confirm_normal", PromptH);
            promptBox.style.paddingTop = promptBox.style.paddingBottom = 0;
            promptBox.style.paddingLeft = 8;
            promptBox.style.paddingRight = 22;
            promptBox.style.bottom = 24;

            keyCircle.style.rotate = new Rotate(0f);
            keyCircle.style.backgroundColor = Color.clear;
            UiKit.Border(keyCircle, 0f, Color.clear);
            keyCircle.style.width = keyCircle.style.height = 36;
            keyCircle.style.marginBottom = 3;
            var blank = NewUi.Tex("icon_blank");
            if (blank != null)
            {
                keyCircle.style.backgroundImage = Background.FromTexture2D(blank);
                keyCircle.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            }
            var key = keyCircle.Q<Label>();
            key.style.color = NewUi.Ink;
            key.style.unityTextOutlineWidth = 0f;
            key.style.fontSize = 17;
            promptText.style.marginBottom = 3;
            promptText.style.fontSize = 19;
            promptSub.style.marginBottom = 3;

            toastBox.generateVisualContent -= DrawTape;
            toastBox.style.rotate = new Rotate(0f);
            NewUi.SetSliced(toastBox, "banner_notice", ToastH);
            toastBox.style.paddingTop = toastBox.style.paddingBottom = 0;
            toastBox.style.paddingLeft = NewUi.TextStart("banner_notice", ToastH);
            toastBox.style.paddingRight = 26;
            toastBox.style.justifyContent = Justify.Center;
            toast.style.fontSize = 18;
            toast.style.marginBottom = 2;
            toast.style.color = NewUi.Ink;
        }

        void Start()
        {
            // 물고기 도감은 낚시 지점이 있는 씬(호숫가)에서만
            if (FindFirstObjectByType<FishingSpot>() != null && GetComponent<FishDexPanel>() == null) gameObject.AddComponent<FishDexPanel>();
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
            if (NewUi.On)
            {
                // 실행 안 되는 안내는 회색 버튼 그림 + 흐린 글자
                NewUi.SetSliced(v.promptBox, p.disabled ? "pill_confirm_disabled" : "pill_confirm_normal", PromptH);
                v.promptText.style.color = p.disabled ? Muted : Cocoa;
                v.keyCircle.style.opacity = p.disabled ? 0.55f : 1f;
                return;
            }
            v.keyCircle.style.backgroundColor = p.disabled ? OffKey : UiKit.TagOrange;
            var edge = p.disabled ? UiKit.KraftEdge : UiKit.TagOrangeEdge;
            v.keyCircle.style.borderTopColor = v.keyCircle.style.borderLeftColor = v.keyCircle.style.borderRightColor = v.keyCircle.style.borderBottomColor = edge;
            v.promptText.style.color = p.disabled ? Muted : Cocoa;
        }

        /// <summary>토스트 알림은 쓰지 않음(사용자 요청). 호출부는 그대로 두고 아무것도 띄우지 않음.</summary>
        public static void Toast(string msg, float seconds = 2.2f) { }

        /// <summary>
        /// 낚시 바: zone(시작·너비, 0~1) 초록칸(플레이어가 옮김), fish(0~1) 헤엄치는 물고기, progress(0~1) 잡기 게이지, fishLeft 물고기가 왼쪽으로 가는 중.
        /// 초록칸과 물고기는 같은 게이지(track) 폭 기준 0~1 → 판정(zoneStart ≤ fish ≤ zoneStart+zoneWidth)과 화면이 정확히 같음.
        /// </summary>
        public static void ShowReel(float zoneStart, float zoneWidth, float fish, float progress, bool fishLeft)
        {
            var v = instance;
            if (v == null || v.reelBox == null) return;
            v.reelBox.style.display = DisplayStyle.Flex;
            v.reelZone.style.left = Length.Percent(zoneStart * 100f);
            v.reelZone.style.width = Length.Percent(zoneWidth * 100f);
            v.reelNeedle.style.left = ReelTrack.x + Mathf.Clamp01(fish) * ReelTrack.width - FishW * 0.5f;
            bool inZone = fish >= zoneStart && fish <= zoneStart + zoneWidth;
            // 그림(fish_unknown)은 왼쪽을 봄 → 오른쪽으로 갈 때 뒤집음. 칸 안이면 살짝 커짐
            float s = inZone ? 1.12f : 1f;
            v.reelNeedle.style.scale = new Scale(new Vector2(fishLeft ? s : -s, s));
            v.reelTitle.text = $"초록칸을 물고기에 맞춰요 (A·D)   잡는 중 {Mathf.RoundToInt(Mathf.Clamp01(progress) * 100f)}%";
        }

        public static void HideReel()
        {
            var v = instance;
            if (v == null || v.reelBox == null) return;
            v.reelBox.style.display = DisplayStyle.None;
        }

        /// <summary>입질 알림 "!"를 이 월드 위치 위에 띄움(null이면 숨김).</summary>
        public static void ShowAlert(Vector3? world)
        {
            var v = instance;
            if (v == null || v.alert == null) return;
            if (world.HasValue && !v.alertWorld.HasValue) v.alertT = 0f;
            v.alertWorld = world;
            if (!world.HasValue) v.alert.style.display = DisplayStyle.None;
        }

        // 낚시 바(제공 PNG, Resources/UI/FishingBar). 좌표는 바 디자인 단위(외곽 프레임 가로 760), 화면에선 ReelScale배
        const float ReelW = 1010f, ReelH = 280f, ReelScale = 0.62f, FishW = 92f;
        static readonly Rect ReelFrame = new Rect(110f, 110f, 760f, 760f * 143f / 727f);
        // frame_empty(727×143)의 투명한 안쪽 구멍 x 40~686, y 40~102 → 게이지(track) 영역
        static readonly Rect ReelTrack = new Rect(110f + 40f * 760f / 727f, 110f + 40f * 760f / 727f, 647f * 760f / 727f, 63f * 760f / 727f);

        /// <summary>
        /// 낚시 바: 아래부터 게이지 배경 → 초록칸(같은 track 안, 둥근 끝으로 잘림) → 외곽 프레임 → 낚싯대·뜰채·양동이 → 헤엄치는 물고기.
        /// 성공 구간 그림은 늘리지 않고 원래 비율로 가로 반복(구간 너비에 맞춰 잘림).
        /// </summary>
        void BuildReel(VisualElement root)
        {
            reelBox = new VisualElement { name = "reel", pickingMode = PickingMode.Ignore };
            reelBox.style.position = Position.Absolute;
            reelBox.style.width = ReelW;
            reelBox.style.height = ReelH;
            reelBox.style.bottom = 10;
            reelBox.style.left = Length.Percent(50);
            reelBox.style.translate = new Translate(Length.Percent(-50), 0);
            reelBox.style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(100));
            reelBox.style.scale = new Scale(Vector2.one * ReelScale);
            reelBox.style.display = DisplayStyle.None;

            var title = reelTitle = new Label("초록칸을 물고기에 맞춰요 (A·D)") { pickingMode = PickingMode.Ignore };
            title.style.position = Position.Absolute;
            title.style.left = title.style.right = 0;
            title.style.top = 0;
            title.style.color = Color.white;
            title.style.fontSize = 34;
            title.style.unityTextAlign = TextAnchor.MiddleCenter;
            title.style.unityTextOutlineColor = Cocoa;
            title.style.unityTextOutlineWidth = 0.3f;
            reelBox.Add(title);

            // 게이지(track): 프레임 안쪽 구멍 크기, 둥근 끝으로 잘라 성공 구간이 프레임 밖으로 안 나가게
            var track = new VisualElement { name = "reelTrack", pickingMode = PickingMode.Ignore };
            track.style.position = Position.Absolute;
            track.style.left = ReelTrack.x;
            track.style.top = ReelTrack.y;
            track.style.width = ReelTrack.width;
            track.style.height = ReelTrack.height;
            track.style.overflow = Overflow.Hidden;
            UiKit.Radius(track, ReelTrack.height * 0.5f);
            reelBox.Add(track);
            // 게이지 배경(387×43): 가로를 track에 맞추고 세로는 비율대로(넘치는 위아래는 프레임 밑으로)
            var gauge = DiaryArt.Image("FishingBar/gauge_background", 0f, 0f, ReelTrack.width, name: "reelGauge");
            gauge.style.top = (ReelTrack.height - ReelTrack.width * 43f / 387f) * 0.5f;
            track.Add(gauge);
            reelZone = new VisualElement { name = "reelZone", pickingMode = PickingMode.Ignore };
            reelZone.style.position = Position.Absolute;
            reelZone.style.top = reelZone.style.bottom = 0;
            var zoneTex = DiaryArt.Tex("FishingBar/success_zone");
            if (zoneTex != null)
            {
                reelZone.style.backgroundImage = Background.FromTexture2D(zoneTex);
                reelZone.style.backgroundSize = new BackgroundSize(ReelTrack.height * zoneTex.width / zoneTex.height, ReelTrack.height);
                reelZone.style.backgroundRepeat = new BackgroundRepeat(Repeat.Repeat, Repeat.NoRepeat);
                reelZone.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Left);
            }
            track.Add(reelZone);

            // 외곽 프레임(안쪽이 비어 있는 그림)
            reelBox.Add(DiaryArt.Image("FishingBar/frame_empty", ReelFrame.x, ReelFrame.y, ReelFrame.width, name: "reelFrame"));
            // 장식: 왼쪽 낚싯대, 오른쪽 뜰채·양동이
            reelBox.Add(DiaryArt.Image("FishingBar/rod", 19f, 41f, 216f));
            reelBox.Add(DiaryArt.Image("FishingBar/net", 879f, 54f, 121f));
            reelBox.Add(DiaryArt.Image("FishingBar/bucket", 866f, 158f, 108f));

            // 헤엄치는 물고기(다이어리 sticker_fish 93×47, 흰 테두리라 크림색 게이지 위에서 잘 보임): 세로 가운데를 게이지 가운데에
            float fh = FishW * 47f / 93f;
            reelNeedle = DiaryArt.Image("sticker_fish", ReelTrack.x - FishW * 0.5f, ReelTrack.center.y - fh * 0.5f, FishW, name: "reelFish");
            reelNeedle.style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(50));
            reelBox.Add(reelNeedle);
            root.Add(reelBox);
        }

        void BuildAlert(VisualElement root)
        {
            alert = new VisualElement { name = "biteAlert", pickingMode = PickingMode.Ignore };
            alert.style.position = Position.Absolute;
            alert.style.width = alert.style.height = 58;
            alert.style.backgroundColor = UiKit.Paper;
            UiKit.Border(alert, 3f, WoodD, 29f, 5f);
            alert.style.alignItems = Align.Center;
            alert.style.justifyContent = Justify.Center;
            alert.style.display = DisplayStyle.None;
            var mark = new Label("!") { pickingMode = PickingMode.Ignore };
            mark.style.fontSize = 40;
            mark.style.color = Amber;
            mark.style.unityFontStyleAndWeight = FontStyle.Bold;
            mark.style.unityTextOutlineColor = WoodD;
            mark.style.unityTextOutlineWidth = 0.25f;
            mark.style.unityTextAlign = TextAnchor.MiddleCenter;
            mark.style.marginTop = -4;
            alert.Add(mark);
            root.Add(alert);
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
                var pp = WorldToPanel(cam, wp);
                marker.style.left = pp.x - 13f;
                marker.style.top = pp.y - 17f;
                marker.style.display = DisplayStyle.Flex;
            }
            else marker.style.display = DisplayStyle.None;

            // 입질 "!": 찌 위에 톡 튀어나와 흔들림
            if (alertWorld.HasValue && cam != null && alert.panel != null)
            {
                alertT += dt;
                var pp = WorldToPanel(cam, alertWorld.Value + Vector3.up * 0.5f);
                alert.style.left = pp.x - 29f;
                alert.style.top = pp.y - 70f;
                float pop = alertT < 0.18f ? Mathf.Lerp(0.3f, 1.25f, alertT / 0.18f) : Mathf.Lerp(1.25f, 1f, Mathf.Clamp01((alertT - 0.18f) / 0.12f));
                alert.style.scale = new Scale(new Vector2(pop, pop));
                alert.style.rotate = new Rotate(Mathf.Sin(alertT * 24f) * 8f);
                alert.style.display = DisplayStyle.Flex;
            }
            else if (alert != null) alert.style.display = DisplayStyle.None;
        }

        /// <summary>
        /// 월드 위치 → HUD 패널 좌표. 카메라 픽셀 크기 대신 뷰포트 비율(0~1) × 패널 크기로 계산해서,
        /// 카메라 해상도와 UI 화면 크기가 달라도(Game 창 배율·WebGL 캔버스 크기·캡처) 대상 바로 위에 붙음.
        /// </summary>
        Vector2 WorldToPanel(Camera cam, Vector3 world)
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            var vp = cam.WorldToViewportPoint(world);
            var r = root.layout;
            return new Vector2(vp.x * r.width, (1f - vp.y) * r.height);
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
