using UnityEngine;

namespace AmberDays.World
{
    /// <summary>
    /// 큰 창 빛줄기 안의 먼지 입자 60개(프로토타입 DUST). 창 면의 임의 점을 빛 방향으로 밀어 넣고 천천히 흔들림.
    /// 파티클 시스템은 그리기용으로만 쓰고 위치는 매 프레임 직접 설정.
    /// </summary>
    [RequireComponent(typeof(ParticleSystem))]
    public class DustMotes : MonoBehaviour
    {
        public WindowShaft window;
        public int count = 60;
        public float size = 0.05f;

        struct Mote { public float u, v, w, ph, sp; public Vector3 p; }

        ParticleSystem ps;
        ParticleSystem.Particle[] particles;
        Mote[] motes;
        Vector3 lastDir;

        void Start()
        {
            ps = GetComponent<ParticleSystem>();
            var rng = new System.Random(11);
            motes = new Mote[count];
            for (int i = 0; i < count; i++)
                motes[i] = new Mote
                {
                    u = (float)rng.NextDouble(), v = (float)rng.NextDouble(), w = (float)rng.NextDouble() * 0.85f,
                    ph = (float)rng.NextDouble() * 6.28f, sp = 0.2f + (float)rng.NextDouble() * 0.3f,
                };
            particles = new ParticleSystem.Particle[count];
            ps.Play();
        }

        void Rebase(Vector3 dir)
        {
            lastDir = dir;
            if (window == null) return;
            var c = window.corners;
            var p0 = c[0];
            var u = c[1] - c[0];
            var v = c[3] - c[0];
            float dy = Mathf.Max(0.08f, -dir.y);
            for (int i = 0; i < motes.Length; i++)
            {
                var p = p0 + u * motes[i].u + v * motes[i].v;
                motes[i].p = p + dir * (motes[i].w * (p.y - 0.3f) / dy);
            }
        }

        void LateUpdate()
        {
            var tod = TimeOfDay.Instance;
            if (tod == null || motes == null) return;
            if ((tod.LightDirection - lastDir).sqrMagnitude > 1e-5f) Rebase(tod.LightDirection);
            float t = Time.time;
            float alpha = 0.75f * tod.ShaftOpacity * (0.7f + 0.3f * Mathf.Sin(t * 0.8f));
            var col = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));
            for (int i = 0; i < motes.Length; i++)
            {
                var m = motes[i];
                particles[i].position = m.p + new Vector3(Mathf.Sin(t * m.sp + m.ph) * 0.12f, Mathf.Sin(t * m.sp * 0.7f + m.ph * 2f) * 0.1f, Mathf.Cos(t * m.sp + m.ph) * 0.12f);
                particles[i].startSize = size;
                particles[i].startColor = col;
                particles[i].remainingLifetime = 1e6f;
                particles[i].startLifetime = 1e6f;
            }
            ps.SetParticles(particles, motes.Length);
        }
    }
}
