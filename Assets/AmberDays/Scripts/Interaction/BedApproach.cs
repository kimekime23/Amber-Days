using System.Collections.Generic;
using AmberDays.World;
using UnityEngine;

namespace AmberDays.Interaction
{
    /// <summary>
    /// 침대 주변 상호작용: 침대 바닥 충돌 모양(박스) 어느 쪽에서든 가까우면 눕기를 고를 수 있고,
    /// 눕기 전에 박스를 돌아서 침대 옆(standUpPoint)까지 걸어감(발치에서 눌러도 침대를 통과하지 않게).
    /// </summary>
    public static class BedApproach
    {
        /// <summary>플레이어 위치에서 침대 충돌 모양까지 바닥(XZ) 거리. 안쪽이면 0.</summary>
        public static float Distance(Seat s, Vector3 p)
        {
            var f = s != null ? s.Furniture : null;
            if (f == null) return s != null ? Flat(s.transform.position - p).magnitude : float.MaxValue;
            float best = float.MaxValue;
            foreach (var c in f.GetWorldColliders())
            {
                float d;
                if (c.shape == FootprintCollider.Shape.Circle)
                    d = Mathf.Max(0f, new Vector2(p.x - c.center.x, p.z - c.center.y).magnitude - c.radius);
                else
                {
                    var l = Quaternion.Euler(0f, -c.yawDeg, 0f) * new Vector3(p.x - c.center.x, 0f, p.z - c.center.y);
                    float ex = Mathf.Max(0f, Mathf.Abs(l.x) - c.halfExtents.x), ez = Mathf.Max(0f, Mathf.Abs(l.z) - c.halfExtents.y);
                    d = Mathf.Sqrt(ex * ex + ez * ez);
                }
                best = Mathf.Min(best, d);
            }
            return best == float.MaxValue ? Flat(s.transform.position - p).magnitude : best;
        }

        /// <summary>from → to 바닥 경로. 침대 박스를 가로지르면 (여유 margin만큼 부풀린) 모서리를 거쳐 돌아감. from은 포함하지 않음.</summary>
        public static List<Vector3> Path(Seat s, Vector3 from, Vector3 to, float margin)
        {
            var path = new List<Vector3> { Flat(to) };
            var f = s != null ? s.Furniture : null;
            if (f == null) return path;
            // 가장 큰 박스 = 침대 몸체
            FootprintCollider.World? box = null;
            foreach (var c in f.GetWorldColliders())
                if (c.shape == FootprintCollider.Shape.Box && (box == null || c.halfExtents.x * c.halfExtents.y > box.Value.halfExtents.x * box.Value.halfExtents.y))
                    box = c;
            if (box == null) return path;
            var b = box.Value;
            var toL = Quaternion.Euler(0f, -b.yawDeg, 0f);
            var toW = Quaternion.Euler(0f, b.yawDeg, 0f);
            Vector2 L(Vector3 w) { var v = toL * new Vector3(w.x - b.center.x, 0f, w.z - b.center.y); return new Vector2(v.x, v.z); }
            Vector3 W(Vector2 l) { var v = toW * new Vector3(l.x, 0f, l.y); return new Vector3(b.center.x + v.x, 0f, b.center.y + v.z); }

            var h = b.halfExtents;
            var hm = h + Vector2.one * margin;
            Vector2 a = L(from), z = L(to);
            if (!Crosses(a, z, h)) return path;
            var corners = new[] { new Vector2(hm.x, hm.y), new Vector2(-hm.x, hm.y), new Vector2(-hm.x, -hm.y), new Vector2(hm.x, -hm.y) };
            // 모서리 1개 또는 이웃한 모서리 2개를 거치는 경로 중 박스를 피하는 가장 짧은 것
            float best = float.MaxValue;
            List<Vector2> bestPts = null;
            for (int i = 0; i < 4; i++)
            {
                var c1 = corners[i];
                if (!Crosses(a, c1, h) && !Crosses(c1, z, h)) Try(new List<Vector2> { c1 });
                foreach (int j in new[] { (i + 1) % 4, (i + 3) % 4 })
                {
                    var c2 = corners[j];
                    if (!Crosses(a, c1, h) && !Crosses(c2, z, h)) Try(new List<Vector2> { c1, c2 });
                }
            }
            void Try(List<Vector2> pts)
            {
                float len = 0f; var prev = a;
                foreach (var q in pts) { len += (q - prev).magnitude; prev = q; }
                len += (z - prev).magnitude;
                if (len < best) { best = len; bestPts = pts; }
            }
            if (bestPts == null) return path;
            var outPts = new List<Vector3>();
            foreach (var q in bestPts)
            {
                var w = W(q);
                CollisionWorld.Collide(ref w, margin * 0.5f);   // 벽·다른 가구에 박히지 않게
                outPts.Add(w);
            }
            outPts.Add(Flat(to));
            return outPts;
        }

        /// <summary>선분 a-b가 원점 중심 박스(반크기 h)의 안쪽을 지나는지 (모서리 스치기는 제외).</summary>
        static bool Crosses(Vector2 a, Vector2 b, Vector2 h)
        {
            h *= 0.98f;
            float t0 = 0f, t1 = 1f;
            var d = b - a;
            for (int k = 0; k < 2; k++)
            {
                float p0 = k == 0 ? a.x : a.y, dd = k == 0 ? d.x : d.y, e = k == 0 ? h.x : h.y;
                if (Mathf.Abs(dd) < 1e-6f) { if (Mathf.Abs(p0) >= e) return false; continue; }
                float u0 = (-e - p0) / dd, u1 = (e - p0) / dd;
                if (u0 > u1) (u0, u1) = (u1, u0);
                t0 = Mathf.Max(t0, u0); t1 = Mathf.Min(t1, u1);
                if (t0 >= t1) return false;
            }
            return t1 - t0 > 1e-4f;
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
    }
}
