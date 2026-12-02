using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace AmberDays.EditorTools
{
    /// <summary>
    /// 플레이어 캐릭터(AmberGirl) FBX 임포트 설정.
    /// - AmberGirl.fbx: Humanoid, 이 모델로 Avatar 생성, 블렌드셰이프 임포트, 애니메이션 없음
    /// - Animations/AmberGirl@*.fbx: Humanoid, AmberGirl.fbx의 Avatar 복사, 클립 설정은 AmberGirl_animations.json 기준
    ///   (루프, In-place 루트 고정, Turn 클립만 루트 회전 허용, AnimationEvent, RootBlend 커브)
    /// Blender 쪽 원본은 CharacterWork/ (FBX는 Blender 5.2에서 Forward -Z / Up Y, 단위 m로 내보냄)
    /// </summary>
    public class AmberGirlImporter : AssetPostprocessor
    {
        public const string Root = "Assets/AmberDays/Art/Characters/AmberGirl/";
        public const string CharacterFbx = Root + "AmberGirl.fbx";
        public const string ManifestPath = Root + "AmberGirl_animations.json";

        /// <summary>갈아입는 옷(잠옷 등): 같은 뼈대로 스키닝된 메시. 게임 중 CharacterOutfit이 Resources에서 불러 뼈대에 다시 묶음.</summary>
        public const string OutfitDir = "Assets/AmberDays/Resources/Characters/";

        public override uint GetVersion() => 5;

        static bool InRoot(string p)
        {
            p = p.Replace('\\', '/');
            var name = Path.GetFileName(p);
            return p.StartsWith(Root) || (p.StartsWith(OutfitDir) && (name.StartsWith("AmberGirl_") || name.StartsWith("T_AmberGirl_")));
        }

        [System.Serializable] public class EventInfo { public float time; public string function; public string param; }
        [System.Serializable] public class CurveKey { public float t; public float v; }
        [System.Serializable] public class ClipInfo
        {
            public string name; public string file; public int frames; public float seconds; public bool loop;
            public bool rootMotionRotation; public string rootFrame; public EventInfo[] events; public string notes;
            [System.NonSerialized] public Dictionary<string, List<Vector2>> curves = new Dictionary<string, List<Vector2>>();
        }
        [System.Serializable] class Manifest { public int fps; public ClipInfo[] clips; }

        /// <summary>manifest JSON 읽기 (curves는 JsonUtility가 못 읽는 dict라 직접 파싱).</summary>
        public static List<ClipInfo> LoadManifest()
        {
            if (!File.Exists(ManifestPath)) return new List<ClipInfo>();
            var text = File.ReadAllText(ManifestPath);
            var m = JsonUtility.FromJson<Manifest>(text);
            var list = m?.clips?.ToList() ?? new List<ClipInfo>();
            // curves: "curves": {"RootBlend": [[0.0, 0], [0.28, 0], ...]}
            int idx = 0;
            foreach (var c in list)
            {
                c.curves = new Dictionary<string, List<Vector2>>();
                int at = text.IndexOf("\"name\": \"" + c.name + "\"", idx);
                if (at < 0) continue;
                int cv = text.IndexOf("\"curves\":", at);
                int nextClip = text.IndexOf("\"name\":", at + 8);
                if (cv < 0 || (nextClip > 0 && cv > nextClip)) continue;
                int open = text.IndexOf('{', cv);
                int depth = 0, end = open;
                for (int i = open; i < text.Length; i++)
                {
                    if (text[i] == '{') depth++;
                    else if (text[i] == '}') { depth--; if (depth == 0) { end = i; break; } }
                }
                var body = text.Substring(open + 1, end - open - 1);
                int k = 0;
                while (true)
                {
                    int q0 = body.IndexOf('"', k); if (q0 < 0) break;
                    int q1 = body.IndexOf('"', q0 + 1);
                    var key = body.Substring(q0 + 1, q1 - q0 - 1);
                    int a0 = body.IndexOf('[', q1);
                    int a1 = a0, d = 0;
                    for (int i = a0; i < body.Length; i++)
                    {
                        if (body[i] == '[') d++;
                        else if (body[i] == ']') { d--; if (d == 0) { a1 = i; break; } }
                    }
                    var pts = new List<Vector2>();
                    foreach (var pair in body.Substring(a0 + 1, a1 - a0 - 1).Split(new[] { "]" }, System.StringSplitOptions.RemoveEmptyEntries))
                    {
                        var nums = pair.Replace("[", "").Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToArray();
                        if (nums.Length == 2)
                            pts.Add(new Vector2(float.Parse(nums[0], System.Globalization.CultureInfo.InvariantCulture),
                                                float.Parse(nums[1], System.Globalization.CultureInfo.InvariantCulture)));
                    }
                    c.curves[key] = pts;
                    k = a1 + 1;
                }
                idx = at;
            }
            return list;
        }

        void OnPreprocessModel()
        {
            if (!InRoot(assetPath)) return;
            var mi = (ModelImporter)assetImporter;
            mi.globalScale = 1f;
            mi.useFileScale = true;
            mi.bakeAxisConversion = true;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importVisibility = false;
            mi.isReadable = false;
            mi.meshCompression = ModelImporterMeshCompression.Medium;
            mi.importBlendShapes = true;
            mi.importNormals = ModelImporterNormals.Import;
            mi.importBlendShapeNormals = ModelImporterNormals.Calculate;
            mi.normalCalculationMode = ModelImporterNormalCalculationMode.AreaAndAngleWeighted;
            mi.weldVertices = true;
            mi.skinWeights = ModelImporterSkinWeights.Standard;   // 4 bones (WebGL)
            mi.optimizeGameObjects = false;                       // 손/가슴 소켓 Transform이 필요
            mi.animationType = ModelImporterAnimationType.Human;
            mi.materialImportMode = ModelImporterMaterialImportMode.None;

            var file = Path.GetFileName(assetPath);
            if (assetPath.Replace('\\', '/').StartsWith(OutfitDir))
            {
                // 옷: 뼈 Transform만 있으면 됨(아바타·애니메이션 불필요)
                mi.animationType = ModelImporterAnimationType.Generic;
                mi.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
                mi.importAnimation = false;
                mi.importConstraints = false;
                mi.importBlendShapes = false;
                return;
            }
            if (file == "AmberGirl.fbx")
            {
                mi.isReadable = true;   // 잠옷을 입을 때 평상복 삼각형을 뺀 사본을 만듦(CharacterOutfit)
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                mi.importAnimation = false;
                mi.importConstraints = false;
                return;
            }
            if (!file.StartsWith("AmberGirl@")) return;

            mi.importAnimation = true;
            mi.animationCompression = ModelImporterAnimationCompression.Optimal;
            mi.resampleCurves = true;
            // Avatar 복사·클립 설정(루프, 이벤트, 커브, 마스크)은 AmberGirlCharacterBuilder.ConfigureClips가
            // 임포트 후 .meta에 기록함 (OnPreprocessModel 시점에는 take 정보가 비어 있을 수 있음).
            if (mi.sourceAvatar == null)
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        }

        /// <summary>manifest 기준으로 take 설정을 채움 (빌더에서 호출).</summary>
        public static ModelImporterClipAnimation ConfigureTake(ModelImporterClipAnimation take, string clipName, AvatarMask fullMask)
        {
            var info = LoadManifest().FirstOrDefault(c => c.name == clipName);
            take.name = clipName;
            take.loopTime = info != null && info.loop;
            take.loopPose = false;               // 이미 시작/끝 프레임이 이어지도록 제작됨
            take.lockRootRotation = !(info != null && info.rootMotionRotation);
            take.keepOriginalOrientation = true;
            take.lockRootHeightY = true;
            take.keepOriginalPositionY = true;   // 앉기/눕기의 엉덩이 높이를 포즈로 유지
            take.heightFromFeet = false;
            take.lockRootPositionXZ = true;      // In-place
            take.keepOriginalPositionXZ = true;
            take.mirror = false;
            if (info != null)
            {
                take.events = (info.events ?? new EventInfo[0]).Select(e => new AnimationEvent
                {
                    time = Mathf.Clamp01(e.time), functionName = e.function, stringParameter = e.param
                }).ToArray();
                take.curves = info.curves.Select(kv => new ClipAnimationInfoCurve
                {
                    name = kv.Key,
                    curve = MakeCurve(kv.Value)
                }).ToArray();
            }
            // 머리카락·양갈래·리본·치마·망토 본(비휴머노이드)의 후행 움직임 커브를 유지
            if (fullMask != null)
            {
                take.maskType = ClipAnimationMaskType.CreateFromThisModel;
                take.ConfigureClipFromMask(fullMask);
            }
            return take;
        }

        static AnimationCurve MakeCurve(List<Vector2> pts)
        {
            var c = new AnimationCurve(pts.Select(p => new Keyframe(p.x, p.y, 0, 0)).ToArray());
            return c;
        }

        void OnPreprocessTexture()
        {
            if (!InRoot(assetPath)) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = true;
            ti.maxTextureSize = 2048;
            ti.mipmapEnabled = true;
            ti.textureCompression = TextureImporterCompression.Compressed;
            // WebGL: 1024로 충분(캐릭터 화면 크기가 작음)
            var web = ti.GetPlatformTextureSettings("WebGL");
            web.overridden = true;
            web.maxTextureSize = 1024;
            web.format = TextureImporterFormat.Automatic;
            ti.SetPlatformTextureSettings(web);
        }
    }
}
