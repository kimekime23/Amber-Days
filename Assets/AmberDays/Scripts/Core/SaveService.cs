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
    /// - photos/*.png: 찍은 사진, paintings/*.png: 이젤에 걸 때마다 모은 그림 (다이어리 꾸미기용)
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
            public List<DiaryItem> items = new List<DiaryItem>();
        }

        /// <summary>다이어리 쪽에 붙인 꾸미기 하나. x·y는 쪽 안에서의 중심(0~1).</summary>
        public class DiaryItem
        {
            public string kind;   // sticker | photo | painting
            public string id;     // 스티커 id 또는 파일 이름
            public int page;      // 0 왼쪽, 1 오른쪽
            public float x, y;
            public float rot;
            public float scale = 1f;
        }

        /// <summary>찍은 사진(PNG) 폴더.</summary>
        public static string PhotosDir => EnsureDir("photos");
        /// <summary>이젤에 건 그림을 한 장씩 모아 두는 폴더.</summary>
        public static string PaintingsDir => EnsureDir("paintings");

        static string EnsureDir(string name)
        {
            var d = Path.Combine(Application.persistentDataPath, name);
            try { Directory.CreateDirectory(d); } catch (Exception) { }
            return d;
        }

        /// <summary>폴더의 PNG 파일 이름들(새것 먼저).</summary>
        public static List<string> ListPngs(string dir)
        {
            var list = new List<string>();
            try
            {
                foreach (var f in Directory.GetFiles(dir, "*.png")) list.Add(Path.GetFileName(f));
            }
            catch (Exception) { }
            list.Sort((a, b) => string.CompareOrdinal(b, a));
            return list;
        }

        // ------------------------------------------------------------ 물고기 도감(fish.json)

        public class FishRecord
        {
            public int count;
            public float maxCm;
            public string first; // 처음 잡은 날(yyyy-MM-dd)
        }

        public static string FishPath => Path.Combine(Application.persistentDataPath, "fish.json");

        public static Dictionary<string, FishRecord> LoadFish()
        {
            try
            {
                if (File.Exists(FishPath))
                    return JsonConvert.DeserializeObject<Dictionary<string, FishRecord>>(File.ReadAllText(FishPath)) ?? new Dictionary<string, FishRecord>();
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[AmberDays] 물고기 도감 읽기 실패: {e.Message}");
            }
            return new Dictionary<string, FishRecord>();
        }

        /// <summary>잡은 물고기 기록. isNew = 처음 잡음, isBest = 최고 기록 경신(처음이면 false), prevMax = 이전 최고.</summary>
        public static (bool isNew, bool isBest, float prevMax) RecordFish(string name, float cm)
        {
            var all = LoadFish();
            bool isNew = !all.TryGetValue(name, out var r);
            if (isNew) all[name] = r = new FishRecord { first = TodayKey };
            float prev = r.maxCm;
            bool best = !isNew && cm > prev;
            r.count++;
            r.maxCm = Mathf.Max(r.maxCm, cm);
            try
            {
                File.WriteAllText(FishPath, JsonConvert.SerializeObject(all, Formatting.Indented));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[AmberDays] 물고기 도감 저장 실패: {e.Message}");
            }
            return (isNew, best, prev);
        }

        public static string NewImageName(string prefix) => $"{prefix}_{DateTime.Now:yyyyMMdd_HHmmss_fff}.png";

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
