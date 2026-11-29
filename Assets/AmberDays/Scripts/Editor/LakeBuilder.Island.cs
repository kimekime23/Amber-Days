using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace AmberDays.EditorTools
{
    /// <summary>
    /// 호숫가 땅: 오두막 씬(OutdoorBuilder)과 같은 떠 있는 가을 섬 — 노란 잔디 윗면, 잔디 띠, 아래로 좁아지는 흙층,
    /// 테두리 돌, 마른 풀, 단풍·은행나무, 떨어진 잎, 호박, 버섯. 머티리얼은 오두막의 PH_* 를 그대로 씀.
    /// </summary>
    public static partial class LakeBuilder
    {
        static readonly Vector2 IslandC = new Vector2(1.5f, -3.3f);
        static float IslandR(float a) => 14.6f + 0.8f * Mathf.Sin(3f * a + 0.4f) + 0.5f * Mathf.Sin(5f * a + 1.9f) + 0.25f * Mathf.Sin(9f * a);
        static Vector3 OnIsland(float a, float r, float y) => new Vector3(IslandC.x + Mathf.Sin(a) * r, y, IslandC.y + Mathf.Cos(a) * r);
        static bool InsideIsland(float x, float z, float margin) =>
            new Vector2(x - IslandC.x, z - IslandC.y).magnitude < IslandR(Mathf.Atan2(x - IslandC.x, z - IslandC.y)) - margin;

        static readonly string[] Dried = { "#a8552f", "#c0703f", "#8e4a2c", "#d08a4a", "#8a7a3e", "#b9653a" };
        static readonly string[] GrassCols = { "#b9a95e", "#a59a50", "#c9b86a", "#8f8a48", "#c98a3a" };

        static System.Random rng;
        static SceneLayout layoutData;
        static Mesh ico0, ico1, dome, blade, leafMaple, leafGinkgo;
        static readonly Dictionary<string, Mesh> frustums = new Dictionary<string, Mesh>();

        static float Rn(float a = 0f, float b = 1f) => a + (float)rng.NextDouble() * (b - a);

        static bool InWater(float x, float z, float margin) =>
            Mathf.Pow((x - LakeC.x) / (LakeR.x + margin), 2f) + Mathf.Pow((z - LakeC.y) / (LakeR.y + margin), 2f) < 1f;

        static bool OnWalkPath(float x, float z) =>
            (x > 2.3f && x < 3.7f && z > -5.2f && z < 0.3f) || (x > -11f && x < -6.2f && z > -1.7f && z < -0.3f);

        /// <summary>오두막과 같은 이름의 머티리얼(PH_key). 없으면 같은 색으로 새로 만듦.</summary>
        static Material Ph(string key, Color fallback)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>($"{SceneLayoutImporter.MaterialDir}/PH_{key}.mat");
            return m != null ? m : Mat("PH_" + key, fallback, 0.18f);
        }

        static Material Pal(string key) => Ph(key, layoutData != null ? layoutData.PaletteColor(key, Color.magenta) : Color.gray);
        static Material PalIdx(string key, int i) => Ph($"{key}_{i}", layoutData != null ? layoutData.PaletteColor(key, i, Color.magenta) : Color.gray);
        static Material HexM(string hex) => Ph("o_" + hex.TrimStart('#'), LayoutMath.Hex(hex));

        static Mesh Frus(float topRatio, int sides)
        {
            var key = $"{sides}_{topRatio:0.00}";
            if (!frustums.TryGetValue(key, out var m)) frustums[key] = m = MeshBuilder.Frustum(0.5f, 0.5f * topRatio, 1f, sides).ToMesh("Frustum_" + key);
            return m;
        }

        static void InitIslandMeshes(SceneLayout L)
        {
            layoutData = L;
            rng = new System.Random(11);
            frustums.Clear();
            ico0 = MeshBuilder.Icosphere(0.5f, 0, true).ToMesh("Ico0");
            ico1 = MeshBuilder.Icosphere(0.5f, 1, true).ToMesh("Ico1");
            dome = MeshBuilder.Icosphere(0.5f, 2, true, true).ToMesh("Dome");
            blade = MeshBuilder.Frustum(0.045f, 0f, 0.34f, 3, true).ToMesh("GrassBlade");
            var pts = new List<Vector2>();
            for (int i = 0; i < 10; i++)
            {
                float a = Mathf.PI / 2f + i / 10f * Mathf.PI * 2f, r = i % 2 == 1 ? 0.22f : 0.5f;
                pts.Add(new Vector2(-Mathf.Cos(a) * r, Mathf.Sin(a) * r));
            }
            leafMaple = MeshBuilder.FlatPolygon(pts).ToMesh("LeafMaple");
            var g = new List<Vector2> { new Vector2(0f, -0.5f), new Vector2(0.04f, -0.1f) };
            for (int i = 0; i <= 8; i++) { float a = Mathf.Lerp(-0.25f, 1.3f, i / 8f); g.Add(new Vector2(Mathf.Cos(a) * 0.48f, 0.05f + Mathf.Sin(a) * 0.38f)); }
            g.Add(new Vector2(0f, 0.3f));
            for (int i = 8; i >= 0; i--) { float a = Mathf.Lerp(-0.25f, 1.3f, i / 8f); g.Add(new Vector2(-Mathf.Cos(a) * 0.48f, 0.05f + Mathf.Sin(a) * 0.38f)); }
            g.Add(new Vector2(-0.04f, -0.1f));
            leafGinkgo = MeshBuilder.FlatPolygon(g).ToMesh("LeafGinkgo");
        }

        // ------------------------------------------------------------ 섬

        static void BuildIsland(Transform root)
        {
            var isl = new GameObject("Island").transform;
            isl.SetParent(root, false);
            const int seg = 120, rings = 16;
            var mb = new MeshBuilder();
            var center = mb.Vert(new Vector3(IslandC.x, 0f, IslandC.y), Vector3.up);
            var prev = new int[seg + 1];
            for (int r = 1; r <= rings; r++)
            {
                var cur = new int[seg + 1];
                for (int s = 0; s <= seg; s++)
                {
                    float a = s / (float)seg * Mathf.PI * 2f;
                    cur[s] = mb.Vert(OnIsland(a, IslandR(a) * r / rings, 0f), Vector3.up);
                }
                for (int s = 0; s < seg; s++)
                {
                    if (r == 1) mb.Tri(center, cur[s], cur[s + 1]);
                    else { mb.Tri(prev[s], cur[s], cur[s + 1]); mb.Tri(prev[s], cur[s + 1], prev[s + 1]); }
                }
                prev = cur;
            }
            Place(isl, "IslandTop", mb, Pal("grassA"), false);
            Place(isl, "IslandRim", Blob(-0.3f, 0f, 1f, 1f, seg, 0f), Pal("grassB"));
            Place(isl, "IslandSoil", Blob(-1.6f, -0.3f, 0.9f, 0.99f, seg, 0.06f), HexM("#8a5638"));
            Place(isl, "IslandRoot", Blob(-3.4f, -1.6f, 0.3f, 0.9f, 64, 0.15f, true), HexM("#5a3626"));

            // 테두리 돌
            var stones = new GameObject("RimStones").transform;
            stones.SetParent(isl, false);
            for (int i = 0; i < 32; i++)
            {
                float a = i / 32f * Mathf.PI * 2f + Rn(-0.1f, 0.1f);
                var p = OnIsland(a, IslandR(a) - Rn(0.2f, 0.7f), 0.02f);
                if (InWater(p.x, p.z, 0.3f)) continue;
                float size = Rn(0.36f, 0.8f);
                Inst(stones, "Stone", ico0, p, new Vector3(size, size * 0.6f, size), Quaternion.Euler(Rn(0, 170), Rn(0, 170), 0), i % 3 != 0 ? Pal("stone") : Pal("stoneD"));
            }
        }

        static MeshBuilder Blob(float y0, float y1, float s0, float s1, int seg, float jit, bool capBottom = false)
        {
            var mb = new MeshBuilder();
            var lo = new Vector3[seg];
            var hi = new Vector3[seg];
            for (int s = 0; s < seg; s++)
            {
                float a = s / (float)seg * Mathf.PI * 2f;
                float n0 = 1f + (Hash(Mathf.Round(a * 30f), Mathf.Round(y0 * 7f), 3f) - 0.5f) * jit;
                float n1 = 1f + (Hash(Mathf.Round(a * 30f), Mathf.Round(y1 * 7f), 3f) - 0.5f) * jit;
                lo[s] = OnIsland(a, IslandR(a) * s0 * n0, y0);
                hi[s] = OnIsland(a, IslandR(a) * s1 * n1, y1);
            }
            for (int s = 0; s < seg; s++)
            {
                int n = (s + 1) % seg;
                mb.FlatQuad(lo[s], lo[n], hi[n], hi[s]);
            }
            if (capBottom)
            {
                var c = new Vector3(IslandC.x, y0 - 0.4f, IslandC.y);
                for (int s = 0; s < seg; s++) mb.FlatTri(c, lo[(s + 1) % seg], lo[s]);
            }
            return mb;
        }

        static float Hash(float x, float y, float z)
        {
            float s = Mathf.Sin(x * 127.1f + y * 311.7f + z * 74.7f) * 43758.5453f;
            return s - Mathf.Floor(s);
        }

        // ------------------------------------------------------------ 나무(오두막과 같은 단풍·은행)

        static readonly List<(Vector3 pos, float scale)> treeSpots = new List<(Vector3, float)>();

        static void Tree(Transform parent, string type, float x, float z, float scale)
        {
            if (!InsideIsland(x, z, 1.4f * scale)) return;
            bool ginkgo = type == "ginkgo";
            var tr = new GameObject("Tree_" + type).transform;
            tr.SetParent(parent, false);
            tr.position = new Vector3(x, 0f, z);
            tr.rotation = Quaternion.Euler(0f, Hash(x, z, 1f) * 360f, 0f);
            tr.localScale = Vector3.one * scale;
            float tall = ginkgo ? 2.6f : 2.1f;
            var trunk = Pal("trunk");
            Loc(tr, "Trunk", Frus(ginkgo ? 0.1f / 0.23f : 0.13f / 0.23f, 8), new Vector3(0f, tall * 0.5f, 0f), new Vector3(0.46f, tall, 0.46f), Quaternion.identity, trunk);
            Loc(tr, "Branch", Frus(0.05f / 0.09f, 6), new Vector3(-0.32f, tall - 0.05f, 0f), new Vector3(0.18f, 1.0f, 0.18f), Quaternion.Euler(0f, 0f, 0.75f * Mathf.Rad2Deg), trunk);
            Loc(tr, "Branch", Frus(0.045f / 0.08f, 6), new Vector3(0.27f, tall, 0.08f), new Vector3(0.16f, 0.9f, 0.16f), Quaternion.Euler(0.2f * Mathf.Rad2Deg, 0f, -0.8f * Mathf.Rad2Deg), trunk);
            float[][] blobs = ginkgo
                ? new[] { new[] { 0f, 2.6f, 0f, 1.05f }, new[] { 0f, 3.4f, 0f, 0.85f }, new[] { 0f, 4.0f, 0f, 0.55f }, new[] { 0.62f, 2.35f, 0.3f, 0.62f }, new[] { -0.58f, 2.45f, -0.35f, 0.6f }, new[] { 0.12f, 2.2f, -0.62f, 0.56f } }
                : new[] { new[] { 0f, 3.0f, 0f, 1.25f }, new[] { 0.85f, 2.65f, 0.3f, 0.86f }, new[] { -0.8f, 2.7f, -0.2f, 0.9f }, new[] { 0.2f, 3.7f, -0.1f, 0.85f }, new[] { -0.3f, 2.5f, 0.8f, 0.75f }, new[] { 0.45f, 2.6f, -0.82f, 0.8f }, new[] { -0.5f, 3.4f, 0.45f, 0.7f } };
            for (int i = 0; i < blobs.Length; i++)
            {
                var b = blobs[i];
                var m = ginkgo ? PalIdx("ginkgo", i % 3) : PalIdx("mapleT", i % 4);
                float d = b[3] * 2f;
                Loc(tr, "Leaves", ico1, new Vector3(-b[0], b[1], b[2]), new Vector3(d, d * (ginkgo ? 0.9f : 0.86f), d), Quaternion.Euler(Rn(0, 170), Rn(0, 170), 0f), m);
            }
            treeSpots.Add((tr.position, scale));
        }

        // ------------------------------------------------------------마른 풀·잎·호박·버섯

        static void BuildGroundDecor(Transform root)
        {
            var g = new GameObject("GroundDecor").transform;
            g.SetParent(root, false);

            // 마른 풀
            var byColor = new MeshBuilder[GrassCols.Length];
            for (int i = 0; i < byColor.Length; i++) byColor[i] = new MeshBuilder();
            int n = 0, tries = 0;
            while (n < 1800 && tries < 40000)
            {
                tries++;
                float a = Rn(0, Mathf.PI * 2f), r = Mathf.Sqrt(Rn()) * (IslandR(a) - 0.4f);
                var p = OnIsland(a, r, 0f);
                if (InWater(p.x, p.z, 0.75f) || OnWalkPath(p.x, p.z)) continue;
                for (int k = 0; k < 3 && n < 1800; k++, n++)
                {
                    var bp = p + new Vector3(Rn(-0.12f, 0.12f), 0f, Rn(-0.12f, 0.12f));
                    byColor[rng.Next(byColor.Length)].Append(blade, Matrix4x4.TRS(bp, Quaternion.Euler(Rn(-14f, 14f), Rn(0, 360), Rn(-14f, 14f)), Vector3.one * Rn(0.6f, 1.35f)));
                }
            }
            for (int i = 0; i < byColor.Length; i++) Place(g, "Grass_" + i, byColor[i], HexM(GrassCols[i]), false);

            // 나무 아래 떨어진 잎
            for (int k = 0; k < 2 && treeSpots.Count > 0; k++)
            {
                string key = k == 0 ? "mapleT" : "ginkgo";
                int ncol = k == 0 ? 4 : 3;
                var shape = k == 0 ? leafMaple : leafGinkgo;
                var leaves = new MeshBuilder[ncol];
                for (int i = 0; i < ncol; i++) leaves[i] = new MeshBuilder();
                int c = 0; tries = 0;
                while (c < 320 && tries < 20000)
                {
                    tries++;
                    var t = treeSpots[rng.Next(treeSpots.Count)];
                    float a = Rn(0, Mathf.PI * 2f), r = Mathf.Sqrt(Rn()) * 3.2f * t.scale;
                    float x = t.pos.x + Mathf.Sin(a) * r, z = t.pos.z + Mathf.Cos(a) * r;
                    if (!InsideIsland(x, z, 0.3f) || InWater(x, z, 0.2f)) continue;
                    leaves[c % ncol].Append(shape, Matrix4x4.TRS(new Vector3(x, 0.012f + Rn(0f, 0.02f), z), Quaternion.Euler(Rn(-8.6f, 8.6f), Rn(0, 360), Rn(-8.6f, 8.6f)), Vector3.one * Rn(0.14f, 0.22f)));
                    c++;
                }
                for (int i = 0; i < ncol; i++) Place(g, $"Leaves_{key}_{i}", leaves[i], PalIdx(key, i), false);
            }

            // 바닥에 뭉친 마른 잎
            var clusters = new Dictionary<string, MeshBuilder>();
            for (int i = 0; i < 48; i++)
            {
                float a = Rn(0, Mathf.PI * 2f), r = IslandR(a) * Rn(0.35f, 0.95f);
                var p = OnIsland(a, r, 0.04f);
                if (InWater(p.x, p.z, 0.6f) || OnWalkPath(p.x, p.z)) continue;
                float d = Rn(0.24f, 0.44f);
                var key = Dried[i % Dried.Length];
                if (!clusters.TryGetValue(key, out var mb)) clusters[key] = mb = new MeshBuilder();
                mb.Append(ico0, Matrix4x4.TRS(p, Quaternion.Euler(Rn(0, 170), Rn(0, 170), 0f), new Vector3(d, d * 0.35f, d)));
            }
            foreach (var kv in clusters) Place(g, "LeafClusters_" + kv.Key.TrimStart('#'), kv.Value, HexM(kv.Key), true);

            // 호박·버섯(걷기 영역 가장자리 바깥)
            foreach (var (x, z, s, col) in new[] { (-6.6f, 6.6f, 1.4f, "#e8822e"), (-5.9f, 7.2f, 0.9f, "#d96f25"), (5.2f, 6.8f, 1.1f, "#e8822e"), (-7.8f, -2.6f, 0.9f, "#e8822e"), (8.4f, 0.2f, 1.2f, "#d96f25") })
                Pumpkin(g, new Vector3(x, 0f, z), s, col);
            foreach (var (x, z, s) in new[] { (-7.6f, 2.6f, 1.1f), (-7.9f, 3.1f, 0.7f), (-1.2f, 7.0f, 0.9f), (6.9f, 3.4f, 1.0f), (7.3f, 3.0f, 0.6f), (-8.6f, -3.4f, 0.8f) })
                Mushroom(g, new Vector3(x, 0f, z), s);
        }

        static void Pumpkin(Transform parent, Vector3 pos, float s, string col)
        {
            var mb = new MeshBuilder();
            var basis = Matrix4x4.TRS(pos, Quaternion.Euler(0f, Rn(0, 360), 0f), Vector3.one * s);
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.PI * 2f;
                mb.Append(ico1, basis * Matrix4x4.TRS(new Vector3(Mathf.Sin(a) * 0.12f, 0.2f, Mathf.Cos(a) * 0.12f), Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f), new Vector3(0.34f, 0.34f * 0.85f, 0.27f)));
            }
            mb.Append(ico1, basis * Matrix4x4.TRS(new Vector3(0f, 0.2f, 0f), Quaternion.identity, new Vector3(0.32f, 0.29f, 0.32f)));
            Place(parent, "Pumpkin", mb, HexM(col), true);
            var stem = new MeshBuilder();
            stem.Append(Frus(0.03f / 0.045f, 6), basis * Matrix4x4.TRS(new Vector3(0f, 0.42f, 0f), Quaternion.Euler(14f, 0f, -6f), new Vector3(0.09f, 0.16f, 0.09f)));
            Place(parent, "PumpkinStem", stem, HexM("#6b6a2a"), true);
        }

        static void Mushroom(Transform parent, Vector3 pos, float s)
        {
            var t = new GameObject("Mushroom").transform;
            t.SetParent(parent, false);
            t.position = pos;
            t.rotation = Quaternion.Euler(0f, 0f, Rn(-8.6f, 8.6f));
            t.localScale = Vector3.one * s;
            Loc(t, "Stem", Frus(0.06f / 0.09f, 10), new Vector3(0f, 0.25f, 0f), new Vector3(0.18f, 0.5f, 0.18f), Quaternion.identity, HexM("#f0e2c8"));
            Loc(t, "Cap", dome, new Vector3(0f, 0.47f, 0f), new Vector3(0.44f, 0.33f, 0.44f), Quaternion.identity, HexM("#8e4a2c"));
        }

        // ------------------------------------------------------------ 도우미

        static GameObject Place(Transform parent, string name, MeshBuilder mb, Material m, bool castShadow = true)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mb.ToMesh(name);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = castShadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        static GameObject Inst(Transform parent, string name, Mesh mesh, Vector3 worldPos, Vector3 scale, Quaternion rot, Material m)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(worldPos, rot);
            go.transform.localScale = scale;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = m;
            return go;
        }

        static GameObject Loc(Transform parent, string name, Mesh mesh, Vector3 localPos, Vector3 scale, Quaternion rot, Material m)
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
}
