using System.Collections.Generic;
using System.IO;
using System.Linq;
using AmberDays.Interaction;
using AmberDays.Player;
using AmberDays.UI;
using AmberDays.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace AmberDays.EditorTools
{
    /// <summary>
    /// 낚시터 호숫가 씬(Lake.unity)을 코드로 만듦. 메뉴: Amber Days/Build Lake (다시 실행하면 씬을 새로 만듦).
    /// 같이 하는 일: 오두막 [Gameplay]에 호숫가 출입 지점(LakeExit) 추가, Build Settings에 Cottage(0)·Lake(1) 등록.
    /// 좌표: 카메라(yaw 135)가 +X·-Z 쪽을 내려다봄 → 화면 위쪽 = 호수, 화면 오른쪽(-X·-Z) = 오두막 가는 오솔길.
    /// </summary>
    public static partial class LakeBuilder
    {
        public const string ScenePath = "Assets/AmberDays/Scenes/Lake.unity";
        const string MatDir = "Assets/AmberDays/Art/Materials/Lake";
        const string ExitName = "LakeExit";

        // 호수: 타원(중심, 반지름)
        static readonly Vector2 LakeC = new Vector2(7f, -7f);
        static readonly Vector2 LakeR = new Vector2(6.5f, 5.5f);
        const float WaterY = 0.03f;
        const float DeckY = 0.07f;

        // 걷기 영역(x, z, w, h)
        static readonly Rect[] Walk =
        {
            Rect.MinMaxRect(-7f, -3.5f, 1.5f, 6f),    // 풀밭
            Rect.MinMaxRect(1.5f, -0.5f, 6f, 6f),     // 호숫가 동쪽
            Rect.MinMaxRect(2.45f, -5.1f, 3.55f, 0f), // 부두
            Rect.MinMaxRect(-10.8f, -1.7f, -6.5f, -0.3f), // 오두막 가는 오솔길
        };

        [MenuItem("Amber Days/Build Lake", priority = 1)]
        public static void BuildMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildAll();
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        /// <summary>배치 모드: -executeMethod AmberDays.EditorTools.LakeBuilder.BuildBatch</summary>
        public static void BuildBatch()
        {
            BuildAll();
            AssetDatabase.SaveAssets();
        }

        static void BuildAll()
        {
            BuildLakeScene();
            AddExitToCottageScene();
            RegisterBuildScenes();
            Debug.Log("[AmberDays] Build Lake: Lake.unity 생성, 오두막 출입 지점 추가, Build Settings 등록");
        }

        // ================================================================== 호숫가 씬

        static void BuildLakeScene()
        {
            EnsureFolder(MatDir);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var layout = SceneLayoutImporter.LoadLayout();
            InitIslandMeshes(layout);
            treeSpots.Clear();

            var world = new GameObject("[Lake]").transform;
            BuildGround(world);
            BuildWater(world);
            BuildDock(world);
            BuildNature(world);
            BuildGroundDecor(world);
            BuildPath(world);

            var walk = new GameObject("WalkArea").AddComponent<RectWalkArea>();
            walk.transform.SetParent(world, false);
            walk.rects = Walk;

            var systems = BuildSystems();
            BuildGameplay(layout, systems);

            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        static void BuildGround(Transform root)
        {
            // 오두막과 같은 떠 있는 가을 섬(LakeBuilder.Island.cs)
            BuildIsland(root);
            // 모래 테두리 → 호수 바닥(어두운 색) → 물
            Ellipse("Shore", root, LakeR + Vector2.one * 0.7f, 0.006f, Mat("Sand", new Color(0.83f, 0.74f, 0.55f), 0.1f));
            Ellipse("LakeBed", root, LakeR + Vector2.one * 0.15f, 0.012f, Mat("LakeBed", new Color(0.2f, 0.27f, 0.22f), 0.1f));
        }

        static void BuildWater(Transform root)
        {
            var shader = Shader.Find("AmberDays/LakeWater");
            var path = $"{MatDir}/LakeWater.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            m.shader = shader;
            m.SetVector("_Center", new Vector4(LakeC.x, LakeC.y, LakeR.x, LakeR.y));
            EditorUtility.SetDirty(m);
            var w = Ellipse("Water", root, LakeR, WaterY, m);
            w.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        static void BuildDock(Transform root)
        {
            var dock = new GameObject("Dock").transform;
            dock.SetParent(root, false);
            var plank = Mat("DockPlank", new Color(0.6f, 0.43f, 0.28f), 0.15f);
            var plankD = Mat("DockPlankDark", new Color(0.48f, 0.33f, 0.21f), 0.15f);
            var post = Mat("DockPost", new Color(0.36f, 0.25f, 0.17f), 0.1f);
            // 판자: z = 0.2 → -5.1, 폭 1.1
            int i = 0;
            for (float z = 0.2f; z > -5.1f; z -= 0.26f, i++)
                Prim(PrimitiveType.Cube, "Plank", dock, new Vector3(3f + (i % 3 - 1) * 0.015f, DeckY - 0.03f, z - 0.12f), new Vector3(1.1f, 0.06f, 0.23f), i % 2 == 0 ? plank : plankD);
            // 기둥(위로 조금 솟은 말뚝)
            foreach (var z in new[] { -0.2f, -2.6f, -5.0f })
                foreach (var x in new[] { 2.45f, 3.55f })
                    Prim(PrimitiveType.Cylinder, "Post", dock, new Vector3(x, 0.15f, z), new Vector3(0.12f, 0.3f, 0.12f), post);
            // 옆 받침
            foreach (var x in new[] { 2.5f, 3.5f })
                Prim(PrimitiveType.Cube, "Rail", dock, new Vector3(x, DeckY - 0.08f, -2.45f), new Vector3(0.08f, 0.06f, 5.3f), post);
            // 부두 끝 양동이와 작은 상자
            Prim(PrimitiveType.Cylinder, "Bucket", dock, new Vector3(3.38f, DeckY + 0.11f, -4.85f), new Vector3(0.2f, 0.11f, 0.2f), Mat("Bucket", new Color(0.55f, 0.62f, 0.66f), 0.5f));
            Prim(PrimitiveType.Cube, "TackleBox", dock, new Vector3(2.62f, DeckY + 0.07f, -4.7f), new Vector3(0.26f, 0.14f, 0.18f), Mat("TackleBox", new Color(0.33f, 0.5f, 0.4f), 0.3f));
        }

        static void BuildNature(Transform root)
        {
            var nature = new GameObject("Nature").transform;
            nature.SetParent(root, false);
            var rock = Pal("stone");
            var rockD = Pal("stoneD");
            var reed = HexM("#8a7a3e");
            var rockMesh = MeshBuilder.Icosphere(0.5f, 1, true, true).ToMesh("Rock");

            int n = 0;
            void Rock(float x, float z, float s, float yaw = 0f)
            {
                MeshGo("Rock", nature, rockMesh, new Vector3(x, -0.02f, z), new Vector3(s * 1.2f, s * 0.7f, s), n++ % 3 == 0 ? rockD : rock).transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            }
            void Reeds(float x, float z)
            {
                var t = new GameObject("Reeds").transform;
                t.SetParent(nature, false);
                t.localPosition = new Vector3(x, 0f, z);
                for (int i = 0; i < 7; i++)
                {
                    float a = i * 2.4f, r = 0.08f + (i % 3) * 0.1f, h = 0.35f + (i % 4) * 0.08f;
                    var c = Prim(PrimitiveType.Cylinder, "Reed", t, new Vector3(Mathf.Cos(a) * r, h, Mathf.Sin(a) * r), new Vector3(0.025f, h, 0.025f), reed);
                    c.transform.localRotation = Quaternion.Euler(Mathf.Sin(a) * 8f, 0f, Mathf.Cos(a) * 8f);
                    c.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                }
            }

            // 가장자리 숲(걷기 영역 밖): 오두막과 같은 단풍·은행나무. 섬 밖으로 나가는 자리는 Tree가 건너뜀
            Tree(nature, "maple", -8.4f, -4.8f, 0.85f); Tree(nature, "ginkgo", -6.2f, -5.6f, 0.8f); Tree(nature, "maple", -10.4f, -3.6f, 0.75f);
            Tree(nature, "ginkgo", -8.8f, 5.4f, 0.8f); Tree(nature, "maple", -12.2f, -3.0f, 0.7f); Tree(nature, "ginkgo", -3.6f, 7.6f, 0.75f);
            Tree(nature, "maple", 8.4f, 4.4f, 0.9f); Tree(nature, "ginkgo", 12.6f, -2.4f, 0.85f); Tree(nature, "maple", 0.8f, 7.8f, 0.7f);
            Tree(nature, "ginkgo", 4.8f, 7.4f, 0.75f); Tree(nature, "maple", -1.8f, -6.4f, 0.85f); Tree(nature, "ginkgo", -3.8f, -9.0f, 0.8f);
            Tree(nature, "maple", 1.2f, -11.4f, 0.85f); Tree(nature, "ginkgo", 9.0f, 1.6f, 0.7f); Tree(nature, "maple", 13.2f, -9.6f, 0.75f);

            // 바위
            Rock(1.9f, -3.2f, 0.7f, 20f); Rock(0.9f, -4.0f, 0.45f, 70f); Rock(4.3f, -0.95f, 0.5f, 10f);
            Rock(9.6f, -3.9f, 0.6f, 40f); Rock(-6.9f, 5.9f, 0.55f, 100f); Rock(5.6f, 5.9f, 0.4f, 0f);
            Rock(-7.4f, -3.4f, 0.65f, 150f); Rock(10.8f, -10.4f, 0.8f, 33f);

            // 갈대
            Reeds(1.2f, -3.6f); Reeds(4.9f, -0.75f); Reeds(2.1f, -1.5f); Reeds(6.3f, -1.1f); Reeds(12.6f, -5.5f);
        }

        static void BuildPath(Transform root)
        {
            var path = new GameObject("PathToCottage").transform;
            path.SetParent(root, false);
            var dirt = Mat("Dirt", new Color(0.66f, 0.53f, 0.37f), 0.05f);
            var stone = Mat("Stone", new Color(0.72f, 0.7f, 0.65f), 0.15f);
            // 흙길: 풀밭 가운데 → 오솔길 끝(-10.8, -1)
            Prim(PrimitiveType.Cube, "Dirt", path, new Vector3(-8.6f, 0.004f, -1f), new Vector3(4.6f, 0.01f, 1.25f), dirt).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            Prim(PrimitiveType.Cylinder, "DirtRound", path, new Vector3(-5.9f, 0.004f, -0.6f), new Vector3(2.2f, 0.005f, 2.0f), dirt).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            for (int i = 0; i < 6; i++)
                Prim(PrimitiveType.Cylinder, "StepStone", path, new Vector3(-6.9f - i * 0.7f, 0.015f, -1f + (i % 2 == 0 ? 0.18f : -0.15f)), new Vector3(0.42f, 0.02f, 0.36f), stone);

            // 오두막 쪽 표지판 + 상호작용(돌아가기)
            var sign = Signpost(path, new Vector3(-10.4f, 0f, -0.25f), 90f, "오두막");
            var ipGo = new GameObject("ReturnToCottage");
            ipGo.transform.SetParent(path, false);
            ipGo.transform.localPosition = new Vector3(-10.4f, 0f, -1f);
            var ip = ipGo.AddComponent<InteractionPoint>();
            ip.targetName = "cottage_path";
            ip.reach = 1.4f;
            ip.markerHeight = 1.2f;
            var door = ipGo.AddComponent<SceneDoorInteractable>();
            door.label = "오두막으로 돌아가기";
            door.targetScene = SceneTravel.CottageScene;
            door.targetEntry = "from_lake";

            var entry = new GameObject("Entry_from_cottage").AddComponent<SceneEntry>();
            entry.transform.SetParent(path, false);
            entry.transform.localPosition = new Vector3(-9.2f, 0f, -1f);
            entry.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            entry.id = "from_cottage";
        }

        // ================================================================== 시스템(조명·카메라·HUD)

        static Transform BuildSystems()
        {
            var root = new GameObject(SystemsBuilder.RootName).transform;

            var sunGo = new GameObject("Sun");
            sunGo.transform.SetParent(root, false);
            sunGo.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.9f, 0.76f);
            sun.intensity = 1.25f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.75f;
            sun.shadowBias = 0.02f;
            sun.shadowNormalBias = 0.3f;
            RenderSettings.sun = sun;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.66f, 0.72f, 0.8f);
            RenderSettings.ambientEquatorColor = new Color(0.6f, 0.58f, 0.5f);
            RenderSettings.ambientGroundColor = new Color(0.32f, 0.3f, 0.24f);
            var sky = AssetDatabase.LoadAssetAtPath<Material>("Assets/AmberDays/Art/Materials/Sky_Gradient.mat");
            if (sky != null) RenderSettings.skybox = sky;
            RenderSettings.fog = false;

            var volumeGo = new GameObject("GlobalVolume");
            volumeGo.transform.SetParent(root, false);
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10;
            volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/AmberDays/Settings/AmberDays_Volume.asset");

            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            var cam = camGo.GetComponent<Camera>();
            cam.orthographic = true;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 200f;
            cam.clearFlags = sky != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.75f, 0.84f, 0.9f);
            var urp = cam.GetUniversalAdditionalCameraData();
            urp.renderPostProcessing = true;
            urp.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            var rig = camGo.AddComponent<CameraRig>();
            rig.roomCenter = new Vector3(-1f, 0.6f, -0.5f);
            rig.idleFollow = 0.75f;
            rig.orthoLandscape = 6.6f;

            var hud = new GameObject("HUD");
            hud.transform.SetParent(root, false);
            var doc = hud.AddComponent<UIDocument>();
            doc.panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/AmberDays/Settings/AmberDays_Panel.asset");
            hud.AddComponent<HudView>();
            var es = new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
            es.transform.SetParent(root, false);
            es.GetComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>().AssignDefaultActions();
            return root;
        }

        static void BuildGameplay(SceneLayout L, Transform systems)
        {
            var root = new GameObject(GameplayBuilder.RootName).transform;

            var vfx = new GameObject("Vfx").AddComponent<Vfx>();
            vfx.transform.SetParent(root, false);
            vfx.alphaMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/AmberDays/Art/Materials/Particle_Alpha.mat");
            vfx.additiveMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/AmberDays/Art/Materials/Spark_Additive.mat");

            // 플레이어(오두막과 같은 프리팹). layoutJson은 비움 → 오두막 시작 위치·걷기 범위를 덮어쓰지 않음
            var playerGo = new GameObject("Player");
            playerGo.transform.SetParent(root, false);
            playerGo.transform.position = new Vector3(-9.2f, 0f, -1f);
            playerGo.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(GameplayBuilder.CharacterPrefab);
            if (prefab != null)
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, playerGo.transform);
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
            }
            var pc = playerGo.AddComponent<PlayerController>();
            pc.Yaw = 90f;
            if (L?.player != null)
            {
                pc.walkSpeed = L.player.walkSpeed;
                pc.runSpeed = L.player.runSpeed;
                pc.radius = L.player.radius;
            }
            playerGo.AddComponent<PlayerInteractor>();
            var rig = Object.FindFirstObjectByType<CameraRig>();
            pc.cameraRig = rig;
            rig.follow = playerGo.transform;
            // 편집 화면용 카메라 위치
            var rot = Quaternion.Euler(rig.pitch, rig.yaw, 0f);
            var target = Vector3.Lerp(rig.roomCenter, playerGo.transform.position + Vector3.up * 0.8f, rig.idleFollow);
            rig.transform.SetPositionAndRotation(target - rot * Vector3.forward * rig.distance, rot);
            rig.GetComponent<Camera>().orthographicSize = rig.orthoLandscape;

            // 낚시 지점(부두 끝)
            var fishGo = new GameObject("FishingSpot");
            fishGo.transform.SetParent(root, false);
            fishGo.transform.position = new Vector3(3f, DeckY, -4.75f);
            var ip = fishGo.AddComponent<InteractionPoint>();
            ip.targetName = "fishing";
            ip.reach = 1.3f;
            ip.markerHeight = 0.8f;
            var spot = fishGo.AddComponent<FishingSpot>();
            spot.waterY = WaterY;
            var stand = new GameObject("StandPoint").transform;
            stand.SetParent(fishGo.transform, false);
            stand.position = new Vector3(3f, 0f, -4.6f);
            stand.rotation = Quaternion.Euler(0f, 160f, 0f);
            spot.standPoint = stand;
            var cast = new GameObject("CastTarget").transform;
            cast.SetParent(fishGo.transform, false);
            cast.position = new Vector3(3.9f, WaterY, -7.4f);
            spot.castTarget = cast;
            spot.rodMaterial = Mat("Rod", new Color(0.45f, 0.3f, 0.18f), 0.3f);
            spot.bobberMaterial = Mat("Bobber", new Color(0.86f, 0.2f, 0.15f), 0.4f);
            spot.lineMaterial = UnlitMat("FishingLine", new Color(0.95f, 0.95f, 0.9f));
        }

        // ================================================================== 오두막 출입 지점

        /// <summary>오두막 씬을 열어 [Gameplay] 아래 LakeExit를 다시 만들고 저장.</summary>
        static void AddExitToCottageScene()
        {
            var scene = EditorSceneManager.OpenScene(AmberDaysProjectSetup.ScenePath, OpenSceneMode.Single);
            var gameplay = GameObject.Find(GameplayBuilder.RootName);
            if (gameplay == null)
            {
                Debug.LogWarning("[AmberDays] 오두막에 [Gameplay]가 없음 → Build Room From Layout을 먼저 실행하세요");
                return;
            }
            AddCottageExit(gameplay.transform);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        /// <summary>GameplayBuilder도 부름: 방의 열린 쪽(-X) 가장자리에 호숫가 가는 표지판·상호작용·도착 지점.</summary>
        public static void AddCottageExit(Transform gameplayRoot)
        {
            var old = gameplayRoot.Find(ExitName);
            if (old != null) Object.DestroyImmediate(old.gameObject);

            var pos = PickExitSpot();
            var exit = new GameObject(ExitName).transform;
            exit.SetParent(gameplayRoot, false);
            exit.position = pos;

            // 바깥 방향: -X 가장자리면 -X, +Z 가장자리면 +Z
            var outDir = pos.x <= -5.4f ? Vector3.left : Vector3.forward;
            var side = Vector3.Cross(Vector3.up, outDir);
            float outYaw = Mathf.Atan2(outDir.x, outDir.z) * Mathf.Rad2Deg;
            Signpost(exit, pos + outDir * 0.15f + side * 0.45f, outYaw, "호숫가");
            // 방 바깥으로 이어지는 디딤돌
            var stone = Mat("Stone", new Color(0.72f, 0.7f, 0.65f), 0.15f);
            for (int i = 0; i < 4; i++)
                Prim(PrimitiveType.Cylinder, "StepStone", exit, exit.InverseTransformPoint(pos + outDir * (0.75f + i * 0.65f) + side * (i % 2 == 0 ? 0.12f : -0.12f) + Vector3.up * 0.012f), new Vector3(0.4f, 0.015f, 0.34f), stone);

            var ipGo = new GameObject("GoToLake");
            ipGo.transform.SetParent(exit, false);
            ipGo.transform.position = pos;
            var ip = ipGo.AddComponent<InteractionPoint>();
            ip.targetName = "lake_path";
            ip.reach = 1.1f;
            ip.markerHeight = 1.2f;
            var door = ipGo.AddComponent<SceneDoorInteractable>();
            door.label = "호숫가로 가기";
            door.targetScene = SceneTravel.LakeScene;
            door.targetEntry = "from_cottage";

            var entry = new GameObject("Entry_from_lake").AddComponent<SceneEntry>();
            entry.transform.SetParent(exit, false);
            entry.transform.position = pos - outDir * 0.75f;
            entry.transform.rotation = Quaternion.Euler(0f, outYaw + 180f, 0f);
            entry.id = "from_lake";
        }

        /// <summary>-X 열린 쪽 가장자리에서 가구 충돌·다른 상호작용 지점과 떨어진 첫 자리.</summary>
        static Vector3 PickExitSpot()
        {
            var cols = Object.FindObjectsByType<FurnitureInstance>(FindObjectsSortMode.None).SelectMany(f => f.GetWorldColliders()).ToList();
            var ips = Object.FindObjectsByType<InteractionPoint>(FindObjectsSortMode.None).Where(i => i.targetName != "lake_path").Select(i => i.transform.position).ToList();
            // 열린 쪽 두 가장자리: -X 쪽(x=-5.55)과 +Z 쪽(z=4.75). 가구와 0.95 m, 다른 지점과 1.5 m 이상
            var candidates = new List<Vector3>();
            for (float z = 4.4f; z >= -4.2f; z -= 0.4f) candidates.Add(new Vector3(-5.55f, 0f, z));
            for (float x = -5.2f; x <= 4.8f; x += 0.4f) candidates.Add(new Vector3(x, 0f, 4.75f));
            foreach (var (minCol, minIp) in new[] { (0.95f, 1.5f), (0.7f, 1.2f) })
                foreach (var c in candidates)
                {
                    bool free = cols.All(w => Dist(c, w) > minCol) && ips.All(p => new Vector2(p.x - c.x, p.z - c.z).magnitude > minIp);
                    if (!free) continue;
                    Debug.Log($"[AmberDays] 오두막 출입 지점: ({c.x:0.00}, {c.z:0.00})");
                    return c;
                }
            Debug.LogWarning("[AmberDays] 오두막 출입 지점: 빈자리를 못 찾아 기본 위치 사용");
            return candidates[0];
        }

        static float Dist(Vector3 p, FootprintCollider.World c)
        {
            if (c.shape == FootprintCollider.Shape.Circle)
                return new Vector2(p.x - c.center.x, p.z - c.center.y).magnitude - c.radius;
            var l = Quaternion.Euler(0f, -c.yawDeg, 0f) * new Vector3(p.x - c.center.x, 0f, p.z - c.center.y);
            float dx = Mathf.Max(0f, Mathf.Abs(l.x) - c.halfExtents.x), dz = Mathf.Max(0f, Mathf.Abs(l.z) - c.halfExtents.y);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        // ================================================================== Build Settings

        static void RegisterBuildScenes()
        {
            var rest = EditorBuildSettings.scenes.Where(s => s.path != AmberDaysProjectSetup.ScenePath && s.path != ScenePath).ToList();
            rest.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            rest.Insert(0, new EditorBuildSettingsScene(AmberDaysProjectSetup.ScenePath, true));
            EditorBuildSettings.scenes = rest.ToArray();
        }

        // ================================================================== 도우미

        static GameObject Signpost(Transform parent, Vector3 worldPos, float yaw, string name)
        {
            var wood = Mat("SignWood", new Color(0.55f, 0.38f, 0.24f), 0.1f);
            var woodL = Mat("SignWoodLight", new Color(0.78f, 0.6f, 0.4f), 0.1f);
            var s = new GameObject("Signpost_" + name).transform;
            s.SetParent(parent, false);
            s.position = worldPos;
            s.rotation = Quaternion.Euler(0f, yaw, 0f);
            Prim(PrimitiveType.Cube, "Pole", s, new Vector3(0f, 0.5f, 0f), new Vector3(0.08f, 1f, 0.08f), wood);
            // 화살표 판자(로컬 +Z 쪽을 가리킴)
            Prim(PrimitiveType.Cube, "Board", s, new Vector3(0f, 0.85f, 0.18f), new Vector3(0.05f, 0.2f, 0.45f), woodL);
            var tip = Prim(PrimitiveType.Cube, "BoardTip", s, new Vector3(0f, 0.85f, 0.42f), new Vector3(0.05f, 0.14f, 0.14f), woodL);
            tip.transform.localRotation = Quaternion.Euler(45f, 0f, 0f);
            return s.gameObject;
        }

        static GameObject Ellipse(string name, Transform parent, Vector2 r, float y, Material m)
        {
            var pts = new List<Vector2>();
            for (int i = 0; i < 72; i++)
            {
                float a = i / 72f * Mathf.PI * 2f;
                // 살짝 울퉁불퉁한 호숫가
                float k = 1f + Mathf.Sin(a * 3f) * 0.035f + Mathf.Sin(a * 7f + 1f) * 0.02f;
                pts.Add(new Vector2(Mathf.Cos(a) * r.x * k, Mathf.Sin(a) * r.y * k));
            }
            var go = MeshGo(name, parent, MeshBuilder.FlatPolygon(pts).ToMesh(name), new Vector3(LakeC.x, y, LakeC.y), Vector3.one, m);
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        static GameObject MeshGo(string name, Transform parent, Mesh mesh, Vector3 localPos, Vector3 scale, Material m)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = m;
            return go;
        }

        static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material m)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = m;
            return go;
        }

        static Material Mat(string name, Color c, float smooth)
        {
            var path = $"{MatDir}/{name}.mat";
            EnsureFolder(MatDir);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material UnlitMat(string name, Color c)
        {
            var path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", c);
            EditorUtility.SetDirty(m);
            return m;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            Directory.CreateDirectory(path);
            AssetDatabase.Refresh();
        }
    }
}
