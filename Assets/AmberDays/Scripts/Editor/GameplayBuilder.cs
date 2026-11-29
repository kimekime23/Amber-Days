using System.IO;
using System.Linq;
using AmberDays.Cat;
using AmberDays.Interaction;
using AmberDays.Player;
using AmberDays.UI;
using AmberDays.World;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AmberDays.EditorTools
{
    /// <summary>
    /// 4단계: 플레이어·고양이·연출 입자를 [Gameplay]에 만들고, 상호작용 지점마다 알맞은 컴포넌트를 붙임.
    /// Build Room From Layout(과 Swap Furniture To FBX)이 매번 다시 만듦.
    /// 캐릭터는 프리팹 하나만 바꾸면 되도록 PlayerController 자식으로 둠.
    /// </summary>
    public static class GameplayBuilder
    {
        public const string RootName = "[Gameplay]";
        public const string CharacterPrefab = "Assets/AmberDays/Prefabs/Characters/AmberGirl_Player.prefab";
        public const string CatPrefab = "Assets/AmberDays/Prefabs/Characters/Cat.prefab";
        const string MatDir = "Assets/AmberDays/Art/Materials";

        public static void Build(SceneLayout L)
        {
            var old = GameObject.Find(RootName);
            if (old != null) Object.DestroyImmediate(old);
            var root = new GameObject(RootName).transform;
            var layoutJson = AssetDatabase.LoadAssetAtPath<TextAsset>(SceneLayoutImporter.LayoutPath);

            var flameMat = Material("Flame_Additive", "AmberDays/Additive", false);
            var vfx = new GameObject("Vfx").AddComponent<Vfx>();
            vfx.transform.SetParent(root, false);
            vfx.alphaMaterial = Material("Particle_Alpha", "AmberDays/ParticleAlpha", false);
            vfx.additiveMaterial = Material("Spark_Additive", "AmberDays/Additive", true);

            // 플레이어
            var playerGo = new GameObject("Player");
            playerGo.transform.SetParent(root, false);
            playerGo.transform.position = LayoutMath.V3(L.player.spawnUnity);
            playerGo.transform.rotation = Quaternion.Euler(0f, L.player.spawnYawDegUnity, 0f);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterPrefab);
            if (prefab != null)
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, playerGo.transform);
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
            }
            else
            {
                Debug.LogWarning($"[AmberDays] 캐릭터 프리팹이 없음({CharacterPrefab}) → 캡슐 임시 모델");
                var cap = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                Object.DestroyImmediate(cap.GetComponent<Collider>());
                cap.transform.SetParent(playerGo.transform, false);
                cap.transform.localPosition = Vector3.up * 0.5f;
                cap.transform.localScale = new Vector3(0.4f, 0.5f, 0.4f);
            }
            var pc = playerGo.AddComponent<PlayerController>();
            pc.layoutJson = layoutJson;
            playerGo.AddComponent<PlayerInteractor>();
            var rig = Object.FindFirstObjectByType<CameraRig>();
            if (rig != null)
            {
                pc.cameraRig = rig;
                rig.follow = playerGo.transform;
            }

            // 고양이
            var catGo = new GameObject("Cat");
            catGo.transform.SetParent(root, false);
            var catPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CatPrefab);
            if (catPrefab != null)
            {
                // 리깅 모델: 자식 Animator가 있으면 CatBrain이 CatAnimatorDriver를, 없으면 임시 몸을 붙임
                var model = (GameObject)PrefabUtility.InstantiatePrefab(catPrefab, catGo.transform);
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
            }
            var cat = catGo.AddComponent<CatBrain>();
            cat.layoutJson = layoutJson;

            // 벽난로·오븐·주전자·커튼
            var furn = Object.FindObjectsByType<FurnitureInstance>(FindObjectsSortMode.None).ToDictionary(f => f.id);
            var anchors = Object.FindObjectsByType<PropAnchor>(FindObjectsSortMode.None);
            if (furn.TryGetValue("fireplace", out var fpFurn))
            {
                var fp = fpFurn.gameObject.AddComponent<FirePlace>();
                fp.center = anchors.FirstOrDefault(a => a.kind == PropAnchor.Kind.FireCenter)?.transform;
                fp.fireLight = fpFurn.GetComponentsInChildren<Light>(true).FirstOrDefault(l => l.name == "Light_Fireplace");
                fp.chimneyTop = Child(fpFurn.transform, "Chimney");
                fp.flameMaterial = flameMat;
            }
            if (furn.TryGetValue("kitchen_counter", out var kitchen))
            {
                var oven = kitchen.gameObject.AddComponent<Oven>();
                oven.door = Child(kitchen.transform, "OvenDoor");
                oven.window = oven.door != null ? Child(oven.door, "Window")?.GetComponent<Renderer>() : null;
            }
            var kettleAnchor = anchors.FirstOrDefault(a => a.kind == PropAnchor.Kind.Kettle);
            if (kettleAnchor != null) kettleAnchor.gameObject.AddComponent<Kettle>().flameMaterial = flameMat;
            var bigWindow = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).FirstOrDefault(t => t.name == "big_window");
            if (bigWindow != null)
            {
                var c = bigWindow.gameObject.AddComponent<Curtain>();
                c.left = Child(bigWindow, "Curtain_L");
                c.right = Child(bigWindow, "Curtain_R");
            }

            // 상호작용 지점 → 컴포넌트
            int count = 0;
            foreach (var ip in Object.FindObjectsByType<InteractionPoint>(FindObjectsSortMode.None))
            {
                switch (ip.targetName)
                {
                    case "logs": Add<LogBasketInteractable>(ip); break;
                    case "fire": Add<FireInteractable>(ip); break;
                    case "sweetpotato":
                    case "chestnut":
                    case "marshmallow": Add<FoodSourceInteractable>(ip); break;
                    case "oven": Add<OvenInteractable>(ip); break;
                    case "kettle": Add<KettleInteractable>(ip); break;
                    case "seat": Add<SeatInteractable>(ip); break;
                    case "mug": Add<MugInteractable>(ip); break;
                    case "book": Add<BookInteractable>(ip); break;
                    case "shelf": Add<ShelfInteractable>(ip); break;
                    case "curtain": Add<CurtainInteractable>(ip); break;
                    case "jar": Add<JarInteractable>(ip); break;
                    case "easel": Add<EaselInteractable>(ip); break;
                    case "cat": Add<CatInteractable>(ip).cat = cat; break;
                    default:
                        Debug.LogWarning($"[AmberDays] 상호작용 컴포넌트가 없는 지점: {ip.targetName}");
                        continue;
                }
                count++;
            }

            // 호숫가로 가는 출입 지점(Build Lake와 같은 코드)
            LakeBuilder.AddCottageExit(root);

            // 화면 안내
            var hud = GameObject.Find(SystemsBuilder.RootName + "/HUD");
            if (hud != null && hud.GetComponent<HudView>() == null) hud.AddComponent<HudView>();
            // 6단계: 다이어리·그림판·가구 배치(화면 안내보다 위에 그려지도록 뒤에 붙임)
            if (hud != null)
            {
                if (hud.GetComponent<DiaryPanel>() == null) hud.AddComponent<DiaryPanel>();
                if (hud.GetComponent<PaintPanel>() == null) hud.AddComponent<PaintPanel>();
                if (hud.GetComponent<FurnitureEditor>() == null) hud.AddComponent<FurnitureEditor>();
            }

            Debug.Log($"[AmberDays] Gameplay: 플레이어({(prefab != null ? prefab.name : "캡슐")}), 고양이, 상호작용 컴포넌트 {count}개");
        }

        static T Add<T>(InteractionPoint ip) where T : Component
        {
            var c = ip.GetComponent<T>();
            return c != null ? c : ip.gameObject.AddComponent<T>();
        }

        static Transform Child(Transform root, string name) =>
            root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        static Material Material(string name, string shader, bool softDot)
        {
            if (!AssetDatabase.IsValidFolder(MatDir))
            {
                Directory.CreateDirectory(MatDir);
                AssetDatabase.Refresh();
            }
            var path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(m, path);
            }
            if (softDot)
            {
                m.SetFloat("_SoftDot", 1f);
                m.EnableKeyword("_SOFTDOT");
            }
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
