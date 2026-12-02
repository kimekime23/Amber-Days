using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AmberDays
{
    /// <summary>
    /// 정사영 쿼터뷰 카메라 (scene_layout.json camera).
    /// - 기본: 방 중앙에서 플레이어 쪽으로 28%, 상호작용 중엔 플레이어(+0.8)로 다가가며 확대
    /// - 드래그로 시점 회전(yaw/pitch 범위 제한), 휠로 확대
    /// - 지수 감쇠: 위치 3/s, 줌 2.6/s
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CameraRig : MonoBehaviour
    {
        public TextAsset layoutJson;
        [Tooltip("따라갈 대상(플레이어). 없으면 플레이어 시작 위치를 씀")]
        public Transform follow;

        [Header("상태 (다른 시스템이 설정)")]
        public bool focusing;
        public bool readingOrPainting;
        public bool editMode;
        public bool allowDrag = true;
        [Tooltip("다른 시스템이 잠깐 시점을 잡을 때(낚시 등): 이 점을 바라보고 zoomOverride로 확대. 끝나면 null / 0")]
        [System.NonSerialized] public Vector3? focusOverride;
        [System.NonSerialized] public float zoomOverride;

        [Header("값 (JSON에서 읽음)")]
        public float yaw = 135f;
        public float pitch = 35.5f;
        public Vector2 yawRange = new Vector2(103.5f, 166.5f);
        public Vector2 pitchRange = new Vector2(23f, 54f);
        public float distance = 60f;
        public float orthoLandscape = 7.6f;
        public Vector2 wheelRange = new Vector2(0.75f, 2.6f);
        public float zoomInteracting = 1.85f;
        public float zoomReading = 2.2f;
        [Tooltip("평소 확대 배율. 따라가는 대상에 PlayerController가 있으면 1.48 ÷ 캐릭터 키로 자동 설정(키 1.48 m → 1). 휠로 조절 가능")]
        public float defaultZoom = 1.48f;

        [Header("기준점 (실내는 방 중앙, 호숫가는 씬 빌더가 바꿈)")]
        [Tooltip("방 중앙 three(0.1, 0.9, 0) → Unity(-0.1, 0.9, 0)")]
        public Vector3 roomCenter = new Vector3(-0.1f, 0.9f, 0f);
        [Tooltip("평소 기준점에서 플레이어 쪽으로 다가가는 비율")]
        [Range(0f, 1f)] public float idleFollow = 0.28f;

        Camera cam;
        Vector3 target;
        Vector3 spawn;
        float zoom = 1f;
        float zoomBase = 1f;
        bool dragging;
        float wheelT;

        /// <summary>이동 입력용: 화면 위쪽 = 카메라 정면을 바닥에 눕힌 방향.</summary>
        public Vector3 PlanarForward => Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        public Vector3 PlanarRight => Quaternion.Euler(0f, yaw, 0f) * Vector3.right;

        void Awake()
        {
            cam = GetComponent<Camera>();
            cam.orthographic = true;
            if (layoutJson != null)
            {
                var L = SceneLayout.Parse(layoutJson.text);
                var c = L.camera;
                pitch = c.eulerUnity[0];
                yaw = c.eulerUnity[1];
                yawRange = LayoutMath.V2(c.yawRangeDeg);
                pitchRange = LayoutMath.V2(c.pitchRangeDeg);
                distance = c.distance;
                orthoLandscape = c.orthoSizeLandscape;
                if (c.zoom != null)
                {
                    zoomInteracting = (float?)c.zoom["interacting"] ?? zoomInteracting;
                    zoomReading = (float?)c.zoom["readingOrPainting"] ?? zoomReading;
                    var w = c.zoom["userWheelRange"]?.ToObject<float[]>();
                    if (w != null) wheelRange = LayoutMath.V2(w);
                }
                spawn = LayoutMath.V3(L.player.spawnUnity);
            }
            // 캐릭터 키가 프로토타입(1.48 m)보다 작으면 그만큼 당겨 화면 속 캐릭터 크기를 프로토타입과 같게
            var pc = follow != null ? follow.GetComponent<AmberDays.Player.PlayerController>() : null;
            if (pc != null) defaultZoom = AmberDays.Player.PlayerController.PrototypeHeight / Mathf.Max(0.1f, pc.characterHeight);
            zoomBase = Mathf.Clamp(defaultZoom, wheelRange.x, wheelRange.y);
            zoom = zoomBase;
            target = Focus();
            Place();
        }

        Vector3 Focus()
        {
            if (focusOverride.HasValue) return focusOverride.Value;
            var p = (follow != null ? follow.position : spawn) + Vector3.up * 0.8f;
            // 확대할수록 화면에 방이 덜 들어오니 플레이어 쪽으로 더 따라감(1.48배 ≈ 0.86)
            float follow01 = Mathf.Clamp01(idleFollow + Mathf.Max(0f, zoomBase - 1f) * 1.2f);
            // 방(걷기 범위) 밖 마당으로 나가면 플레이어를 따라감(1.5 m 나가면 완전히)
            if (follow != null && World.CollisionWorld.Area is World.CottageYardPath)
            {
                var b = World.CollisionWorld.Bounds;
                float ox = Mathf.Max(0f, Mathf.Max(b.xMin - p.x, p.x - b.xMax));
                float oz = Mathf.Max(0f, Mathf.Max(b.yMin - p.z, p.z - b.yMax));
                follow01 = Mathf.Max(follow01, Mathf.Clamp01(Mathf.Sqrt(ox * ox + oz * oz) / 1.5f));
            }
            return Vector3.Lerp(roomCenter, p, focusing && !editMode ? 1f : follow01);
        }

        /// <summary>씬 도착 등 순간이동 뒤: 감쇠 없이 바로 맞춤.</summary>
        public void Snap()
        {
            if (cam == null) cam = GetComponent<Camera>();
            target = Focus();
            Place();
        }

        /// <summary>확대도 감쇠 없이 바로(오프닝처럼 첫 화면부터 zoomOverride로 시작할 때).</summary>
        public void SnapZoom()
        {
            if (cam == null) cam = GetComponent<Camera>();
            if (zoomOverride > 0f) zoom = zoomOverride;
            target = Focus();
            Place();
        }

        static float Damp(float a, float b, float lambda, float dt) => Mathf.Lerp(a, b, 1f - Mathf.Exp(-lambda * dt));
        static Vector3 Damp(Vector3 a, Vector3 b, float lambda, float dt) => Vector3.Lerp(a, b, 1f - Mathf.Exp(-lambda * dt));

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            HandleInput();
            target = Damp(target, Focus(), 3f, dt);
            bool focus = focusing && !editMode;
            float want = editMode ? 1f : zoomOverride > 0f ? zoomOverride : zoomBase * (focus ? (readingOrPainting ? zoomReading : zoomInteracting) : 1f);
            // 휠을 굴린 직후엔 빠르게 따라가 손맛이 바로 오게(평소 상태 전환은 부드럽게 2.6/s)
            wheelT -= dt;
            zoom = Damp(zoom, want, wheelT > 0f ? 9f : 2.6f, dt);
            Place();
        }

        void Place()
        {
            float aspect = cam.aspect;
            float h = Mathf.Max(orthoLandscape, 10.6f / Mathf.Max(0.01f, aspect));
            cam.orthographicSize = h / Mathf.Max(0.01f, zoom);
            var rot = Quaternion.Euler(pitch, yaw, 0f);
            transform.SetPositionAndRotation(target - rot * Vector3.forward * distance, rot);
        }

        void HandleInput()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;
            var pos = mouse.position.ReadValue();

            if (mouse.leftButton.wasPressedThisFrame) dragging = allowDrag && !editMode && !IsPointerOverUI(pos);
            if (!mouse.leftButton.isPressed) dragging = false;
            if (dragging)
            {
                var d = mouse.delta.ReadValue();
                // three: yaw -= dx*.005 rad, pitch += dy*.004 rad (화면 y는 아래가 +) → Unity 각도
                yaw = Mathf.Clamp(yaw + d.x * 0.005f * Mathf.Rad2Deg, yawRange.x, yawRange.y);
                pitch = Mathf.Clamp(pitch - d.y * 0.004f * Mathf.Rad2Deg, pitchRange.x, pitchRange.y);
            }

            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f && !editMode && !IsPointerOverUI(pos))
            {
                // Input System 1.8+ 기본(scrollDeltaBehavior = Uniform)은 휠 한 칸 = ±1, 예전 방식(플랫폼 값)은 ±120.
                // 둘 다 칸 수로 바꿔 한 칸에 15%씩 (위로 굴리면 확대)
                float notches = Mathf.Abs(scroll) >= 10f ? scroll / 120f : scroll;
                zoomBase = Mathf.Clamp(zoomBase * Mathf.Pow(1.15f, notches), wheelRange.x, wheelRange.y);
                wheelT = 0.4f;
            }
        }

        /// <summary>화면 좌표가 UI Toolkit 요소 위에 있는지.</summary>
        public static bool IsPointerOverUI(Vector2 screenPos)
        {
            foreach (var doc in FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
            {
                var root = doc.rootVisualElement;
                var panel = root?.panel;
                if (panel == null) continue;
                var p = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(screenPos.x, Screen.height - screenPos.y));
                var picked = panel.Pick(p);
                if (picked != null && picked != root) return true;
            }
            return false;
        }
    }
}
