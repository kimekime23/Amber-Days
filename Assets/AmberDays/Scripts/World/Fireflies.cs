using UnityEngine;

namespace AmberDays.World
{
    /// <summary>밤에만 보이는 바깥 반딧불 46마리(프로토타입 FLIES). 방 밖 섬 위에서 천천히 맴돎.</summary>
    [RequireComponent(typeof(ParticleSystem))]
    public class Fireflies : MonoBehaviour
    {
        public int count = 46;
        public float groundY = -0.32f;
        public float size = 0.07f;
        public Color color = new Color(0.902f, 1f, 0.541f, 1f); // #e6ff8a

        struct Fly { public float x, z, y, ph, sp; }

        ParticleSystem ps;
        ParticleSystemRenderer psr;
        ParticleSystem.Particle[] particles;
        Fly[] flies;

        static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        void Start()
        {
            ps = GetComponent<ParticleSystem>();
            psr = GetComponent<ParticleSystemRenderer>();
            var rng = new System.Random(23);
            float R() => (float)rng.NextDouble();
            flies = new Fly[count];
            for (int i = 0; i < count; i++)
            {
                Vector3 p;
                int k = 0;
                do
                {
                    float a = R() * 6.28f;
                    p = IslandShape.Point(a, Mathf.Sqrt(R()) * (IslandShape.Radius(a) - 0.8f), 0f);
                    k++;
                } while (p.x > -6.8f && p.x < 6.8f && p.z > -5.8f && p.z < 5.8f && k < 50);
                flies[i] = new Fly { x = p.x, z = p.z, y = groundY + 0.25f + R() * 1.55f, ph = R() * 6.28f, sp = 0.3f + R() * 0.5f };
            }
            particles = new ParticleSystem.Particle[count];
            ps.Play();
        }

        void LateUpdate()
        {
            var tod = TimeOfDay.Instance;
            if (tod == null || flies == null) return;
            float k = Smooth(0.4f, 0.9f, tod.Night);
            psr.enabled = k > 0.01f;
            if (!psr.enabled) return;
            float t = Time.time;
            var c = color;
            c.a = k * (0.65f + 0.35f * Mathf.Sin(t * 2.3f));
            for (int i = 0; i < flies.Length; i++)
            {
                var f = flies[i];
                particles[i].position = new Vector3(f.x + Mathf.Sin(t * f.sp + f.ph) * 0.6f, f.y + Mathf.Sin(t * f.sp * 1.7f + f.ph) * 0.25f, f.z + Mathf.Cos(t * f.sp * 0.8f + f.ph) * 0.6f);
                particles[i].startSize = size;
                particles[i].startColor = c;
                particles[i].remainingLifetime = 1e6f;
                particles[i].startLifetime = 1e6f;
            }
            ps.SetParticles(particles, flies.Length);
        }
    }
}
