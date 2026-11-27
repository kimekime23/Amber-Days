using System.Linq;
using UnityEngine;

namespace AmberDays.World
{
    /// <summary>
    /// 소품 앵커의 보이는 부분(임시 모델 Visual + FBX 래퍼)을 "Body" 하나로 묶음.
    /// Body만 손으로 옮기거나 흔들고, 앵커(놓이는 자리·상호작용 지점)는 그대로 둠.
    /// </summary>
    public static class PropBody
    {
        public static Transform Ensure(Transform anchor)
        {
            var body = anchor.Find("Body");
            if (body != null) return body;
            body = new GameObject("Body").transform;
            body.SetParent(anchor, false);
            foreach (var c in anchor.Cast<Transform>().ToList())
                if (c != body && (c.GetComponent<Renderer>() != null || c.name == "Visual" || c.GetComponent<FbxVisual>() != null))
                    c.SetParent(body, true);
            return body;
        }

        /// <summary>Body를 원래 자리로 부드럽게 되돌림.</summary>
        public static void ReturnHome(Transform anchor, Transform body, float dur = 0.3f)
        {
            body.SetParent(anchor, true);
            var p0 = body.localPosition;
            var q0 = body.localRotation;
            Tweens.Run(dur, k =>
            {
                body.localPosition = Vector3.Lerp(p0, Vector3.zero, Anim.Ease(k));
                body.localRotation = Quaternion.Slerp(q0, Quaternion.identity, Anim.Ease(k));
            });
        }
    }
}
