using System.Linq;
using AmberDays.Player;
using AmberDays.World;
using UnityEngine;

namespace AmberDays.Interaction
{
    static class InteractionUtil
    {
        public static PropAnchor Anchor(Component near, PropAnchor.Kind kind, string key = null)
        {
            var f = near.GetComponentInParent<FurnitureInstance>();
            var pool = f != null ? f.GetComponentsInChildren<PropAnchor>(true) : Object.FindObjectsByType<PropAnchor>(FindObjectsSortMode.None);
            var found = pool.FirstOrDefault(a => a.kind == kind && (key == null || a.key == key));
            return found != null ? found
                : Object.FindObjectsByType<PropAnchor>(FindObjectsSortMode.None).FirstOrDefault(a => a.kind == kind && (key == null || a.key == key));
        }

        public static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// <summary>a가 Unity 기준으로 null이면 b(). (에디터의 '가짜 null' 때문에 ?? 대신 씀)</summary>
        public static T Or<T>(T a, System.Func<T> b) where T : Object => a != null ? a : b();
    }
}
