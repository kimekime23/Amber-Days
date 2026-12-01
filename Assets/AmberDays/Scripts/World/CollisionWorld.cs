using System.Collections.Generic;
using UnityEngine;

namespace AmberDays.World
{
    /// <summary>
    /// 바닥 평면 충돌(프로토타입 collide/blocked). 원 + 회전 박스, 걷기 범위로 클램프.
    /// 가구가 움직이면(FurnitureInstance.NotifyMoved) 다시 모음.
    /// </summary>
    public static class CollisionWorld
    {
        static readonly List<FootprintCollider.World> cols = new List<FootprintCollider.World>();
        static bool dirty = true;

        /// <summary>걷기 범위(scene_layout.json room.walkBoundsUnity)</summary>
        public static Rect Bounds = Rect.MinMaxRect(-6.05f, -4.72f, 5.72f, 5.05f);

        public static void MarkDirty() => dirty = true;

        static void Ensure()
        {
            if (!dirty) return;
            cols.Clear();
            foreach (var f in FurnitureRegistry.All)
                if (f != null && f.isActiveAndEnabled) cols.AddRange(f.GetWorldColliders());
            dirty = false;
        }

        static void PushOut(ref Vector3 p, float r, FootprintCollider.World c)
        {
            if (c.shape == FootprintCollider.Shape.Circle)
            {
                float dx = p.x - c.center.x, dz = p.z - c.center.y, d = Mathf.Sqrt(dx * dx + dz * dz), m = c.radius + r;
                if (d >= m) return;
                if (d < 1e-5f) { p.x = c.center.x + m; return; }
                p.x = c.center.x + dx / d * m;
                p.z = c.center.y + dz / d * m;
                return;
            }
            // 박스: 가구 로컬로 옮겨 가장 가까운 점에서 밀어냄
            var inv = Quaternion.Euler(0f, -c.yawDeg, 0f);
            var l = inv * new Vector3(p.x - c.center.x, 0f, p.z - c.center.y);
            float qx = Mathf.Clamp(l.x, -c.halfExtents.x, c.halfExtents.x), qz = Mathf.Clamp(l.z, -c.halfExtents.y, c.halfExtents.y);
            float ex = l.x - qx, ez = l.z - qz, dd = Mathf.Sqrt(ex * ex + ez * ez);
            if (dd >= r) return;
            if (dd > 1e-5f) { l.x = qx + ex / dd * r; l.z = qz + ez / dd * r; }
            else
            {
                float a = c.halfExtents.x - Mathf.Abs(l.x), b = c.halfExtents.y - Mathf.Abs(l.z);
                if (a < b) l.x = Mathf.Sign(l.x == 0 ? 1 : l.x) * (c.halfExtents.x + r);
                else l.z = Mathf.Sign(l.z == 0 ? 1 : l.z) * (c.halfExtents.y + r);
            }
            var w = Quaternion.Euler(0f, c.yawDeg, 0f) * l;
            p.x = c.center.x + w.x;
            p.z = c.center.y + w.z;
        }

        /// <summary>실내가 아닌 씬(호숫가)의 걷기 영역. 있으면 Bounds 대신 이것으로 제한.</summary>
        public static IWalkArea Area;

        /// <summary>발 딛는 높이. 걷기 영역이 높이를 모르면 0(방 바닥·호숫가).</summary>
        public static float GroundY(float x, float z) => Area is IGroundHeight g ? g.Height(x, z) : 0f;

        public static void Collide(ref Vector3 p, float r)
        {
            Ensure();
            foreach (var c in cols) PushOut(ref p, r, c);
            if (Area != null) { Area.Constrain(ref p, r); return; }
            p.x = Mathf.Clamp(p.x, Bounds.xMin + r * 0.4f, Bounds.xMax - r * 0.4f);
            p.z = Mathf.Clamp(p.z, Bounds.yMin + r * 0.4f, Bounds.yMax - r * 0.4f);
        }

        public static bool Blocked(float x, float z, float r)
        {
            Ensure();
            // 걷기 영역이 있으면 그 안인지 + 가구 충돌(예전엔 영역만 보고 가구를 건너뛰어 길찾기가 가구를 뚫었음)
            if (Area != null) { if (!Area.Inside(x, z, r)) return true; }
            else if (x < Bounds.xMin + r || x > Bounds.xMax - r || z < Bounds.yMin + r || z > Bounds.yMax - r) return true;
            foreach (var c in cols)
            {
                if (c.shape == FootprintCollider.Shape.Circle)
                {
                    if (new Vector2(x - c.center.x, z - c.center.y).magnitude < c.radius + r) return true;
                }
                else
                {
                    var l = Quaternion.Euler(0f, -c.yawDeg, 0f) * new Vector3(x - c.center.x, 0f, z - c.center.y);
                    if (Mathf.Abs(l.x) < c.halfExtents.x + r && Mathf.Abs(l.z) < c.halfExtents.y + r) return true;
                }
            }
            return false;
        }
    }
}
