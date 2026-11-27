using System;
using System.Linq;
using AmberDays.Interaction;
using AmberDays.Player;
using AmberDays.World;
using UnityEngine;
using Random = UnityEngine.Random;

namespace AmberDays.Cat
{
    /// <summary>
    /// 고양이 행동(프로토타입 Cat): wander, toSleep, sleep, idle, groom, follow, attend, petted, eat, jump.
    /// 위치·방향·상태만 정하고, 보이는 모양은 따로 둠:
    ///  - 자식에 Animator가 있으면 CatAnimatorDriver가 파라미터로 전달(리깅 모델)
    ///  - 없으면 CatPlaceholderBody가 기본 도형 몸을 만들어 절차적으로 자세를 잡음
    /// 애니메이션 쪽에 필요한 값은 Pose, Speed, HeadYaw, JumpStarted/Landed로 공개.
    /// </summary>
    public class CatBrain : MonoBehaviour
    {
        public enum State { Wander, ToSleep, Sleep, Idle, Groom, Follow, Attend, Petted, Eat, Jump }

        /// <summary>애니메이션이 보여 줄 자세. 상태와 거의 같지만 follow는 걷기/앉기로 나뉨.</summary>
        public enum PoseKind { Walk, Sit, Groom, Sleep, Petted, Eat, Jump }

        public const float JumpDuration = 0.55f;
        public const float JumpArc = 0.42f;

        public TextAsset layoutJson;
        public State state = State.Sleep;
        public float Yaw;
        public float radius = 0.2f;
        public float walkSpeed = 0.8f;
        public float followSpeed = 1.6f;

        public float Elevation { get; private set; }
        public Vector3 Position => transform.position;
        public Vector3 Forward => Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward;
        public float Timer => timer;
        public CatSleepSpot Spot => spot;

        /// <summary>현재 이동 속도(m/s). 걷기 블렌드에 씀.</summary>
        public float Speed { get; private set; }
        /// <summary>목표를 향해 걷는 중인지(정지 시 0으로 감쇠).</summary>
        public bool Moving { get; private set; }
        /// <summary>플레이어를 볼 때 머리 좌우 각도(도, ±52 제한). 안 볼 때 0.</summary>
        public float HeadYaw { get; private set; }
        public bool LookingAtPlayer { get; private set; }
        public PoseKind Pose { get; private set; } = PoseKind.Sleep;
        /// <summary>점프 진행 0..1(점프 중이 아니면 0).</summary>
        public float JumpProgress { get; private set; }
        /// <summary>끼여서 목표를 다시 고른 횟수(점검용).</summary>
        public int StuckRepicks { get; private set; }

        /// <summary>점프 시작(true = 올라감, false = 내려옴).</summary>
        public event Action<bool> JumpStarted;
        public event Action Landed;

        float timer;
        Vector3 target;
        CatSleepSpot spot;
        CatSleepSpot[] spots = Array.Empty<CatSleepSpot>();
        float stuck;
        Vector3 lastPos;
        readonly System.Collections.Generic.List<Vector3> path = new System.Collections.Generic.List<Vector3>();
        int pathIndex;
        Vector3 pathGoal;
        float repathTimer;
        GameObject treat;

        // 점프
        Vector3 jumpFrom, jumpTo;
        float jumpT;
        Action onLand;

