using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AmberDays.EditorTools
{
    /// <summary>시간대 바로 확인(디버그 창 "시간"). 재생 중이면 그 시간으로 넘기고, 편집 중이면 씬 조명을 그 시간으로 맞춤.</summary>
    public static class TimeOfDayMenu
    {
        public static void Set(float hour)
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
