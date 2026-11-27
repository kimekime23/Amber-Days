using AmberDays.World;
using UnityEngine;

namespace AmberDays.Interaction
{
    /// <summary>
    /// 앉거나 눕는 자리. transform = 앉는 위치(바닥 높이) + 바라보는 방향(로컬 +Z).
    /// 가구 자식이라 가구를 옮기면 같이 따라옴.
    /// </summary>
    public class Seat : MonoBehaviour
    {
        public enum SeatType { Chair, Bed }

        public string displayName;
        public SeatType type;
        public float sitHeight = 0.5f;
        [Tooltip("침대에 누웠을 때 캐릭터 루트 높이. 침대가 아니면 사용 안 함")]
        public float lyingRootY;
        public Transform standUpPoint;
        public Transform interactPoint;

        public FurnitureInstance Furniture => GetComponentInParent<FurnitureInstance>();

        void OnDrawGizmos()
        {
            var p = transform.position;
            var sit = p + Vector3.up * (type == SeatType.Bed ? lyingRootY : sitHeight);
            Gizmos.color = new Color(0.95f, 0.45f, 0.65f, 0.95f);
            Gizmos.DrawWireSphere(sit, 0.1f);
            Gizmos.DrawLine(p, sit);
            Gizmos.DrawLine(sit, sit + transform.forward * 0.4f);
            if (standUpPoint != null)
            {
                Gizmos.color = new Color(0.95f, 0.45f, 0.65f, 0.5f);
                Gizmos.DrawLine(p + Vector3.up * 0.02f, standUpPoint.position + Vector3.up * 0.02f);
                GizmoUtil.DrawCircleXZ(standUpPoint.position + Vector3.up * 0.02f, 0.12f, 12);
            }
        }
    }
}
