using System;
using System.Collections.Generic;
using System.Linq;
using AmberDays.World;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace AmberDays
{
    /// <summary>
    /// 낮밤 순환 (프로토타입 DAY). 수치는 scene_layout.json의 lighting / timeOfDay에서 읽고,
    /// 문자열로 적힌 공식(해 경로, daylight, lamps, 조명 세기)은 이 코드에 옮겨 둠.
    /// three.js와 URP는 빛 세기 단위가 달라 *Scale 값으로 맞춤(눈으로 맞춘 값).
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class TimeOfDay : MonoBehaviour
    {
        public static TimeOfDay Instance { get; private set; }

        public TextAsset layoutJson;

        [Header("씬 참조")]
        public Light sun;
        public Light fill;
        public Volume volume;
        public Material skyMaterial;
        public Material glassMaterial;
        public Material shaftMaterial;
        public Material dustMaterial;
        public Material bulbMaterial;
        public List<WindowShaft> shafts = new List<WindowShaft>();

        [Header("three.js → URP 세기 변환")]
        public float sunScale = 0.8f;
        public float fillScale = 0.5f;
        public float ambientScale = 0.58f;
        public float lampScale = 0.55f;

        [Header("상태")]
        [Range(0f, 24f)] public float hour = 15f;
        public bool timeFlow = true;
        [Tooltip("큰 창 커튼이 걷힌 정도 0..1 (Curtain이 설정). 빛줄기 투명도에 곱함")]
        [Range(0f, 1f)] public float curtainOpen = 1f;

        /// <summary>daylight 계수: smoothstep(5.4,7,t) * (1 - smoothstep(18.2,19.6,t))</summary>
        public float Up { get; private set; } = 1f;
        public float Night => 1f - Up;
        /// <summary>실내 조명 켜짐 0..1</summary>
        public float Lamps { get; private set; }
        /// <summary>빛이 나아가는 방향(해 또는 달 → 원점)</summary>
        public Vector3 LightDirection { get; private set; } = Vector3.down;
        public Color ShaftColor { get; private set; } = Color.white;
        public float ShaftOpacity { get; private set; } = 1f;

        public event Action<float> HourChanged;
        /// <summary>시간대가 하늘을 칠한 직후 불림(하늘 테마용).</summary>
        public static Action<Material> SkyOverride;
        /// <summary>값이 있으면 조명·하늘·실내 등은 이 시각 기준(시계·시간 흐름은 실제 hour).</summary>
        public static float? LightHourOverride;

        LightingData lighting;
        TimeOfDayData timeData;
        float? target;
        float shaftAcc = 9f;
        readonly List<FurnitureLight> lamps = new List<FurnitureLight>();
        ColorAdjustments colorAdjustments;
        bool materialsInstanced;

        void Awake()
        {
            Instance = this;
            LoadData();
            hour = timeData?.startHour ?? hour;
            InstanceMaterials();
            CacheLamps();
            if (volume != null && volume.profile != null) volume.profile.TryGet(out colorAdjustments);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void LoadData()
        {
            if (layoutJson == null) return;
            var layout = SceneLayout.Parse(layoutJson.text);
            lighting = layout.lighting;
            timeData = layout.timeOfDay;
        }

        /// <summary>재생 중에는 머티리얼 에셋을 바꾸지 않도록 복제해서 씀.</summary>
        void InstanceMaterials()
        {
            if (materialsInstanced) return;
            materialsInstanced = true;
            var map = new Dictionary<Material, Material>();
            Material Clone(Material m)
            {
                if (m == null) return null;
                if (!map.TryGetValue(m, out var c)) map[m] = c = new Material(m) { name = m.name + " (runtime)" };
                return c;
            }
            var originals = new[] { glassMaterial, shaftMaterial, dustMaterial, bulbMaterial };
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                var shared = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < shared.Length; i++)
                    if (shared[i] != null && Array.IndexOf(originals, shared[i]) >= 0) { shared[i] = Clone(shared[i]); changed = true; }
                if (changed) r.sharedMaterials = shared;
            }
            glassMaterial = Clone(glassMaterial);
            shaftMaterial = Clone(shaftMaterial);
            dustMaterial = Clone(dustMaterial);
            bulbMaterial = Clone(bulbMaterial);
            if (skyMaterial != null)
            {
                skyMaterial = new Material(skyMaterial) { name = skyMaterial.name + " (runtime)" };
                RenderSettings.skybox = skyMaterial;
            }
        }

        public void CacheLamps()
        {
            lamps.Clear();
            lamps.AddRange(FindObjectsByType<FurnitureLight>(FindObjectsSortMode.None));
        }

        // ------------------------------------------------------------ 시간 조작

        public float[] PhaseHours => timeData?.phaseButtonHours ?? new[] { 7f, 12f, 17.5f, 21.5f };

        /// <summary>시간 버튼: 다음 시간대(7, 12, 17.5, 21.5시)로 빠르게 넘어감.</summary>
        public void NextPhase()
        {
            var next = PhaseHours.Where(p => p > hour + 0.05f).DefaultIfEmpty(PhaseHours[0]).First();
            target = next;
        }

        public void SetHour(float h)
        {
            hour = Mathf.Repeat(h, 24f);
            target = null;
            shaftAcc = 9f;
            Apply();
        }

        public bool IsSkipping => target.HasValue;

        public string PhaseLabel(float t) => t < 5f ? "밤" : t < 10f ? "아침" : t < 16f ? "낮" : t < 19.5f ? "저녁" : "밤";

        public string ClockLabel
        {
            get
            {
                int h = Mathf.FloorToInt(hour);
                int mi = Mathf.FloorToInt((hour - h) * 6f) * 10;
                int h12 = (h + 11) % 12 + 1;
                return $"{PhaseLabel(hour)} {h12}:{mi:00}";
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (target.HasValue)
            {
                float d = Mathf.Repeat(target.Value - hour, 24f);
                float step = Mathf.Min(d, dt * 7f);
                hour = Mathf.Repeat(hour + step, 24f);
                if (d < 0.01f) target = null;
            }
            else if (timeFlow)
            {
                float secPerHour = timeData?.realSecondsPerGameHour ?? 30f;
                hour = Mathf.Repeat(hour + dt / secPerHour, 24f);
            }
            shaftAcc += dt;
            Apply();
            HourChanged?.Invoke(hour);
        }

        // ------------------------------------------------------------ 적용

        static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        static Color Hex(string h) => LayoutMath.Hex(h, Color.white);

        (Color c, float i) SunKey(float t)
        {
            var k = lighting.sunKeys;
            if (t <= k[0].hour || t >= k[k.Count - 1].hour) return (Hex(k[0].color), 0f);
            for (int i = 0; i < k.Count - 1; i++)
            {
                if (t >= k[i].hour && t <= k[i + 1].hour)
                {
                    float u = (t - k[i].hour) / (k[i + 1].hour - k[i].hour);
                    return (Color.Lerp(Hex(k[i].color), Hex(k[i + 1].color), u), Mathf.Lerp(k[i].intensity, k[i + 1].intensity, u));
                }
            }
            return (Color.white, 0f);
        }

        Color[] Background(float t)
        {
            var k = lighting.backgroundGradientKeys;
            for (int i = 0; i < k.Count - 1; i++)
            {
                if (t >= k[i].hour && t <= k[i + 1].hour)
                {
                    float u = (t - k[i].hour) / (k[i + 1].hour - k[i].hour);
                    return Enumerable.Range(0, 3).Select(j => Color.Lerp(Hex(k[i].gradient[j]), Hex(k[i + 1].gradient[j]), u)).ToArray();
                }
            }
            return k[0].gradient.Select(Hex).ToArray();
        }

        /// <summary>해 위치(three 공식, x 반전). a=clamp((t-6)/13), dir=lerp((-1,0,-.25),(-.45,0,-1),a), elev=.2+.6sin(aπ), 거리 13.</summary>
        public static Vector3 SunPosition(float t)
        {
            float a = Mathf.Clamp01((t - 6f) / 13f);
            var dir = Vector3.Lerp(new Vector3(1f, 0f, -0.25f), new Vector3(0.45f, 0f, -1f), a).normalized;
            float el = 0.2f + 0.6f * Mathf.Sin(a * Mathf.PI);
            return dir * (Mathf.Cos(el) * 13f) + Vector3.up * (Mathf.Sin(el) * 13f);
        }

        public void Apply()
        {
            if (lighting == null) LoadData();
            if (lighting == null) return;
            float t = LightHourOverride ?? hour; // 하늘 테마(달밤·은하수)면 조명만 밤으로, 시계는 그대로
            Up = Smooth(5.4f, 7f, t) * (1f - Smooth(18.2f, 19.6f, t));
            var sk = SunKey(t);

            // 해 ↔ 달
            var moon = lighting.moon;
            var pos = Vector3.Lerp(LayoutMath.V3(moon.directionFromUnity), SunPosition(t), Up);
            LightDirection = -pos.normalized;
            if (sun != null)
            {
                sun.transform.rotation = Quaternion.LookRotation(LightDirection);
                sun.color = Color.Lerp(Hex(moon.color), sk.c, Up);
                sun.intensity = Mathf.Lerp(moon.intensity, sk.i, Up) * sunScale;
            }

            // 반구 앰비언트 → Trilight
            var hemi = lighting.hemisphereAmbient;
            var sky = Color.Lerp(Hex(hemi.nightSky), Color.Lerp(Hex(hemi.daySky), sk.c, 0.18f), Up);
            var ground = Color.Lerp(Hex(hemi.nightGround), Hex(hemi.dayGround), Up);
            float hemiI = Mathf.Lerp(hemi.nightIntensity, hemi.dayIntensity, Up) * ambientScale;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = sky * hemiI;
            RenderSettings.ambientEquatorColor = Color.Lerp(sky, ground, 0.5f) * hemiI;
            RenderSettings.ambientGroundColor = ground * hemiI;

            // 보조광
            var f = lighting.fillDirectional;
            if (fill != null)
            {
                fill.color = Color.Lerp(Hex(f.night.color), Hex(f.day.color), Up);
                fill.intensity = Mathf.Lerp(f.night.intensity, f.day.intensity, Up) * fillScale;
                fill.transform.rotation = Quaternion.LookRotation(-LayoutMath.V3(f.directionFromUnity).normalized);
            }

            // 실내 조명: t<12 ? 1-smoothstep(6.2,7.6,t) : smoothstep(16.8,18.3,t)
            Lamps = t < 12f ? 1f - Smooth(6.2f, 7.6f, t) : Smooth(16.8f, 18.3f, t);
            foreach (var l in lamps)
            {
                if (l == null) continue;
                var light = l.GetComponent<Light>();
                switch (l.role)
                {
                    case FurnitureLight.Role.Pendant: light.intensity = (0.5f + 6.5f * Lamps) * lampScale; break;
                    case FurnitureLight.Role.DeskLamp: light.intensity = (0.6f + 4.2f * Lamps) * lampScale; break;
                    case FurnitureLight.Role.FloorLamp: light.intensity = 6f * Lamps * lampScale; break;
                    case FurnitureLight.Role.Nightstand: light.intensity = 4.5f * Lamps * lampScale; break;
                    // Fireplace는 FirePlace(4단계)가 heat로 조절
                }
            }
            if (bulbMaterial != null)
            {
                var baseCol = bulbMaterial.GetColor("_BaseColor");
                bulbMaterial.SetColor("_EmissionColor", baseCol * Mathf.Lerp(0.82f, 1.12f, Lamps) * 1.4f);
            }

            // 유리: 밤에는 짙은 남색, 덜 투명
            if (glassMaterial != null)
            {
                var g = Color.Lerp(Hex("#1b2442"), Hex("#fff4dc"), Up);
                g.a = Mathf.Lerp(0.42f, 0.14f, Up);
                glassMaterial.SetColor("_BaseColor", g);
            }

            // 빛줄기·먼지
            ShaftOpacity = curtainOpen * Mathf.Lerp(0.3f, 1f, Up);
            ShaftColor = Color.Lerp(Hex("#7d9cff"), Color.Lerp(sk.c, Color.white, 0.5f), Up);
            if (shaftMaterial != null)
            {
                shaftMaterial.SetColor("_Color", ShaftColor);
                shaftMaterial.SetFloat("_Opacity", ShaftOpacity);
            }
            if (dustMaterial != null) dustMaterial.SetColor("_Color", ShaftColor);
            if (shaftAcc > 0.25f || !Application.isPlaying)
            {
                shaftAcc = 0f;
                foreach (var s in shafts) if (s != null) s.Rebuild(LightDirection);
            }

            // 노출: lerp(밤 1.3, 낮 1.0) → postExposure(EV).
            // three.js의 ACESFilmic 톤매핑은 내부에서 색을 1/0.6배 키우므로 같은 밝기가 되게 그만큼 더함
            if (colorAdjustments == null && volume != null && volume.sharedProfile != null) volume.sharedProfile.TryGet(out colorAdjustments);
            if (colorAdjustments != null)
            {
                colorAdjustments.postExposure.overrideState = true;
                colorAdjustments.postExposure.value = Mathf.Log(Mathf.Lerp(lighting.exposureNight, lighting.exposureDay, Up) / 0.6f, 2f);
            }

            // 배경 그라데이션 + 낮의 은은한 빛 + 밤하늘 별
            if (skyMaterial != null)
            {
                var bg = Background(t);
                skyMaterial.SetColor("_Top", bg[0]);
                skyMaterial.SetColor("_Mid", bg[1]);
                skyMaterial.SetColor("_Bottom", bg[2]);
                var glow = new Color(1f, 240f / 255f, 215f / 255f, 0.5f * Up);
                skyMaterial.SetColor("_Glow", glow);
                skyMaterial.SetFloat("_Stars", Smooth(0.35f, 0.95f, 1f - Up));
                SkyOverride?.Invoke(skyMaterial); // 하늘 테마(SeasonLook)가 같은 자리에서 덮음 → 그리는 순서와 상관없이 반영
            }
        }
    }
}
