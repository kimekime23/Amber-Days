using UnityEngine;

namespace AmberDays.World
{
    /// <summary>걷기 영역이 바닥 높이도 알려줄 때(오두막 마당처럼 방 바닥과 땅 높이가 다를 때).</summary>
    public interface IGroundHeight
    {
        float Height(float x, float z);
    }

    /// <summary>
    /// 오두막 걷기 영역 = 방(walkBounds) + 마당 섬 전체(가장자리 islandMargin 안쪽, freeYard) + 오솔길 사각형.
    /// 막힘: 방의 벽 두 면(뒷벽 -Z, 옆벽 +X — 열린 쪽 -X·+Z로만 드나듦), 나무 기둥.
    /// 높이: 방 바닥(floor) 안은 0, 바닥 가장자리 밖으로 stepDepth 동안 계단처럼 groundY까지 내려감.
    /// LakeBuilder.AddCottageExit가 만들고 값을 채움. 씬에 없으면 PlayerController가 레이아웃으로 하나 만듦(Ensure).
    /// </summary>
    public class CottageYardPath : MonoBehaviour, IWalkArea, IGroundHeight
    {
        [Tooltip("방 안 걷기 범위(scene_layout room.walkBoundsUnity, x=xMin, y=zMin)")]
        public Rect room;
        [Tooltip("방 바닥 판(scene_layout room.floorUnity). 이 안은 높이 0")]
        public Rect floor;
        [Tooltip("마당 오솔길 사각형들")]
        public Rect[] path = new Rect[0];
        public float groundY = -0.32f;
        [Tooltip("바닥 가장자리 밖 계단 구간 길이")]
        public float stepDepth = 0.5f;

        [Header("마당 자유 이동")]
        [Tooltip("켜면 섬 땅 어디든 걸어갈 수 있음(끄면 방 + 오솔길만)")]
        public bool freeYard = true;
        [Tooltip("섬 가장자리에서 이만큼 안쪽까지만")]
        public float islandMargin = 0.9f;
        [Tooltip("벽 두께(뒷벽·옆벽 막는 상자)")]
        public float wallThickness = 0.3f;
        [Tooltip("나무 기둥 등 둥근 장애물 (x, z, 반지름)")]
        public Vector3[] posts = new Vector3[0];

        /// <summary>실행 중에 붙는 둥근 장애물(마당 호박·버섯·돌 — 채집하면 빠짐). (x, z, 반지름)</summary>
        readonly System.Collections.Generic.List<Vector3> dynamicPosts = new System.Collections.Generic.List<Vector3>();

        public void AddPost(Vector3 post) { if (!dynamicPosts.Contains(post)) dynamicPosts.Add(post); }
        public void RemovePost(Vector3 post) => dynamicPosts.Remove(post);

        System.Collections.Generic.IEnumerable<Vector3> AllPosts()
        {
            foreach (var t in posts) yield return t;
            foreach (var t in dynamicPosts) yield return t;
        }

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

        /// <summary>오두막 씬에 걷기 영역이 없으면 레이아웃 값으로 하나 만듦(마당 자유 이동이 씬을 다시 만들지 않아도 되게).</summary>
        public static void Ensure(SceneLayout L)
        {
            if (L?.room == null || CollisionWorld.Area != null || FindFirstObjectByType<CottageYardPath>() != null) return;
            var go = new GameObject("YardWalkArea");
            go.SetActive(false);
            var a = go.AddComponent<CottageYardPath>();
            var wb = L.room.walkBoundsUnity;
            var fl = L.room.floorUnity;
            a.room = Rect.MinMaxRect(wb.xMin, wb.zMin, wb.xMax, wb.zMax);
            a.floor = Rect.MinMaxRect(fl.xMin, fl.zMin, fl.xMax, fl.zMax);
            a.groundY = L.outdoor != null ? L.outdoor.groundY : -0.32f;
            a.posts = TreePosts(L);
            go.SetActive(true);
        }

        /// <summary>바깥 나무 줄기(레이아웃 outdoor.trees, 줄기 지름 약 0.46 × scale).</summary>
        public static Vector3[] TreePosts(SceneLayout L)
        {
            if (L?.outdoor?.trees == null) return new Vector3[0];
            var list = new System.Collections.Generic.List<Vector3>();
            foreach (var t in L.outdoor.trees)
                if (t.world != null && t.world.Length >= 3) list.Add(new Vector3(t.world[0], t.world[2], 0.3f * t.scale));
            return list.ToArray();
        }

        static bool In(Rect rc, float x, float z, float r) =>
            x >= rc.xMin + r && x <= rc.xMax - r && z >= rc.yMin + r && z <= rc.yMax - r;

        bool InIsland(float x, float z, float r) => freeYard && IslandShape.Inside(x, z, islandMargin + r);

        bool InArea(float x, float z, float r)
        {
            // 방 안은 예전처럼 걷기 범위 가장자리까지(반경의 40%만 띄움)
            if (In(room, x, z, r * 0.4f)) return true;
            foreach (var rc in path)
                if (In(rc, x, z, r)) return true;
            return InIsland(x, z, r * 0.4f);
        }

