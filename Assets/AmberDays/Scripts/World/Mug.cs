using System.Linq;
using UnityEngine;

namespace AmberDays.World
{
    /// <summary>머그: 차 있음/빔, 액체 면 표시, 차 있으면 김.</summary>
    public class Mug : MonoBehaviour
    {
        public bool full = true;
        public bool inHand;
        Transform body;
        Renderer liquid;

        public Transform Body => body != null ? body : body = PropBody.Ensure(transform);
        public string DisplayName => GetComponent<PropAnchor>()?.key ?? "마시기";

        void Awake()
        {
            body = PropBody.Ensure(transform);
            liquid = body.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => r.name == "Liquid");
            SetFull(full);
        }

        public void SetFull(bool v)
        {
            full = v;
            if (liquid != null) liquid.enabled = v;
        }

        void Update()
        {
            if (full && Random.value < Time.deltaTime * (inHand ? 3f : 1.5f))
                Vfx.Steam(Body.position + Vector3.up * 0.15f, 0.06f, 1.8f, 0.4f, 0.26f);
        }
    }
}
