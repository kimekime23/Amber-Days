using System.Linq;
using UnityEngine;

namespace AmberDays.World
{
    /// <summary>간식통: 임시 모델은 뚜껑이 들썩, FBX는 통 전체가 통통 튐.</summary>
    public class JarProp : MonoBehaviour
    {
        Transform body, lid;

        void Awake()
        {
            body = PropBody.Ensure(transform);
            var l = body.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Lid");
            if (l != null && l.gameObject.activeInHierarchy) lid = l;
        }

        public void Rattle()
        {
            if (lid != null)
            {
                var y0 = lid.localPosition.y;
                Tweens.Run(0.9f, k =>
                {
                    float s = Mathf.Sin(Mathf.Min(1f, k * 1.3f) * Mathf.PI);
                    lid.localPosition = new Vector3(0f, y0 + s * 0.14f, 0f);
                    lid.localRotation = Quaternion.Euler(0f, 0f, s * 34f);
                });
            }
            else
            {
                Tweens.Run(0.9f, k =>
                {
                    float s = Mathf.Abs(Mathf.Sin(k * Mathf.PI * 3f)) * (1f - k);
                    body.localPosition = new Vector3(0f, s * 0.06f, 0f);
                });
            }
        }
    }
}
