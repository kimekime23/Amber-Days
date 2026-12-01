using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace AmberDays.UI
{
    /// <summary>
    /// 다이어리 UI 그림(Resources/UI/Diary의 PNG, 사용자 제공 에셋을 그대로 씀).
    /// 요소 크기는 항상 그림 비율대로 잡아 늘어나거나 찌그러지지 않게 함.
    /// </summary>
    public static class DiaryArt
    {
        static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();

        /// <summary>스티커 목록(서랍 순서 = 레퍼런스 순서). id는 저장 데이터와 같은 값.</summary>
        public static readonly (string id, string name, string file)[] Stickers =
        {
            ("maple", "단풍잎", "sticker_maple"), ("pumpkin", "호박", "sticker_pumpkin"), ("cat", "고양이", "sticker_cat"),
            ("paw", "발자국", "sticker_paw"), ("heart", "하트", "sticker_heart"), ("mushroom", "버섯", "sticker_mushroom"),
            ("tea", "찻잔", "sticker_tea"), ("acorn", "도토리", "sticker_acorn"), ("star", "별", "sticker_star"),
            ("flower", "꽃", "sticker_flower"), ("fish", "물고기", "sticker_fish"), ("house", "오두막", "sticker_house"),
            ("leaf", "잎사귀", "sticker_leaves"), ("ginkgo", "은행잎", "sticker_ginkgo"),
        };

        /// <summary>file: 다이어리 그림은 이름만("paper_left"), 다른 묶음은 폴더 포함("FishCodex/slot_empty", "FishingBar/frame_empty").</summary>
        public static Texture2D Tex(string file)
        {
            if (cache.TryGetValue(file, out var t) && t != null) return t;
            var path = "UI/" + (file.Contains("/") ? file : "Diary/" + file);
            t = Resources.Load<Texture2D>(path);
            if (t == null) Debug.LogWarning($"[AmberDays] UI 그림 없음: Resources/{path}.png");
            cache[file] = t;
            return t;
        }

        public static float Aspect(string file)
        {
            var t = Tex(file);
            return t != null ? t.width / (float)t.height : 1f;
        }

        /// <summary>그림 한 장(가로 w, 세로는 비율대로). x·y는 부모 기준 왼쪽 위.</summary>
        public static VisualElement Image(string file, float x, float y, float w, float rot = 0f, string name = null)
        {
            var e = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            e.style.position = Position.Absolute;
            e.style.left = x;
            e.style.top = y;
            Fit(e, file, w);
            if (rot != 0f) e.style.rotate = new Rotate(rot);
            return e;
        }

        /// <summary>요소 배경을 그림으로 하고 가로 w에 맞춰 세로를 비율대로.</summary>
        public static void Fit(VisualElement e, string file, float w)
        {
            var t = Tex(file);
            e.style.width = w;
            e.style.height = w / Aspect(file);
            if (t != null) e.style.backgroundImage = Background.FromTexture2D(t);
        }

        /// <summary>그림이 maxSide 상자 안에 들어가게(긴 변 기준).</summary>
        public static void FitBox(VisualElement e, string file, float maxSide)
        {
            float a = Aspect(file);
            Fit(e, file, a >= 1f ? maxSide : maxSide * a);
        }

        /// <summary>신규 스타일(NewUi.On)에서 수채화 시트 스티커로 바꿔 그리는 것(id·저장 데이터는 그대로).</summary>
        static readonly Dictionary<string, string> JournalStickers = new Dictionary<string, string>
        {
            { "maple", "Journal/sticker_maple" }, { "ginkgo", "Journal/sticker_ginkgo" }, { "paw", "Journal/sticker_paw" },
            { "cat", "Journal/sticker_cat" }, { "leaf", "Journal/sticker_leaf" },
        };

        public static string StickerFile(string id)
        {
            if (NewUi.On && JournalStickers.TryGetValue(id, out var j)) return j;
            foreach (var s in Stickers) if (s.id == id) return s.file;
            return null;
        }

        /// <summary>스티커 요소. 그림이 있으면 PNG(흰 테두리·손그림 질감 그대로), 예전 벡터 스티커 id면 벡터로.</summary>
        public static VisualElement Sticker(string id, float maxSide)
        {
            var file = StickerFile(id);
            if (file != null && Tex(file) != null)
            {
                var e = new VisualElement();
                FitBox(e, file, maxSide);
                return e;
            }
            var v = DiaryStickers.Make(id);
            v.style.width = v.style.height = maxSide;
            return v;
        }
    }
}