        void Start()
        {
            spots = FindObjectsByType<CatSleepSpot>(FindObjectsSortMode.None).OrderBy(s => s.name).ToArray();
            if (layoutJson != null)
            {
                var L = SceneLayout.Parse(layoutJson.text);
                radius = L.cat.radius;
                walkSpeed = L.cat.walkSpeed > 0f ? L.cat.walkSpeed : walkSpeed;
                followSpeed = L.cat.followSpeed > 0f ? L.cat.followSpeed : followSpeed;
                spot = spots.FirstOrDefault(s => s.spotName == L.cat.startSpot);
                if (Enum.TryParse<State>(L.cat.startState, true, out var st)) state = st;
            }
            if (spot == null && spots.Length > 0) spot = spots[0];
            if (spot != null)
            {
                transform.position = spot.transform.position;
                Elevation = spot.transform.position.y;
            }
            Yaw = 137f;
            timer = 16f;
            lastPos = transform.position;

            // 보이는 모양: 리깅 모델(Animator)이 있으면 그걸, 없으면 임시 몸
            var animator = GetComponentInChildren<Animator>();
            if (animator != null)
            {
                var d = GetComponent<CatAnimatorDriver>();
                if (d == null) d = gameObject.AddComponent<CatAnimatorDriver>();
                d.animator = animator;
            }
            else if (GetComponent<CatPlaceholderBody>() == null) gameObject.AddComponent<CatPlaceholderBody>();

            // 상호작용 지점(Interact_cat)을 고양이에 붙여 같이 다니게
            var ip = FindObjectsByType<InteractionPoint>(FindObjectsSortMode.None).FirstOrDefault(i => i.targetName == "cat");
            if (ip != null)
            {
                ip.transform.SetParent(transform, false);
                ip.transform.localPosition = Vector3.zero;
                var ci = ip.GetComponent<CatInteractable>();
                if (ci == null) ci = ip.gameObject.AddComponent<CatInteractable>();
                ci.cat = this;
            }
        }

        public void Set(State s, float t)
        {
            state = s;
            timer = t;
            path.Clear();
        }

        /// <summary>플레이어 상호작용 시작 시 앉아서 바라봄(먹거나 뛰는 중이면 무시).</summary>
        public void Attend(float t)
        {
            if (state == State.Eat || state == State.Jump) return;
            Set(State.Attend, t);
        }

        /// <summary>지정한 잠자리로 가서 자게 함(높은 곳이면 먼저 내려옴). 점검·연출용.</summary>
        public void GoSleepAt(CatSleepSpot s)
        {
            if (s == null || state == State.Jump) return;
            Down(() =>
            {
                spot = s;
                target = ApproachOf(s);
                Set(State.ToSleep, 25f);
            });
        }

        public void StartEating(GameObject treatObj)
        {
            treat = treatObj;
            Set(State.Eat, 3.2f);
        }

        // ---------- 목표 고르기 ----------

        /// <summary>랜덤 지점(30%는 플레이어 근처 ±2.5), 막힌 곳은 다시 뽑기.</summary>
        void PickTarget()
        {
            var player = PlayerController.Instance;
            var b = CollisionWorld.Bounds;
            for (int i = 0; i < 40; i++)
            {
                float x, z;
                if (player != null && Random.value < 0.3f)
                {
                    x = player.Position.x + Random.Range(-2.5f, 2.5f);
                    z = player.Position.z + Random.Range(-2.5f, 2.5f);
                }
                else
                {
                    x = Random.Range(b.xMin + 0.4f, b.xMax - 0.4f);
                    z = Random.Range(b.yMin + 0.5f, b.yMax - 0.35f);
                }
                if (!CollisionWorld.Blocked(x, z, 0.3f))
                {
                    target = new Vector3(x, 0f, z);
                    return;
                }
            }
            target = new Vector3(-2f, 0f, 3f);
        }

        /// <summary>잠자리 가중치: 러그 2곳은 불이 켜져 있으면 3.</summary>
        CatSleepSpot ChooseSpot()
        {
            if (spots.Length == 0) return null;
            var fire = FindFire();
            bool lit = fire != null && fire.lit;
            var w = spots.Select(s => (s.spotName == "rug" || s.spotName == "rug2") && lit ? 3f : 1f).ToArray();
            float r = Random.value * w.Sum();
            for (int i = 0; i < spots.Length; i++)
            {
                r -= w[i];
                if (r <= 0f) return spots[i];
            }
            return spots[0];
        }

        FirePlace fireCache;
        FirePlace FindFire()
        {
            if (fireCache == null) fireCache = FindFirstObjectByType<FirePlace>();
            return fireCache;
        }

        static Vector3 ApproachOf(CatSleepSpot s)
        {
            var p = s.approachPoint != null ? s.approachPoint.position : s.transform.position;
            return new Vector3(p.x, 0f, p.z);
        }

        static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        static bool IsHigh(CatSleepSpot s) => s.transform.position.y > 0.1f;

        // ---------- 이동 ----------