        /// <summary>뒷벽(-Z)·옆벽(+X): 바닥 가장자리 바깥쪽 두께 wallThickness 상자(바닥 끝에서 조금 더 늘림).</summary>
        Rect BackWall => Rect.MinMaxRect(floor.xMin - 0.3f, floor.yMin - wallThickness, floor.xMax + wallThickness, floor.yMin);
        Rect SideWall => Rect.MinMaxRect(floor.xMax, floor.yMin - wallThickness, floor.xMax + wallThickness, floor.yMax + 0.3f);

        bool Blocked(float x, float z, float r)
        {
            if (!freeYard) return false;
            if (InBox(BackWall, x, z, r) || InBox(SideWall, x, z, r)) return true;
            foreach (var t in AllPosts())
                if (new Vector2(x - t.x, z - t.y).magnitude < t.z + r) return true;
            return false;
        }

        static bool InBox(Rect b, float x, float z, float r) =>
            x > b.xMin - r && x < b.xMax + r && z > b.yMin - r && z < b.yMax + r;

        public bool Inside(float x, float z, float r) => InArea(x, z, r) && !Blocked(x, z, r);

        public void Constrain(ref Vector3 p, float r)
        {
            if (!InArea(p.x, p.z, 0f))
            {
                float m = r * 0.4f, best = float.MaxValue;
                var p0 = p;
                var q = p;
                void Take(float x, float z)
                {
                    float d = (x - p0.x) * (x - p0.x) + (z - p0.z) * (z - p0.z);
                    if (d < best) { best = d; q = new Vector3(x, p0.y, z); }
                }
                for (int i = -1; i < path.Length; i++)
                {
                    var rc = i < 0 ? room : path[i];
                    Take(Mathf.Clamp(p.x, rc.xMin + m, rc.xMax - m), Mathf.Clamp(p.z, rc.yMin + m, rc.yMax - m));
                }
                if (freeYard)
                {
                    // 섬 가장자리 안쪽으로 반지름 방향으로 당김
                    float a = IslandShape.AngleOf(p.x, p.z);
                    float rad = Mathf.Max(0f, IslandShape.Radius(a) - islandMargin - m - 0.01f);
                    var c = IslandShape.Point(a, rad, p.y);
                    Take(c.x, c.z);
                }
                p = q;
            }
            if (!freeYard) return;
            PushOut(ref p, BackWall, r);
            PushOut(ref p, SideWall, r);
            foreach (var t in AllPosts())
            {
                var d = new Vector2(p.x - t.x, p.z - t.y);
                float min = t.z + r;
                if (d.magnitude < min)
                {
                    var n = d.sqrMagnitude > 1e-8f ? d.normalized : Vector2.right;
                    p.x = t.x + n.x * min;
                    p.z = t.y + n.y * min;
                }
            }
        }

        static void PushOut(ref Vector3 p, Rect b, float r)
        {
            if (!InBox(b, p.x, p.z, r)) return;
            // 가장 가까운 면으로
            float l = p.x - (b.xMin - r), rr = (b.xMax + r) - p.x, d = p.z - (b.yMin - r), u = (b.yMax + r) - p.z;
            float min = Mathf.Min(Mathf.Min(l, rr), Mathf.Min(d, u));
            if (min == l) p.x = b.xMin - r;
            else if (min == rr) p.x = b.xMax + r;
            else if (min == d) p.z = b.yMin - r;
            else p.z = b.yMax + r;
        }

        public float Height(float x, float z)
        {
            float dx = Mathf.Max(0f, Mathf.Max(floor.xMin - x, x - floor.xMax));
            float dz = Mathf.Max(0f, Mathf.Max(floor.yMin - z, z - floor.yMax));
            float d = Mathf.Sqrt(dx * dx + dz * dz);
            if (d <= 0f) return 0f;
            // 두 칸 계단 느낌: 가장자리에서 한 칸, 반쯤에서 또 한 칸(부드럽게 이어서 발이 튀지 않게)
            float t = Mathf.Clamp01(d / Mathf.Max(0.01f, stepDepth));
            return Mathf.Lerp(0f, groundY, Mathf.SmoothStep(0f, 1f, t));
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.4f, 1f, 0.4f, 0.8f);
            Gizmos.DrawWireCube(new Vector3(room.center.x, 0.05f, room.center.y), new Vector3(room.width, 0.01f, room.height));
            foreach (var rc in path)
                Gizmos.DrawWireCube(new Vector3(rc.center.x, groundY + 0.05f, rc.center.y), new Vector3(rc.width, 0.01f, rc.height));
            Gizmos.color = new Color(1f, 0.4f, 0.3f, 0.8f);
            foreach (var w in new[] { BackWall, SideWall })
                Gizmos.DrawWireCube(new Vector3(w.center.x, 0.5f, w.center.y), new Vector3(w.width, 1f, w.height));
        }
    }
}
