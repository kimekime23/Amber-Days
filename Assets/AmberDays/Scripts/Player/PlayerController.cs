using System.Collections.Generic;
using AmberDays.Interaction;
using AmberDays.UI;
using AmberDays.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AmberDays.Player
{
    /// <summary>
    /// 플레이어(프로토타입 Player): 카메라 기준 WASD·방향키 이동, Shift 달리기, 원+회전 박스 충돌,
    /// 시간축 행동(PlayerAction), 들고 있는 아이템, 좌석·침대, Q 내려놓기, 밤에 침대에서 자기.
    /// 캐릭터 모델은 자식으로 붙은 프리팹(PlayerAnimator/CharacterSockets/CharacterFace)이라 쉽게 바꿀 수 있음.
    /// </summary>
    [DefaultExecutionOrder(-10)]
    public class PlayerController : MonoBehaviour
    {
        public static PlayerController Instance { get; private set; }
        /// <summary>다이어리·그림판처럼 화면을 덮는 UI가 열려 있으면 이동·상호작용 입력을 막음.</summary>
        public static bool InputBlocked;

        public TextAsset layoutJson;
        public CameraRig cameraRig;
        public PlayerAnimator anim;
        public CharacterSockets sockets;
        public CharacterFace face;

        /// <summary>집·가구·호숫가가 만들어진 기준(프로토타입 캐릭터) 키.</summary>
        public const float PrototypeHeight = 1.48f;

        [Tooltip("캐릭터 키(m). 모델(키 1m FBX)을 이 배율로 키움. 1.48 = 집·가구가 맞춰진 프로토타입 키, 1.0 = 원래 모델 그대로(가구가 크게 보임). " +
                 "이동 속도·충돌 반경·카메라 확대가 같이 따라감")]
        [Range(0.8f, 1.6f)] public float characterHeight = PrototypeHeight;
        [Tooltip("자동 계산: 캐릭터 키 ÷ 프로토타입 키(1.48 m). 이동 속도와 충돌 반경에 곱함")]
        public float heightScale = 1f;
        public float walkSpeed = 3.2f;
        public float runSpeed = 5.2f;
        public float radius = 0.28f;
        [Tooltip("레이아웃(프로토타입) 이동 속도 × heightScale에 곱함. 0.6이면 걷기·달리기 클립이 거의 제 속도(발 미끄럼 없음): 키 1.48m에서 걷기 ≈1.9, 달리기 ≈3.1 m/s")]
        public float speedScale = 0.6f;

        public float Yaw;
        public HeldItem Held { get; private set; }
        public Seat Seat { get; private set; }
        public PlayerAction Action { get; private set; }
        /// <summary>옷 갈아입기(평상복/잠옷). Start에서 모델에 붙임.</summary>
        public CharacterOutfit Outfit { get; private set; }
        public bool Reading;
        public bool Painting;

        public bool Busy => Action != null;
        public bool IsLying => Seat != null && Seat.type == Seat.SeatType.Bed;
        public Vector3 Position => transform.position;
        public Vector3 Forward => Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward;
        public Vector3 HeadPosition => transform.position + Vector3.up * (0.82f * characterHeight) + Forward * (0.15f * characterHeight);

        Dictionary<string, ItemData> items = new Dictionary<string, ItemData>();
        float speed;
        float happyUntil;
        float sleepT, zT;
        bool restLogged, sleeping;

        void Awake()
        {
            Instance = this;
            if (anim == null) anim = GetComponentInChildren<PlayerAnimator>();
            if (sockets == null) sockets = GetComponentInChildren<CharacterSockets>();
            if (face == null) face = GetComponentInChildren<CharacterFace>();
            ApplyCharacterHeight();
            if (layoutJson != null)
            {
                var L = SceneLayout.Parse(layoutJson.text);
                items = L.items ?? items;
                walkSpeed = L.player.walkSpeed;
                runSpeed = L.player.runSpeed;
                radius = L.player.radius;
                var b = L.room.walkBoundsUnity;
                CollisionWorld.Bounds = Rect.MinMaxRect(b.xMin, b.zMin, b.xMax, b.zMax);
                transform.position = LayoutMath.V3(L.player.spawnUnity);
                Yaw = L.player.spawnYawDegUnity;
                CottageYardPath.Ensure(L);   // 마당 섬 자유 이동(씬에 걷기 영역이 없을 때)
            }
            transform.rotation = Quaternion.Euler(0f, Yaw, 0f);
        }

        void Start()
        {
            // 옷(평상복/잠옷): 저장된 옷으로 시작(씬을 옮겨도 유지)
            if (anim != null)
            {
                Outfit = anim.GetComponent<CharacterOutfit>();
                if (Outfit == null) Outfit = anim.gameObject.AddComponent<CharacterOutfit>();
                Outfit.player = this;
                Outfit.Wear(CharacterOutfit.Saved, false);
            }
            // 마당 호박·버섯 채집 + 호박·버섯·돌 충돌(PlayerInteractor.Start보다 먼저: 실행 순서 -10)
            if (layoutJson != null)
            {
                YardHarvest.Setup();
                SoupPot.Setup();   // 스토브 위 수프 냄비(채집한 호박·버섯으로)
                Wardrobe.Setup();  // 트렁크 = 옷장(평상복 ↔ 잠옷)
            }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>모델 루트(Animator)를 characterHeight 배율로, heightScale = 키 ÷ 1.48. 모델 FBX 키는 1m.</summary>
        public void ApplyCharacterHeight()
        {
            heightScale = characterHeight / PrototypeHeight;
            if (anim != null && anim.transform != transform) anim.transform.localScale = Vector3.one * characterHeight;
        }

        void OnValidate()
        {
            heightScale = characterHeight / PrototypeHeight;
        }

        // ------------------------------------------------------------ 갱신

        void Update()
        {
            float dt = Time.deltaTime;
            var mv = ReadMove(out bool run);
            var p = transform.position;

            if (Action != null) StepAction(dt, ref p);
            else if (mv.sqrMagnitude > 1e-4f && !InputBlocked)
            {
                if (Seat != null) StandUp();
                else if (!Reading && !Painting)
                {
                    float len = Mathf.Min(1f, mv.magnitude);
                    float spd = (run ? runSpeed : walkSpeed) * heightScale * speedScale * len;
                    var dir = mv.normalized;
                    p += dir * spd * dt;
                    CollisionWorld.Collide(ref p, radius * heightScale);
                    Yaw = Anim.AngDamp(Yaw, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, 12f, dt);
                    speed = Anim.Damp(speed, spd, 10f, dt);
                }
            }
            else speed = Anim.Damp(speed, 0f, 10f, dt);

            // 앉으면 루트를 좌석 윗면 높이로(클립의 루트 = 좌석면)
            // 일어날 때는 좌석 높이를 유지하다가 옆으로 비켜서는 동안 바닥으로(침대 위에서 꺼지지 않게)
            float ground = CollisionWorld.GroundY(p.x, p.z);   // 마당은 방 바닥보다 낮음
            if (Action != null && Action.heightTo.HasValue) p.y = Mathf.Lerp(Action.heightFrom ?? ground, Action.heightTo.Value, Action.moveK);
            else if (Action != null && Action.holdHeight.HasValue) p.y = Mathf.Lerp(Action.holdHeight.Value, ground, Action.moveK);
            else p.y = Anim.Damp(p.y, Seat != null ? Seat.sitHeight : ground, 8f, dt);
            transform.SetPositionAndRotation(p, Quaternion.Euler(0f, Yaw, 0f));
            if (anim != null) anim.SetMoveSpeed(Action != null ? Action.walkSpeed : Seat != null ? 0f : speed);

            if (face != null && happyUntil > 0f && Time.time > happyUntil)
            {
                happyUntil = 0f;
                face.SetExpression(IsLying ? CharacterFace.Expression.Sleepy : CharacterFace.Expression.Neutral);
            }
            UpdateBed(dt);

            if (cameraRig != null)
            {
                cameraRig.focusing = Action != null || Seat != null || Reading || Painting;
                cameraRig.readingOrPainting = Reading || Painting;
            }
        }

        Vector3 ReadMove(out bool run)
        {
            run = false;
            var kb = Keyboard.current;
            if (kb == null || InputBlocked) return Vector3.zero;
            float x = (kb.dKey.isPressed || kb.rightArrowKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed || kb.leftArrowKey.isPressed ? 1f : 0f);
            float y = (kb.wKey.isPressed || kb.upArrowKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed || kb.downArrowKey.isPressed ? 1f : 0f);
            run = kb.shiftKey.isPressed;
            if (x == 0f && y == 0f) return Vector3.zero;
            var fwd = cameraRig != null ? cameraRig.PlanarForward : Vector3.forward;
            var right = cameraRig != null ? cameraRig.PlanarRight : Vector3.right;
            return fwd * y + right * x;
        }

        void StepAction(float dt, ref Vector3 p)
        {
            var a = Action;
            float prev = a.time;
            bool first = prev <= 0f;
            a.time += dt;
            if (a.to.HasValue)
            {
                float u = Mathf.Clamp01((a.time - a.toDelay) / a.toDuration);
                float k = a.linear ? u : Anim.Ease(u);
                if (a.progress != null)
                {
                    // 클립 커브를 따라감(되돌아가지 않게, 해당 상태가 아니면(-1) 멈춰 있음). 행동이 끝날 때는 목표에 정확히
                    float pr = a.progress();
                    k = pr < 0f ? a.moveK : Mathf.Max(a.moveK, Mathf.Clamp01(pr));
                    if (a.time >= a.duration) k = 1f;
                }
                a.moveK = k;
                var target = a.to.Value;
                p.x = Mathf.Lerp(a.from.x, target.x, k);
                p.z = Mathf.Lerp(a.from.z, target.z, k);
            }
            if (a.yawTo.HasValue) Yaw = Mathf.LerpAngle(a.yawFrom ?? Yaw, a.yawTo.Value, a.moveK);
            else if (!float.IsNaN(a.targetYaw)) Yaw = Anim.AngDamp(Yaw, a.targetYaw, 10f, dt);
            foreach (var (t, fn) in a.events)
                if ((first ? t >= prev : t > prev) && t <= a.time) fn();
            a.update?.Invoke(a.time, dt);
            speed = Anim.Damp(speed, 0f, 12f, dt);
            if (a.time >= a.duration && Action == a)
            {
                Action = null;
                a.end?.Invoke();
            }
        }

        // ------------------------------------------------------------ 행동·아이템

        /// <summary>to까지 이 거리보다 멀면 먼저 걸어감(그보다 가까우면 행동 안에서 살짝 맞춤).</summary>
        const float ApproachMin = 0.15f;

        /// <summary>
        /// 행동 시작. to(서는 자리)가 떨어져 있으면 가구를 피해(GridPath) 걷기 모션으로 먼저 걸어간 뒤 시작 —
        /// 예전에는 0.35~0.55초 동안 직선으로 미끄러져 가구를 통과했음. 앉아 있거나 direct면 바로 시작.
        /// </summary>
        public void Run(PlayerAction a)
        {
            if (a.to.HasValue && !a.direct && Seat == null)
            {
                var here = transform.position; here.y = 0f;
                var goal = a.to.Value; goal.y = 0f;
                if ((goal - here).magnitude > ApproachMin)
                {
                    WalkLegs(PathTo(here, goal), 0, () => RunNow(a));
                    return;
                }
            }
            RunNow(a);
        }

        /// <summary>가구를 피한 걷기 경로(시작점 제외, 마지막 = goal). 방 밖(마당)처럼 격자가 없으면 직선.</summary>
        List<Vector3> PathTo(Vector3 from, Vector3 goal)
        {
            var path = new List<Vector3>();
            // 가구에 딱 붙어 서 있으면(충돌 반경 경계) 출발 칸이 막힌 것으로 잡혀 길찾기가 실패하고 직선으로 가구를 통과함
            // → 반경을 조금씩 줄여 다시 시도
            float r = radius * heightScale;
            foreach (var k in new[] { 0.9f, 0.7f, 0.5f })
            {
                path.Clear();
                if (GridPath.Find(from, goal, r * k, path)) break;
            }
            if (path.Count == 0 || (path[path.Count - 1] - goal).sqrMagnitude > 1e-4f) path.Add(goal);
            for (int i = 0; i < path.Count; i++) { var v = path[i]; v.y = 0f; path[i] = v; }
            return path;
        }

        void RunNow(PlayerAction a)
        {
            a.time = 0f;
            a.from = transform.position;
            var fp = a.to ?? transform.position;
            if (a.faceYaw.HasValue) a.targetYaw = a.faceYaw.Value;
            else if (a.face.HasValue) a.targetYaw = Anim.YawTo(fp, a.face.Value);
            Action = a;
            speed = 0f;
        }

        public void Play(PlayerAnimator.Action clip)
        {
            if (anim != null) anim.Play(clip);
        }

        public void Leave()
        {
            if (anim != null) anim.Leave();
        }

        public void Happy(float seconds)
        {
            if (face == null) return;
            face.SetExpression(CharacterFace.Expression.Happy);
            happyUntil = Time.time + seconds;
        }

        public ItemData ItemDef(string type) => items.TryGetValue(type, out var d) ? d : null;

        public HeldItem Give(string type) => Give(HeldItem.Create(type, ItemDef(type)));

        /// <summary>이미 만든 아이템을 손에 쥠(채집한 호박·버섯처럼 모델을 복제한 것).</summary>
        public HeldItem Give(HeldItem h)
        {
            ClearHeld();
            Held = h;
            if (sockets != null)
                sockets.Attach(h.transform, h.hands == 2 ? CharacterSockets.Socket.Carry : CharacterSockets.Socket.RightHand);
            else
            {
                h.transform.SetParent(transform, false);
                h.transform.localPosition = new Vector3(0.15f, 0.5f, 0.2f);
            }
            if (anim != null) anim.SetCarrying(h.hands == 2);
            GameAudio.Play("sfx_pickup", 0.8f);
            return h;
        }

        /// <summary>들고 있는 아이템을 손에서 떼어 월드로(던지기·내려놓기 연출용).</summary>
        public HeldItem ReleaseHeld()
        {
            var h = Held;
            if (h == null) return null;
            h.transform.SetParent(null, true);
            Held = null;
            if (anim != null) anim.SetCarrying(false);
            GameAudio.Play("sfx_putdown", 0.7f);
            return h;
        }

        public void ClearHeld()
        {
            if (Held == null) return;
            Destroy(Held.gameObject);
            Held = null;
            if (anim != null) anim.SetCarrying(false);
        }

        /// <summary>Q: 들고 있는 것이 연기 퍼프와 함께 사라짐.</summary>
        public void Drop()
        {
            if (Held == null || Busy || Seat != null) return;
            var wp = Held.transform.position;
            for (int i = 0; i < 5; i++) Vfx.Smoke(wp, new Color32(0xf6, 0xe6, 0xcc, 0xff), 0.18f, 0.7f, 0.6f, 0.1f, 0.4f);
            GameAudio.Play("sfx_putdown", 0.6f);
            ClearHeld();
        }

        public Transform Socket(CharacterSockets.Socket s) => sockets != null && sockets.Get(s) != null ? sockets.Get(s) : transform;

        /// <summary>대상에서 플레이어 쪽으로 dist만큼 떨어진 서는 점(충돌 반영).</summary>
        public Vector3 StandPoint(Vector3 target, float dist)
        {
            var d = transform.position - target;
            d.y = 0f;
            if (d.sqrMagnitude < 1e-4f) d = Vector3.back;
            d.Normalize();
            float r = radius * heightScale;
            // 플레이어 쪽 방향부터 좌우로 15°씩 돌려 가며 가구·벽에 안 겹치는 자리(예: 책상 의자가 머그 앞을 막을 때)
            for (int i = 0; i <= 12; i++)
            {
                float ang = (i % 2 == 1 ? 1f : -1f) * ((i + 1) / 2) * 15f;
                var q = target + Quaternion.Euler(0f, ang, 0f) * d * dist;
                q.y = 0f;
                if (!CollisionWorld.Blocked(q.x, q.z, r * 0.9f)) return q;
            }
            var fallback = target + d * dist;
            fallback.y = 0f;
            CollisionWorld.Collide(ref fallback, r);
            return fallback;
        }

        // ------------------------------------------------------------ 좌석

        // 앉기 클립(Sit_Down/Stand_Up)은 서 있는 루트가 좌석점 앞 0.16 m(키 1 m 기준)에서 시작해 RootBlend(0→1)로 좌석점까지 감.
        // 눕기 클립(Lie_Down/Wake_Up)은 침대에 앉은 루트가 눕는 점 앞(발치 쪽) 0.25 m에서 RootBlend로 눕는 점까지 감.
        float SitReach => 0.16f * characterHeight;
        float LieReach => 0.25f * characterHeight;

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
        static float YawOf(Vector3 dir) => Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;


        /// <summary>침대 옆으로 올라가는 자리: 눕는 점 L, 앉아 있는 점 U(L 앞), 침대 가장자리 E(U 옆), 서는 점 S(E 밖), 바깥을 보는 방향.</summary>
        struct BedPlan { public Vector3 L, U, E, S; public float yawLie, yawOut; }
        BedPlan bedPlan;

        BedPlan PlanBed(Seat s)
        {
            var f = Flat(s.transform.forward).normalized;
            var n = Vector3.Cross(Vector3.up, f);
            var plan = new BedPlan { L = Flat(s.transform.position), yawLie = s.transform.eulerAngles.y };
            plan.U = plan.L + f * LieReach;
            float r = radius * heightScale;
            float best = float.MaxValue;
            foreach (var sgn in new[] { 1f, -1f })
            {
                // U에서 옆으로 나가며 침대 충돌 모양 밖이 되는 거리 = 가장자리
                float t = 0f;
                while (t < 2.5f && BedApproach.Distance(s, plan.U + n * (sgn * t)) <= 0f) t += 0.02f;
                var side = n * sgn;
                // 가장자리에서 엉덩이 하나만큼 안쪽에 앉음(가운데로 옮겨 앉는 거리를 줄임)
                var e = plan.U + side * Mathf.Max(0f, t - 0.22f * characterHeight);
                var st = e + side * SitReach;
                // 서는 점 바깥이 다른 가구·벽에 막히면 감점, 가까운 쪽 우선
                bool blocked = CollisionWorld.Blocked(st.x + side.x * 0.3f, st.z + side.z * 0.3f, r);
                float score = (Flat(transform.position) - st).magnitude + (blocked ? 100f : 0f);
                if (score < best)
                {
                    best = score;
                    plan.E = e;
                    plan.S = st;
                    plan.yawOut = YawOf(side);
                }
            }
            return plan;
        }

        /// <summary>
        /// 의자 앞 서는 점(좌석점 + 정면 × SitReach). 식탁처럼 앞에 다른 가구가 있으면 겹치지 않을 때까지 좌석 쪽으로 당김
        /// (그만큼 클립보다 덜 움직이지만 몸이 식탁을 뚫지 않음).
        /// </summary>
        Vector3 ChairFront(Seat s)
        {
            var seat = Flat(s.transform.position);
            var fwd = Flat(s.transform.forward).normalized;
            float reach = SitReach, r = radius * heightScale * 0.6f;
            var own = s.Furniture;
            while (reach > 0.02f && OverlapsOther(seat + fwd * reach, r, own)) reach -= 0.02f;
            return seat + fwd * reach;
        }

        static bool OverlapsOther(Vector3 p, float r, FurnitureInstance own)
        {
            foreach (var f in FurnitureRegistry.All)
            {
                if (f == null || f == own || f.isFlatRug || !f.isActiveAndEnabled) continue;
                foreach (var c in f.GetWorldColliders())
                {
                    if (c.shape == FootprintCollider.Shape.Circle)
                    {
                        if (new Vector2(p.x - c.center.x, p.z - c.center.y).magnitude < c.radius + r) return true;
                        continue;
                    }
                    var l = Quaternion.Euler(0f, -c.yawDeg, 0f) * new Vector3(p.x - c.center.x, 0f, p.z - c.center.y);
                    if (Mathf.Abs(l.x) < c.halfExtents.x + r && Mathf.Abs(l.z) < c.halfExtents.y + r) return true;
                }
            }
            return false;
        }

        public void Sit(Seat s)
        {
            if (s.type == Seat.SeatType.Bed) { SitBed(s); return; }
            // 의자: 좌석 앞까지 걸어가서(가구 피해) 등을 돌리고, Sit_Down의 RootBlend를 따라 좌석으로 들어가며 높이도 같이
            var seat = Flat(s.transform.position);
            var front = ChairFront(s);
            float yaw = s.transform.eulerAngles.y;
            WalkLegs(PathTo(Flat(transform.position), front), 0, () =>
            {
                Seat = s;
                var a = new PlayerAction(1.5f)
                {
                    to = seat, direct = true, toDuration = 1.0f, faceYaw = yaw,
                    progress = anim != null ? () => anim.StateRootBlend("Sit_Down", false) : (System.Func<float>)null,
                    heightFrom = CollisionWorld.GroundY(front.x, front.z), heightTo = s.sitHeight,
                };
                a.At(0f, () => Play(PlayerAnimator.Action.Sit_Down));
                RunNow(a);
            });
        }

        /// <summary>침대: 옆 서는 점 S까지 걸어감 → 바깥을 보고 가장자리 E에 앉음 → 몸을 돌려 U로 → Lie_Down으로 L에 누움.</summary>
        void SitBed(Seat s)
        {
            bedPlan = PlanBed(s);
            var b = bedPlan;
            WalkLegs(PathTo(Flat(transform.position), b.S), 0, () =>
            {
                Seat = s;
                var sit = new PlayerAction(1.5f)
                {
                    to = b.E, direct = true, toDuration = 1.0f, faceYaw = b.yawOut,
                    progress = anim != null ? () => anim.StateRootBlend("Sit_Down", false) : (System.Func<float>)null,
                    heightFrom = CollisionWorld.GroundY(b.S.x, b.S.z), heightTo = s.sitHeight,
                };
                sit.At(0f, () => Play(PlayerAnimator.Action.Sit_Down));
                sit.end = () =>
                {
                    // 손 짚고 다리를 침대 위로 올리며 몸을 돌려 앉은 자리 U로(Bed_Scoot_In 커브에 맞춰 이동·회전). 끝나면 컨트롤러가 Lie_Down으로
                    var turn = new PlayerAction(1.5f)
                    {
                        to = b.U, direct = true, toDuration = 1.2f, yawFrom = b.yawOut, yawTo = b.yawLie,
                        progress = anim != null ? () => anim.StateRootBlend("Bed_Scoot_In", false) : (System.Func<float>)null,
                        heightFrom = s.sitHeight, heightTo = s.sitHeight,
                    };
                    turn.At(0f, () => Play(PlayerAnimator.Action.Bed_Scoot_In));
                    turn.end = () =>
                    {
                        var lie = new PlayerAction(1.6f)
                        {
                            to = b.L, direct = true, toDuration = 1.2f, faceYaw = b.yawLie,
                            progress = anim != null ? () => anim.StateRootBlend("Lie_Down", false) : (System.Func<float>)null,
                            heightFrom = s.sitHeight, heightTo = s.sitHeight,
                        };
                        // Lie_Down은 Bed_Scoot_In이 끝나면 컨트롤러가 자동으로 넘어감(트리거를 또 걸면 나중에 다시 눕게 됨)
                        RunNow(lie);
                    };
                    RunNow(turn);
                };
                RunNow(sit);
            });
        }

        void WalkLegs(List<Vector3> legs, int i, System.Action done)
        {
            var from = transform.position;
            from.y = 0f;
            if (i >= legs.Count) { done(); return; }
            var to = legs[i];
            var d = to - from;
            float dist = d.magnitude;
            if (dist < 0.05f) { WalkLegs(legs, i + 1, done); return; }
            float v = walkSpeed * heightScale * speedScale;
            RunNow(new PlayerAction(dist / v)
            {
                to = to,
                direct = true,
                toDuration = dist / v,
                faceYaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg,
                walkSpeed = v,
                linear = true,
                end = () => WalkLegs(legs, i + 1, done),
            });
        }

        /// <summary>
        /// E 또는 이동 입력 → 일어남. 의자: Stand_Up의 RootBlend를 따라 좌석 앞으로(높이도 같이), 그 자리가 막혀 있으면 일어서는 자리까지 걸어감.
        /// 침대: Wake_Up으로 앉은 자리 U → 몸을 돌려 가장자리 E → Stand_Up으로 옆 서는 점 S(예전엔 침대 위에서 일어서는 자리로 미끄러졌음).
        /// </summary>
        public void StandUp()
        {
            var s = Seat;
            if (s == null) return;
            sleepT = 0f;
            if (face != null) face.SetExpression(CharacterFace.Expression.Neutral);
            if (s.type == Seat.SeatType.Bed) { StandUpBed(s); return; }
            Seat = null;
            var seat = Flat(transform.position);
            var front = ChairFront(s);
            var a = new PlayerAction(1.4f)
            {
                to = front, direct = true, toDuration = 0.9f, faceYaw = s.transform.eulerAngles.y,
                progress = anim != null ? () => anim.StateRootBlend("Stand_Up", true) : (System.Func<float>)null,
                heightFrom = transform.position.y, heightTo = CollisionWorld.GroundY(front.x, front.z),
            };
            a.At(0f, () => Play(PlayerAnimator.Action.Stand_Up));
            a.end = () => StepClear(s);
            RunNow(a);
        }

        void StandUpBed(Seat s)
        {
            // 침대에 오를 때의 자리(bedPlan)가 이 침대 것이 아니면(씬 시작부터 누워 있었거나 침대가 옮겨짐) 다시 계산
            if ((Flat(s.transform.position) - bedPlan.L).sqrMagnitude > 0.01f) bedPlan = PlanBed(s);
            var b = bedPlan;
            float h = s.sitHeight;
            var wake = new PlayerAction(3.2f)
            {
                to = b.U, direct = true, toDuration = 2.4f, faceYaw = b.yawLie,
                progress = anim != null ? () => anim.StateRootBlend("Wake_Up", true) : (System.Func<float>)null,
                heightFrom = h, heightTo = h,
            };
            wake.At(0f, () => Play(PlayerAnimator.Action.Wake_Up));
            wake.end = () =>
            {
                // Wake_Up이 끝나면 컨트롤러가 Bed_Scoot_Out으로 넘어감: 손 짚고 다리를 침대 밖으로 돌리며 가장자리로(커브에 맞춰 이동·회전)
                var turn = new PlayerAction(1.5f)
                {
                    to = b.E, direct = true, toDuration = 1.2f, yawFrom = b.yawLie, yawTo = b.yawOut,
                    progress = anim != null ? () => anim.StateRootBlend("Bed_Scoot_Out", true) : (System.Func<float>)null,
                    heightFrom = h, heightTo = h,
                };
                turn.end = () =>
                {
                    Seat = null;
                    var up = new PlayerAction(1.4f)
                    {
                        to = b.S, direct = true, toDuration = 0.9f, faceYaw = b.yawOut,
                        progress = anim != null ? () => anim.StateRootBlend("Stand_Up", true) : (System.Func<float>)null,
                        heightFrom = h, heightTo = CollisionWorld.GroundY(b.S.x, b.S.z),
                    };
                    up.At(0f, () => Play(PlayerAnimator.Action.Stand_Up));
                    up.end = () => StepClear(s);
                    RunNow(up);
                };
                RunNow(turn);
            };
            RunNow(wake);
        }

        /// <summary>
        /// 일어선 자리가 가구·벽에 겹치면 가장 가까운 빈 자리로 걸어서 비켜남(미끄러지지 않게).
        /// 가는 길에 가구(앉았던 의자 포함)에 더 파고드는 곳은 빼서, 식탁과 의자 사이에서 옆으로 빠져나옴.
        /// </summary>
        void StepClear(Seat s)
        {
            var p = Flat(transform.position);
            float r = radius * heightScale;
            var q = p;
            CollisionWorld.Collide(ref q, r);
            if ((Flat(q) - p).sqrMagnitude < 0.0025f) return;
            float pen0 = FurniturePen(p, r * 0.5f);
            for (float d = 0.1f; d <= 1.2f; d += 0.1f)
                for (int i = 0; i < 16; i++)
                {
                    var c = p + Quaternion.Euler(0f, i * 22.5f, 0f) * Vector3.forward * d;
                    if (CollisionWorld.Blocked(c.x, c.z, r)) continue;
                    bool deeper = false;
                    for (int k = 1; k < 8 && !deeper; k++) deeper = FurniturePen(Vector3.Lerp(p, c, k / 8f), r * 0.5f) > pen0 + 0.01f;
                    if (deeper) continue;
                    WalkLegs(new List<Vector3> { c }, 0, () => { });
                    return;
                }
            WalkLegs(PathTo(p, Flat(q)), 0, () => { });
        }

        /// <summary>p(반지름 r)가 가구 바닥 모양에 파고든 깊이의 합.</summary>
        static float FurniturePen(Vector3 p, float r)
        {
            float sum = 0f;
            foreach (var f in FurnitureRegistry.All)
            {
                if (f == null || f.isFlatRug || !f.isActiveAndEnabled) continue;
                foreach (var c in f.GetWorldColliders())
                {
                    if (c.shape == FootprintCollider.Shape.Circle)
                    {
                        sum += Mathf.Max(0f, c.radius + r - new Vector2(p.x - c.center.x, p.z - c.center.y).magnitude);
                        continue;
                    }
                    var l = Quaternion.Euler(0f, -c.yawDeg, 0f) * new Vector3(p.x - c.center.x, 0f, p.z - c.center.y);
                    float ex = c.halfExtents.x + r - Mathf.Abs(l.x), ez = c.halfExtents.y + r - Mathf.Abs(l.z);
                    if (ex > 0f && ez > 0f) sum += Mathf.Min(ex, ez);
                }
            }
            return sum;
        }

        /// <summary>가구 배치 모드에 들어갈 때: 앉아 있으면 그 자리에서 바로 일어서는 위치로 옮김.</summary>
        public void ForceStand()
        {
            var s = Seat;
            if (s == null) return;
            bool bed = s.type == Seat.SeatType.Bed;
            Seat = null;
            sleepT = 0f;
            var q = s.standUpPoint != null ? s.standUpPoint.position : transform.position - s.transform.forward * 0.8f;
            q.y = 0f;
            transform.position = q;
            if (bed) Play(PlayerAnimator.Action.Wake_Up);
            Play(PlayerAnimator.Action.Stand_Up);
            if (face != null) face.SetExpression(CharacterFace.Expression.Neutral);
        }

        /// <summary>침대: Z 입자, 2.5초 쉬면 rest 스탬프, 밤(night&gt;0.6)에 3.5초 누워 있으면 페이드 후 7:18.</summary>
        void UpdateBed(float dt)
        {
            if (!IsLying || Action != null || InputBlocked)
            {
                sleepT = 0f;
                restLogged = false;
                return;
            }
            if (face != null && happyUntil <= 0f) face.SetExpression(CharacterFace.Expression.Sleepy);
            zT -= dt;
            if (zT < 0f)
            {
                zT = 1.6f;
                Vfx.Z(transform.position + Vector3.up * 0.55f + Forward * 0.1f);
            }
            sleepT += dt;
            if (sleepT > 2.5f && !restLogged)
            {
                restLogged = true;
                SaveService.LogEvent("rest");
            }
            var tod = TimeOfDay.Instance;
            if (tod != null && tod.Night > 0.6f && sleepT > 3.5f && !sleeping)
            {
                sleeping = true;
                HudView.Fade(() =>
                {
                    tod.SetHour(7.3f);
                    SaveService.LogEvent("sleep");
                    sleepT = 0f;
                    sleeping = false;
                }, () => HudView.Toast("좋은 아침이에요"));
            }
        }
    }
}
