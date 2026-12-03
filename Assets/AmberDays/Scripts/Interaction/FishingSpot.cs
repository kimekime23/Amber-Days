using System;
using AmberDays.Player;
using AmberDays.UI;
using AmberDays.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Random = UnityEngine.Random;

namespace AmberDays.Interaction
{
    /// <summary>
    /// 부두 끝 낚시 미니게임: E 던지기 → 찌를 지켜보며 기다림 → 입질(캐릭터 머리 위 "!" + 입질 바)
    ///   → 게이지 위를 헤엄치는 물고기에 초록칸을 A/D(←/→)로 맞춤: 칸 안에 있으면 잡기 게이지가 차고 벗어나면 줄어듦 → 다 차면 잡음 → 물고기 도감 카드.
    /// - 기다리는 중 E: 너무 일러서 물고기가 달아남 / 잡기 게이지가 0이 되거나 catchWindow 초과: 놓침 / Esc: 그만두기
    /// - 큰 물고기일수록(FishBook.hard) 초록칸이 좁고, 물고기가 빠르고, 오래 맞춰야 함
    /// - 잡으면 다이어리 스탬프 fish + 물고기 도감 기록(fish.json)
    /// 화면 안내는 PlayerInteractor보다 늦게(DefaultExecutionOrder 100) 덮어씀.
    /// </summary>
    [DefaultExecutionOrder(100)]
    [RequireComponent(typeof(InteractionPoint))]
    public class FishingSpot : MonoBehaviour, IInteractable
    {
        public enum State { Idle, Walk, Cast, Wait, Bite, Reel, Show, Fail }

        [Header("자리")]
        [Tooltip("낚시할 때 서는 곳(정면 = 물 쪽)")]
        public Transform standPoint;
        [Tooltip("찌가 떨어질 곳")]
        public Transform castTarget;
        public float waterY = -0.18f;

        [Header("타이밍(초)")]
        public Vector2 waitRange = new Vector2(2.5f, 6f);
        [Tooltip("입질 바가 떠 있는 최대 시간. 이 안에 잡기 게이지를 다 채워야 함")]
        public float catchWindow = 12f;

        [Header("머티리얼(없으면 재생 중 만듦)")]
        public Material rodMaterial;
        public Material lineMaterial;
        public Material bobberMaterial;

        [Serializable]
        public struct Fish
        {
            public string name;
            public Vector2 sizeCm;
            public Color color;
            public string note;
        }

        public Fish[] fishes =
        {
            new Fish { name = "피라미", sizeCm = new Vector2(8, 14), color = new Color(0.72f, 0.78f, 0.82f), note = "작지만 반짝반짝 빛나요" },
            new Fish { name = "붕어", sizeCm = new Vector2(16, 30), color = new Color(0.62f, 0.55f, 0.32f), note = "호수의 단골손님" },
            new Fish { name = "송어", sizeCm = new Vector2(25, 45), color = new Color(0.55f, 0.6f, 0.5f), note = "옆구리에 분홍빛 줄무늬" },
            new Fish { name = "잉어", sizeCm = new Vector2(35, 62), color = new Color(0.86f, 0.5f, 0.22f), note = "오늘의 대어!" },
        };

        public State state { get; private set; }
        public int Catches { get; private set; }
        public Fish LastFish { get; private set; }
        public float LastSizeCm { get; private set; }
        /// <summary>테스트용: 다음 프레임에 E를 누른 것으로 처리.</summary>
        [NonSerialized] public bool simulatePress;

        PlayerController player;
        InteractionPoint point;
        Transform rod, rodTip, bobber, fishGo;
        LineRenderer line;
        float t, waitFor, castYaw;
        Vector3 bobberRest;
        VisualElement card;
        // 입질 바
        Fish pending;
        float pendingCm, zoneStart, zoneWidth, needleSpeed, needle;
        float hardNow, catchTime, catchProgress, fishTarget, fishTimer;
        bool fishLeft, lastPressSimulated;
        const float ZoneSpeed = 0.75f;  // 초록칸 이동 속도(게이지 폭/초)
        const float HeadHeight = 0.55f; // "!" 기준 높이: HudView가 +0.5 올려(≈1.05 m, 캐릭터 정수리) 그 위에 띄움

