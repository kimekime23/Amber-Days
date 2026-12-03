using System.Collections.Generic;
using AmberDays.World;
using UnityEngine;
using UnityEngine.UIElements;

namespace AmberDays.UI
{
    /// <summary>
    /// 오른쪽 위 "테마" 버튼 + 작은 창: 하늘(기본·겨울·달밤·은하수)과 땅(가을·눈)을 따로 고름. 누르면 바로 바뀜(SeasonLook).
    /// 아래에 소리 크기(음악·효과음: 끔/작게/보통/크게, GameAudio).
    /// HudView가 모든 씬에 붙여 줌. 창 바탕은 신규 시트의 큰 패널(신규 스타일 꺼지면 크라프트지).
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class ThemePanel : MonoBehaviour
    {
        VisualElement button, panel;
        readonly List<(VisualElement b, bool sky, int value)> choices = new List<(VisualElement, bool, int)>();
        bool placed;

        void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            button = HudIcons.Button("bTheme", "테마", "하늘·땅 테마 바꾸기", Toggle, out _, ("icoTheme", HudIcons.Star));

            panel = new VisualElement { name = "themePanel", pickingMode = PickingMode.Position };
            panel.style.position = Position.Absolute;
            panel.style.top = 92;
            panel.style.right = 14;
            panel.style.display = DisplayStyle.None;
            if (NewUi.On)
            {
                // 큰 패널 그림을 9-slice로(소리 줄이 붙어 키가 커져도 테두리·장식이 늘어나지 않게)
                var bg = NewUi.Tex("panel_large");
                panel.style.width = 400;
                if (bg != null)
                {
                    panel.style.backgroundImage = Background.FromTexture2D(bg);
                    panel.style.unitySliceLeft = panel.style.unitySliceRight = 90;
                    panel.style.unitySliceTop = 110;
                    panel.style.unitySliceBottom = 70;
                    panel.style.unitySliceScale = 400f / bg.width;
                }
                panel.style.paddingLeft = 40;
                panel.style.paddingRight = 34;
                panel.style.paddingTop = 64;
                panel.style.paddingBottom = 34;
            }
            else
            {
                panel.style.backgroundColor = UiKit.Kraft;
                UiKit.Border(panel, 2f, UiKit.KraftEdge, 8f, 4f);
                UiKit.Pad(panel, 16f, 12f);
            }
            AddRow("하늘", SeasonLook.SkyNames, true);
            AddRow("땅", SeasonLook.GroundNames, false);
            AddVolumeRow("음악", () => GameAudio.MusicVolume, v => GameAudio.MusicVolume = v);
            AddVolumeRow("효과음", () => GameAudio.SfxVolume, v => GameAudio.SfxVolume = v);
            root.Add(panel);
            placed = false;
        }

        void OnDisable()
        {
            button?.RemoveFromHierarchy();
            panel?.RemoveFromHierarchy();
        }

        void AddRow(string title, string[] names, bool sky)
        {
            var t = new Label(title) { pickingMode = PickingMode.Ignore };
            t.style.fontSize = 16;
            t.style.color = NewUi.Ink;
            t.style.marginTop = 4;
            t.style.marginLeft = 6;
            panel.Add(t);
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.style.flexDirection = FlexDirection.Row;
            row.style.flexWrap = Wrap.Wrap;
            for (int i = 0; i < names.Length; i++)
            {
                int v = i;
                VisualElement b = NewUi.On
                    ? NewUi.Button(names[i], () => Pick(sky, v), "confirm", false, 38f, 16f)
                    : UiKit.Button(names[i], () => Pick(sky, v), fontSize: 15f);
                b.style.marginTop = 4;
                choices.Add((b, sky, v));
                row.Add(b);
            }
            panel.Add(row);
        }

        // ------------------------------------------------------------ 소리(음악·효과음 크기, GameAudio가 저장)

        static readonly (string name, float value)[] Levels = { ("끔", 0f), ("작게", 0.35f), ("보통", 0.7f), ("크게", 1f) };
        readonly List<(VisualElement b, System.Func<float> get, float value)> volChoices = new List<(VisualElement, System.Func<float>, float)>();

        void AddVolumeRow(string title, System.Func<float> get, System.Action<float> set)
        {
            var t = new Label(title) { pickingMode = PickingMode.Ignore };
            t.style.fontSize = 16;
            t.style.color = NewUi.Ink;
            t.style.marginTop = 4;
            t.style.marginLeft = 6;
            panel.Add(t);
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.style.flexDirection = FlexDirection.Row;
            row.style.flexWrap = Wrap.Wrap;
            foreach (var (name, value) in Levels)
            {
                float v = value;
                VisualElement b = NewUi.On
                    ? NewUi.Button(name, () => { set(v); MarkCurrent(); }, "confirm", false, 38f, 16f)
                    : UiKit.Button(name, () => { set(v); MarkCurrent(); }, fontSize: 15f);
                b.style.marginTop = 4;
                volChoices.Add((b, get, v));
                row.Add(b);
            }
            panel.Add(row);
        }

        void Pick(bool sky, int v)
        {
            if (sky) SeasonLook.SkyTheme = (SeasonLook.Sky)v;
            else
            {
                SeasonLook.GroundTheme = (SeasonLook.Ground)v;
                foreach (var s in FindObjectsByType<SeasonLook>(FindObjectsSortMode.None)) s.Refresh();
            }
            MarkCurrent();
        }

        /// <summary>지금 고른 것은 눌린 모양(주황).</summary>
        void MarkCurrent()
        {
            foreach (var (b, sky, v) in choices)
            {
                bool on = sky ? (int)SeasonLook.SkyTheme == v : (int)SeasonLook.GroundTheme == v;
                if (NewUi.On) NewUi.SetSelected(b, on);
                else UiKit.SetPressed(b, on);
            }
            foreach (var (b, get, v) in volChoices)
            {
                // 지금 값에 가장 가까운 단계
                float cur = get();
                bool on = System.Array.TrueForAll(Levels, l => Mathf.Abs(l.value - cur) >= Mathf.Abs(v - cur) - 1e-4f);
                if (NewUi.On) NewUi.SetSelected(b, on);
                else UiKit.SetPressed(b, on);
            }
        }

        void Toggle()
        {
            bool open = panel.style.display == DisplayStyle.None;
            panel.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            HudIcons.SetOn(button, open);
            if (open) MarkCurrent();
        }

        void Update()
        {
            // 아이콘 줄 맨 끝에 끼움(다른 컴포넌트가 줄을 만든 뒤)
            if (!placed && button != null && Time.frameCount > 2)
            {
                TopRightButtons.Bar(GetComponent<UIDocument>().rootVisualElement).Add(button);
                placed = true;
            }
        }
    }
}
