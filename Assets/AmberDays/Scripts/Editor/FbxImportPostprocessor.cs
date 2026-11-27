using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace AmberDays.EditorTools
{
    /// <summary>
    /// Art/Models 아래 FBX·텍스처 임포트 설정 (HANDOFF 5-1 #2).
    /// - 이 묶음은 이미 m 단위·Y-up: Scale Factor 1, Convert Units 끔, Bake Axis Conversion 끔
    /// - 안전장치: 높이가 기대 크기의 10배 이상이면 0.01을 적용하고 경고 로그
    /// - 머티리얼은 URP Lit, 같은 폴더의 &lt;이름&gt;_BaseColor/_Normal 텍스처를 이름으로 연결
    /// - Read/Write 끔, Mesh Compression Low, _Normal 텍스처는 Normal map 타입
    /// </summary>
    public class FbxImportPostprocessor : AssetPostprocessor
    {
        public const string ModelsRoot = "Assets/AmberDays/Art/Models/";

        public override uint GetVersion() => 1;

        static bool InModels(string path) => path.Replace('\\', '/').StartsWith(ModelsRoot);

        void OnPreprocessModel()
        {
            if (!InModels(assetPath)) return;
            var mi = (ModelImporter)assetImporter;
            mi.globalScale = 1f;
            mi.useFileScale = false;          // Convert Units 끔
            mi.bakeAxisConversion = false;
            mi.isReadable = false;
            mi.meshCompression = ModelImporterMeshCompression.Low;
            mi.importCameras = false;
            mi.importLights = false;
            mi.importAnimation = false;
            mi.animationType = ModelImporterAnimationType.None;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
        }

        void OnPreprocessTexture()
        {
            if (!InModels(assetPath)) return;
            var ti = (TextureImporter)assetImporter;
            var name = Path.GetFileNameWithoutExtension(assetPath);
            if (name.EndsWith("_Normal"))
            {
                ti.textureType = TextureImporterType.NormalMap;
                ti.sRGBTexture = false;
            }
            else
            {
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = true;
            }
            ti.maxTextureSize = 2048;
            ti.mipmapEnabled = true;
        }

        void OnPreprocessMaterialDescription(MaterialDescription description, Material material, AnimationClip[] clips)
        {
            if (!InModels(assetPath)) return;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) return;
            material.shader = shader;
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", 0.25f);

            var dir = Path.GetDirectoryName(assetPath).Replace('\\', '/');
            var candidates = new[] { Path.GetFileNameWithoutExtension(assetPath), description.materialName }
                .Where(n => !string.IsNullOrEmpty(n)).Distinct();
            foreach (var n in candidates)
            {
                var basePath = $"{dir}/{n}_BaseColor.png";
                var normPath = $"{dir}/{n}_Normal.png";
                if (!File.Exists(basePath)) continue;

                context.DependsOnArtifact(basePath);
                var baseTex = AssetDatabase.LoadAssetAtPath<Texture2D>(basePath);
                if (baseTex != null)
                {
                    material.SetTexture("_BaseMap", baseTex);
                    material.SetColor("_BaseColor", Color.white);
                }
                if (File.Exists(normPath))
                {
                    context.DependsOnArtifact(normPath);
                    var normTex = AssetDatabase.LoadAssetAtPath<Texture2D>(normPath);
                    if (normTex != null)
                    {
                        material.SetTexture("_BumpMap", normTex);
                        material.EnableKeyword("_NORMALMAP");
                    }
                }
                return;
            }

            Debug.LogWarning($"[AmberDays] {assetPath}: '{description.materialName}'용 _BaseColor 텍스처를 찾지 못함");
        }

        void OnPostprocessModel(GameObject root)
        {
            if (!InModels(assetPath)) return;
            var fbx = Path.GetFileName(assetPath);
            var expected = FbxMappingTable.ExpectedHeight(fbx);
            if (expected <= 0f) return;
            var b = LocalBounds(root);
            if (b.size.y >= expected * 10f)
            {
                root.transform.localScale *= 0.01f;
                Debug.LogWarning($"[AmberDays] {fbx}: 높이 {b.size.y:0.###}m가 기대 {expected:0.###}m의 10배 이상 → 0.01 적용 (cm 단위로 판단)");
            }
        }

        /// <summary>루트 기준 메시 바운딩 박스.</summary>
        public static Bounds LocalBounds(GameObject root)
        {
            var inv = root.transform.worldToLocalMatrix;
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

        [MenuItem("Amber Days/FBX/Reimport Models", priority = 100)]
        public static void ReimportModels()
        {
            var guids = AssetDatabase.FindAssets("t:Model", new[] { ModelsRoot.TrimEnd('/') });
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var g in guids)
                    AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(g), ImportAssetOptions.ForceUpdate);
            }
            finally { AssetDatabase.StopAssetEditing(); }
            Debug.Log($"[AmberDays] FBX {guids.Length}개 다시 임포트");
        }

        /// <summary>임포트된 크기를 FBX_LIST/CSV 값과 비교해 로그로 남김(크기·축 확인용).</summary>
        [MenuItem("Amber Days/FBX/Log Model Sizes", priority = 101)]
        public static void LogModelSizes()
        {
            var sb = new StringBuilder("[AmberDays] FBX 크기 점검 (가로X × 깊이Z × 높이Y, m)\n");
            foreach (var g in AssetDatabase.FindAssets("t:Model", new[] { ModelsRoot.TrimEnd('/') }).OrderBy(AssetDatabase.GUIDToAssetPath))
            {
                var path = AssetDatabase.GUIDToAssetPath(g);
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var b = LocalBounds(go);
                var fbx = Path.GetFileName(path);
                var exp = FbxMappingTable.FbxSize(fbx);
                var mats = go.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m != null).ToList();
                bool textured = mats.Count > 0 && mats.All(m => m.shader.name == "Universal Render Pipeline/Lit" && m.GetTexture("_BaseMap") != null);
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "{0}: {1:0.###} × {2:0.###} × {3:0.###}  (CSV {4})  scale {5:0.###}  min.y {6:0.###}  center ({7:0.##},{8:0.##})  URP+tex {9}",
                    fbx, b.size.x, b.size.z, b.size.y, exp, go.transform.localScale.x, b.min.y, b.center.x, b.center.z, textured ? "OK" : "NO"));
            }
            Debug.Log(sb.ToString());
        }
    }

    /// <summary>fbx_mapping.csv 읽기(따옴표 안 쉼표 처리).</summary>
    public static class FbxMappingTable
    {
        public const string CsvPath = "Assets/AmberDays/Data/fbx_mapping.csv";

        public class Row
        {
            public Dictionary<string, string> cells = new Dictionary<string, string>();
            public string this[string key] => cells.TryGetValue(key, out var v) ? v : "";
        }

        public static List<Row> Load()
        {
            var rows = new List<Row>();
            if (!File.Exists(CsvPath)) return rows;
            var lines = File.ReadAllLines(CsvPath, Encoding.UTF8);
            if (lines.Length == 0) return rows;
            var header = Split(lines[0]);
            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                var cells = Split(lines[i]);
                var r = new Row();
                for (int c = 0; c < header.Count && c < cells.Count; c++) r.cells[header[c].Trim()] = cells[c].Trim();
                rows.Add(r);
            }
            return rows;
        }

        public static List<string> Split(string line)
        {
            var result = new List<string>();
            var sb = new StringBuilder();
            bool q = false;
            for (int i = 0; i < line.Length; i++)
            {
                char ch = line[i];
                if (ch == '"')
                {
                    if (q && i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; }
                    else q = !q;
                }
                else if (ch == ',' && !q) { result.Add(sb.ToString()); sb.Clear(); }
                else sb.Append(ch);
            }
            result.Add(sb.ToString());
            return result;
        }

        /// <summary>"0.827 × 0.815 × 1.05" → (W, D, H). 실패하면 null.</summary>
        public static Vector3? ParseSize(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            var parts = s.Split('×', 'x', 'X').Select(p => p.Trim()).ToArray();
            if (parts.Length != 3) return null;
            if (float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var w) &&
                float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var d) &&
                float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var h))
                return new Vector3(w, d, h);
            return null;
        }

        public static string FbxSize(string fbxFile) =>
            Load().FirstOrDefault(r => string.Equals(r["fbx_file"], fbxFile, System.StringComparison.OrdinalIgnoreCase))?["fbx_size_m (W×D×H)"] ?? "-";

        /// <summary>10배 안전장치 기준 높이: placeholder 높이(있으면) 아니면 FBX 목록 높이.</summary>
        public static float ExpectedHeight(string fbxFile)
        {
            foreach (var r in Load())
            {
                if (!string.Equals(r["fbx_file"], fbxFile, System.StringComparison.OrdinalIgnoreCase)) continue;
                var ph = ParseSize(r["placeholder_size_m (W×D×H)"]);
                if (ph.HasValue && ph.Value.z > 0.01f) return ph.Value.z;
                var fs = ParseSize(r["fbx_size_m (W×D×H)"]);
                if (fs.HasValue) return fs.Value.z;
            }
            return 0f;
        }
    }
}
