using AmberDays.Player;
using UnityEngine;

namespace AmberDays.World
{
    /// <summary>
    /// classic_wooden_bed의 자식 "Blanket"(블렌드셰이프 Folded / Covered)을 플레이어 애니메이션 커브에 맞춰 움직임.
    /// 플레이어가 이 침대의 LieRoot 근처에 있을 때만 BlanketFold / BlanketCover 값을 따르고,
    /// 떠나면 마지막 상태(접힘 등)를 그대로 유지한다.
    /// 가구 FBX는 애니메이션 없이 임포트돼 이불이 MeshRenderer로 들어오므로, 시작할 때 SkinnedMeshRenderer로 바꿔 끼움.
    /// 눕는 위치는 자식 "LieRoot" (FBX 교체 때 좌석이 여기로 옮겨짐).
    /// </summary>
    public class BedBlanket : MonoBehaviour
    {
        [Tooltip("이불 오브젝트(MeshRenderer든 SkinnedMeshRenderer든). 비우면 자식에서 'Blanket'을 찾음")]
        public Transform blanketObject;
        public Transform lieRoot;
        public PlayerAnimator player;
        [Tooltip("플레이어 루트가 LieRoot에서 이 거리 안이면 이 침대의 이불을 구동")]
        public float followRadius = 0.9f;

        SkinnedMeshRenderer blanket;
        int foldIdx = -1, coverIdx = -1;

        void Awake()
        {
            if (blanketObject == null) blanketObject = FindDeep(transform, "Blanket");
            if (lieRoot == null) lieRoot = FindDeep(transform, "LieRoot");
            if (player == null) player = FindFirstObjectByType<PlayerAnimator>();
            if (blanketObject == null) return;
            blanket = blanketObject.GetComponent<SkinnedMeshRenderer>();
            if (blanket == null && blanketObject.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null && mf.sharedMesh.blendShapeCount > 0)
            {
                var mesh = mf.sharedMesh;
                var mr = blanketObject.GetComponent<MeshRenderer>();
                var mats = mr != null ? mr.sharedMaterials : null;
                var shadows = mr != null ? mr.shadowCastingMode : UnityEngine.Rendering.ShadowCastingMode.On;
                if (mr != null) Destroy(mr);
                Destroy(mf);
                blanket = blanketObject.gameObject.AddComponent<SkinnedMeshRenderer>();
                blanket.sharedMesh = mesh;
                if (mats != null) blanket.sharedMaterials = mats;
                blanket.shadowCastingMode = shadows;
                blanket.localBounds = mesh.bounds;
                blanket.updateWhenOffscreen = false;
            }
            if (blanket && blanket.sharedMesh)
            {
                foldIdx = blanket.sharedMesh.GetBlendShapeIndex("Folded");
                coverIdx = blanket.sharedMesh.GetBlendShapeIndex("Covered");
            }
        }

        void LateUpdate()
        {
            if (blanket == null || player == null) return;
            var center = lieRoot ? lieRoot.position : transform.position;
            if ((player.transform.position - center).sqrMagnitude > followRadius * followRadius) return;
            if (foldIdx >= 0) blanket.SetBlendShapeWeight(foldIdx, Mathf.Clamp01(player.BlanketFold) * 100f);
            if (coverIdx >= 0) blanket.SetBlendShapeWeight(coverIdx, Mathf.Clamp01(player.BlanketCover) * 100f);
        }

        static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t)
            {
                var r = FindDeep(c, name);
                if (r != null) return r;
            }
            return null;
        }
    }
}
