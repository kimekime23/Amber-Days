using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AmberDays.Cat;
using AmberDays.Interaction;
using AmberDays.World;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace AmberDays.EditorTools
{
    /// <summary>
    /// 2단계: scene_layout.json으로 방을 임시 모델로 재구성.
    /// 메뉴: Amber Days/Build Room From Layout. 다시 실행하면 [Layout] 루트를 지우고 새로 만듦.
    /// </summary>
    public static partial class SceneLayoutImporter
    {
        public const string LayoutPath = "Assets/AmberDays/Data/scene_layout.json";
        public const string MaterialDir = "Assets/AmberDays/Art/Placeholders/Materials";
        public const string RootName = "[Layout]";

        [MenuItem("Amber Days/Build Room From Layout", priority = 0)]
        public static void BuildMenu()
        {
            if (!EnsureCottageOpen()) return;
            ManualPoseKeeper.Capture();
            var root = Build();
            ManualPoseKeeper.Apply();
            EditorSceneManager.MarkSceneDirty(root.scene);
            EditorSceneManager.SaveScene(root.scene);
            Selection.activeGameObject = root;
        }

        /// <summary>배치 모드용: -executeMethod AmberDays.EditorTools.SceneLayoutImporter.BuildBatch</summary>
        public static void BuildBatch()
        {
            var scene = EditorSceneManager.OpenScene(AmberDaysProjectSetup.ScenePath, OpenSceneMode.Single);
            ManualPoseKeeper.Capture();
            Build();
            ManualPoseKeeper.Apply();
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }

        /// <summary>배치 모드용 비교 스크린샷. 인자: -captureOut &lt;png 경로&gt; [-captureSize 1600x900]</summary>
        public static void CaptureBatch()
        {
            EditorSceneManager.OpenScene(AmberDaysProjectSetup.ScenePath, OpenSceneMode.Single);
            var args = Environment.GetCommandLineArgs();
            string Arg(string k, string d)
            {
                int i = Array.IndexOf(args, k);
                return i >= 0 && i + 1 < args.Length ? args[i + 1] : d;
            }

            var outPath = Arg("-captureOut", Path.GetFullPath("Temp/amber_capture.png"));
            var size = Arg("-captureSize", "1600x900").Split('x');
            int w = int.Parse(size[0]), h = int.Parse(size[1]);

            var cam = Camera.main != null ? Camera.main : Object.FindFirstObjectByType<Camera>();
            // 선택: -captureFocus x,y,z 와 -captureOrtho 크기로 가까이 찍기
            var focus = Arg("-captureFocus", null);
            if (focus != null)
            {
                var f = focus.Split(',').Select(s => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                cam.transform.position = new Vector3(f[0], f[1], f[2]) - cam.transform.forward * 60f;
            }
            var ortho = Arg("-captureOrtho", null);
            if (ortho != null) cam.orthographicSize = float.Parse(ortho, System.Globalization.CultureInfo.InvariantCulture);
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(r => r.name == "Floor" || r.name == "Top").Take(3))
                Debug.Log($"[AmberDays] capture debug {r.name}: {r.sharedMaterial?.name} shader={r.sharedMaterial?.shader?.name} base={r.sharedMaterial?.GetColor("_BaseColor")}");
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.aspect = w / (float)h;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            cam.targetTexture = null;
            RenderTexture.active = null;
            Directory.CreateDirectory(Path.GetDirectoryName(outPath));
            File.WriteAllBytes(outPath, tex.EncodeToPNG());
            Debug.Log($"[AmberDays] capture saved: {outPath}");
        }

        public static bool EnsureCottageOpen()
        {
            var active = EditorSceneManager.GetActiveScene();
            if (active.path == AmberDaysProjectSetup.ScenePath) return true;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(AmberDaysProjectSetup.ScenePath) == null)
                AmberDaysProjectSetup.CreateCottageScene();
            EditorSceneManager.OpenScene(AmberDaysProjectSetup.ScenePath, OpenSceneMode.Single);
            return true;
        }

        public static SceneLayout LoadLayout()
        {
            var text = AssetDatabase.LoadAssetAtPath<TextAsset>(LayoutPath);
            if (text == null) throw new FileNotFoundException(LayoutPath);
            return SceneLayout.Parse(text.text);
        }

        public static GameObject Build()
        {
            var b = new Builder(LoadLayout());
            var root = b.Run();
            Debug.Log($"[AmberDays] Build Room From Layout: 고정 가구 {b.FixtureCount}, 가구 {b.FurnitureCount}, " +
                      $"좌석 {b.SeatCount}, 고양이 잠자리 {b.SleepSpotCount}, 상호작용 지점 {b.InteractableCount}, 소품 앵커 {b.PropCount}");
            return root;
        }

        // ------------------------------------------------------------------------------------------

        /// <summary>가구별 임시 모델 모양은 SceneLayoutImporter.Placeholders.cs.</summary>
        partial class Builder
        {
            readonly SceneLayout L;
            readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
            readonly Dictionary<string, FurnitureInstance> furn = new Dictionary<string, FurnitureInstance>();
            readonly Dictionary<SeatData, Seat> seats = new Dictionary<SeatData, Seat>();
            readonly Dictionary<MugData, PropAnchor> mugAnchors = new Dictionary<MugData, PropAnchor>();
            PropAnchor diaryAnchor, jarAnchor;
            Transform root, room, outdoor, fixtures, furniture, anchors;

            public int FixtureCount, FurnitureCount, SeatCount, SleepSpotCount, InteractableCount, PropCount;

            public Builder(SceneLayout layout) { L = layout; }

            float WH => L.room.wallHeight;

            public GameObject Run()
            {
                var old = GameObject.Find(RootName);
                if (old != null) Object.DestroyImmediate(old);

                root = new GameObject(RootName).transform;
                room = Group(root, "Room");
                outdoor = Group(root, "Outdoor");
                fixtures = Group(root, "Fixtures");
                furniture = Group(root, "Furniture");
                anchors = Group(root, "Anchors");

                BuildRoom();
                BuildOutdoor();
                foreach (var f in L.fixedFixtures) BuildFixture(f);
                foreach (var f in L.furniture) BuildFurniture(f);
                BuildProps();
                foreach (var s in L.seats) BuildSeat(s);
                foreach (var s in L.catSleepSpots) BuildSleepSpot(s);
                foreach (var i in L.interactables) BuildInteractable(i);
                SystemsBuilder.Build(L);
                GameplayBuilder.Build(L);
                return root.gameObject;
            }

            // ---------------------------------------------------------------- materials

            Color P(string key) => L.PaletteColor(key, Color.magenta);

            Material Mat(string name, Color c, bool transparent = false, bool emissive = false, float smooth = 0.18f)
            {
                if (mats.TryGetValue(name, out var cached)) return cached;
                if (!AssetDatabase.IsValidFolder(MaterialDir))
                {
                    Directory.CreateDirectory(MaterialDir);
                    AssetDatabase.Refresh();
                }

                var path = $"{MaterialDir}/PH_{name}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                bool create = m == null;
                if (create) m = new Material(Shader.Find("Universal Render Pipeline/Lit"));

                m.SetColor("_BaseColor", c);
                m.SetFloat("_Smoothness", smooth);
                if (transparent)
                {
                    m.SetFloat("_Surface", 1f);
                    m.SetFloat("_Blend", 0f);
                    m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                    m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                    m.SetFloat("_ZWrite", 0f);
                    m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    m.renderQueue = (int)RenderQueue.Transparent;
                    m.SetShaderPassEnabled("ShadowCaster", false);
                }
                if (emissive)
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", c * 1.5f);
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                }

                if (create) AssetDatabase.CreateAsset(m, path);
                else EditorUtility.SetDirty(m);
                mats[name] = m;
                return m;
            }

            Material M(string paletteKey) => Mat(paletteKey, P(paletteKey));
            Material MHex(string name, string hex) => Mat(name, LayoutMath.Hex(hex, Color.magenta));

            // ---------------------------------------------------------------- primitives

            static Transform Group(Transform parent, string name)
            {
                var t = new GameObject(name).transform;
                t.SetParent(parent, false);
                return t;
            }

            /// <summary>로컬 좌표로 임시 부품 생성. 실린더 size = (지름X, 높이, 지름Z).</summary>
            static GameObject Part(Transform parent, PrimitiveType type, string name, Vector3 localPos, Vector3 size,
                Material mat, Vector3 euler = default, bool castShadow = true)
            {
                var go = GameObject.CreatePrimitive(type);
                go.name = name;
                Object.DestroyImmediate(go.GetComponent<Collider>());
                var t = go.transform;
                t.SetParent(parent, false);
                t.localPosition = localPos;
                t.localRotation = Quaternion.Euler(euler);
                t.localScale = type == PrimitiveType.Cylinder ? new Vector3(size.x, size.y * 0.5f, size.z)
                    : type == PrimitiveType.Quad ? new Vector3(size.x, size.y, 1f)
                    : size;
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = castShadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
                return go;
            }

            static GameObject Box(Transform p, string n, Vector3 pos, Vector3 size, Material m, Vector3 euler = default, bool shadow = true)
                => Part(p, PrimitiveType.Cube, n, pos, size, m, euler, shadow);

            static GameObject Cyl(Transform p, string n, Vector3 pos, float diameter, float height, Material m, Vector3 euler = default, bool shadow = true)
                => Part(p, PrimitiveType.Cylinder, n, pos, new Vector3(diameter, height, diameter), m, euler, shadow);

            static GameObject Sph(Transform p, string n, Vector3 pos, Vector3 size, Material m, bool shadow = true)
                => Part(p, PrimitiveType.Sphere, n, pos, size, m, default, shadow);

            /// <summary>월드 좌표로 부품 생성(고정 가구용).</summary>
            static GameObject BoxW(Transform p, string n, Vector3 worldPos, Vector3 size, Material m, bool shadow = true)
                => Box(p, n, p.InverseTransformPoint(worldPos), size, m, default, shadow);

            static GameObject CylW(Transform p, string n, Vector3 worldPos, float d, float h, Material m, Vector3 euler = default)
                => Cyl(p, n, p.InverseTransformPoint(worldPos), d, h, m, euler);

            // ---------------------------------------------------------------- room

            void BuildRoom()
            {
                var R = L.room;
                var fl = R.floorUnity;
                float t = R.wallThickness;
                var floorMat = MHex("floor_wood", "#7a5236");
                var plaster = M("plaster");
                var woodD = M("woodD");
                var wood = M("wood");

                // 바닥 슬래브(윗면 y=0) + 아래 돌 받침
                var floorCenter = new Vector3((fl.xMin + fl.xMax) * 0.5f, 0f, (fl.zMin + fl.zMax) * 0.5f);
                var floor = Box(room, "Floor", floorCenter + Vector3.down * 0.09f,
                    new Vector3(fl.xMax - fl.xMin + 0.4f, 0.18f, fl.zMax - fl.zMin + 0.4f), floorMat);
                floor.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                FloorPlanks(room);
                Box(room, "FloorBase", floorCenter + Vector3.down * 0.25f,
                    new Vector3(fl.xMax - fl.xMin + 0.3f, 0.16f, fl.zMax - fl.zMin + 0.3f), M("stoneD"));

                // 벽 2면(창문 구멍 포함)
                var walls = Group(room, "Walls");
                foreach (var w in R.walls)
                {
                    var wt = Group(walls, w.id);
                    var holes = R.windows.Where(win => win.wall == w.id)
                        .Select(win => new Vector4(
                            (win.xRangeUnity ?? win.zRange)[0], (win.xRangeUnity ?? win.zRange)[1], win.yRange[0], win.yRange[1]))
                        .ToList();
                    if (w.spansX != null)
                    {
                        float zc = fl.zMin - t * 0.5f;
                        BuildWallSegments(w.spansX[0], w.spansX[1], WH, holes,
                            (u0, u1, y0, y1) =>
                            {
                                Box(wt, "seg", new Vector3((u0 + u1) * 0.5f, (y0 + y1) * 0.5f, zc), new Vector3(u1 - u0, y1 - y0, t), plaster);
                                WallpaperBack(wt, u0, u1, y0, y1);
                            });
                        Wainscot(wt, new Vector3(fl.xMin, 0f, fl.zMin), Vector3.right, fl.xMax - fl.xMin, Vector3.forward);
                    }
                    else
                    {
                        float xc = fl.xMax + t * 0.5f;
                        BuildWallSegments(w.spansZ[0], w.spansZ[1], WH, holes,
                            (u0, u1, y0, y1) =>
                            {
                                Box(wt, "seg", new Vector3(xc, (y0 + y1) * 0.5f, (u0 + u1) * 0.5f), new Vector3(t, y1 - y0, u1 - u0), plaster);
                                WallpaperSide(wt, u0, u1, y0, y1);
                            });
                        Wainscot(wt, new Vector3(fl.xMax, 0f, fl.zMin), Vector3.forward, fl.zMax - fl.zMin, Vector3.left);
                    }
                }

                // 목재 골조: 벽 위 캡, 모서리 기둥, 서까래
                var timber = Group(room, "Timber");
                Box(timber, "Cap_Back", new Vector3(-0.15f, WH + 0.12f, fl.zMin - 0.12f), new Vector3(12.95f, 0.24f, 0.56f), woodD);
                Box(timber, "Cap_Side", new Vector3(fl.xMax + 0.12f, WH + 0.12f, 0.15f), new Vector3(0.56f, 0.24f, 10.7f), woodD);
                foreach (var p in new[] { new Vector2(6.15f, -5.15f), new Vector2(-6.38f, -5.15f), new Vector2(6.15f, 5.38f) })
                    Box(timber, "Post", new Vector3(p.x, WH * 0.5f, p.y), new Vector3(0.4f, WH + 0.2f, 0.4f), woodD);
                foreach (var x in new[] { 3.05f, -0.4f, -3.95f })
                    Box(timber, "Rafter", new Vector3(x, WH - 0.05f, -4.25f), new Vector3(0.2f, 0.22f, 1.5f), wood);
                foreach (var z in new[] { -0.2f, 1.6f, 3.6f })
                    Box(timber, "Rafter", new Vector3(5.25f, WH - 0.05f, z), new Vector3(1.5f, 0.22f, 0.2f), wood);

                // 창문
                var windows = Group(room, "Windows");
                foreach (var win in R.windows) BuildWindow(windows, win);

                // 보이지 않는 지붕: 그림자만 드리움
                var roof = R.invisibleRoofShadowCaster;
                var roofGo = Box(room, "InvisibleRoof_ShadowsOnly", LayoutMath.V3(roof.centerUnity), LayoutMath.V3(roof.size), plaster);
                roofGo.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            }

            /// <summary>길이 [a0,a1], 높이 [0,H]인 벽을 구멍(u0,u1,y0,y1)을 피해 상자들로 나눔.</summary>
            static void BuildWallSegments(float a0, float a1, float H, List<Vector4> holes, Action<float, float, float, float> emit)
            {
                var breaks = new List<float> { a0, a1 };
                foreach (var h in holes) { breaks.Add(h.x); breaks.Add(h.y); }
                breaks = breaks.Where(u => u >= a0 && u <= a1).Distinct().OrderBy(u => u).ToList();
                for (int i = 0; i < breaks.Count - 1; i++)
                {
                    float u0 = breaks[i], u1 = breaks[i + 1];
                    if (u1 - u0 < 1e-4f) continue;
                    var cut = holes.Where(h => h.x <= u0 + 1e-4f && h.y >= u1 - 1e-4f).OrderBy(h => h.z).ToList();
                    float y = 0f;
                    foreach (var h in cut)
                    {
                        if (h.z > y) emit(u0, u1, y, h.z);
                        y = Mathf.Max(y, h.w);
                    }
                    if (H > y) emit(u0, u1, y, H);
                }
            }

            void Wainscot(Transform parent, Vector3 start, Vector3 along, float len, Vector3 inward)
            {
                var g = Group(parent, "Wainscot");
                var mid = start + along * (len * 0.5f);
                Vector3 Size(float thick, float h) => along.x != 0 ? new Vector3(len, h, thick) : new Vector3(thick, h, len);
                Box(g, "Panel", mid + inward * 0.025f + Vector3.up * 0.5f, Size(0.05f, 1.0f), M("wood"));
                // 프로토타입처럼 0.9 m마다 돋을새김 판(0.7 × 0.6)
                int n = Mathf.FloorToInt(len / 0.9f);
                for (int i = 0; i < n; i++)
                {
                    var c = start + along * (0.1f + (i + 0.5f) * (len / n)) + inward * 0.06f + Vector3.up * 0.5f;
                    Box(g, "RaisedPanel", c, along.x != 0 ? new Vector3(0.7f, 0.6f, 0.03f) : new Vector3(0.03f, 0.6f, 0.7f), M("woodM"));
                }
                Box(g, "Rail", mid + inward * 0.045f + Vector3.up * 1.02f, Size(0.09f, 0.07f), M("woodD"));
                Box(g, "Base", mid + inward * 0.035f + Vector3.up * 0.06f, Size(0.07f, 0.12f), M("woodD"));
                Box(g, "Crown", mid + inward * 0.06f + Vector3.up * (WH - 0.07f), Size(0.12f, 0.1f), M("woodD"));
            }

            void BuildWindow(Transform parent, WindowData win)
            {
                var fl = L.room.floorUnity;
                float w, h = win.yRange[1] - win.yRange[0];
                float cy = (win.yRange[0] + win.yRange[1]) * 0.5f;
                Vector3 center;
                float yaw;
                if (win.xRangeUnity != null)
                {
                    w = win.xRangeUnity[1] - win.xRangeUnity[0];
                    center = new Vector3((win.xRangeUnity[0] + win.xRangeUnity[1]) * 0.5f, cy, fl.zMin);
                    yaw = 0f;     // 로컬 +Z = 방 안쪽(+Z)
                }
                else
                {
                    w = win.zRange[1] - win.zRange[0];
                    center = new Vector3(fl.xMax, cy, (win.zRange[0] + win.zRange[1]) * 0.5f);
                    yaw = -90f;   // 로컬 +Z = 방 안쪽(-X)
                }

                var g = Group(parent, win.id);
                g.SetPositionAndRotation(center, Quaternion.Euler(0f, yaw, 0f));
                var frame = M("woodD");
                const float fw = 0.1f;
                Box(g, "Frame_T", new Vector3(0f, h * 0.5f + fw * 0.5f, 0.04f), new Vector3(w + 0.2f, fw, 0.12f), frame);
                Box(g, "Frame_B", new Vector3(0f, -h * 0.5f - fw * 0.5f, 0.04f), new Vector3(w + 0.2f, fw, 0.12f), frame);
                Box(g, "Frame_L", new Vector3(-w * 0.5f - fw * 0.5f, 0f, 0.04f), new Vector3(fw, h + 0.2f, 0.12f), frame);
                Box(g, "Frame_R", new Vector3(w * 0.5f + fw * 0.5f, 0f, 0.04f), new Vector3(fw, h + 0.2f, 0.12f), frame);
                var grid = win.MullionGrid;
                for (int i = 1; i < grid.x; i++)
                    Box(g, "Mullion_V", new Vector3(-w * 0.5f + i * w / grid.x, 0f, -0.12f), new Vector3(0.04f, h, 0.05f), frame);
                for (int j = 1; j < grid.y; j++)
                    Box(g, "Mullion_H", new Vector3(0f, -h * 0.5f + j * h / grid.y, -0.12f), new Vector3(w, 0.04f, 0.05f), frame);
                Part(g, PrimitiveType.Quad, "Glass", new Vector3(0f, 0f, -0.15f), new Vector3(w, h, 1f),
                    Mat("glass", new Color(1f, 0.957f, 0.863f, 0.14f), transparent: true, smooth: 0.9f), new Vector3(0f, 180f, 0f), false);
                Box(g, "Sill", new Vector3(0f, -h * 0.5f - 0.03f, 0.1f), new Vector3(w + 0.34f, 0.06f, 0.26f), M("woodM"));

                if (!string.IsNullOrEmpty(win.curtain)) BuildCurtains(g, w, h);
            }

            /// <summary>
            /// 큰 창 커튼. 피벗은 창 바깥쪽 가장자리, 패널은 창 가운데 쪽으로 펼쳐짐.
            /// X 스케일 0.32 = 걷힘, 1 = 쳐짐(interactions.json curtain.toggle).
            /// 프로토타입은 패널이 창 바깥으로 펼쳐지는 버그가 있어, 쳤을 때 창을 실제로 가리도록 방향을 바로잡음.
            /// </summary>
            void BuildCurtains(Transform window, float w, float h)
            {
                var olive = M("olive");
                var oliveD = M("oliveD");
                Cyl(window, "CurtainRod", new Vector3(0f, h * 0.5f + 0.3f, 0.17f), 0.05f, w + 0.7f, M("brass"), new Vector3(0f, 0f, 90f));
                const float panelW = 1.45f, panelH = 2.42f;
                foreach (var side in new[] { -1, 1 })
                {
                    var pivot = new GameObject(side < 0 ? "Curtain_L" : "Curtain_R").transform;
                    pivot.SetParent(window, false);
                    pivot.localPosition = new Vector3(side * (w * 0.5f + 0.2f), h * 0.5f + 0.28f, 0.14f);
                    pivot.localScale = new Vector3(0.32f, 1f, 1f);
                    float dir = -side; // 가운데 쪽으로
                    Box(pivot, "Panel", new Vector3(dir * panelW * 0.5f, -panelH * 0.5f, 0f), new Vector3(panelW, panelH, 0.06f), olive);
                    Box(pivot, "Hem", new Vector3(dir * panelW * 0.5f, -panelH + 0.02f, 0.03f), new Vector3(panelW, 0.06f, 0.04f), oliveD);
                }
            }

            // ---------------------------------------------------------------- outdoor

            void BuildOutdoor()
            {
                new OutdoorBuilder(L, (name, c) => Mat(name, c)).Build(outdoor);
            }

            // ---------------------------------------------------------------- fixtures

            FurnitureInstance NewFurniture(Transform parent, string id, string label, bool movable, Vector3 pos, float yaw)
            {
                var go = new GameObject(id);
                go.transform.SetParent(parent, false);
                go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
                var fi = go.AddComponent<FurnitureInstance>();
                fi.id = id;
                fi.label = label;
                fi.movable = movable;
                fi.defaultPosition = pos;
                fi.defaultYawDeg = yaw;
                fi.visualRoot = Group(go.transform, "Visual");
                fi.visualRoot.gameObject.AddComponent<PlaceholderVisual>();
                furn[id] = fi;
                return fi;
            }

            static FootprintCollider ToCollider(FootprintColliderData c, Vector2 offset = default)
            {
                bool box = c.type == "box";
                return new FootprintCollider
                {
                    shape = box ? FootprintCollider.Shape.Box : FootprintCollider.Shape.Circle,
                    center = LayoutMath.V2(c.center) - offset,
                    halfExtents = box ? LayoutMath.V2(c.halfExtents) : Vector2.zero,
                    radius = box ? 0f : c.radius,
                };
            }

            void BuildFixture(FixtureData f)
            {
                var c = LayoutMath.V2(f.colliderUnity.center);
                float yaw = f.id == "apple_crate" ? -11.5f : 0f; // 프로토타입 group rot .2rad → Unity -0.2rad
                var fi = NewFurniture(fixtures, f.id, f.label, false, new Vector3(c.x, 0f, c.y), yaw);
                fi.colliders.Add(ToCollider(f.colliderUnity, c));
                var he = f.colliderUnity.type == "box" ? LayoutMath.V2(f.colliderUnity.halfExtents) : Vector2.one * f.colliderUnity.radius;
                fi.sizeMeters = new Vector3(he.x * 2f, f.approxHeight, he.y * 2f);
                fi.localBounds = new Bounds(new Vector3(0f, f.approxHeight * 0.5f, 0f), fi.sizeMeters);
                fi.editSelectRadius = Mathf.Max(he.x, he.y);
                FixtureCount++;

                var v = fi.visualRoot;
                switch (f.id)
                {
                    case "fireplace": FireplaceVisual(fi, v); break;
                    case "kitchen_counter": KitchenVisual(v); break;
                    case "apple_crate": AppleCrateVisual(v); break;
                    case "window_seat": WindowSeatVisual(v); break;
                    case "desk": DeskVisual(fi, v); break;
                    case "bookshelf": BookshelfVisual(v); break;
                    default:
                        Box(v, "Placeholder", fi.localBounds.center, fi.sizeMeters, M("woodM"));
                        break;
                }
            }

            // ---------------------------------------------------------------- movable furniture

            void BuildFurniture(FurnitureData f)
            {
                var pose = f.unityDefault ?? f.unity;
                var fi = NewFurniture(furniture, f.id, f.label, f.movable, LayoutMath.V3(pose.position), pose.rotationYDeg);
                fi.sizeMeters = new Vector3(f.sizeMeters.width, f.sizeMeters.height, f.sizeMeters.depth);
                var bmin = LayoutMath.V3(f.localBoundsUnity.min);
                var bmax = LayoutMath.V3(f.localBoundsUnity.max);
                fi.localBounds = new Bounds((bmin + bmax) * 0.5f, bmax - bmin);
                fi.isFlatRug = f.isFlatRug;
                fi.editSelectRadius = f.editSelectRadius;
                foreach (var c in f.collidersLocalUnity) fi.colliders.Add(ToCollider(c));
                FurnitureCount++;

                var v = fi.visualRoot;
                if (!FurnitureVisual(f.id, v)) GenericVisual(fi, v);

                for (int i = 0; i < f.pointLightsLocalUnity.Count; i++)
                {
                    var pl = f.pointLightsLocalUnity[i];
                    var role = f.id == "table" ? FurnitureLight.Role.Pendant
                        : f.id == "night" ? FurnitureLight.Role.Nightstand
                        : FurnitureLight.Role.FloorLamp;
                    AddLight(fi.transform, "Light_" + role, LayoutMath.V3(pl.localPosition), LayoutMath.Hex(pl.color), pl.distance, pl.decay, role, false);
                }
            }

            void GenericVisual(FurnitureInstance fi, Transform v)
            {
                var b = fi.localBounds;
                var size = b.size;
                if (fi.isFlatRug)
                {
                    Box(v, "Rug", new Vector3(b.center.x, 0.005f, b.center.z), new Vector3(size.x, 0.01f, size.z), M("maple"), default, false);
                    return;
                }
                bool round = fi.colliders.Count > 0 && fi.colliders[0].shape == FootprintCollider.Shape.Circle;
                if (round) Cyl(v, "Placeholder", b.center, Mathf.Max(size.x, size.z), size.y, M("woodM"));
                else Box(v, "Placeholder", b.center, size, M("woodM"));
            }

            void AddLight(Transform parent, string name, Vector3 pos, Color color, float range, float decay,
                FurnitureLight.Role role, bool worldSpace)
            {
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                if (worldSpace) go.transform.position = pos;
                else go.transform.localPosition = pos;
                var l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = color;
                l.range = range;
                l.shadows = LightShadows.None;
                // 15시 기준 초깃값(lamps=0). 3단계 TimeOfDay가 lampIntensity 공식으로 덮어씀
                l.intensity = role == FurnitureLight.Role.Pendant ? 0.5f : role == FurnitureLight.Role.DeskLamp ? 0.6f : 0f;
                var fl = go.AddComponent<FurnitureLight>();
                fl.role = role;
                fl.decay = decay;
            }

            // ---------------------------------------------------------------- anchors

            Transform ParentFor(string furnitureId) =>
                furnitureId != null && furn.TryGetValue(furnitureId, out var f) ? f.transform : anchors;

            static T Anchor<T>(string name, Vector3 worldPos, float yawDeg, Transform parent) where T : Component
            {
                var go = new GameObject(name);
                go.transform.SetPositionAndRotation(worldPos, Quaternion.Euler(0f, yawDeg, 0f));
                go.transform.SetParent(parent, true);
                return go.AddComponent<T>();
            }

            static Transform Point(string name, Vector3 worldPos, Transform parent)
            {
                var t = new GameObject(name).transform;
                t.position = worldPos;
                t.SetParent(parent, true);
                return t;
            }

            PropAnchor Prop(PropAnchor.Kind kind, string key, float[] pos, string parentId)
            {
                var a = Anchor<PropAnchor>($"Prop_{kind}{(string.IsNullOrEmpty(key) ? "" : "_" + key)}",
                    LayoutMath.V3(pos), 0f, ParentFor(parentId));
                a.kind = kind;
                a.key = key;
                PropCount++;
                return a;
            }

            void BuildProps()
            {
                var p = L.props;
                foreach (var food in p.foodSources)
                {
                    var a = Prop(PropAnchor.Kind.FoodSource, food.type, food.unity, "kitchen_counter");
                    var item = L.items != null && L.items.TryGetValue(food.type, out var it) ? it : null;
                    var col = item != null ? Mat("food_" + food.type, LayoutMath.Hex(item.rawColor, Color.white)) : M("creamW");
                    var vis = Group(a.transform, "Visual");
                    Lathe(vis, "Bowl", "food_bowl", Cup(0.08f, 0.13f, 0.06f, 0.012f, 0.012f), Vector3.zero, M("creamW"));
                    Ring(vis, "BowlBand", 0.118f, 0.005f, new Vector3(0f, 0.045f, 0f), M("mapleL"), default, false);
                    for (int i = 0; i < 3; i++)
                        Sph(vis, food.type, new Vector3(-0.05f + i * 0.05f, 0.08f, (i % 2) * 0.04f - 0.02f), new Vector3(0.09f, 0.07f, 0.09f), col);
                }

                // 머그: floral_ceramic_mug(크림 도자기 + 분홍 꽃) / 차는 floral_teacup_saucer(받침 + 낮은 찻잔)
                var rose = MHex("ceramic_rose", "#d98c8c");
                for (int i = 0; i < p.mugs.Count; i++)
                {
                    var mug = p.mugs[i];
                    var a = Prop(PropAnchor.Kind.Mug, mug.name, mug.unity, mug.furnitureId ?? "desk");
                    var vis = Group(a.transform, "Visual");
                    bool teacup = i == 0;
                    if (teacup)
                    {
                        Lathe(vis, "Saucer", "saucer", V(0f, 0f, 0.05f, 0f, 0.075f, 0.012f, 0.07f, 0.016f, 0.04f, 0.008f, 0f, 0.008f), Vector3.zero, Ceramic);
                        Lathe(vis, "Mug", "teacup", Cup(0.035f, 0.06f, 0.07f, 0.005f, 0.006f), new Vector3(0f, 0.008f, 0f), Ceramic);
                        Ring(vis, "Band", 0.058f, 0.004f, new Vector3(0f, 0.07f, 0f), rose, default, false);
                        Ring(vis, "Handle", 0.022f, 0.006f, new Vector3(0.065f, 0.045f, 0f), Ceramic, new Vector3(90f, 0f, 0f));
                        Cyl(vis, "Liquid", new Vector3(0f, 0.068f, 0f), 0.1f, 0.01f, MHex("tea", "#8a4c2a"), default, false);
                    }
                    else
                    {
                        Lathe(vis, "Mug", "mug", Cup(0.055f, 0.06f, 0.12f, 0.006f, 0.008f), Vector3.zero, Ceramic);
                        Ring(vis, "Band", 0.06f, 0.005f, new Vector3(0f, 0.105f, 0f), rose, default, false);
                        Sph(vis, "Flower", new Vector3(0f, 0.06f, 0.058f), new Vector3(0.035f, 0.035f, 0.01f), rose, false);
                        Ring(vis, "Handle", 0.035f, 0.008f, new Vector3(0.07f, 0.06f, 0f), Ceramic, new Vector3(90f, 0f, 0f));
                        Cyl(vis, "Liquid", new Vector3(0f, 0.105f, 0f), 0.1f, 0.01f, MHex("tea", "#8a4c2a"), default, false);
                    }
                    mugAnchors[mug] = a;
                }

                // 다이어리: leather_book_b(갈색 가죽 표지 + 크림 종이)
                diaryAnchor = Prop(PropAnchor.Kind.DiaryBook, null, p.diaryBookUnity, "desk");
                {
                    var vis = Group(diaryAnchor.transform, "Visual");
                    Box(vis, "Book", new Vector3(0f, 0.006f, 0f), new Vector3(0.42f, 0.012f, 0.32f), Leather);
                    Box(vis, "Pages", new Vector3(0.005f, 0.037f, 0f), new Vector3(0.4f, 0.05f, 0.3f), MHex("pages", "#f2e3c6"));
                    Box(vis, "Spine", new Vector3(-0.205f, 0.035f, 0f), new Vector3(0.02f, 0.07f, 0.32f), Leather);
                    var cover = new GameObject("Cover").transform; // 책등 피벗
                    cover.SetParent(vis, false);
                    cover.localPosition = new Vector3(-0.21f, 0.07f, 0f);
                    Box(cover, "Panel", new Vector3(0.21f, 0.005f, 0f), new Vector3(0.42f, 0.01f, 0.32f), Leather);
                    Box(cover, "Emboss", new Vector3(0.22f, 0.011f, 0f), new Vector3(0.24f, 0.003f, 0.18f), Gold, default, false);
                    Box(cover, "Strap", new Vector3(0.39f, 0.011f, 0f), new Vector3(0.06f, 0.004f, 0.05f), MHex("strap", "#4a2b1c"), default, false);
                }

                // 주전자: copper_kettle(둥근 구리 몸통 + 뚜껑 손잡이 + 주둥이 + 위 손잡이)
                var kettle = Prop(PropAnchor.Kind.Kettle, null, p.kettleUnity, "kitchen_counter");
                {
                    var vis = Group(kettle.transform, "Visual");
                    Lathe(vis, "Body", "kettle_body", V(0f, 0f, 0.09f, 0f, 0.12f, 0.03f, 0.135f, 0.08f, 0.125f, 0.13f, 0.09f, 0.17f, 0.06f, 0.185f, 0f, 0.185f), Vector3.zero, Copper);
                    Lathe(vis, "Lid", "kettle_lid", V(0f, 0f, 0.06f, 0f, 0.04f, 0.025f, 0.012f, 0.03f, 0.018f, 0.05f, 0f, 0.055f), new Vector3(0f, 0.185f, 0f), Copper);
                    Cyl(vis, "Spout", new Vector3(0.15f, 0.12f, 0f), 0.035f, 0.17f, Copper, new Vector3(0f, 0f, -55f));
                    Ring(vis, "Handle", 0.09f, 0.01f, new Vector3(0f, 0.2f, 0f), MHex("kettle_handle", "#3c2a20"), new Vector3(90f, 0f, 0f));
                    Point("SteamPoint", kettle.transform.position + new Vector3(0.24f, 0.25f, 0f), vis);
                }

                // 간식통: rose_lidded_jar(크림 도자기 + 금빛 띠 + 장미). Lid는 위로 들썩이는 피벗
                jarAnchor = Prop(PropAnchor.Kind.TreatJar, null, p.treatJarUnity, "crate");
                {
                    var vis = Group(jarAnchor.transform, "Visual");
                    var jarGold = MHex("jar_gold", "#c17f3f");
                    Lathe(vis, "Jar", "treat_jar", V(0f, 0f, 0.08f, 0f, 0.1f, 0.03f, 0.125f, 0.11f, 0.12f, 0.19f, 0.1f, 0.24f, 0f, 0.24f), Vector3.zero, MHex("jar", "#e9d6b2"));
                    Ring(vis, "JarBand", 0.125f, 0.008f, new Vector3(0f, 0.11f, 0f), jarGold, default, false);
                    Sph(vis, "Rose", new Vector3(0f, 0.12f, 0.122f), new Vector3(0.06f, 0.06f, 0.02f), rose, false);
                    var lid = new GameObject("Lid").transform;
                    lid.SetParent(vis, false);
                    lid.localPosition = new Vector3(0f, 0.24f, 0f);
                    Lathe(lid, "Lid", "treat_jar_lid", V(0f, 0f, 0.115f, 0f, 0.11f, 0.03f, 0.05f, 0.055f, 0f, 0.06f), Vector3.zero, MHex("jar", "#e9d6b2"));
                    Sph(lid, "Knob", new Vector3(0f, 0.07f, 0f), Vector3.one * 0.04f, jarGold);
                }

                Prop(PropAnchor.Kind.FireCenter, null, p.fireCenterUnity, "fireplace");
                Prop(PropAnchor.Kind.FireStand, null, p.fireStandPointUnity, "fireplace");
                Prop(PropAnchor.Kind.OvenFrontStand, null, p.ovenFrontStandUnity, "kitchen_counter");
                Prop(PropAnchor.Kind.KettleStand, null, p.kettleStandUnity, "kitchen_counter");
                Prop(PropAnchor.Kind.ShelfStand, null, p.shelfStandUnity, "bookshelf");
                Prop(PropAnchor.Kind.CurtainStand, null, p.curtainStandUnity, null);

                // 벽난로 불빛(불 켜졌을 때 heat로 세기 조절)
                var fc = LayoutMath.V3(p.fireCenterUnity) + Vector3.up * 0.45f;
                AddLight(furn["fireplace"].transform, "Light_Fireplace", fc + Vector3.left * 0.3f, LayoutMath.Hex("#ff9a48"), 7f, 1.4f,
                    FurnitureLight.Role.Fireplace, true);
            }

            void BuildSeat(SeatData s)
            {
                var parentId = s.furnitureId ?? "window_seat";
                var seat = Anchor<Seat>($"Seat_{parentId}", LayoutMath.XZ(s.seatUnity), s.facingYDegUnity, ParentFor(parentId));
                seat.displayName = s.name;
                seat.type = s.type == "bed" ? Seat.SeatType.Bed : Seat.SeatType.Chair;
                seat.sitHeight = s.sitHeight;
                seat.lyingRootY = s.lyingRootY ?? 0f;
                seat.standUpPoint = Point("StandUp", LayoutMath.XZ(s.standUpUnity), seat.transform);
                seat.interactPoint = Point("Interact", LayoutMath.XZ(s.interactUnity), seat.transform);
                seats[s] = seat;
                SeatCount++;
            }

            void BuildSleepSpot(CatSleepSpotData s)
            {
                var parentId = s.furnitureId ?? (s.name == "window" ? "window_seat" : null);
                var spot = Anchor<CatSleepSpot>($"CatSpot_{s.name}", LayoutMath.V3(s.unity), 0f, ParentFor(parentId));
                spot.spotName = s.name;
                spot.jumpNeeded = s.jumpNeeded;
                if (s.approachUnity != null) spot.approachPoint = Point("Approach", LayoutMath.XZ(s.approachUnity), spot.transform);
                SleepSpotCount++;
            }

            static readonly Dictionary<string, string> InteractableParents = new Dictionary<string, string>
            {
                { "logs", "logs" }, { "fire", "fireplace" },
                { "sweetpotato", "kitchen_counter" }, { "chestnut", "kitchen_counter" }, { "marshmallow", "kitchen_counter" },
                { "oven", "kitchen_counter" }, { "kettle", "kitchen_counter" },
                { "shelf", "bookshelf" }, { "easel", "easel" },
            };

            void BuildInteractable(InteractableData d)
            {
                var pos = LayoutMath.V3(d.unity);
                InteractionPoint ip;
                if (d.seat != null)
                {
                    // 같은 이름의 좌석이 여럿이라(식탁 의자) 상호작용 위치가 가장 가까운 좌석을 고름
                    var match = seats.Where(kv => kv.Key.name == d.seat)
                        .OrderBy(kv => (LayoutMath.XZ(kv.Key.interactUnity) - new Vector3(pos.x, 0f, pos.z)).sqrMagnitude)
                        .First().Value;
                    ip = match.interactPoint.gameObject.AddComponent<InteractionPoint>();
                    ip.seat = match;
                }
                else if (d.name == "mug")
                {
                    var a = mugAnchors.OrderBy(kv => (LayoutMath.V3(kv.Key.unity) - pos).sqrMagnitude).First().Value;
                    ip = a.gameObject.AddComponent<InteractionPoint>();
                }
                else if (d.name == "book") ip = diaryAnchor.gameObject.AddComponent<InteractionPoint>();
                else if (d.name == "jar") ip = jarAnchor.gameObject.AddComponent<InteractionPoint>();
                else
                {
                    InteractableParents.TryGetValue(d.name, out var pid);
                    ip = Anchor<InteractionPoint>($"Interact_{d.name}", pos, 0f, ParentFor(pid));
                }

                ip.targetName = d.name;
                ip.reach = d.reach;
                ip.reachWhileSeated = d.reachWhileSeated;
                ip.seatedReachRadius = d.seatedReachRadius ?? -1f;
                ip.markerHeight = d.markerHeight;
                InteractableCount++;
            }

        }
    }
}
