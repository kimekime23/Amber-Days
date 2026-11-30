using System.Collections.Generic;
using UnityEngine;

namespace AmberDays.World
{
    /// <summary>
    /// 계절 모습(가을/겨울). 시간대는 그대로 두고 하늘과 땅만 바꿈 — 씬·에셋은 건드리지 않고 실행 중 머티리얼 색만 덮어씀.
    /// 겨울: 섬 윗면·테두리 = 눈, 풀 = 눈 덮인 연한 색, 떨어진 낙엽 숨김, 길·모래 = 눈 섞인 색, 하늘 = 차갑고 옅게(밤은 그대로에 가깝게).
    /// 계절은 PlayerPrefs에 저장(디버그 창 "계절" 버튼). Play 중에 바꿔도 바로 반영(Refresh).
    /// HudView가 모든 씬에 붙여 줌.
    /// </summary>
    public class SeasonLook : MonoBehaviour
    {
        const string Pref = "AmberDays.Season";
        public static bool Winter
        {
            get => PlayerPrefs.GetInt(Pref, 0) == 1;
            set { PlayerPrefs.SetInt(Pref, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        static readonly Color Snow = new Color(0.93f, 0.95f, 0.98f);
        static readonly Color SnowShade = new Color(0.82f, 0.86f, 0.92f);
        // 겨울 낮 하늘(위·가운데·아래)
        static readonly Color SkyTop = new Color(0.66f, 0.77f, 0.88f);
        static readonly Color SkyMid = new Color(0.83f, 0.88f, 0.93f);
        static readonly Color SkyBottom = new Color(0.92f, 0.93f, 0.95f);

        readonly List<(Renderer r, Color original)> tinted = new List<(Renderer, Color)>();
        readonly List<Renderer> hidden = new List<Renderer>();
        bool applied;

        void Start() => Refresh();

        /// <summary>지금 계절에 맞춰 땅 색을 다시 입힘(가을이면 원래대로).</summary>
        public void Refresh()
        {
            Restore();
            if (!Winter) return;
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                var n = r.gameObject.name;
                if (n == "IslandTop") Tint(r, Snow, 1f);
                else if (n == "IslandRim") Tint(r, SnowShade, 1f);
                else if (n.StartsWith("Grass_")) Tint(r, Snow, 0.7f);                 // 풀끝만 살짝 보이게
                else if (n.StartsWith("Leaves_")) { r.enabled = false; hidden.Add(r); } // 떨어진 낙엽(나무의 "Leaves"는 그대로)
                else if (n == "YardPathDirt" || n.StartsWith("PathToCottage") || n == "Shore") Tint(r, Snow, 0.55f);
            }
            applied = true;
        }

        void Tint(Renderer r, Color target, float k)
        {
            var m = r.material; // 실행 중 복사본(에셋은 그대로)
            if (!m.HasProperty("_BaseColor")) return;
            var c = m.GetColor("_BaseColor");
            tinted.Add((r, c));
            m.SetColor("_BaseColor", Color.Lerp(c, target, k));
        }

        void Restore()
        {
            foreach (var (r, c) in tinted) if (r != null) r.material.SetColor("_BaseColor", c);
            foreach (var r in hidden) if (r != null) r.enabled = true;
            tinted.Clear();
            hidden.Clear();
            applied = false;
        }

        // TimeOfDay가 Update에서 하늘을 칠한 뒤 겨울 색으로 덮음(밤에는 원래 밤하늘에 가깝게)
        void LateUpdate()
        {
            if (!applied) return; // TimeOfDay가 매 프레임 하늘을 다시 칠하므로 가을이면 덮지 않기만 하면 됨
            var tod = TimeOfDay.Instance;
            if (tod == null || tod.skyMaterial == null) return;
            var sky = tod.skyMaterial;
            float k = 0.8f * tod.Up;
            sky.SetColor("_Top", Color.Lerp(sky.GetColor("_Top"), SkyTop, k));
            sky.SetColor("_Mid", Color.Lerp(sky.GetColor("_Mid"), SkyMid, k));
            sky.SetColor("_Bottom", Color.Lerp(sky.GetColor("_Bottom"), SkyBottom, k));
            var g = sky.GetColor("_Glow");
            sky.SetColor("_Glow", new Color(0.92f, 0.96f, 1f, g.a));
        }
    }
}
