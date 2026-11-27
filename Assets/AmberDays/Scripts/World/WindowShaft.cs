using UnityEngine;

namespace AmberDays.World
{
    /// <summary>
    /// 창문 빛줄기: 창 사각형 네 모서리를 빛 방향으로 바닥(y=0.02)까지 투영한 옆면 4장.
    /// 정점 색은 창 쪽 (.15,.11,.06) → 바닥 쪽 0. 가산 혼합 머티리얼(AmberDays/Additive)로 그림.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class WindowShaft : MonoBehaviour
    {
        [Tooltip("창 사각형 모서리(월드). 순서대로 이어진 네 점")]
        public Vector3[] corners = new Vector3[4];
        [Tooltip("프로토타입 (.15,.11,.06). 프로토타입은 톤매핑을 거치지 않아 같은 밝기로 보이도록 1.5배")]
        public Color topColor = new Color(0.225f, 0.165f, 0.09f, 1f);

        Mesh mesh;

        void EnsureMesh()
        {
            if (mesh != null) return;
            mesh = new Mesh { name = "WindowShaft" };
            mesh.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }

        public void Rebuild(Vector3 lightDir)
        {
            if (corners == null || corners.Length != 4) return;
            EnsureMesh();
            float dy = Mathf.Max(0.08f, -lightDir.y);
            var v = new Vector3[16];
            var c = new Color[16];
            var t = new int[24];
            for (int i = 0; i < 4; i++)
            {
                var a = corners[i];
                var b = corners[(i + 1) % 4];
                var qa = a + lightDir * ((a.y - 0.02f) / dy);
                var qb = b + lightDir * ((b.y - 0.02f) / dy);
                int o = i * 4;
                v[o] = transform.InverseTransformPoint(a);
                v[o + 1] = transform.InverseTransformPoint(b);
                v[o + 2] = transform.InverseTransformPoint(qb);
                v[o + 3] = transform.InverseTransformPoint(qa);
                c[o] = c[o + 1] = topColor;
                c[o + 2] = c[o + 3] = new Color(0f, 0f, 0f, 1f);
                int k = i * 6;
                t[k] = o; t[k + 1] = o + 1; t[k + 2] = o + 2;
                t[k + 3] = o; t[k + 4] = o + 2; t[k + 5] = o + 3;
            }
            mesh.Clear();
            mesh.vertices = v;
            mesh.colors = c;
            mesh.triangles = t;
            mesh.RecalculateBounds();
        }
    }
}
