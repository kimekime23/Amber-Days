using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using AmberDays.Cat;
using AmberDays.Interaction;
using AmberDays.World;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AmberDays.EditorTools
{
    /// <summary>
    /// 7단계: fbx_mapping.csv의 include=yes 항목을 FBX로 교체·배치 (HANDOFF 5-1).
    /// 항상 임시 모델 상태에서 다시 시작하므로 여러 번 실행해도 결과가 같음.
    /// </summary>
    public static class FbxFurnitureSwapper
    {
        public const string ModelsDir = "Assets/AmberDays/Art/Models/export_fbx";
        public const string ReportPath = "Assets/AmberDays/fbx_swap_report.md";
        const float SizeTolerance = 0.40f;

        public static void SwapMenu()
        {
            if (!SceneLayoutImporter.EnsureCottageOpen()) return;
            var scene = EditorSceneManager.GetActiveScene();
            Swap();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        public static void RevertMenu()
        {
            if (!SceneLayoutImporter.EnsureCottageOpen()) return;
            var scene = EditorSceneManager.GetActiveScene();
            ManualPoseKeeper.Capture();
            SceneLayoutImporter.Build(); // 임시 모델은 JSON에서 그대로 다시 만들어짐
            ManualPoseKeeper.Apply();    // 손으로 옮긴 가구는 그 자리로
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[AmberDays] 임시 모델로 되돌림");
        }

        public static void SwapBatch()
        {
            var scene = EditorSceneManager.OpenScene(AmberDaysProjectSetup.ScenePath, OpenSceneMode.Single);
            Swap();
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }

        /// <summary>2026-11-30에 추가한 모델(침대·스토브·코코아 머그·장작) + 안락의자. 디버그 창 "새 가구만 교체".</summary>
        public static readonly string[] NewModelIds = { "bed", "kitchen_counter", "armchair", "mug_cocoa", "logs" };

        public static void SwapNewModelsMenu() => SwapOnlyMenu(NewModelIds);

        /// <summary>하이라키에서 고른 가구(또는 그 자식, 머그 같은 소품)만 교체.</summary>
        public static void SwapSelectionMenu()
        {
            var ids = new HashSet<string>();
            foreach (var go in Selection.gameObjects)
            {
                var anchor = go.GetComponentInParent<PropAnchor>();
                var propId = anchor != null ? Session.PropIdOf(anchor) : null;
                if (propId != null) { ids.Add(propId); continue; }
                var fi = go.GetComponentInParent<FurnitureInstance>();
                if (fi != null) ids.Add(fi.id);
            }
            if (ids.Count == 0)
            {
                EditorUtility.DisplayDialog("FBX 교체", "하이라키에서 바꿀 가구(또는 머그 같은 소품)를 먼저 고르세요.", "확인");
                return;
            }
            SwapOnlyMenu(ids);
        }

        /// <summary>
        /// 방을 다시 만들지 않고 지정한 가구/소품만 CSV대로 다시 교체(다른 가구·손으로 옮긴 배치·씬 편집은 그대로).
        /// 위치 보정(PoseFixes)·부가 소품(extra) 배치는 건드리지 않음. 저장은 직접(Ctrl+S).
        /// </summary>
        public static void SwapOnlyMenu(IEnumerable<string> ids)
        {
            if (!SceneLayoutImporter.EnsureCottageOpen()) return;
            var scene = EditorSceneManager.GetActiveScene();
            var s = new Session { only = new HashSet<string>(ids) };
            s.Run();
            File.WriteAllText(ReportPath, s.Report(), new UTF8Encoding(false));
            AssetDatabase.ImportAsset(ReportPath);
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log($"[AmberDays] 선택 교체({string.Join(", ", s.only)}): 교체 {s.Swapped.Count}, 경고 {s.Warnings.Count} → {ReportPath} (씬 저장은 직접)");
        }

        public static void Swap()
        {
            ManualPoseKeeper.Capture();
            SceneLayoutImporter.Build();
            var s = new Session();
            s.Run();
            // 위치 보정·벽 붙이기까지 끝난 뒤에 손으로 옮긴 가구를 그 자리로
            int kept = ManualPoseKeeper.Apply();
            if (kept > 0) s.Notes.Add($"손으로 옮긴 가구 {kept}개는 그 위치 유지({ManualPoseKeeper.ManualPath})");
            File.WriteAllText(ReportPath, s.Report(), new UTF8Encoding(false));
            AssetDatabase.ImportAsset(ReportPath);
            Debug.Log($"[AmberDays] FBX 교체 완료: 교체 {s.Swapped.Count}, 유지 {s.Kept.Count}, 보류(ask) {s.Asked.Count}, 경고 {s.Warnings.Count} → {ReportPath}");
        }

        // ------------------------------------------------------------------------------------------

        class Session
        {
            public readonly List<string> Swapped = new List<string>();
            public readonly List<string> Kept = new List<string>();
            public readonly List<string> Asked = new List<string>();
            public readonly List<string> Warnings = new List<string>();
            public readonly List<string> Notes = new List<string>();

            readonly List<FbxMappingTable.Row> rows = FbxMappingTable.Load();
            readonly Dictionary<string, FurnitureInstance> furn = new Dictionary<string, FurnitureInstance>();
            readonly Dictionary<string, Transform> wrappers = new Dictionary<string, Transform>(); // furniture/prop id → FBX 래퍼
            readonly List<Collider> tempColliders = new List<Collider>();
            readonly HashSet<Collider> ownColliders = new HashSet<Collider>();
            Transform decor;
            float wallZ, wallX, wallHeight;

            /// <summary>FBX로 바꿔도 남겨 둘 임시 부품(움직이는 부품, 벽 장식, 굴뚝 등).</summary>
            static readonly Dictionary<string, string[]> KeepPlaceholderParts = new Dictionary<string, string[]>
            {
                { "fireplace", new[] { "Breast", "Chimney", "ChimneyCap" } },
                { "desk", new[] { "Corkboard", "WallShelf" } },
                { "bookshelf", new[] { "PullBook" } },
                { "stool", new[] { "Palette" } },
                { "table", new[] { "PendantCord", "PendantShade", "PendantCap", "PendantBulb" } },
            };

            /// <summary>CSV notes의 위치 보정. trigger 가구가 FBX로 바뀔 때만 적용(그 가구 크기가 달라져서 생긴 보정).</summary>
            static readonly Dictionary<string, (string trigger, Vector3 pos, float? yaw)> PoseFixes = new Dictionary<string, (string, Vector3, float?)>
            {
                { "chair1", ("table", new Vector3(0.9f, 0f, 0.6f), 0f) },
                { "chair2", ("table", new Vector3(0.9f, 0f, 2.1f), 180f) },
                { "deskchair", ("desk", new Vector3(-3.05f, 0f, -3.55f), null) },
                { "logs", ("fireplace", new Vector3(5.45f, 0f, -0.2f), null) },
            };
            readonly Dictionary<string, string> poseNotes = new Dictionary<string, string>();

            static readonly Dictionary<string, (PropAnchor.Kind kind, string key)> PropRows = new Dictionary<string, (PropAnchor.Kind, string)>
            {
                { "mug_tea", (PropAnchor.Kind.Mug, "따뜻한 차 마시기") },
                { "mug_cocoa", (PropAnchor.Kind.Mug, "코코아 마시기") },
                { "mug_coffee", (PropAnchor.Kind.Mug, "커피 마시기") },
                { "kettle", (PropAnchor.Kind.Kettle, null) },
                { "diary_book", (PropAnchor.Kind.DiaryBook, null) },
                { "treat_jar", (PropAnchor.Kind.TreatJar, null) },
            };

            /// <summary>null이면 전체 교체(방을 새로 만든 직후). 값이 있으면 이 id들만 기존 FBX를 걷어내고 다시 교체.</summary>
            public HashSet<string> only;

            public static string PropIdOf(PropAnchor a) =>
                PropRows.FirstOrDefault(kv => kv.Value.kind == a.kind && (kv.Value.key == null || kv.Value.key == a.key)).Key;

            public void Run()
            {
                var layout = SceneLayoutImporter.LoadLayout();
                wallZ = layout.room.floorUnity.zMin;
                wallX = layout.room.floorUnity.xMax;
                wallHeight = layout.room.wallHeight;
                foreach (var f in Object.FindObjectsByType<FurnitureInstance>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    furn[f.id] = f;
                var room = GameObject.Find(SceneLayoutImporter.RootName).transform.Find("Room");
                if (only == null)
                {
                    decor = new GameObject("Decor").transform;
                    decor.SetParent(room, false);
                    ApplyPoseFixes();
                }

                foreach (var r in rows)
                {
                    var id = r["furniture_id"];
                    if (only != null)
                    {
                        if (!only.Contains(id)) continue;
                        ClearExisting(id);
                    }
                    var include = r["include"].ToLowerInvariant();
                    var cat = r["category"];
                    if (include == "ask") { Asked.Add($"`{r["fbx_file"]}` ({r["label"]}) — 제안 위치: {Dash(r["suggested_location"])}. {r["notes"]}"); continue; }
                    if (include != "yes" || string.IsNullOrEmpty(r["fbx_file"]))
                    {
                        if (cat != "extra") Kept.Add($"`{id}` ({r["label"]}) — {Dash(r["notes"])}");
                        continue;
                    }
                    if (id == "kitchen_counter") SwapStove(r);
                    else if (cat == "furniture" || cat == "fixture") SwapFurniture(r);
                    else if (cat == "prop") SwapProp(r);
                }

                BuildTempColliders();
                RecomputeAnchors();
                if (only == null) PlaceExtras();
                RecomputeColliders();
                foreach (var c in tempColliders) if (c != null) Object.DestroyImmediate(c);
            }

            static string Dash(string s) => string.IsNullOrWhiteSpace(s) ? "-" : s;

            void ApplyPoseFixes()
            {
                foreach (var kv in PoseFixes)
                {
                    var (trigger, pos, yawFix) = kv.Value;
                    bool triggered = rows.Any(r => r["furniture_id"] == trigger && r["include"].ToLowerInvariant() == "yes" && !string.IsNullOrEmpty(r["fbx_file"]));
                    if (!triggered || !furn.TryGetValue(kv.Key, out var fi)) continue;
                    var yaw = yawFix ?? fi.YawDeg;
                    fi.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
                    fi.defaultPosition = pos;
                    fi.defaultYawDeg = yaw;
                    var note = $"`{kv.Key}` 위치 보정({trigger} 교체 때문) → ({pos.x:0.##}, {pos.z:0.##}) rotY {yaw:0.#}";
                    poseNotes[kv.Key] = note;
                    Notes.Add(note);
                }
            }

            // ------------------------------------------------------------ swapping

            GameObject LoadModel(string fbx)
            {
                var path = $"{ModelsDir}/{fbx}";
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (go == null) Warnings.Add($"`{fbx}`를 {ModelsDir}에서 찾지 못함 → 임시 모델 유지");
                return go;
            }

            Transform Attach(Transform parent, string fbx, float rotY, string variant = null)
            {
                var model = LoadModel(fbx);
                if (model == null) return null;
                var w = new GameObject("FBX_" + Path.GetFileNameWithoutExtension(fbx) + (variant != null ? "_" + variant : "")).transform;
                w.SetParent(parent, false);
                var fv = w.gameObject.AddComponent<FbxVisual>();
                fv.fbxFile = fbx;
                fv.localRotationYDeg = rotY;
                fv.variant = variant;
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(model, w);
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.Euler(0f, rotY, 0f);
                foreach (var r in inst.GetComponentsInChildren<MeshRenderer>())
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                return w;
            }

            static float RotY(FbxMappingTable.Row r) =>
                float.TryParse(r["local_rotation_y_deg"], NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 0f;

            static void HidePlaceholder(Transform visual, ICollection<string> keep)
            {
                foreach (Transform c in visual)
                    if (keep == null || !keep.Contains(c.name)) c.gameObject.SetActive(false);
            }

            /// <summary>선택 교체: 이 가구/소품의 기존 FBX 래퍼를 지우고 임시 모델 부품을 다시 켬(방을 새로 만든 직후 상태로).</summary>
            void ClearExisting(string id)
            {
                if (PropRows.TryGetValue(id, out var key))
                {
                    foreach (var a in Object.FindObjectsByType<PropAnchor>(FindObjectsSortMode.None))
                    {
                        if (a.kind != key.kind || (key.key != null && a.key != key.key)) continue;
                        foreach (var fv in a.GetComponentsInChildren<FbxVisual>(true)) Object.DestroyImmediate(fv.gameObject);
                        var visual = a.transform.Find("Visual");
                        if (visual != null) foreach (Transform c in visual) c.gameObject.SetActive(true);
                    }
                    return;
                }
                if (!furn.TryGetValue(id, out var fi)) return;
                var placeholder = fi.GetComponentInChildren<PlaceholderVisual>(true)?.transform;
                // 본체 래퍼만(가구 위 부가 소품 래퍼 — 협탁 램프 등 — 은 그대로)
                foreach (Transform c in fi.transform)
                {
                    var fv = c.GetComponent<FbxVisual>();
                    if (fv == null) continue;
                    bool main = c == fi.visualRoot || (id == "kitchen_counter" && fv.fbxFile == StoveFbxOf(id));
                    if (main) Object.DestroyImmediate(c.gameObject);
                }
                if (placeholder != null)
                {
                    foreach (Transform c in placeholder) c.gameObject.SetActive(true);
                    fi.visualRoot = placeholder;
                }
            }

            string StoveFbxOf(string id) => rows.FirstOrDefault(r => r["furniture_id"] == id)?["fbx_file"];

            /// <summary>화덕 임시 부품(오븐 문 포함). 스토브 FBX로 바꿀 때 끄는 것.</summary>
            static readonly HashSet<string> StoveParts = new HashSet<string>
                { "Stove", "StoveTop", "StoveBack", "StoveRail", "RailBracket", "StoveKnob", "StoveFoot", "Burner", "BurnerRing", "OvenDoor" };

            /// <summary>
            /// 주방 카운터: 카운터·싱크·선반은 임시 모델 그대로 두고 가운데 무쇠 화덕 자리만 스토브 FBX로(뒷면을 벽에 붙임).
            /// 주전자는 스토브 윗면으로. 오븐 문(OvenDoor)은 꺼 두지만 Oven.Cavity 기준점으로는 계속 씀(굽는 꼬치가 스토브 안).
            /// </summary>
            void SwapStove(FbxMappingTable.Row r)
            {
                if (!furn.TryGetValue("kitchen_counter", out var fi)) { Warnings.Add("`kitchen_counter` 가구가 씬에 없음"); return; }
                var ph = fi.GetComponentInChildren<PlaceholderVisual>(true)?.transform;
                var oldStove = ph != null ? ph.Find("Stove") : null;
                if (oldStove == null) { Warnings.Add("`kitchen_counter` 화덕 임시 부품(Stove)을 찾지 못함"); return; }
                var w = Attach(fi.transform, r["fbx_file"], RotY(r));
                if (w == null) { Kept.Add("`kitchen_counter` — FBX 없음"); return; }
                foreach (Transform c in ph) if (StoveParts.Contains(c.name)) c.gameObject.SetActive(false);
                var b = WorldBounds(w);
                var target = new Vector3(oldStove.position.x, 0f, wallZ + 0.005f + b.extents.z);
                w.position += target - new Vector3(b.center.x, b.min.y, b.center.z);
                b = WorldBounds(w);
                string kettleNote = "";
                var kettle = Object.FindObjectsByType<PropAnchor>(FindObjectsSortMode.None).FirstOrDefault(a => a.kind == PropAnchor.Kind.Kettle);
                if (kettle != null)
                {
                    AddColliders(w);
                    Physics.SyncTransforms();
                    var p = new Vector3(b.center.x + b.extents.x * 0.35f, 0f, b.center.z + b.extents.z * 0.25f);
                    if (SurfaceY(w, p, out var top, 3f))
                    {
                        kettle.transform.position = new Vector3(p.x, top, p.z);
                        kettleNote = $" · 주전자 → 스토브 윗면 {top:0.###}";
                    }
                    else Warnings.Add("주전자: 스토브 윗면 레이캐스트 실패 → 위치 유지");
                }
                Swapped.Add($"`kitchen_counter` 화덕 ← `{r["fbx_file"]}` · 회전 {RotY(r):0.#}° · 크기 {Fmt(b.size)} m · 뒷면을 벽에 붙임{kettleNote}");
            }

            void SwapFurniture(FbxMappingTable.Row r)
            {
                var id = r["furniture_id"];
                if (!furn.TryGetValue(id, out var fi)) { Warnings.Add($"`{id}` 가구가 씬에 없음"); return; }
                var notes = new List<string>();
                if (poseNotes.ContainsKey(id)) notes.Add("위치 보정 적용(아래 목록)");

                float rotY = RotY(r);
                var w = Attach(fi.transform, r["fbx_file"], rotY);
                if (w == null) { Kept.Add($"`{id}` — FBX 없음"); return; }
                var placeholder = fi.GetComponentInChildren<PlaceholderVisual>(true)?.transform;
                if (placeholder != null) HidePlaceholder(placeholder, KeepPlaceholderParts.TryGetValue(id, out var keep) ? keep : null);
                fi.visualRoot = w;
                wrappers[id] = w;

                if (!fi.movable) notes.AddRange(SnapToWall(fi, w));

                var b = BoundsIn(fi.transform, w);
                fi.localBounds = b;
                var ph = FbxMappingTable.ParseSize(r["placeholder_size_m (W×D×H)"]);
                fi.sizeMeters = b.size;
                if (ph.HasValue) CheckSize(id, b.size, ph.Value);
                fi.defaultPosition = fi.transform.position;
                Swapped.Add($"`{id}` ← `{r["fbx_file"]}` · 회전 {rotY:0.#}° · 크기 {Fmt(b.size)} m{(notes.Count > 0 ? " · " + string.Join(" · ", notes) : "")}");
            }

            /// <summary>벽에 붙는 고정 가구: 뒷면을 벽 안쪽 면에 맞춤. 자식 앵커도 같이 이동.</summary>
            IEnumerable<string> SnapToWall(FurnitureInstance fi, Transform w)
            {
                var wb = WorldBounds(w);
                var p = fi.transform.position;
                if (fi.id == "fireplace" || p.x > wallX - 1.2f)
                {
                    float dx = wallX - 0.005f - wb.max.x;
                    if (Mathf.Abs(dx) > 0.002f) { fi.transform.position += new Vector3(dx, 0f, 0f); yield return $"옆 벽에 붙임(x {dx:+0.###;-0.###})"; }
                }
                else if (p.z < wallZ + 1.2f)
                {
                    float dz = wallZ + 0.005f - wb.min.z;
                    if (Mathf.Abs(dz) > 0.002f) { fi.transform.position += new Vector3(0f, 0f, dz); yield return $"뒷벽에 붙임(z {dz:+0.###;-0.###})"; }
                }
            }

            void CheckSize(string id, Vector3 size, Vector3 ph)
            {
                // ph = (W, D, H); size = (X, Y, Z)
                var dims = new[] { ("가로", size.x, ph.x), ("깊이", size.z, ph.y), ("높이", size.y, ph.z) };
                foreach (var (n, got, want) in dims)
                {
                    if (want < 0.01f) continue;
                    float ratio = got / want - 1f;
                    if (Mathf.Abs(ratio) > SizeTolerance)
                        Warnings.Add($"`{id}` {n} {got:0.###} m — 임시 모델 {want:0.###} m 대비 {ratio * 100f:+0;-0}% (그대로 둠)");
                }
            }

            void SwapProp(FbxMappingTable.Row r)
            {
                var id = r["furniture_id"];
                if (!PropRows.TryGetValue(id, out var key)) { Kept.Add($"`{id}` — 소품 앵커 없음"); return; }
                var anchor = Object.FindObjectsByType<PropAnchor>(FindObjectsSortMode.None)
                    .FirstOrDefault(a => a.kind == key.kind && (key.key == null || a.key == key.key));
                if (anchor == null) { Warnings.Add($"`{id}` 소품 앵커를 찾지 못함"); return; }
                var w = Attach(anchor.transform, r["fbx_file"], RotY(r), id == "diary_book" ? "closed" : null);
                if (w == null) return;
                var visual = anchor.transform.Find("Visual");
                var b = BoundsIn(anchor.transform, w);
                var extra = "";
                switch (key.kind)
                {
                    case PropAnchor.Kind.Mug:
                    {
                        HidePlaceholder(visual, new[] { "Liquid" });
                        // 액체 면: 컵 안쪽 원판(비우기/채우기용)
                        var liquid = visual.Find("Liquid");
                        float d = Mathf.Min(b.size.x, b.size.z) * (id == "mug_tea" ? 0.5f : 0.75f);
                        liquid.localPosition = new Vector3(b.center.x, b.size.y * 0.82f, b.center.z);
                        liquid.localScale = new Vector3(d, 0.005f, d);
                        extra = $" · 액체 원판 지름 {d:0.###} 높이 {b.size.y * 0.82f:0.###}";
                        break;
                    }
                    case PropAnchor.Kind.Kettle:
                    {
                        HidePlaceholder(visual, new[] { "SteamPoint" });
                        var steam = visual.Find("SteamPoint");
                        // 주둥이 노드가 없어 바운딩 박스에서 가장 튀어나온 쪽 위를 김 위치로
                        var sides = new[] { (Vector3.left, -b.min.x), (Vector3.right, b.max.x), (Vector3.back, -b.min.z), (Vector3.forward, b.max.z) };
                        var far = sides.OrderByDescending(t => t.Item2).First();
                        steam.position = anchor.transform.TransformPoint(far.Item1 * far.Item2 * 0.9f + Vector3.up * b.size.y * 0.75f);
                        extra = $" · 김 위치 = 로컬 {far.Item1} 쪽 끝 위";
                        break;
                    }
                    case PropAnchor.Kind.DiaryBook:
                        HidePlaceholder(visual, null);
                        extra = " · 열 때 open_book_ginkgo로 메시 교체(표지 회전 대신)";
                        break;
                    case PropAnchor.Kind.TreatJar:
                        HidePlaceholder(visual, null);
                        extra = " · 뚜껑 분리 없음 → 통 전체가 통통 튀기";
                        break;
                }
                wrappers[id] = w;
                CheckSize(id, b.size, FbxMappingTable.ParseSize(r["placeholder_size_m (W×D×H)"]) ?? Vector3.zero);
                Swapped.Add($"`{id}` ← `{r["fbx_file"]}` · 크기 {Fmt(b.size)} m{extra}");
            }

            // ------------------------------------------------------------ geometry helpers

            static Bounds BoundsIn(Transform space, Transform root)
            {
                var inv = space.worldToLocalMatrix;
                bool any = false;
                var b = new Bounds();
                foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null) continue;
                    var m = inv * mf.transform.localToWorldMatrix;
                    var mb = mf.sharedMesh.bounds;
                    for (int i = 0; i < 8; i++)
                    {
                        var c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                        var p = m.MultiplyPoint3x4(c);
                        if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
                        else b.Encapsulate(p);
                    }
                }
                return b;
            }

            static Bounds WorldBounds(Transform root)
            {
                var b = BoundsIn(root, root);
                var m = root.localToWorldMatrix;
                var wb = new Bounds(m.MultiplyPoint3x4(b.center), Vector3.zero);
                for (int i = 0; i < 8; i++)
                    wb.Encapsulate(m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
                return wb;
            }

            void BuildTempColliders()
            {
                foreach (var w in wrappers.Values) AddColliders(w);
                Physics.SyncTransforms();
            }

            void AddColliders(Transform w)
            {
                foreach (var mf in w.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null || mf.GetComponent<Collider>() != null) continue;
                    var mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                    tempColliders.Add(mc);
                    ownColliders.Add(mc);
                }
            }

            /// <summary>위에서 아래로 레이캐스트해 해당 래퍼의 가장 높은 윗면을 찾음.</summary>
            bool SurfaceY(Transform wrapper, Vector3 worldXZ, out float y, float fromY = 5f, float maxY = float.PositiveInfinity)
            {
                y = 0f;
                var cols = new HashSet<Collider>(wrapper.GetComponentsInChildren<Collider>(true));
                var origin = new Vector3(worldXZ.x, Mathf.Min(fromY, maxY), worldXZ.z);
                var hits = Physics.RaycastAll(origin, Vector3.down, 10f, ~0, QueryTriggerInteraction.Ignore)
                    .Where(h => cols.Contains(h.collider)).OrderBy(h => h.distance).ToList();
                if (hits.Count == 0) return false;
                y = hits[0].point.y;
                return true;
            }

            /// <summary>위에서 아래로 위쪽을 향한 면을 모두 찾음(RaycastAll은 콜라이더당 한 번만 맞으므로 반복).</summary>
            static List<float> SurfacesDown(Transform wrapper, Vector3 worldXZ, float fromY)
            {
                var cols = new HashSet<Collider>(wrapper.GetComponentsInChildren<Collider>(true));
                var result = new List<float>();
                float y = fromY;
                for (int i = 0; i < 24 && y > -0.5f; i++)
                {
                    var hit = Physics.RaycastAll(new Vector3(worldXZ.x, y, worldXZ.z), Vector3.down, y + 1f, ~0, QueryTriggerInteraction.Ignore)
                        .Where(h => cols.Contains(h.collider)).OrderBy(h => h.distance).FirstOrDefault();
                    if (hit.collider == null) break;
                    if (hit.normal.y > 0.7f) result.Add(hit.point.y);
                    y = hit.point.y - 0.01f;
                }
                return result;
            }

            bool Surface(string wrapperId, Vector3 worldXZ, out float y, float fromY = 5f)
            {
                y = 0f;
                return wrappers.TryGetValue(wrapperId, out var w) && SurfaceY(w, worldXZ, out y, fromY);
            }

            // ------------------------------------------------------------ anchors

            void RecomputeAnchors()
            {
                foreach (var seat in Object.FindObjectsByType<Seat>(FindObjectsSortMode.None))
                {
                    var fi = seat.Furniture;
                    if (fi == null || !wrappers.ContainsKey(fi.id)) continue;
                    if (seat.type == Seat.SeatType.Bed && BedExtras(seat, fi, wrappers[fi.id]) is Transform lie)
                    {
                        // 눕는 자리가 FBX에 있으면 그 높이(매트리스 시트 윗면)를 그대로 씀. 레이캐스트는 이불 윗면에 걸림
                        seat.sitHeight = lie.position.y - fi.transform.position.y;
                        seat.lyingRootY = seat.sitHeight;
                        Notes.Add($"`{fi.id}` 눕는 높이 = LieRoot {seat.sitHeight:0.###}");
                        PushOutStandUp(seat, fi);
                        continue;
                    }
                    if (!Surface(fi.id, seat.transform.position, out var top, 2.2f))
                    {
                        Warnings.Add($"`{fi.id}` 좌석 레이캐스트 실패 → 앉는 높이 {seat.sitHeight} 유지");
                        continue;
                    }
                    if (seat.type == Seat.SeatType.Bed)
                    {
                        seat.sitHeight = top;
                        seat.lyingRootY = top + 0.32f;
                        Notes.Add($"`{fi.id}` 매트리스 윗면 {top:0.###} → lyingRootY {seat.lyingRootY:0.###}");
                    }
                    else
                    {
                        seat.sitHeight = top - 0.03f;
                        Notes.Add($"`{fi.id}` 쿠션 윗면 {top:0.###} → sitHeight {seat.sitHeight:0.###}");
                    }
                    PushOutStandUp(seat, fi);
                }

                foreach (var spot in Object.FindObjectsByType<CatSleepSpot>(FindObjectsSortMode.None))
                {
                    var fi = spot.GetComponentInParent<FurnitureInstance>();
                    if (fi == null || !wrappers.ContainsKey(fi.id)) continue;
                    // 한 점은 이불 주름이나 틈에 걸릴 수 있어 주변 5곳 중 가장 높은 윗면을 씀
                    var p = spot.transform.position;
                    float best = float.NegativeInfinity;
                    foreach (var o in new[] { Vector3.zero, Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
                        if (Surface(fi.id, p + o * 0.12f, out var t, 2.2f)) best = Mathf.Max(best, t);
                    if (!float.IsNegativeInfinity(best))
                    {
                        spot.transform.position = new Vector3(p.x, best, p.z);
                        Notes.Add($"고양이 잠자리 `{spot.spotName}` 높이 {best:0.###}");
                    }
                }

                // 머그·다이어리: 놓인 가구의 상판 윗면
                foreach (var a in Object.FindObjectsByType<PropAnchor>(FindObjectsSortMode.None))
                {
                    if (a.kind != PropAnchor.Kind.Mug && a.kind != PropAnchor.Kind.DiaryBook) continue;
                    var fi = a.GetComponentInParent<FurnitureInstance>();
                    if (fi == null || !wrappers.ContainsKey(fi.id)) continue;
                    if (fi.id == "desk") PlaceOnDesk(a, fi);
                    if (Surface(fi.id, a.transform.position, out var top, 1.6f))
                    {
                        var p = a.transform.position;
                        a.transform.position = new Vector3(p.x, top, p.z);
                        Notes.Add($"{a.kind} `{a.key ?? "diary"}` → `{fi.id}` 상판 윗면 {top:0.###}");
                    }
                    else Warnings.Add($"{a.kind} `{a.key}`: `{fi.id}` 상판 레이캐스트 실패");
                }

                // 책상 의자 아래 펼침 다이어리, 스툴 팔레트, 책장 꺼내는 책
                if (wrappers.TryGetValue("stool", out _) && Surface("stool", furn["stool"].transform.position, out var stoolTop, 1.2f))
                {
                    var pal = furn["stool"].GetComponentInChildren<PlaceholderVisual>(true).transform.Find("Palette");
                    pal.position = new Vector3(pal.position.x, stoolTop + 0.006f, pal.position.z);
                    Notes.Add($"스툴 팔레트 → 쿠션 윗면 {stoolTop:0.###}");
                }
                if (wrappers.ContainsKey("bookshelf")) PlacePullBook();
                if (wrappers.ContainsKey("fireplace")) RecomputeFire();
            }

            /// <summary>책상이 좁아져(1.83→1.27) 다이어리·커피 머그 자리를 다시 나눔. 스탠드는 화면 왼쪽(+X) 끝.</summary>
            void PlaceOnDesk(PropAnchor a, FurnitureInstance desk)
            {
                var wb = WorldBounds(wrappers["desk"]);
                if (a.kind == PropAnchor.Kind.DiaryBook)
                    a.transform.position = new Vector3(wb.max.x - 0.65f, a.transform.position.y, wb.min.z + 0.45f);
                else
                    a.transform.position = new Vector3(Mathf.Max(a.transform.position.x, wb.min.x + 0.17f), a.transform.position.y, wb.min.z + 0.5f);
            }

            void PlacePullBook()
            {
                var shelf = furn["bookshelf"];
                var pull = shelf.GetComponentInChildren<PlaceholderVisual>(true).transform.Find("PullBook");
                var p = pull.position;
                var tops = SurfacesDown(wrappers["bookshelf"], p, 3f).OrderBy(y => y).ToList();
                var shelves = new List<float>();
                foreach (var y in tops) if (shelves.Count == 0 || y - shelves[shelves.Count - 1] > 0.15f) shelves.Add(y);
                if (shelves.Count >= 2)
                {
                    pull.position = new Vector3(p.x, shelves[1] + 0.21f, p.z);
                    Notes.Add($"꺼내는 책 → 책장 2단 윗면 {shelves[1]:0.###} (찾은 선반 {shelves.Count}개)");
                }
                else Warnings.Add($"책장 선반 높이를 찾지 못함(찾은 면 {shelves.Count}개) → 꺼내는 책 위치 유지");
            }

            void RecomputeFire()
            {
                var fp = furn["fireplace"];
                var wb = WorldBounds(wrappers["fireplace"]);
                var fc = Object.FindObjectsByType<PropAnchor>(FindObjectsSortMode.None).First(a => a.kind == PropAnchor.Kind.FireCenter);
                // 화실 안쪽 중심 추정: 앞면(-X)에서 깊이 60% 지점, 바닥 0.1
                var c = new Vector3(Mathf.Lerp(wb.min.x, wb.max.x, 0.6f), 0.1f, wb.center.z);
                fc.transform.position = c;
                var light = fp.transform.Find("Light_Fireplace");
                if (light != null) light.position = c + new Vector3(-0.3f, 0.45f, 0f);
                Notes.Add($"불꽃 위치(화실 중심 추정) → ({c.x:0.##}, {c.y:0.##}, {c.z:0.##}). 화실 모양을 보고 확인 필요");
                var stand = Object.FindObjectsByType<PropAnchor>(FindObjectsSortMode.None).First(a => a.kind == PropAnchor.Kind.FireStand);
                if (stand.transform.position.x > wb.min.x - 0.45f)
                {
                    var sp = stand.transform.position;
                    stand.transform.position = new Vector3(wb.min.x - 0.65f, 0f, sp.z);
                    Notes.Add($"벽난로 서는 위치를 앞면 0.65 m 앞으로 → x {wb.min.x - 0.65f:0.##}");
                }
            }

            /// <summary>
            /// 눕는 자리·이불이 들어 있는 침대 FBX(classic_wooden_bed): 좌석을 FBX의 LieRoot 위치로 옮기고(높이는 아래 레이캐스트),
            /// 자식 Blanket(블렌드셰이프)이 있으면 가구에 BedBlanket을 붙여 플레이어 클립 커브로 이불이 움직이게 함.
            /// </summary>
            Transform BedExtras(Seat seat, FurnitureInstance fi, Transform w)
            {
                var lie = w.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "LieRoot");
                if (lie != null)
                {
                    var p = seat.transform.position;
                    seat.transform.position = new Vector3(lie.position.x, p.y, lie.position.z);
                    // LieRoot 정면 = 누운 캐릭터 루트 정면(발치 쪽). 좌석 방향과 다르면 알림(좌석 자식 점들이 같이 돌아서 자동으로는 안 돌림)
                    float dy = Mathf.DeltaAngle(seat.transform.eulerAngles.y, lie.eulerAngles.y);
                    Notes.Add($"`{fi.id}` 좌석 → FBX LieRoot ({lie.position.x:0.##}, {lie.position.z:0.##})" +
                              (Mathf.Abs(dy) > 30f ? $" · 좌석 방향이 LieRoot와 {dy:0}° 다름 → 확인 필요" : ""));
                }
                var blanket = w.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Blanket");
                var bb = fi.GetComponent<BedBlanket>();
                if (blanket != null)
                {
                    if (bb == null) bb = fi.gameObject.AddComponent<BedBlanket>();
                    bb.blanketObject = blanket;
                    bb.lieRoot = lie;
                    Notes.Add($"`{fi.id}` 이불(Blanket) → BedBlanket 연결");
                }
                else if (bb != null) Object.DestroyImmediate(bb);   // 이불 없는 침대로 되돌림
                return lie;
            }

            void PushOutStandUp(Seat seat, FurnitureInstance fi)
            {
                if (seat.standUpPoint == null || !wrappers.TryGetValue(fi.id, out var w)) return;
                var b = BoundsIn(fi.transform, w);
                var local = fi.transform.InverseTransformPoint(seat.standUpPoint.position);
                const float r = 0.28f + 0.05f; // 플레이어 반경 + 여유
                if (Mathf.Abs(local.x) < b.extents.x + r && Mathf.Abs(local.z) < b.extents.z + r)
                {
                    var seatLocal = fi.transform.InverseTransformPoint(seat.transform.position);
                    var dir = new Vector3(local.x - seatLocal.x, 0f, local.z - seatLocal.z).normalized;
                    if (dir.sqrMagnitude < 1e-4f) dir = Vector3.back;
                    for (int i = 0; i < 40 && Mathf.Abs(local.x) < b.extents.x + r && Mathf.Abs(local.z) < b.extents.z + r; i++)
                        local += dir * 0.05f;
                    seat.standUpPoint.position = fi.transform.TransformPoint(new Vector3(local.x, 0f, local.z));
                    Notes.Add($"`{fi.id}` 일어서는 위치를 FBX 밖으로 밀어냄");
                }
            }

            // ------------------------------------------------------------ extras

            FbxMappingTable.Row ExtraRow(string id) =>
                rows.FirstOrDefault(r => r["furniture_id"] == id && r["include"].ToLowerInvariant() == "yes");

            Transform PlaceExtra(string id, Transform parent, Vector3 worldPos, float extraYaw = 0f, string what = null)
            {
                var r = ExtraRow(id);
                if (r == null) return null;
                var w = Attach(parent, r["fbx_file"], RotY(r) + extraYaw);
                if (w == null) return null;
                w.position = worldPos;
                w.rotation = Quaternion.Euler(0f, parent.eulerAngles.y, 0f);
                // 원래 회전은 자식에 들어 있으므로 래퍼는 부모 방향만 따름
                AddColliders(w);
                Physics.SyncTransforms();
                Swapped.Add($"`{id}` ← `{r["fbx_file"]}` · {what ?? r["suggested_location"]} · 위치 ({worldPos.x:0.##}, {worldPos.y:0.##}, {worldPos.z:0.##})");
                return w;
            }

            Vector3 OnTop(string furnitureId, Vector3 worldXZ, float fallbackY)
            {
                if (Surface(furnitureId, worldXZ, out var y, 2f)) return new Vector3(worldXZ.x, y, worldXZ.z);
                Warnings.Add($"`{furnitureId}` 윗면 레이캐스트 실패 → 높이 {fallbackY} 사용");
                return new Vector3(worldXZ.x, fallbackY, worldXZ.z);
            }

            void PlaceExtras()
            {
                // 다이어리 펼친 상태(꺼 둠)
                var diary = Object.FindObjectsByType<PropAnchor>(FindObjectsSortMode.None).FirstOrDefault(a => a.kind == PropAnchor.Kind.DiaryBook);
                var openRow = ExtraRow("extra_open_book_ginkgo");
                if (diary != null && openRow != null)
                {
                    var w = Attach(diary.transform, openRow["fbx_file"], RotY(openRow), "open");
                    if (w != null)
                    {
                        w.gameObject.SetActive(false);
                        Swapped.Add($"`extra_open_book_ginkgo` ← `{openRow["fbx_file"]}` · 다이어리 펼침 상태(평소 꺼 둠)");
                    }
                }

                // 협탁 램프 + 조명을 갓 안으로
                if (furn.TryGetValue("night", out var night) && wrappers.ContainsKey("night"))
                {
                    var p = OnTop("night", night.transform.position, 0.552f);
                    var lamp = PlaceExtra("extra_baroque_table_lamp", night.transform, p);
                    if (lamp != null) MoveLightIntoShade(night.transform.Find("Light_Nightstand"), lamp, "협탁");
                }

                // 책상 위: 스탠드(+X 끝, 뒤쪽), 작은 액자, 편지, 열쇠
                if (furn.TryGetValue("desk", out var desk) && wrappers.ContainsKey("desk"))
                {
                    var wb = WorldBounds(wrappers["desk"]);
                    var lamp = PlaceExtra("extra_golden_dome_table_lamp", desk.transform, OnTop("desk", new Vector3(wb.max.x - 0.23f, 0f, wb.min.z + 0.23f), 0.773f));
                    if (lamp != null) MoveLightIntoShade(desk.transform.Find("Light_DeskLamp"), lamp, "책상");
                    PlaceExtra("extra_rose_mini_frame", desk.transform, OnTop("desk", new Vector3(wb.min.x + 0.3f, 0f, wb.min.z + 0.1f), 0.773f));
                    PlaceExtra("extra_ribbon_envelope_b", desk.transform, OnTop("desk", new Vector3(wb.min.x + 0.42f, 0f, wb.max.z - 0.14f), 0.773f), 12f);
                    PlaceExtra("extra_ribbon_key", desk.transform, OnTop("desk", new Vector3(wb.min.x + 0.15f, 0f, wb.max.z - 0.15f), 0.773f), -20f);
                }

                // 식탁 위: 꽃병(가운데), 찻주전자, 쿠키 접시
                if (furn.TryGetValue("table", out var table) && wrappers.ContainsKey("table"))
                {
                    var t = table.transform;
                    PlaceExtra("extra_rose_flower_vase", t, OnTop("table", t.TransformPoint(new Vector3(0f, 0f, 0f)), 0.78f));
                    PlaceExtra("extra_floral_teapot", t, OnTop("table", t.TransformPoint(new Vector3(0.45f, 0f, 0.05f)), 0.78f), -30f);
                    PlaceExtra("extra_floral_plate_b", t, OnTop("table", t.TransformPoint(new Vector3(-0.22f, 0f, -0.2f)), 0.78f));
                }

                // 벽난로: 풍경화 액자(굴뚝 앞면), 촛대(선반 위 가운데)
                if (furn.TryGetValue("fireplace", out var fp) && wrappers.ContainsKey("fireplace"))
                    PlaceFireplaceDecor(fp);

                // 뒷벽 타원 액자 두 개 (CSV 위치 = 액자 중심, 원점은 바닥 가운데라 높이/2 만큼 내림)
                PlaceWallFrame("extra_oval_floral_frame_left", new Vector3(1.25f, 2.1f, -4.92f));
                PlaceWallFrame("extra_oval_floral_frame_right", new Vector3(-2.05f, 2.1f, -4.92f));

                // 트렁크(임시 모델) 위 책 두 권: 담요 윗면 0.71
                if (furn.TryGetValue("trunk", out var trunk))
                    PlaceExtra("extra_book_stack_two", trunk.transform, trunk.transform.TransformPoint(new Vector3(0.3f, 0.71f, 0f)));

                // 작은 탁자 위 책 세 권
                if (furn.TryGetValue("sidetable", out var side) && wrappers.ContainsKey("sidetable"))
                    PlaceExtra("extra_book_stack_three", side.transform, OnTop("sidetable", side.transform.TransformPoint(new Vector3(0.15f, 0f, 0.12f)), 0.7f), 15f);
            }

            void MoveLightIntoShade(Transform light, Transform lamp, string label)
            {
                if (light == null) return;
                var b = WorldBounds(lamp);
                // 램프 갓 안쪽 = 바운딩 박스 위쪽 30% 지점의 중심
                light.position = new Vector3(b.center.x, b.max.y - b.size.y * 0.3f, b.center.z);
                Notes.Add($"{label} 조명 → 램프 갓 안 ({light.position.x:0.##}, {light.position.y:0.##}, {light.position.z:0.##})");
            }

            void PlaceWallFrame(string id, Vector3 center)
            {
                var r = ExtraRow(id);
                if (r == null) return;
                var size = FbxMappingTable.ParseSize(r["fbx_size_m (W×D×H)"]) ?? Vector3.one;
                var origin = new Vector3(center.x, center.y - size.z * 0.5f, wallZ + size.y * 0.5f);
                PlaceExtra(id, decor, origin, 0f, $"뒷벽, 중심 ({center.x}, {center.y}), 뒷면을 벽에 붙임");
            }

            /// <summary>
            /// 벽난로 가운데(z) 단면을 앞(-X)에서 뒤로 스캔해 선반(맨틀) 높이와 윗장식 앞면을 찾고,
            /// 풍경화 액자는 선반 위에 윗장식 앞면에 기대고, 촛대는 그 앞 선반 위에 둠.
            /// </summary>
            void PlaceFireplaceDecor(FurnitureInstance fp)
            {
                var w = wrappers["fireplace"];
                var wb = WorldBounds(w);
                float z = wb.center.z;
                var profile = new List<(float x, float top)>();
                for (float x = wb.min.x + 0.015f; x < wb.max.x - 0.01f; x += 0.02f)
                    if (SurfaceY(w, new Vector3(x, 0f, z), out var t, 5f)) profile.Add((x, t));

                // 선반: 높이 0.9~2.3 구간에서 가장 많이 나온 윗면 높이(2cm 단위)
                var shelfPts = profile.Where(p => p.top > 0.9f && p.top < Mathf.Min(2.3f, wb.max.y - 0.15f)).ToList();
                var shelf = shelfPts.GroupBy(p => Mathf.Round(p.top / 0.02f)).OrderByDescending(g => g.Count()).FirstOrDefault();
                if (shelf == null)
                {
                    Warnings.Add("벽난로 선반(맨틀)을 찾지 못함 → 촛대·풍경화 배치 보류");
                    return;
                }
                float shelfY = shelf.Max(p => p.top);
                float shelfFront = shelf.Min(p => p.x), shelfBack = shelf.Max(p => p.x);
                // 윗장식 앞면: 선반 뒤쪽에서 윗면이 선반보다 0.3 m 이상 높아지는 첫 지점
                var upper = profile.Where(p => p.x > shelfFront && p.top > shelfY + 0.3f).Select(p => p.x).DefaultIfEmpty(wb.max.x).Min();
                Notes.Add($"벽난로 단면: 선반 높이 {shelfY:0.###}, 선반 x {shelfFront:0.##}~{shelfBack:0.##}, 윗장식 앞면 x {upper:0.##}, 전체 높이 {wb.max.y:0.##}");

                float frameFront = upper;
                var frameRow = ExtraRow("extra_landscape_frame_center");
                if (frameRow != null)
                {
                    var size = FbxMappingTable.ParseSize(frameRow["fbx_size_m (W×D×H)"]) ?? Vector3.one; // W, D, H
                    float x = upper - size.y * 0.5f - 0.005f;
                    float bottom = shelfY + 0.01f;
                    frameFront = x - size.y * 0.5f;
                    if (bottom + size.z > wallHeight - 0.12f)
                        Warnings.Add($"풍경화 액자: 선반({shelfY:0.##}) 위에 두면 윗끝 {bottom + size.z:0.##} m가 천장 몰딩({wallHeight - 0.12f:0.##})과 겹침");
                    if (frameFront < shelfFront)
                        Warnings.Add("풍경화 액자: 선반 깊이보다 두꺼워 앞으로 튀어나옴");
                    PlaceExtra("extra_landscape_frame_center", fp.transform, new Vector3(x, bottom, z), 0f,
                        $"벽난로 선반 위, 윗장식 앞면에 기댐(CSV 위치 x 5.33 y 2.55는 FBX 벽난로와 겹쳐 조정)");
                }

                // 촛대: 액자(가운데 0.9 m 폭)와 겹치지 않게 선반 위 옆자리. 그 줄에서 선반 높이 면을 앞에서부터 찾음
                float cz = z - 0.75f;
                Vector3? spot = null;
                for (float x = wb.min.x + 0.1f; x < wb.max.x - 0.1f && spot == null; x += 0.02f)
                    if (SurfaceY(w, new Vector3(x, 0f, cz), out var t, shelfY + 0.3f) && Mathf.Abs(t - shelfY) < 0.1f)
                        spot = new Vector3(x + 0.1f, t, cz); // 촛대 깊이 절반만큼 안쪽
                if (spot.HasValue) PlaceExtra("extra_golden_candelabra", fp.transform, spot.Value, 0f, "벽난로 선반 위(풍경화 액자 옆)");
                else Warnings.Add($"촛대: z {cz:0.##} 줄에서 선반 면을 찾지 못해 배치 보류");
            }

            // ------------------------------------------------------------ colliders

            void RecomputeColliders()
            {
                foreach (var kv in wrappers)
                {
                    if (!furn.TryGetValue(kv.Key, out var fi) || fi.colliders.Count == 0 && fi.id != "table") continue;
                    var pts = BandPoints(fi.transform, kv.Value, 0.05f, 0.6f, out var method);
                    if (pts.Count < 3)
                    {
                        var b = BoundsIn(fi.transform, kv.Value);
                        pts = new List<Vector2> { new Vector2(b.min.x, b.min.z), new Vector2(b.max.x, b.max.z), new Vector2(b.min.x, b.max.z), new Vector2(b.max.x, b.min.z) };
                        method = "바운딩 박스(정점 접근 불가)";
                    }
                    var min = new Vector2(pts.Min(p => p.x), pts.Min(p => p.y));
                    var max = new Vector2(pts.Max(p => p.x), pts.Max(p => p.y));
                    var center = (min + max) * 0.5f;
                    bool box = fi.id == "table" || (fi.colliders.Count > 0 && fi.colliders[0].shape == FootprintCollider.Shape.Box);
                    FootprintCollider c;
                    if (box)
                        c = new FootprintCollider { shape = FootprintCollider.Shape.Box, center = center, halfExtents = (max - min) * 0.5f };
                    else
                    {
                        float r = pts.Max(p => (p - center).magnitude) * 0.85f;
                        c = new FootprintCollider { shape = FootprintCollider.Shape.Circle, center = center, radius = r };
                    }
                    var old = fi.colliders.Count > 0 ? Describe(fi.colliders[0]) : "없음";
                    fi.colliders.Clear();
                    fi.colliders.Add(c);
                    Notes.Add($"`{fi.id}` 충돌 {old} → {Describe(c)} ({method})");
                    EditorUtility.SetDirty(fi);
                }
            }

            static string Describe(FootprintCollider c) => c.shape == FootprintCollider.Shape.Box
                ? $"box 반폭 ({c.halfExtents.x:0.###}, {c.halfExtents.y:0.###}) 중심 ({c.center.x:0.##}, {c.center.y:0.##})"
                : $"circle r {c.radius:0.###} 중심 ({c.center.x:0.##}, {c.center.y:0.##})";

            /// <summary>바닥 높이 [y0,y1] 구간 정점의 가구 로컬 XZ 좌표.</summary>
            static List<Vector2> BandPoints(Transform space, Transform root, float y0, float y1, out string method)
            {
                method = "정점 단면 0.05~0.6 m";
                var pts = new List<Vector2>();
                var inv = space.worldToLocalMatrix;
                foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                {
                    var mesh = mf.sharedMesh;
                    if (mesh == null) continue;
                    var verts = Vertices(mesh);
                    if (verts == null) { method = "정점 접근 불가"; continue; }
                    var m = inv * mf.transform.localToWorldMatrix;
                    foreach (var v in verts)
                    {
                        var p = m.MultiplyPoint3x4(v);
                        if (p.y >= y0 && p.y <= y1) pts.Add(new Vector2(p.x, p.z));
                    }
                }
                return pts;
            }

            static Vector3[] Vertices(Mesh mesh)
            {
                if (mesh.isReadable) return mesh.vertices;
                try
                {
                    using (var data = Mesh.AcquireReadOnlyMeshData(mesh))
                    {
                        var d = data[0];
                        var arr = new NativeArray<Vector3>(d.vertexCount, Allocator.Temp);
                        d.GetVertices(arr);
                        var result = arr.ToArray();
                        arr.Dispose();
                        return result;
                    }
                }
                catch (Exception) { return null; }
            }

            // ------------------------------------------------------------ report

            static string Fmt(Vector3 s) => string.Format(CultureInfo.InvariantCulture, "{0:0.###}×{1:0.###}×{2:0.###}", s.x, s.z, s.y);

            public string Report()
            {
                var sb = new StringBuilder();
                sb.AppendLine("# FBX 교체 리포트");
                sb.AppendLine();
                sb.AppendLine($"- 생성: {DateTime.Now:yyyy-MM-dd HH:mm}");
                sb.AppendLine("- 메뉴: `Amber Days/Swap Furniture To FBX` (되돌리기: `Amber Days/Revert Furniture To Placeholders`)");
                sb.AppendLine("- 크기 표기: 가로X × 깊이Z × 높이Y (m). 크기 규칙 `native`(FBX 원래 크기 유지)");
                sb.AppendLine();
                void Section(string title, List<string> items)
                {
                    sb.AppendLine($"## {title} ({items.Count})");
                    sb.AppendLine();
                    if (items.Count == 0) sb.AppendLine("- 없음");
                    foreach (var i in items) sb.AppendLine("- " + i);
                    sb.AppendLine();
                }
                Section("교체됨", Swapped);
                Section("경고", Warnings);
                Section("앵커·충돌 다시 계산", Notes);
                Section("유지됨(임시 모델)", Kept);
                Section("보류 — include=ask, 배치하지 않음", Asked);
                return sb.ToString();
            }
        }
    }
}
