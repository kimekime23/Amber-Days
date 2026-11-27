using System.Linq;
using UnityEngine;

namespace AmberDays.World
{
    /// <summary>오븐: 아래 경첩 문(X축 회전), 굽는 동안 창이 주황빛.</summary>
    public class Oven : MonoBehaviour
    {
        public Transform door;
        public Renderer window;
        public float heat;
        Material windowMat;

        /// <summary>오븐 안 음식이 놓이는 점(문 경첩에서 위·안쪽).</summary>
        public Vector3 Cavity => door != null ? door.position + new Vector3(0f, 0.24f, -0.32f) : transform.position + Vector3.up * 0.38f;

        void Awake()
        {
            if (window != null)
            {
                windowMat = window.material;
                windowMat.EnableKeyword("_EMISSION");
            }
        }

        public void SetOpen(float k)
        {
            if (door != null) door.localRotation = Quaternion.Euler(k * 1.3f * Mathf.Rad2Deg, 0f, 0f);
        }

        public void Tick(bool baking)
        {
            heat = Anim.Damp(heat, baking ? 1f : 0f, 3f, Time.deltaTime);
            if (windowMat == null) return;
            var c = new Color(0.1f + heat * 0.9f, 0.07f + heat * 0.45f, 0.05f + heat * 0.1f);
            windowMat.SetColor("_BaseColor", c);
            windowMat.SetColor("_EmissionColor", c * heat * 2f);
        }
    }
}
