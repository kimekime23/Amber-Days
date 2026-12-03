using System.Collections.Generic;
using AmberDays.Player;
using AmberDays.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.UIElements;
using Image = UnityEngine.UI.Image;

namespace AmberDays.UI
{
    /// <summary>
    /// 게임 시작 오프닝: 실제 오두막 풍경 위에 Amber Days 로고(Resources/UI/Title/logo)가 떠올랐다 사라짐. 타이틀 씬 없음.
    /// - 화면 가운데, 원본 비율 유지. CanvasGroup으로 1초 페이드 인 → 1.8초 유지 → 2.2초 페이드 아웃(아웃 동안 위로 15px)
    /// - 카메라: 섬 전체가 보이는 넓은 화면에서 시작해 살짝 돌며 천천히 다가오고, 끝나면 평소 시점으로 자연스럽게 내려앉음(CameraRig 덮어쓰기)
    /// - 분위기: 화면 가장자리 어둡게(비네트) + 배경을 살짝 어둡고 차분하게(전용 Volume), 로고와 함께 걷힘. 흐림(피사계 심도)은 직교 카메라라 URP에서 안 먹어 뺌
    /// - 로고 앞으로 단풍잎이 흩날리고 로고 둘레에 작은 반짝임이 떠오름(같은 캔버스, 함께 페이드)
    /// - 시간은 멈추지 않아 낙엽·바람·물결 등 환경 연출은 계속 재생. 오프닝 동안 HUD(UI Toolkit)는 숨기고 끝나면 0.6초에 걸쳐 다시 보임
    /// - 아무 키나 마우스 클릭 → 남은 연출을 짧게(0.35초) 마무리하고 건너뜀
    /// - 실행(앱 시작)당 처음 오두막에 들어올 때 한 번만. 호숫가 다녀오기 같은 씬 이동에서는 다시 안 나옴. 배치 모드(자동 테스트)에서는 생략
    /// 씬·저장 데이터는 건드리지 않음(런타임에 스스로 생성).
    /// </summary>
    public class OpeningTitle : MonoBehaviour
    {
        const float FadeIn = 1f, Hold = 1.8f, FadeOut = 2.2f, Rise = 15f;
        const float Total = FadeIn + Hold + FadeOut;
        const float SkipOut = 0.35f, HudIn = 0.6f;
        const float LogoWidth = 1000f; // 기준 해상도 1920×1080에서 로고 가로(px)

        // 카메라: 시작 확대(평소 약 1.48보다 넓게) → 끝 확대, 시작 방향 = 평소 방향 - YawSwing
        const float WideZoom = 0.78f, EndZoom = 1.2f, YawSwing = 12f;
        // 분위기
        const float VignetteMax = 0.4f, ExposureMin = -0.25f, SaturationMin = -10f;

        static bool played;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetFlag() => played = false; // 에디터 도메인 리로드를 꺼도 Play마다 처음부터

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            // 배치 모드(자동 테스트)에선 생략. 오프닝 자체를 찍어 볼 때만 -amberOpening 인자로 켬
            if (played || (Application.isBatchMode && !System.Environment.CommandLine.Contains("-amberOpening"))) return;
            if (SceneManager.GetActiveScene().name != SceneTravel.CottageScene) return;
            var logo = Resources.Load<Texture2D>("UI/Title/logo");
            if (logo == null) return;
            played = true;
            new GameObject("[OpeningTitle]").AddComponent<OpeningTitle>().Begin(logo);
        }

        CanvasGroup group;
        RectTransform logoRect;
        float t, outStart = -1f, outDur, hudT = -1f;
        float skipFrom = 1f, skipRiseFrom, camFrom;
        bool blockedByUs;
        readonly List<VisualElement> huds = new List<VisualElement>();

        CameraRig rig;
        float yaw0;
        bool drag0;

        Volume volume;
        Vignette vignette;
        ColorAdjustments color, baseColor;
        float mood = 1f;

        struct Leaf
        {
            public RectTransform rt;
            public Vector2 start;
            public float delay, fall, sway, swayHz, phase, spin, rot0;
        }
        readonly List<Leaf> leaves = new List<Leaf>();

        struct Spark
        {
            public RectTransform rt;
            public Image img;
            public Vector2 pos;
            public float delay, life, size;
        }
        readonly List<Spark> sparks = new List<Spark>();

