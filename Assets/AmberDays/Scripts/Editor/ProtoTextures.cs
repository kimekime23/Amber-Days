using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace AmberDays.EditorTools
{
    /// <summary>
    /// 프로토타입(reference/index.html)의 canvas 텍스처를 그대로 옮겨 PNG로 저장:
    /// 벽지(Tex.wall), 마루(Tex.floor), 사각 러그(Tex.rug), 둥근 러그(Tex.round), 주방 타일(Tex.tile).
    /// 파일이 있으면 다시 그리지 않음(메뉴 Amber Days/Textures/Regenerate로 다시 그림).
    /// </summary>
    public static class ProtoTextures
    {
        public const string Dir = "Assets/AmberDays/Art/Textures/Generated";

        /// <summary>프로토타입 반복 크기(m): 벽지 1.25, 마루 6, 타일 0.5.</summary>
        public const float WallTile = 1.25f, FloorTile = 6f, KitchenTile = 0.5f;

        public static Texture2D Wall => Get("Proto_Wallpaper", 256, 256, true, DrawWall);
        public static Texture2D Floor => Get("Proto_FloorPlanks", 1024, 1024, true, DrawFloor);
        public static Texture2D Rug => Get("Proto_Rug", 512, 384, false, DrawRug);
        public static Texture2D RoundRug => Get("Proto_RoundRug", 256, 256, false, DrawRound);
        public static Texture2D Tile => Get("Proto_Tile", 128, 128, true, DrawTile);

        [MenuItem("Amber Days/Textures/Regenerate", priority = 120)]
        public static void Regenerate()
        {
            foreach (var n in new[] { "Proto_Wallpaper", "Proto_FloorPlanks", "Proto_Rug", "Proto_RoundRug", "Proto_Tile" })
                AssetDatabase.DeleteAsset($"{Dir}/{n}.png");
            _ = Wall; _ = Floor; _ = Rug; _ = RoundRug; _ = Tile;
            Debug.Log("[AmberDays] 프로토타입 텍스처 5종을 다시 그림 → 방을 다시 만들면 적용");
        }

        static Texture2D Get(string name, int w, int h, bool repeat, Action<ProtoCanvas> draw)
        {
            var path = $"{Dir}/{name}.png";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex != null) return tex;

            Directory.CreateDirectory(Dir);
            int seed = 17;
            foreach (var ch in name) seed = (seed * 31 + ch) & 0x7fffff; // 실행마다 같은 무늬
            var c = new ProtoCanvas(w, h, seed);
            draw(c);
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.SetPixels(c.Pixels());
            t.Apply();
            File.WriteAllBytes(path, t.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Default;
            imp.sRGBTexture = true;
            imp.alphaIsTransparency = !repeat;
            imp.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            imp.anisoLevel = 8;
            imp.mipmapEnabled = true;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ------------------------------------------------------------ 벽지: 크림 바탕, 세로 줄, 올리브 잔가지와 단풍 점

        static void DrawWall(ProtoCanvas g)
        {
            int w = g.W, h = g.H;
            g.Fill(ProtoCanvas.Hex("#efe2c6"));
            var stripe = ProtoCanvas.Rgba(205, 180, 140, 0.28f);
            for (int x = 0; x < w; x += 64)
            {
                g.FillRect(x + 38, 0, 16, h, stripe);
                g.FillRect(x + 30, 0, 3, h, stripe);
            }
            void Sprig(float x, float y, float s, Color col)
            {
                g.Stroke(ProtoCanvas.Quadratic(new Vector2(x, y + 11 * s), new Vector2(x + 2 * s, y), new Vector2(x, y - 11 * s)), 1.6f, col);
                for (int i = -1; i <= 1; i++)
                {
                    g.FillEllipse(x - 4.5f * s, y + i * 6 * s, 4.6f * s, 2.1f * s, -0.6f, col);
                    g.FillEllipse(x + 4.5f * s, y + i * 6 * s - 3 * s, 4.6f * s, 2.1f * s, 0.6f, col);
                }
            }
            for (int j = 0; j < 4; j++)
                for (int i = 0; i < 4; i++)
                {
                    float x = i * 64 + 16 + (j % 2) * 32, y = j * 64 + 32;
                    if ((i + j) % 2 == 1) Sprig(x, y, 1f, ProtoCanvas.Hex("#8f8d58"));
                    else
                    {
                        g.FillCircle(x, y, 3f, ProtoCanvas.Hex("#c47a46"));
                        g.FillCircle(x + 6, y + 5, 1.6f, ProtoCanvas.Hex("#b9a073"));
                        g.FillCircle(x - 6, y + 5, 1.6f, ProtoCanvas.Hex("#b9a073"));
                    }
                }
        }

        // ------------------------------------------------------------ 마루: 16줄 널판, 결, 이음매, 못 자국

        static void DrawFloor(ProtoCanvas g)
        {
            int w = g.W, h = g.H, rows = 16;
            float rh = h / (float)rows;
            for (int r = 0; r < rows; r++)
            {
                float x = -g.Rand(0, 300);
                while (x < w)
                {
                    float len = g.Rand(260, 520);
                    float l = g.Rand(26, 40), hh = g.Rand(22, 30);
                    g.FillRect(x, r * rh, len, rh, ProtoCanvas.Hsl(hh, g.Rand(38, 48), l));
                    for (int k = 0; k < 6; k++)
                    {
                        var col = ProtoCanvas.Rgba(40, 20, 10, g.Rand(0.06f, 0.16f));
                        float lw = g.Rand(1f, 2.5f), yy = r * rh + g.Rand(6, rh - 6);
                        g.Stroke(ProtoCanvas.Cubic(new Vector2(x, yy), new Vector2(x + len * 0.3f, yy + g.Rand(-5, 5)),
                            new Vector2(x + len * 0.6f, yy + g.Rand(-5, 5)), new Vector2(x + len, yy + g.Rand(-3, 3))), lw, col);
                    }
                    g.FillRect(x, r * rh + 3, len, rh * 0.35f, ProtoCanvas.Rgba(255, 230, 190, 0.07f));
                    g.FillRect(x, r * rh, 3, rh, ProtoCanvas.Rgba(25, 12, 6, 0.55f));
                    var nail = ProtoCanvas.Rgba(30, 15, 8, 0.35f);
                    g.FillCircle(x + 12, r * rh + 14, 2.4f, nail);
                    g.FillCircle(x + 12, r * rh + rh - 14, 2.4f, nail);
                    g.FillCircle(x + len - 12, r * rh + 14, 2.4f, nail);
                    g.FillCircle(x + len - 12, r * rh + rh - 14, 2.4f, nail);
                    x += len;
                }
                g.FillRect(0, r * rh, w, 3, ProtoCanvas.Rgba(20, 10, 5, 0.6f));
            }
        }

        // ------------------------------------------------------------ 사각 러그: 테두리 3겹, 점선, 마름모 무늬, 술

        static void DrawRug(ProtoCanvas g)
        {
            int w = g.W, h = g.H;
            var cream = ProtoCanvas.Hex("#e9d6b2");
            g.FillRoundRect(14, 10, w - 28, h - 20, 46, ProtoCanvas.Hex("#a54f2c"));
            g.FillRoundRect(34, 30, w - 68, h - 60, 32, cream);
            g.FillRoundRect(50, 46, w - 100, h - 92, 24, ProtoCanvas.Hex("#7c7a44"));
            g.Stroke(ProtoCanvas.RoundRectPath(62, 58, w - 124, h - 116, 18), 3f, cream, new Vector2(8, 7));
            for (int j = 0; j < 3; j++)
                for (int i = 0; i < 5; i++)
                {
                    float x = 110 + i * 73, y = 120 + j * 72;
                    g.FillPolygon(new[] { new Vector2(x, y - 22), new Vector2(x + 20, y), new Vector2(x, y + 22), new Vector2(x - 20, y) },
                        ProtoCanvas.Hex((i + j) % 2 == 1 ? "#c9733f" : "#ead9b6"));
                    g.FillCircle(x, y, 5f, ProtoCanvas.Hex("#5d5c30"));
                }
            for (int x = 30; x < w - 30; x += 8)
            {
                g.Line(x, 10, x, 2, 2f, cream);
                g.Line(x, h - 10, x, h - 2, 2f, cream);
            }
        }

        // ------------------------------------------------------------ 둥근 러그: 동심원 7겹 + 흰 점선 3줄

        static void DrawRound(ProtoCanvas g)
        {
            var rings = new (string col, float r)[]
            {
                ("#8e4a2c", 124), ("#e9d6b2", 108), ("#b8572f", 92), ("#e9d6b2", 70), ("#7d7b43", 58), ("#d3a148", 34), ("#7d7b43", 18),
            };
            foreach (var (col, r) in rings) g.FillCircle(128, 128, r, ProtoCanvas.Hex(col));
            foreach (var r in new[] { 116f, 80f, 46f })
                g.Stroke(ProtoCanvas.Circle(128, 128, r), 2f, new Color(1f, 1f, 1f, 0.3f), new Vector2(4, 5));
        }

        // ------------------------------------------------------------ 주방 타일: 4×4, 크림 두 톤 + 윗면 반짝임

        static void DrawTile(ProtoCanvas g)
        {
            g.Fill(ProtoCanvas.Hex("#d6c7a8"));
            for (int j = 0; j < 4; j++)
                for (int i = 0; i < 4; i++)
                {
                    g.FillRect(i * 32 + 2, j * 32 + 2, 28, 28, ProtoCanvas.Hex((i + j) % 3 != 0 ? "#f3ead6" : "#e8dcc0"));
                    g.FillRect(i * 32 + 4, j * 32 + 4, 10, 3, new Color(1f, 1f, 1f, 0.35f));
                }
        }
    }
}
