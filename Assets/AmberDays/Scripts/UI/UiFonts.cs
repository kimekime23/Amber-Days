using System.Collections.Generic;
using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace AmberDays.UI
{
    /// <summary>
    /// UI 글꼴. Resources/Fonts의 구글 폰트(OFL)로 실행 중에 동적 FontAsset을 만듦.
    /// - Main: Jua(둥근 고딕) — 버튼·제목·HUD 등 기본
    /// - Hand: Gaegu(손글씨) — 다이어리 글·기록 태그
    /// 글자가 없으면(기호 등) OS 맑은 고딕으로 대체. 글꼴 파일이 없으면 맑은 고딕만 씀.
    /// </summary>
    public static class UiFonts
    {
        static FontAsset main, hand, system;
        static bool systemTried;

        public static FontAsset Main
        {
            get
            {
                if (main == null) main = Load("Fonts/Jua-Regular");
                return main;
            }
        }

        public static FontAsset Hand
        {
            get
            {
                if (hand == null) hand = Load("Fonts/Gaegu-Regular");
                return hand;
            }
        }

        /// <summary>손글씨 글꼴이 실제로 들어 있는지(없으면 크기 보정을 안 함).</summary>
        public static bool HasHand
        {
            get
            {
                if (!hasHand.HasValue) hasHand = Resources.Load<Font>("Fonts/Gaegu-Regular") != null;
                return hasHand.Value;
            }
        }
        static bool? hasHand;

        /// <summary>손글씨 글꼴을 입힘. size를 주면 글자 크기와 자간도 맞춤.</summary>
        public static void ApplyHand(VisualElement e, float size = 0f)
        {
            var f = Hand;
            if (f == null) return;
            e.style.unityFontDefinition = FontDefinition.FromSDFFont(f);
            if (size > 0f && HasHand)
            {
                e.style.fontSize = size;
                e.style.letterSpacing = HandSpacing(size);
            }
        }

        /// <summary>Gaegu 한글은 글자가 자리보다 작아 띄엄띄엄 보임 → 크기의 20%만큼 자간을 좁힘.</summary>
        public static float HandSpacing(float size) => -0.2f * size;

        static FontAsset System()
        {
            if (systemTried) return system;
            systemTried = true;
            foreach (var family in new[] { "Malgun Gothic", "맑은 고딕", "Apple SD Gothic Neo", "Noto Sans CJK KR" })
            {
                system = FontAsset.CreateFontAsset(family, "Regular");
                if (system != null) break;
            }
            return system;
        }

        static FontAsset Load(string path)
        {
            var sys = System();
            var font = Resources.Load<Font>(path);
            var fa = font != null ? FontAsset.CreateFontAsset(font) : null;
            if (fa == null) return sys;
            if (sys != null)
            {
                if (fa.fallbackFontAssetTable == null) fa.fallbackFontAssetTable = new List<FontAsset>();
                fa.fallbackFontAssetTable.Add(sys);
            }
            return fa;
        }
    }
}
