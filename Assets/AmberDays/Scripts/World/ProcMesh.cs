using System.Collections.Generic;
using UnityEngine;

namespace AmberDays.World
{
    /// <summary>재생 중에 쓰는 작은 절차적 메시(불꽃 원뿔, 화구 고리).</summary>
    public static class ProcMesh
    {
        static readonly Dictionary<string, Mesh> cache = new Dictionary<string, Mesh>();

        /// <summary>바닥이 원점인 원뿔(반지름 r, 높이 h).</summary>
        public static Mesh Cone(float r, float h, int seg)
        {
            var key = $"cone{r}_{h}_{seg}";
            if (cache.TryGetValue(key, out var m)) return m;
            var v = new List<Vector3>();
            var t = new List<int>();
            for (int i = 0; i < seg; i++)
            {
                float a0 = i / (float)seg * Mathf.PI * 2f, a1 = (i + 1) / (float)seg * Mathf.PI * 2f;
                var b0 = new Vector3(Mathf.Cos(a0) * r, 0f, Mathf.Sin(a0) * r);
                var b1 = new Vector3(Mathf.Cos(a1) * r, 0f, Mathf.Sin(a1) * r);
                int o = v.Count;
                v.Add(b0); v.Add(new Vector3(0f, h, 0f)); v.Add(b1);
                t.Add(o); t.Add(o + 1); t.Add(o + 2);
            }
            m = new Mesh { name = key };
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            cache[key] = m;
            return m;
        }

        /// <summary>XZ 평면의 고리(반지름 R, 굵기 r).</summary>
        public static Mesh Torus(float R, float r, int seg, int tube)
        {
            var key = $"torus{R}_{r}_{seg}_{tube}";
            if (cache.TryGetValue(key, out var m)) return m;
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var t = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                var c = new Vector3(Mathf.Cos(a) * R, 0f, Mathf.Sin(a) * R);
                for (int j = 0; j <= tube; j++)
                {
                    float b = j / (float)tube * Mathf.PI * 2f;
                    var dir = new Vector3(Mathf.Cos(a) * Mathf.Cos(b), Mathf.Sin(b), Mathf.Sin(a) * Mathf.Cos(b));
                    v.Add(c + dir * r);
                    n.Add(dir);
                }
            }
            for (int i = 0; i < seg; i++)
                for (int j = 0; j < tube; j++)
                {
                    int a = i * (tube + 1) + j, b = a + tube + 1;
                    t.Add(a); t.Add(a + 1); t.Add(b);
                    t.Add(b); t.Add(a + 1); t.Add(b + 1);
                }
            m = new Mesh { name = key };
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            cache[key] = m;
            return m;
        }

        public static GameObject MeshObject(string name, Mesh mesh, Material mat, Transform parent, bool shadows = false)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        /// <summary>충돌체 없는 기본 도형.</summary>
        public static GameObject Primitive(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, bool shadows = true)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        /// <summary>URP Lit 단색 머티리얼(재생 중 생성).</summary>
        public static Material Lit(Color c, float smooth = 0.2f)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            return m;
        }
    }
}
