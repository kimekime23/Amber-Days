using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AmberDays.EditorTools
{
    /// <summary>
    /// 1단계: 빈 Cottage 씬을 만들고 빌드 설정 첫 번째 씬으로 등록.
    /// 배치 모드에서도 호출 가능: -executeMethod AmberDays.EditorTools.AmberDaysProjectSetup.CreateCottageSceneBatch
    /// </summary>
    public static class AmberDaysProjectSetup
    {
        public const string ScenePath = "Assets/AmberDays/Scenes/Cottage.unity";

        [MenuItem("Amber Days/Setup/Create Cottage Scene")]
        public static void CreateCottageScene()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
            {
                Debug.Log($"[AmberDays] {ScenePath} 이미 있음 — 새로 만들지 않음");
            }
            else
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorSceneManager.SaveScene(scene, ScenePath);
                Debug.Log($"[AmberDays] {ScenePath} 생성");
            }

            var scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        public static void CreateCottageSceneBatch()
        {
            CreateCottageScene();
            AssetDatabase.SaveAssets();
        }

        /// <summary>배치 검증용: Cottage 씬을 열어 보고 결과를 로그로 남김.</summary>
        public static void VerifyCottageSceneBatch()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Debug.Log($"[AmberDays] verify: opened={scene.IsValid()} name={scene.name} roots={scene.rootCount}");
        }
    }
}
