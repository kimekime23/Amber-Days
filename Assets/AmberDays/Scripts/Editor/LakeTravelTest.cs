using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using AmberDays.Interaction;
using AmberDays.Player;
using AmberDays.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace AmberDays.EditorTools
{
    /// <summary>
    /// 개발용 점검: 오두막 → 호숫가 이동 → 낚시 한 번(던지기·기다림·입질·잡기) → 오두막 복귀를 Play 중 자동으로 실행.
    /// 메뉴(Play 중) 또는 배치: -executeMethod AmberDays.EditorTools.LakeTravelTest.RunBatch [-shotDir 경로]
    /// 배치는 끝나면 결과를 Temp/lake_test_result.txt에 쓰고 에디터를 종료(실패 시 코드 1).
    /// 주의: 다이어리 스탬프(fish)가 실제로 기록됨.
    /// </summary>
    [InitializeOnLoad]
    public static class LakeTravelTest
    {
        const string Key = "AmberDays.LakeTravelTest.Batch";
        const string ShotKey = "AmberDays.LakeTravelTest.ShotDir";

        static LakeTravelTest()
        {
            EditorApplication.playModeStateChanged += s =>
            {
                if (s == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Key, false))
                    new GameObject("[LakeTest]").AddComponent<Runner>().batch = true;
                if (s == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(Key, false))
                {
                    SessionState.SetBool(Key, false);
                    EditorApplication.Exit(Runner.LastFail == 0 && Runner.Done ? 0 : 1);
                }
            };
        }

        [MenuItem("Amber Days/Dev/Run Lake Trip (Play)", priority = 401)]
        static void RunMenu() => new GameObject("[LakeTest]").AddComponent<Runner>();

        [MenuItem("Amber Days/Dev/Run Lake Trip (Play)", true)]
        static bool RunValidate() => Application.isPlaying;

        public static void RunBatch()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-shotDir");
            SessionState.SetString(ShotKey, i >= 0 && i + 1 < args.Length ? args[i + 1] : Path.GetFullPath("Temp/lake_shots"));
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

            IEnumerator Start()
            {
                DontDestroyOnLoad(gameObject);
                shotDir = SessionState.GetString(ShotKey, Path.GetFullPath("Temp/lake_shots"));
                Directory.CreateDirectory(shotDir);
                yield return new WaitForSeconds(1f);

                // 1) 오두막 → 호숫가
                Record(SceneManager.GetActiveScene().name == SceneTravel.CottageScene, $"시작 씬: {SceneManager.GetActiveScene().name}");
                var exit = FindPoint("lake_path");
                Record(exit != null, "오두막 출입 지점(lake_path)");
                if (exit != null)
                {
                    Shot("0_cottage_exit", exit.transform.position);
                    yield return Use(exit, "호숫가로 가기");
                    yield return WaitScene(SceneTravel.LakeScene);
                    var entry = Object.FindObjectsByType<SceneEntry>(FindObjectsSortMode.None).FirstOrDefault(e => e.id == "from_cottage");
                    var pp = PlayerController.Instance.Position;
                    Record(entry != null && Flat(pp - entry.transform.position).magnitude < 0.3f && !PlayerController.InputBlocked,
                        $"호숫가 도착 위치 ({pp.x:0.00},{pp.z:0.00}), 입력 막힘={PlayerController.InputBlocked}");
                    yield return new WaitForSeconds(1.5f);
                    Shot("1_lake_arrive", null);
                }

                // 2) 낚시 한 번
                var fishPoint = FindPoint("fishing");
                var spot = fishPoint != null ? fishPoint.GetComponent<FishingSpot>() : null;
                Record(spot != null, "낚시 지점");
                if (spot != null)
                {
                    int before = FishCount();
                    var p = PlayerController.Instance;
                    p.transform.position = new Vector3(3f, 0f, -3.9f);
                    p.Yaw = 180f;
                    yield return new WaitForSeconds(0.8f);
                    // 걷기 영역: 부두 위는 막히지 않고, 물 위는 막힘
                    Record(!CollisionWorld.Blocked(3f, -4.5f, 0.2f) && CollisionWorld.Blocked(6f, -5f, 0.2f), "걷기 영역(부두 OK, 물 막힘)");
                    yield return Use(fishPoint, "낚싯대 던지기", waitIdle: false);
                    yield return Until(() => spot.state == FishingSpot.State.Wait, 5f);
                    Record(spot.state == FishingSpot.State.Wait, "찌 던지기 → 기다림");
                    Shot("2_fishing_wait", new Vector3(3.3f, 0.5f, -5.6f), 3.2f);
                    yield return Until(() => spot.state == FishingSpot.State.Bite, 10f);
                    Record(spot.state == FishingSpot.State.Bite, "입질");
                    Shot("3_fishing_bite", new Vector3(3.3f, 0.5f, -5.6f), 3.2f);
                    yield return new WaitForSeconds(0.25f);
                    spot.simulatePress = true;
                    yield return Until(() => spot.state == FishingSpot.State.Show, 3f);
                    Record(spot.state == FishingSpot.State.Show, $"입질 타이밍 입력 → 잡음: {spot.LastFish.name} {spot.LastSizeCm:0}cm");
                    yield return new WaitForSeconds(0.6f);
                    Shot("4_fishing_catch", p.Position + Vector3.up * 0.6f, 2.6f);
                    spot.simulatePress = true;
                    yield return Until(() => spot.state == FishingSpot.State.Idle, 3f);
                    Record(spot.state == FishingSpot.State.Idle && spot.Catches == 1 && !PlayerController.InputBlocked && FishCount() == before + 1,
                        $"카드 닫기 → 끝: 잡은 수 {spot.Catches}, 다이어리 fish {before}→{FishCount()}");

                    // 실패 경로: 너무 일찍 당기기
                    yield return new WaitForSeconds(0.5f);
                    yield return Use(fishPoint, "낚싯대 던지기", waitIdle: false);
                    yield return Until(() => spot.state == FishingSpot.State.Wait, 5f);
                    spot.simulatePress = true;
                    yield return Until(() => spot.state == FishingSpot.State.Idle, 3f);
                    Record(spot.state == FishingSpot.State.Idle && spot.Catches == 1 && !PlayerController.InputBlocked, "너무 일찍 당기면 놓침");
                }

                // 3) 호숫가 → 오두막
                var back = FindPoint("cottage_path");
                Record(back != null, "돌아가기 지점(cottage_path)");
                if (back != null)
                {
                    yield return Use(back, "오두막으로 돌아가기");
                    yield return WaitScene(SceneTravel.CottageScene);
                    var entry = Object.FindObjectsByType<SceneEntry>(FindObjectsSortMode.None).FirstOrDefault(e => e.id == "from_lake");
                    var pp = PlayerController.Instance.Position;
                    Record(entry != null && Flat(pp - entry.transform.position).magnitude < 0.3f && !PlayerController.InputBlocked,
                        $"오두막 도착 위치 ({pp.x:0.00},{pp.z:0.00})");
                    yield return new WaitForSeconds(1.5f);
                    Shot("5_cottage_back", pp);
                }

                LastFail = fail;
                Done = true;
                var result = $"[AmberDays][Lake] 결과: 통과 {ok}, 실패 {fail}\n{log}";
                Debug.Log(result);
                File.WriteAllText(Path.Combine(shotDir, "lake_test_result.txt"), result);
                if (batch) EditorApplication.ExitPlaymode();
                Destroy(gameObject);
            }

            static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

            static InteractionPoint FindPoint(string target) =>
                Object.FindObjectsByType<InteractionPoint>(FindObjectsSortMode.None).FirstOrDefault(i => i.targetName == target);

            static int FishCount()
            {
                var all = SaveService.LoadDiary();
                return all.Values.Sum(e => e.ev != null && e.ev.TryGetValue("fish", out var n) ? n : 0);
            }

            IEnumerator Use(InteractionPoint ip, string expect, bool waitIdle = true)
            {
                var p = PlayerController.Instance;
                var pi = p.GetComponent<PlayerInteractor>();
                pi.Refresh();
                var tp = Flat(ip.transform.position);
                if (Flat(p.Position - tp).magnitude > ip.reach * 0.8f)
                {
                    var dir = Flat(p.Position - tp);
                    dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.back;
                    var q = tp + dir * Mathf.Min(0.6f, ip.reach * 0.6f);
                    CollisionWorld.Collide(ref q, 0.2f);
                    p.transform.position = q;
                }
                p.Yaw = Anim.YawTo(p.Position, tp);
                yield return null;
                yield return null;
                var pr = pi.CurrentPrompt;
                var text = pr.HasValue ? pr.Value.text + (pr.Value.disabled ? " (회색)" : "") : "(안내 없음)";
                bool good = pr.HasValue && !pr.Value.disabled && pr.Value.text.Contains(expect) && pi.CurrentPoint == ip;
                Record(good, $"{ip.targetName}: 기대 '{expect}' / 실제 '{text}'");
                if (!good) yield break;
                pi.Interact();
                if (waitIdle)
                {
                    float t0 = Time.time;
                    while (p != null && p.Busy && Time.time - t0 < 5f) yield return null;
                }
            }

            IEnumerator WaitScene(string name)
            {
                float t0 = Time.realtimeSinceStartup;
                while ((SceneManager.GetActiveScene().name != name || SceneTravel.Traveling || PlayerController.Instance == null) && Time.realtimeSinceStartup - t0 < 15f)
                    yield return null;
                Record(SceneManager.GetActiveScene().name == name && !SceneTravel.Traveling, $"씬 이동 → {name} ({Time.realtimeSinceStartup - t0:0.0}s)");
                yield return null;
            }

            static IEnumerator Until(Func<bool> cond, float timeout)
            {
                float t0 = Time.time;
                while (!cond() && Time.time - t0 < timeout) yield return null;
            }

            /// <summary>카메라 렌더를 PNG로(UI Toolkit 화면 안내는 안 찍힘). focus가 있으면 그 점을 가운데로.</summary>
            void Shot(string name, Vector3? focus, float ortho = 0f)
            {
                var cam = Camera.main;
                if (cam == null) return;
                var pos0 = cam.transform.position;
                float size0 = cam.orthographicSize;
                if (focus.HasValue) cam.transform.position = focus.Value - cam.transform.forward * 60f;
                if (ortho > 0f) cam.orthographicSize = ortho;
                const int w = 1600, h = 900;
                var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
                var prevAspect = cam.aspect;
                cam.targetTexture = rt;
                cam.aspect = w / (float)h;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                cam.targetTexture = null;
                RenderTexture.active = null;
                cam.aspect = prevAspect;
                cam.ResetAspect();
                cam.transform.position = pos0;
                cam.orthographicSize = size0;
                File.WriteAllBytes(Path.Combine(shotDir, name + ".png"), tex.EncodeToPNG());
                Destroy(tex);
                rt.Release();
            }

            void Record(bool success, string msg)
            {
                if (success) ok++; else fail++;
                log.AppendLine((success ? "  ✓ " : "  ✗ ") + msg);
                Debug.Log($"[AmberDays][Lake] {(success ? "OK" : "FAIL")} {msg}");
            }
        }
    }
}