        void Awake() => point = GetComponent<InteractionPoint>();

        // ------------------------------------------------------------ IInteractable

        public Prompt? GetPrompt(PlayerController p)
        {
            if (state != State.Idle) return null;
            if (p.Held != null) return Prompt.Off("손에 든 것을 내려놓고(Q) 낚시해요");
            return new Prompt("낚싯대 던지기");
        }

        public void Act(PlayerController p)
        {
            if (state != State.Idle || p.Held != null) return;
            player = p;
            PlayerController.InputBlocked = true;
            var stand = standPoint != null ? standPoint.position : transform.position;
            stand.y = 0f;
            var look = castTarget != null ? castTarget.position : stand + transform.forward * 3f;
            castYaw = Anim.YawTo(stand, look);
            player.Run(new PlayerAction(0.6f) { to = stand, toDuration = 0.5f, faceYaw = castYaw });
            Enter(State.Walk);
        }

        // ------------------------------------------------------------ 진행

        void Enter(State s)
        {
            state = s;
            t = 0f;
        }

        bool Pressed()
        {
            lastPressSimulated = false;
            if (simulatePress) { simulatePress = false; lastPressSimulated = true; return true; }
            var kb = Keyboard.current;
            return kb != null && (kb.eKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame);
        }

        static bool Cancel()
        {
            var kb = Keyboard.current;
            return kb != null && kb.escapeKey.wasPressedThisFrame;
        }

