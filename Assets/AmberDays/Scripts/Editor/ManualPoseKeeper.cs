using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using AmberDays.World;
using Newtonsoft.Json;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AmberDays.EditorTools
{
    /// <summary>
    /// 씬에서 손으로 옮긴 가구 배치를 방 다시 만들기(Build Room / Swap FBX / Revert)에도 그대로 유지.
    /// 가구 자체(루트) 위치·방향과 안쪽 모델(Visual)의 로컬 위치·방향을 손댄 그대로 기록하고 그대로 되돌림(값을 바꿔 해석하지 않음).
    /// - Capture(): 다시 만들기 직전, "만들 때 배치"(built_poses.json)와 다른 가구를 manual_poses.json에 기록
    ///   (built_poses가 없으면 FurnitureInstance.defaultPosition, 모델은 원점과 비교)
    /// - Apply(): 다시 만든 뒤, 만들어진 배치를 built_poses.json에 적고 manual_poses.json대로 되돌림
    /// - 메뉴 Amber Days/Furniture/Restore Remembered Positions: 다시 만들지 않고 지금 씬에 바로 되돌림
    /// </summary>
    public static class ManualPoseKeeper
    {
        public const string ManualPath = "Assets/AmberDays/Data/manual_poses.json";
        public const string BuiltPath = "Assets/AmberDays/Data/built_poses.json";
        const float PosEps = 0.001f, YawEps = 0.05f;

        /// <summary>루트 월드 x·z·방향 + 모델(Visual) 로컬 x·z·방향.</summary>
        public class Pose
        {
            public float x, z, yaw;
            public float vx, vz, vyaw;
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

        static float R3(float v) => Mathf.Round(v * 1000f) / 1000f;

        static Pose PoseOf(FurnitureInstance f)
        {
            var t = f.transform;
            var v = f.visualRoot;
            return new Pose
            {
                x = R3(t.position.x),
                z = R3(t.position.z),
                yaw = R3(Mathf.Repeat(t.eulerAngles.y, 360f)),
                vx = v != null ? R3(v.localPosition.x) : 0f,
                vz = v != null ? R3(v.localPosition.z) : 0f,
                vyaw = v != null ? R3(Mathf.DeltaAngle(0f, v.localEulerAngles.y)) : 0f,
            };
        }

        static bool Same(Pose a, Pose b) =>
            Mathf.Abs(a.x - b.x) < PosEps && Mathf.Abs(a.z - b.z) < PosEps && Mathf.Abs(Mathf.DeltaAngle(a.yaw, b.yaw)) < YawEps &&
            Mathf.Abs(a.vx - b.vx) < PosEps && Mathf.Abs(a.vz - b.vz) < PosEps && Mathf.Abs(Mathf.DeltaAngle(a.vyaw, b.vyaw)) < YawEps;

        static FurnitureInstance[] SceneFurniture() =>
            Object.FindObjectsByType<FurnitureInstance>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(f => !string.IsNullOrEmpty(f.id)).ToArray();

        /// <summary>배치 모드 점검용: 오두막 씬을 열어 기억할 가구 목록만 적음(방을 다시 만들지 않음).</summary>
        public static void CaptureBatch()
        {
            EditorSceneManager.OpenScene(AmberDaysProjectSetup.ScenePath);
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
                var now = PoseOf(f);
                var baseline = built.TryGetValue(f.id, out var b) ? b
                    : new Pose { x = R3(f.defaultPosition.x), z = R3(f.defaultPosition.z), yaw = R3(Mathf.Repeat(f.defaultYawDeg, 360f)) };
                if (!Same(now, baseline)) manual[f.id] = now;
            }
            Write(ManualPath, manual);
            if (manual.Count > 0)
                Debug.Log($"[AmberDays] 손으로 옮긴 가구 {manual.Count}개 배치 기억: {string.Join(", ", manual.Keys.OrderBy(k => k))}");
        }

        /// <summary>다시 만들기(와 FBX 교체)가 끝난 뒤 호출. 되돌린 가구 수를 돌려줌.</summary>
        public static int Apply()
        {
            var furn = SceneFurniture();
            if (furn.Length == 0) return 0;
            var built = new Dictionary<string, Pose>();
            foreach (var f in furn) built[f.id] = PoseOf(f);
            Write(BuiltPath, built);
            return ApplyManual(furn);
        }

        static int ApplyManual(FurnitureInstance[] furn)
        {
            var manual = Read(ManualPath);
            int n = 0;
            foreach (var f in furn)
            {
                if (!manual.TryGetValue(f.id, out var p)) continue;
                var t = f.transform;
                Undo.RecordObject(t, "Restore furniture");
                t.SetPositionAndRotation(new Vector3(p.x, t.position.y, p.z), Quaternion.Euler(0f, p.yaw, 0f));
                var v = f.visualRoot;
                if (v != null)
                {
                    Undo.RecordObject(v, "Restore furniture");
                    v.localPosition = new Vector3(p.vx, v.localPosition.y, p.vz);
                    v.localRotation = Quaternion.Euler(0f, p.vyaw, 0f);
                }
                // 실행 중 가구 배치 모드의 "처음 배치로"도 이 위치로
                Undo.RecordObject(f, "Restore furniture");
                f.defaultPosition = t.position;
                f.defaultYawDeg = p.yaw;
                EditorUtility.SetDirty(f);
                n++;
            }
            if (n > 0) Debug.Log($"[AmberDays] 손으로 옮긴 가구 {n}개를 그 배치로 되돌림: {string.Join(", ", manual.Keys.OrderBy(k => k))}");
            return n;
        }

        [MenuItem("Amber Days/Furniture/Restore Remembered Positions", priority = 12)]
        static void RestoreMenu()
        {
            if (!SceneLayoutImporter.EnsureCottageOpen()) return;
            int n = ApplyManual(SceneFurniture());
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorUtility.DisplayDialog("가구 배치 되돌리기", n > 0 ? $"가구 {n}개를 기억한 배치로 되돌렸어요.\n확인 후 씬을 저장(Ctrl+S)해 주세요." : "기억한 배치가 없어요.", "확인");
        }
    }
}
