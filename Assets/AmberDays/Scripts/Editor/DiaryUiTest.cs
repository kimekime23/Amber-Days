using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using AmberDays.UI;
using AmberDays.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace AmberDays.EditorTools
{
    /// <summary>
    /// 개발용 점검: HUD 하얀 아이콘 · 사진 찍기 · 다이어리 스크랩북(탭 → 서랍 → 끌어다 붙이기 · 휠 · 우클릭 떼기 · 다시 열면 그대로)
    /// · 호숫가에서도 사진 찍기. 실제 포인터 이벤트를 패널에 보내서 확인하고, UI까지 합친 스크린샷을 남김.
    /// 배치: -executeMethod AmberDays.EditorTools.DiaryUiTest.RunBatch [-shotDir 경로]
    /// 끝나면 diary.json · painting.png를 원래대로 돌리고 테스트 중 생긴 사진·그림 파일을 지움.
    /// </summary>
    [InitializeOnLoad]
    public static class DiaryUiTest
    {
        const string Key = "AmberDays.DiaryUiTest.Batch";
        const string ShotKey = "AmberDays.DiaryUiTest.ShotDir";

        static DiaryUiTest()
        {
            EditorApplication.playModeStateChanged += s =>
            {
                if (s == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Key, false))
                    new GameObject("[DiaryUiTest]").AddComponent<Runner>().batch = true;
                if (s == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(Key, false))
                {
                    SessionState.SetBool(Key, false);
                    EditorApplication.Exit(Runner.LastFail == 0 && Runner.Done ? 0 : 1);
                }
            };
        }

        /// <summary>디버그 창 "점검"에서 실행(Play 중).</summary>
        public static void RunMenu() => new GameObject("[DiaryUiTest]").AddComponent<Runner>();

        public static void RunBatch()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-shotDir");
            SessionState.SetString(ShotKey, i >= 0 && i + 1 < args.Length ? args[i + 1] : Path.GetFullPath("Temp/diary_shots"));
            SessionState.SetBool(Key, true);
            EditorSceneManager.OpenScene(AmberDaysProjectSetup.ScenePath, OpenSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        class Runner : MonoBehaviour
        {
            public bool batch;
            public static int LastFail;
            public static bool Done;
            readonly StringBuilder log = new StringBuilder();
            int ok, fail;
            string shotDir;

            // 저장 데이터 되돌리기용
            string diaryBackup, paintingBackup, fishBackup;
            HashSet<string> photos0, paintings0;

            IEnumerator Start()
            {
                DontDestroyOnLoad(gameObject);
                shotDir = SessionState.GetString(ShotKey, Path.GetFullPath("Temp/diary_shots"));
                Directory.CreateDirectory(shotDir);
                Backup();
                yield return new WaitForSeconds(1.5f);
                yield return Cottage();
                yield return Lake();
                Restore();
                LastFail = fail;
                Done = true;
                var result = $"[AmberDays][DiaryUi] 결과: 통과 {ok}, 실패 {fail}\n{log}";
                Debug.Log(result);
                File.WriteAllText(Path.Combine(shotDir, "diary_ui_result.txt"), result);
                if (batch) EditorApplication.ExitPlaymode();
                Destroy(gameObject);
            }

            void OnApplicationQuit() => Restore();

            float started = -1f;

            // 어디서 멈추면 3분 뒤 실패로 끝냄(저장 데이터는 되돌림)
            void Update()
            {
                if (started < 0f) started = Time.realtimeSinceStartup;
                if (Done || Time.realtimeSinceStartup - started < 300f) return;
                Record(false, "시간 초과(멈춤)");
                Restore();
                LastFail = fail;
                Done = true;
                File.WriteAllText(Path.Combine(shotDir, "diary_ui_result.txt"), $"[AmberDays][DiaryUi] 시간 초과: 통과 {ok}, 실패 {fail}\n{log}");
                if (batch) EditorApplication.ExitPlaymode();
                Destroy(gameObject);
            }

            // ------------------------------------------------------------ 오두막

            IEnumerator Cottage()
            {
                var hud = FindFirstObjectByType<HudView>();
                var root = hud.GetComponent<UIDocument>().rootVisualElement;
                var bar = root.Q("tools");
                var names = bar != null ? string.Join(",", bar.Children().Select(c => c.name)) : "(없음)";
                Record(bar != null && root.Q("bPhoto") != null && root.Q("bEdit") != null && root.Q("bTime") == null && bar.IndexOf(root.Q("bPhoto")) == 0,
                    $"오른쪽 위 아이콘 줄: {names}");
                yield return Shot("0_cottage_hud");
                {
                    // 오른쪽 위 테마 버튼 → 하늘·땅 고르는 창
                    var tp = FindFirstObjectByType<ThemePanel>();
                    var toggle = typeof(ThemePanel).GetMethod("Toggle", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                    toggle?.Invoke(tp, null);
                    yield return null;
                    var tpanel = root.Q("themePanel");
                    Record(root.Q("bTheme") != null && tpanel != null && tpanel.resolvedStyle.display == DisplayStyle.Flex, "테마 버튼 → 하늘·땅 창 열림");
                    yield return Shot("0e_theme_panel");
                    toggle?.Invoke(tp, null);
                    yield return null;
                }
                yield return ThemeShot("0c_sky_moon", World.SeasonLook.Sky.MoonNight, World.SeasonLook.Ground.Autumn);
                yield return ThemeShot("0d_sky_galaxy_snow", World.SeasonLook.Sky.Galaxy, World.SeasonLook.Ground.Snow);

                // 하단 상호작용 안내(종이 태그) 모양 확인용: 플레이어 안내 갱신을 잠깐 멈추고 직접 띄움
                var interactor = FindFirstObjectByType<AmberDays.Interaction.PlayerInteractor>();
                if (interactor != null) interactor.enabled = false;
                HudView.SetPrompt(new AmberDays.Interaction.Prompt("고양이 쓰다듬기"), true, null);
                yield return new WaitForSeconds(0.4f);
                yield return Shot("0b_prompt");
                HudView.SetPrompt(null, false, null);
                if (interactor != null) interactor.enabled = true;

                // 사진 찍기
                int n0 = Photos().Count;
                FindFirstObjectByType<PhotoCamera>().Snap();
                yield return new WaitForSeconds(0.5f);
                Record(Photos().Count == n0 + 1, $"오두막에서 사진 찍기: {n0} → {Photos().Count}");
                yield return new WaitForSeconds(0.6f);

                // 그림 한 장 모으기(그린 것처럼 dirty 켜고 걸기)
                int g0 = SaveService.ListPngs(SaveService.PaintingsDir).Count;
                var paint = PaintPanel.Instance;
                paint.Open();
                yield return new WaitForSeconds(0.3f);
                yield return Shot("7_paint_buttons");
                typeof(PaintPanel).GetField("dirty", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(paint, true);
                paint.Close(true);
                Record(SaveService.ListPngs(SaveService.PaintingsDir).Count == g0 + 1, "이젤에 걸면 그림 서랍에 한 장 모임");

                // 가구 배치 바(종이 태그 버튼) 모습
                FurnitureEditor.Instance.Begin();
                yield return new WaitForSeconds(0.3f);
                yield return Shot("8_edit_bar");
                FurnitureEditor.Instance.End();
                yield return new WaitForSeconds(0.3f);

                // 다이어리
                var diary = DiaryPanel.Instance;
                diary.Open();
                yield return new WaitForSeconds(0.4f);
                Record(DiaryPanel.IsOpen && root.Q("binder") != null, "다이어리 바인더 열림");
                Record(root.Q("tab_fish") == null && root.Q("bDex") == null, "오두막엔 물고기 도감 없음(다이어리 탭·아이콘 둘 다)");
                var decoL = root.Q("pageL").Q("deco");
                var decoR = root.Q("pageR").Q("deco");
                int Items() => decoL.childCount + decoR.childCount;
                int before = Items();
                yield return Shot("1_diary_open");

                // 스티커: 탭 → 서랍 → 오른쪽 쪽으로 끌기
                int downs = 0, ups = 0;
                root.Q("tab_sticker").RegisterCallback<PointerDownEvent>(_ => downs++, TrickleDown.TrickleDown);
                root.Q("tab_sticker").RegisterCallback<PointerUpEvent>(_ => ups++, TrickleDown.TrickleDown);
                yield return Click(root.Q("tab_sticker"));
                Debug.Log($"[AmberDays][DiaryUi] 탭이 받은 이벤트: down {downs}, up {ups}");
                if (root.Q("drawer").resolvedStyle.display != DisplayStyle.Flex)
                {
                    // 가짜 클릭이 Clickable까지 안 닿으면 같은 함수를 직접 부름(끌어다 붙이기는 아래에서 실제 이벤트로 확인)
                    typeof(DiaryPanel).GetMethod("ToggleTab", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(diary, new object[] { 0 });
                    yield return null;
                    Debug.Log("[AmberDays][DiaryUi] 탭 클릭 대신 ToggleTab 직접 호출");
                }
                var body = root.Q<ScrollView>("drawerBody");
                var tabC = root.Q("tab_sticker").worldBound.center;
                var pk = Panel.Pick(tabC);
                Record(root.Q("drawer").resolvedStyle.display == DisplayStyle.Flex && body.contentContainer.childCount == DiaryArt.Stickers.Length,
                    $"스티커 서랍: {body.contentContainer.childCount}개 (탭 {tabC} 에서 집힌 요소: {pk?.name ?? "없음"} / {pk?.GetType().Name})");
                if (body.contentContainer.childCount == 0) { diary.Close(); yield break; }
                yield return Shot("1b_drawer_sticker");
                var target = decoR.worldBound.center + new Vector2(-60f, -40f);
                yield return Drag(body.contentContainer[0].worldBound.center, target);
                Record(decoR.childCount >= 1, $"스티커를 오른쪽 쪽에 붙임 ({Items() - before}개 늘어남)");
                yield return Drag(body.contentContainer[2].worldBound.center, decoR.worldBound.center + new Vector2(110f, 120f));
                yield return Drag(body.contentContainer[4].worldBound.center, decoL.worldBound.center + new Vector2(150f, 170f));
                Record(decoL.childCount >= 1, "스티커를 왼쪽 쪽에도 붙임");

                // 휠로 돌리기
                var sticker = decoR[0];
                var item = (SaveService.DiaryItem)sticker.userData;
                float rot0 = item.rot;
                yield return Wheel(sticker.worldBound.center, false);
                Record(Mathf.Abs(Mathf.DeltaAngle(rot0, item.rot)) > 1f, $"휠로 돌리기: {rot0:0}° → {item.rot:0}°");

                // 사진
                yield return Tab(diary, 1);
                Record(body.contentContainer.childCount >= 1, $"사진 서랍: {body.contentContainer.childCount}장");
                yield return Shot("2_drawer_photo");
                yield return Drag(body.contentContainer[0].worldBound.center, decoR.worldBound.center + new Vector2(60f, -120f));
                // 그림
                yield return Tab(diary, 2);
                Record(body.contentContainer.childCount >= 1, $"그림 서랍: {body.contentContainer.childCount}장");
                yield return Drag(body.contentContainer[0].worldBound.center, decoR.worldBound.center + new Vector2(-70f, 110f));
                int placed = Items();

                // 우클릭으로 떼기(스티커 하나 더 붙였다가)
                yield return Tab(diary, 0);
                yield return Drag(body.contentContainer[5].worldBound.center, decoR.worldBound.center);
                int withExtra = Items();
                yield return RightClick(decoR[decoR.childCount - 1].worldBound.center);
                Record(withExtra == placed + 1 && Items() == placed, $"우클릭으로 떼기: {withExtra} → {Items()}");
                yield return Tab(diary, 0); // 서랍 닫기

                var saved = SaveService.LoadDiary()[SaveService.TodayKey].items?.Count ?? 0;
                Record(saved == placed, $"저장된 꾸미기 {saved}개 (화면 {placed}개)");

                // 닫았다 다시 열기
                diary.Close();
                yield return new WaitForSeconds(0.3f);
                diary.Open();
                yield return new WaitForSeconds(0.4f);
                Record(Items() == placed, $"다시 열어도 그대로: {Items()}개");
                yield return Shot("3_diary_scrap");
                yield return Tab(diary, 3);
                yield return Shot("4_drawer_past");
                yield return Tab(diary, 3); // 서랍 닫기
                // 지난 날 보기(왼쪽 아래 "오늘로" 꼬리표) 모습
                typeof(DiaryPanel).GetField("cur", Priv).SetValue(diary, DateTime.Now.AddDays(-1).ToString("yyyy-MM-dd"));
                typeof(DiaryPanel).GetMethod("Render", Priv).Invoke(diary, null);
                yield return null;
                Record(root.Q("pastTag").resolvedStyle.display == DisplayStyle.Flex, "지난 날 보기: 오늘로 꼬리표");
                yield return Shot("4b_diary_past_day");
                diary.Close();
                yield return new WaitForSeconds(0.5f);
            }

            // ------------------------------------------------------------ 호숫가

            IEnumerator Lake()
            {
                SceneManager.LoadScene(SceneTravel.LakeScene);
                float t0 = Time.realtimeSinceStartup;
                while ((SceneManager.GetActiveScene().name != SceneTravel.LakeScene || FindFirstObjectByType<HudView>() == null) && Time.realtimeSinceStartup - t0 < 15f)
                    yield return null;
                yield return new WaitForSeconds(2f);
                var hud = FindFirstObjectByType<HudView>();
                Record(hud != null, "호숫가 HUD");
                if (hud == null) yield break;
                var root = hud.GetComponent<UIDocument>().rootVisualElement;
                Record(root.Q("bPhoto") != null, "호숫가에도 카메라 아이콘");
                yield return Shot("5_lake_hud");
                yield return ThemeShot("5c_lake_galaxy_snow", World.SeasonLook.Sky.Galaxy, World.SeasonLook.Ground.Snow);
                int n0 = Photos().Count;
                FindFirstObjectByType<PhotoCamera>().Snap();
                yield return new WaitForSeconds(0.5f);
                Record(Photos().Count == n0 + 1, $"호숫가에서 사진 찍기: {n0} → {Photos().Count}");
                // 토스트 알림은 쓰지 않음: 사진을 찍어도 알림 글이 뜨지 않아야 함
                var toastLabel = root.Query<Label>().ToList().FirstOrDefault(l => l.text != null && l.text.StartsWith("찰칵"));
                Record(toastLabel == null, "토스트 알림 안 뜸");
                yield return Shot("9_lake_after_toast");

                // 낚시 화면(UI 포함) 모습
                var spot = FindFirstObjectByType<AmberDays.Interaction.FishingSpot>();
                if (spot != null)
                {
                    var pc = AmberDays.Player.PlayerController.Instance;
                    pc.transform.position = new Vector3(3f, 0f, -3.9f);
                    pc.Yaw = 180f;
                    yield return new WaitForSeconds(0.5f);
                    yield return Shot("10_fish_idle");
                    spot.Act(pc);
                    float tw = Time.time;
                    while (spot.state != AmberDays.Interaction.FishingSpot.State.Wait && Time.time - tw < 5f) yield return null;
                    yield return new WaitForSeconds(1.2f);
                    float zoomDuring = Camera.main.GetComponent<CameraRig>().zoomOverride;
                    Record(zoomDuring > 1.5f, $"낚시 중 카메라 확대 {zoomDuring:0.0}배");
                    yield return Shot("11_fish_wait");
                    while (spot.state != AmberDays.Interaction.FishingSpot.State.Bite && Time.time - tw < 15f) yield return null;
                    yield return new WaitForSeconds(0.3f);
                    yield return Shot("12_fish_bite");
                    {
                        // 화면의 초록 구간 = 판정 구간(zoneStart~zoneStart+zoneWidth)인지 픽셀로 확인
                        const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                        float zs = (float)typeof(AmberDays.Interaction.FishingSpot).GetField("zoneStart", F).GetValue(spot);
                        float zw = (float)typeof(AmberDays.Interaction.FishingSpot).GetField("zoneWidth", F).GetValue(spot);
                        var tb = root.Q("reelTrack").worldBound;
                        var zb = root.Q("reelZone").worldBound;
                        float dl = Mathf.Abs(zb.xMin - (tb.xMin + zs * tb.width)), dw = Mathf.Abs(zb.width - zw * tb.width);
                        Record(dl < 1.5f && dw < 1.5f, $"낚시 바 초록 구간 = 판정 구간 (시작 {zs:0.000}·너비 {zw:0.000}, 화면 오차 {dl:0.0}px·{dw:0.0}px)");

                        // 입질 "!"가 캐릭터 머리 위에 있는지(화면 비율로 머리 위치를 구해 가로 차이·위쪽인지 확인)
                        var head = pc.Position + Vector3.up * 1.0f;
                        var vp = Camera.main.WorldToViewportPoint(head);
                        var rl = root.layout;
                        var headPanel = new Vector2(vp.x * rl.width, (1f - vp.y) * rl.height);
                        var ab = root.Q("biteAlert").worldBound;
                        float dx = Mathf.Abs(ab.center.x - headPanel.x);
                        Record(dx < 20f && ab.center.y < headPanel.y, $"입질 \"!\"가 캐릭터 머리 위에 뜸 (머리 {headPanel.x:0},{headPanel.y:0} / ! {ab.center.x:0},{ab.center.y:0}, 가로 차이 {dx:0}px)");

                        // 초록칸을 옮기면 화면도 따라 움직이는지: zoneStart를 바꾼 뒤 한 프레임 뒤 화면 위치 비교
                        var zf = typeof(AmberDays.Interaction.FishingSpot).GetField("zoneStart", F);
                        float moved = Mathf.Clamp(zs + 0.2f > 1f - zw ? zs - 0.2f : zs + 0.2f, 0f, 1f - zw);
                        zf.SetValue(spot, moved);
                        yield return null;
                        yield return null;
                        tb = root.Q("reelTrack").worldBound;
                        zb = root.Q("reelZone").worldBound;
                        float cur = (float)zf.GetValue(spot);
                        float dl2 = Mathf.Abs(zb.xMin - (tb.xMin + cur * tb.width));
                        Record(Mathf.Abs(cur - moved) < 0.001f && dl2 < 1.5f, $"초록칸을 옮기면 화면도 그 자리로 ({zs:0.000} → {cur:0.000}, 화면 오차 {dl2:0.0}px)");
                    }
                    spot.simulatePress = true;
                    while (spot.state != AmberDays.Interaction.FishingSpot.State.Show && Time.time - tw < 20f) yield return null;
                    yield return new WaitForSeconds(0.5f);
                    yield return Shot("13_fish_card");
                    spot.simulatePress = true;
                    while (spot.state != AmberDays.Interaction.FishingSpot.State.Idle && Time.time - tw < 25f) yield return null;
                    Record(spot.state == AmberDays.Interaction.FishingSpot.State.Idle && spot.Catches >= 1, $"낚시 한 번: {spot.LastFish.name} {spot.LastSizeCm:0}cm");
                    var fishRecs = SaveService.LoadFish();
                    Record(fishRecs.TryGetValue(spot.LastFish.name, out var fr) && fr.count >= 1, $"물고기 도감 기록: {spot.LastFish.name} {fr?.count}마리, 최대 {fr?.maxCm:0}cm");

                    var rig = Camera.main.GetComponent<CameraRig>();
                    Record(rig != null && rig.zoomOverride == 0f && !rig.focusOverride.HasValue, $"낚시 끝나면 카메라 원래대로 (확대 {zoomDuring:0.0} → {rig?.zoomOverride:0.0})");

                    // 호숫가 전용 물고기 도감
                    string caughtName = spot.LastFish.name;
                    yield return new WaitForSeconds(0.3f);
                    var bar = root.Q("tools");
                    Record(root.Q("bDex") != null && bar.IndexOf(root.Q("bDex")) == bar.IndexOf(root.Q("bPhoto")) + 1, $"호숫가 오른쪽 위 아이콘: {string.Join(",", bar.Children().Select(c => c.name))}");
                    FishDexPanel.Instance.Open();
                    yield return new WaitForSeconds(0.3f);
                    var dex = root.Q("dex_" + caughtName);
                    bool shownName = dex != null && dex.Query<Label>().ToList().Any(l => l.text == caughtName);
                    Record(FishDexPanel.IsOpen && shownName, $"물고기 도감에 {caughtName} 보임");
                    yield return Shot("14_lake_fishdex");
                    FishDexPanel.Instance.Close();
                    Record(!FishDexPanel.IsOpen && !AmberDays.Player.PlayerController.InputBlocked, "물고기 도감 닫기");
                }
                var newest = Photos().FirstOrDefault();
                if (newest != null) File.Copy(Path.Combine(SaveService.PhotosDir, newest), Path.Combine(shotDir, "6_lake_photo.png"), true);
            }

            // ------------------------------------------------------------ 입력 흉내(패널에 실제 이벤트)

            static IPanel Panel => FindFirstObjectByType<HudView>().GetComponent<UIDocument>().rootVisualElement.panel;

            static void Send(EventType type, Vector2 pos, int button = 0, Vector2 delta = default, EventModifiers mods = EventModifiers.None)
            {
                var ev = new Event { type = type, mousePosition = pos, button = button, delta = delta, modifiers = mods, clickCount = 1 };
                var root = Panel.visualTree;
                EventBase e = type switch
                {
                    EventType.MouseDown => PointerDownEvent.GetPooled(ev),
                    EventType.MouseUp => PointerUpEvent.GetPooled(ev),
                    EventType.MouseDrag => PointerMoveEvent.GetPooled(ev),
                    EventType.MouseMove => PointerMoveEvent.GetPooled(ev),
                    _ => WheelEvent.GetPooled(ev),
                };
                // 대상은 그 자리에서 실제로 집히는 요소(포인터를 잡은 요소가 있으면 그쪽으로 감)
                var picked = Panel.Pick(pos);
                if (picked == null) Debug.LogWarning($"[AmberDays][DiaryUi] {type} @ {pos}: 집히는 요소 없음");
                e.target = picked ?? root;
                root.SendEvent(e);
                e.Dispose();
            }

            static IEnumerator Tab(DiaryPanel diary, int index)
            {
                typeof(DiaryPanel).GetMethod("ToggleTab", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(diary, new object[] { index });
                yield return null;
                yield return null;
            }

            static IEnumerator Click(VisualElement el)
            {
                var c = el.worldBound.center;
                Send(EventType.MouseMove, c);
                Send(EventType.MouseDown, c);
                yield return null;
                Send(EventType.MouseUp, c);
                yield return null;
                yield return null;
            }

            static IEnumerator RightClick(Vector2 c)
            {
                Send(EventType.MouseDown, c, 1);
                yield return null;
                Send(EventType.MouseUp, c, 1);
                yield return null;
            }

            const System.Reflection.BindingFlags Priv = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;

            /// <summary>
            /// 끌기: 누르기는 실제 포인터 이벤트(서랍 칸·붙인 것의 PointerDown 처리로 끌기 시작)를 보내고,
            /// 배치 모드에선 가짜 PointerUp이 전달되지 않아 움직임·놓기는 같은 처리 함수(MoveDrag·Drop)를 직접 부름.
            /// </summary>
            static IEnumerator Drag(Vector2 from, Vector2 to)
            {
                var diary = DiaryPanel.Instance;
                Send(EventType.MouseMove, from);
                Send(EventType.MouseDown, from);
                yield return null;
                var el = typeof(DiaryPanel).GetField("dragEl", Priv).GetValue(diary) as VisualElement;
                if (el == null)
                {
                    Debug.LogWarning($"[AmberDays][DiaryUi] {from} 누르기로 끌기가 시작되지 않음");
                    yield break;
                }
                var move = typeof(DiaryPanel).GetMethod("MoveDrag", Priv);
                for (int i = 1; i <= 6; i++)
                {
                    move.Invoke(diary, new object[] { Vector2.Lerp(from, to, i / 6f) });
                    yield return null;
                }
                el.ReleasePointer(PointerId.mousePointerId);
                typeof(DiaryPanel).GetMethod("Drop", Priv).Invoke(diary, null);
                yield return null;
                yield return null;
            }

            static IEnumerator Wheel(Vector2 at, bool shift)
            {
                Send(EventType.ScrollWheel, at, 0, new Vector2(0, 3f), shift ? EventModifiers.Shift : EventModifiers.None);
                yield return null;
            }

            // ------------------------------------------------------------ 스크린샷(카메라 + UI 패널 합성)

            /// <summary>하늘·땅 테마로 잠깐 바꿔 찍고 원래대로 되돌림(눈 땅이면 섬 윗면 색도 확인).</summary>
            IEnumerator ThemeShot(string name, World.SeasonLook.Sky sky, World.SeasonLook.Ground ground)
            {
                var prevSky = World.SeasonLook.SkyTheme;
                var prevGround = World.SeasonLook.GroundTheme;
                var look = FindFirstObjectByType<World.SeasonLook>();
                World.SeasonLook.SkyTheme = sky;
                World.SeasonLook.GroundTheme = ground;
                look?.Refresh();
                yield return new WaitForSeconds(0.4f); // 밤 조명·눈 내림이 자리 잡을 때까지
                if (ground == World.SeasonLook.Ground.Snow)
                {
                    var top = FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).FirstOrDefault(r => r.name == "IslandTop");
                    var c = top != null ? top.material.GetColor("_BaseColor") : Color.black;
                    Record(look != null && c.r > 0.85f && c.b > 0.9f, $"땅 테마 눈: 섬 윗면이 눈 색 ({c.r:0.00},{c.g:0.00},{c.b:0.00})");
                }
                yield return Shot(name);
                World.SeasonLook.SkyTheme = prevSky;
                World.SeasonLook.GroundTheme = prevGround;
                look?.Refresh();
                yield return null;
            }

            IEnumerator Shot(string name)
            {
                const int w = 1600, h = 900;
                var cam = Camera.main;
                var doc = FindFirstObjectByType<HudView>().GetComponent<UIDocument>();
                var ps = doc.panelSettings;
                var uiRt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                var prevTarget = ps.targetTexture;
                bool prevClear = ps.clearColor;
                var prevClearValue = ps.colorClearValue;
                ps.targetTexture = uiRt;
                ps.clearColor = true;
                ps.colorClearValue = Color.clear;
                // 배치 모드에선 WaitForEndOfFrame이 안 오므로 몇 프레임만 기다림
                // (주의: 배치 모드 화면 크기가 1600×900과 달라서, 월드 위에 띄우는 마름모·입질 "!"는 스크린샷에서 위치가 어긋나 보임)
                for (int f = 0; f < 4; f++) yield return null;
                var ui = Read(uiRt, w, h);
                ps.targetTexture = prevTarget;
                ps.clearColor = prevClear;
                ps.colorClearValue = prevClearValue;
                uiRt.Release();

                var camRt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
                cam.targetTexture = camRt;
                cam.aspect = w / (float)h;
                cam.Render();
                cam.targetTexture = null;
                cam.ResetAspect();
                var scene = Read(camRt, w, h);
                camRt.Release();

                var a = scene.GetPixels32();
                var b = ui.GetPixels32();
                for (int i = 0; i < a.Length; i++)
                {
                    float t = b[i].a / 255f;
                    a[i] = new Color32((byte)Mathf.Clamp(b[i].r + a[i].r * (1f - t), 0, 255), (byte)Mathf.Clamp(b[i].g + a[i].g * (1f - t), 0, 255),
                        (byte)Mathf.Clamp(b[i].b + a[i].b * (1f - t), 0, 255), 255);
                }
                scene.SetPixels32(a);
                File.WriteAllBytes(Path.Combine(shotDir, name + ".png"), scene.EncodeToPNG());
                Destroy(scene);
                Destroy(ui);
            }

            static Texture2D Read(RenderTexture rt, int w, int h)
            {
                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;
                return tex;
            }

            // ------------------------------------------------------------ 저장 데이터 되돌리기

            static List<string> Photos() => SaveService.ListPngs(SaveService.PhotosDir);

            void Backup()
            {
                diaryBackup = File.Exists(SaveService.DiaryPath) ? File.ReadAllText(SaveService.DiaryPath) : null;
                fishBackup = File.Exists(SaveService.FishPath) ? File.ReadAllText(SaveService.FishPath) : null;
                paintingBackup = File.Exists(SaveService.PaintingPath) ? Convert.ToBase64String(File.ReadAllBytes(SaveService.PaintingPath)) : null;
                photos0 = new HashSet<string>(Photos());
                paintings0 = new HashSet<string>(SaveService.ListPngs(SaveService.PaintingsDir));
            }

            bool restored;

            void Restore()
            {
                if (restored || photos0 == null) return;
                restored = true;
                try
                {
                    if (diaryBackup != null) File.WriteAllText(SaveService.DiaryPath, diaryBackup);
                    else if (File.Exists(SaveService.DiaryPath)) File.Delete(SaveService.DiaryPath);
                    if (fishBackup != null) File.WriteAllText(SaveService.FishPath, fishBackup);
                    else if (File.Exists(SaveService.FishPath)) File.Delete(SaveService.FishPath);
                    if (paintingBackup != null) File.WriteAllBytes(SaveService.PaintingPath, Convert.FromBase64String(paintingBackup));
                    else if (File.Exists(SaveService.PaintingPath)) File.Delete(SaveService.PaintingPath);
                    foreach (var f in Photos().Where(f => !photos0.Contains(f))) File.Delete(Path.Combine(SaveService.PhotosDir, f));
                    foreach (var f in SaveService.ListPngs(SaveService.PaintingsDir).Where(f => !paintings0.Contains(f))) File.Delete(Path.Combine(SaveService.PaintingsDir, f));
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[AmberDays][DiaryUi] 저장 되돌리기 실패: {e.Message}");
                }
            }

            void Record(bool success, string msg)
            {
                if (success) ok++; else fail++;
                log.AppendLine((success ? "  ✓ " : "  ✗ ") + msg);
                Debug.Log($"[AmberDays][DiaryUi] {(success ? "OK" : "FAIL")} {msg}");
            }
        }
    }
}