        void Update()
        {
            if (state == State.Idle) return;
            float dt = Time.deltaTime;
            t += dt;
            bool press = Pressed();

            switch (state)
            {
                case State.Walk:
                    if (!player.Busy) { MakeGear(); Enter(State.Cast); }
                    break;

                case State.Cast:
                {
                    // 낚싯대를 뒤로 젖혔다가(0~0.35) 앞으로 휘두름(0.35~0.6), 찌는 0.5~1.1 포물선
                    float swing = t < 0.35f ? Mathf.Lerp(-20f, -75f, Anim.Ease(t / 0.35f)) : Mathf.Lerp(-75f, -30f, Anim.Ease(Mathf.Clamp01((t - 0.35f) / 0.25f)));
                    rod.localRotation = Quaternion.Euler(swing, 0f, 0f);
                    float k = Mathf.Clamp01((t - 0.5f) / 0.6f);
                    var a = rodTip.position;
                    bobber.position = k <= 0f ? a : Vector3.Lerp(a, bobberRest, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 1.4f;
                    if (t >= 1.1f)
                    {
                        Splash(bobberRest, 6);
                        GameAudio.Play("sfx_splash", 0.8f);
                        waitFor = Random.Range(waitRange.x, waitRange.y);
                        Enter(State.Wait);
                    }
                    SetPrompt(Prompt.Off("휙—"));
                    break;
                }

                case State.Wait:
                    bobber.position = bobberRest + Vector3.up * Mathf.Sin(Time.time * 2.4f) * 0.012f;
                    // 입질 직전 살짝 톡톡
                    if (t > waitFor - 0.8f) bobber.position += Vector3.down * Mathf.Abs(Mathf.Sin(t * 22f)) * 0.012f;
                    SetPrompt(Prompt.Off("찌를 지켜보는 중… (Esc 그만두기)"));
                    if (press) { Fail("너무 일찍 당겼어요. 물고기가 달아났어요"); break; }
                    if (Cancel()) { Fail("낚싯대를 거뒀어요"); break; }
                    if (t >= waitFor)
                    {
                        Splash(bobberRest, 10);
                        GameAudio.Play("sfx_bite");
                        StartBite();
                        Enter(State.Bite);
                    }
                    break;

                case State.Bite:
                {
                    bobber.position = bobberRest + Vector3.down * (0.07f + Mathf.Sin(t * 30f) * 0.02f);
                    rod.localRotation = Quaternion.Euler(-30f + Mathf.Sin(t * 26f) * 4f, 0f, 0f);
                    if (Time.frameCount % 6 == 0) Splash(bobberRest, 2);
                    SetPrompt(null);

                    // 물고기(needle): 게이지 위를 이리저리 헤엄침. 클수록 빠르고 자주 방향을 바꿈
                    fishTimer -= dt;
                    if (fishTimer <= 0f || Mathf.Abs(fishTarget - needle) < 0.01f)
                    {
                        fishTarget = Random.Range(0.03f, 0.97f);
                        fishTimer = Random.Range(0.6f, 1.6f) * Mathf.Lerp(1.2f, 0.6f, hardNow);
                    }
                    float prev = needle;
                    needle = Mathf.MoveTowards(needle, fishTarget, needleSpeed * dt);
                    if (Mathf.Abs(needle - prev) > 1e-4f) fishLeft = needle < prev;

                    // 초록칸: A/D(←/→)로 옮김
                    var kb = Keyboard.current;
                    float dir = 0f;
                    if (kb != null)
                    {
                        if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) dir -= 1f;
                        if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) dir += 1f;
                    }
                    zoneStart = Mathf.Clamp(zoneStart + dir * ZoneSpeed * dt, 0f, 1f - zoneWidth);

                    // 칸 안에 물고기가 있으면 잡기 게이지가 차고, 벗어나면 줄어듦(판정은 화면과 같은 zoneStart ≤ needle ≤ zoneStart+zoneWidth)
                    bool inZone = needle >= zoneStart && needle <= zoneStart + zoneWidth;
                    catchProgress = Mathf.Clamp01(catchProgress + (inZone ? dt / catchTime : -dt * 0.35f));
                    HudView.ShowReel(zoneStart, zoneWidth, needle, catchProgress, fishLeft);
                    HudView.ShowAlert(player.Position + Vector3.up * HeadHeight);

                    if (press && lastPressSimulated) catchProgress = 1f; // 테스트: 바로 잡은 것으로
                    if (Cancel()) { EndBiteUi(); Fail("낚싯대를 거뒀어요"); break; }
                    if (catchProgress >= 1f) { EndBiteUi(); Catch(); break; }
                    if (catchProgress <= 0f) { EndBiteUi(); Fail("물고기가 달아났어요"); break; }
                    if (t >= catchWindow) { EndBiteUi(); Fail("아쉽게 놓쳤어요"); }
                    break;
                }

                case State.Reel:
                {
                    float k = Anim.Ease(Mathf.Clamp01(t / 0.9f));
                    rod.localRotation = Quaternion.Euler(Mathf.Lerp(-30f, -70f, k), 0f, 0f);
                    var hang = rodTip.position + Vector3.down * 0.35f;
                    bobber.position = Vector3.Lerp(bobberRest, hang, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.6f;
                    fishGo.position = bobber.position + Vector3.down * 0.12f;
                    fishGo.rotation = Quaternion.Euler(0f, castYaw + 90f, 90f + Mathf.Sin(t * 18f) * 25f);
                    SetPrompt(Prompt.Off("영차!"));
                    if (t >= 0.9f)
                    {
                        Splash(bobberRest, 8);
                        GameAudio.Play("sfx_catch", 1f, 0f);
                        ShowCard();
                        Enter(State.Show);
                    }
                    break;
                }

                case State.Show:
                    fishGo.position = rodTip.position + Vector3.down * 0.47f;
                    fishGo.rotation = Quaternion.Euler(0f, castYaw + 90f, 90f + Mathf.Sin(t * 10f) * 12f);
                    SetPrompt(null); // 결과 팝업의 E 단추로 닫음
                    if (t > 0.4f && (press || t > 6f)) Finish();
                    break;

                case State.Fail:
                {
                    float k = Mathf.Clamp01(t / 0.6f);
                    bobber.position = Vector3.Lerp(bobberRest, rodTip.position, Anim.Ease(k));
                    rod.localRotation = Quaternion.Euler(Mathf.Lerp(-30f, -20f, k), 0f, 0f);
                    SetPrompt(null);
                    if (t >= 0.7f) Cleanup();
                    break;
                }
            }

            if (line != null && rodTip != null && bobber != null) UpdateLine();
            AimCamera(state != State.Idle);
        }

