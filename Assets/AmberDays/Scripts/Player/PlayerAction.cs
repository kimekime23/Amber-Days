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
