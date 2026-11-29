using System.Collections.Generic;
using AmberDays.World;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace AmberDays.EditorTools
{
    /// <summary>
    /// 임시 모델(플레이스홀더) 모양. FBX가 있는 가구는 FBX의 실루엣과 색(BaseColor 텍스처 조각)을,
    /// FBX가 없는 가구는 FBX_REQUEST_ROUND2.md의 의도한 모양을 따름.
    /// 바닥 위치·원점·윗면 높이(머그·다이어리·음식이 놓이는 면, 앉는 면)와
    /// 다른 스크립트가 이름으로 찾는 부품(OvenDoor/Window, Chimney, Breast, PullBook, Palette, Pendant*, Corkboard, WallShelf)은 그대로 유지.
    /// </summary>
    public static partial class SceneLayoutImporter
    {
        partial class Builder
        {
            // ---------------------------------------------------------------- textured materials

            /// <summary>
            /// FBX BaseColor 아틀라스의 한 조각(왼쪽 위 기준 정규화 좌표 x, y, w, h)을 입힌 머티리얼.
            /// 텍스처가 없으면 fallback 단색.
            /// </summary>
            Material Tx(string name, string fbx, float x, float y, float w, float h, string fallbackHex, float smooth = 0.2f)
            {
                var key = "tx_" + name;
                if (mats.TryGetValue(key, out var cached)) return cached;
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{FbxFurnitureSwapper.ModelsDir}/{fbx}_BaseColor.png");
                var m = Mat(key, tex != null ? Color.white : LayoutMath.Hex(fallbackHex, Color.magenta), smooth: smooth);
                m.SetTexture("_BaseMap", tex);
                m.SetTextureScale("_BaseMap", tex != null ? new Vector2(w, h) : Vector2.one);
                m.SetTextureOffset("_BaseMap", tex != null ? new Vector2(x, 1f - y - h) : Vector2.zero);
                EditorUtility.SetDirty(m);
                return m;
            }

            // FBX 텍스처에서 고른 조각과 대표색(BaseColor 샘플)
            Material Floral => Tx("armchair_floral", "ornate_floral_armchair", 0.45f, 0.70f, 0.22f, 0.22f, "#e9d3c3");
            Material FloralPlain => Tx("armchair_plain", "ornate_floral_armchair", 0.14f, 0.40f, 0.26f, 0.26f, "#c69b82");
            Material CarvedWood => MHex("carved_wood", "#613829");
            Material Gold => Mat("gilt", LayoutMath.Hex("#c79a5e"), smooth: 0.55f);
            Material Mahogany => Tx("bookshelf_planks", "ornate_wooden_bookshelf", 0.01f, 0.60f, 0.40f, 0.36f, "#5a2c1a");
            Material MahoganyD => MHex("mahogany_dark", "#442318");
            Material TableTop => Tx("table_top", "ornate_wooden_table", 0.10f, 0.66f, 0.50f, 0.24f, "#a16045");
            Material TableDark => Tx("table_dark", "ornate_wooden_table", 0.04f, 0.38f, 0.46f, 0.22f, "#44241a");
            Material Damask => Tx("chair_damask", "ornate_desk_armchair", 0.10f, 0.45f, 0.15f, 0.18f, "#6b6e3a");
            Material RoseWood => Tx("bed_panel", "pink_wooden_bed", 0.16f, 0.52f, 0.24f, 0.14f, "#9e5d47");
            Material RoseWoodD => MHex("bed_wood_dark", "#804634");
            Material BedSheet => Tx("bed_sheet", "pink_wooden_bed", 0.60f, 0.28f, 0.20f, 0.25f, "#f7dbca");
            Material BedQuilt => Tx("bed_quilt", "pink_wooden_bed", 0.03f, 0.71f, 0.36f, 0.26f, "#c68567");
            Material BedRuffle => Tx("bed_ruffle", "pink_wooden_bed", 0.38f, 0.185f, 0.32f, 0.05f, "#d98a8a");
            Material Brick => Tx("fireplace_brick", "ornate_stone_fireplace", 0.10f, 0.42f, 0.22f, 0.21f, "#c47f5d");
            // 얇고 긴 판에 텍스처를 늘이면 줄무늬가 생겨 크림 돌은 단색(FBX 크림 블록 샘플색)
            Material StoneBlock => MHex("fireplace_stone_cream", "#dcb59a");
            Material FireTile => Tx("fireplace_tile", "ornate_stone_fireplace", 0.01f, 0.84f, 0.40f, 0.15f, "#442620");
            Material NightFront => Tx("night_front", "baroque_nightstand", 0.01f, 0.27f, 0.26f, 0.26f, "#835744");
            Material NightTop => Tx("night_top", "baroque_nightstand", 0.01f, 0.69f, 0.30f, 0.30f, "#a87960");
            Material NightSide => Tx("night_side", "baroque_nightstand", 0.33f, 0.40f, 0.26f, 0.27f, "#774d3c");
            Material DeskPanel => Tx("desk_panel", "ornate_writing_desk", 0.53f, 0.17f, 0.09f, 0.13f, "#643722");
            Material DeskLeather => Tx("desk_leather", "ornate_writing_desk", 0.605f, 0.435f, 0.14f, 0.16f, "#6b6e3a");
            Material DeskWood => Tx("desk_wood", "ornate_writing_desk", 0.14f, 0.07f, 0.17f, 0.10f, "#442216");
            Material Wicker => MHex("wicker", "#b07f48");
            Material WickerD => MHex("wicker_dark", "#8a5f34");
            Material Leaves => MHex("leaf_green", "#7a8040");
            Material LeavesD => MHex("leaf_green_dark", "#58602c");
            Material LeavesL => MHex("leaf_green_light", "#a3a35d");
            Material Hydrangea => Tx("hydrangea", "potted_hydrangea", 0.41f, 0.655f, 0.09f, 0.09f, "#a99ad0");
            Material PotStone => Tx("pot_stone", "potted_ivy", 0.02f, 0.80f, 0.15f, 0.07f, "#d9bfa8");
            Material StoolCushion => Tx("stool_cushion", "baroque_vanity_stool", 0.01f, 0.69f, 0.30f, 0.30f, "#a6785f");
            Material Copper => Mat("copper_shiny", LayoutMath.Hex("#b8643e"), smooth: 0.65f);
            Material Ceramic => Mat("ceramic_cream", LayoutMath.Hex("#ecd2b4"), smooth: 0.6f);
            Material Leather => MHex("leather_brown", "#86583e");

            // ---------------------------------------------------------------- procedural meshes

            readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();

            /// <summary>
            /// 단면 (반지름, 높이)를 Y축으로 돌린 메시. 단면은 "속이 왼쪽"이 되게 진행(바깥: 아래→위, 안쪽: 위→아래).
            /// 끝점의 반지름이 0보다 크면 뚜껑을 닫음(closeEnds).
            /// </summary>
            Mesh LatheMesh(string key, Vector2[] prof, int seg = 24, bool closeEnds = true)
            {
                if (meshes.TryGetValue(key, out var cachedMesh)) return cachedMesh;
                var v = new List<Vector3>();
                var n = new List<Vector3>();
                var uv = new List<Vector2>();
                var t = new List<int>();

                int segs = prof.Length - 1;
                var segN = new Vector2[segs];
                float total = 0f;
                for (int j = 0; j < segs; j++)
                {
                    var d = prof[j + 1] - prof[j];
                    total += d.magnitude;
                    segN[j] = d.sqrMagnitude < 1e-10f ? Vector2.up : new Vector2(d.y, -d.x).normalized;
                }
                Vector2 Smooth(int j, int k)
                {
                    if (k < 0 || k >= segs) return segN[j];
                    return Vector2.Angle(segN[j], segN[k]) < 40f ? (segN[j] + segN[k]).normalized : segN[j];
                }

                float acc = 0f;
                for (int j = 0; j < segs; j++)
                {
                    var p0 = prof[j];
                    var p1 = prof[j + 1];
                    float len = (p1 - p0).magnitude;
                    var n0 = Smooth(j, j - 1);
                    var n1 = Smooth(j, j + 1);
                    int o = v.Count;
                    for (int i = 0; i <= seg; i++)
                    {
                        float a = i / (float)seg * Mathf.PI * 2f;
                        float c = Mathf.Cos(a), s = Mathf.Sin(a);
                        v.Add(new Vector3(c * p0.x, p0.y, s * p0.x));
                        v.Add(new Vector3(c * p1.x, p1.y, s * p1.x));
                        n.Add(new Vector3(c * n0.x, n0.y, s * n0.x));
                        n.Add(new Vector3(c * n1.x, n1.y, s * n1.x));
                        uv.Add(new Vector2(i / (float)seg, total > 0f ? acc / total : 0f));
                        uv.Add(new Vector2(i / (float)seg, total > 0f ? (acc + len) / total : 1f));
                    }
                    for (int i = 0; i < seg; i++)
                    {
                        int A = o + i * 2, C = A + 1, B = A + 2, D = A + 3;
                        t.Add(A); t.Add(C); t.Add(D);
                        t.Add(A); t.Add(D); t.Add(B);
                    }
                    acc += len;
                }

                void Cap(Vector2 p, bool top)
                {
                    if (p.x <= 1e-5f) return;
                    int center = v.Count;
                    var nn = top ? Vector3.up : Vector3.down;
                    v.Add(new Vector3(0f, p.y, 0f)); n.Add(nn); uv.Add(new Vector2(0.5f, 0.5f));
                    for (int i = 0; i <= seg; i++)
                    {
                        float a = i / (float)seg * Mathf.PI * 2f;
                        v.Add(new Vector3(Mathf.Cos(a) * p.x, p.y, Mathf.Sin(a) * p.x));
                        n.Add(nn);
                        uv.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
                    }
                    for (int i = 0; i < seg; i++)
                    {
                        int r0 = center + 1 + i, r1 = r0 + 1;
                        if (top) { t.Add(center); t.Add(r1); t.Add(r0); }
                        else { t.Add(center); t.Add(r0); t.Add(r1); }
                    }
                }
                if (closeEnds)
                {
                    Cap(prof[0], prof[0].y > prof[segs].y);
                    Cap(prof[segs], prof[segs].y >= prof[0].y);
                }

                var m = new Mesh { name = "PH_" + key };
                m.SetVertices(v);
                m.SetNormals(n);
                m.SetUVs(0, uv);
                m.SetTriangles(t, 0);
                m.RecalculateBounds();
                meshes[key] = m;
                return m;
            }

            static GameObject MeshPart(Transform parent, string name, Mesh mesh, Vector3 localPos, Material mat,
                Vector3 euler = default, Vector3? scale = null, bool shadow = true)
            {
                var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                var tr = go.transform;
                tr.SetParent(parent, false);
                tr.localPosition = localPos;
                tr.localRotation = Quaternion.Euler(euler);
                tr.localScale = scale ?? Vector3.one;
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
                return go;
            }

            GameObject Lathe(Transform p, string name, string key, Vector2[] prof, Vector3 pos, Material m,
                Vector3 euler = default, Vector3? scale = null, bool shadow = true, bool closeEnds = true)
                => MeshPart(p, name, LatheMesh(key, prof, 24, closeEnds), pos, m, euler, scale, shadow);

            GameObject LatheW(Transform p, string name, string key, Vector2[] prof, Vector3 worldPos, Material m, Vector3? scale = null)
                => Lathe(p, name, key, prof, p.InverseTransformPoint(worldPos), m, default, scale);

            static GameObject Ring(Transform p, string name, float R, float r, Vector3 pos, Material m, Vector3 euler = default, bool shadow = true)
                => MeshPart(p, name, ProcMesh.Torus(R, r, 28, 8), pos, m, euler, null, shadow);

            // 자주 쓰는 단면
            static Vector2[] V(params float[] ry)
            {
                var a = new Vector2[ry.Length / 2];
                for (int i = 0; i < a.Length; i++) a[i] = new Vector2(ry[i * 2], ry[i * 2 + 1]);
                return a;
            }

            /// <summary>선반 다리처럼 깎은 다리(높이 h, 최대 반지름 r).</summary>
            static Vector2[] Baluster(float h, float r) => V(
                0f, 0f, 0.7f * r, 0f, 0.75f * r, 0.03f * h, 0.42f * r, 0.1f * h, 0.5f * r, 0.3f * h, 0.9f * r, 0.5f * h,
                0.58f * r, 0.68f * h, 0.42f * r, 0.78f * h, 0.75f * r, 0.84f * h, r, 0.88f * h, r, h, 0f, h);

            static Vector2[] Frustum(float rb, float rt, float h) => V(0f, 0f, rb, 0f, rt, h, 0f, h);

            /// <summary>속이 빈 컵/바구니(바닥 두께 bt, 벽 두께 w).</summary>
            static Vector2[] Cup(float rb, float rt, float h, float w, float bt) =>
                V(0f, 0f, rb, 0f, rt, h, rt - w, h, rb - w, bt, 0f, bt);

            /// <summary>두께가 있는 열린 갓(위·아래가 뚫림).</summary>
            static Vector2[] Shade(float rb, float rt, float h, float w = 0.008f) =>
                V(rb, 0f, rt, h, rt - w, h, rb - w, 0f, rb, 0f);

            // ---------------------------------------------------------------- movable furniture

            bool FurnitureVisual(string id, Transform v)
            {
                switch (id)
                {
                    case "rug": RugRect(v, 3.2f, 2.4f); return true;
                    case "rugBed": RugRect(v, 1.0f, 1.9f); return true;
                    case "rugRound": RugRound(v, 2.7f); return true;
                    case "rugCat": RugRound(v, 2.0f); return true;
                    case "armchair": Armchair(v); return true;
                    case "sidetable": SideTable(v); return true;
                    case "table": Table(v); return true;
                    case "chair1":
                    case "chair2":
                    case "deskchair": Chair(v); return true;
                    case "bed": Bed(v); return true;
                    case "night": Nightstand(v); return true;
                    case "logs": LogBasket(v); return true;
                    case "plant": PottedIvy(v); return true;
                    case "plant2": PottedHydrangea(v); return true;
                    case "catbed": CatBasket(v); return true;
                    case "crate": TreatCrate(v); return true;
                    case "cushion1": FloorCushion(v, 0.7f, 0.16f, M("mustard"), MHex("cushion1_piping", "#a8792f")); return true;
                    case "cushion2": FloorCushion(v, 0.6f, 0.14f, M("oliveL"), M("oliveD")); return true;
                    case "easel": Easel(v); return true;
                    case "stool": Stool(v); return true;
                    case "lamp": FloorLamp(v); return true;
                    case "trunk": Trunk(v); return true;
                }
                return false;
            }

            void RugRect(Transform v, float w, float d)
            {
                var border = MHex("rug_border", "#a54f2c");
                var field = MHex("rug_olive", "#7c7a44");
                var cream = MHex("rug_cream", "#e9d6b2");
                Box(v, "Rug", new Vector3(0f, 0.005f, 0f), new Vector3(w, 0.01f, d), border, default, false);
                Box(v, "RugStripe", new Vector3(0f, 0.0105f, 0f), new Vector3(w - 0.16f, 0.002f, d - 0.16f), cream, default, false);
                Box(v, "RugInner", new Vector3(0f, 0.012f, 0f), new Vector3(w - 0.24f, 0.003f, d - 0.24f), field, default, false);
                float s = Mathf.Min(w, d) * 0.42f;
                Box(v, "Medallion", new Vector3(0f, 0.0145f, 0f), new Vector3(s, 0.002f, s), border, new Vector3(0f, 45f, 0f), false);
                Box(v, "MedallionCore", new Vector3(0f, 0.016f, 0f), new Vector3(s * 0.5f, 0.002f, s * 0.5f), cream, new Vector3(0f, 45f, 0f), false);
                // 짧은 변 양끝 술
                bool alongX = w >= d;
                float edge = (alongX ? w : d) * 0.5f;
                float span = alongX ? d : w;
                foreach (var sgn in new[] { -1f, 1f })
                    for (float u = -span * 0.5f + 0.06f; u <= span * 0.5f - 0.05f; u += 0.09f)
                    {
                        var pos = alongX ? new Vector3(sgn * (edge + 0.04f), 0.004f, u) : new Vector3(u, 0.004f, sgn * (edge + 0.04f));
                        var size = alongX ? new Vector3(0.08f, 0.006f, 0.025f) : new Vector3(0.025f, 0.006f, 0.08f);
                        Box(v, "Fringe", pos, size, cream, default, false);
                    }
            }

            void RugRound(Transform v, float d)
            {
                Cyl(v, "Rug", new Vector3(0f, 0.005f, 0f), d, 0.01f, MHex("rug_round", "#8e4a2c"), default, false);
                Cyl(v, "RugInner", new Vector3(0f, 0.011f, 0f), d * 0.84f, 0.004f, MHex("rug_cream", "#e9d6b2"), default, false);
                Cyl(v, "RugBand", new Vector3(0f, 0.013f, 0f), d * 0.66f, 0.004f, M("mapleL"), default, false);
                Cyl(v, "RugField", new Vector3(0f, 0.015f, 0f), d * 0.58f, 0.004f, MHex("rug_cream", "#e9d6b2"), default, false);
                Cyl(v, "RugCore", new Vector3(0f, 0.017f, 0f), d * 0.34f, 0.004f, M("olive"), default, false);
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI / 4f;
                    Cyl(v, "RugDot", new Vector3(Mathf.Cos(a) * d * 0.245f, 0.018f, Mathf.Sin(a) * d * 0.245f), d * 0.06f, 0.004f, M("mapleD"), default, false);
                }
            }

            /// <summary>ornate_floral_armchair: 꽃무늬 천 + 조각 원목 테, 날개 등받이. 앉는 면 0.52, 정면 +Z.</summary>
            void Armchair(Transform v)
            {
                var leg = Baluster(0.24f, 0.045f);
                foreach (var (lx, lz) in new[] { (-0.36f, -0.34f), (0.36f, -0.34f), (-0.36f, 0.32f), (0.36f, 0.32f) })
                    Lathe(v, "Leg", "arm_leg", leg, new Vector3(lx, 0f, lz), CarvedWood);
                Box(v, "Base", new Vector3(0f, 0.31f, 0f), new Vector3(0.86f, 0.15f, 0.8f), FloralPlain);
                Box(v, "Apron", new Vector3(0f, 0.26f, 0.405f), new Vector3(0.88f, 0.07f, 0.03f), CarvedWood);
                Sph(v, "ApronCarving", new Vector3(0f, 0.25f, 0.42f), new Vector3(0.12f, 0.07f, 0.03f), Gold);
                Box(v, "Cushion", new Vector3(0f, 0.45f, 0.06f), new Vector3(0.66f, 0.14f, 0.66f), Floral);
                // 등받이: 바깥 원목 테 + 꽃무늬 쿠션
                Box(v, "BackFrame", new Vector3(0f, 0.74f, -0.43f), new Vector3(0.84f, 0.66f, 0.07f), CarvedWood, new Vector3(-6f, 0f, 0f));
                Box(v, "Back", new Vector3(0f, 0.77f, -0.36f), new Vector3(0.72f, 0.6f, 0.14f), Floral, new Vector3(-6f, 0f, 0f));
                Cyl(v, "Crest", new Vector3(0f, 1.03f, -0.45f), 0.11f, 0.86f, CarvedWood, new Vector3(0f, 0f, 90f));
                Sph(v, "CrestOrnament", new Vector3(0f, 1.06f, -0.41f), new Vector3(0.16f, 0.1f, 0.06f), Gold);
                foreach (var sx in new[] { -1f, 1f })
                {
                    Box(v, "Wing", new Vector3(0.38f * sx, 0.84f, -0.27f), new Vector3(0.1f, 0.38f, 0.28f), Floral, new Vector3(0f, -8f * sx, 0f));
                    Box(v, "Arm", new Vector3(0.39f * sx, 0.5f, 0.02f), new Vector3(0.12f, 0.24f, 0.7f), Floral);
                    Cyl(v, "ArmRoll", new Vector3(0.39f * sx, 0.64f, 0.02f), 0.15f, 0.72f, CarvedWood, new Vector3(90f, 0f, 0f));
                    Sph(v, "ArmScroll", new Vector3(0.39f * sx, 0.6f, 0.38f), new Vector3(0.14f, 0.16f, 0.06f), Gold);
                }
            }

            /// <summary>ornate_wood_side_table: 둥근 상판, 조각 테, 깎은 다리 넷, 아래 선반. 윗면 0.58.</summary>
            void SideTable(Transform v)
            {
                var wood = MHex("sidetable_wood", "#875741");
                var dark = MHex("sidetable_dark", "#60382a");
                Cyl(v, "Top", new Vector3(0f, 0.56f, 0f), 0.6f, 0.04f, wood);
                Cyl(v, "TopEdge", new Vector3(0f, 0.535f, 0f), 0.62f, 0.02f, dark);
                Cyl(v, "Apron", new Vector3(0f, 0.49f, 0f), 0.5f, 0.07f, dark);
                var leg = Baluster(0.47f, 0.035f);
                for (int i = 0; i < 4; i++)
                {
                    float a = i * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                    Lathe(v, "Leg", "side_leg", leg, new Vector3(Mathf.Cos(a) * 0.19f, 0f, Mathf.Sin(a) * 0.19f), dark);
                }
                Cyl(v, "Shelf", new Vector3(0f, 0.15f, 0f), 0.44f, 0.025f, wood);
                for (int i = 0; i < 4; i++)
                {
                    float a = i * Mathf.PI * 0.5f;
                    Sph(v, "Carving", new Vector3(Mathf.Cos(a) * 0.25f, 0.48f, Mathf.Sin(a) * 0.25f), new Vector3(0.06f, 0.05f, 0.06f), Gold);
                }
            }

            /// <summary>ornate_wooden_table: 직사각형(1.5×0.8) 밝은 상판 + 짙은 테, 깎은 다리. 윗면 0.80. 펜던트 부품 이름 유지.</summary>
            void Table(Transform v)
            {
                Box(v, "Top", new Vector3(0f, 0.78f, 0f), new Vector3(1.48f, 0.04f, 0.78f), TableTop);
                Box(v, "TopEdge", new Vector3(0f, 0.75f, 0f), new Vector3(1.54f, 0.035f, 0.84f), TableDark);
                Box(v, "Apron", new Vector3(0f, 0.67f, 0f), new Vector3(1.34f, 0.12f, 0.64f), TableDark);
                foreach (var sz in new[] { -1f, 1f })
                    Sph(v, "Fleur", new Vector3(0f, 0.67f, 0.325f * sz), new Vector3(0.14f, 0.08f, 0.03f), Gold);
                var leg = Baluster(0.73f, 0.05f);
                foreach (var (lx, lz) in new[] { (-0.66f, -0.31f), (0.66f, -0.31f), (-0.66f, 0.31f), (0.66f, 0.31f) })
                    Lathe(v, "Leg", "table_leg", leg, new Vector3(lx, 0f, lz), TableDark);
                Box(v, "Stretcher", new Vector3(0f, 0.16f, 0f), new Vector3(1.32f, 0.04f, 0.05f), TableDark);

                Cyl(v, "PendantCord", new Vector3(0f, 3.95f, 0f), 0.012f, 1.6f, MHex("cord", "#2e1c12"), default, false);
                Lathe(v, "PendantShade", "pendant_shade", Shade(0.36f, 0.12f, 0.28f, 0.012f), new Vector3(0f, 2.8f, 0f), M("olive"), default, null, true, false);
                Cyl(v, "PendantCap", new Vector3(0f, 4.75f, 0f), 0.24f, 0.05f, M("woodD"));
                Sph(v, "PendantBulb", new Vector3(0f, 2.83f, 0f), Vector3.one * 0.14f, Mat("bulb", LayoutMath.Hex("#fff0c4"), emissive: true), false);
            }

            /// <summary>ornate_desk_armchair: 짙은 원목 + 녹색 다마스크 좌판·등판, 팔걸이. 앉는 면 0.5.</summary>
            void Chair(Transform v)
            {
                var leg = Baluster(0.42f, 0.03f);
                foreach (var (lx, lz) in new[] { (-0.2f, -0.18f), (0.2f, -0.18f), (-0.2f, 0.18f), (0.2f, 0.18f) })
                    Lathe(v, "Leg", "chair_leg", leg, new Vector3(lx, 0f, lz), MahoganyD);
                Box(v, "Seat", new Vector3(0f, 0.44f, 0f), new Vector3(0.5f, 0.06f, 0.46f), MahoganyD);
                Box(v, "Cushion", new Vector3(0f, 0.49f, 0.01f), new Vector3(0.44f, 0.05f, 0.42f), Damask);
                foreach (var sx in new[] { -1f, 1f })
                {
                    Cyl(v, "BackPost", new Vector3(0.2f * sx, 0.76f, -0.2f), 0.045f, 0.58f, MahoganyD);
                    Box(v, "ArmRest", new Vector3(0.23f * sx, 0.68f, -0.01f), new Vector3(0.05f, 0.035f, 0.36f), MahoganyD);
                    Cyl(v, "ArmPost", new Vector3(0.23f * sx, 0.59f, 0.14f), 0.035f, 0.18f, MahoganyD);
                }
                Box(v, "BackFrame", new Vector3(0f, 0.8f, -0.225f), new Vector3(0.42f, 0.48f, 0.03f), MahoganyD, new Vector3(-5f, 0f, 0f));
                Box(v, "BackPanel", new Vector3(0f, 0.8f, -0.205f), new Vector3(0.34f, 0.38f, 0.03f), Damask, new Vector3(-5f, 0f, 0f));
                Box(v, "BackRail", new Vector3(0f, 1.05f, -0.23f), new Vector3(0.48f, 0.07f, 0.05f), MahoganyD);
                Sph(v, "CrestOrnament", new Vector3(0f, 1.07f, -0.2f), new Vector3(0.08f, 0.06f, 0.03f), Gold);
            }

            /// <summary>pink_wooden_bed: 장밋빛 원목 판 머리판(+X)·발판, 크림 시트, 분홍 주름 스커트·이불. 매트리스 윗면 ≈0.69.</summary>
            void Bed(Transform v)
            {
                Box(v, "Skirt", new Vector3(-0.02f, 0.27f, 0f), new Vector3(2.12f, 0.3f, 1.58f), BedRuffle);
                foreach (var z in new[] { -0.8f, 0.8f })
                    Box(v, "SideRail", new Vector3(-0.02f, 0.4f, z), new Vector3(2.2f, 0.12f, 0.06f), RoseWood);
                Box(v, "Mattress", new Vector3(-0.03f, 0.57f, 0f), new Vector3(2.1f, 0.24f, 1.48f), BedSheet);
                Box(v, "Quilt", new Vector3(-0.38f, 0.7f, 0f), new Vector3(1.42f, 0.04f, 1.54f), BedQuilt);
                foreach (var z in new[] { -0.775f, 0.775f })
                    Box(v, "QuiltDrop", new Vector3(-0.38f, 0.58f, z), new Vector3(1.42f, 0.24f, 0.02f), BedRuffle);
                Box(v, "QuiltFold", new Vector3(0.31f, 0.71f, 0f), new Vector3(0.12f, 0.05f, 1.54f), BedSheet);
                // 머리판(+X): 판 + 둥근 위 + 기둥
                Box(v, "Headboard", new Vector3(1.1f, 0.95f, 0f), new Vector3(0.08f, 1.0f, 1.64f), RoseWood);
                // 가로축(X) 원기둥을 납작하게 눌러 둥근 머리판 윗부분
                Cyl(v, "HeadArch", new Vector3(1.1f, 1.42f, 0f), 0.08f, 0.44f, RoseWood, new Vector3(0f, 0f, 90f))
                    .transform.localScale = new Vector3(0.44f, 0.04f, 1.5f);
                Box(v, "HeadRail", new Vector3(1.09f, 1.46f, 0f), new Vector3(0.1f, 0.05f, 1.66f), RoseWoodD);
                Box(v, "Footboard", new Vector3(-1.15f, 0.55f, 0f), new Vector3(0.07f, 0.56f, 1.64f), RoseWood);
                Cyl(v, "FootRail", new Vector3(-1.15f, 0.85f, 0f), 0.08f, 1.7f, RoseWoodD, new Vector3(90f, 0f, 0f));
                var headPost = Baluster(1.36f, 0.065f);
                var footPost = Baluster(0.9f, 0.06f);
                foreach (var z in new[] { -0.86f, 0.86f })
                {
                    Lathe(v, "HeadPost", "bed_headpost", headPost, new Vector3(1.1f, 0f, z), RoseWoodD);
                    Sph(v, "Finial", new Vector3(1.1f, 1.41f, z), Vector3.one * 0.1f, RoseWoodD);
                    Lathe(v, "FootPost", "bed_footpost", footPost, new Vector3(-1.15f, 0f, z), RoseWoodD);
                    Sph(v, "Finial", new Vector3(-1.15f, 0.94f, z), Vector3.one * 0.09f, RoseWoodD);
                }
                Sph(v, "Pillow_A", new Vector3(0.72f, 0.77f, -0.34f), new Vector3(0.5f, 0.2f, 0.66f), BedSheet);
                Sph(v, "Pillow_B", new Vector3(0.72f, 0.77f, 0.34f), new Vector3(0.5f, 0.2f, 0.66f), BedSheet);
                Cyl(v, "Bolster", new Vector3(0.5f, 0.76f, 0f), 0.16f, 1.2f, BedQuilt, new Vector3(90f, 0f, 0f));
            }

            /// <summary>baroque_nightstand + baroque_table_lamp. 램프 갓 안에 조명(0.95).</summary>
            void Nightstand(Transform v)
            {
                foreach (var (lx, lz) in new[] { (-0.22f, -0.2f), (0.22f, -0.2f), (-0.22f, 0.2f), (0.22f, 0.2f) })
                    Lathe(v, "Foot", "night_foot", Frustum(0.03f, 0.022f, 0.07f), new Vector3(lx, 0f, lz), NightSide);
                Box(v, "Body", new Vector3(0f, 0.32f, 0f), new Vector3(0.5f, 0.5f, 0.46f), NightSide);
                Box(v, "Drawer", new Vector3(0f, 0.32f, 0.235f), new Vector3(0.46f, 0.46f, 0.02f), NightFront);
                Box(v, "Top", new Vector3(0f, 0.59f, 0f), new Vector3(0.56f, 0.04f, 0.52f), NightTop);
                // 램프(바로크 테이블 램프: 깎은 원목 받침 + 크림 갓)
                var lampWood = Tx("lamp_wood", "baroque_table_lamp", 0.01f, 0.27f, 0.26f, 0.26f, "#845843");
                Lathe(v, "LampBase", "night_lampbase", V(0f, 0f, 0.08f, 0f, 0.08f, 0.02f, 0.035f, 0.05f, 0.06f, 0.12f, 0.03f, 0.2f, 0.015f, 0.24f, 0f, 0.24f),
                    new Vector3(0.07f, 0.61f, 0.1f), lampWood);
                Lathe(v, "LampShade", "night_lampshade", Shade(0.17f, 0.1f, 0.2f), new Vector3(0.07f, 0.83f, 0.1f), MHex("lamp_shade_rose", "#e8c4ad"), default, null, true, false);
                Ring(v, "ShadeTrim", 0.168f, 0.008f, new Vector3(0.07f, 0.83f, 0.1f), Gold);
            }

            /// <summary>장작 바구니(FBX 없음): 등나무 바구니 + 장작 4개 + 밧줄 손잡이.</summary>
            void LogBasket(Transform v)
            {
                Lathe(v, "Basket", "log_basket", Cup(0.28f, 0.33f, 0.34f, 0.025f, 0.03f), Vector3.zero, Wicker, default, null, true, false);
                for (int i = 1; i < 4; i++) // 엮은 줄
                    Ring(v, "Weave", 0.282f + 0.05f * (i * 0.085f / 0.34f), 0.007f, new Vector3(0f, i * 0.085f, 0f), WickerD, default, false);
                Ring(v, "Rim", 0.32f, 0.018f, new Vector3(0f, 0.34f, 0f), WickerD);
                foreach (var sx in new[] { -1f, 1f })
                    Ring(v, "Handle", 0.07f, 0.012f, new Vector3(0.33f * sx, 0.34f, 0f), MHex("rope", "#c9a46c"), new Vector3(90f, 0f, 0f));
                var bark = MHex("bark", "#6c4530");
                var end = MHex("log_end", "#d2a774");
                var logs = new[] { (-0.1f, 0.34f, 4f), (0.1f, 0.34f, -6f), (0f, 0.45f, 10f), (-0.18f, 0.42f, -12f) };
                foreach (var (x, y, yaw) in logs)
                {
                    Cyl(v, "Log", new Vector3(x, y, 0f), 0.14f, 0.6f, bark, new Vector3(90f, yaw, 0f));
                    var rot = Quaternion.Euler(0f, yaw, 0f);
                    foreach (var s in new[] { -1f, 1f })
                        Cyl(v, "LogEnd", new Vector3(x, y, 0f) + rot * new Vector3(0f, 0f, 0.301f * s), 0.12f, 0.004f, end, new Vector3(90f, yaw, 0f), false);
                }
            }

            /// <summary>potted_ivy: 크림 돌 화분 + 잎 덩어리와 늘어진 덩굴(FBX와 같은 1.25 m).</summary>
            void PottedIvy(Transform v)
            {
                Lathe(v, "Pot", "ivy_pot", V(0f, 0f, 0.16f, 0f, 0.17f, 0.04f, 0.14f, 0.08f, 0.22f, 0.22f, 0.27f, 0.38f, 0.29f, 0.42f, 0.29f, 0.46f, 0.25f, 0.46f, 0.24f, 0.4f, 0f, 0.4f), Vector3.zero, PotStone);
                Cyl(v, "Soil", new Vector3(0f, 0.43f, 0f), 0.48f, 0.02f, MHex("soil", "#4a3020"));
                // 잎 덩어리: 크기·색이 다른 작은 덩이 여럿(한 덩이 구보다 덩굴답게)
                var rng = new System.Random(11);
                Material[] greens = { Leaves, LeavesD, LeavesL };
                for (int i = 0; i < 16; i++)
                {
                    float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                    float y = 0.55f + (float)rng.NextDouble() * 0.6f;
                    float rad = 0.32f * (1.1f - (y - 0.55f) / 0.8f) * (float)rng.NextDouble();
                    float s = 0.2f + (float)rng.NextDouble() * 0.16f;
                    Sph(v, "Foliage", new Vector3(Mathf.Cos(a) * rad, y, Mathf.Sin(a) * rad), new Vector3(s, s * 0.85f, s), greens[i % 3]);
                }
                // 화분 가장자리로 늘어진 덩굴(가는 줄기 + 잎)
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI * 2f / 8f + 0.2f;
                    float len = 0.22f + (i % 3) * 0.08f;
                    var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    var top = dir * 0.3f + Vector3.up * 0.47f;
                    Cyl(v, "Vine", top + Vector3.down * len * 0.5f, 0.012f, len, LeavesD, default, false);
                    for (int k = 0; k < 3; k++)
                        Sph(v, "VineLeaf", top + Vector3.down * (len * (k + 0.6f) / 3f) + dir * 0.02f, new Vector3(0.07f, 0.05f, 0.07f), greens[(i + k) % 3], false);
                }
            }

            /// <summary>potted_hydrangea: 크림 돌 화분 + 잎 + 보라·분홍 수국 꽃송이.</summary>
            void PottedHydrangea(Transform v)
            {
                Lathe(v, "Pot", "hyd_pot", V(0f, 0f, 0.14f, 0f, 0.15f, 0.03f, 0.13f, 0.06f, 0.2f, 0.2f, 0.23f, 0.32f, 0.25f, 0.35f, 0.25f, 0.38f, 0.21f, 0.38f, 0.2f, 0.33f, 0f, 0.33f), Vector3.zero, PotStone);
                Sph(v, "Foliage", new Vector3(0f, 0.56f, 0f), new Vector3(0.66f, 0.4f, 0.66f), Leaves);
                for (int i = 0; i < 6; i++)
                {
                    float a = i * Mathf.PI / 3f;
                    Sph(v, "Leaf", new Vector3(Mathf.Cos(a) * 0.27f, 0.5f, Mathf.Sin(a) * 0.27f), new Vector3(0.2f, 0.1f, 0.2f), i % 2 == 0 ? LeavesD : LeavesL);
                }
                var pink = MHex("hydrangea_pink", "#e7a3a6");
                var blooms = new[] { (0f, 0.86f, 0f), (0.22f, 0.76f, 0.1f), (-0.2f, 0.78f, 0.14f), (0.08f, 0.74f, -0.24f), (-0.16f, 0.72f, -0.16f), (0.26f, 0.66f, -0.1f) };
                for (int i = 0; i < blooms.Length; i++)
                {
                    var (x, y, z) = blooms[i];
                    Sph(v, "Bloom", new Vector3(x, y, z), Vector3.one * (i == 0 ? 0.3f : 0.24f), i % 3 == 1 ? pink : Hydrangea);
                }
            }

            /// <summary>고양이 바구니(FBX 없음): 타원 등나무 바구니 + 쿠션(윗면 0.2) + 테두리 쿠션. 장난감·밥그릇 유지.</summary>
            void CatBasket(Transform v)
            {
                var sc = new Vector3(1f, 1f, 0.82f);
                Lathe(v, "Basket", "cat_basket", Cup(0.46f, 0.5f, 0.26f, 0.03f, 0.04f), Vector3.zero, Wicker, default, sc, true, false);
                for (int i = 1; i < 3; i++)
                    Ring(v, "Weave", 0.462f + 0.04f * (i * 0.085f / 0.26f), 0.008f, new Vector3(0f, i * 0.085f, 0f), WickerD, default, false).transform.localScale = sc;
                Ring(v, "Rim", 0.49f, 0.03f, new Vector3(0f, 0.26f, 0f), WickerD).transform.localScale = sc;
                Cyl(v, "Cushion", new Vector3(0f, 0.15f, 0f), 0.86f, 0.1f, BedSheet).transform.localScale = new Vector3(0.86f, 0.05f, 0.7f);
                Ring(v, "Bolster", 0.4f, 0.05f, new Vector3(0f, 0.2f, 0f), M("mapleL")).transform.localScale = new Vector3(1f, 1f, 0.8f);
                Sph(v, "Toy", new Vector3(-0.9f, 0.12f, 0.3f), Vector3.one * 0.24f, M("mapleL"));
                Ring(v, "ToyYarn", 0.1f, 0.012f, new Vector3(-0.9f, 0.12f, 0.3f), M("mapleD"), new Vector3(60f, 20f, 0f));
                Lathe(v, "Bowl", "cat_bowl", Cup(0.11f, 0.15f, 0.07f, 0.015f, 0.015f), new Vector3(-0.45f, 0f, 0.75f), MHex("bowl", "#e39d95"));
                Cyl(v, "BowlFood", new Vector3(-0.45f, 0.05f, 0.75f), 0.24f, 0.01f, MHex("kibble", "#9a6a3c"), default, false);
            }

            /// <summary>간식 상자(FBX 없음): 판자 틈이 보이는 나무 상자, 윗면 평평(0.42).</summary>
            void TreatCrate(Transform v)
            {
                var plank = Mahogany;
                var light = M("woodM");
                foreach (var (x, z) in new[] { (-0.28f, -0.23f), (0.28f, -0.23f), (-0.28f, 0.23f), (0.28f, 0.23f) })
                    Box(v, "Post", new Vector3(x, 0.2f, z), new Vector3(0.05f, 0.4f, 0.05f), plank);
                for (int i = 0; i < 3; i++)
                {
                    float y = 0.06f + i * 0.13f;
                    foreach (var sz in new[] { -1f, 1f })
                        Box(v, "Slat", new Vector3(0f, y, 0.245f * sz), new Vector3(0.6f, 0.1f, 0.02f), light);
                    foreach (var sx in new[] { -1f, 1f })
                        Box(v, "Slat", new Vector3(0.295f * sx, y, 0f), new Vector3(0.02f, 0.1f, 0.5f), light);
                }
                Box(v, "Bottom", new Vector3(0f, 0.02f, 0f), new Vector3(0.56f, 0.02f, 0.46f), plank);
                for (int i = 0; i < 4; i++)
                    Box(v, "Lid", new Vector3(-0.225f + i * 0.15f, 0.41f, 0f), new Vector3(0.14f, 0.02f, 0.52f), light);
                Box(v, "Label", new Vector3(0f, 0.2f, 0.257f), new Vector3(0.26f, 0.1f, 0.005f), MHex("label", "#efdcb8"), default, false);
            }

            void FloorCushion(Transform v, float size, float h, Material fabric, Material piping)
            {
                Box(v, "Cushion", new Vector3(0f, h * 0.5f, 0f), new Vector3(size - 0.04f, h - 0.02f, size - 0.04f), fabric);
                Sph(v, "Puff", new Vector3(0f, h * 0.75f, 0f), new Vector3(size * 0.92f, h * 0.55f, size * 0.92f), fabric);
                foreach (var s in new[] { -1f, 1f })
                {
                    Cyl(v, "Piping", new Vector3(0f, h * 0.5f, s * (size * 0.5f - 0.02f)), 0.025f, size - 0.02f, piping, new Vector3(0f, 0f, 90f));
                    Cyl(v, "Piping", new Vector3(s * (size * 0.5f - 0.02f), h * 0.5f, 0f), 0.025f, size - 0.02f, piping, new Vector3(90f, 0f, 0f));
                }
                Cyl(v, "Button", new Vector3(0f, h + 0.005f, 0f), 0.05f, 0.02f, piping);
                foreach (var (x, z) in new[] { (-1f, -1f), (1f, -1f), (-1f, 1f), (1f, 1f) })
                    Sph(v, "Tassel", new Vector3(x * size * 0.5f, h * 0.5f, z * size * 0.5f), Vector3.one * 0.05f, piping);
            }

            /// <summary>이젤(FBX 없음): A자 앞다리 둘 + 뒷다리, 받침대 0.78, 위 고정대. CanvasQuad는 그대로(중심 1.12, 4.6° 기울기).</summary>
            void Easel(Transform v)
            {
                var wood = M("woodL");
                var dark = M("woodM");
                foreach (var sx in new[] { -1f, 1f })
                    Box(v, "Leg", new Vector3(0.3f * sx, 0.86f, 0.0f), new Vector3(0.045f, 1.76f, 0.035f), wood, new Vector3(-4.6f, 0f, 8.5f * sx));
                Box(v, "Mast", new Vector3(0f, 1.0f, 0.0f), new Vector3(0.04f, 1.42f, 0.03f), wood, new Vector3(-4.6f, 0f, 0f));
                Box(v, "BackLeg", new Vector3(0f, 0.8f, -0.4f), new Vector3(0.04f, 1.62f, 0.035f), wood, new Vector3(17f, 0f, 0f));
                Box(v, "Brace", new Vector3(0f, 0.42f, 0.03f), new Vector3(0.62f, 0.035f, 0.03f), wood, new Vector3(-4.6f, 0f, 0f));
                Box(v, "BackStay", new Vector3(0f, 0.55f, -0.2f), new Vector3(0.025f, 0.025f, 0.4f), dark, new Vector3(-14f, 0f, 0f));
                Box(v, "Ledge", new Vector3(0f, 0.78f, 0.07f), new Vector3(0.78f, 0.035f, 0.13f), wood);
                Box(v, "LedgeLip", new Vector3(0f, 0.81f, 0.13f), new Vector3(0.78f, 0.04f, 0.015f), dark);
                Box(v, "TopBar", new Vector3(0f, 1.42f, 0.05f), new Vector3(0.3f, 0.04f, 0.05f), dark, new Vector3(-4.6f, 0f, 0f));
                Cyl(v, "Knob", new Vector3(0f, 1.42f, 0.09f), 0.035f, 0.03f, M("brass"), new Vector3(90f, 0f, 0f));
                Box(v, "Board", new Vector3(0f, 1.12f, 0.06f), new Vector3(0.7f, 0.56f, 0.03f), M("creamW"), new Vector3(-4.6f, 0f, 0f));
                // 받침대 위 붓 통과 붓
                Lathe(v, "BrushJar", "easel_jar", Cup(0.03f, 0.03f, 0.08f, 0.004f, 0.005f), new Vector3(0.3f, 0.795f, 0.07f), MHex("jar_glass", "#c9d6c8"));
                Cyl(v, "Brush", new Vector3(0.29f, 0.88f, 0.07f), 0.01f, 0.2f, M("mapleD"), new Vector3(0f, 0f, 10f));
                Cyl(v, "Brush", new Vector3(0.31f, 0.88f, 0.07f), 0.01f, 0.2f, M("mustard"), new Vector3(0f, 0f, -8f));
                Part(v, PrimitiveType.Quad, "CanvasQuad", new Vector3(0f, 1.12f, 0.085f), new Vector3(0.66f, 0.52f, 1f),
                    Mat("canvas", LayoutMath.Hex("#f6ecd8"), smooth: 0.05f), new Vector3(-4.6f, 180f, 0f), false);
            }

            /// <summary>baroque_vanity_stool: 둥근 천 좌판 + 조각 테 + 깎은 다리 넷. 팔레트(Palette)는 윗면 0.53 위.</summary>
            void Stool(Transform v)
            {
                var wood = MHex("stool_wood", "#845843");
                var leg = Baluster(0.42f, 0.03f);
                for (int i = 0; i < 4; i++)
                {
                    float a = i * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                    Lathe(v, "Leg", "stool_leg", leg, new Vector3(Mathf.Cos(a) * 0.14f, 0f, Mathf.Sin(a) * 0.14f), wood);
                }
                Cyl(v, "Apron", new Vector3(0f, 0.42f, 0f), 0.38f, 0.05f, wood);
                Lathe(v, "Seat", "stool_seat", V(0f, 0f, 0.2f, 0f, 0.205f, 0.04f, 0.19f, 0.08f, 0.13f, 0.1f, 0f, 0.105f), new Vector3(0f, 0.425f, 0f), StoolCushion);
                Ring(v, "SeatTrim", 0.2f, 0.01f, new Vector3(0f, 0.445f, 0f), Gold);
                Cyl(v, "Palette", new Vector3(0f, 0.535f, 0f), 0.3f, 0.012f, M("creamW"));
            }

            /// <summary>실내 스탠드(FBX 없음): 계단형 받침 + 놋쇠 기둥 + 빈 천 갓(전구·빛은 갓 안).</summary>
            void FloorLamp(Transform v)
            {
                Lathe(v, "Base", "lamp_base", V(0f, 0f, 0.2f, 0f, 0.2f, 0.03f, 0.15f, 0.05f, 0.08f, 0.09f, 0.03f, 0.12f, 0f, 0.12f), Vector3.zero, M("woodD"));
                Cyl(v, "Pole", new Vector3(0f, 0.86f, 0f), 0.032f, 1.5f, M("brass"));
                Sph(v, "Knob", new Vector3(0f, 0.8f, 0f), Vector3.one * 0.06f, M("brass"));
                Cyl(v, "Harp", new Vector3(0f, 1.62f, 0f), 0.012f, 0.24f, M("brass"));
                Lathe(v, "Shade", "lamp_shade", Shade(0.25f, 0.15f, 0.32f, 0.01f), new Vector3(0f, 1.56f, 0f), M("plaster"), default, null, true, false);
                Ring(v, "ShadeTrimBottom", 0.25f, 0.012f, new Vector3(0f, 1.56f, 0f), M("mustard"));
                Ring(v, "ShadeTrimTop", 0.15f, 0.008f, new Vector3(0f, 1.88f, 0f), M("mustard"));
                Sph(v, "Bulb", new Vector3(0f, 1.66f, 0f), Vector3.one * 0.12f, Mat("bulb", LayoutMath.Hex("#fff0c4"), emissive: true), false);
            }

            /// <summary>여행 트렁크(FBX 없음): 가죽 끈·놋쇠 모서리, 윗면 평평 0.70(책 더미가 0.71에 놓임).</summary>
            void Trunk(Transform v)
            {
                Box(v, "Body", new Vector3(0f, 0.3f, 0f), new Vector3(1.0f, 0.56f, 0.56f), Leather);
                Box(v, "BodyPanel", new Vector3(0f, 0.3f, 0f), new Vector3(0.9f, 0.46f, 0.565f), Mahogany);
                Box(v, "Lid", new Vector3(0f, 0.64f, 0f), new Vector3(1.04f, 0.12f, 0.6f), Leather);
                Box(v, "LidSeam", new Vector3(0f, 0.585f, 0f), new Vector3(1.045f, 0.015f, 0.605f), M("brass"));
                var strap = MHex("strap", "#4a2b1c");
                foreach (var x in new[] { -0.3f, 0.3f })
                {
                    Box(v, "Strap", new Vector3(x, 0.355f, 0f), new Vector3(0.07f, 0.71f, 0.615f), strap);
                    Box(v, "Buckle", new Vector3(x, 0.5f, 0.31f), new Vector3(0.08f, 0.06f, 0.01f), M("brass"));
                }
                foreach (var sx in new[] { -1f, 1f })
                    foreach (var sz in new[] { -1f, 1f })
                        foreach (var y in new[] { 0.04f, 0.67f })
                            Box(v, "Corner", new Vector3(sx * 0.5f, y, sz * 0.28f), new Vector3(0.07f, 0.07f, 0.07f), M("brass"));
                Box(v, "Lock", new Vector3(0f, 0.57f, 0.31f), new Vector3(0.1f, 0.1f, 0.02f), M("brass"));
                foreach (var sx in new[] { -1f, 1f })
                    Ring(v, "Handle", 0.06f, 0.012f, new Vector3(sx * 0.51f, 0.42f, 0f), strap, new Vector3(0f, 0f, 90f));
            }

            // ---------------------------------------------------------------- fixtures

            /// <summary>ornate_stone_fireplace: 벽돌(테라코타) + 크림 돌 블록 + 조각 원목 선반. Breast/Chimney/ChimneyCap은 FBX 교체 후에도 남음.</summary>
            void FireplaceVisual(FurnitureInstance fi, Transform v)
            {
                var dark = FireTile;
                BoxW(v, "Hearth", new Vector3(5.1f, 0.04f, -2.0f), new Vector3(0.72f, 0.08f, 2.25f), StoneBlock);
                BoxW(v, "Pier_A", new Vector3(5.64f, 0.54f, -2.76f), new Vector3(0.72f, 1.08f, 0.48f), Brick);
                BoxW(v, "Pier_B", new Vector3(5.64f, 0.54f, -1.24f), new Vector3(0.72f, 1.08f, 0.48f), Brick);
                foreach (var z in new[] { -2.76f, -1.24f })
                {
                    BoxW(v, "PierBase", new Vector3(5.62f, 0.1f, z), new Vector3(0.78f, 0.2f, 0.54f), StoneBlock);
                    BoxW(v, "PierCap", new Vector3(5.62f, 1.04f, z), new Vector3(0.78f, 0.1f, 0.54f), StoneBlock);
                }
                BoxW(v, "Lintel", new Vector3(5.62f, 1.24f, -2.0f), new Vector3(0.76f, 0.32f, 2.0f), StoneBlock);
                BoxW(v, "Keystone", new Vector3(5.24f, 1.2f, -2.0f), new Vector3(0.04f, 0.3f, 0.24f), StoneBlock);
                BoxW(v, "FireboxBack", new Vector3(5.96f, 0.5f, -2.0f), new Vector3(0.08f, 1.0f, 1.06f), dark);
                BoxW(v, "FireboxFloor", new Vector3(5.7f, 0.08f, -2.0f), new Vector3(0.6f, 0.04f, 1.06f), dark);
                foreach (var z in new[] { -2.5f, -1.5f })
                    BoxW(v, "FireboxCheek", new Vector3(5.75f, 0.5f, z), new Vector3(0.5f, 1.0f, 0.04f), dark);
                // 장작 받침 쇠
                foreach (var z in new[] { -2.25f, -1.75f })
                    BoxW(v, "Andiron", new Vector3(5.6f, 0.16f, z), new Vector3(0.36f, 0.04f, 0.04f), M("iron"));
                // 맨틀: 조각 원목 + 받침 + 가운데 금장
                BoxW(v, "Mantel", new Vector3(5.22f, 1.46f, -2.0f), new Vector3(0.5f, 0.12f, 2.36f), CarvedWood);
                BoxW(v, "MantelMolding", new Vector3(5.3f, 1.38f, -2.0f), new Vector3(0.4f, 0.05f, 2.2f), M("woodD"));
                foreach (var z in new[] { -3.0f, -1.0f })
                    BoxW(v, "Corbel", new Vector3(5.3f, 1.3f, z), new Vector3(0.3f, 0.14f, 0.12f), CarvedWood);
                var orn = Sph(v, "MantelOrnament", Vector3.zero, new Vector3(0.03f, 0.1f, 0.26f), Gold);
                orn.transform.position = new Vector3(4.97f, 1.46f, -2.0f);
                BoxW(v, "Breast", new Vector3(5.7f, 2.5f, -2.0f), new Vector3(0.6f, 2.15f, 1.76f), Brick);
                BoxW(v, "BreastTrim", new Vector3(5.69f, 1.6f, -2.0f), new Vector3(0.64f, 0.1f, 1.82f), StoneBlock);
                // 풍경화 액자(FBX 교체 때는 landscape_frame_center로 바뀜)
                BoxW(v, "Painting", new Vector3(5.37f, 2.55f, -2.0f), new Vector3(0.07f, 0.95f, 1.25f), Gold);
                BoxW(v, "PaintingCanvas", new Vector3(5.33f, 2.55f, -2.0f), new Vector3(0.02f, 0.75f, 1.05f), MHex("painting_sky", "#c9b48a"), false);
                BoxW(v, "PaintingHills", new Vector3(5.32f, 2.36f, -2.0f), new Vector3(0.012f, 0.3f, 1.05f), MHex("painting_hills", "#8a8a54"), false);
                BoxW(v, "Chimney", new Vector3(6.1f, WH + 0.75f, -2.0f), new Vector3(0.8f, 1.0f, 0.8f), Brick);
                BoxW(v, "ChimneyCap", new Vector3(6.1f, WH + 1.3f, -2.0f), new Vector3(0.95f, 0.12f, 0.95f), StoneBlock);
            }

            /// <summary>주방 카운터(FBX 없음): 판 문 수납장 + 원목 상판(0.93) + 싱크 + 무쇠 화덕. OvenDoor(아래 경첩)/Window 유지.</summary>
            void KitchenVisual(Transform v)
            {
                var olive = M("olive");
                var oliveD = M("oliveD");
                var top = TableTop;
                var brass = M("brass");
                const float zFront = -4.30f;
                // 구간: 수납장 [4.45,5.95], 화덕 [3.35,4.45], 싱크 [2.3,3.35], 수납장 [1.55,2.3]
                foreach (var (a, b) in new[] { (4.45f, 5.95f), (2.3f, 3.35f), (1.55f, 2.3f) })
                {
                    float w = b - a, c = (a + b) * 0.5f;
                    BoxW(v, "Cabinet", new Vector3(c, 0.47f, -4.67f), new Vector3(w, 0.78f, 0.66f), olive);
                    BoxW(v, "Plinth", new Vector3(c, 0.04f, -4.69f), new Vector3(w - 0.04f, 0.08f, 0.6f), oliveD);
                    int doors = Mathf.Max(1, Mathf.RoundToInt(w / 0.5f));
                    float dw = w / doors;
                    for (int i = 0; i < doors; i++)
                    {
                        float dc = a + dw * (i + 0.5f);
                        BoxW(v, "Drawer", new Vector3(dc, 0.74f, zFront - 0.02f), new Vector3(dw - 0.05f, 0.14f, 0.025f), olive);
                        BoxW(v, "DrawerPull", new Vector3(dc, 0.74f, zFront), new Vector3(0.1f, 0.02f, 0.02f), brass);
                        BoxW(v, "Door", new Vector3(dc, 0.38f, zFront - 0.02f), new Vector3(dw - 0.05f, 0.5f, 0.025f), olive);
                        BoxW(v, "DoorPanel", new Vector3(dc, 0.38f, zFront - 0.005f), new Vector3(dw - 0.17f, 0.36f, 0.01f), oliveD);
                        var knob = Sph(v, "Knob", Vector3.zero, Vector3.one * 0.035f, brass);
                        knob.transform.position = new Vector3(dc + (i % 2 == 0 ? 1f : -1f) * (dw * 0.5f - 0.07f), 0.5f, zFront + 0.01f);
                    }
                }
                BoxW(v, "Counter_R", new Vector3((1.55f + 3.35f) * 0.5f, 0.895f, -4.64f), new Vector3(3.35f - 1.55f + 0.04f, 0.07f, 0.72f), top);
                BoxW(v, "Counter_L", new Vector3((4.45f + 5.95f) * 0.5f, 0.895f, -4.64f), new Vector3(5.95f - 4.45f + 0.04f, 0.07f, 0.72f), top);
                // 싱크: 크림 도자기 개수대(테두리 + 안쪽 어두운 바닥) + 놋쇠 수전
                var ceramic = M("creamW");
                BoxW(v, "Sink", new Vector3(2.85f, 0.9f, -4.64f), new Vector3(0.7f, 0.08f, 0.46f), ceramic);
                BoxW(v, "SinkBasin", new Vector3(2.85f, 0.935f, -4.64f), new Vector3(0.58f, 0.01f, 0.34f), MHex("sink_basin", "#cfc2ad"), false);
                BoxW(v, "SinkApron", new Vector3(2.85f, 0.76f, zFront - 0.01f), new Vector3(0.7f, 0.22f, 0.04f), ceramic);
                CylW(v, "Faucet", new Vector3(2.85f, 1.06f, -4.92f), 0.036f, 0.32f, brass);
                CylW(v, "FaucetSpout", new Vector3(2.85f, 1.21f, -4.82f), 0.03f, 0.22f, brass, new Vector3(90f, 0f, 0f));
                foreach (var dx in new[] { -0.1f, 0.1f })
                    CylW(v, "FaucetTap", new Vector3(2.85f + dx, 0.97f, -4.9f), 0.045f, 0.05f, brass);
                // 벽 타일: 크림 바탕 + 줄눈
                BoxW(v, "Backsplash", new Vector3(3.75f, 1.27f, -4.985f), new Vector3(4.4f, 0.72f, 0.02f), MHex("tile", "#f3ead6"), false);
                var grout = MHex("tile_grout", "#d8c8ab");
                for (int r = 1; r < 4; r++)
                    BoxW(v, "Grout", new Vector3(3.75f, 0.91f + r * 0.18f, -4.973f), new Vector3(4.4f, 0.008f, 0.004f), grout, false);
                for (float x = 1.65f; x < 5.95f; x += 0.18f)
                    BoxW(v, "Grout", new Vector3(x, 1.27f, -4.973f), new Vector3(0.008f, 0.72f, 0.004f), grout, false);

                // 오븐(무쇠 화덕)
                var iron = M("iron");
                BoxW(v, "Stove", new Vector3(3.9f, 0.45f, -4.66f), new Vector3(1.1f, 0.86f, 0.7f), iron);
                BoxW(v, "StoveTop", new Vector3(3.9f, 0.9f, -4.66f), new Vector3(1.16f, 0.05f, 0.74f), MHex("stove_top", "#3c3531"));
                BoxW(v, "StoveBack", new Vector3(3.9f, 1.02f, -4.98f), new Vector3(1.16f, 0.2f, 0.06f), iron);
                BoxW(v, "StoveRail", new Vector3(3.9f, 0.8f, zFront + 0.06f), new Vector3(1.04f, 0.025f, 0.025f), brass);
                foreach (var dx in new[] { -0.53f, 0.53f })
                    BoxW(v, "RailBracket", new Vector3(3.9f + dx, 0.8f, zFront + 0.03f), new Vector3(0.025f, 0.025f, 0.07f), brass);
                foreach (var dx in new[] { -0.36f, -0.12f, 0.12f, 0.36f })
                    CylW(v, "StoveKnob", new Vector3(3.9f + dx, 0.73f, zFront + 0.02f), 0.05f, 0.03f, brass, new Vector3(90f, 0f, 0f));
                BoxW(v, "StoveFoot", new Vector3(3.9f, 0.025f, -4.66f), new Vector3(1.0f, 0.05f, 0.6f), iron);
                foreach (var dx in new[] { -0.25f, 0.25f })
                {
                    CylW(v, "Burner", new Vector3(3.9f + dx, 0.935f, -4.66f), 0.28f, 0.02f, MHex("burner", "#1a1614"));
                    var ring = Ring(v, "BurnerRing", 0.11f, 0.012f, Vector3.zero, M("iron"));
                    ring.transform.position = new Vector3(3.9f + dx, 0.947f, -4.66f);
                }
                // 오븐 문: 아래 경첩 피벗(X축으로 열림)
                var door = new GameObject("OvenDoor").transform;
                door.SetParent(v, false);
                door.position = new Vector3(3.9f, 0.14f, zFront);
                Box(door, "Panel", new Vector3(0f, 0.27f, 0f), new Vector3(0.84f, 0.54f, 0.04f), MHex("oven_door", "#3a322d"));
                Box(door, "Window", new Vector3(0f, 0.3f, 0.022f), new Vector3(0.5f, 0.24f, 0.01f), MHex("oven_window", "#2a1d16"), default, false);
                Box(door, "WindowFrame", new Vector3(0f, 0.3f, 0.02f), new Vector3(0.56f, 0.3f, 0.008f), brass, default, false);
                Box(door, "Handle", new Vector3(0f, 0.5f, 0.05f), new Vector3(0.6f, 0.035f, 0.035f), brass);
                foreach (var dx in new[] { -0.28f, 0.28f })
                    Box(door, "HandlePost", new Vector3(dx, 0.5f, 0.03f), new Vector3(0.025f, 0.025f, 0.04f), brass);

                // 벽 선반 2단(받침대) + 양념 병 5개 + 접시
                var shelfWood = M("woodD");
                foreach (var y in new[] { 2.0f, 2.6f })
                {
                    BoxW(v, "Shelf", new Vector3(5.05f, y, -4.84f), new Vector3(1.75f, 0.05f, 0.32f), shelfWood);
                    foreach (var x in new[] { 4.35f, 5.75f })
                        BoxW(v, "ShelfBracket", new Vector3(x, y - 0.1f, -4.9f), new Vector3(0.04f, 0.16f, 0.18f), shelfWood);
                }
                string[] lids = { "mapleD", "olive", "mustard", "maple", "oliveD" };
                for (int i = 0; i < 5; i++)
                {
                    float x = 5.75f - i * 0.3f;
                    LatheW(v, "Jar", "spice_jar", V(0f, 0f, 0.075f, 0f, 0.08f, 0.04f, 0.08f, 0.17f, 0.06f, 0.2f, 0f, 0.2f), new Vector3(x, 2.025f, -4.84f), M("creamW"));
                    CylW(v, "JarLid", new Vector3(x, 2.245f, -4.84f), 0.13f, 0.04f, M(lids[i]));
                }
                foreach (var x in new[] { 4.5f, 4.85f })
                {
                    var plate = Cyl(v, "Plate", Vector3.zero, 0.3f, 0.02f, M("creamW"), new Vector3(78f, 0f, 0f));
                    plate.transform.position = new Vector3(x, 2.79f, -4.93f);
                }
                LatheW(v, "Crock", "crock", Cup(0.09f, 0.1f, 0.2f, 0.01f, 0.01f), new Vector3(5.5f, 2.625f, -4.84f), M("terra"));
            }

            /// <summary>ornate_writing_desk: 짙은 마호가니 + 금 테 서랍, 녹색 가죽 상판. 윗면 0.81. Corkboard/WallShelf 유지(교체 후에도 남음).</summary>
            void DeskVisual(FurnitureInstance fi, Transform v)
            {
                var wood = DeskWood;
                var brass = Gold;
                BoxW(v, "Top", new Vector3(-3.05f, 0.785f, -4.62f), new Vector3(1.8f, 0.05f, 0.72f), wood);
                BoxW(v, "TopEdge", new Vector3(-3.05f, 0.755f, -4.62f), new Vector3(1.84f, 0.02f, 0.75f), MahoganyD);
                BoxW(v, "Leather", new Vector3(-3.05f, 0.8105f, -4.6f), new Vector3(1.2f, 0.002f, 0.46f), DeskLeather, false);
                foreach (var x in new[] { -3.65f, -2.45f })
                {
                    BoxW(v, "Drawers", new Vector3(x, 0.4f, -4.64f), new Vector3(0.5f, 0.66f, 0.66f), wood);
                    for (int i = 0; i < 3; i++)
                    {
                        float y = 0.18f + i * 0.21f;
                        BoxW(v, "DrawerFront", new Vector3(x, y, -4.3f), new Vector3(0.44f, 0.18f, 0.02f), DeskPanel);
                        var knob = Sph(v, "DrawerKnob", Vector3.zero, Vector3.one * 0.035f, brass);
                        knob.transform.position = new Vector3(x, y, -4.285f);
                    }
                    foreach (var dx in new[] { -0.2f, 0.2f })
                        LatheW(v, "Foot", "desk_foot", V(0f, 0f, 0.035f, 0f, 0.045f, 0.03f, 0.04f, 0.07f, 0f, 0.07f), new Vector3(x + dx, 0f, -4.36f), MahoganyD);
                }
                BoxW(v, "CenterDrawer", new Vector3(-3.05f, 0.7f, -4.3f), new Vector3(0.66f, 0.08f, 0.02f), DeskPanel);
                BoxW(v, "ModestyPanel", new Vector3(-3.05f, 0.45f, -4.94f), new Vector3(0.7f, 0.5f, 0.03f), wood);
                BoxW(v, "Corkboard", new Vector3(-3.05f, 2.05f, -4.97f), new Vector3(1.45f, 0.95f, 0.04f), MHex("cork", "#b98a58"));
                BoxW(v, "WallShelf", new Vector3(-3.05f, 2.75f, -4.86f), new Vector3(1.6f, 0.05f, 0.26f), M("woodD"));
                // 책상 스탠드(golden_dome_table_lamp 느낌): 놋쇠 받침·기둥 + 돔 갓, 빛은 갓 아래(-2.72, 1.25, -4.55)
                LatheW(v, "LampBase", "desk_lampbase", V(0f, 0f, 0.1f, 0f, 0.1f, 0.015f, 0.05f, 0.04f, 0f, 0.04f), new Vector3(-2.55f, 0.81f, -4.8f), brass);
                CylW(v, "LampArm", new Vector3(-2.6f, 1.08f, -4.72f), 0.022f, 0.52f, brass, new Vector3(-20f, 0f, 14f));
                LatheW(v, "LampShade", "desk_lampshade", V(0.15f, 0f, 0.14f, 0.07f, 0.09f, 0.13f, 0.02f, 0.16f, 0f, 0.16f, 0f, 0.15f, 0.07f, 0.11f, 0.13f, 0.01f, 0.15f, 0f),
                    new Vector3(-2.72f, 1.27f, -4.6f), brass);
                Ring(v, "LampShadeRim", 0.15f, 0.01f, Vector3.zero, M("mustard")).transform.position = new Vector3(-2.72f, 1.27f, -4.6f);

                var dl = L.lighting?.deskLampUnity;
                if (dl != null)
                    AddLight(fi.transform, "Light_DeskLamp", LayoutMath.V3(dl.position), LayoutMath.Hex(dl.color), dl.distance, 1.6f,
                        FurnitureLight.Role.DeskLamp, worldSpace: true);
            }

            /// <summary>ornate_wooden_bookshelf: 마호가니 판재, 위 코니스·아래 받침, 금장. 선반 높이와 PullBook 유지.</summary>
            void BookshelfVisual(Transform v)
            {
                const float x0 = -5.85f, x1 = -4.3f, z = -4.76f;
                float c = (x0 + x1) * 0.5f, w = x1 - x0;
                var wood = Mahogany;
                var dark = MahoganyD;
                BoxW(v, "Side_A", new Vector3(x0 + 0.04f, 1.3f, z), new Vector3(0.08f, 2.6f, 0.48f), wood);
                BoxW(v, "Side_B", new Vector3(x1 - 0.04f, 1.3f, z), new Vector3(0.08f, 2.6f, 0.48f), wood);
                foreach (var x in new[] { x0 + 0.04f, x1 - 0.04f })
                {
                    BoxW(v, "Pilaster", new Vector3(x, 1.3f, z + 0.25f), new Vector3(0.11f, 2.3f, 0.03f), dark);
                    var g = Sph(v, "PilasterOrnament", Vector3.zero, new Vector3(0.07f, 0.12f, 0.03f), Gold);
                    g.transform.position = new Vector3(x, 2.3f, z + 0.27f);
                }
                BoxW(v, "Back", new Vector3(c, 1.3f, -4.99f), new Vector3(w - 0.1f, 2.55f, 0.02f), wood);
                var ys = new[] { 0.06f, 0.6f, 1.12f, 1.64f, 2.16f, 2.6f };
                foreach (var y in ys) BoxW(v, "Shelf", new Vector3(c, y, z), new Vector3(w, 0.05f, 0.48f), dark);
                BoxW(v, "Plinth", new Vector3(c, 0.05f, z + 0.01f), new Vector3(w + 0.06f, 0.1f, 0.52f), dark);
                BoxW(v, "Cornice", new Vector3(c, 2.66f, z + 0.02f), new Vector3(w + 0.12f, 0.1f, 0.56f), dark);
                BoxW(v, "Crown", new Vector3(c, 2.76f, z), new Vector3(w * 0.5f, 0.1f, 0.06f), dark);
                var crest = Sph(v, "CrownOrnament", Vector3.zero, new Vector3(0.3f, 0.14f, 0.05f), Gold);
                crest.transform.position = new Vector3(c, 2.76f, z + 0.04f);
                string[] bookHex = { "#5d241a", "#623c1f", "#3e180d", "#7d4125", "#6b6e3a", "#b8572f", "#d3a148", "#e9d6b2" };
                var rng = new System.Random(7);
                for (int s = 0; s < 5; s++)
                {
                    float x = x0 + 0.1f;
                    while (x < x1 - 0.15f)
                    {
                        float bw = 0.06f + (float)rng.NextDouble() * 0.08f;
                        float bh = 0.3f + (float)rng.NextDouble() * 0.14f;
                        int k = rng.Next(bookHex.Length);
                        BoxW(v, "Books", new Vector3(x + bw * 0.5f, ys[s] + 0.025f + bh * 0.5f, z + 0.01f),
                            new Vector3(bw - 0.008f, bh, 0.26f), MHex("book_" + k, bookHex[k]));
                        x += bw + 0.008f;
                        if (rng.NextDouble() < 0.07) x += 0.12f; // 가끔 빈 자리
                    }
                }
                // 꺼내 보는 책(움직이는 부품)
                var pull = BoxW(v, "PullBook", new Vector3(-5.05f, 1.12f + 0.025f + 0.21f, -4.75f), new Vector3(0.075f, 0.42f, 0.28f), M("orange"));
                pull.transform.SetAsLastSibling();
            }

            /// <summary>창가 벤치(FBX 없음): 판 문 원목 받침 + 녹색 다마스크 쿠션(윗면 0.62) + 양끝 쿠션.</summary>
            void WindowSeatVisual(Transform v)
            {
                var wood = M("woodM");
                var dark = M("woodD");
                BoxW(v, "Bench", new Vector3(-0.4f, 0.27f, -4.7f), new Vector3(2.7f, 0.46f, 0.6f), wood);
                BoxW(v, "Plinth", new Vector3(-0.4f, 0.03f, -4.68f), new Vector3(2.66f, 0.06f, 0.6f), dark);
                BoxW(v, "Seatboard", new Vector3(-0.4f, 0.52f, -4.69f), new Vector3(2.74f, 0.04f, 0.64f), dark);
                for (int i = 0; i < 3; i++)
                {
                    float x = -1.75f + 0.45f + i * 0.9f;
                    BoxW(v, "Panel", new Vector3(x, 0.29f, -4.395f), new Vector3(0.74f, 0.32f, 0.02f), Mahogany);
                }
                BoxW(v, "Cushion", new Vector3(-0.4f, 0.58f, -4.7f), new Vector3(2.66f, 0.08f, 0.58f), Damask);
                CylW(v, "CushionPiping", new Vector3(-0.4f, 0.58f, -4.41f), 0.025f, 2.66f, M("oliveD"), new Vector3(0f, 0f, 90f));
                foreach (var (x, mat) in new[] { (-1.5f, M("maple")), (0.7f, M("mustard")) })
                {
                    var pillow = Sph(v, "Pillow", Vector3.zero, new Vector3(0.42f, 0.36f, 0.16f), mat);
                    pillow.transform.position = new Vector3(x, 0.8f, -4.9f);
                    pillow.transform.localRotation = Quaternion.Euler(-12f, x < 0 ? 8f : -8f, 0f);
                }
            }

            void AppleCrateVisual(Transform v)
            {
                var slat = M("woodM");
                foreach (var (x, z) in new[] { (-0.23f, -0.18f), (0.23f, -0.18f), (-0.23f, 0.18f), (0.23f, 0.18f) })
                    Box(v, "Post", new Vector3(x, 0.14f, z), new Vector3(0.04f, 0.28f, 0.04f), M("woodD"));
                for (int i = 0; i < 2; i++)
                {
                    float y = 0.07f + i * 0.13f;
                    foreach (var s in new[] { -1f, 1f })
                    {
                        Box(v, "Slat", new Vector3(0f, y, 0.195f * s), new Vector3(0.5f, 0.09f, 0.015f), slat);
                        Box(v, "Slat", new Vector3(0.245f * s, y, 0f), new Vector3(0.015f, 0.09f, 0.4f), slat);
                    }
                }
                Box(v, "Bottom", new Vector3(0f, 0.015f, 0f), new Vector3(0.48f, 0.02f, 0.38f), slat);
                Box(v, "Crate", new Vector3(0f, 0.12f, 0f), new Vector3(0.46f, 0.2f, 0.36f), MHex("crate_inside", "#5a3a26"));
                var red = MHex("apple_red", "#c0392b");
                for (int i = 0; i < 9; i++)
                {
                    var apple = Sph(v, "Apple", new Vector3(0.16f - (i % 3) * 0.16f + (i / 3 == 1 ? 0.05f : 0f), 0.27f + (i % 2) * 0.02f, -0.12f + (i / 3) * 0.12f), Vector3.one * 0.13f,
                        i % 4 != 0 ? red : M("sage"));
                    Cyl(apple.transform, "Stem", new Vector3(0f, 0.5f, 0f), 0.08f, 0.2f, M("woodD"), default, false);
                }
            }
        }
    }
}