        [Header("카메라(낚시하는 동안)")]
        [Tooltip("낚시 중 확대 배율(평소 1)")]
        public float fishingZoom = 2.6f;

        /// <summary>낚시하는 동안 카메라가 플레이어와 찌 사이를 보며 확대. 끝나면 원래대로.</summary>
        void AimCamera(bool on)
        {
            var cam = Camera.main;
            var rig = cam != null ? cam.GetComponent<CameraRig>() : null;
            if (rig == null) return;
            if (!on || player == null)
            {
                rig.focusOverride = null;
                rig.zoomOverride = 0f;
                return;
            }
            var water = rod != null ? bobberRest : (castTarget != null ? castTarget.position : player.Position + player.Forward * 2.5f);
            water.y = 0f;
            rig.focusOverride = Vector3.Lerp(player.Position, water, 0.45f) + Vector3.up * 0.5f;
            rig.zoomOverride = fishingZoom;
        }

        void LateUpdate()
        {
            // PlayerInteractor가 InputBlocked일 때 안내를 지우므로 한 번 더 덮어씀
            if (state != State.Idle) HudView.SetPrompt(currentPrompt, false, null);
        }

        Prompt? currentPrompt;
        void SetPrompt(Prompt? p) => currentPrompt = p;

        static float Hardness(string name) => FishBook.Find(name)?.hard ?? 0.4f;

        /// <summary>입질 시작: 어떤 물고기인지 먼저 정하고, 그 난이도로 초록칸·바늘 속도를 정함.</summary>
        void StartBite()
        {
            pending = fishes[Random.Range(0, fishes.Length)];
            pendingCm = Mathf.Round(Random.Range(pending.sizeCm.x, pending.sizeCm.y));
            hardNow = Hardness(pending.name);
            // 클수록 칸이 좁고, 물고기가 빠르고, 오래 맞춰야 함
            zoneWidth = Mathf.Lerp(0.30f, 0.16f, hardNow);
            zoneStart = 0.5f - zoneWidth * 0.5f;
            needleSpeed = Mathf.Lerp(0.18f, 0.55f, hardNow);
            catchTime = Mathf.Lerp(1.6f, 3.2f, hardNow);
            catchProgress = 0.5f; // 시작은 반쯤 차 있어 처음 칸을 옮길 여유(약 1.4초)
            needle = Random.value < 0.5f ? Random.Range(0.08f, 0.3f) : Random.Range(0.7f, 0.92f);
            fishTarget = needle;
            fishTimer = 0f;
        }

        void EndBiteUi()
        {
            HudView.HideReel();
            HudView.ShowAlert(null);
        }

        void Catch()
        {
            LastFish = pending;
            LastSizeCm = pendingCm;
            fishGo = MakeFish(pending, LastSizeCm);
            Enter(State.Reel);
        }

        void Fail(string msg)
        {
            HudView.Toast(msg);
            Enter(State.Fail);
        }

        void Finish()
        {
            Catches++;
            SaveService.LogEvent("fish");
            if (player != null)
            {
                player.Happy(2f);
                Vfx.Sparkle(player.HeadPosition);
                Vfx.Heart(player.HeadPosition + Vector3.up * 0.35f, 0.15f);
            }
            Cleanup();
        }

        void Cleanup()
        {
            HideCard();
            EndBiteUi();
            if (rod != null) Destroy(rod.gameObject);
            if (bobber != null) Destroy(bobber.gameObject);
            if (fishGo != null) Destroy(fishGo.gameObject);
            if (line != null) Destroy(line.gameObject);
            rod = rodTip = bobber = fishGo = null;
            line = null;
            currentPrompt = null;
            PlayerController.InputBlocked = false;
            Enter(State.Idle);
            AimCamera(false);
        }

        void OnDisable()
        {
            if (state != State.Idle) Cleanup();
        }

        // ------------------------------------------------------------ 소품

        Material Mat(ref Material m, Color c)
        {
            if (m == null) m = ProcMesh.Lit(c);
            return m;
        }

