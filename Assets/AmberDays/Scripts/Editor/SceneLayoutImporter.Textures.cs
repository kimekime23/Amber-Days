using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace AmberDays.EditorTools
{
    /// <summary>
    /// 프로토타입 텍스처를 입힌 면(벽지, 마루, 러그, 주방 타일). 텍스처는 ProtoTextures가 그림.
    /// 벽지·마루·타일은 UV를 월드 좌표(m ÷ 반복 크기)로 줘서 벽 조각끼리 무늬가 이어짐.
    /// </summary>
    public static partial class SceneLayoutImporter
    {
        partial class Builder
        {
            Material TexMat(string name, Texture2D tex, bool alphaClip = false, float smooth = 0.08f)
            {
                var m = Mat(name, Color.white, smooth: smooth);
                m.SetTexture("_BaseMap", tex);
                m.SetTexture("_MainTex", tex);
                m.SetTextureScale("_BaseMap", Vector2.one);
                if (alphaClip)
                {
                    m.SetFloat("_AlphaClip", 1f);
                    m.SetFloat("_Cutoff", 0.5f);
                    m.EnableKeyword("_ALPHATEST_ON");
                    m.renderQueue = (int)RenderQueue.AlphaTest;
                }
                EditorUtility.SetDirty(m);
                return m;
            }

            /// <summary>네 꼭짓점(월드)으로 된 면 하나. normal 쪽에서 보이도록 감는 방향을 맞춤. 그림자는 받기만.</summary>
            static GameObject Surface(Transform parent, string name, Vector3[] corners, Vector2[] uvs, Vector3 normal, Material m)
            {
                var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(parent, false);
                var local = corners.Select(p => go.transform.InverseTransformPoint(p)).ToArray();
                var tris = new[] { 0, 1, 2, 0, 2, 3 };
                var n = Vector3.Cross(local[1] - local[0], local[2] - local[0]);
                if (Vector3.Dot(n, go.transform.InverseTransformDirection(normal)) < 0f) tris = new[] { 0, 2, 1, 0, 3, 2 };
                var mesh = new Mesh { name = name, vertices = local, uv = uvs, triangles = tris };
                mesh.RecalculateNormals();
                mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = m;
                r.shadowCastingMode = ShadowCastingMode.Off;
                return go;
            }

            /// <summary>가로(along 방향) a0~a1, 세로 y0~y1 면. 꼭짓점 = origin + along*u + up*y, UV = (u, y) ÷ tile.</summary>
            static GameObject WorldQuad(Transform parent, string name, Vector3 origin, Vector3 along, Vector3 up, float a0, float a1, float y0, float y1,
                float tile, Vector3 normal, Material m)
            {
                Vector3 P(float u, float y) => origin + along * u + up * y;
                Vector2 T(float u, float y) => new Vector2(u / tile, y / tile);
                return Surface(parent, name,
                    new[] { P(a0, y0), P(a1, y0), P(a1, y1), P(a0, y1) },
                    new[] { T(a0, y0), T(a1, y0), T(a1, y1), T(a0, y1) }, normal, m);
            }

            /// <summary>마루: 바닥 윗면 바로 위에 널판 텍스처(프로토타입 6 m 반복).</summary>
            void FloorPlanks(Transform parent)
            {
                var fl = L.room.floorUnity;
                var m = TexMat("floor_planks", ProtoTextures.Floor, smooth: 0.22f);
                WorldQuad(parent, "FloorPlanks", new Vector3(0f, 0.002f, 0f), Vector3.right, Vector3.forward,
                    fl.xMin, fl.xMax, fl.zMin, fl.zMax, ProtoTextures.FloorTile, Vector3.up, m);
            }

            /// <summary>벽 조각 안쪽 면에 벽지(1.25 m 반복). 방 바닥 범위 밖(모서리 두께)은 자름.</summary>
            void WallpaperBack(Transform parent, float u0, float u1, float y0, float y1)
            {
                var fl = L.room.floorUnity;
                u0 = Mathf.Max(u0, fl.xMin);
                u1 = Mathf.Min(u1, fl.xMax);
                if (u1 - u0 < 0.01f) return;
                WorldQuad(parent, "Wallpaper", new Vector3(0f, 0f, fl.zMin + 0.003f), Vector3.right, Vector3.up,
                    u0, u1, y0, y1, ProtoTextures.WallTile, Vector3.forward, TexMat("wallpaper", ProtoTextures.Wall));
            }

            void WallpaperSide(Transform parent, float u0, float u1, float y0, float y1)
            {
                var fl = L.room.floorUnity;
                u0 = Mathf.Max(u0, fl.zMin);
                u1 = Mathf.Min(u1, fl.zMax);
                if (u1 - u0 < 0.01f) return;
                WorldQuad(parent, "Wallpaper", new Vector3(fl.xMax - 0.003f, 0f, 0f), Vector3.forward, Vector3.up,
                    u0, u1, y0, y1, ProtoTextures.WallTile, Vector3.left, TexMat("wallpaper", ProtoTextures.Wall));
            }

            /// <summary>러그 한 장(평면, 텍스처 알파로 둥근 모서리·술 모양). round면 둥근 러그 텍스처.</summary>
            void RugQuad(Transform v, float w, float d, bool round)
            {
                var m = round ? TexMat("rug_round_tex", ProtoTextures.RoundRug, alphaClip: true, smooth: 0.02f)
                              : TexMat("rug_tex", ProtoTextures.Rug, alphaClip: true, smooth: 0.02f);
                float y = round ? 0.011f : 0.01f;
                Surface(v, "Rug",
                    new[] { V(v, -w / 2, y, -d / 2), V(v, w / 2, y, -d / 2), V(v, w / 2, y, d / 2), V(v, -w / 2, y, d / 2) },
                    new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) }, Vector3.up, m);
            }

            static Vector3 V(Transform t, float x, float y, float z) => t.TransformPoint(new Vector3(x, y, z));

            /// <summary>주방 벽 타일(0.5 m 반복). 기존 단색 판 앞면에 덧붙임.</summary>
            void KitchenTiles(Transform v, Vector3 center, float w, float h)
            {
                WorldQuad(v, "Tiles", new Vector3(0f, 0f, center.z + 0.011f), Vector3.right, Vector3.up,
                    center.x - w / 2, center.x + w / 2, center.y - h / 2, center.y + h / 2, ProtoTextures.KitchenTile, Vector3.forward,
                    TexMat("kitchen_tile", ProtoTextures.Tile, smooth: 0.5f));
            }
        }
    }
}
