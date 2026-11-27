using System;
using System.Collections.Generic;
using UnityEngine;

namespace AmberDays.World
{
    /// <summary>바닥 평면(XZ) 위의 충돌 모양. 가구 로컬 좌표 기준.</summary>
    [Serializable]
    public struct FootprintCollider
    {
        public enum Shape { Circle, Box }

        public Shape shape;
        public Vector2 center;       // 로컬 (x, z)
        public Vector2 halfExtents;  // Box
        public float radius;         // Circle

        /// <summary>월드 좌표의 충돌 모양. Box는 yawDeg만큼 회전된 상태.</summary>
        public struct World
        {
            public Shape shape;
            public Vector2 center;
            public Vector2 halfExtents;
            public float radius;
            public float yawDeg;
        }
    }

    /// <summary>
    /// 가구 한 점(이동 가능 가구와 벽에 붙은 고정 가구 모두). 프로토타입의 furn() + hooks에 대응.
    /// 좌석·소품·고양이 잠자리·조명 앵커는 이 오브젝트의 자식이라 옮기면 같이 따라옴.
    /// 충돌처럼 자식이 아닌 의존 대상은 Moved 이벤트로 갱신.
    /// </summary>
    [DisallowMultipleComponent]
    public class FurnitureInstance : MonoBehaviour
    {
        public string id;
        public string label;
        public bool movable = true;

        [Header("기본 배치 (scene_layout.json unityDefault)")]
        public Vector3 defaultPosition;
        public float defaultYawDeg;

        [Header("크기")]
        public Vector3 sizeMeters;
        public Bounds localBounds;
        public bool isFlatRug;
        public float editSelectRadius = 0.5f;

        [Header("충돌 (로컬 XZ)")]
        public List<FootprintCollider> colliders = new List<FootprintCollider>();

        [Tooltip("임시 모델이나 FBX 래퍼가 들어가는 자식. FBX 교체 시 이 아래만 바뀜.")]
        public Transform visualRoot;

        public event Action<FurnitureInstance> Moved;

        public float YawDeg => transform.eulerAngles.y;

        void OnEnable() => FurnitureRegistry.Register(this);
        void OnDisable() => FurnitureRegistry.Unregister(this);

        public void SetPose(Vector3 position, float yawDeg)
        {
            position.y = 0f;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yawDeg, 0f));
            NotifyMoved();
        }

        public void ResetToDefault() => SetPose(defaultPosition, defaultYawDeg);

        public void NotifyMoved()
        {
            CollisionWorld.MarkDirty();
            Moved?.Invoke(this);
        }

        /// <summary>로컬 XZ → 월드 XZ.</summary>
        public Vector2 LocalToWorldXZ(Vector2 local)
        {
            var w = transform.TransformPoint(new Vector3(local.x, 0f, local.y));
            return new Vector2(w.x, w.z);
        }

        public IEnumerable<FootprintCollider.World> GetWorldColliders()
        {
            foreach (var c in colliders)
            {
                yield return new FootprintCollider.World
                {
                    shape = c.shape,
                    center = LocalToWorldXZ(c.center),
                    halfExtents = c.halfExtents,
                    radius = c.radius,
                    yawDeg = YawDeg,
                };
            }
        }

        void OnDrawGizmos()
        {
            Gizmos.color = movable ? new Color(0.35f, 0.85f, 0.35f, 0.9f) : new Color(0.55f, 0.55f, 0.55f, 0.9f);
            var m = Gizmos.matrix;
            Gizmos.matrix = Matrix4x4.TRS(transform.position + Vector3.up * 0.02f, transform.rotation, Vector3.one);
            foreach (var c in colliders)
            {
                var ctr = new Vector3(c.center.x, 0f, c.center.y);
                if (c.shape == FootprintCollider.Shape.Box)
                    Gizmos.DrawWireCube(ctr, new Vector3(c.halfExtents.x * 2f, 0.01f, c.halfExtents.y * 2f));
                else
                    GizmoUtil.DrawCircleXZ(ctr, c.radius);
            }
            Gizmos.matrix = m;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.52f, 0.11f, 0.9f);
            GizmoUtil.DrawCircleXZ(transform.position + Vector3.up * 0.03f, editSelectRadius);
        }
    }

    public static class GizmoUtil
    {
        public static void DrawCircleXZ(Vector3 center, float radius, int segments = 32)
        {
            var prev = center + new Vector3(radius, 0f, 0f);
            for (int i = 1; i <= segments; i++)
            {
                float a = i / (float)segments * Mathf.PI * 2f;
                var p = center + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
                Gizmos.DrawLine(prev, p);
                prev = p;
            }
        }

        public static void DrawDiamond(Vector3 center, float size)
        {
            var up = center + Vector3.up * size;
            var dn = center - Vector3.up * size;
            var l = center + Vector3.left * size * 0.7f;
            var r = center + Vector3.right * size * 0.7f;
            var f = center + Vector3.forward * size * 0.7f;
            var b = center + Vector3.back * size * 0.7f;
            foreach (var s in new[] { l, r, f, b })
            {
                Gizmos.DrawLine(up, s);
                Gizmos.DrawLine(dn, s);
            }
        }
    }
}