        void MakeGear()
        {
            // 낚싯대: 플레이어 오른쪽 손 높이에서 앞으로(로컬 +Z) 뻗음. 회전은 X축(앞뒤로 휘두름)
            rod = new GameObject("FishingRod").transform;
            rod.SetParent(player.transform, false);
            rod.localPosition = new Vector3(0.16f, 0.5f, 0.12f);
            rod.localRotation = Quaternion.Euler(-20f, 0f, 0f);
            var rm = Mat(ref rodMaterial, new Color(0.45f, 0.3f, 0.18f));
            var stick = ProcMesh.Primitive(PrimitiveType.Cylinder, "Stick", rod, new Vector3(0f, 0f, 0.65f), new Vector3(0.025f, 0.65f, 0.025f), rm);
            stick.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            ProcMesh.Primitive(PrimitiveType.Cylinder, "Grip", rod, new Vector3(0f, 0f, 0.05f), new Vector3(0.045f, 0.12f, 0.045f), Mat(ref bobberMaterial, new Color(0.85f, 0.2f, 0.15f)))
                .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            rodTip = new GameObject("Tip").transform;
            rodTip.SetParent(rod, false);
            rodTip.localPosition = new Vector3(0f, 0f, 1.3f);

            // 찌: 빨강/흰 두 반구
            bobber = new GameObject("Bobber").transform;
            ProcMesh.Primitive(PrimitiveType.Sphere, "Top", bobber, new Vector3(0f, 0.025f, 0f), Vector3.one * 0.07f, Mat(ref bobberMaterial, new Color(0.85f, 0.2f, 0.15f)), false);
            ProcMesh.Primitive(PrimitiveType.Sphere, "Bottom", bobber, new Vector3(0f, -0.01f, 0f), new Vector3(0.065f, 0.05f, 0.065f), ProcMesh.Lit(new Color(0.96f, 0.94f, 0.9f)), false);
            bobber.position = rodTip.position;

            var target = castTarget != null ? castTarget.position : player.Position + player.Forward * 3f;
            bobberRest = new Vector3(target.x, waterY, target.z);

            line = new GameObject("FishingLine").AddComponent<LineRenderer>();
            line.positionCount = 10;
            line.widthMultiplier = 0.008f;
            line.sharedMaterial = Mat(ref lineMaterial, new Color(0.95f, 0.95f, 0.92f));
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
        }

        void UpdateLine()
        {
            var a = rodTip.position;
            var b = bobber.position + Vector3.up * 0.04f;
            float sag = state == State.Wait ? 0.25f : state == State.Bite ? 0.02f : 0.1f;
            for (int i = 0; i < line.positionCount; i++)
            {
                float k = i / (line.positionCount - 1f);
                line.SetPosition(i, Vector3.Lerp(a, b, k) + Vector3.down * Mathf.Sin(k * Mathf.PI) * sag);
            }
        }

        Transform MakeFish(Fish f, float sizeCm)
        {
            var root = new GameObject("Fish_" + f.name).transform;
            float s = Mathf.Lerp(0.6f, 1.6f, Mathf.InverseLerp(8f, 62f, sizeCm));
            var m = ProcMesh.Lit(f.color, 0.6f);
            ProcMesh.Primitive(PrimitiveType.Sphere, "Body", root, Vector3.zero, new Vector3(0.07f, 0.1f, 0.22f) * s, m, false);
            var tail = ProcMesh.Primitive(PrimitiveType.Cube, "Tail", root, new Vector3(0f, 0f, -0.13f * s), new Vector3(0.01f, 0.08f, 0.08f) * s, m, false);
            tail.transform.localRotation = Quaternion.Euler(45f, 0f, 0f);
            ProcMesh.Primitive(PrimitiveType.Sphere, "Eye", root, new Vector3(0.03f * s, 0.02f * s, 0.07f * s), Vector3.one * 0.018f * s, ProcMesh.Lit(new Color(0.1f, 0.08f, 0.07f)), false);
            ProcMesh.Primitive(PrimitiveType.Sphere, "Eye2", root, new Vector3(-0.03f * s, 0.02f * s, 0.07f * s), Vector3.one * 0.018f * s, ProcMesh.Lit(new Color(0.1f, 0.08f, 0.07f)), false);
            return root;
        }