        /// <summary>
        /// 목표로 한 걸음. 가구를 돌아가도록 GridPath 경유점을 따라감(목표가 바뀌거나 따라오기 중 0.5초마다 다시 계산).
        /// 목표(또는 목표가 막혔을 때 가장 가까운 빈 곳)에 0.22m 안으로 오면 true.
        /// </summary>
        bool MoveTo(float dt, float spd)
        {
            repathTimer -= dt;
            if (path.Count == 0 || (pathGoal - target).sqrMagnitude > 0.09f || (state == State.Follow && repathTimer < 0f))
            {
                GridPath.Find(Position, target, radius, path);
                pathGoal = target;
                pathIndex = 0;
                repathTimer = 0.5f;
            }
            var end = path[path.Count - 1];
            if (Flat(target - Position) < 0.22f || Flat(end - Position) < 0.22f) return true;
            while (pathIndex < path.Count - 1 && Flat(path[pathIndex] - Position) < 0.25f) pathIndex++;
            var wp = path[pathIndex];
            Yaw = Anim.AngDamp(Yaw, Anim.YawTo(Position, wp), 6f, dt);
            Speed = Anim.Damp(Speed, spd, 4f, dt);
            var p = transform.position + Forward * Speed * dt;
            CollisionWorld.Collide(ref p, radius);
            transform.position = p;
            return false;
        }

        void BeginJump(Vector3 to, float toY, Action next)
        {
            bool up = toY > Elevation;
            state = State.Jump;
            jumpFrom = transform.position;
            jumpTo = new Vector3(to.x, toY, to.z);
            jumpT = 0f;
            onLand = next;
            Yaw = Anim.YawTo(jumpFrom, jumpTo);
            Speed = 0f;
            JumpStarted?.Invoke(up);
        }

        /// <summary>높은 곳이면 접근점으로 뛰어내린 뒤 next, 아니면 바로 next.</summary>
        void Down(Action next)
        {
            if (Elevation > 0.1f && spot != null && spot.approachPoint != null) BeginJump(ApproachOf(spot), 0f, next);
            else
            {
                Elevation = 0f;
                next();
            }
        }

        void StartWander(float t)
        {
            PickTarget();
            Set(State.Wander, t);
        }

        // ---------- 갱신 ----------

