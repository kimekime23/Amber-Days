using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AmberDays.EditorTools
{
    /// <summary>시간대를 바로 확인하는 메뉴. 재생 중이면 그 시간으로 넘기고, 편집 중이면 씬 조명을 그 시간으로 맞춤.</summary>
    public static class TimeOfDayMenu
    {
        [MenuItem("Amber Days/Time/07:00 아침", priority = 300)] static void T07() => Set(7f);
        [MenuItem("Amber Days/Time/12:00 낮", priority = 301)] static void T12() => Set(12f);
        [MenuItem("Amber Days/Time/15:00 오후 (기본)", priority = 302)] static void T15() => Set(15f);
        [MenuItem("Amber Days/Time/17:30 저녁", priority = 303)] static void T175() => Set(17.5f);
        [MenuItem("Amber Days/Time/22:00 밤", priority = 304)] static void T22() => Set(22f);

        static void Set(float hour)
        {
            var tod = Object.FindFirstObjectByType<TimeOfDay>();
            if (tod == null)
            {
                Debug.LogWarning("[AmberDays] TimeOfDay가 씬에 없음 — Build Room From Layout을 먼저 실행");
                return;
            }
            if (!Application.isPlaying)
            {
                tod.LoadData();
                tod.CacheLamps();
            }
            tod.SetHour(hour);
            if (!Application.isPlaying)
            {
                EditorSceneManager.MarkSceneDirty(tod.gameObject.scene);
                SceneView.RepaintAll();
            }
            Debug.Log($"[AmberDays] 시간 {hour:0.0}시 ({tod.ClockLabel})");
        }
    }
}