        void Splash(Vector3 p, int n)
        {
            for (int i = 0; i < n; i++)
                Vfx.Emit(Vfx.Kind.Smoke, p + Vector3.up * 0.02f, new Color(0.92f, 0.97f, 1f), 0.05f, 0.6f,
                    new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(0.6f, 1.2f), Random.Range(-0.5f, 0.5f)), 0f, 0.6f);
        }

        // ------------------------------------------------------------ 물고기 카드(UI Toolkit)

        void ShowCard()
        {
            var hud = FindFirstObjectByType<HudView>();
            var doc = hud != null ? hud.GetComponent<UIDocument>() : null;
            var rec = SaveService.RecordFish(LastFish.name, LastSizeCm);
            if (doc == null || doc.rootVisualElement == null) { HudView.Toast($"{LastFish.name} {LastSizeCm:0}cm 낚았어요!", 3f); return; }
            card = new VisualElement { pickingMode = PickingMode.Ignore };
            card.style.position = Position.Absolute;
            card.style.left = card.style.right = card.style.top = card.style.bottom = 0;
            card.style.alignItems = Align.Center;
            card.style.justifyContent = Justify.Center;
            card.Add(DexCard(rec.isNew, rec.isBest, rec.prevMax));
            doc.rootVisualElement.Add(card);
        }

        /// <summary>물고기 도감 카드: 모눈 크라프트지 + 클립, 이름 로고, 물고기 그림, 자 눈금 위 크기, 처음 낚음/새 기록 도장.</summary>
        VisualElement DexCard(bool isNew, bool isBest, float prevMax)
        {
            if (NewUi.On) return CatchPopup(isNew, isBest, prevMax);
            var info = FishBook.Find(LastFish.name);
            int no = Array.FindIndex(FishBook.All, e => e.name == LastFish.name) + 1;

            var c = new VisualElement { name = "fishCard", pickingMode = PickingMode.Position };
            c.style.width = 460;
            c.style.marginBottom = 110;
            c.style.backgroundColor = UiKit.Kraft;
            UiKit.Border(c, 2f, UiKit.KraftEdge, 6f, 4f);
            UiKit.Pad(c, 24f, 16f);
            c.style.paddingTop = 22;
            c.style.rotate = new Rotate(-1.5f);
            c.generateVisualContent += DrawGrid;

            var clip = new VisualElement { pickingMode = PickingMode.Ignore };
            clip.style.position = Position.Absolute;
            clip.style.left = 30;
            clip.style.top = -22;
            clip.style.width = 24;
            clip.style.height = 57;
            clip.style.rotate = new Rotate(-6f);
            clip.generateVisualContent += DiaryPanel.DrawClip;
            c.Add(clip);

            var serial = UiKit.Text(no > 0 ? $"AMBER DAYS · 물고기 도감 No.{no:00}" : "AMBER DAYS · 물고기 도감", 12f, UiKit.Muted);
            serial.style.marginLeft = 40;
            c.Add(serial);
            var name = UiKit.Text(LastFish.name, 38f, UiKit.TagOrange, true);
            name.style.unityTextOutlineColor = UiKit.WoodD;
            name.style.unityTextOutlineWidth = 0.28f;
            name.style.rotate = new Rotate(-2f);
            c.Add(name);

            var art = FishArt.Make(LastFish.color, info?.striped ?? false, false, 260, 120);
            art.style.alignSelf = Align.Center;
            art.style.marginTop = -6;
            c.Add(art);

            // 크기: 자 눈금(0~70cm) 위 주황 화살표 + 큰 글씨
            var sizeRow = new VisualElement { pickingMode = PickingMode.Ignore };
            sizeRow.style.flexDirection = FlexDirection.Row;
            sizeRow.style.alignItems = Align.FlexEnd;
            sizeRow.style.marginTop = 6;
            var big = UiKit.Text($"{LastSizeCm:0} cm", 28f, UiKit.Cocoa, true);
            sizeRow.Add(big);
            var best = UiKit.Text(isNew ? "" : isBest ? $"이전 최고 {prevMax:0} cm" : $"내 최고 {Mathf.Max(prevMax, LastSizeCm):0} cm", 14f, UiKit.Muted);
            best.style.marginLeft = 10;
            best.style.marginBottom = 5;
            sizeRow.Add(best);
            c.Add(sizeRow);
            float cm = LastSizeCm;
            var ruler = new VisualElement { pickingMode = PickingMode.Ignore };
            ruler.style.height = 30;
            ruler.style.marginTop = 4;
            ruler.generateVisualContent += ctx => DrawRuler(ctx, cm);
            c.Add(ruler);

            var note = UiKit.Text(LastFish.note, 16f, UiKit.Muted);
            note.style.marginTop = 8;
            c.Add(note);
            var hint = UiKit.Text("E 놓아주기", 14f, UiKit.Ribbon);
            hint.style.unityTextAlign = TextAnchor.MiddleRight;
            hint.style.marginTop = -18;
            c.Add(hint);

            if (isNew || isBest)
            {
                var stamp = UiKit.InkStamp(isNew ? "처음\n낚음!" : "새\n기록!", 92f, 17f, 14f);
                stamp.style.position = Position.Absolute;
                stamp.style.right = 18;
                stamp.style.top = 16;
                c.Add(stamp);
            }

            var close = UiKit.CloseButton(Finish);
            c.Add(close);
            return c;
        }

