using System;
using UnityEngine;

namespace AmberDays.Player
{
    /// <summary>
    /// 손/가슴 소켓과 애니메이션 이벤트 수신기 (Animator와 같은 오브젝트에 있어야 이벤트가 전달됨).
    /// 소켓 본: LeftHand_Socket, RightHand_Socket (+Y 손 앞쪽, +Z 위), Carry_Socket (가슴 앞, 양손 아이템·고양이).
    /// 이벤트 이름: OnPropAttach / OnPropDetach / OnPropSwap / OnInteractionHit / OnFootstep (클립별 시각은 AmberGirl_animations.json).
    /// </summary>
    public class CharacterSockets : MonoBehaviour
    {
        public enum Socket { LeftHand, RightHand, Carry }

        public Transform leftHand, rightHand, carry;

        public event Action<string> PropAttach, PropDetach, PropSwap, InteractionHit, Footstep;

        void Awake()
        {
            if (leftHand == null) leftHand = FindDeep(transform, "LeftHand_Socket");
            if (rightHand == null) rightHand = FindDeep(transform, "RightHand_Socket");
            if (carry == null) carry = FindDeep(transform, "Carry_Socket");
        }

        public Transform Get(Socket s) => s == Socket.LeftHand ? leftHand : s == Socket.RightHand ? rightHand : carry;

        /// <summary>소품을 소켓에 붙임. 소품 원점 = 쥐는 점, 로컬 오프셋은 소품별로 조정.</summary>
        public void Attach(Transform prop, Socket s, Vector3 localPos = default, Quaternion? localRot = null)
        {
            if (prop == null) return;
            var worldScale = prop.lossyScale;
            var parent = Get(s);
            prop.SetParent(parent, false);
            prop.localPosition = localPos;
            prop.localRotation = localRot ?? Quaternion.identity;
            // 캐릭터 키 배율(PlayerController.characterHeight)로 모델이 커져도 소품은 원래 크기 유지
            var ps = parent != null ? parent.lossyScale : Vector3.one;
            prop.localScale = new Vector3(worldScale.x / ps.x, worldScale.y / ps.y, worldScale.z / ps.z);
        }

        public void Detach(Transform prop, Transform newParent = null)
        {
            if (prop != null) prop.SetParent(newParent, true);
        }

        // ---- AnimationEvent receivers -------------------------------------------------
        void OnPropAttach(string socket) => PropAttach?.Invoke(socket);
        void OnPropDetach(string socket) => PropDetach?.Invoke(socket);
        void OnPropSwap(string prop) => PropSwap?.Invoke(prop);
        void OnInteractionHit(string what) => InteractionHit?.Invoke(what);
        void OnFootstep(string foot) => Footstep?.Invoke(foot);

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
