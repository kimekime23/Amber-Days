using UnityEngine;

namespace AmberDays.World
{
    /// <summary>
    /// 벽난로(프로토타입 FirePlace): 연료 0~3, 점화, 열기(heat)에 따라 불꽃·숯·불빛·굴뚝 연기·불티.
    /// 불꽃은 가산 혼합 원뿔 5개, 장작 3개, 숯 7개를 화실 중심(center)에 만듦.
    /// </summary>
    public class FirePlace : MonoBehaviour
    {
        public Transform center;       // Prop_FireCenter
        public Light fireLight;        // Light_Fireplace
        public Transform chimneyTop;
        public Material flameMaterial; // AmberDays/Additive

        public float fuel;
        public bool lit;
        public float heat;
        float burn;

        GameObject[] logs;
        Material logMat, coalMat;
        Transform[] flames;
        Material[] flameMats;

        static readonly Color[] FlameCols =
        {
            new Color32(0xff, 0x5a, 0x14, 0xff), new Color32(0xff, 0x8a, 0x1e, 0xff), new Color32(0xff, 0x6d, 0x18, 0xff),
            new Color32(0xff, 0xb0, 0x30, 0xff), new Color32(0xff, 0xe0, 0x66, 0xff),
        };

        public Vector3 Position => center != null ? center.position : transform.position;
        public Vector3 Slot => Position + Vector3.up * 0.25f;

        void Start()
        {
            var root = new GameObject("Fire").transform;
            root.SetParent(center != null ? center : transform, false);

            logMat = ProcMesh.Lit(new Color32(0x8a, 0x5a, 0x3c, 0xff));
            logs = new GameObject[3];
            for (int i = 0; i < 3; i++)
            {
                var l = ProcMesh.Primitive(PrimitiveType.Cylinder, "Log", root,
                    new Vector3(i == 2 ? 0.05f : 0f, 0.12f + (i == 2 ? 0.12f : 0f), i == 2 ? 0f : (i == 1 ? 0.1f : -0.1f)),
                    new Vector3(0.15f, 0.31f, 0.15f), logMat);
                l.transform.localRotation = Quaternion.Euler(90f, 0f, (i - 1) * 14f);
                l.SetActive(false);
                logs[i] = l;
            }
            coalMat = ProcMesh.Lit(new Color32(0x2a, 0x1a, 0x14, 0xff));
            coalMat.EnableKeyword("_EMISSION");
            var rng = new System.Random(5);
            for (int i = 0; i < 7; i++)
                ProcMesh.Primitive(PrimitiveType.Sphere, "Coal", root,
                    new Vector3(-(float)(rng.NextDouble() * 0.25 - 0.15), 0.03f, (float)(rng.NextDouble() * 0.6 - 0.3)), Vector3.one * 0.1f, coalMat, false);

            flames = new Transform[5];
            flameMats = new Material[5];
            for (int i = 0; i < 5; i++)
            {
                float fh = 0.8f - i * 0.07f;
                flameMats[i] = new Material(flameMaterial);
                flameMats[i].SetColor("_Color", FlameCols[i]);
                flameMats[i].SetFloat("_Opacity", i < 4 ? 0.9f : 1f);
                var f = ProcMesh.MeshObject("Flame", ProcMesh.Cone(0.16f - i * 0.02f, fh, 6), flameMats[i], root);
                float a = i * 1.3f;
                f.transform.localPosition = new Vector3(i < 4 ? Mathf.Sin(a) * 0.06f : 0f, 0.1f, i < 4 ? Mathf.Cos(a) * 0.15f : 0f);
                f.SetActive(false);
                flames[i] = f.transform;
            }
        }

