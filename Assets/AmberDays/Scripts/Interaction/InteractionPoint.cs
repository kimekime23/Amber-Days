using AmberDays.World;
using UnityEngine;

namespace AmberDays.Interaction
{
    /// <summary>
    /// 상호작용 대상의 위치와 도달 범위. 실제 행동은 4단계에서 같은 오브젝트에 붙는 컴포넌트가 담당.
    /// targetName은 interactions.json의 target 값과 같음(logs, fire, mug, seat ...).
    /// </summary>
    public class InteractionPoint : MonoBehaviour
    {
        public string targetName;
        public Seat seat;
        public float reach = 1.35f;
        public bool reachWhileSeated;
        [Tooltip("앉아 있을 때의 도달 반경. 음수면 없음")]
        public float seatedReachRadius = -1f;
        public float markerHeight = 1f;

        /// <summary>마커 위치 = 대상 위치 + markerHeight (프로토타입: pos.y + mh).</summary>
        public Vector3 MarkerPosition => transform.position + Vector3.up * markerHeight;

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.52f, 0.11f, 0.95f);
            GizmoUtil.DrawDiamond(MarkerPosition, 0.09f);
        }

        void OnDrawGizmosSelected()
        {
            var p = transform.position;
            Gizmos.color = new Color(1f, 0.52f, 0.11f, 0.6f);
            GizmoUtil.DrawCircleXZ(new Vector3(p.x, 0.03f, p.z), reach);
            if (seatedReachRadius > 0f)
            {
                Gizmos.color = new Color(1f, 0.85f, 0.3f, 0.6f);
                GizmoUtil.DrawCircleXZ(new Vector3(p.x, 0.04f, p.z), seatedReachRadius);
            }
        }
    }
}
