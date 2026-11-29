using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace AmberDays.UI
{
    /// <summary>
    /// 우측 상단 아이콘: 가구 배치(FurnitureEditor 켜기·끄기), 시간(누르면 다음 시간대로).
    /// 배경 없는 하얀 아이콘(HudIcons). 카메라 아이콘은 PhotoCamera가 같은 줄("tools") 맨 앞에 끼워 넣음.
    /// 글꼴: 아직 Jua/Gaegu 파일이 없어 OS 글꼴(맑은 고딕)을 동적으로 씀.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class TopRightButtons : MonoBehaviour
    {
        public TimeOfDay time;
        [Tooltip("비워 두면 OS 글꼴(Malgun Gothic)을 씀")]
        public FontAsset font;

        Label timeLabel;
        VisualElement sunIcon, moonIcon, editBtn;
        string lastText;
        bool lastEdit;

        public static FontAsset ResolveFont(FontAsset preferred)
        {
            if (preferred != null) return preferred;
            foreach (var family in new[] { "Malgun Gothic", "맑은 고딕", "Apple SD Gothic Neo", "Noto Sans CJK KR" })
            {
                var f = FontAsset.CreateFontAsset(family, "Regular");
                if (f != null) return f;
            }
            return null;
        }

        /// <summary>오른쪽 위 아이콘 줄. 없으면 만듦(호숫가처럼 이 컴포넌트가 없는 씬에서도 PhotoCamera가 씀).</summary>
        public static VisualElement Bar(VisualElement root)
        {
            var bar = root.Q("tools");
            if (bar != null) return bar;
            bar = new VisualElement { name = "tools", pickingMode = PickingMode.Ignore };
            bar.style.position = Position.Absolute;
            bar.style.right = 12;
            bar.style.top = 10;
            bar.style.flexDirection = FlexDirection.Row;
            root.Add(bar);
            return bar;
        }

        void OnEnable()
        {
            if (time == null) time = TimeOfDay.Instance != null ? TimeOfDay.Instance : FindFirstObjectByType<TimeOfDay>();
            var root = GetComponent<UIDocument>().rootVisualElement;
            root.pickingMode = PickingMode.Ignore;
            var f = ResolveFont(font);
            if (f != null) root.style.unityFontDefinition = FontDefinition.FromSDFFont(f);

            var bar = Bar(root);
            editBtn = HudIcons.Button("bEdit", "가구 배치", "가구를 골라 옮기거나 돌려요",
                () => FurnitureEditor.Instance?.Toggle(), out _, ("icoEdit", HudIcons.Chair));
            bar.Add(editBtn);

            var timeButton = HudIcons.Button("bTime", "낮 3:00", "다음 시간대로 넘기기",
                () => time?.NextPhase(), out timeLabel, ("icoSun", HudIcons.Sun), ("icoMoon", HudIcons.Moon));
            sunIcon = timeButton.Q("icoSun");
            moonIcon = timeButton.Q("icoMoon");
            timeLabel.name = "tTime";
            bar.Add(timeButton);
        }

        void Update()
        {
            bool edit = FurnitureEditor.Active;
            if (editBtn != null && edit != lastEdit)
            {
                lastEdit = edit;
                HudIcons.SetOn(editBtn, edit);
            }
            if (time == null || timeLabel == null) return;
            var text = time.ClockLabel;
            if (text != lastText)
            {
                lastText = text;
                timeLabel.text = text;
            }
            bool day = time.Up > 0.5f;
            sunIcon.style.display = day ? DisplayStyle.Flex : DisplayStyle.None;
            moonIcon.style.display = day ? DisplayStyle.None : DisplayStyle.Flex;
        }
    }
}
