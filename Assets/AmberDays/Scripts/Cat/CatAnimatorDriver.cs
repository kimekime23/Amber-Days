using System.Collections.Generic;
using UnityEngine;

namespace AmberDays.Cat
{
    /// <summary>
    /// 리깅된 고양이 모델용: CatBrain 값을 Animator 파라미터로 넘김.
    /// 파라미터 이름·의미는 CharacterWork/CAT_ANIMATION_SPEC.md 참고. 컨트롤러에 없는 파라미터는 건너뜀.
    /// headBone을 지정하면 플레이어 쳐다보기를 머리 본 회전으로 덧입힘(클립에 고개 돌리기가 없어도 됨).
    /// </summary>
    [RequireComponent(typeof(CatBrain))]
    public class CatAnimatorDriver : MonoBehaviour
    {
        public Animator animator;
        [Tooltip("비워 두면 Humanoid가 아니므로 이름에 'head'가 든 본을 찾음")]
        public Transform headBone;
        [Tooltip("머리 본 로컬 회전에 덧입힐 축(본 방향에 따라 다름). autoHeadYawAxis가 켜져 있으면 무시")]
        public Vector3 headYawAxis = Vector3.up;
        [Tooltip("매 프레임 고양이의 위쪽(transform.up)을 머리 본 로컬 축으로 바꿔 돌림 → FBX 본 축 방향과 상관없이 좌우로 돎")]
        public bool autoHeadYawAxis = true;
        public float speedDamp = 0.1f;

        static readonly int MoveSpeedId = Animator.StringToHash("MoveSpeed");
        static readonly int PoseId = Animator.StringToHash("Pose");
        static readonly int HeadYawId = Animator.StringToHash("HeadYaw");
        static readonly int JumpId = Animator.StringToHash("Jump");
        static readonly int JumpUpId = Animator.StringToHash("JumpUp");
        static readonly int ElevatedId = Animator.StringToHash("Elevated");
        static readonly int BeggingId = Animator.StringToHash("Begging");

        CatBrain brain;
        readonly HashSet<int> has = new HashSet<int>();
        float headYaw;

        void Start()
        {
            brain = GetComponent<CatBrain>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (animator == null)
            {
                enabled = false;
                return;
            }
            foreach (var p in animator.parameters) has.Add(p.nameHash);
            if (headBone == null)
                foreach (var t in animator.GetComponentsInChildren<Transform>())
                    if (t.name.ToLowerInvariant().Contains("head")) { headBone = t; break; }
            brain.JumpStarted += OnJump;
        }

        void OnDestroy()
        {
            if (brain != null) brain.JumpStarted -= OnJump;
        }

        void OnJump(bool up)
        {
            if (animator == null) return;
            if (has.Contains(JumpUpId)) animator.SetBool(JumpUpId, up);
            if (has.Contains(JumpId)) animator.SetTrigger(JumpId);
        }

        void Update()
        {
            if (has.Contains(MoveSpeedId)) animator.SetFloat(MoveSpeedId, brain.Speed, speedDamp, Time.deltaTime);
            if (has.Contains(PoseId)) animator.SetInteger(PoseId, (int)brain.Pose);
            if (has.Contains(ElevatedId)) animator.SetBool(ElevatedId, brain.Elevation > 0.1f);
            // follow 중 1m 앞에 도착해 앉음 → Cat_Sit_Beg
            if (has.Contains(BeggingId))
                animator.SetBool(BeggingId, brain.state == CatBrain.State.Follow && brain.Pose == CatBrain.PoseKind.Sit);
            headYaw = Anim.Damp(headYaw, brain.HeadYaw, 8f, Time.deltaTime);
            if (has.Contains(HeadYawId)) animator.SetFloat(HeadYawId, headYaw / 52f);
        }

        void LateUpdate()
        {
            // 컨트롤러가 HeadYaw를 안 쓰면 머리 본을 직접 돌림
            if (headBone != null && !has.Contains(HeadYawId) && Mathf.Abs(headYaw) > 0.01f)
            {
                var axis = autoHeadYawAxis ? Quaternion.Inverse(headBone.rotation) * transform.up : headYawAxis;
                headBone.localRotation *= Quaternion.AngleAxis(headYaw, axis);
            }
        }
    }
}