        /// <summary>
        /// 신규 스타일(시험 적용) 낚시 결과 팝업: 말풍선 패널(panel_bubble) 하나에 물고기 그림·이름·크기·한 줄 소개,
        /// 처음 낚음/새 기록은 주황 둥근 꼬리표, 오른쪽 위 원형 닫기. 예전 카드보다 작게(화면을 덜 가림).
        /// </summary>
        VisualElement CatchPopup(bool isNew, bool isBest, float prevMax)
        {
            var info = FishBook.Find(LastFish.name);
            int no = Array.FindIndex(FishBook.All, e => e.name == LastFish.name) + 1;
            const float W = 440f;
            var c = NewUi.Image("panel_bubble", W);
            c.name = "fishCard";
            c.pickingMode = PickingMode.Position;
            c.style.marginBottom = 120;
            float k = W / 404f;

            Label Text(string s, float size, Color color, float x, float y, float w = 0f)
            {
                var l = new Label(s) { pickingMode = PickingMode.Ignore };
                l.style.position = Position.Absolute;
                l.style.left = x;
                l.style.top = y;
                if (w > 0f) { l.style.width = w; l.style.whiteSpace = WhiteSpace.Normal; }
                l.style.fontSize = size;
                l.style.color = color;
                c.Add(l);
                return l;
            }
            // 발바닥 꼬리표 위 번호(흰 글씨)
            var noL = Text(no > 0 ? $"No.{no:00}" : "", 15f, Color.white, 86f * k, 13f * k); // 발바닥 그림 오른쪽
            noL.style.unityTextOutlineColor = new Color(0.2f, 0.1f, 0.05f, 0.6f);
            noL.style.unityTextOutlineWidth = 0.15f;

            var art = FishArt.Make(LastFish.color, info?.striped ?? false, false, 170f, 80f);
            art.style.position = Position.Absolute;
            art.style.left = 34f * k;
            art.style.top = 70f * k;
            art.pickingMode = PickingMode.Ignore;
            c.Add(art);

            Text(LastFish.name, 30f, NewUi.Ink, 222f * k, 60f * k);
            Text($"{LastSizeCm:0} cm", 22f, NewUi.Ink, 222f * k, 98f * k);
            Text(isNew ? "" : isBest ? $"이전 최고 {prevMax:0} cm" : $"내 최고 {Mathf.Max(prevMax, LastSizeCm):0} cm", 14f, NewUi.InkMuted, 222f * k, 128f * k);
            Text(LastFish.note, 15f, NewUi.InkMuted, 36f * k, 156f * k, 300f * k);
            if (isNew || isBest)
            {
                var tag = new VisualElement { pickingMode = PickingMode.Ignore };
                tag.style.position = Position.Absolute;
                tag.style.right = 22f * k;
                tag.style.top = 60f * k;
                tag.style.rotate = new Rotate(6f);
                tag.style.justifyContent = Justify.Center;
                NewUi.SetSliced(tag, "pill_confirm_selected", 34f);
                tag.style.paddingLeft = tag.style.paddingRight = 14;
                var tl = new Label(isNew ? "처음 낚음!" : "새 기록!") { pickingMode = PickingMode.Ignore };
                tl.style.fontSize = 14;
                tl.style.color = Color.white;
                tl.style.marginBottom = 2;
                tl.style.unityTextOutlineColor = new Color(0.35f, 0.18f, 0.08f, 0.8f);
                tl.style.unityTextOutlineWidth = 0.15f;
                tag.Add(tl);
                c.Add(tag);
            }

            // 닫기: E 키 단추 하나(누르거나 E)
            var key = NewUi.Image("icon_blank", 40f);
            key.name = "fishCardKey";
            key.pickingMode = PickingMode.Position;
            key.style.position = Position.Absolute;
            key.style.right = 28f * k;
            key.style.top = 140f * k;
            key.style.alignItems = Align.Center;
            key.style.justifyContent = Justify.Center;
            var e = new Label("E") { pickingMode = PickingMode.Ignore };
            e.style.fontSize = 18;
            e.style.color = NewUi.Ink;
            e.style.marginBottom = 3;
            key.Add(e);
            key.AddManipulator(new Clickable(Finish));
            c.Add(key);
            return c;
        }

