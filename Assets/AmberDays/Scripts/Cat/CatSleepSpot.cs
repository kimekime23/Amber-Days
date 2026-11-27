using AmberDays.World;
using UnityEngine;

namespace AmberDays.Cat
{
    /// <summary>
    /// 고양이 잠자리. transform = 자는 위치(높이 포함). 높은 곳이면 approachPoint까지 걸어간 뒤 점프.
    /// </summary>
    public class CatSleepSpot : MonoBehaviour
    {
        public string spotName;
        public bool jumpNeeded;
        public Transform approachPoint;

        void OnDrawGizmos()
        {
            var p = transform.position;
            Gizmos.color = new Color(0.92f, 0.6f, 0.31f, 0.95f);
            GizmoUtil.DrawCircleXZ(p + Vector3.up * 0.02f, 0.22f, 20);
            Gizmos.DrawWireSphere(p + Vector3.up * 0.1f, 0.08f);
            if (approachPoint != null)
            {
                var a = approachPoint.position;
                Gizmos.color = new Color(0.92f, 0.6f, 0.31f, 0.55f);
                Gizmos.DrawLine(new Vector3(a.x, 0.02f, a.z), p + Vector3.up * 0.02f);
                GizmoUtil.DrawCircleXZ(new Vector3(a.x, 0.02f, a.z), 0.1f, 12);
            }
        }
    }
}
