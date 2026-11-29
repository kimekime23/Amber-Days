using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;

namespace AmberDays
{
    /// <summary>
    /// 저장 (interactions.json saveData). Application.persistentDataPath 아래 JSON.
    /// - diary.json: 날짜별 {text, mood, weather, ev}
    /// - layout.json: 옮긴 가구 {id: [x, z, yawDeg]} (Unity 좌표)
    /// - painting.png: 이젤 그림 640×504
    /// </summary>
    public static class SaveService
    {
        public static string LayoutPath => Path.Combine(Application.persistentDataPath, "layout.json");
        public static string PaintingPath => Path.Combine(Application.persistentDataPath, "painting.png");

        public static Dictionary<string, float[]> LoadLayout()
        {
            try
            {
                if (File.Exists(LayoutPath))
                    return JsonConvert.DeserializeObject<Dictionary<string, float[]>>(File.ReadAllText(LayoutPath)) ?? new Dictionary<string, float[]>();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[AmberDays] 가구 배치 읽기 실패: {e.Message}");
            }
            return new Dictionary<string, float[]>();
        }

        public static void SaveLayout(Dictionary<string, float[]> layout)
        {
            try
            {
                File.WriteAllText(LayoutPath, JsonConvert.SerializeObject(layout, Formatting.Indented));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[AmberDays] 가구 배치 저장 실패: {e.Message}");
            }
        }

        public class DiaryEntry
        {
            public string text;
            public string mood;     // happy | calm | meh | tired | sad
            public string weather;  // sun | cloud | rain | wind
            public Dictionary<string, int> ev = new Dictionary<string, int>();
        }

        public static event Action<string> EventLogged;

        public static string DiaryPath => Path.Combine(Application.persistentDataPath, "diary.json");
        public static string TodayKey => DateTime.Now.ToString("yyyy-MM-dd");

        public static Dictionary<string, DiaryEntry> LoadDiary()
        {
            try
            {
                if (File.Exists(DiaryPath))
                    return JsonConvert.DeserializeObject<Dictionary<string, DiaryEntry>>(File.ReadAllText(DiaryPath)) ?? new Dictionary<string, DiaryEntry>();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[AmberDays] 다이어리 읽기 실패: {e.Message}");
            }
            return new Dictionary<string, DiaryEntry>();
        }

        public static void SaveDiary(Dictionary<string, DiaryEntry> all)
        {
            try
            {
                File.WriteAllText(DiaryPath, JsonConvert.SerializeObject(all, Formatting.Indented));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[AmberDays] 다이어리 저장 실패: {e.Message}");
            }
        }

        /// <summary>다이어리 스탬프 기록 (interactions.json diaryStamps 키: pet, treat, drink, kettle, cook, eat, fire, paint, book, rest, sleep).</summary>
        public static void LogEvent(string key)
        {
            var all = LoadDiary();
            if (!all.TryGetValue(TodayKey, out var e)) all[TodayKey] = e = new DiaryEntry();
            e.ev ??= new Dictionary<string, int>();
            e.ev[key] = e.ev.TryGetValue(key, out var n) ? n + 1 : 1;
            SaveDiary(all);
            EventLogged?.Invoke(key);
        }
    }
}
