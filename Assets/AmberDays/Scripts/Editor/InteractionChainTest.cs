using System.Collections;
using System.Linq;
using System.Text;
using AmberDays.Interaction;
using AmberDays.Player;
using UnityEditor;
using UnityEngine;

namespace AmberDays.EditorTools
{
    /// <summary>
    /// 개발용 점검(4단계 완료 확인): Play 중 메뉴 실행 → 플레이어를 각 대상 옆으로 옮겨 안내 문구를 확인하고
    /// 실제 E 입력과 같은 경로(PlayerInteractor.Interact)로 실행. 결과는 콘솔에 [Chain] 로그.
    /// 순서: 장작 → 불 넣기 → 불 피우기 → 고구마 → 굽기 → 먹기 → 머그 마시기 → 차 끓이기 → 앉기·일어나기 → 눕기·일어나기 → 간식 → 고양이 간식 → 쓰다듬기
    /// 주의: 다이어리 스탬프가 실제로 기록됨.
    /// </summary>
    public static class InteractionChainTest
    {
        [MenuItem("Amber Days/Dev/Run Interaction Chain (Play)", priority = 400)]
        static void RunMenu()
        {
            if (!Application.isPlaying)
            {
                Debug.LogWarning("[AmberDays][Chain] Play 모드에서 실행하세요");
                return;
            }
            new GameObject("[ChainTest]").AddComponent<Runner>();
        }

        [MenuItem("Amber Days/Dev/Run Interaction Chain (Play)", true)]
        static bool RunValidate() => Application.isPlaying;

        class Runner : MonoBehaviour
        {
            PlayerController p;
            PlayerInteractor pi;
            readonly StringBuilder log = new StringBuilder();
            int ok, fail;

            IEnumerator Start()
            {
                p = PlayerController.Instance;
                pi = p.GetComponent<PlayerInteractor>();
                pi.Refresh();
                yield return null;
                yield return Step("logs", 0, "장작 꺼내기", () => p.Held != null && p.Held.type == "log");
                yield return Step("fire", 0, "벽난로에 장작 넣기", () => p.Held == null && Fire().fuel >= 1f);
                yield return Step("logs", 0, "장작 꺼내기", () => p.Held != null);
                yield return Step("fire", 0, "벽난로에 장작 넣기", () => Fire().fuel >= 2f);
                yield return Step("fire", 0, "불 피우기", () => Fire().lit);
                yield return Step("sweetpotato", 0, "고구마 꺼내기", () => p.Held != null && p.Held.type == "sweetpotato");
                yield return Step("fire", 0, "굽기", () => p.Held != null && p.Held.cooked);
                yield return Held("먹기", () => p.Held == null);
                yield return Step("mug", 0, "마시기", () => true);
                yield return Step("kettle", 0, "주전자로 차 끓이기", () => FindObjectsByType<World.Mug>(FindObjectsSortMode.None).All(m => m.full));
                yield return Step("seat", 0, "앉기", () => p.Seat != null, seatName: "안락의자에 앉기");
                yield return Again("일어나기", () => p.Seat == null);
                yield return Step("seat", 0, "누워", () => p.IsLying, seatName: "침대에 누워 쉬기");
                yield return new WaitForSeconds(3f);
                yield return Again("일어나기", () => p.Seat == null);
                yield return Step("jar", 0, "고양이 간식 꺼내기", () => p.Held != null && p.Held.type == "treat");
                // 고양이가 높은 잠자리에 있으면 간식을 보고 내려와 따라올 때까지 기다림(5단계 follow)
                var cat = FindFirstObjectByType<Cat.CatBrain>();
                if (cat != null && cat.Elevation > 0.1f && cat.Spot != null && cat.Spot.approachPoint != null)
                {
                    var a = cat.Spot.approachPoint.position;
                    p.transform.position = new Vector3(a.x, 0f, a.z) + (new Vector3(a.x, 0f, a.z) - new Vector3(cat.Position.x, 0f, cat.Position.z)).normalized * 1.2f;
                }
                for (float w = 0f; cat != null && (cat.Elevation > 0.1f || cat.state == Cat.CatBrain.State.Jump) && w < 8f; w += Time.deltaTime)
                    yield return null;
                yield return Step("cat", 0, "간식 주기", () => p.Held == null);
                yield return new WaitForSeconds(3.5f);
                yield return Step("cat", 0, "쓰다듬기", () => true);
                // 나머지 상호작용
                yield return Step("chestnut", 0, "밤 꺼내기", () => p.Held != null);
                yield return Step("oven", 0, "오븐에", () => p.Held != null && p.Held.cooked);
                yield return Held("먹기", () => p.Held == null);
                yield return Step("curtain", 0, "커튼", () => true);
                yield return Step("curtain", 0, "커튼", () => true);
                yield return Step("shelf", 0, "책장에서 책 꺼내 보기", () => true);
                yield return Step("book", 0, "다이어리 펼치기", () => p.Reading && UI.DiaryPanel.IsOpen);
                yield return ClosePanel("다이어리 창 닫기 → 책 덮기", () => UI.DiaryPanel.Instance.Close(), () => !p.Reading && !UI.DiaryPanel.IsOpen);
                yield return Step("easel", 0, "이젤에서 그림 그리기", () => p.Painting && UI.PaintPanel.IsOpen);
                yield return ClosePanel("그림판 닫기", () => UI.PaintPanel.Instance.Close(true), () => !p.Painting && !UI.PaintPanel.IsOpen);
                yield return EditMode();
                yield return Step("marshmallow", 0, "마시멜로 꺼내기", () => p.Held != null);
                yield return Drop();
                Debug.Log($"[AmberDays][Chain] 결과: 통과 {ok}, 실패 {fail}\n{log}");
                Destroy(gameObject);
            }

