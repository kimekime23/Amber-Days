using System;
using System.Collections.Generic;
using UnityEngine;

namespace AmberDays.Player
{
    /// <summary>
    /// 상호작용 하나 = 시간축 행동(프로토타입 player.run). interactions.json의 duration·events 시각을 그대로 씀.
    /// - to: 행동 시작 후 toDur 동안 이 지점으로 이동(ease)
    /// - face / faceYaw: 바라볼 대상
    /// - At(t, fn): t초에 한 번 실행
    /// - update(t, dt): 매 프레임
    /// - end: 끝나면 실행
    /// </summary>
    public class PlayerAction
    {
        public float duration;
        public Vector3? to;
        public float toDuration = 0.35f;
        public float toDelay;
        public Vector3? face;
        public float? faceYaw;
        /// <summary>값이 있으면 루트 높이를 이 값에서 시작해 to 이동과 함께 바닥(0)으로 내림(좌석에서 일어날 때).</summary>
        public float? holdHeight;
        /// <summary>to로 걸어가는 구간이면 이동 속도(m/s)를 애니메이터에 넘겨 걷기 모션을 씀.</summary>
        public float walkSpeed;
        /// <summary>to 이동을 ease 없이 일정 속도로(경로 여러 구간을 이어 걸을 때).</summary>
        public bool linear;
        /// <summary>true면 to까지 먼저 걸어가지 않고 바로 시작(걷는 구간 자체, 좌석으로 들어가는 이동처럼 가구 안이 목표일 때).</summary>
        public bool direct;
        /// <summary>to 이동 진행도(0..1)를 시간 대신 이 값으로(예: 클립 RootBlend 커브 → 발이 바닥·좌석에 붙은 채로 이동). 되돌아가지 않음.</summary>
        public Func<float> progress;
        /// <summary>to 이동과 함께 루트 높이를 이 범위로 보간(좌석·침대에 오르내릴 때).</summary>
        public float? heightFrom, heightTo;
        /// <summary>to 이동과 함께 방향도 이 범위로 보간(침대 위에서 몸을 돌리며 옮겨 앉을 때, 클립 커브에 맞춰).</summary>
        public float? yawFrom, yawTo;
        public Action<float, float> update;
        public Action end;

        internal readonly List<(float t, Action fn)> events = new List<(float, Action)>();
        internal float time;
        internal Vector3 from;
        internal float targetYaw = float.NaN;
        /// <summary>to 이동 진행도 0..1(ease 적용).</summary>
        internal float moveK;

        public PlayerAction(float duration) { this.duration = duration; }

        public PlayerAction At(float t, Action fn)
        {
            events.Add((t, fn));
            return this;
        }

        public float T => time;
    }
}