        void Begin(Texture2D logo)
        {
            gameObject.layer = 5; // UI
            var canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            group = gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;

            GameAudio.Play("sfx_title", 0.9f, 0f);   // 배경음악은 GameAudio가 처음부터 서서히 키움
            var sparkTex = MakeSparkTexture();
            BuildSparks(sparkTex, behindLogo: true);
            logoRect = MakeImage("Logo", logo, new Vector2(LogoWidth, LogoWidth * logo.height / logo.width));
            logoRect.GetComponent<Image>().preserveAspect = true;
            BuildSparks(sparkTex, behindLogo: false);
            BuildLeaves();

            // HUD 숨기기(UI Toolkit 문서들). 다른 창은 원래 닫혀 있음
            foreach (var doc in FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
            {
                var root = doc.rootVisualElement;
                if (root == null) continue;
                root.style.opacity = 0f;
                huds.Add(root);
            }
            // 오프닝 중 캐릭터 조작 막기(끝나면 우리가 막은 것만 풂)
            if (!PlayerController.InputBlocked)
            {
                PlayerController.InputBlocked = true;
                blockedByUs = true;
            }

            // 카메라: 섬 가운데를 넓게, 평소보다 조금 돌아간 방향에서 시작(첫 화면부터 바로)
            var cam = Camera.main;
            rig = cam != null ? cam.GetComponent<CameraRig>() : null;
            if (rig != null)
            {
                yaw0 = rig.yaw;
                drag0 = rig.allowDrag;
                rig.allowDrag = false;
                rig.focusOverride = rig.roomCenter;
                rig.zoomOverride = WideZoom;
                rig.yaw = yaw0 - YawSwing;
                rig.SnapZoom();
            }

            // 분위기: 이 오프닝 전용 전역 Volume(우선순위 높게). 값은 매 프레임 직접 조절
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            vignette = profile.Add<Vignette>();
            vignette.intensity.Override(VignetteMax);
            vignette.smoothness.Override(0.55f);
            vignette.color.Override(new Color(0.16f, 0.09f, 0.05f));
            color = profile.Add<ColorAdjustments>();
            color.postExposure.Override(ExposureMin);
            color.saturation.Override(SaturationMin);
            // 캔버스는 UI 층이라 카메라의 Volume 마스크에 안 걸림 → 씬의 기존 Volume과 같은 층의 자식에 둠
            var baseVol = FindFirstObjectByType<Volume>();
            // 노출·채도는 씬 Volume 값(TimeOfDay가 매 프레임 노출을 정함)에 더하는 식으로 → 기본 밝기를 덮어쓰지 않음
            var baseProfile = baseVol == null ? null : baseVol.HasInstantiatedProfile() ? baseVol.profile : baseVol.sharedProfile;
            if (baseProfile != null) baseProfile.TryGet(out baseColor);
            var vgo = new GameObject("OpeningMood") { layer = baseVol != null ? baseVol.gameObject.layer : 0 };
            vgo.transform.SetParent(transform, false);
            volume = vgo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 100f;
            volume.weight = 1f;
            volume.sharedProfile = profile;
            SetMood(1f);
        }

        RectTransform MakeImage(string name, Texture2D tex, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.layer = gameObject.layer;
            go.transform.SetParent(transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = Vector2.zero;
            var img = go.GetComponent<Image>();
            img.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            img.raycastTarget = false;
            return rt;
        }

        // ------------------------------------------------------------ 단풍잎·반짝임

        void BuildLeaves()
        {
            var texs = new[] { DiaryArt.Tex("maple_leaf"), DiaryArt.Tex("FishCodex/maple_leaf") };
            Color[] tints = { Color.white, new Color(1f, 0.82f, 0.55f), new Color(1f, 0.92f, 0.7f), new Color(0.95f, 0.7f, 0.55f) };
            var rnd = new System.Random(7);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            for (int i = 0; i < 11; i++)
            {
                var tex = texs[i % texs.Length];
                if (tex == null) continue;
                float w = R(34f, 62f);
                var rt = MakeImage("Leaf", tex, new Vector2(w, w * tex.height / tex.width));
                rt.GetComponent<Image>().color = tints[i % tints.Length];
                leaves.Add(new Leaf
                {
                    rt = rt,
                    // 로고 위쪽(화면 위 가장자리 근처)에서 시작해 로고 앞을 지나 아래로
                    start = new Vector2(R(-820f, 820f), R(380f, 620f)),
                    delay = R(0f, 2.4f),
                    fall = R(85f, 150f),
                    sway = R(30f, 70f),
                    swayHz = R(0.35f, 0.7f),
                    phase = R(0f, 6.28f),
                    spin = R(-70f, 70f),
                    rot0 = R(0f, 360f),
                });
                rt.gameObject.SetActive(false);
            }
        }

        void BuildSparks(Texture2D tex, bool behindLogo)
        {
            var rnd = new System.Random(behindLogo ? 11 : 23);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            int n = behindLogo ? 6 : 8;
            for (int i = 0; i < n; i++)
            {
                // 로고 둘레(타원 가장자리 근처)에 띄움
                float a = R(0f, 6.28f);
                var pos = new Vector2(Mathf.Cos(a) * R(380f, 560f), Mathf.Sin(a) * R(170f, 280f));
                float size = R(18f, 40f);
                var rt = MakeImage("Spark", tex, new Vector2(size, size));
                var img = rt.GetComponent<Image>();
                img.color = new Color(1f, 0.93f, 0.7f, 0f);
                sparks.Add(new Spark { rt = rt, img = img, pos = pos, delay = R(0.5f, 3.6f), life = R(0.9f, 1.6f), size = size });
            }
        }

        /// <summary>네 갈래 빛 + 부드러운 원(흰색, 알파로 모양). 색은 Image.color로.</summary>
        static Texture2D MakeSparkTexture()
        {
            const int N = 64;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = (x + 0.5f) / N * 2f - 1f, v = (y + 0.5f) / N * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float glow = Mathf.Clamp01(1f - r);
                    glow = glow * glow * 0.55f;
                    float ray = Mathf.Max(Mathf.Clamp01(1f - Mathf.Abs(u) * 14f) * Mathf.Clamp01(1f - Mathf.Abs(v)),
                                          Mathf.Clamp01(1f - Mathf.Abs(v) * 14f) * Mathf.Clamp01(1f - Mathf.Abs(u)));
                    float a = Mathf.Clamp01(glow + ray * ray);
                    px[y * N + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        void UpdateLeaves(float time)
        {
            foreach (var l in leaves)
            {
                float lt = time - l.delay;
                if (lt < 0f) continue;
                if (!l.rt.gameObject.activeSelf) l.rt.gameObject.SetActive(true);
                // 아래로 떨어지며 좌우로 흔들림(흔들리는 쪽으로 살짝 기울어짐)
                float s = Mathf.Sin(lt * l.swayHz * 6.28f + l.phase);
                l.rt.anchoredPosition = l.start + new Vector2(s * l.sway + lt * 18f, -lt * l.fall);
                l.rt.localEulerAngles = new Vector3(0f, 0f, l.rot0 + lt * l.spin + s * 25f);
            }
        }

        void UpdateSparks(float time)
        {
            foreach (var s in sparks)
            {
                float k = (time - s.delay) / s.life;
                if (k < 0f || k > 1f) { s.img.color = new Color(1f, 0.93f, 0.7f, 0f); continue; }
                float a = Mathf.Sin(k * Mathf.PI); // 켜졌다 꺼짐
                s.img.color = new Color(1f, 0.93f, 0.7f, a * 0.9f);
                s.rt.anchoredPosition = s.pos + new Vector2(0f, k * 22f); // 살짝 떠오름
                float sc = 0.6f + 0.4f * a;
                s.rt.localScale = new Vector3(sc, sc, 1f);
                s.rt.localEulerAngles = new Vector3(0f, 0f, k * 45f);
            }
        }

        // ------------------------------------------------------------ 카메라·분위기

        /// <summary>k = 0..1(1 = 오프닝 시작 상태).</summary>
        void SetMood(float k)
        {
            if (volume == null) return;
            mood = k;
            vignette.intensity.value = VignetteMax * k;
            float e0 = baseColor != null && baseColor.postExposure.overrideState ? baseColor.postExposure.value : 0f;
            float s0 = baseColor != null && baseColor.saturation.overrideState ? baseColor.saturation.value : 0f;
            color.postExposure.value = e0 + ExposureMin * k;
            color.saturation.value = s0 + SaturationMin * k;
            volume.weight = k > 0.001f ? 1f : 0f;
        }

        /// <summary>c = 카메라 진행 0..1(넓은 시작 → 다가간 끝).</summary>
        void SetCamera(float c)
        {
            if (rig == null) return;
            float e = Smooth(c);
            rig.zoomOverride = Mathf.Lerp(WideZoom, EndZoom, e);
            rig.yaw = Mathf.Lerp(yaw0 - YawSwing, yaw0, e);
        }

        void ReleaseCamera()
        {
            if (rig == null) return;
            // 덮어쓰기를 풀면 리그가 평소 확대·초점(플레이어 쪽)으로 부드럽게 감쇠해 내려앉음
            rig.yaw = yaw0;
            rig.focusOverride = null;
            rig.zoomOverride = 0f;
            rig.allowDrag = drag0;
            rig = null;
        }

        // ------------------------------------------------------------ 진행

        void Update()
        {
            // 씬 로드 직후 첫 프레임들은 간격이 몇 초씩 튀어 연출을 건너뛰게 되므로 한 프레임 진행을 1/30초로 제한
            float dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
            t += dt;
            if (volume != null && mood > 0f) SetMood(mood); // TimeOfDay가 바꾸는 기본 노출을 따라감
            UpdateLeaves(t);
            UpdateSparks(t);

            if (hudT >= 0f)
            {
                // 로고가 사라진 뒤 HUD를 천천히 다시 보이게
                hudT += dt;
                float k = Mathf.Clamp01(hudT / HudIn);
                foreach (var r in huds) r.style.opacity = k;
                if (k >= 1f) Finish();
                return;
            }

            if (outStart < 0f && t > 0.05f && SkipPressed())
            {
                // 건너뛰기: 지금 투명도·위치·카메라에서 짧게 마무리
                outStart = t;
                outDur = SkipOut;
                skipFrom = group.alpha;
                skipRiseFrom = logoRect.anchoredPosition.y;
                camFrom = Mathf.Clamp01(t / Total);
            }
            if (outStart < 0f && t >= FadeIn + Hold)
            {
                outStart = FadeIn + Hold;
                outDur = FadeOut;
                skipFrom = 1f;
                skipRiseFrom = 0f;
                camFrom = -1f; // 평소 흐름: 카메라는 전체 시간 기준
            }

            if (outStart < 0f)
            {
                group.alpha = Smooth(Mathf.Clamp01(t / FadeIn));
                SetCamera(t / Total);
                return;
            }
            float o = Mathf.Clamp01((t - outStart) / outDur);
            float e = Smooth(o);
            group.alpha = skipFrom * (1f - e);
            logoRect.anchoredPosition = new Vector2(0f, Mathf.Lerp(skipRiseFrom, Rise, e));
            SetCamera(camFrom < 0f ? t / Total : Mathf.Lerp(camFrom, 1f, o));
            SetMood(1f - e);
            if (o >= 1f)
            {
                group.alpha = 0f;
                SetMood(0f);
                ReleaseCamera();
                ReleaseInput();
                hudT = 0f;
            }
        }

        static float Smooth(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }

        static bool SkipPressed()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.anyKey.wasPressedThisFrame) return true;
            var m = Mouse.current;
            return m != null && (m.leftButton.wasPressedThisFrame || m.rightButton.wasPressedThisFrame || m.middleButton.wasPressedThisFrame);
        }

        void ReleaseInput()
        {
            if (!blockedByUs) return;
            blockedByUs = false;
            PlayerController.InputBlocked = false;
        }

        void Finish()
        {
            foreach (var r in huds) r.style.opacity = 1f;
            ReleaseInput();
            Destroy(gameObject);
        }

        void OnDestroy()
        {
            // 씬이 바뀌는 등으로 중간에 사라져도 HUD·조작·카메라는 원래대로
            foreach (var r in huds) if (r != null) r.style.opacity = 1f;
            ReleaseCamera();
            ReleaseInput();
            if (volume != null && volume.sharedProfile != null) Destroy(volume.sharedProfile);
        }
    }
}