        void Update()
        {
            float dt = Time.deltaTime;
            var player = PlayerController.Instance;
            var pp = player != null ? player.Position : Position + Forward * 10f;
            float dP = new Vector2(pp.x - Position.x, pp.z - Position.z).magnitude;
            bool wantsTreat = player != null && player.Held != null && player.Held.type == "treat";

            if (wantsTreat && dP < 8f && (state == State.Idle || state == State.Wander || state == State.Groom))
            {
                if (Elevation > 0.1f) Down(() => Set(State.Follow, 99f));
                else Set(State.Follow, 99f);
            }
            if (wantsTreat && state == State.Sleep && dP < 3.5f) Down(() => Set(State.Follow, 99f));

            timer -= dt;
            bool moving = false;
            LookingAtPlayer = false;

            switch (state)
            {
                case State.Wander:
                {
                    bool ok = MoveTo(dt, walkSpeed);
                    moving = !ok;
                    Pose = PoseKind.Walk;
                    if (ok || timer < 0f)
                    {
                        float night = TimeOfDay.Instance != null ? TimeOfDay.Instance.Night : 0f;
                        float r = night > 0.5f ? 0.6f + Random.value * 0.4f : Random.value;
                        if (r < 0.4f) Set(State.Idle, Random.Range(3f, 6f));
                        else if (r < 0.62f) Set(State.Groom, Random.Range(3f, 5f));
                        else if (r < 0.85f && (spot = ChooseSpot()) != null)
                        {
                            target = ApproachOf(spot);
                            Set(State.ToSleep, 25f);
                        }
                        else StartWander(12f);
                    }
                    break;
                }
                case State.ToSleep:
                {
                    bool ok = MoveTo(dt, walkSpeed);
                    moving = !ok;
                    Pose = PoseKind.Walk;
                    if (ok || timer < 0f)
                    {
                        if (IsHigh(spot))
                            BeginJump(spot.transform.position, spot.transform.position.y, () =>
                            {
                                Yaw = Random.Range(0f, 360f);
                                Set(State.Sleep, Random.Range(16f, 28f));
                            });
                        else Set(State.Sleep, Random.Range(16f, 28f));
                    }
                    break;
                }
                case State.Idle:
                    Pose = PoseKind.Sit;
                    if (dP < 4.5f) LookingAtPlayer = true;
                    if (timer < 0f) Down(() => StartWander(12f));
                    break;
                case State.Groom:
                    Pose = PoseKind.Groom;
                    if (timer < 0f) Set(State.Idle, Random.Range(2f, 4f));
                    break;
                case State.Sleep:
                    Pose = PoseKind.Sleep;
                    // 가구를 옮기면 잠자리를 따라감
                    if (spot != null)
                    {
                        var s = spot.transform.position;
                        if (new Vector2(s.x - Position.x, s.z - Position.z).sqrMagnitude < 1f)
                            transform.position = new Vector3(s.x, transform.position.y, s.z);
                    }
                    if (timer < 0f) Set(State.Idle, Random.Range(2f, 4f));
                    break;
                case State.Jump:
                {
                    jumpT += dt;
                    float k = Mathf.Clamp01(jumpT / JumpDuration);
                    JumpProgress = k;
                    Pose = PoseKind.Jump;
                    var p = Vector3.Lerp(jumpFrom, jumpTo, k);
                    p.y += Mathf.Sin(k * Mathf.PI) * JumpArc;
                    transform.position = p;
                    if (k >= 1f)
                    {
                        Elevation = jumpTo.y;
                        JumpProgress = 0f;
                        var next = onLand;
                        onLand = null;
                        Landed?.Invoke();
                        if (next != null) next();
                        else Set(State.Idle, 3f);
                    }
                    break;
                }
                case State.Follow:
                    if (!wantsTreat)
                    {
                        Set(State.Idle, 3f);
                        break;
                    }
                    target = new Vector3(pp.x, 0f, pp.z);
                    if (dP > 1f)
                    {
                        MoveTo(dt, followSpeed);
                        moving = true;
                        Pose = PoseKind.Walk;
                    }
                    else
                    {
                        Pose = PoseKind.Sit;
                        LookingAtPlayer = true;
                        Yaw = Anim.AngDamp(Yaw, Anim.YawTo(Position, pp), 5f, dt);
                    }
                    break;
                case State.Attend:
                    Pose = PoseKind.Sit;
                    LookingAtPlayer = true;
                    Yaw = Anim.AngDamp(Yaw, Anim.YawTo(Position, pp), 5f, dt);
                    if (timer < 0f) Set(State.Idle, Random.Range(3f, 5f));
                    break;
                case State.Petted:
                    Pose = PoseKind.Petted;
                    if (timer < 0f) Set(State.Idle, Random.Range(4f, 6f));
                    break;
                case State.Eat:
                    Pose = PoseKind.Eat;
                    if (treat != null)
                    {
                        Yaw = Anim.AngDamp(Yaw, Anim.YawTo(Position, treat.transform.position), 6f, dt);
                        treat.transform.localScale *= 1f - dt * 0.35f;
                    }
                    if (timer < 0f)
                    {
                        if (treat != null) Destroy(treat);
                        treat = null;
                        Vfx.Heart(Position + Vector3.up * 0.6f, 0.2f);
                        Set(State.Idle, Random.Range(4f, 6f));
                    }
                    break;
            }

            // 1.2초 동안 거의 못 움직이면 목표 다시 고르기
            if (moving)
            {
                if (Vector3.Distance(transform.position, lastPos) < dt * 0.15f)
                {
                    stuck += dt;
                    if (stuck > 1.2f)
                    {
                        stuck = 0f;
                        StuckRepicks++;
                        StartWander(10f);
                    }
                }
                else stuck = 0f;
                lastPos = transform.position;
            }
            else Speed = Anim.Damp(Speed, 0f, 6f, dt);
            Moving = moving;

            if (state != State.Jump)
            {
                var p = transform.position;
                p.y = Anim.Damp(p.y, Elevation, 10f, dt);
                transform.position = p;
            }

            HeadYaw = LookingAtPlayer ? Mathf.Clamp(Mathf.DeltaAngle(Yaw, Anim.YawTo(Position, pp)), -52f, 52f) : 0f;
            transform.rotation = Quaternion.Euler(0f, Yaw, 0f);
        }
    }
}
