using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using AmberDays.World;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;

namespace AmberDays.EditorTools
{
    /// <summary>
    /// 씬에서 손으로 옮긴 가구 위치를 방 다시 만들기(Build Room / Swap FBX / Revert)에도 유지.
    /// - Capture(): 다시 만들기 직전, 지금 씬 가구 중 "만들 때 위치"(built_poses.json)와 다른 것을 manual_poses.json에 기록
    ///   (built_poses가 없으면 FurnitureInstance.defaultPosition과 비교)
    /// - Apply(): 다시 만든 뒤, 만들어진 위치를 built_poses.json에 적고 manual_poses.json 위치로 옮김
    /// 가구 안의 모델(Visual)만 옮긴 경우도 그 자리를 가구 위치로 기억(좌석·충돌이 모델과 어긋나지 않게).
    /// 가구를 처음 위치로 돌려놓으면 다음 Capture 때 목록에서 빠짐. 좌석·소품·고양이 잠자리는 가구 자식이라 같이 움직임.
    /// </summary>
    public static class ManualPoseKeeper
    {
        public const string ManualPath = "Assets/AmberDays/Data/manual_poses.json";
        public const string BuiltPath = "Assets/AmberDays/Data/built_poses.json";
        const float PosEps = 0.01f, YawEps = 0.5f;

        public class Pose
        {
            public float x, z, yaw;
        }

        static Dictionary<string, Pose> Read(string path)
        {
            if (!File.Exists(path)) return new Dictionary<string, Pose>();
            return JsonConvert.DeserializeObject<Dictionary<string, Pose>>(File.ReadAllText(path)) ?? new Dictionary<string, Pose>();
        }

        static void Write(string path, Dictionary<string, Pose> poses)
        {
            var sorted = poses.OrderBy(k => k.Key).ToDictionary(k => k.Key, k => k.Value);
            File.WriteAllText(path, JsonConvert.SerializeObject(sorted, Formatting.Indented), new UTF8Encoding(false));
            AssetDatabase.ImportAsset(path);
        }

        static Pose PoseOf(Transform t) => new Pose
        {
            x = Mathf.Round(t.position.x * 1000f) / 1000f,
            z = Mathf.Round(t.position.z * 1000f) / 1000f,
            yaw = Mathf.Round(Mathf.Repeat(t.eulerAngles.y, 360f) * 10f) / 10f,
        };

        static bool Same(Pose a, Pose b) =>
            Mathf.Abs(a.x - b.x) < PosEps && Mathf.Abs(a.z - b.z) < PosEps && Mathf.Abs(Mathf.DeltaAngle(a.yaw, b.yaw)) < YawEps;

        static FurnitureInstance[] SceneFurniture() =>
            Object.FindObjectsByType<FurnitureInstance>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(f => !string.IsNullOrEmpty(f.id)).ToArray();

        /// <summary>배치 모드 점검용: 오두막 씬을 열어 기억할 가구 목록만 적음(방을 다시 만들지 않음).</summary>
        public static void CaptureBatch()
        {
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(AmberDaysProjectSetup.ScenePath);
            Capture();
        }

        /// <summary>다시 만들기 직전에 호출. 씬에 방이 없으면 기존 기록을 그대로 둠.</summary>
        public static void Capture()
        {
            var furn = SceneFurniture();
            if (furn.Length == 0) return;
            var built = Read(BuiltPath);
            var manual = new Dictionary<string, Pose>();
            foreach (var f in furn)
            {
                // 모델(Visual)만 옮겼으면 그 위치를 가구 전체 위치로 봄 → 다시 만들면 좌석·충돌도 모델을 따라감
                var v = f.visualRoot;
                bool visualMoved = v != null && (v.localPosition.sqrMagnitude > PosEps * PosEps || Quaternion.Angle(v.localRotation, Quaternion.identity) > YawEps);
                var now = PoseOf(visualMoved ? v : f.transform);
                var baseline = built.TryGetValue(f.id, out var b) ? b
                    : new Pose { x = f.defaultPosition.x, z = f.defaultPosition.z, yaw = Mathf.Repeat(f.defaultYawDeg, 360f) };
                if (!Same(now, baseline)) manual[f.id] = now;
            }
            Write(ManualPath, manual);
            if (manual.Count > 0)
                Debug.Log($"[AmberDays] 손으로 옮긴 가구 {manual.Count}개 위치 기억: {string.Join(", ", manual.Keys.OrderBy(k => k))}");
        }

        /// <summary>다시 만들기(와 FBX 교체)가 끝난 뒤 호출. 옮긴 가구 수를 돌려줌.</summary>
        public static int Apply()
        {
            var furn = SceneFurniture();
            if (furn.Length == 0) return 0;
            var built = new Dictionary<string, Pose>();
            foreach (var f in furn) built[f.id] = PoseOf(f.transform);
            Write(BuiltPath, built);

            var manual = Read(ManualPath);
            int n = 0;
            foreach (var f in furn)
            {
                if (!manual.TryGetValue(f.id, out var p)) continue;
                var t = f.transform;
                t.SetPositionAndRotation(new Vector3(p.x, t.position.y, p.z), Quaternion.Euler(0f, p.yaw, 0f));
                // 실행 중 가구 배치 모드의 "처음 배치로"도 이 위치로
                f.defaultPosition = t.position;
                f.defaultYawDeg = p.yaw;
                EditorUtility.SetDirty(f);
                n++;
            }
            if (n > 0) Debug.Log($"[AmberDays] 손으로 옮긴 가구 {n}개를 그 위치로 되돌림");
            return n;
        }
    }
}
