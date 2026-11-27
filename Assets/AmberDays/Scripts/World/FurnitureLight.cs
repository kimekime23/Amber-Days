using UnityEngine;

namespace AmberDays.World
{
    /// <summary>
    /// 실내 조명. 세기는 3단계 TimeOfDay가 lighting.lampIntensity 공식으로 조절함.
    /// </summary>
    [RequireComponent(typeof(Light))]
    public class FurnitureLight : MonoBehaviour
    {
        public enum Role { Pendant, DeskLamp, FloorLamp, Nightstand, Fireplace }

        public Role role;
        [Tooltip("three.js 감쇠(decay) 값. URP 포인트 라이트는 감쇠 곡선이 고정이라 참고용으로만 보관")]
        public float decay = 1.4f;

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.78f, 0.45f, 0.9f);
            Gizmos.DrawWireSphere(transform.position, 0.07f);
        }
    }
}
