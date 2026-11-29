using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace AmberDays.EditorTools
{
    /// <summary>
    /// 고양이 FBX 임포트 설정 (Blender 원본: CharacterWork/Cat/scripts/cat_build.py).
    /// - Cat.fbx: Generic, 이 모델로 Avatar 생성, 애니메이션 없음 (작업 크기: 머리 꼭대기 0.44m, 프리팹이 0.676배)
    /// - Animations/Cat@*.fbx: Generic, 스켈레톤만, 클립 설정은 CatCharacterBuilder가 Cat_animations.json 기준으로 기록
    /// FBX는 Blender 5.2에서 Forward -Z / Up Y, 단위 m (AmberGirl과 같은 설정)
    /// </summary>
    public class CatImporter : AssetPostprocessor
    {
        public const string Root = "Assets/AmberDays/Art/Characters/Cat/";
        public const string CharacterFbx = Root + "Cat.fbx";
        public const string ManifestPath = Root + "Cat_animations.json";

        public override uint GetVersion() => 1;

        static bool InRoot(string p) => p.Replace('\\', '/').StartsWith(Root);

        [System.Serializable] public class ClipInfo
        {
            public string name; public string file; public int frames; public float seconds; public bool loop;
            public float playSeconds; public float nativeSpeed; public string notes;
        }
        [System.Serializable] class Manifest { public int fps; public ClipInfo[] clips; }

        public static List<ClipInfo> LoadManifest()
        {
            if (!File.Exists(ManifestPath)) return new List<ClipInfo>();
            var m = JsonUtility.FromJson<Manifest>(File.ReadAllText(ManifestPath));
            return m?.clips?.ToList() ?? new List<ClipInfo>();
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
            mi.importBlendShapes = false;
            mi.isReadable = false;
            mi.meshCompression = ModelImporterMeshCompression.Medium;
            mi.importNormals = ModelImporterNormals.Import;
            mi.weldVertices = true;
            mi.skinWeights = ModelImporterSkinWeights.Standard;   // 4 bones (WebGL)
            mi.optimizeGameObjects = false;                       // CatAnimatorDriver가 Head 본을 찾음
            mi.animationType = ModelImporterAnimationType.Generic;
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.importConstraints = false;
            // 클립 FBX는 최상위 노드가 CatRig 하나뿐이라, 그대로면 Unity가 그 노드를 루트로 합쳐
            // 커브 경로가 "Root/..."가 되고 Cat.fbx("CatRig/Root/...")와 어긋남 → 계층 유지
            mi.preserveHierarchy = true;

            var file = Path.GetFileName(assetPath);
            if (file == "Cat.fbx")
            {
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                mi.importAnimation = false;
                return;
            }
            if (!file.StartsWith("Cat@")) return;
            mi.importAnimation = true;
            mi.animationCompression = ModelImporterAnimationCompression.Optimal;
            mi.resampleCurves = true;
            // Generic + 루트 모션 없음: 클립은 Transform 경로(CatRig/Root/...)로 묶이므로 Avatar가 필요 없음
            // (스켈레톤만 든 FBX라 Cat.fbx Avatar를 복사하면 메시 노드가 없어 경고가 남)
            mi.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
        }

        /// <summary>manifest 기준 take 설정 (빌더에서 호출). 제자리 클립, 루트 모션 없음.</summary>
        public static ModelImporterClipAnimation ConfigureTake(ModelImporterClipAnimation take, string clipName)
        {
            var info = LoadManifest().FirstOrDefault(c => c.name == clipName);
            take.name = clipName;
            take.loopTime = info != null && info.loop;
            take.loopPose = false;            // 시작/끝 프레임이 이미 이어지게 구움
            take.lockRootRotation = true;
            take.lockRootHeightY = true;
            take.lockRootPositionXZ = true;
            take.keepOriginalOrientation = true;
            take.keepOriginalPositionY = true;
            take.keepOriginalPositionXZ = true;
            take.mirror = false;
            take.events = new AnimationEvent[0];
            return take;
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
            var web = ti.GetPlatformTextureSettings("WebGL");
            web.overridden = true;
            web.maxTextureSize = 512;          // 게임 화면에서 고양이는 아주 작음
            web.format = TextureImporterFormat.Automatic;
            ti.SetPlatformTextureSettings(web);
        }
    }
}