        static void DrawGrid(MeshGenerationContext ctx)
        {
            var p = ctx.painter2D;
            var r = ctx.visualElement.layout;
            p.strokeColor = new Color(0.62f, 0.45f, 0.26f, 0.16f);
            p.lineWidth = 1f;
            for (float x = 20f; x < r.width; x += 20f) { p.BeginPath(); p.MoveTo(new Vector2(x, 0)); p.LineTo(new Vector2(x, r.height)); p.Stroke(); }
            for (float y = 20f; y < r.height; y += 20f) { p.BeginPath(); p.MoveTo(new Vector2(0, y)); p.LineTo(new Vector2(r.width, y)); p.Stroke(); }
        }

        static void DrawRuler(MeshGenerationContext ctx, float cm)
        {
            var p = ctx.painter2D;
            var r = ctx.visualElement.layout;
            float w = r.width, h = r.height;
            const float max = 70f;
            // 자 바탕
            p.BeginPath();
            p.MoveTo(new Vector2(0, 8)); p.LineTo(new Vector2(w, 8)); p.LineTo(new Vector2(w, h)); p.LineTo(new Vector2(0, h)); p.ClosePath();
            p.fillColor = new Color32(0xf6, 0xe7, 0xb8, 0xff); p.Fill();
            p.strokeColor = UiKit.WoodD; p.lineWidth = 2f; p.Stroke();
            // 눈금
            p.lineWidth = 1.2f;
            for (int i = 1; i < max; i++)
            {
                float x = w * i / max;
                float len = i % 10 == 0 ? 12f : i % 5 == 0 ? 8f : 4f;
                p.BeginPath(); p.MoveTo(new Vector2(x, 8)); p.LineTo(new Vector2(x, 8 + len)); p.Stroke();
            }
            // 크기 표시
            float mx = w * Mathf.Clamp01(cm / max);
            p.BeginPath();
            p.MoveTo(new Vector2(0, h - 5)); p.LineTo(new Vector2(mx, h - 5));
            p.strokeColor = new Color(0.91f, 0.47f, 0.23f, 0.7f); p.lineWidth = 6f; p.Stroke();
            p.BeginPath();
            p.MoveTo(new Vector2(mx - 7, 0)); p.LineTo(new Vector2(mx + 7, 0)); p.LineTo(new Vector2(mx, 11)); p.ClosePath();
            p.fillColor = UiKit.TagOrange; p.Fill();
            p.strokeColor = UiKit.WoodD; p.lineWidth = 1.5f; p.Stroke();
        }

        void HideCard()
        {
            card?.RemoveFromHierarchy();
            card = null;
        }
    }
}
