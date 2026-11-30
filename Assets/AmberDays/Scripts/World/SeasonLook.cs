using System.Collections.Generic;
using UnityEngine;

namespace AmberDays.World
{
    /// <summary>
    /// 하늘 테마와 땅 테마(따로 고름). 시간대·조명은 그대로 두고, 씬·에셋은 건드리지 않고 실행 중에 색만 덮어씀.
    /// - 하늘: 기본(시간대 그대로) / 겨울(차갑고 옅게, 밤은 그대로에 가깝게) / 달밤(남색 + 별 + 달) / 은하수(우주 + 은하수 띠 + 별밭)
    /// - 땅: 가을(기본) / 눈(섬 윗면·테두리 = 눈, 풀은 끝만, 떨어진 낙엽 숨김, 길·모래 = 눈 섞인 색)
    /// 선택은 PlayerPrefs(디버그 창 "하늘·땅 테마"). Play 중에 바꿔도 바로 반영(Refresh). HudView가 모든 씬에 붙여 줌.
    /// </summary>
    public class SeasonLook : MonoBehaviour
    {
        public enum Sky { Default, Winter, MoonNight, Galaxy }
        public enum Ground { Autumn, Snow }

        public static readonly string[] SkyNames = { "기본", "겨울", "달밤", "은하수" };
        public static readonly string[] GroundNames = { "가을", "눈" };

        const string SkyPref = "AmberDays.SkyTheme", GroundPref = "AmberDays.GroundTheme";
        public static Sky SkyTheme
        {
            get => (Sky)PlayerPrefs.GetInt(SkyPref, 0);
            set { PlayerPrefs.SetInt(SkyPref, (int)value); PlayerPrefs.Save(); }
        }
        public static Ground GroundTheme
        {
            get => (Ground)PlayerPrefs.GetInt(GroundPref, 0);
            set { PlayerPrefs.SetInt(GroundPref, (int)value); PlayerPrefs.Save(); }
        }

        static readonly Color Snow = new Color(0.93f, 0.95f, 0.98f);
        static readonly Color SnowShade = new Color(0.82f, 0.86f, 0.92f);

        readonly List<(Renderer r, Color original)> tinted = new List<(Renderer, Color)>();
        readonly List<Renderer> hidden = new List<Renderer>();

        void OnEnable() => TimeOfDay.SkyOverride = ApplySky;
        void OnDisable()
        {
            if (TimeOfDay.SkyOverride == (System.Action<Material>)ApplySky) TimeOfDay.SkyOverride = null;
            TimeOfDay.LightHourOverride = null;
        }

        void Start() => Refresh();

        static bool NightSky => SkyTheme == Sky.MoonNight || SkyTheme == Sky.Galaxy;

        void Update()
        {
            // 밤하늘 테마면 조명·실내 등·반딧불도 밤(22:30 기준), 시계는 그대로
            TimeOfDay.LightHourOverride = NightSky ? 22.5f : (float?)null;
            // 눈은 카메라가 보는 곳 위에서 내림
            if (snow != null)
            {
                var cam = Camera.main;
                if (cam != null)
                {
                    var f = cam.transform.forward;
                    var c = cam.transform.position;
                    float k = Mathf.Abs(f.y) > 0.01f ? -c.y / f.y : 0f;
                    var ground = c + f * k;
                    snow.transform.position = new Vector3(ground.x, 6f, ground.z);
                }
            }
        }

        /// <summary>지금 땅 테마로 다시 입힘(가을이면 원래대로). 하늘은 매 프레임 LateUpdate에서.</summary>
        public void Refresh()
        {
            foreach (var (r, c) in tinted) if (r != null) r.material.SetColor("_BaseColor", c);
            foreach (var r in hidden) if (r != null) r.enabled = true;
            tinted.Clear();
            hidden.Clear();
            if (snow != null) { Destroy(snow.gameObject); snow = null; }
            if (GroundTheme != Ground.Snow) return;
            snow = MakeSnow();
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                var n = r.gameObject.name;
                if (n == "IslandTop") Tint(r, Snow, 1f);
                else if (n == "IslandRim") Tint(r, SnowShade, 1f);
                else if (n.StartsWith("Grass_")) Tint(r, Snow, 0.7f);                 // 풀끝만 살짝 보이게
                else if (n.StartsWith("Leaves_")) { r.enabled = false; hidden.Add(r); } // 떨어진 낙엽(나무의 "Leaves"는 그대로)
                else if (n == "YardPathDirt" || n.StartsWith("PathToCottage") || n == "Shore") Tint(r, Snow, 0.55f);
                else if (n == "Leaves" || n.StartsWith("LeafClusters_")) Tint(r, Snow, 0.45f); // 나무 잎에 서리
            }
        }

