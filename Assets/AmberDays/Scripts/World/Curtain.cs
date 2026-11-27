using System.Linq;
using UnityEngine;

namespace AmberDays.World
{
    /// <summary>큰 창 커튼: 패널 X 스케일 0.32(걷힘) ↔ 1(쳐짐), 빛줄기 투명도 같이 변화.</summary>
    public class Curtain : MonoBehaviour
    {
        public Transform left, right;
        public bool open = true;

        public void Toggle()
        {
            float from = open ? 0.32f : 1f, to = open ? 1f : 0.32f;
            open = !open;
            bool nowOpen = open;
            Tweens.Run(0.8f, k =>
            {
                float s = Mathf.Lerp(from, to, Anim.Ease(k));
                if (left != null) left.localScale = new Vector3(s, 1f, 1f);
                if (right != null) right.localScale = new Vector3(s, 1f, 1f);
                if (TimeOfDay.Instance != null) TimeOfDay.Instance.curtainOpen = nowOpen ? k : 1f - k;
            });
        }
    }
}
