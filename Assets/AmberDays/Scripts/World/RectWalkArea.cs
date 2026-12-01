using AmberDays.Player;
using UnityEngine;

namespace AmberDays.World
{
    /// <summary>바깥 씬의 걷기 영역(CollisionWorld.Area).</summary>
    public interface IWalkArea
    {
        void Constrain(ref Vector3 p, float r);
        bool Inside(float x, float z, float r);
    }

    /// <summary>
    /// 사각형 여러 개를 합친 걷기 영역(호숫가 풀밭 + 부두 + 오솔길). 영역 밖이면 가장 가까운 사각형 안으로 밀어 넣음.
    /// </summary>
    public class RectWalkArea : MonoBehaviour, IWalkArea
    {
        [Tooltip("XZ 평면 사각형(x=xMin, y=zMin, width, height)")]
        public Rect[] rects = new Rect[0];

        void OnEnable()
        {
            CollisionWorld.Area = this;
            CollisionWorld.MarkDirty();
        }

        void OnDisable()
        {
            if (ReferenceEquals(CollisionWorld.Area, this)) CollisionWorld.Area = null;
            CollisionWorld.MarkDirty();
        }

        public bool Inside(float x, float z, float r)
        {
            foreach (var rc in rects)
                if (x >= rc.xMin + r && x <= rc.xMax - r && z >= rc.yMin + r && z <= rc.yMax - r) return true;
            return false;
        }

        public void Constrain(ref Vector3 p, float r)
        {
            float m = r * 0.4f;
            // 합집합 안이면 그대로. 사각형마다 여유(m)를 빼고 검사하면 맞닿은 두 사각형 경계에 보이지 않는 벽이 생김
            // (풀밭 x=1.5 ↔ 물가·부두를 못 넘어가던 문제). 밖으로 나갔을 때만 가장 가까운 사각형 안쪽(m)으로 밀어 넣음
            if (Inside(p.x, p.z, 0f) || rects.Length == 0) return;
            float best = float.MaxValue;
            Vector3 q = p;
            foreach (var rc in rects)
            {
                float x = Mathf.Clamp(p.x, rc.xMin + m, rc.xMax - m), z = Mathf.Clamp(p.z, rc.yMin + m, rc.yMax - m);
                float d = (x - p.x) * (x - p.x) + (z - p.z) * (z - p.z);
                if (d < best) { best = d; q = new Vector3(x, p.y, z); }
            }
            p = q;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.4f, 1f, 0.4f, 0.8f);
            foreach (var rc in rects)
                Gizmos.DrawWireCube(new Vector3(rc.center.x, 0.05f, rc.center.y), new Vector3(rc.width, 0.01f, rc.height));
        }
    }
}
