using UnityEngine;

namespace AmberDays.World
{
    /// <summary>
    /// 소품이 놓이는 자리나 캐릭터가 서는 자리. 가구 자식이면 가구를 옮길 때 같이 따라옴.
    /// 4단계에서 머그·주전자·다이어리 같은 동적 소품이 이 위치를 기준으로 동작함.
    /// </summary>
    public class PropAnchor : MonoBehaviour
    {
        public enum Kind
        {
            FoodSource, Mug, DiaryBook, Kettle, TreatJar,
            FireCenter, FireStand, OvenFrontStand, KettleStand, ShelfStand, CurtainStand,
        }

        public Kind kind;
        [Tooltip("같은 종류 안에서 구분하는 키. 예: 음식 종류, 머그 이름")]
        public string key;

        bool IsStandPoint => kind == Kind.FireStand || kind == Kind.OvenFrontStand || kind == Kind.KettleStand ||
                             kind == Kind.ShelfStand || kind == Kind.CurtainStand;

        void OnDrawGizmos()
        {
            if (IsStandPoint)
            {
                Gizmos.color = new Color(0.3f, 0.6f, 1f, 0.9f);
                GizmoUtil.DrawCircleXZ(transform.position + Vector3.up * 0.02f, 0.18f, 16);
                Gizmos.DrawLine(transform.position, transform.position + Vector3.up * 0.4f);
            }
            else
            {
                Gizmos.color = new Color(0.2f, 0.9f, 0.9f, 0.9f);
                Gizmos.DrawWireCube(transform.position, Vector3.one * 0.08f);
            }
        }
    }
}
