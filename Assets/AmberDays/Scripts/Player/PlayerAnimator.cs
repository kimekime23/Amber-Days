using UnityEngine;

namespace AmberDays.Player
{
    /// <summary>
    /// AmberGirl Animator 래퍼. 컨트롤러 구조는 Editor/AmberGirlCharacterBuilder가 생성함.
    /// - 이동: SetMoveSpeed(m/s). 걷기/달리기 클립은 In-place이며 고유 속도(Walk 1.29, Run 2.14 m/s, 키 1m 기준)가 있어
    ///   그 속도로 이동하면 발이 미끄러지지 않음. 그보다 빠르면 LocoSpeedMul로 재생 속도를 올림.
    /// - 상호작용: Play(Action) 트리거, 반복 상태 종료는 Leave().
    /// - 좌석/침대: Sit_Down·Stand_Up·Lie_Down·Wake_Up 클립의 RootBlend(0=바닥에 서는 위치, 1=좌석/침대 위)를 읽어
    ///   게임이 루트 위치를 보간 (RootBlend 프로퍼티).
    /// - Turn_Left/Right만 루트 회전 모션이 있어 OnAnimatorMove에서 회전만 적용.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class PlayerAnimator : MonoBehaviour
    {
        public const float WalkNativeSpeed = 1.2903f;  // m/s at character height 1.0 (통통 튀는 걸음, 초당 4걸음)
        public const float RunNativeSpeed = 2.1429f;   // 체공 있는 달리기

        public enum Action
        {
            Stretch, Wave, Turn_Left, Turn_Right, Relax,
            Sit_Down, Stand_Up, Sit_Drink, Sit_Eat, Write_Desk, Lie_Down, Wake_Up,
            Pick_Up, Put_Down,
            Kneel_Down, Kneel_Up, Add_Firewood, Light_Fire, Roast_Food, Flip_Food,
            Eat_Food, Pour_Drink, Drink,
            Pet_Cat, Feed_Cat, Hold_Cat, Play_With_Cat,
            Open_Book, Close_Book, Look_Out_Window,
            Swing_Pan,
            Bed_Scoot_In,   // 침대 가장자리에 앉은 상태 → 다리 올려 침대 위로(끝나면 자동으로 Lie_Down)
        }

        static readonly int MoveSpeedId = Animator.StringToHash("MoveSpeed");
        static readonly int LocoMulId = Animator.StringToHash("LocoSpeedMul");
        static readonly int RootBlendId = Animator.StringToHash("RootBlend");
        static readonly int LeaveId = Animator.StringToHash("Leave");
        static readonly int CarryingId = Animator.StringToHash("Carrying");
        static readonly int HoldingCatId = Animator.StringToHash("HoldingCat");
        static readonly int HoldingPanId = Animator.StringToHash("HoldingPan");
        static readonly int BlanketFoldId = Animator.StringToHash("BlanketFold");
        static readonly int BlanketCoverId = Animator.StringToHash("BlanketCover");

        [Tooltip("이동 속도 → 애니메이션 반영 스무딩(초)")]
        public float speedDamp = 0.08f;
        [Tooltip("Turn 클립의 루트 회전을 캐릭터에 적용")]
        public bool applyTurnRotation = true;

        Animator anim;
        int upperLayer = -1;
        float upperWeight, upperTarget;

        public Animator Animator => anim;
        /// <summary>좌석/침대 진입·이탈 클립의 루트 보간값 (0 = 서는 위치, 1 = 좌석·침대 위).</summary>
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
        /// <summary>프라이팬을 든 채 이동(상체 레이어 Pan_Hold). 휘두르기는 Play(Action.Swing_Pan).</summary>
        public void SetHoldingPan(bool on) { anim.SetBool(HoldingPanId, on); RefreshUpper(); }

        /// <summary>침대 이불 블렌드셰이프용 (0..1). Lie_Down/Cover_Blanket/Sleep/Wake_Up 클립 커브가 구동.</summary>
        public float BlanketFold => anim ? anim.GetFloat(BlanketFoldId) : 0f;
        public float BlanketCover => anim ? anim.GetFloat(BlanketCoverId) : 0f;

        /// <summary>
        /// 지금 상태가 state면 RootBlend(invert면 1-RootBlend), 아니면 -1.
        /// 좌석·침대 오르내리기에서 루트 이동을 클립 커브에 붙일 때 씀(다른 상태의 RootBlend 값에 끌려가지 않게).
        /// state로 넘어가는 중에는 -1: 그동안 RootBlend는 이전 상태와 섞인 값이라(커브 없는 상태는 0 → invert면 1) 한 번에 끝까지 튐.
        /// </summary>
        public float StateRootBlend(string state, bool invert)
        {
            if (anim == null) return -1f;
            if (anim.GetCurrentAnimatorStateInfo(0).shortNameHash != Animator.StringToHash(state)) return -1f;
            float rb = Mathf.Clamp01(anim.GetFloat(RootBlendId));
            return invert ? 1f - rb : rb;
        }

        void RefreshUpper() => upperTarget = (anim.GetBool(CarryingId) || anim.GetBool(HoldingCatId) || anim.GetBool(HoldingPanId)) ? 1f : 0f;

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
