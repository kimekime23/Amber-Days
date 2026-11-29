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

        [Tooltip("이 캐릭터 키 ÷ 프로토타입 캐릭터 키(1.48 m). 이동 속도와 충돌 반경에 곱함")]
        public float heightScale = 1f / 1.48f;
        public float walkSpeed = 3.2f;
        public float runSpeed = 5.2f;
        public float radius = 0.28f;

        public float Yaw;
        public HeldItem Held { get; private set; }
        public Seat Seat { get; private set; }
        public PlayerAction Action { get; private set; }
        public bool Reading;
        public bool Painting;

        public bool Busy => Action != null;
        public bool IsLying => Seat != null && Seat.type == Seat.SeatType.Bed;
        public Vector3 Position => transform.position;
        public Vector3 Forward => Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward;
        public Vector3 HeadPosition => transform.position + Vector3.up * 0.82f + Forward * 0.15f;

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
            }
            transform.rotation = Quaternion.Euler(0f, Yaw, 0f);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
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
                    float spd = (run ? runSpeed : walkSpeed) * heightScale * len;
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
            if (Action != null && Action.holdHeight.HasValue) p.y = Mathf.Lerp(Action.holdHeight.Value, 0f, Action.moveK);
            else p.y = Anim.Damp(p.y, Seat != null ? Seat.sitHeight : 0f, 8f, dt);
            transform.SetPositionAndRotation(p, Quaternion.Euler(0f, Yaw, 0f));
            if (anim != null) anim.SetMoveSpeed(Action != null || Seat != null ? 0f : speed);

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
                float k = Anim.Ease(Mathf.Clamp01((a.time - a.toDelay) / a.toDuration));
                a.moveK = k;
                var target = a.to.Value;
                p.x = Mathf.Lerp(a.from.x, target.x, k);
                p.z = Mathf.Lerp(a.from.z, target.z, k);
            }
            if (!float.IsNaN(a.targetYaw)) Yaw = Anim.AngDamp(Yaw, a.targetYaw, 10f, dt);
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

        public void Run(PlayerAction a)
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

        public HeldItem Give(string type)
        {
            ClearHeld();
            var h = HeldItem.Create(type, ItemDef(type));
            Held = h;
            if (sockets != null)
                sockets.Attach(h.transform, h.hands == 2 ? CharacterSockets.Socket.Carry : CharacterSockets.Socket.RightHand);
            else
            {
                h.transform.SetParent(transform, false);
                h.transform.localPosition = new Vector3(0.15f, 0.5f, 0.2f);
            }
            if (anim != null) anim.SetCarrying(h.hands == 2);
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
            ClearHeld();
        }

        public Transform Socket(CharacterSockets.Socket s) => sockets != null && sockets.Get(s) != null ? sockets.Get(s) : transform;

        /// <summary>대상에서 플레이어 쪽으로 dist만큼 떨어진 서는 점(충돌 반영).</summary>
        public Vector3 StandPoint(Vector3 target, float dist)
        {
            var d = transform.position - target;
            d.y = 0f;
            if (d.sqrMagnitude < 1e-4f) d = Vector3.back;
            var q = target + d.normalized * dist;
            q.y = 0f;
            CollisionWorld.Collide(ref q, radius * heightScale);
            return q;
        }

        // ------------------------------------------------------------ 좌석

        public void Sit(Seat s)
        {
            bool bed = s.type == Seat.SeatType.Bed;
            Seat = s;
            float off = bed ? 0f : 0.03f;
            var a = new PlayerAction(bed ? 0.9f : 0.65f)
            {
                to = s.transform.position - s.transform.forward * off,
                toDuration = 0.55f,
                faceYaw = s.transform.eulerAngles.y,
            };
            a.At(0f, () => Play(PlayerAnimator.Action.Sit_Down));
            if (bed) a.At(0.5f, () => Play(PlayerAnimator.Action.Lie_Down));
            Run(a);
        }

        /// <summary>E 또는 이동 입력 → 0.6초 동안 일어서는 위치로(침대는 깨는 동작 뒤에).</summary>
        public void StandUp()
        {
            var s = Seat;
            if (s == null) return;
            bool bed = s.type == Seat.SeatType.Bed;
            Seat = null;
            sleepT = 0f;
            if (bed) Play(PlayerAnimator.Action.Wake_Up);
            Play(PlayerAnimator.Action.Stand_Up);
            if (face != null) face.SetExpression(CharacterFace.Expression.Neutral);
            Run(new PlayerAction(bed ? 1.5f : 0.6f)
            {
                to = s.standUpPoint != null ? s.standUpPoint.position : transform.position - s.transform.forward * 0.8f,
                toDuration = 0.5f,
                toDelay = bed ? 0.9f : 0f,
                faceYaw = s.transform.eulerAngles.y,
                holdHeight = transform.position.y,
            });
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
