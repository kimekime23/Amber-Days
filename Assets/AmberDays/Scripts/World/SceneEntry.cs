using AmberDays.Player;
using UnityEngine;

namespace AmberDays.World
{
    /// <summary>씬 도착 지점. 플레이어는 위치에, 바라보는 방향은 이 오브젝트의 정면(+Z).</summary>
    public class SceneEntry : MonoBehaviour
    {
        public string id;

        void Start()
        {
            if (!SceneTravel.Traveling) return;
            if (SceneTravel.PendingEntry != id)
            {
                // 다른 SceneEntry가 맞는 id일 수 있음 → 맞는 것이 하나도 없을 때만 해제
                foreach (var e in FindObjectsByType<SceneEntry>(FindObjectsSortMode.None))
                    if (e.id == SceneTravel.PendingEntry) return;
                SceneTravel.Arrived();
                return;
            }
            var p = PlayerController.Instance;
            if (p != null)
            {
                var pos = transform.position;
                pos.y = 0f;
                p.transform.position = pos;
                p.Yaw = transform.eulerAngles.y;
                p.transform.rotation = Quaternion.Euler(0f, p.Yaw, 0f);
                if (p.cameraRig != null) p.cameraRig.Snap();
            }
            SceneTravel.Arrived();
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.9f);
            Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.1f, 0.25f);
            Gizmos.DrawLine(transform.position + Vector3.up * 0.1f, transform.position + Vector3.up * 0.1f + transform.forward * 0.6f);
        }
    }
}
