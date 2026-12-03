using System.IO;
using UnityEditor;
using UnityEngine;

namespace AmberDays.EditorTools
{
    /// <summary>
    /// 개발용 기능을 한곳에 모은 디버그 창. 상단 메뉴는 "Amber Days/디버그 창" 하나만 둠.
    /// 새 개발 기능은 [MenuItem]을 늘리지 말고 여기에 버튼으로 추가할 것.
    /// </summary>
    public class AmberDaysDebugWindow : EditorWindow
    {
        Vector2 scroll;

        [MenuItem("Amber Days/디버그 창", priority = 0)]
        static void Open() => GetWindow<AmberDaysDebugWindow>("Amber Days 디버그");

        void OnGUI()
        {
            bool playing = Application.isPlaying;
            scroll = EditorGUILayout.BeginScrollView(scroll);

            Section("UI 스타일(시험 적용)", $"지금: {(AmberDays.UI.NewUi.On ? "신규 시트 스타일" : "예전 스타일")} · HUD·상호작용 안내·알림·가구 배치·낚시 결과에만 적용, 바꾸면 다음 Play부터");
            Row((AmberDays.UI.NewUi.On ? "예전 스타일로 되돌리기" : "신규 스타일 켜기", () => AmberDays.UI.NewUi.On = !AmberDays.UI.NewUi.On));

            Section("하늘·땅 테마", $"하늘 {AmberDays.World.SeasonLook.SkyNames[(int)AmberDays.World.SeasonLook.SkyTheme]} · 땅 {AmberDays.World.SeasonLook.GroundNames[(int)AmberDays.World.SeasonLook.GroundTheme]} (시간대 그대로, Play 중에도 바로 반영)");
            void Refresh()
            {
                if (Application.isPlaying)
                    foreach (var s in Object.FindObjectsByType<AmberDays.World.SeasonLook>(FindObjectsSortMode.None)) s.Refresh();
            }
            var skyBtns = new (string, System.Action)[AmberDays.World.SeasonLook.SkyNames.Length];
            for (int i = 0; i < skyBtns.Length; i++)
            {
                int k = i;
                skyBtns[i] = ("하늘: " + AmberDays.World.SeasonLook.SkyNames[i], () => AmberDays.World.SeasonLook.SkyTheme = (AmberDays.World.SeasonLook.Sky)k);
            }
            Row(skyBtns);
            var groundBtns = new (string, System.Action)[AmberDays.World.SeasonLook.GroundNames.Length];
            for (int i = 0; i < groundBtns.Length; i++)
            {
                int k = i;
                groundBtns[i] = ("땅: " + AmberDays.World.SeasonLook.GroundNames[i], () => { AmberDays.World.SeasonLook.GroundTheme = (AmberDays.World.SeasonLook.Ground)k; Refresh(); });
            }
            Row(groundBtns);

            Section("씬 만들기", "편집 모드에서. 손으로 옮긴 가구 배치는 그대로 유지돼요.");
            using (new EditorGUI.DisabledScope(playing))
            {
                Row(("오두막 다시 만들기", SceneLayoutImporter.BuildMenu), ("호숫가 다시 만들기", LakeBuilder.BuildMenu));
                Row(("가구를 FBX로 교체", FbxFurnitureSwapper.SwapMenu), ("가구를 임시 모델로", FbxFurnitureSwapper.RevertMenu));
                Row(("새 가구만 교체(침대·스토브·안락의자·코코아 머그·장작)", FbxFurnitureSwapper.SwapNewModelsMenu), ("고른 가구만 FBX로 교체", FbxFurnitureSwapper.SwapSelectionMenu));
                Row(("오두막 씬 새로 만들기", AmberDaysProjectSetup.CreateCottageScene), ("호숫가 오솔길 만들기", LakeBuilder.RebuildCottageExitMenu));
            }

            Section("가구 배치", $"기억한 배치: {ManualPoseKeeper.ManualPath}");
            if (File.Exists(ManualPoseKeeper.ManualPath))
                EditorGUILayout.HelpBox(File.ReadAllText(ManualPoseKeeper.ManualPath), MessageType.None);
            using (new EditorGUI.DisabledScope(playing))
                Row(("기억한 배치로 되돌리기", ManualPoseKeeper.RestoreMenu));

            Section("시간", "재생 중이면 그 시간으로 넘기고, 편집 중이면 씬 조명만 맞춰요.");
            Row(("07:00 아침", () => TimeOfDayMenu.Set(7f)), ("12:00 낮", () => TimeOfDayMenu.Set(12f)), ("15:00 오후", () => TimeOfDayMenu.Set(15f)));
            Row(("17:30 저녁", () => TimeOfDayMenu.Set(17.5f)), ("22:00 밤", () => TimeOfDayMenu.Set(22f)));

            Section("점검", playing ? "결과는 콘솔에 나와요." : "Play를 누른 뒤 실행할 수 있어요.");
            using (new EditorGUI.DisabledScope(!playing))
            {
                Row(("상호작용 연쇄", InteractionChainTest.RunMenu), ("고양이 2분 방치", CatSoakTest.RunMenu));
                Row(("다이어리 UI", DiaryUiTest.RunMenu), ("호숫가 다녀오기", LakeTravelTest.RunMenu));
            }

            Section("빌드", "Build/Windows/AmberDays.exe");
            using (new EditorGUI.DisabledScope(playing))
                Row(("Windows 빌드", BuildTool.BuildMenu));

            Section("캐릭터", null);
            using (new EditorGUI.DisabledScope(playing))
            {
                Row(("플레이어 만들기", AmberGirlCharacterBuilder.Build), ("플레이어 검사", AmberGirlCharacterBuilder.WriteReport));
                Row(("고양이 만들기", CatCharacterBuilder.Build), ("고양이 검사", CatCharacterBuilder.WriteReport));
            }

            Section("FBX · 텍스처", null);
            using (new EditorGUI.DisabledScope(playing))
            {
                Row(("FBX 다시 임포트", FbxImportPostprocessor.ReimportModels), ("FBX 크기 로그", FbxImportPostprocessor.LogModelSizes));
                Row(("방 텍스처 다시 그리기", ProtoTextures.Regenerate));
            }

            EditorGUILayout.EndScrollView();
        }

        static void Section(string title, string hint)
        {
            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
            if (!string.IsNullOrEmpty(hint)) EditorGUILayout.LabelField(hint, EditorStyles.miniLabel);
        }

        static void Row(params (string label, System.Action action)[] buttons)
        {
            EditorGUILayout.BeginHorizontal();
            foreach (var (label, action) in buttons)
                if (GUILayout.Button(label, GUILayout.Height(24)))
                    EditorApplication.delayCall += () => action(); // 버튼 그리는 중에 씬을 바꾸지 않게 한 박자 뒤 실행
            EditorGUILayout.EndHorizontal();
        }
    }
}
