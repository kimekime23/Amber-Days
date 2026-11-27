using UnityEngine;

namespace AmberDays.Player
{
    /// <summary>
    /// AmberGirl Animator 래퍼. 컨트롤러 구조는 Editor/AmberGirlCharacterBuilder가 생성함.
    /// - 이동: SetMoveSpeed(m/s). 걷기/달리기 클립은 In-place이며 고유 속도(Walk 0.375, Run 1.24 m/s, 키 1m 기준)가 있어
    ///   이 속도로 이동하면 발이 미끄러지지 않음. 그보다 빠르면 LocoSpeedMul로 재생 속도를 올림.
    /// - 상호작용: Play(Action) 트리거, 반복 상태 종료는 Leave().
    /// - 좌석/침대: Sit_Down·Stand_Up·Lie_Down·Wake_Up 클립의 RootBlend(0=바닥 서는 점, 1=좌석/침대 점)를 읽어
    ///   게임이 루트 위치를 보간 (RootBlend 프로퍼티).
    /// - Turn_Left/Right만 루트 회전 모션이 있어 OnAnimatorMove에서 회전만 적용.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class PlayerAnimator : MonoBehaviour
    {
        public const float WalkNativeSpeed = 0.375f;   // m/s at character height 1.0
        public const float RunNativeSpeed = 1.2405f;

        public enum Action
        {
            Stretch, Wave, Turn_Left, Turn_Right, Relax,
            Sit_Down, Stand_Up, Sit_Drink, Sit_Eat, Write_Desk, Lie_Down, Wake_Up,
            Pick_Up, Put_Down,
            Kneel_Down, Kneel_Up, Add_Firewood, Light_Fire, Roast_Food, Flip_Food,
            Eat_Food, Pour_Drink, Drink,
            Pet_Cat, Feed_Cat, Hold_Cat, Play_With_Cat,
            Open_Book, Close_Book, Look_Out_Window,
        }

        static readonly int MoveSpeedId = Animator.StringToHash("MoveSpeed");
        static readonly int LocoMulId = Animator.StringToHash("LocoSpeedMul");
        static readonly int RootBlendId = Animator.StringToHash("RootBlend");
        static readonly int LeaveId = Animator.StringToHash("Leave");
        static readonly int CarryingId = Animator.StringToHash("Carrying");
        static readonly int HoldingCatId = Animator.StringToHash("HoldingCat");

        [Tooltip("이동 속도 → 애니메이터 반영 스무딩(초)")]
        public float speedDamp = 0.08f;
        [Tooltip("Turn 클립의 루트 회전을 캐릭터에 적용")]
        public bool applyTurnRotation = true;

        Animator anim;
        int upperLayer = -1;
        float upperWeight, upperTarget;

        public Animator Animator => anim;
        /// <summary>좌석/침대 진입·이탈 클립의 루트 보간값 (0 = 서는 점, 1 = 좌석·침대 점).</summary>
        public float RootBlend => anim ? anim.GetFloat(RootBlendId) : 0f;
        /// <summary>캐릭터 스케일을 반영한 고유 걷기/달리기 속도.</summary>
        public float WalkSpeed => WalkNativeSpeed * transform.lossyScale.y;
        public float RunSpeed => RunNativeSpeed * transform.lossyScale.y;

        void Awake()
        {
            anim = GetComponent<Animator>();
            upperLayer = anim.GetLayerIndex("UpperBody");
        }

        /// <summary>실제 이동 속도(m/s)를 넣으면 블렌드와 재생 속도를 맞춤.</summary>
        public void SetMoveSpeed(float metersPerSecond)
        {
            float s = Mathf.Max(0f, metersPerSecond) / Mathf.Max(0.01f, transform.lossyScale.y);
            anim.SetFloat(MoveSpeedId, s, speedDamp, Time.deltaTime);
            anim.SetFloat(LocoMulId, s > RunNativeSpeed ? s / RunNativeSpeed : 1f);
        }

        public void Play(Action action) => anim.SetTrigger(action.ToString());

        /// <summary>반복 상태(창밖 보기, 고양이 안기, 굽기, 글쓰기)에서 빠져나옴.</summary>
        public void Leave() => anim.SetTrigger(LeaveId);

        /// <summary>양손 들기(장작 등). 걷는 동안에도 상체 레이어가 안는 자세를 유지.</summary>
        public void SetCarrying(bool on) { anim.SetBool(CarryingId, on); RefreshUpper(); }
        public void SetHoldingCat(bool on) { anim.SetBool(HoldingCatId, on); RefreshUpper(); }

        void RefreshUpper() => upperTarget = (anim.GetBool(CarryingId) || anim.GetBool(HoldingCatId)) ? 1f : 0f;

        void Update()
        {
            if (upperLayer < 0) return;
            upperWeight = Mathf.MoveTowards(upperWeight, upperTarget, Time.deltaTime / 0.2f);
            anim.SetLayerWeight(upperLayer, upperWeight);
        }

        void OnAnimatorMove()
        {
            // 위치는 게임(PlayerController/ActionRunner)이 제어. Turn 클립의 회전만 반영.
            if (applyTurnRotation) transform.rotation *= anim.deltaRotation;
        }
    }
}