        public void AddLog()
        {
            fuel = Mathf.Min(3f, fuel + 1f);
            if (lit)
                for (int i = 0; i < 10; i++)
                    Vfx.Emit(Vfx.Kind.Sparks, Position + new Vector3(-0.1f, 0.3f, 0f), new Color(1f, 0.627f, 0.25f), 0.07f, Random.Range(0.5f, 1f),
                        new Vector3(-Random.Range(0.1f, 0.5f), Random.Range(0.8f, 1.8f), Random.Range(-0.3f, 0.3f)), 0.15f, 0.2f);
        }

        public void Ignite()
        {
            if (fuel <= 0f) return;
            lit = true;
            for (int i = 0; i < 14; i++)
                Vfx.Emit(Vfx.Kind.Sparks, Position + new Vector3(-0.1f, 0.15f, 0f), new Color(1f, 0.753f, 0.376f), 0.08f, Random.Range(0.5f, 1f),
                    new Vector3(-Random.Range(0.1f, 0.6f), Random.Range(0.6f, 1.8f), Random.Range(-0.4f, 0.4f)), 0.15f, 0.2f);
        }

        void Update()
        {
            float dt = Time.deltaTime, t = Time.time;
            if (lit)
            {
                fuel -= dt / 170f;
                burn = Mathf.Min(1f, burn + dt / 40f);
                if (fuel <= 0f) { fuel = 0f; lit = false; burn = 0f; }
            }
            heat = Anim.Damp(heat, lit ? 0.55f + 0.45f * Mathf.Min(1f, fuel / 2f) : 0f, 1.8f, dt);
            float h = heat;
            if (logs == null) return;

            for (int i = 0; i < logs.Length; i++) logs[i].SetActive(i < Mathf.CeilToInt(fuel));
            logMat.SetColor("_BaseColor", new Color(0.541f * (1f - burn * 0.55f), 0.353f * (1f - burn * 0.65f), 0.235f * (1f - burn * 0.7f)));
            for (int i = 0; i < flames.Length; i++)
            {
                var f = flames[i];
                f.gameObject.SetActive(h > 0.03f);
                float s = h * (0.78f + 0.22f * Mathf.Sin(t * 13f + i * 1.7f) + 0.12f * Mathf.Sin(t * 23f + i * 2.3f));
                f.localScale = new Vector3(s * (1f + 0.1f * Mathf.Sin(t * 9f + i)), s * (1f + 0.25f * Mathf.Sin(t * 7.3f + i * 2.1f)), s);
                f.localRotation = Quaternion.Euler(Mathf.Sin(t * 5f + i) * 5.7f, t * (1f + i * 0.3f) * Mathf.Rad2Deg, Mathf.Cos(t * 6f + i) * 5.7f);
            }
            var coal = new Color(0.16f + h * 0.9f, 0.1f + h * 0.35f, 0.08f + h * 0.05f);
            coalMat.SetColor("_BaseColor", coal);
            coalMat.SetColor("_EmissionColor", coal * h);
            if (fireLight != null)
            {
                float scale = TimeOfDay.Instance != null ? TimeOfDay.Instance.lampScale : 0.55f;
                fireLight.intensity = h * (7f + 1.4f * Mathf.Sin(t * 17f) + 1f * Mathf.Sin(t * 29f)) * scale;
            }
            if (h > 0.05f)
            {
                if (chimneyTop != null && Random.value < dt * 2f * h)
                    Vfx.Smoke(chimneyTop.position + Vector3.up * 0.6f, new Color32(0xd0, 0xc4, 0xb8, 0xff), 0.32f, Random.Range(3.5f, 5f), 0.35f * h, 0.1f, Random.Range(0.5f, 0.75f));
                if (Random.value < dt * 4f * h)
                    Vfx.Emit(Vfx.Kind.Sparks, Position + Vector3.up * 0.3f, new Color(1f, 0.627f, 0.25f), 0.05f, Random.Range(0.6f, 1.1f),
                        new Vector3(Random.Range(-0.2f, 0.1f), Random.Range(0.6f, 1.3f), Random.Range(-0.2f, 0.2f)), 0.1f, 0.1f);
            }
        }
    }
}
