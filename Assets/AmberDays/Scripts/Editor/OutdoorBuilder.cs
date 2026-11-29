using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace AmberDays.EditorTools
{
    /// <summary>
    /// 바깥 정원 섬. 프로토타입(reference/index.html "Outside garden plot", "Outside grass", 나무·호박·버섯)을
    /// 그대로 옮김. three 좌표는 x 부호를 뒤집어 사용. 메시는 Art/Placeholders/Generated에 에셋으로 저장.
    /// </summary>
    public class OutdoorBuilder
    {
        public const string MeshDir = "Assets/AmberDays/Art/Placeholders/Generated";

        static Vector2 OC => World.IslandShape.Center;
        static readonly string[] Dried = { "#a8552f", "#c0703f", "#8e4a2c", "#d08a4a", "#8a7a3e", "#b9653a" };
        static readonly string[] GrassCols = { "#b9a95e", "#a59a50", "#c9b86a", "#8f8a48", "#c98a3a" };

        readonly SceneLayout L;
        readonly Func<string, Color, Material> mat;
        readonly System.Random rng = new System.Random(7);
        readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
        Transform root;
        float GY;

        public OutdoorBuilder(SceneLayout layout, Func<string, Color, Material> materialFactory)
        {
            L = layout;
            mat = materialFactory;
        }

        float R(float a = 0f, float b = 1f) => a + (float)rng.NextDouble() * (b - a);
        Material Hex(string hex) => mat("o_" + hex.TrimStart('#'), LayoutMath.Hex(hex));
        Material Pal(string key) => mat(key, L.PaletteColor(key, Color.magenta));
        Material PalIdx(string key, int i) => mat($"{key}_{i}", L.PaletteColor(key, i, Color.magenta));

        static float Rg(float a) => World.IslandShape.Radius(a);
        static Vector3 OnIsland(float a, float r, float y) => World.IslandShape.Point(a, r, y);
        static bool InRoom(float x, float z, float m = 0f) => x > -6.35f - m && x < 6.35f + m && z > -5.35f - m && z < 5.35f + m;
        static bool InsideIsland(float x, float z, float margin) => World.IslandShape.Inside(x, z, margin);

        static float Hash(float x, float y, float z)
        {
            float s = Mathf.Sin(x * 127.1f + y * 311.7f + z * 74.7f) * 43758.5453f;
            return s - Mathf.Floor(s);
        }

        public void Build(Transform parent)
        {
            root = parent;
            GY = L.outdoor.groundY;
            BuildIsland();
            BuildRimStones();
            foreach (var t in L.outdoor.trees) BuildTree(t);
            BuildProps();
            BuildGrass();
            BuildFallenLeaves();
        }

        // ------------------------------------------------------------ island

        void BuildIsland()
        {
            const int seg = 110, rings = 16;
            // 윗면(잔디)
            var mb = new MeshBuilder();
            var center = mb.Vert(new Vector3(OC.x, GY, OC.y), Vector3.up);
            var prev = new int[seg + 1];
            for (int r = 1; r <= rings; r++)
            {
                var cur = new int[seg + 1];
                for (int s = 0; s <= seg; s++)
                {
                    float a = s / (float)seg * Mathf.PI * 2f;
                    cur[s] = mb.Vert(OnIsland(a, Rg(a) * r / rings, GY), Vector3.up);
                }
                for (int s = 0; s < seg; s++)
                {
                    // 위에서 보면 각도 증가 = 시계 방향 → Unity 앞면이 위를 향함
                    if (r == 1) mb.Tri(center, cur[s], cur[s + 1]);
                    else { mb.Tri(prev[s], cur[s], cur[s + 1]); mb.Tri(prev[s], cur[s + 1], prev[s + 1]); }
                }
                prev = cur;
            }
            Place("IslandTop", mb, Pal("grassA"), castShadow: false);

            // 테두리 잔디 띠와 아래로 좁아지는 흙층(프로토타입 blob 3단)
            Place("IslandRim", Blob(GY - 0.3f, GY, 1f, 1f, seg, 0f), Pal("grassB"));
            Place("IslandSoil", Blob(GY - 1.6f, GY - 0.3f, 0.9f, 0.99f, seg, 0.06f), Hex("#8a5638"));
            var bottom = Blob(GY - 3.2f, GY - 1.6f, 0.3f, 0.9f, 64, 0.15f, capBottom: true);
            Place("IslandRoot", bottom, Hex("#5a3626"));
        }

        MeshBuilder Blob(float y0, float y1, float s0, float s1, int seg, float jit, bool capBottom = false)
        {
            var mb = new MeshBuilder();
            var lo = new Vector3[seg];
            var hi = new Vector3[seg];
            for (int s = 0; s < seg; s++)
            {
                float a = s / (float)seg * Mathf.PI * 2f;
                float n0 = 1f + (Hash(Mathf.Round(a * 30f), Mathf.Round(y0 * 7f), 3f) - 0.5f) * jit;
                float n1 = 1f + (Hash(Mathf.Round(a * 30f), Mathf.Round(y1 * 7f), 3f) - 0.5f) * jit;
                lo[s] = OnIsland(a, Rg(a) * s0 * n0, y0);
                hi[s] = OnIsland(a, Rg(a) * s1 * n1, y1);
            }
            for (int s = 0; s < seg; s++)
            {
                int n = (s + 1) % seg;
                mb.FlatQuad(lo[s], lo[n], hi[n], hi[s]);
            }
            if (capBottom)
            {
                var c = new Vector3(OC.x, y0 - 0.4f, OC.y);
                for (int s = 0; s < seg; s++) mb.FlatTri(c, lo[(s + 1) % seg], lo[s]);
            }
            return mb;
        }

        void BuildRimStones()
        {
            var g = Group("RimStones");
            for (int i = 0; i < 26; i++)
            {
                float a = i / 26f * Mathf.PI * 2f + R(-0.1f, 0.1f);
                float r = Rg(a) - R(0.2f, 0.7f);
                float size = R(0.18f, 0.4f) * 2f;
                var go = Instance(g, "Stone", Ico(0), OnIsland(a, r, GY + 0.02f), new Vector3(size, size * 0.6f, size),
                    Quaternion.Euler(R(0, 170), R(0, 170), 0), i % 3 != 0 ? Pal("stone") : Pal("stoneD"));
            }
        }

        // ------------------------------------------------------------ trees

        void BuildTree(TreeData t)
        {
            bool ginkgo = t.type == "ginkgo";
            var pos = LayoutMath.V3(t.world);
            var tr = Group("Tree_" + t.type);
            tr.position = new Vector3(pos.x, GY, pos.z);
            // three 회전 hash(three x, z, 1)*6.28 → Unity는 x·회전 부호 반전
            tr.rotation = Quaternion.Euler(0f, -Hash(-pos.x, pos.z, 1f) * 360f, 0f);
            tr.localScale = Vector3.one * t.scale;

            float tall = ginkgo ? 2.6f : 2.1f;
            var trunk = Pal("trunk");
            Local(tr, "Trunk", Frustum(ginkgo ? 0.1f / 0.23f : 0.13f / 0.23f, 8), new Vector3(0f, tall * 0.5f, 0f), new Vector3(0.46f, tall, 0.46f), Quaternion.identity, trunk);
            Local(tr, "Branch", Frustum(0.05f / 0.09f, 6), new Vector3(-0.32f, tall - 0.05f, 0f), new Vector3(0.18f, 1.0f, 0.18f), Quaternion.Euler(0f, 0f, 0.75f * Mathf.Rad2Deg), trunk);
            Local(tr, "Branch", Frustum(0.045f / 0.08f, 6), new Vector3(0.27f, tall, 0.08f), new Vector3(0.16f, 0.9f, 0.16f), Quaternion.Euler(0.2f * Mathf.Rad2Deg, 0f, -0.8f * Mathf.Rad2Deg), trunk);

            // 잎 덩어리: 프로토타입 [x, y, z, r] (three 로컬 x 반전)
            float[][] blobs = ginkgo
                ? new[] { new[] { 0f, 2.6f, 0f, 1.05f }, new[] { 0f, 3.4f, 0f, 0.85f }, new[] { 0f, 4.0f, 0f, 0.55f }, new[] { 0.62f, 2.35f, 0.3f, 0.62f }, new[] { -0.58f, 2.45f, -0.35f, 0.6f }, new[] { 0.12f, 2.2f, -0.62f, 0.56f } }
                : new[] { new[] { 0f, 3.0f, 0f, 1.25f }, new[] { 0.85f, 2.65f, 0.3f, 0.86f }, new[] { -0.8f, 2.7f, -0.2f, 0.9f }, new[] { 0.2f, 3.7f, -0.1f, 0.85f }, new[] { -0.3f, 2.5f, 0.8f, 0.75f }, new[] { 0.45f, 2.6f, -0.82f, 0.8f }, new[] { -0.5f, 3.4f, 0.45f, 0.7f } };
            for (int i = 0; i < blobs.Length; i++)
            {
                var b = blobs[i];
                var m = ginkgo ? PalIdx("ginkgo", i % 3) : PalIdx("mapleT", i % 4);
                float d = b[3] * 2f;
                Local(tr, "Leaves", Ico(1), new Vector3(-b[0], b[1], b[2]), new Vector3(d, d * (ginkgo ? 0.9f : 0.86f), d),
                    Quaternion.Euler(R(0, 170), R(0, 170), 0f), m);
            }
            PushOutOfWalls(tr, pos, blobs, t.scale);
        }

        /// <summary>
        /// 잎 덩어리가 벽 높이 아래에서 벽을 뚫고 방 안으로 들어오면 나무를 벽 바깥쪽으로 밀어냄.
        /// 프로토타입 위치(7.1, 4.85) 단풍나무는 옆 벽에 너무 붙어 침대 옆 벽 안쪽으로 잎이 보였음.
        /// </summary>
        void PushOutOfWalls(Transform tr, Vector3 pos, float[][] blobs, float scale)
        {
            var fl = L.room.floorUnity;
            float outerX = fl.xMax + L.room.wallThickness + 0.05f;
            float outerZ = fl.zMin - L.room.wallThickness - 0.05f;
            float top = L.room.wallHeight + 0.25f;
            float dx = 0f, dz = 0f;
            foreach (var b in blobs)
            {
                var c = tr.TransformPoint(new Vector3(-b[0], b[1], b[2]));
                float r = b[3] * scale;
                if (c.y - r * 0.9f > top) continue; // 벽 위로 걸치는 잎은 그대로
                if (pos.x > fl.xMax && c.z + r > fl.zMin && c.z - r < fl.zMax)
                    dx = Mathf.Max(dx, outerX - (c.x - r));
                if (pos.z < fl.zMin && c.x + r > fl.xMin && c.x - r < fl.xMax)
                    dz = Mathf.Max(dz, (c.z + r) - outerZ);
            }
            if (dx > 0f || dz > 0f) tr.position += new Vector3(dx, 0f, -dz);
        }

        // ------------------------------------------------------------ props

        void BuildProps()
        {
            var g = Group("GardenProps");
            // 호박: three (x, z, s, color)
            foreach (var (x, z, s, c) in new[] { (7.4f, 4.8f, 1.6f, "#e8822e"), (6.9f, 6.2f, 1.0f, "#d96f25"), (-7.4f, 6.0f, 1.3f, "#e8822e"), (-2.0f, 7.2f, 0.9f, "#e8822e"), (8.0f, -1.0f, 0.9f, "#e8822e") })
                Pumpkin(g, new Vector3(-x, GY, z), s, c);
            // 버섯
            foreach (var (x, z, s) in new[] { (7.8f, 2.6f, 1.2f), (8.2f, 3.1f, 0.8f), (7.4f, 2.2f, 0.6f), (-7.6f, 4.3f, 1f), (-7.1f, 4.7f, 0.7f), (2.4f, 7.4f, 0.8f), (-5.5f, 7.3f, 1.1f) })
                Mushroom(g, new Vector3(-x, GY, z), s);
            // 디딤돌
            for (int i = 0; i < 9; i++)
            {
                var p = new Vector3(-(-4.6f + i * 1.05f + R(-0.15f, 0.15f)), GY + 0.02f, 6.6f + Mathf.Sin(i * 0.7f) * 0.5f);
                Instance(g, "SteppingStone", Ico(0), p, new Vector3(0.78f, 0.12f, 0.6f), Quaternion.Euler(0f, R(0, 170), 0f), Hex(i % 2 == 1 ? "#d8b48c" : "#c78a5e"));
            }
            // 바닥에 뭉친 마른 잎
            var clusters = new Dictionary<string, MeshBuilder>();
            for (int i = 0; i < 40; i++)
            {
                float a = R(0, Mathf.PI * 2f), r = Rg(a) * R(0.55f, 0.95f);
                var p = OnIsland(a, r, GY + 0.04f);
                if (InRoom(p.x, p.z)) continue;
                float d = R(0.12f, 0.22f) * 2f;
                var key = Dried[i % Dried.Length];
                if (!clusters.TryGetValue(key, out var mb)) clusters[key] = mb = new MeshBuilder();
                mb.Append(Ico(0), Matrix4x4.TRS(p, Quaternion.Euler(R(0, 170), R(0, 170), 0f), new Vector3(d, d * 0.35f, d)));
            }
            foreach (var kv in clusters) Place("LeafClusters_" + kv.Key.TrimStart('#'), kv.Value, Hex(kv.Key), g);

            // 실내 바닥 호박 3개 (프로토타입 static bits)
            var room = GameObject.Find(SceneLayoutImporter.RootName)?.transform.Find("Room");
            if (room != null)
            {
                var deco = new GameObject("FloorPumpkins").transform;
                deco.SetParent(room, false);
                Pumpkin(deco, new Vector3(4.6f, 0f, -0.5f), 0.7f, "#e8822e");
                Pumpkin(deco, new Vector3(4.25f, 0f, -0.15f), 0.45f, "#d96f25");
                Pumpkin(deco, new Vector3(-1.9f, 0f, -4.1f), 0.5f, "#e8822e");
            }
        }

        void Pumpkin(Transform parent, Vector3 pos, float s, string col)
        {
            var mb = new MeshBuilder();
            float yaw = R(0, 360);
            var basis = Matrix4x4.TRS(pos, Quaternion.Euler(0f, yaw, 0f), Vector3.one * s);
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.PI * 2f;
                mb.Append(Ico(1), basis * Matrix4x4.TRS(new Vector3(Mathf.Sin(a) * 0.12f, 0.2f, Mathf.Cos(a) * 0.12f),
                    Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f), new Vector3(0.34f, 0.34f * 0.85f, 0.27f)));
            }
            mb.Append(Ico(1), basis * Matrix4x4.TRS(new Vector3(0f, 0.2f, 0f), Quaternion.identity, new Vector3(0.32f, 0.29f, 0.32f)));
            Place("Pumpkin", mb, Hex(col), parent);
            var stem = new MeshBuilder();
            stem.Append(Frustum(0.03f / 0.045f, 6), basis * Matrix4x4.TRS(new Vector3(0f, 0.42f, 0f), Quaternion.Euler(14f, 0f, -6f), new Vector3(0.09f, 0.16f, 0.09f)));
            Place("PumpkinStem", stem, Hex("#6b6a2a"), parent);
        }

        void Mushroom(Transform parent, Vector3 pos, float s)
        {
            var t = new GameObject("Mushroom").transform;
            t.SetParent(parent, false);
            t.position = pos;
            t.rotation = Quaternion.Euler(0f, 0f, R(-8.6f, 8.6f));
            t.localScale = Vector3.one * s;
            Local(t, "Stem", Frustum(0.06f / 0.09f, 10), new Vector3(0f, 0.25f, 0f), new Vector3(0.18f, 0.5f, 0.18f), Quaternion.identity, Hex("#f0e2c8"));
            Local(t, "Cap", Dome(), new Vector3(0f, 0.47f, 0f), new Vector3(0.44f, 0.33f, 0.44f), Quaternion.identity, Hex("#8e4a2c"));
        }

        // ------------------------------------------------------------ grass & leaves

        void BuildGrass()
        {
            var g = Group("Grass");
            var byColor = new MeshBuilder[GrassCols.Length];
            for (int i = 0; i < byColor.Length; i++) byColor[i] = new MeshBuilder();
            var blade = GrassBlade();
            int n = 0, tries = 0;
            while (n < 1500 && tries < 30000)
            {
                tries++;
                float a = R(0, Mathf.PI * 2f), r = Mathf.Sqrt(R()) * (Rg(a) - 0.4f);
                var p = OnIsland(a, r, GY);
                if (p.x > -6.6f && p.x < 6.6f && p.z > -5.6f && p.z < 5.6f) continue;
                for (int k = 0; k < 3 && n < 1500; k++, n++)
                {
                    var bp = p + new Vector3(R(-0.12f, 0.12f), 0f, R(-0.12f, 0.12f));
                    var m = Matrix4x4.TRS(bp, Quaternion.Euler(R(-14f, 14f), R(0, 360), R(-14f, 14f)), Vector3.one * R(0.6f, 1.35f));
                    byColor[rng.Next(byColor.Length)].Append(blade, m);
                }
            }
            for (int i = 0; i < byColor.Length; i++) Place("Grass_" + i, byColor[i], Hex(GrassCols[i]), g, castShadow: false);
        }

        void BuildFallenLeaves()
        {
            var g = Group("FallenLeaves");
            var trees = L.outdoor.trees;
            for (int k = 0; k < 2; k++)
            {
                string key = k == 0 ? "mapleT" : "ginkgo";
                int ncol = k == 0 ? 4 : 3;
                var shape = k == 0 ? MapleLeaf() : GinkgoLeaf();
                var byColor = new MeshBuilder[ncol];
                for (int i = 0; i < ncol; i++) byColor[i] = new MeshBuilder();
                int n = 0, tries = 0;
                while (n < 300 && tries < 20000)
                {
                    tries++;
                    var t = trees[rng.Next(trees.Count)];
                    var tp = LayoutMath.V3(t.world);
                    float a = R(0, Mathf.PI * 2f), r = Mathf.Sqrt(R()) * 3.2f * t.scale;
                    float x = tp.x + Mathf.Sin(a) * r, z = tp.z + Mathf.Cos(a) * r;
                    if (x > -6.5f && x < 6.5f && z > -5.5f && z < 5.5f) continue;
                    if (!InsideIsland(x, z, 0.3f)) continue;
                    var m = Matrix4x4.TRS(new Vector3(x, GY + 0.012f + R(0f, 0.02f), z),
                        Quaternion.Euler(R(-8.6f, 8.6f), R(0, 360), R(-8.6f, 8.6f)), Vector3.one * R(0.14f, 0.22f));
                    byColor[n % ncol].Append(shape, m);
                    n++;
                }
                for (int i = 0; i < ncol; i++) Place($"Leaves_{key}_{i}", byColor[i], PalIdx(key, i), g, castShadow: false);
            }
        }

        // ------------------------------------------------------------ mesh primitives (에셋으로 저장)

        Mesh Asset(string name, Func<MeshBuilder> make)
        {
            if (meshes.TryGetValue(name, out var cached)) return cached;
            var m = make().ToMesh(name);
            meshes[name] = SaveMesh(m, name);
            return meshes[name];
        }

        static Mesh SaveMesh(Mesh m, string name)
        {
            if (!AssetDatabase.IsValidFolder(MeshDir))
            {
                Directory.CreateDirectory(MeshDir);
                AssetDatabase.Refresh();
            }
            var path = $"{MeshDir}/{name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null)
            {
                EditorUtility.CopySerialized(m, existing);
                Object.DestroyImmediate(m);
                EditorUtility.SetDirty(existing);
                return existing;
            }
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        Mesh Ico(int detail) => Asset("Ico" + detail, () => MeshBuilder.Icosphere(0.5f, detail, flat: true));
        Mesh Dome() => Asset("Dome", () =>
        {
            var mb = MeshBuilder.Icosphere(0.5f, 2, flat: true, clampBelowZero: true);
            return mb;
        });
        Mesh Frustum(float topRatio, int sides) =>
            Asset($"Frustum_{sides}_{Mathf.RoundToInt(topRatio * 100)}", () => MeshBuilder.Frustum(0.5f, 0.5f * topRatio, 1f, sides));
        Mesh GrassBlade() => Asset("GrassBlade", () => MeshBuilder.Frustum(0.045f, 0f, 0.34f, 3, baseAtZero: true));
        Mesh MapleLeaf() => Asset("LeafMaple", () =>
        {
            var pts = new List<Vector2>();
            for (int i = 0; i < 10; i++)
            {
                float a = Mathf.PI / 2f + i / 10f * Mathf.PI * 2f, r = i % 2 == 1 ? 0.22f : 0.5f;
                pts.Add(new Vector2(-Mathf.Cos(a) * r, Mathf.Sin(a) * r));
            }
            return MeshBuilder.FlatPolygon(pts);
        });
        Mesh GinkgoLeaf() => Asset("LeafGinkgo", () =>
        {
            // 부채꼴 은행잎: 꼭지(아래) → 넓게 퍼지는 윗부분
            var pts = new List<Vector2> { new Vector2(0f, -0.5f), new Vector2(0.04f, -0.1f) };
            for (int i = 0; i <= 8; i++)
            {
                float a = Mathf.Lerp(-0.25f, 1.3f, i / 8f);
                pts.Add(new Vector2(Mathf.Cos(a) * 0.48f, 0.05f + Mathf.Sin(a) * 0.38f));
            }
            pts.Add(new Vector2(0f, 0.3f));
            for (int i = 8; i >= 0; i--)
            {
                float a = Mathf.Lerp(-0.25f, 1.3f, i / 8f);
                pts.Add(new Vector2(-Mathf.Cos(a) * 0.48f, 0.05f + Mathf.Sin(a) * 0.38f));
            }
            pts.Add(new Vector2(-0.04f, -0.1f));
            return MeshBuilder.FlatPolygon(pts);
        });

        // ------------------------------------------------------------ scene helpers

        Transform Group(string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(root, false);
            return t;
        }

        int placeCount;

        GameObject Place(string name, MeshBuilder mb, Material m, Transform parent = null, bool castShadow = true)
        {
            var mesh = SaveMesh(mb.ToMesh(name), $"Outdoor_{placeCount++:000}_{name}");
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent ?? root, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = castShadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        static GameObject Instance(Transform parent, string name, Mesh mesh, Vector3 worldPos, Vector3 scale, Quaternion rot, Material m)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(worldPos, rot);
            go.transform.localScale = scale;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = m;
            return go;
        }

        static GameObject Local(Transform parent, string name, Mesh mesh, Vector3 localPos, Vector3 scale, Quaternion rot, Material m)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = m;
            return go;
        }
    }

    /// <summary>간단한 메시 빌더(플랫 셰이딩 로우폴리용).</summary>
    public class MeshBuilder
    {
        readonly List<Vector3> v = new List<Vector3>();
        readonly List<Vector3> n = new List<Vector3>();
        readonly List<int> t = new List<int>();

        public int Vert(Vector3 p, Vector3 normal) { v.Add(p); n.Add(normal); return v.Count - 1; }
        public void Tri(int a, int b, int c) { t.Add(a); t.Add(b); t.Add(c); }

        /// <summary>시계 방향(Unity 앞면) 삼각형, 면 법선.</summary>
        public void FlatTri(Vector3 a, Vector3 b, Vector3 c)
        {
            var nn = Vector3.Cross(b - a, c - a).normalized;
            Tri(Vert(a, nn), Vert(b, nn), Vert(c, nn));
        }

        /// <summary>a→b→c→d 사각형(바깥에서 봤을 때 시계 방향).</summary>
        public void FlatQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            FlatTri(a, b, c);
            FlatTri(a, c, d);
        }

        public void Append(Mesh mesh, Matrix4x4 m)
        {
            var mv = mesh.vertices;
            var mn = mesh.normals;
            var mt = mesh.triangles;
            int baseIdx = v.Count;
            var nm = m.inverse.transpose;
            for (int i = 0; i < mv.Length; i++)
            {
                v.Add(m.MultiplyPoint3x4(mv[i]));
                n.Add(nm.MultiplyVector(mn[i]).normalized);
            }
            foreach (var i in mt) t.Add(baseIdx + i);
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };
            if (v.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        public static MeshBuilder Icosphere(float radius, int detail, bool flat, bool clampBelowZero = false)
        {
            float p = (1f + Mathf.Sqrt(5f)) / 2f;
            var verts = new List<Vector3>
            {
                new Vector3(-1, p, 0), new Vector3(1, p, 0), new Vector3(-1, -p, 0), new Vector3(1, -p, 0),
                new Vector3(0, -1, p), new Vector3(0, 1, p), new Vector3(0, -1, -p), new Vector3(0, 1, -p),
                new Vector3(p, 0, -1), new Vector3(p, 0, 1), new Vector3(-p, 0, -1), new Vector3(-p, 0, 1),
            };
            var faces = new List<int[]>
            {
                new[] {0, 11, 5}, new[] {0, 5, 1}, new[] {0, 1, 7}, new[] {0, 7, 10}, new[] {0, 10, 11},
                new[] {1, 5, 9}, new[] {5, 11, 4}, new[] {11, 10, 2}, new[] {10, 7, 6}, new[] {7, 1, 8},
                new[] {3, 9, 4}, new[] {3, 4, 2}, new[] {3, 2, 6}, new[] {3, 6, 8}, new[] {3, 8, 9},
                new[] {4, 9, 5}, new[] {2, 4, 11}, new[] {6, 2, 10}, new[] {8, 6, 7}, new[] {9, 8, 1},
            };
            for (int d = 0; d < detail; d++)
            {
                var cache = new Dictionary<long, int>();
                int Mid(int a, int b)
                {
                    long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    if (cache.TryGetValue(key, out var idx)) return idx;
                    verts.Add((verts[a] + verts[b]) * 0.5f);
                    cache[key] = verts.Count - 1;
                    return verts.Count - 1;
                }
                var next = new List<int[]>();
                foreach (var f in faces)
                {
                    int a = Mid(f[0], f[1]), b = Mid(f[1], f[2]), c = Mid(f[2], f[0]);
                    next.Add(new[] { f[0], a, c }); next.Add(new[] { f[1], b, a }); next.Add(new[] { f[2], c, b }); next.Add(new[] { a, b, c });
                }
                faces = next;
            }
            var mb = new MeshBuilder();
            Vector3 P(int i)
            {
                var q = verts[i].normalized * radius;
                if (clampBelowZero && q.y < 0f) q.y = 0f;
                return q;
            }
            foreach (var f in faces)
            {
                // 면 법선 cross(b-a, c-a)가 바깥을 향하도록 순서를 맞춤(= Unity 앞면)
                var a = P(f[0]); var b = P(f[1]); var c = P(f[2]);
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), verts[f[0]] + verts[f[1]] + verts[f[2]]) < 0f) { var tmp = b; b = c; c = tmp; }
                if (flat) mb.FlatTri(a, b, c);
                else mb.Tri(mb.Vert(a, a.normalized), mb.Vert(b, b.normalized), mb.Vert(c, c.normalized));
            }
            return mb;
        }

        /// <summary>원뿔대(바닥 반지름 r0, 윗면 r1, 높이 h). 기본은 가운데가 원점, baseAtZero면 바닥이 원점.</summary>
        public static MeshBuilder Frustum(float r0, float r1, float h, int sides, bool baseAtZero = false)
        {
            var mb = new MeshBuilder();
            float y0 = baseAtZero ? 0f : -h * 0.5f, y1 = y0 + h;
            for (int s = 0; s < sides; s++)
            {
                float a0 = s / (float)sides * Mathf.PI * 2f, a1 = (s + 1) / (float)sides * Mathf.PI * 2f;
                var b0 = new Vector3(Mathf.Cos(a0) * r0, y0, Mathf.Sin(a0) * r0);
                var b1 = new Vector3(Mathf.Cos(a1) * r0, y0, Mathf.Sin(a1) * r0);
                var t0 = new Vector3(Mathf.Cos(a0) * r1, y1, Mathf.Sin(a0) * r1);
                var t1 = new Vector3(Mathf.Cos(a1) * r1, y1, Mathf.Sin(a1) * r1);
                if (r1 > 1e-5f) { mb.FlatTri(b0, t1, b1); mb.FlatTri(b0, t0, t1); }
                else mb.FlatTri(b0, t0, b1);
                mb.FlatTri(new Vector3(0, y0, 0), b0, b1);
                if (r1 > 1e-5f) mb.FlatTri(new Vector3(0, y1, 0), t1, t0);
            }
            return mb;
        }

        /// <summary>XZ 평면의 평평한 다각형(중심 부채꼴), 양면.</summary>
        public static MeshBuilder FlatPolygon(List<Vector2> pts)
        {
            var mb = new MeshBuilder();
            var c = Vector3.zero;
            for (int i = 0; i < pts.Count; i++)
            {
                var a = new Vector3(pts[i].x, 0f, pts[i].y);
                var b = new Vector3(pts[(i + 1) % pts.Count].x, 0f, pts[(i + 1) % pts.Count].y);
                mb.FlatTri(c, b, a);
                mb.FlatTri(c, a, b);
            }
            return mb;
        }
    }
}
