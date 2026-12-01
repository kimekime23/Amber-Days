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
            Rect.MinMaxRect(1.5f, -2.6f, 2.6f, -0.5f),    // 풀밭 → 부두 물가(없으면 서쪽에서 오다 풀밭 모서리에 막힘)
        };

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

        /// <summary>오솔길이 방 바닥을 떠나는 x (방 +Z 열린 쪽, 카메라 쪽 마당 가운데).</summary>
        const float YardPathX = 1.0f;

        /// <summary>
        /// GameplayBuilder도 부름: 방의 +Z 열린 쪽(카메라 쪽)에서 마당으로 내려가는 계단 + 흙 오솔길을 섬 가장자리까지 깔고,
        /// 길 끝에 호숫가 표지판·상호작용·도착 지점. 걷기 영역(CottageYardPath)이 방 + 길이 되고, 길은 땅 높이(groundY)를 따라감.
        /// </summary>
        public static void AddCottageExit(Transform gameplayRoot)
        {
            var old = gameplayRoot.Find(ExitName);
            if (old != null) Object.DestroyImmediate(old.gameObject);

            var L = SceneLayoutImporter.LoadLayout();
            var wb = L.room.walkBoundsUnity;
            var fl = L.room.floorUnity;
            float gy = L.outdoor.groundY;
            float px = YardPathX, z0 = fl.zMax;
            // 길 끝: 섬 가장자리에서 1.3 m 안쪽
            float zEnd = z0 + 1f;
            while (zEnd < z0 + 12f && IslandShape.Inside(px, zEnd + 0.1f, 1.3f)) zEnd += 0.1f;

            var exit = new GameObject(ExitName).transform;
            exit.SetParent(gameplayRoot, false);
            exit.position = Vector3.zero;

            // 걷기 영역: 방 + 오솔길(계단 포함) + 끝의 작은 공터
            var area = exit.gameObject.AddComponent<CottageYardPath>();
            area.room = Rect.MinMaxRect(wb.xMin, wb.zMin, wb.xMax, wb.zMax);
            area.floor = Rect.MinMaxRect(fl.xMin, fl.zMin, fl.xMax, fl.zMax);
            area.groundY = gy;
            area.stepDepth = 0.5f;
            area.freeYard = true;
            area.posts = CottageYardPath.TreePosts(L);
            area.path = new[]
            {
                Rect.MinMaxRect(px - 0.6f, wb.zMax - 0.3f, px + 0.6f, zEnd + 0.3f),
                Rect.MinMaxRect(px - 1.1f, zEnd - 0.9f, px + 1.1f, zEnd + 0.5f),
            };

            // 나무 계단 두 칸(방 바닥 0 → 땅 gy)
            var wood = Mat("StepWood", new Color(0.55f, 0.37f, 0.22f), 0.12f);
            for (int i = 0; i < 2; i++)
            {
                float top = gy * (i + 1) / 3f;
                Prim(PrimitiveType.Cube, "Step" + (i + 1), exit, new Vector3(px, (top + gy) * 0.5f, z0 + 0.125f + i * 0.25f),
                    new Vector3(1.3f, top - gy, 0.25f), wood);
            }

            // 흙 오솔길(살짝 구불구불) + 디딤돌
            var dirt = Mat("YardDirt", new Color(0.62f, 0.47f, 0.31f), 0.05f);
            var left = new List<Vector2>();
            var right = new List<Vector2>();
            for (float z = z0 + 0.45f; z <= zEnd + 0.35f; z += 0.25f)
            {
                float w = 0.5f + 0.06f * Mathf.Sin(z * 2.3f);
                float c = px + 0.08f * Mathf.Sin(z * 1.1f + 0.5f);
                left.Add(new Vector2(c - w, z));
                right.Add(new Vector2(c + w + 0.04f * Mathf.Sin(z * 3.1f), z));
            }
            // 끝은 둥글게 넓혀 공터처럼
            var outline = new List<Vector2>(right);
            for (int i = 0; i <= 10; i++)
            {
                float a = i / 10f * Mathf.PI;
                outline.Add(new Vector2(px + Mathf.Cos(a) * 1.0f, zEnd + 0.35f + Mathf.Sin(a) * 0.35f));
            }
            for (int i = left.Count - 1; i >= 0; i--) outline.Add(left[i]);
            var dirtGo = MeshGo("YardPathDirt", exit, MeshBuilder.FlatPolygon(outline).ToMesh("YardPathDirt"), new Vector3(0f, gy + 0.014f, 0f), Vector3.one, dirt);
            dirtGo.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            var stone = Mat("Stone", new Color(0.72f, 0.7f, 0.65f), 0.15f);
            int n = 0;
            for (float z = z0 + 0.9f; z < zEnd - 0.4f; z += 0.7f, n++)
                Prim(PrimitiveType.Cylinder, "StepStone", exit, new Vector3(px + (n % 2 == 0 ? 0.13f : -0.13f), gy + 0.024f, z), new Vector3(0.42f, 0.015f, 0.34f), stone);

            // 길 끝: 표지판(+Z, 섬 바깥 = 호숫가 쪽을 가리킴) + 상호작용 + 돌아올 때 도착 지점
            Signpost(exit, new Vector3(px + 0.75f, gy, zEnd + 0.1f), 0f, "호숫가");
            var ipGo = new GameObject("GoToLake");
            ipGo.transform.SetParent(exit, false);
            ipGo.transform.position = new Vector3(px, gy, zEnd);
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
            entry.transform.position = new Vector3(px, gy, zEnd - 0.9f);
            entry.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            entry.id = "from_lake";
            Debug.Log($"[AmberDays] 호숫가 오솔길: 방 +Z 가장자리 x {px:0.0} → 길 끝 z {zEnd:0.00}");
        }

        /// <summary>디버그 창 버튼: 지금 열린 오두막 씬에 오솔길·출구만 다시 만듦(씬의 다른 것은 그대로, 저장은 직접).</summary>
        public static void RebuildCottageExitMenu()
        {
            var gameplay = GameObject.Find(GameplayBuilder.RootName);
            if (gameplay == null || SceneManager.GetActiveScene().path != AmberDaysProjectSetup.ScenePath)
            {
                EditorUtility.DisplayDialog("호숫가 오솔길", "오두막 씬(Cottage.unity)을 열고 다시 눌러 주세요.", "확인");
                return;
            }
            Undo.RegisterFullObjectHierarchyUndo(gameplay, "호숫가 오솔길");
            AddCottageExit(gameplay.transform);
            EditorSceneManager.MarkSceneDirty(gameplay.scene);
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
