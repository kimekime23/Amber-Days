using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using AmberDays.Cat;
using AmberDays.World;
using UnityEditor;
using UnityEngine;

namespace AmberDays.EditorTools
{
    /// <summary>
    /// 개발용 점검(5단계 완료 확인): Play 중 메뉴 실행 → 고양이를 게임 시간 2분 방치(4배속, 실제 30초).
    /// 상태 변화, 잠든 자리, 점프, 끼임 재선택, 가구 안/범위 밖 침범, 한 상태에 오래 머문 시간을 [Cat] 로그로.
    /// 다양하게 보려고 잠자는 시간은 최대 8초로 줄여서 돌림(행동 규칙은 그대로).
    /// 이어서 잠자리 5곳을 하나씩 지정해 걸어가 자는지(높은 곳은 점프) 확인.
    /// </summary>
    public static class CatSoakTest
    {
        const float GameSeconds = 120f;
        const float Speed = 4f;

        [MenuItem("Amber Days/Dev/Run Cat Soak 2min (Play)", priority = 401)]
        static void RunMenu() => new GameObject("[CatSoak]").AddComponent<Runner>();

        [MenuItem("Amber Days/Dev/Run Cat Soak 2min (Play)", true)]
        static bool RunValidate() => Application.isPlaying;

        class Runner : MonoBehaviour
        {
            IEnumerator Start()
            {
                var cat = FindFirstObjectByType<CatBrain>();
                if (cat == null)
                {
                    Debug.LogWarning("[AmberDays][Cat] CatBrain 없음");
                    Destroy(gameObject);
                    yield break;
                }
                var log = new StringBuilder();
                var states = new Dictionary<CatBrain.State, float>();
                var slept = new List<string>();
                int jumps = 0, inside = 0, outOfBounds = 0;
                float longest = 0f, inState = 0f, maxDisplacementGap = 0f, sinceMove = 0f;
                var longestState = cat.state;
                var prev = cat.state;
                var lastPos = cat.Position;
                cat.JumpStarted += up => { jumps++; log.AppendLine($"  {Time.time:0.0}s 점프 {(up ? "올라감" : "내려옴")}"); };
                cat.Set(CatBrain.State.Idle, 1f); // 바로 움직이기 시작
                int repick0 = cat.StuckRepicks;

                float prevScale = Time.timeScale;
                Time.timeScale = Speed;
                float t0 = Time.time;
                while (Time.time - t0 < GameSeconds)
                {
                    yield return null;
                    float dt = Time.deltaTime;
                    if (cat.state != prev)
                    {
                        log.AppendLine($"  {Time.time - t0:0.0}s {prev} → {cat.state}{(cat.state == CatBrain.State.Sleep && cat.Spot != null ? " @" + cat.Spot.spotName : "")}");
                        if (cat.state == CatBrain.State.Sleep)
                        {
                            if (cat.Spot != null) slept.Add(cat.Spot.spotName);
                            if (cat.Timer > 8f) cat.Set(CatBrain.State.Sleep, 8f);
                        }
                        prev = cat.state;
                        inState = 0f;
                    }
                    inState += dt;
                    if (inState > longest) { longest = inState; longestState = cat.state; }
                    states[cat.state] = (states.TryGetValue(cat.state, out var v) ? v : 0f) + dt;

                    var p = cat.Position;
                    bool grounded = cat.state != CatBrain.State.Jump && cat.Elevation < 0.1f;
                    if (grounded && CollisionWorld.Blocked(p.x, p.z, 0.02f))
                    {
                        var b = CollisionWorld.Bounds;
                        if (p.x < b.xMin || p.x > b.xMax || p.z < b.yMin || p.z > b.yMax) outOfBounds++;
                        else inside++;
                    }
                    // 걷는 상태에서 위치가 안 바뀐 최장 시간
                    bool walking = cat.state == CatBrain.State.Wander || cat.state == CatBrain.State.ToSleep;
                    if (walking && Vector3.Distance(p, lastPos) < dt * 0.15f) sinceMove += dt;
                    else sinceMove = 0f;
                    maxDisplacementGap = Mathf.Max(maxDisplacementGap, sinceMove);
                    lastPos = p;
                }
                int repicks = cat.StuckRepicks - repick0;
                int freeJumps = jumps;
                bool pass = outOfBounds == 0 && inside == 0 && maxDisplacementGap < 3f;

                // 2부: 잠자리 5곳을 차례로 지정해 실제로 걸어가 자는지(높은 곳은 점프) 확인
                var spotLog = new StringBuilder();
                int reached = 0;
                var allSpots = FindObjectsByType<CatSleepSpot>(FindObjectsSortMode.None).OrderBy(s => s.spotName).ToArray();
                foreach (var s in allSpots)
                {
                    while (cat.state == CatBrain.State.Jump) yield return null;
                    cat.GoSleepAt(s);
                    float t1 = Time.time, approachDist = -1f;
                    bool wasToSleep = false;
                    while (Time.time - t1 < 45f && !(cat.state == CatBrain.State.Sleep && cat.Spot == s))
                    {
                        if (cat.state == CatBrain.State.ToSleep) wasToSleep = true;
                        else if (wasToSleep && approachDist < 0f)
                        {
                            var a = s.approachPoint != null ? s.approachPoint.position : s.transform.position;
                            approachDist = new Vector2(a.x - cat.Position.x, a.z - cat.Position.z).magnitude;
                        }
                        yield return null;
                    }
                    bool ok = cat.state == CatBrain.State.Sleep && cat.Spot == s;
                    float h = Mathf.Abs(cat.Position.y - s.transform.position.y);
                    // 접근점 0.3m 안에서 출발했으면 걸어서 도착, 아니면 25초 시간 초과로 그 자리에서 점프한 것
                    // (-1 = 바닥 잠자리라 ToSleep에서 바로 잠듦)
                    var sp = s.transform.position;
                    float off = new Vector2(sp.x - cat.Position.x, sp.z - cat.Position.z).magnitude;
                    bool walked = approachDist < 0.3f && off < 0.4f;
                    if (ok && walked) reached++;
                    spotLog.AppendLine($"  {s.spotName}: {(ok ? "잠듦" : "실패")}, 걸린 시간 {Time.time - t1:0.0}초, 접근점까지 남은 거리 {approachDist:0.00}m, 자리와의 거리 {off:0.00}m, 높이 오차 {h:0.00}m");
                    if (ok) cat.Set(CatBrain.State.Sleep, 1.5f);
                    yield return new WaitForSeconds(2f);
                }
                Time.timeScale = prevScale;
                pass &= reached == allSpots.Length;
                var distinct = slept.Distinct().ToList();
                var summary = new StringBuilder();
                summary.AppendLine($"[AmberDays][Cat] {(pass ? "통과" : "확인 필요")}: 게임 시간 {GameSeconds:0}초");
                summary.AppendLine($"  잠든 자리 {slept.Count}회, 서로 다른 곳 {distinct.Count}곳: {string.Join(", ", slept)}");
                summary.AppendLine($"  점프 {freeJumps}회, 끼임 재선택 {repicks}회, 걷다 멈춘 최장 {maxDisplacementGap:0.0}초");
                summary.AppendLine($"  가구 겹침 프레임 {inside}, 범위 밖 프레임 {outOfBounds}");
                summary.AppendLine($"  최장 상태 {longestState} {longest:0.0}초");
                summary.AppendLine("  상태별 시간: " + string.Join(", ", states.OrderByDescending(k => k.Value).Select(k => $"{k.Key} {k.Value:0}s")));
                summary.AppendLine($"  잠자리 지정 이동: {reached}/{allSpots.Length}곳 걸어서 도착해 잠듦");
                summary.Append(spotLog);
                Debug.Log(summary + "\n" + log);
                Destroy(gameObject);
            }
        }
    }
}
