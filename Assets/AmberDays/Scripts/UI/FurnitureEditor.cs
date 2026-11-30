using System.Collections.Generic;
using System.Linq;
using AmberDays.Cat;
using AmberDays.Player;
using AmberDays.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AmberDays.UI
{
    /// <summary>
    /// 가구 배치 모드(interactions.json furnitureEdit, 프로토타입 EDIT).
    /// - 들어가기: 우측 상단 '가구 배치' 버튼. 하던 행동이 있으면 거절, 앉아 있으면 바로 일어남
    /// - 고르기: 클릭(가구 렌더러 바운딩 박스 레이캐스트) → 바닥에 주황 링(editSelectRadius)
    /// - 옮기기: 바닥 평면에 투영, 0.05 m 스냅, 걷기 범위 안으로. 좌석·소품·잠자리·조명은 자식이라 같이 따라오고 충돌은 즉시 갱신
    /// - 돌리기: R 45°, Shift+R 15°, 휠 15°(15° 단위 스냅), '↻ 돌리기' 버튼 45°
    /// - 처음 배치로 / 완료(Enter·Esc): 플레이어·고양이를 가구 밖으로 밀어내고 저장(SaveService.layout)
    /// 시작할 때 저장된 배치를 적용함.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class FurnitureEditor : MonoBehaviour
    {
        public static FurnitureEditor Instance { get; private set; }
        public static bool Active => Instance != null && Instance.on;

        public event System.Action<bool> Toggled;

        bool on;
        FurnitureInstance sel;
        bool dragging;
        Vector3 dragOffset;
        VisualElement bar, rotButton;
        Label tip;
        Transform ring;
        Material ringMat;

        void Awake()
        {
            Instance = this;
            ApplySavedLayout();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (ringMat != null) Destroy(ringMat);
        }

        void Start()
        {
            var p = PlayerController.Instance;
            if (p != null)
            {
                var pos = p.transform.position;
                CollisionWorld.Collide(ref pos, p.radius * p.heightScale);
                p.transform.position = pos;
            }
        }

        void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            bar = new VisualElement { name = "editbar", pickingMode = PickingMode.Position };
            bar.style.position = Position.Absolute;
            bar.style.bottom = 26;
            bar.style.left = Length.Percent(50);
            bar.style.translate = new Translate(Length.Percent(-50), 0);
            bar.style.flexDirection = FlexDirection.Row;
            bar.style.alignItems = Align.Center;
            bar.style.backgroundColor = UiKit.CreamP;
            UiKit.Border(bar, 3f, UiKit.WoodD, 22f, 6f);
            UiKit.Pad(bar, 14f, 6f);
            tip = UiKit.Text("", 17f, UiKit.Cocoa);
            tip.style.whiteSpace = WhiteSpace.NoWrap;
            tip.style.marginRight = 10;
            bar.Add(tip);
            if (NewUi.On)
            {
                // 신규 스타일(시험 적용): 바탕 상자 없이 안내 알약 + 둥근 버튼들(완료만 단풍 아이콘)
                bar.style.backgroundColor = Color.clear;
                UiKit.Border(bar, 0f, Color.clear);
                UiKit.Pad(bar, 0f, 0f);
                tip.RemoveFromHierarchy();
                var tipBox = new VisualElement { pickingMode = PickingMode.Ignore };
                tipBox.style.flexDirection = FlexDirection.Row;
                tipBox.style.alignItems = Align.Center;
                NewUi.SetSliced(tipBox, "pill_use_normal", 44f);
                tipBox.style.paddingLeft = tipBox.style.paddingRight = 20;
                tipBox.style.marginRight = 6;
                tip.style.marginRight = 0;
                tip.style.marginBottom = 3;
                tip.style.fontSize = 16;
                tipBox.Add(tip);
                bar.Add(tipBox);
                rotButton = NewUi.Button("↻ 돌리기", () => RotateSel(45f), "use");
                bar.Add(rotButton);
                bar.Add(NewUi.Button("처음 배치로", ResetAll, "cancel"));
                bar.Add(NewUi.Button("완료", End, "confirm", icon: true));
            }
            else
            {
                rotButton = UiKit.Button("↻ 돌리기", () => RotateSel(45f));
                bar.Add(rotButton);
                bar.Add(UiKit.Button("처음 배치로", ResetAll));
                bar.Add(UiKit.Button("완료", End, primary: true));
            }
            bar.style.display = DisplayStyle.None;
            root.Add(bar);
            Select(null);
        }

        // ------------------------------------------------------------ 켜기·끄기

        public void Toggle()
        {
            if (on) End();
            else Begin();
        }

        public void Begin()
        {
            if (on) return;
            var p = PlayerController.Instance;
            if (p != null && (p.Busy || p.Reading || p.Painting || PlayerController.InputBlocked))
            {
                HudView.Toast("하던 일을 마치고 다시 눌러 주세요");
                return;
            }
            if (p != null && p.Seat != null) p.ForceStand();
            on = true;
            PlayerController.InputBlocked = true;
            SetCameraEdit(true);
            bar.style.display = DisplayStyle.Flex;
            Select(null);
            Toggled?.Invoke(true);
        }

        public void End()
        {
            if (!on) return;
            on = false;
            dragging = false;
            Select(null);
            bar.style.display = DisplayStyle.None;
            PlayerController.InputBlocked = false;
            SetCameraEdit(false);
            PushOutActors();
            SaveLayout();
            HudView.Toast("배치를 저장했어요");
            Toggled?.Invoke(false);
        }

        static void SetCameraEdit(bool edit)
        {
            var rig = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
            if (rig != null) rig.editMode = edit;
        }

        void ResetAll()
        {
            foreach (var f in Movable()) f.ResetToDefault();
            foreach (var f in Movable()) AfterMove(f);
            SaveLayout();
            HudView.Toast("처음 배치로 돌려놨어요");
        }

        // ------------------------------------------------------------ 입력

        void Update()
        {
            if (!on) return;
            var mouse = Mouse.current;
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame) { End(); return; }
                if (kb.rKey.wasPressedThisFrame) RotateSel(kb.shiftKey.isPressed ? 15f : 45f);
            }
            if (mouse != null)
            {
                var sp = mouse.position.ReadValue();
                if (mouse.leftButton.wasPressedThisFrame && !CameraRig.IsPointerOverUI(sp)) PointerDown(sp);
                if (dragging && mouse.leftButton.isPressed) PointerDrag(sp);
                if (dragging && !mouse.leftButton.isPressed)
                {
                    dragging = false;
                    SaveLayout();
                }
                float scroll = mouse.scroll.ReadValue().y;
                if (sel != null && Mathf.Abs(scroll) > 0.01f && !CameraRig.IsPointerOverUI(sp)) RotateSel(Mathf.Sign(scroll) * 15f);
            }
            UpdateRing();
        }

        void PointerDown(Vector2 screen)
        {
            var f = Pick(screen);
            Select(f);
            if (f == null || !FloorAt(screen, out var hit)) return;
            dragOffset = f.transform.position - hit;
            dragOffset.y = 0f;
            dragging = true;
        }

        void PointerDrag(Vector2 screen)
        {
            if (sel == null || !FloorAt(screen, out var hit)) return;
            var b = CollisionWorld.Bounds;
            float m = Mathf.Min(sel.editSelectRadius * 0.5f, 0.6f) * 0.4f;
            float x = Mathf.Clamp(Mathf.Round((hit.x + dragOffset.x) / 0.05f) * 0.05f, b.xMin + m, b.xMax - m);
            float z = Mathf.Clamp(Mathf.Round((hit.z + dragOffset.z) / 0.05f) * 0.05f, b.yMin + m, b.yMax - m);
            var cur = sel.transform.position;
            if (Mathf.Abs(cur.x - x) < 1e-4f && Mathf.Abs(cur.z - z) < 1e-4f) return;
            sel.SetPose(new Vector3(x, 0f, z), sel.YawDeg);
            AfterMove(sel);
        }

        void RotateSel(float deg)
        {
            if (sel == null) return;
            float yaw = Mathf.Round((sel.YawDeg + deg) / 15f) * 15f;
            sel.SetPose(sel.transform.position, yaw);
            AfterMove(sel);
            SaveLayout();
        }

        void Select(FurnitureInstance f)
        {
            sel = f;
            if (tip != null)
                tip.text = f != null ? $"{f.label} · 끌어서 옮기고 R이나 휠로 돌려요" : "가구를 눌러 고른 뒤 끌어서 옮겨요 · R 돌리기";
            if (rotButton != null)
            {
                if (NewUi.On) NewUi.SetEnabled(rotButton, f != null);
                else UiKit.SetEnabled(rotButton, f != null);
            }
        }

        // ------------------------------------------------------------ 고르기

        static IEnumerable<FurnitureInstance> Movable() =>
            FurnitureRegistry.All.Where(f => f != null && f.movable && f.isActiveAndEnabled);

        /// <summary>보이는 렌더러의 바운딩 박스로 레이캐스트해 가장 가까운 이동 가능 가구.</summary>
        static FurnitureInstance Pick(Vector2 screen)
        {
            var cam = Camera.main;
            if (cam == null) return null;
            var ray = cam.ScreenPointToRay(screen);
            FurnitureInstance best = null;
            float bestD = float.MaxValue;
            foreach (var f in Movable())
                foreach (var r in f.GetComponentsInChildren<MeshRenderer>())
                {
                    if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                    if (r.bounds.IntersectRay(ray, out var d) && d < bestD)
                    {
                        bestD = d;
                        best = f;
                    }
                }
            return best;
        }

        static bool FloorAt(Vector2 screen, out Vector3 hit)
        {
            hit = default;
            var cam = Camera.main;
            if (cam == null) return false;
            var ray = cam.ScreenPointToRay(screen);
            if (!new Plane(Vector3.up, 0f).Raycast(ray, out var d)) return false;
            hit = ray.GetPoint(d);
            return true;
        }

        // ------------------------------------------------------------ 옮긴 뒤

        /// <summary>그 가구 위에서 자는(또는 올라가 있는) 고양이는 잠자리를 따라감.</summary>
        static void AfterMove(FurnitureInstance f)
        {
            var cat = FindAnyObjectByType<CatBrain>();
            if (cat == null || cat.Spot == null) return;
            if (cat.Spot.GetComponentInParent<FurnitureInstance>() != f) return;
            if (cat.state == CatBrain.State.Sleep || cat.Elevation > 0.1f)
                cat.transform.position = cat.Spot.transform.position;
        }

        static void PushOutActors()
        {
            var p = PlayerController.Instance;
            if (p != null && p.Seat == null)
            {
                var pos = p.transform.position;
                CollisionWorld.Collide(ref pos, p.radius * p.heightScale);
                p.transform.position = new Vector3(pos.x, p.transform.position.y, pos.z);
            }
            var cat = FindAnyObjectByType<CatBrain>();
            if (cat != null && cat.Elevation < 0.1f && cat.state != CatBrain.State.Jump)
            {
                var c = cat.transform.position;
                CollisionWorld.Collide(ref c, cat.radius);
                cat.transform.position = new Vector3(c.x, cat.transform.position.y, c.z);
            }
        }

        // ------------------------------------------------------------ 저장

        static void SaveLayout()
        {
            var L = new Dictionary<string, float[]>();
            foreach (var f in Movable())
            {
                var p = f.transform.position;
                L[f.id] = new[] { (float)System.Math.Round(p.x, 3), (float)System.Math.Round(p.z, 3), (float)System.Math.Round(f.YawDeg, 2) };
            }
            SaveService.SaveLayout(L);
        }

        static void ApplySavedLayout()
        {
            var L = SaveService.LoadLayout();
            if (L.Count == 0) return;
            var b = CollisionWorld.Bounds;
            foreach (var f in FindObjectsByType<FurnitureInstance>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!f.movable || !L.TryGetValue(f.id, out var v) || v == null || v.Length != 3) continue;
                if (v.Any(n => float.IsNaN(n) || float.IsInfinity(n))) continue;
                f.SetPose(new Vector3(Mathf.Clamp(v[0], b.xMin, b.xMax), 0f, Mathf.Clamp(v[1], b.yMin, b.yMax)), v[2]);
            }
        }

        // ------------------------------------------------------------ 선택 링

        void UpdateRing()
        {
            if (sel == null)
            {
                if (ring != null) ring.gameObject.SetActive(false);
                return;
            }
            if (ring == null)
            {
                var go = new GameObject("EditSelectRing", typeof(MeshFilter), typeof(MeshRenderer));
                go.GetComponent<MeshFilter>().sharedMesh = ProcMesh.Torus(1f, 0.035f, 56, 6);
                var shader = Shader.Find("Universal Render Pipeline/Unlit");
                ringMat = new Material(shader);
                ringMat.SetColor("_BaseColor", new Color(1f, 0.52f, 0.11f));
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = ringMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                ring = go.transform;
            }
            ring.gameObject.SetActive(true);
            float s = sel.editSelectRadius * (1f + Mathf.Sin(Time.time * 4f) * 0.04f);
            ring.position = new Vector3(sel.transform.position.x, 0.03f, sel.transform.position.z);
            ring.localScale = new Vector3(s, 1f, s);
        }
    }
}
