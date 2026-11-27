using System.IO;
using AmberDays.UI;
using AmberDays.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace AmberDays.EditorTools
{
    /// <summary>
    /// 3단계: 카메라·조명·낮밤 시스템을 [Systems] 루트에 조립. Build Room From Layout이 매번 다시 만듦.
    /// 만드는 에셋: 볼륨 프로파일(ACES·노출·블룸), 하늘/빛줄기/먼지 머티리얼, UI 패널 설정.
    /// </summary>
    public static class SystemsBuilder
    {
        public const string RootName = "[Systems]";
        const string MatDir = "Assets/AmberDays/Art/Materials";
        const string SettingsDir = "Assets/AmberDays/Settings";

        public static void Build(SceneLayout L)
        {
            foreach (var n in new[] { RootName, "Sun", "Fill" })
            {
                var old = GameObject.Find(n);
                if (old != null && old.transform.parent == null) Object.DestroyImmediate(old);
            }
            EnsureFolder(MatDir);
            EnsureFolder(SettingsDir);
            var layoutJson = AssetDatabase.LoadAssetAtPath<TextAsset>(SceneLayoutImporter.LayoutPath);
            var root = new GameObject(RootName).transform;

            // 해/달 + 보조광
            var sun = NewLight(root, "Sun", LightShadows.Soft);
            sun.shadowStrength = 0.9f;
            var fill = NewLight(root, "Fill", LightShadows.None);
            RenderSettings.sun = sun;

            // 후처리 볼륨: ACES, 노출(TimeOfDay가 조절), 은은한 블룸
            var volumeGo = new GameObject("GlobalVolume");
            volumeGo.transform.SetParent(root, false);
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10;
            volume.sharedProfile = BuildVolumeProfile(L);

            // 머티리얼
            var sky = LoadOrCreateMaterial("Sky_Gradient", "AmberDays/GradientSky");
            var shaftMat = LoadOrCreateMaterial("WindowShaft_Additive", "AmberDays/Additive");
            shaftMat.renderQueue = 3010;
            var dustMat = LoadOrCreateMaterial("Dust_Additive", "AmberDays/Additive");
            dustMat.SetFloat("_SoftDot", 1f);
            dustMat.EnableKeyword("_SOFTDOT");
            var flyMat = LoadOrCreateMaterial("Firefly_Additive", "AmberDays/Additive");
            flyMat.SetFloat("_SoftDot", 1f);
            flyMat.EnableKeyword("_SOFTDOT");
            RenderSettings.skybox = sky;

            // 창문 빛줄기(뒷벽 창 두 개)
            var shaftsRoot = new GameObject("WindowShafts").transform;
            shaftsRoot.SetParent(root, false);
            WindowShaft bigShaft = null;
            var tod = new GameObject("TimeOfDay").AddComponent<TimeOfDay>();
            tod.transform.SetParent(root, false);
            foreach (var w in L.room.windows)
            {
                if (w.xRangeUnity == null) continue; // 옆 창은 빛줄기 없음(프로토타입과 같음)
                var go = new GameObject("Shaft_" + w.id, typeof(MeshFilter), typeof(MeshRenderer), typeof(WindowShaft));
                go.transform.SetParent(shaftsRoot, false);
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = shaftMat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                var s = go.GetComponent<WindowShaft>();
                float z = L.room.floorUnity.zMin, x0 = w.xRangeUnity[0], x1 = w.xRangeUnity[1], y0 = w.yRange[0], y1 = w.yRange[1];
                s.corners = new[] { new Vector3(x0, y0, z), new Vector3(x1, y0, z), new Vector3(x1, y1, z), new Vector3(x0, y1, z) };
                tod.shafts.Add(s);
                if (w.id == "big_window") bigShaft = s;
            }

            // 먼지(큰 창 빛줄기 안), 반딧불(밤, 바깥)
            var dust = NewParticles(root, "DustMotes", dustMat, 60).AddComponent<DustMotes>();
            dust.window = bigShaft;
            var flies = NewParticles(root, "Fireflies", flyMat, 46).AddComponent<Fireflies>();
            flies.groundY = L.outdoor.groundY;

            // 낮밤
            tod.layoutJson = layoutJson;
            tod.sun = sun;
            tod.fill = fill;
            tod.volume = volume;
            tod.skyMaterial = sky;
            tod.shaftMaterial = shaftMat;
            tod.dustMaterial = dustMat;
            tod.glassMaterial = AssetDatabase.LoadAssetAtPath<Material>($"{SceneLayoutImporter.MaterialDir}/PH_glass.mat");
            tod.bulbMaterial = AssetDatabase.LoadAssetAtPath<Material>($"{SceneLayoutImporter.MaterialDir}/PH_bulb.mat");

            // 카메라
            var camGo = GameObject.Find("Main Camera") ?? new GameObject("Main Camera", typeof(Camera));
            camGo.tag = "MainCamera";
            if (camGo.GetComponent<AudioListener>() == null) camGo.AddComponent<AudioListener>();
            var cam = camGo.GetComponent<Camera>();
            cam.orthographic = true;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 200f;
            cam.clearFlags = CameraClearFlags.Skybox;
            var urp = cam.GetUniversalAdditionalCameraData();
            urp.renderPostProcessing = true;
            urp.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            // 에디터의 GetComponent는 없을 때 '가짜 null'을 돌려줄 수 있어 ?? 대신 명시적으로 확인
            var rig = camGo.GetComponent<CameraRig>();
            if (rig == null) rig = camGo.AddComponent<CameraRig>();
            rig.layoutJson = layoutJson;

            // 우측 상단 시간 버튼
            var hud = new GameObject("HUD");
            hud.transform.SetParent(root, false);
            var doc = hud.AddComponent<UIDocument>();
            doc.panelSettings = LoadOrCreatePanelSettings();
            hud.AddComponent<TopRightButtons>().time = tod;
            // 새 Input System 전용 프로젝트라 UI Toolkit이 클릭을 받으려면 EventSystem + InputSystemUIInputModule이 필요
            var es = new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
            es.transform.SetParent(root, false);
            // 코드로 붙이면 Reset이 안 불려 입력 액션이 비어 있음 → 기본 UI 액션을 직접 연결
            es.GetComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>().AssignDefaultActions();

            // 편집 화면용 기준 상태: 15시
            tod.LoadData();
            tod.CacheLamps();
            tod.hour = L.timeOfDay?.startHour ?? 15f;
            tod.Apply();
            PlaceCameraForEditor(cam, rig, L);
        }

        static void PlaceCameraForEditor(Camera cam, CameraRig rig, SceneLayout L)
        {
            var c = L.camera;
            var rot = Quaternion.Euler(LayoutMath.V3(c.eulerUnity));
            var target = Vector3.Lerp(new Vector3(-0.1f, 0.9f, 0f), LayoutMath.V3(L.player.spawnUnity) + Vector3.up * 0.8f, 0.28f);
            cam.transform.SetPositionAndRotation(target - rot * Vector3.forward * c.distance, rot);
            cam.orthographicSize = c.orthoSizeLandscape;
        }

        static Light NewLight(Transform parent, string name, LightShadows shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var l = go.AddComponent<Light>();
            l.type = LightType.Directional;
            l.shadows = shadows;
            l.shadowBias = 0.02f;
            l.shadowNormalBias = 0.3f;
            return l;
        }

        static GameObject NewParticles(Transform parent, string name, Material mat, int max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.maxParticles = max;
            main.startLifetime = 1e6f;
            main.startSpeed = 0f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.enabled = false;
            var sh = ps.shape;
            sh.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        static VolumeProfile BuildVolumeProfile(SceneLayout L)
        {
            var path = $"{SettingsDir}/AmberDays_Volume.asset";
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);

            var tm = profile.Add<Tonemapping>();
            tm.mode.Override(L.lighting?.tonemapping == "ACES" ? TonemappingMode.ACES : TonemappingMode.Neutral);
            var ca = profile.Add<ColorAdjustments>();
            ca.postExposure.Override(0f);
            var bloom = profile.Add<Bloom>();
            bloom.intensity.Override(0.35f);
            bloom.threshold.Override(1.0f);
            bloom.scatter.Override(0.6f);
            foreach (var comp in profile.components)
            {
                comp.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(comp, profile);
            }
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        static Material LoadOrCreateMaterial(string name, string shaderName)
        {
            var path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = Shader.Find(shaderName);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            else if (m.shader != shader) m.shader = shader;
            return m;
        }

        static PanelSettings LoadOrCreatePanelSettings()
        {
            var path = $"{SettingsDir}/AmberDays_Panel.asset";
            var ps = AssetDatabase.LoadAssetAtPath<PanelSettings>(path);
            if (ps == null)
            {
                ps = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(ps, path);
            }
            ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            ps.referenceResolution = new Vector2Int(1600, 900);
            ps.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            ps.match = 0.5f;
            EditorUtility.SetDirty(ps);
            return ps;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            Directory.CreateDirectory(path);
            AssetDatabase.Refresh();
        }
    }
}