        ParticleSystem snow;
        static Texture2D snowTex;

        /// <summary>눈송이: 화면에 보이는 섬 위 넓은 판에서 천천히 흔들리며 내림(처음부터 내리는 중).</summary>
        ParticleSystem MakeSnow()
        {
            var go = new GameObject("Snowfall");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.duration = 10f;
            main.startLifetime = 11f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
            main.startColor = new Color(1f, 1f, 1f, 0.9f);
            main.maxParticles = 2000;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.rateOverTime = 150f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(30f, 0.1f, 30f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.15f, 0.1f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.75f, -0.5f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.1f, 0.15f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.25f;
            noise.frequency = 0.4f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            var shader = Shader.Find("AmberDays/ParticleAlpha");
            if (shader != null)
            {
                if (snowTex == null) snowTex = SoftDot();
                r.sharedMaterial = new Material(shader) { mainTexture = snowTex };
            }
            ps.Play();
            return ps;
        }

        static Texture2D SoftDot()
        {
            const int s = 32;
            var t = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(s / 2f, s / 2f)) / (s / 2f);
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(1f - d * d) * Mathf.Clamp01((1f - d) * 3f)));
                }
            t.Apply();
            return t;
        }

        void Tint(Renderer r, Color target, float k)
        {
            var m = r.material; // 실행 중 복사본(에셋은 그대로)
            if (!m.HasProperty("_BaseColor")) return;
            var c = m.GetColor("_BaseColor");
            tinted.Add((r, c));
            m.SetColor("_BaseColor", Color.Lerp(c, target, k));
        }

        // TimeOfDay.Apply가 하늘을 칠한 직후(SkyOverride) 테마 색으로 덮음
        void ApplySky(Material sky)
        {
            var tod = TimeOfDay.Instance;
            if (tod == null || sky == null) return;
            sky.SetFloat("_Moon", 0f);
            sky.SetFloat("_Galaxy", 0f);
            sky.SetFloat("_StarField", 0f);
            sky.SetFloat("_Clouds", 0f);
            sky.SetFloat("_Meteors", 0f);
            switch (SkyTheme)
            {
                case Sky.Winter:
                {
                    float k = 0.8f * tod.Up;
                    sky.SetColor("_Top", Color.Lerp(sky.GetColor("_Top"), new Color(0.66f, 0.77f, 0.88f), k));
                    sky.SetColor("_Mid", Color.Lerp(sky.GetColor("_Mid"), new Color(0.83f, 0.88f, 0.93f), k));
                    sky.SetColor("_Bottom", Color.Lerp(sky.GetColor("_Bottom"), new Color(0.92f, 0.93f, 0.95f), k));
                    var g = sky.GetColor("_Glow");
                    sky.SetColor("_Glow", new Color(0.92f, 0.96f, 1f, g.a));
                    break;
                }
                case Sky.MoonNight:
                    SetNight(sky, new Color(0.05f, 0.07f, 0.17f), new Color(0.10f, 0.13f, 0.28f), new Color(0.22f, 0.22f, 0.36f));
                    sky.SetFloat("_StarField", 0.55f);
                    sky.SetFloat("_Moon", 1f);
                    sky.SetFloat("_Clouds", 1f);
                    sky.SetFloat("_Meteors", 0.6f);
                    sky.SetVector("_MoonPos", new Vector4(0.085f, 0.17f, 0.065f, 0f)); // 왼쪽 위(섬·HUD에 안 가림)
                    break;
                case Sky.Galaxy:
                    SetNight(sky, new Color(0.025f, 0.02f, 0.07f), new Color(0.07f, 0.05f, 0.16f), new Color(0.15f, 0.09f, 0.24f));
                    sky.SetFloat("_StarField", 1f);
                    sky.SetFloat("_Galaxy", 1f);
                    sky.SetFloat("_Meteors", 1f);
                    break;
            }
        }

        static void SetNight(Material sky, Color top, Color mid, Color bottom)
        {
            sky.SetColor("_Top", top);
            sky.SetColor("_Mid", mid);
            sky.SetColor("_Bottom", bottom);
            sky.SetColor("_Glow", new Color(0f, 0f, 0f, 0f));
            sky.SetFloat("_Stars", 1f);
        }
    }
}
