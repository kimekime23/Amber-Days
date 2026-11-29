using UnityEngine;

namespace AmberDays
{
    /// <summary>
    /// 호숫가 물고기 목록(도감 순서). FishingSpot의 기본값과 다이어리 도감 탭이 함께 씀.
    /// hard: 0~1, 클수록 입질 바의 초록칸이 좁고 바늘이 빠름.
    /// </summary>
    public static class FishBook
    {
        public struct Entry
        {
            public string name;
            public Vector2 sizeCm;
            public Color color;
            public string note;
            public float hard;
            public bool striped;
        }

        public static readonly Entry[] All =
        {
            new Entry { name = "피라미", sizeCm = new Vector2(8, 14), color = new Color(0.72f, 0.78f, 0.82f), note = "작지만 반짝반짝 빛나요", hard = 0.1f },
            new Entry { name = "붕어", sizeCm = new Vector2(16, 30), color = new Color(0.62f, 0.55f, 0.32f), note = "호수의 단골손님", hard = 0.35f },
            new Entry { name = "송어", sizeCm = new Vector2(25, 45), color = new Color(0.55f, 0.6f, 0.5f), note = "옆구리에 분홍빛 줄무늬", hard = 0.6f, striped = true },
            new Entry { name = "잉어", sizeCm = new Vector2(35, 62), color = new Color(0.86f, 0.5f, 0.22f), note = "오늘의 대어!", hard = 0.85f },
        };

        public static Entry? Find(string name)
        {
            foreach (var e in All) if (e.name == name) return e;
            return null;
        }
    }
}
