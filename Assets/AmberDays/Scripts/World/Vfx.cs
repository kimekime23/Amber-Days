using UnityEngine;

namespace AmberDays.World
{
    /// <summary>
    /// 연출용 입자 풀(프로토타입 Puffs: smoke, steam, sparks, hearts, zzz).
    /// 입자마다 크기·수명·속도·색을 지정해 내보냄. 커지면서 서서히 사라짐. 텍스처는 실행 중에 그림.
    /// </summary>
    public class Vfx : MonoBehaviour
    {
        public enum Kind { Smoke, Steam, Sparks, Hearts, Zzz }

        public static Vfx Instance { get; private set; }

        public Material alphaMaterial;     // AmberDays/ParticleAlpha
        public Material additiveMaterial;  // AmberDays/Additive (soft dot)

        ParticleSystem smoke, steam, sparks, hearts, zzz;

        void Awake()
        {
            Instance = this;
            var soft = SoftTexture();
            smoke = Make("Smoke", alphaMaterial, soft, 2.4f, 140);
            steam = Make("Steam", alphaMaterial, soft, 2.2f, 100);
            sparks = Make("Sparks", additiveMaterial, null, 0.3f, 90);
            hearts = Make("Hearts", alphaMaterial, HeartTexture(), 0.3f, 20);
            zzz = Make("Zzz", alphaMaterial, ZTexture(), 0.6f, 10);
        }

        ParticleSystem Make(string name, Material baseMat, Texture2D tex, float grow, int max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSpeed = 0f;
            var em = ps.emission;
            em.enabled = false;
            var sh = ps.shape;
            sh.enabled = false;
            // 프로토타입: scale = size*(1+grow*t), alpha = a*min(1,t*6)*(1-t)
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f / (1f + grow), 1f, 1f));
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.6f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            var m = new Material(baseMat);
            if (tex != null) m.SetTexture("_MainTex", tex);
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        ParticleSystem Get(Kind k) => k switch
        {
            Kind.Smoke => smoke, Kind.Steam => steam, Kind.Sparks => sparks, Kind.Hearts => hearts, _ => zzz,
        };

        /// <summary>size는 처음 크기(m), grow 반영 후 최종 크기는 size*(1+grow).</summary>
        public static void Emit(Kind kind, Vector3 pos, Color color, float size, float life, Vector3 velocity, float spread = 0f, float grow = 1f)
        {
            var v = Instance;
            if (v == null) return;
            var ps = v.Get(kind);
            if (ps == null) return;
            if (spread > 0f) pos += new Vector3(Random.Range(-spread, spread), Random.Range(0f, spread * 0.6f), Random.Range(-spread, spread));
            var p = new ParticleSystem.EmitParams
            {
                position = pos,
                velocity = velocity,
                startSize = size * (1f + grow),
                startLifetime = life,
                startColor = color,
                rotation = kind == Kind.Zzz || kind == Kind.Hearts ? 0f : Random.Range(0f, 360f),
            };
            ps.Emit(p, 1);
        }

        public static void Smoke(Vector3 p, Color c, float size = 0.15f, float life = 1.2f, float alpha = 0.5f, float spread = 0f, float vy = 0.5f) =>
            Emit(Kind.Smoke, p, new Color(c.r, c.g, c.b, alpha), size, life, new Vector3(Random.Range(-0.06f, 0.06f), vy, Random.Range(-0.06f, 0.06f)), spread, 1.5f);

        public static void Steam(Vector3 p, float size = 0.08f, float life = 1.6f, float alpha = 0.4f, float vy = 0.4f, float spread = 0f) =>
            Emit(Kind.Steam, p, new Color(1f, 1f, 1f, alpha), size, life, new Vector3(Random.Range(-0.05f, 0.05f), vy, Random.Range(-0.05f, 0.05f)), spread, 2f);

        public static void Spark(Vector3 p, Color c, int n = 4)
        {
            for (int i = 0; i < n; i++)
                Emit(Kind.Sparks, p, c, 0.07f, Random.Range(0.3f, 0.7f), new Vector3(Random.Range(-0.6f, 0.6f), Random.Range(0.5f, 1.5f), Random.Range(-0.6f, 0.6f)), 0f, 0.1f);
        }

        public static void Sparkle(Vector3 p)
        {
            for (int i = 0; i < 6; i++)
                Emit(Kind.Sparks, p, new Color(1f, 0.906f, 0.627f, 0.9f), 0.08f, Random.Range(0.5f, 0.9f),
                    new Vector3(Random.Range(-0.4f, 0.4f), Random.Range(0.3f, 0.9f), Random.Range(-0.4f, 0.4f)), 0.15f, 0.4f);
        }

        public static void Heart(Vector3 p, float size = 0.2f) => Emit(Kind.Hearts, p, Color.white, size, 1.4f, new Vector3(0f, 0.5f, 0f), 0f, 0.3f);

        public static void Z(Vector3 p) => Emit(Kind.Zzz, p, Color.white, 0.22f, 2.4f, new Vector3(-0.12f, 0.35f, 0.1f), 0f, 0.6f);

        // ------------------------------------------------------------ 절차적 텍스처

        static Texture2D NewTex(int s)
        {
            var t = new Texture2D(s, s, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            return t;
        }

        static Texture2D SoftTexture()
        {
            const int s = 64;
            var t = NewTex(s);
            var px = new Color32[s * s];
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float d = new Vector2(x - 31.5f, y - 31.5f).magnitude / 32f;
                    float a = d < 0.45f ? Mathf.Lerp(1f, 0.55f, d / 0.45f) : Mathf.Lerp(0.55f, 0f, Mathf.Clamp01((d - 0.45f) / 0.55f));
                    px[y * s + x] = new Color(1f, 1f, 1f, a);
                }
            t.SetPixels32(px);
            t.Apply();
            return t;
        }

        static Texture2D HeartTexture()
        {
            const int s = 64;
            var t = NewTex(s);
            var px = new Color32[s * s];
            var pink = new Color32(0xf3, 0x7a, 0x8a, 0xff);
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    // 하트 음함수: (x²+y²-1)³ - x²y³ ≤ 0
                    float u = (x - 31.5f) / 22f, v = (y - 28f) / 22f;
                    float f = Mathf.Pow(u * u + v * v - 1f, 3f) - u * u * v * v * v;
                    float uo = (x - 31.5f) / 27f, vo = (y - 28f) / 27f;
                    float fo = Mathf.Pow(uo * uo + vo * vo - 1f, 3f) - uo * uo * vo * vo * vo;
                    px[y * s + x] = f <= 0f ? pink : fo <= 0f ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
                }
            t.SetPixels32(px);
            t.Apply();
            return t;
        }

        static Texture2D ZTexture()
        {
            const int s = 64;
            var t = NewTex(s);
            var px = new Color32[s * s];
            var olive = new Color32(0x7d, 0x7b, 0x43, 0xff);
            var segs = new[] { (new Vector2(18, 48), new Vector2(46, 48)), (new Vector2(46, 48), new Vector2(18, 16)), (new Vector2(18, 16), new Vector2(46, 16)) };
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    var p = new Vector2(x, y);
                    float d = 99f;
                    foreach (var (a, b) in segs)
                    {
                        var ab = b - a;
                        float k = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                        d = Mathf.Min(d, (a + ab * k - p).magnitude);
                    }
                    px[y * s + x] = d < 4f ? olive : d < 7f ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
                }
            t.SetPixels32(px);
            t.Apply();
            return t;
        }
    }
}
