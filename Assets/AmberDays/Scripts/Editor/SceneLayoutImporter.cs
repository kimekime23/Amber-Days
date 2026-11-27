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
    public static class SceneLayoutImporter
    {
        public const string LayoutPath = "Assets/AmberDays/Data/scene_layout.json";
        public const string MaterialDir = "Assets/AmberDays/Art/Placeholders/Materials";
        public const string RootName = "[Layout]";

        [MenuItem("Amber Days/Build Room From Layout", priority = 0)]
        public static void BuildMenu()
        {
            if (!EnsureCottageOpen()) return;
            var root = Build();
            EditorSceneManager.MarkSceneDirty(root.scene);
            EditorSceneManager.SaveScene(root.scene);
            Selection.activeGameObject = root;
        }

        /// <summary>배치 모드용: -executeMethod AmberDays.EditorTools.SceneLayoutImporter.BuildBatch</summary>
        public static void BuildBatch()
        {
            var scene = EditorSceneManager.OpenScene(AmberDaysProjectSetup.ScenePath, OpenSceneMode.Single);
            Build();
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

        class Builder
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
                            (u0, u1, y0, y1) => Box(wt, "seg", new Vector3((u0 + u1) * 0.5f, (y0 + y1) * 0.5f, zc), new Vector3(u1 - u0, y1 - y0, t), plaster));
                        Wainscot(wt, new Vector3(fl.xMin, 0f, fl.zMin), Vector3.right, fl.xMax - fl.xMin, Vector3.forward);
                    }
                    else
                    {
                        float xc = fl.xMax + t * 0.5f;
                        BuildWallSegments(w.spansZ[0], w.spansZ[1], WH, holes,
                            (u0, u1, y0, y1) => Box(wt, "seg", new Vector3(xc, (y0 + y1) * 0.5f, (u0 + u1) * 0.5f), new Vector3(t, y1 - y0, u1 - u0), plaster));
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
                    case "apple_crate":
                        Box(v, "Crate", new Vector3(0f, 0.14f, 0f), new Vector3(0.5f, 0.28f, 0.4f), M("woodM"));
                        for (int i = 0; i < 7; i++)
                            Sph(v, "Apple", new Vector3(0.17f - (i % 4) * 0.11f, 0.3f, -0.07f + (i / 4) * 0.14f), Vector3.one * 0.14f,
                                i % 3 != 0 ? MHex("apple_red", "#c0392b") : M("sage"));
                        break;
                    case "window_seat":
                        BoxW(v, "Bench", new Vector3(-0.4f, 0.24f, -4.7f), new Vector3(2.7f, 0.48f, 0.6f), M("olive"));
                        BoxW(v, "Cushion", new Vector3(-0.4f, 0.55f, -4.7f), new Vector3(2.66f, 0.14f, 0.58f), M("plaster"));
                        break;
                    case "desk": DeskVisual(fi, v); break;
                    case "bookshelf": BookshelfVisual(v); break;
                    default:
                        Box(v, "Placeholder", fi.localBounds.center, fi.sizeMeters, M("woodM"));
                        break;
                }
            }

            void FireplaceVisual(FurnitureInstance fi, Transform v)
            {
                var stone = M("stone");
                var dark = MHex("firebox", "#1e1410");
                BoxW(v, "Pier_A", new Vector3(5.64f, 0.54f, -2.76f), new Vector3(0.72f, 1.08f, 0.48f), stone);
                BoxW(v, "Pier_B", new Vector3(5.64f, 0.54f, -1.24f), new Vector3(0.72f, 1.08f, 0.48f), stone);
                BoxW(v, "Lintel", new Vector3(5.64f, 1.24f, -2.0f), new Vector3(0.72f, 0.32f, 2.0f), stone);
                BoxW(v, "Breast", new Vector3(5.7f, 2.5f, -2.0f), new Vector3(0.6f, 2.15f, 1.76f), stone);
                BoxW(v, "FireboxBack", new Vector3(5.96f, 0.5f, -2.0f), new Vector3(0.08f, 1.0f, 1.06f), dark);
                BoxW(v, "FireboxFloor", new Vector3(5.7f, 0.08f, -2.0f), new Vector3(0.6f, 0.04f, 1.06f), dark);
                BoxW(v, "Mantel", new Vector3(5.22f, 1.45f, -2.0f), new Vector3(0.5f, 0.15f, 2.3f), M("woodD"));
                BoxW(v, "Hearth", new Vector3(5.1f, 0.04f, -2.0f), new Vector3(0.72f, 0.08f, 2.25f), stone);
                BoxW(v, "Painting", new Vector3(5.37f, 2.55f, -2.0f), new Vector3(0.07f, 0.95f, 1.25f), M("brass"));
                BoxW(v, "Chimney", new Vector3(6.1f, WH + 0.75f, -2.0f), new Vector3(0.8f, 1.0f, 0.8f), stone);
                BoxW(v, "ChimneyCap", new Vector3(6.1f, WH + 1.3f, -2.0f), new Vector3(0.95f, 0.12f, 0.95f), M("stoneD"));
            }

            void KitchenVisual(Transform v)
            {
                var olive = M("olive");
                var top = M("woodL");
                // 구간: 수납장 [4.45,5.95], 화덕 [3.35,4.45], 싱크 [2.3,3.35], 수납장 [1.55,2.3]
                foreach (var (a, b) in new[] { (4.45f, 5.95f), (2.3f, 3.35f), (1.55f, 2.3f) })
                    BoxW(v, "Cabinet", new Vector3((a + b) * 0.5f, 0.45f, -4.67f), new Vector3(b - a, 0.82f, 0.66f), olive);
                BoxW(v, "Counter_R", new Vector3((1.55f + 3.35f) * 0.5f, 0.89f, -4.64f), new Vector3(3.35f - 1.55f + 0.04f, 0.07f, 0.72f), top);
                BoxW(v, "Counter_L", new Vector3((4.45f + 5.95f) * 0.5f, 0.89f, -4.64f), new Vector3(5.95f - 4.45f + 0.04f, 0.07f, 0.72f), top);
                BoxW(v, "Sink", new Vector3(2.85f, 0.9f, -4.64f), new Vector3(0.7f, 0.1f, 0.46f), M("creamW"));
                CylW(v, "Faucet", new Vector3(2.85f, 1.06f, -4.92f), 0.036f, 0.32f, M("brass"));
                BoxW(v, "Backsplash", new Vector3(3.75f, 1.27f, -4.985f), new Vector3(4.4f, 0.72f, 0.02f), MHex("tile", "#f3ead6"), false);

                // 오븐(무쇠 화덕)
                var iron = M("iron");
                BoxW(v, "Stove", new Vector3(3.9f, 0.45f, -4.66f), new Vector3(1.1f, 0.86f, 0.7f), iron);
                BoxW(v, "StoveTop", new Vector3(3.9f, 0.9f, -4.66f), new Vector3(1.16f, 0.05f, 0.74f), MHex("stove_top", "#3c3531"));
                foreach (var dx in new[] { -0.25f, 0.25f })
                    CylW(v, "Burner", new Vector3(3.9f + dx, 0.935f, -4.66f), 0.28f, 0.02f, MHex("burner", "#1a1614"));
                // 오븐 문: 아래 경첩 피벗(X축으로 열림)
                var door = new GameObject("OvenDoor").transform;
                door.SetParent(v, false);
                door.position = new Vector3(3.9f, 0.14f, -4.30f);
                Box(door, "Panel", new Vector3(0f, 0.27f, 0f), new Vector3(0.84f, 0.54f, 0.04f), MHex("oven_door", "#3a322d"));
                Box(door, "Window", new Vector3(0f, 0.3f, 0.022f), new Vector3(0.5f, 0.24f, 0.01f), MHex("oven_window", "#2a1d16"), default, false);
                Box(door, "Handle", new Vector3(0f, 0.52f, 0.04f), new Vector3(0.6f, 0.04f, 0.04f), M("brass"));

                // 선반
                foreach (var y in new[] { 2.0f, 2.6f })
                    BoxW(v, "Shelf", new Vector3(5.05f, y, -4.84f), new Vector3(1.75f, 0.05f, 0.32f), M("woodD"));
                for (int i = 0; i < 5; i++)
                    CylW(v, "Jar", new Vector3(5.75f - i * 0.3f, 2.15f, -4.84f), 0.16f, 0.24f, M("creamW"));
            }

            void DeskVisual(FurnitureInstance fi, Transform v)
            {
                BoxW(v, "Top", new Vector3(-3.05f, 0.78f, -4.62f), new Vector3(1.8f, 0.06f, 0.72f), M("wood"));
                BoxW(v, "Drawers", new Vector3(-3.65f, 0.39f, -4.64f), new Vector3(0.5f, 0.72f, 0.66f), M("woodM"));
                CylW(v, "Leg_A", new Vector3(-2.2f, 0.375f, -4.95f), 0.06f, 0.75f, M("woodD"));
                CylW(v, "Leg_B", new Vector3(-2.2f, 0.375f, -4.32f), 0.06f, 0.75f, M("woodD"));
                BoxW(v, "Corkboard", new Vector3(-3.05f, 2.05f, -4.97f), new Vector3(1.45f, 0.95f, 0.04f), MHex("cork", "#b98a58"));
                BoxW(v, "WallShelf", new Vector3(-3.05f, 2.75f, -4.86f), new Vector3(1.6f, 0.05f, 0.26f), M("woodD"));
                // 책상 스탠드
                CylW(v, "LampBase", new Vector3(-2.35f, 0.83f, -4.78f), 0.2f, 0.03f, M("oliveD"));
                CylW(v, "LampArm", new Vector3(-2.45f, 1.12f, -4.76f), 0.024f, 0.6f, M("brass"), new Vector3(0f, 0f, -25f));
                CylW(v, "LampShade", new Vector3(-2.7f, 1.42f, -4.7f), 0.26f, 0.16f, M("olive"), new Vector3(0f, 0f, -30f));

                var dl = L.lighting?.deskLampUnity;
                if (dl != null)
                    AddLight(fi.transform, "Light_DeskLamp", LayoutMath.V3(dl.position), LayoutMath.Hex(dl.color), dl.distance, 1.6f,
                        FurnitureLight.Role.DeskLamp, worldSpace: true);
            }

            void BookshelfVisual(Transform v)
            {
                const float x0 = -5.85f, x1 = -4.3f, z = -4.76f;
                float c = (x0 + x1) * 0.5f, w = x1 - x0;
                var woodD = M("woodD");
                BoxW(v, "Side_A", new Vector3(x0 + 0.04f, 1.3f, z), new Vector3(0.08f, 2.6f, 0.48f), woodD);
                BoxW(v, "Side_B", new Vector3(x1 - 0.04f, 1.3f, z), new Vector3(0.08f, 2.6f, 0.48f), woodD);
                BoxW(v, "Back", new Vector3(c, 1.3f, -4.99f), new Vector3(w - 0.1f, 2.55f, 0.02f), M("wood"));
                var ys = new[] { 0.06f, 0.6f, 1.12f, 1.64f, 2.16f, 2.6f };
                foreach (var y in ys) BoxW(v, "Shelf", new Vector3(c, y, z), new Vector3(w, 0.05f, 0.48f), woodD);
                string[] bookKeys = { "olive", "maple", "mustard", "sage", "mapleD", "woodM", "oliveD" };
                var rng = new System.Random(7);
                for (int s = 0; s < 5; s++)
                {
                    float x = x0 + 0.1f;
                    while (x < x1 - 0.15f)
                    {
                        float bw = 0.12f + (float)rng.NextDouble() * 0.16f;
                        float bh = 0.3f + (float)rng.NextDouble() * 0.14f;
                        BoxW(v, "Books", new Vector3(x + bw * 0.5f, ys[s] + 0.025f + bh * 0.5f, z + 0.01f),
                            new Vector3(bw - 0.01f, bh, 0.26f), M(bookKeys[rng.Next(bookKeys.Length)]));
                        x += bw + 0.01f;
                    }
                }
                // 꺼내 보는 책(움직이는 부품)
                var pull = BoxW(v, "PullBook", new Vector3(-5.05f, 1.12f + 0.025f + 0.21f, -4.75f), new Vector3(0.075f, 0.42f, 0.28f), M("orange"));
                pull.transform.SetAsLastSibling();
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

            /// <summary>프로토타입 모양을 본뜬 임시 모델. three 로컬 x는 부호를 뒤집어 옮김.</summary>
            bool FurnitureVisual(string id, Transform v)
            {
                switch (id)
                {
                    case "rug":
                        Box(v, "Rug", new Vector3(0f, 0.005f, 0f), new Vector3(3.2f, 0.01f, 2.4f), MHex("rug_border", "#a54f2c"), default, false);
                        Box(v, "RugInner", new Vector3(0f, 0.012f, 0f), new Vector3(2.8f, 0.006f, 2.0f), MHex("rug_olive", "#7c7a44"), default, false);
                        return true;
                    case "rugBed":
                        Box(v, "Rug", new Vector3(0f, 0.005f, 0f), new Vector3(1.0f, 0.01f, 1.9f), MHex("rug_border", "#a54f2c"), default, false);
                        Box(v, "RugInner", new Vector3(0f, 0.012f, 0f), new Vector3(0.8f, 0.006f, 1.7f), MHex("rug_olive", "#7c7a44"), default, false);
                        return true;
                    case "rugRound":
                    case "rugCat":
                    {
                        float d = id == "rugRound" ? 2.7f : 2.0f;
                        Cyl(v, "Rug", new Vector3(0f, 0.005f, 0f), d, 0.01f, MHex("rug_round", "#8e4a2c"), default, false);
                        Cyl(v, "RugInner", new Vector3(0f, 0.012f, 0f), d * 0.75f, 0.006f, MHex("rug_cream", "#e9d6b2"), default, false);
                        Cyl(v, "RugCore", new Vector3(0f, 0.016f, 0f), d * 0.45f, 0.006f, M("olive"), default, false);
                        return true;
                    }
                    case "armchair":
                        Box(v, "Base", new Vector3(0f, 0.26f, 0f), new Vector3(0.95f, 0.36f, 0.9f), M("olive"));
                        Box(v, "Back", new Vector3(0f, 0.62f, -0.36f), new Vector3(0.95f, 0.9f, 0.24f), M("olive"), new Vector3(-6f, 0f, 0f));
                        foreach (var sx in new[] { -1f, 1f })
                        {
                            Box(v, "Arm", new Vector3(0.43f * sx, 0.4f, 0.02f), new Vector3(0.2f, 0.5f, 0.9f), M("olive"));
                            Cyl(v, "ArmRoll", new Vector3(0.43f * sx, 0.64f, 0.02f), 0.2f, 0.9f, M("oliveL"), new Vector3(90f, 0f, 0f));
                        }
                        Box(v, "Cushion", new Vector3(0f, 0.48f, 0.06f), new Vector3(0.66f, 0.14f, 0.66f), M("oliveL"));
                        Box(v, "Blanket", new Vector3(0.57f, 0.48f, 0f), new Vector3(0.04f, 0.42f, 0.5f), M("plaster"));
                        return true;
                    case "sidetable":
                        Cyl(v, "Top", new Vector3(0f, 0.56f, 0f), 0.6f, 0.04f, M("wood"));
                        Cyl(v, "Stem", new Vector3(0f, 0.28f, 0f), 0.09f, 0.54f, M("woodD"));
                        Cyl(v, "Foot", new Vector3(0f, 0.015f, 0f), 0.4f, 0.03f, M("woodD"));
                        return true;
                    case "table":
                        Cyl(v, "Top", new Vector3(0f, 0.77f, 0f), 1.48f, 0.06f, M("wood"));
                        Cyl(v, "Cloth", new Vector3(0f, 0.75f, 0f), 1.6f, 0.12f, MHex("plaid", "#d9c29a"));
                        Cyl(v, "Pedestal", new Vector3(0f, 0.38f, 0f), 0.17f, 0.7f, M("woodD"));
                        Cyl(v, "Foot", new Vector3(0f, 0.04f, 0f), 0.5f, 0.06f, M("woodD"));
                        Cyl(v, "PendantCord", new Vector3(0f, 3.95f, 0f), 0.012f, 1.6f, MHex("cord", "#2e1c12"), default, false);
                        Cyl(v, "PendantShade", new Vector3(0f, 2.95f, 0f), 0.72f, 0.28f, M("olive"));
                        Cyl(v, "PendantCap", new Vector3(0f, 4.75f, 0f), 0.24f, 0.05f, M("woodD"));
                        Sph(v, "PendantBulb", new Vector3(0f, 2.83f, 0f), Vector3.one * 0.14f, Mat("bulb", LayoutMath.Hex("#fff0c4"), emissive: true), false);
                        return true;
                    case "chair1":
                    case "chair2":
                    case "deskchair":
                    {
                        var cush = id == "chair1" ? M("mapleL") : id == "chair2" ? M("oliveL") : M("olive");
                        Box(v, "Seat", new Vector3(0f, 0.45f, 0f), new Vector3(0.5f, 0.06f, 0.48f), M("wood"));
                        foreach (var (lx, lz) in new[] { (-0.21f, -0.19f), (0.21f, -0.19f), (-0.21f, 0.19f), (0.21f, 0.19f) })
                            Cyl(v, "Leg", new Vector3(lx, 0.22f, lz), 0.05f, 0.44f, M("woodD"));
                        foreach (var sx in new[] { -1f, 1f })
                            Cyl(v, "BackPost", new Vector3(0.21f * sx, 0.78f, -0.21f), 0.05f, 0.62f, M("woodD"));
                        Box(v, "BackRail", new Vector3(0f, 1.05f, -0.21f), new Vector3(0.48f, 0.08f, 0.04f), M("wood"));
                        Box(v, "Cushion", new Vector3(0f, 0.5f, 0.02f), new Vector3(0.42f, 0.06f, 0.4f), cush);
                        return true;
                    }
                    case "bed":
                        Box(v, "Base", new Vector3(0f, 0.3f, 0f), new Vector3(2.3f, 0.3f, 1.6f), M("wood"));
                        Box(v, "Headboard", new Vector3(1.09f, 0.85f, 0f), new Vector3(0.12f, 1.3f, 1.7f), M("woodD"));
                        Box(v, "Footboard", new Vector3(-1.13f, 0.56f, 0f), new Vector3(0.1f, 0.72f, 1.7f), M("woodD"));
                        foreach (var z in new[] { -0.85f, 0.85f })
                        {
                            Cyl(v, "HeadPost", new Vector3(1.09f, 0.75f, z), 0.12f, 1.5f, M("woodD"));
                            Cyl(v, "FootPost", new Vector3(-1.13f, 0.46f, z), 0.11f, 0.92f, M("woodD"));
                        }
                        Box(v, "Mattress", new Vector3(-0.03f, 0.57f, 0f), new Vector3(2.1f, 0.24f, 1.46f), M("creamW"));
                        Box(v, "Quilt", new Vector3(-0.35f, 0.7f, 0f), new Vector3(1.4f, 0.04f, 1.5f), M("maple"));
                        Sph(v, "Pillow_A", new Vector3(0.7f, 0.78f, -0.32f), new Vector3(0.6f, 0.27f, 0.9f), M("creamW"));
                        Sph(v, "Pillow_B", new Vector3(0.65f, 0.8f, 0.36f), new Vector3(0.56f, 0.25f, 0.84f), M("oliveL"));
                        return true;
                    case "night":
                        Box(v, "Body", new Vector3(0f, 0.29f, 0f), new Vector3(0.55f, 0.58f, 0.5f), M("woodM"));
                        Box(v, "Drawer", new Vector3(0f, 0.4f, 0.255f), new Vector3(0.48f, 0.2f, 0.03f), M("woodL"));
                        Cyl(v, "LampBase", new Vector3(0.07f, 0.66f, 0.1f), 0.17f, 0.16f, M("mustard"));
                        Cyl(v, "LampShade", new Vector3(0.07f, 0.85f, 0.1f), 0.3f, 0.18f, M("plaster"));
                        return true;
                    case "logs":
                        Cyl(v, "Basket", new Vector3(0f, 0.17f, 0f), 0.66f, 0.34f, MHex("basket", "#a77a48"));
                        for (int i = 0; i < 5; i++)
                            Cyl(v, "Log", new Vector3(-(i - 2) * 0.1f, 0.36f + (i % 2) * 0.06f, 0f), 0.15f, 0.62f, M("woodM"), new Vector3(90f, 0f, 0f));
                        return true;
                    case "plant":
                        Cyl(v, "Pot", new Vector3(0f, 0.25f, 0f), 0.56f, 0.5f, M("terra"));
                        Sph(v, "Foliage", new Vector3(-0.05f, 1.45f, -0.05f), new Vector3(1.55f, 1.6f, 1.4f), M("olive"));
                        Sph(v, "Foliage2", new Vector3(0.25f, 1.05f, 0.2f), new Vector3(0.9f, 0.8f, 0.9f), M("oliveD"));
                        return true;
                    case "plant2":
                        Cyl(v, "Pot", new Vector3(0f, 0.18f, 0f), 0.46f, 0.36f, M("terra"));
                        Sph(v, "Foliage", new Vector3(0f, 0.7f, 0f), new Vector3(0.75f, 0.65f, 0.75f), M("olive"));
                        return true;
                    case "catbed":
                        Cyl(v, "Basket", new Vector3(0f, 0.1f, 0f), 1.0f, 0.2f, MHex("basket", "#a77a48"));
                        Cyl(v, "Cushion", new Vector3(0f, 0.19f, 0f), 0.82f, 0.06f, M("plaster"));
                        Sph(v, "Toy", new Vector3(-0.9f, 0.12f, 0.3f), Vector3.one * 0.24f, M("mapleL"));
                        Cyl(v, "Bowl", new Vector3(-0.45f, 0.035f, 0.75f), 0.3f, 0.07f, MHex("bowl", "#e39d95"));
                        return true;
                    case "crate":
                        Box(v, "Crate", new Vector3(0f, 0.21f, 0f), new Vector3(0.6f, 0.42f, 0.5f), M("woodM"));
                        for (int i = 0; i < 3; i++)
                            Box(v, "Slat", new Vector3(0f, 0.08f + i * 0.14f, 0f), new Vector3(0.62f, 0.02f, 0.52f), M("woodD"));
                        return true;
                    case "cushion1":
                        Box(v, "Cushion", new Vector3(0f, 0.08f, 0f), new Vector3(0.7f, 0.16f, 0.7f), M("mustard"));
                        return true;
                    case "cushion2":
                        Box(v, "Cushion", new Vector3(0f, 0.07f, 0f), new Vector3(0.6f, 0.14f, 0.6f), M("oliveL"));
                        return true;
                    case "easel":
                        foreach (var sx in new[] { -1f, 1f })
                            Box(v, "Leg", new Vector3(0.32f * sx, 0.85f, 0f), new Vector3(0.05f, 1.75f, 0.05f), M("woodL"), new Vector3(-4.6f, 0f, 9.2f * sx));
                        Box(v, "BackLeg", new Vector3(0f, 0.8f, -0.42f), new Vector3(0.05f, 1.6f, 0.05f), M("woodL"), new Vector3(17f, 0f, 0f));
                        Box(v, "Ledge", new Vector3(0f, 0.78f, 0.06f), new Vector3(0.78f, 0.05f, 0.14f), M("woodL"));
                        Box(v, "TopBar", new Vector3(0f, 1.62f, 0.02f), new Vector3(0.8f, 0.05f, 0.05f), M("woodL"));
                        Box(v, "Board", new Vector3(0f, 1.12f, 0.06f), new Vector3(0.74f, 0.6f, 0.04f), M("creamW"), new Vector3(-4.6f, 0f, 0f));
                        // 그림이 들어가는 캔버스 쿼드(항상 별도 유지). Quad 앞면이 -Z라 180° 돌려 +Z를 보게 함
                        Part(v, PrimitiveType.Quad, "CanvasQuad", new Vector3(0f, 1.12f, 0.085f), new Vector3(0.66f, 0.52f, 1f),
                            Mat("canvas", LayoutMath.Hex("#f6ecd8"), smooth: 0.05f), new Vector3(-4.6f, 180f, 0f), false);
                        return true;
                    case "stool":
                        Cyl(v, "Seat", new Vector3(0f, 0.5f, 0f), 0.4f, 0.05f, M("woodM"));
                        for (int i = 0; i < 3; i++)
                        {
                            float a = i * 2.1f;
                            Cyl(v, "Leg", new Vector3(-Mathf.Sin(a) * 0.14f, 0.25f, Mathf.Cos(a) * 0.14f), 0.045f, 0.5f, M("woodD"));
                        }
                        Cyl(v, "Palette", new Vector3(0f, 0.535f, 0f), 0.3f, 0.012f, M("creamW"));
                        return true;
                    case "lamp":
                        Cyl(v, "Base", new Vector3(0f, 0.02f, 0f), 0.34f, 0.04f, M("woodD"));
                        Cyl(v, "Pole", new Vector3(0f, 0.87f, 0f), 0.036f, 1.7f, M("brass"));
                        Cyl(v, "Shade", new Vector3(0f, 1.82f, 0f), 0.44f, 0.3f, M("plaster"));
                        Sph(v, "Bulb", new Vector3(0f, 1.76f, 0f), Vector3.one * 0.12f, Mat("bulb", LayoutMath.Hex("#fff0c4"), emissive: true), false);
                        return true;
                    case "trunk":
                        Box(v, "Body", new Vector3(0f, 0.27f, 0f), new Vector3(1.0f, 0.5f, 0.55f), M("woodM"));
                        foreach (var x in new[] { -0.45f, 0.45f })
                            Box(v, "Band", new Vector3(x, 0.27f, 0f), new Vector3(0.05f, 0.52f, 0.57f), M("woodD"));
                        Box(v, "Lid", new Vector3(0f, 0.55f, 0f), new Vector3(1.04f, 0.08f, 0.6f), M("wood"));
                        Box(v, "Blanket", new Vector3(0.05f, 0.65f, 0f), new Vector3(0.7f, 0.12f, 0.5f), M("plaster"), new Vector3(0f, -11f, 0f));
                        return true;
                }
                return false;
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
                    Cyl(vis, "Bowl", new Vector3(0f, 0.025f, 0f), 0.26f, 0.05f, M("creamW"));
                    for (int i = 0; i < 3; i++)
                        Sph(vis, food.type, new Vector3(-0.05f + i * 0.05f, 0.08f, (i % 2) * 0.04f - 0.02f), new Vector3(0.09f, 0.07f, 0.09f), col);
                }

                string[] mugCols = { "creamW", "mapleL", "woodD" };
                for (int i = 0; i < p.mugs.Count; i++)
                {
                    var mug = p.mugs[i];
                    var a = Prop(PropAnchor.Kind.Mug, mug.name, mug.unity, mug.furnitureId ?? "desk");
                    var vis = Group(a.transform, "Visual");
                    Cyl(vis, "Mug", new Vector3(0f, 0.06f, 0f), 0.12f, 0.12f, M(mugCols[i % mugCols.Length]));
                    Cyl(vis, "Liquid", new Vector3(0f, 0.105f, 0f), 0.1f, 0.01f, MHex("tea", "#8a4c2a"), default, false);
                    mugAnchors[mug] = a;
                }

                diaryAnchor = Prop(PropAnchor.Kind.DiaryBook, null, p.diaryBookUnity, "desk");
                {
                    var vis = Group(diaryAnchor.transform, "Visual");
                    Box(vis, "Book", new Vector3(0f, 0.035f, 0f), new Vector3(0.42f, 0.07f, 0.32f), M("mapleD"));
                    var cover = new GameObject("Cover").transform; // 책등 피벗
                    cover.SetParent(vis, false);
                    cover.localPosition = new Vector3(-0.21f, 0.07f, 0f);
                    Box(cover, "Panel", new Vector3(0.21f, 0.005f, 0f), new Vector3(0.42f, 0.01f, 0.32f), M("maple"));
                }

                var kettle = Prop(PropAnchor.Kind.Kettle, null, p.kettleUnity, "kitchen_counter");
                {
                    var vis = Group(kettle.transform, "Visual");
                    Sph(vis, "Body", new Vector3(0f, 0.13f, 0f), new Vector3(0.28f, 0.24f, 0.28f), MHex("copper", "#b8643e"));
                    Cyl(vis, "Spout", new Vector3(0.17f, 0.18f, 0f), 0.04f, 0.16f, MHex("copper", "#b8643e"), new Vector3(0f, 0f, -55f));
                    Point("SteamPoint", kettle.transform.position + new Vector3(0.24f, 0.25f, 0f), vis);
                }

                jarAnchor = Prop(PropAnchor.Kind.TreatJar, null, p.treatJarUnity, "crate");
                {
                    var vis = Group(jarAnchor.transform, "Visual");
                    Cyl(vis, "Jar", new Vector3(0f, 0.12f, 0f), 0.24f, 0.24f, MHex("jar", "#e9d6b2"));
                    var lid = new GameObject("Lid").transform;
                    lid.SetParent(vis, false);
                    lid.localPosition = new Vector3(0f, 0.24f, 0f);
                    Cyl(lid, "Lid", new Vector3(0f, 0.025f, 0f), 0.26f, 0.05f, M("maple"));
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