            static World.FirePlace Fire() => FindFirstObjectByType<World.FirePlace>();

            InteractionPoint Find(string target, int index, string seatName)
            {
                var pts = FindObjectsByType<InteractionPoint>(FindObjectsSortMode.None).Where(i => i.targetName == target);
                if (seatName != null) pts = pts.Where(i => i.seat != null && i.seat.displayName == seatName);
                return pts.OrderBy(i => i.name).Skip(index).FirstOrDefault();
            }

            IEnumerator Step(string target, int index, string expect, System.Func<bool> check, string seatName = null)
            {
                var ip = Find(target, index, seatName);
                if (ip == null) { Record(false, $"{target}: 지점 없음"); yield break; }
                var tp = ip.transform.position;
                var flat = new Vector3(tp.x, 0f, tp.z);
                var dir = (Vector3.zero - flat).normalized;
                p.transform.position = flat + dir * 0.6f;
                p.Yaw = Anim.YawTo(p.transform.position, flat);
                yield return null;
                yield return null;
                yield return Fire(expect, check, target);
            }

            IEnumerator Again(string expect, System.Func<bool> check)
            {
                yield return null;
                yield return Fire(expect, check, "(제자리)");
            }

            IEnumerator Held(string expect, System.Func<bool> check)
            {
                yield return null;
                yield return Fire(expect, check, "(손)");
            }

            IEnumerator Fire(string expect, System.Func<bool> check, string label)
            {
                var pr = pi.CurrentPrompt;
                var text = pr.HasValue ? pr.Value.text + (pr.Value.disabled ? " (회색)" : "") : "(안내 없음)";
                if (!pr.HasValue || pr.Value.disabled || !pr.Value.text.Contains(expect))
                {
                    var pos = p.transform.position;
                    var near = string.Join(", ", FindObjectsByType<InteractionPoint>(FindObjectsSortMode.None)
                        .Select(i => (i, d: Vector3.Distance(new Vector3(i.transform.position.x, 0f, i.transform.position.z), new Vector3(pos.x, 0f, pos.z))))
                        .OrderBy(x => x.d).Take(4).Select(x => $"{x.i.targetName}@{x.d:0.00}/{x.i.reach}"));
                    Record(false, $"{label}: 기대 '{expect}' / 실제 '{text}' · 위치 ({pos.x:0.00},{pos.y:0.00},{pos.z:0.00}) busy={p.Busy} held={p.Held?.type} seat={p.Seat?.displayName} · 가까운 지점 {near}");
                    yield break;
                }
                pi.Interact();
                float t0 = Time.time;
                while (p.Busy && Time.time - t0 < 15f) yield return null;
                yield return new WaitForSeconds(0.3f);
                Record(check(), $"{label}: '{text}' → {(check() ? "OK" : "결과 확인 실패")} ({Time.time - t0:0.0}s)");
            }

            /// <summary>창(다이어리·그림판)을 닫는 버튼과 같은 경로로 닫고, 이어지는 행동이 끝날 때까지 기다림.</summary>
            IEnumerator ClosePanel(string label, System.Action close, System.Func<bool> check)
            {
                if (UI.DiaryPanel.Instance == null || UI.PaintPanel.Instance == null) { Record(false, $"{label}: 창 컴포넌트 없음(Build Room From Layout 다시 실행)"); yield break; }
                close();
                float t0 = Time.time;
                yield return null;
                while (p.Busy && Time.time - t0 < 5f) yield return null;
                yield return new WaitForSeconds(0.3f);
                Record(check() && !PlayerController.InputBlocked, $"{label}: {(check() ? "OK" : "결과 확인 실패")}");
            }

            /// <summary>가구 배치: 켜기 → 작은 탁자를 옮기고 돌림 → 처음 배치로는 누르지 않고 완료 → 저장 확인 → 원래대로.</summary>
            IEnumerator EditMode()
            {
                var ed = UI.FurnitureEditor.Instance;
                var f = World.FurnitureRegistry.Get("sidetable");
                if (ed == null || f == null) { Record(false, "가구 배치: 편집기나 작은 탁자 없음"); yield break; }
                var pos0 = f.transform.position;
                float yaw0 = f.YawDeg;
                ed.Begin();
                yield return null;
                bool began = UI.FurnitureEditor.Active && PlayerController.InputBlocked;
                f.SetPose(pos0 + new Vector3(-0.5f, 0f, 0.3f), yaw0 + 45f);
                ed.End();
                yield return null;
                var saved = SaveService.LoadLayout();
                bool ok = began && !UI.FurnitureEditor.Active && !PlayerController.InputBlocked &&
                          saved.TryGetValue("sidetable", out var v) && Mathf.Abs(v[0] - (pos0.x - 0.5f)) < 0.01f;
                Record(ok, $"가구 배치: 켜기 {began}, 저장 {(saved.ContainsKey("sidetable") ? "있음" : "없음")}");
                f.SetPose(pos0, yaw0);
                ed.Begin();
                ed.End();
            }

            IEnumerator Drop()
            {
                p.Drop();
                yield return null;
                Record(p.Held == null, "Q 내려놓기");
            }

            void Record(bool success, string msg)
            {
                if (success) ok++; else fail++;
                log.AppendLine((success ? "  ✓ " : "  ✗ ") + msg);
                Debug.Log($"[AmberDays][Chain] {(success ? "OK" : "FAIL")} {msg}");
            }
        }
    }
}
