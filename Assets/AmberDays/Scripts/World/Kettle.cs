using System.Linq;
using UnityEngine;

namespace AmberDays.World
{
    /// <summary>주전자: 화구의 파란 불꽃 고리, 끓을 때 덜컹거림, 주둥이 김.</summary>
    public class Kettle : MonoBehaviour
    {
        public Material flameMaterial;
        Transform body, spout;
        Material flame;
        float flameAlpha;

        public Vector3 SpoutPosition => spout != null ? spout.position : transform.position + Vector3.up * 0.25f;

        void Awake()
        {
            body = PropBody.Ensure(transform);
            spout = body.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "SteamPoint");
            if (flameMaterial != null)
            {
                flame = new Material(flameMaterial);
                flame.SetColor("_Color", new Color(0.416f, 0.627f, 1f));
                flame.SetFloat("_Opacity", 0f);
                var ring = ProcMesh.MeshObject("BurnerFlame", ProcMesh.Torus(0.1f, 0.02f, 16, 5), flame, transform);
                ring.transform.localPosition = new Vector3(0f, 0.01f, 0f);
            }
        }

        /// <summary>t: 행동 시각, on: 불 켜짐, boil: 0..1</summary>
        public void Tick(float t, bool on, float boil)
        {
            flameAlpha = Anim.Damp(flameAlpha, on ? 0.85f : 0f, 6f, Time.deltaTime);
            if (flame != null) flame.SetFloat("_Opacity", flameAlpha * 2.5f);
            body.localPosition = new Vector3(0f, boil > 0.5f ? Mathf.Abs(Mathf.Sin(t * 28f)) * 0.012f * boil : 0f, 0f);
            body.localRotation = Quaternion.Euler(0f, 0f, boil > 0.6f ? Mathf.Sin(t * 31f) * 1.7f : 0f);
            if (t > 1f && Random.value < Time.deltaTime * (2f + boil * 12f))
                Vfx.Steam(SpoutPosition, 0.08f + boil * 0.06f, 1.6f, 0.35f + boil * 0.25f, 0.6f + boil * 0.5f);
        }

        public void Settle()
        {
            body.localPosition = Vector3.zero;
            body.localRotation = Quaternion.identity;
        }

        void Update()
        {
            if (Random.value < Time.deltaTime * 0.6f) Vfx.Steam(SpoutPosition, 0.05f, 1.4f, 0.25f, 0.3f);
        }
    }
}
