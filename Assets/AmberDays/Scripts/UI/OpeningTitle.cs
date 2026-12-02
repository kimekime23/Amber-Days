using System.Collections.Generic;
using AmberDays.Player;
using AmberDays.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.UIElements;
using Image = UnityEngine.UI.Image;

namespace AmberDays.UI
{
    /// <summary>
    /// 게임 시작 오프닝: 실제 오두막 풍경 위에 Amber Days 로고(Resources/UI/Title/logo)가 떠올랐다 사라짐. 타이틀 씬 없음.
    /// - 화면 가운데, 원본 비율 유지. CanvasGroup으로 1초 페이드 인 → 1.8초 유지 → 2.2초 페이드 아웃(아웃 동안 위로 15px)
    /// - 시간은 멈추지 않아 낙엽·바람·물결 등 환경 연출은 계속 재생. 오프닝 동안 HUD(UI Toolkit)는 숨기고 끝나면 0.6초에 걸쳐 다시 보임
    /// - 아무 키나 마우스 클릭 → 남은 연출을 짧은 페이드 아웃(0.35초)으로 건너뜀
    /// - 실행(앱 시작)당 처음 오두막에 들어올 때 한 번만. 호숫가 다녀오기 같은 씬 이동에서는 다시 안 나옴. 배치 모드(자동 테스트)에서는 생략
    /// 씬·저장 데이터는 건드리지 않음(런타임에 스스로 생성).
    /// </summary>
    public class OpeningTitle : MonoBehaviour
    {
        const float FadeIn = 1f, Hold = 1.8f, FadeOut = 2.2f, Rise = 15f;
        const float SkipOut = 0.35f, HudIn = 0.6f;
        const float LogoWidth = 1000f; // 기준 해상도 1920×1080에서 로고 가로(px)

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
        bool blockedByUs;
        readonly List<VisualElement> huds = new List<VisualElement>();

        void Begin(Texture2D logo)
        {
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

            var go = new GameObject("Logo", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(transform, false);
            logoRect = (RectTransform)go.transform;
            logoRect.anchorMin = logoRect.anchorMax = logoRect.pivot = new Vector2(0.5f, 0.5f);
            logoRect.sizeDelta = new Vector2(LogoWidth, LogoWidth * logo.height / logo.width);
            logoRect.anchoredPosition = Vector2.zero;
            var img = go.GetComponent<Image>();
            img.sprite = Sprite.Create(logo, new Rect(0, 0, logo.width, logo.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            img.preserveAspect = true;
            img.raycastTarget = false;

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
        }

        void Update()
        {
            // 씬 로드 직후 첫 프레임들은 간격이 몇 초씩 튀어 연출을 건너뛰게 되므로 한 프레임 진행을 1/30초로 제한
            float dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
            t += dt;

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
                // 건너뛰기: 지금 투명도·위치에서 짧게 사라짐
                outStart = t;
                outDur = SkipOut;
                skipFrom = group.alpha;
                skipRiseFrom = logoRect.anchoredPosition.y;
            }
            if (outStart < 0f && t >= FadeIn + Hold)
            {
                outStart = FadeIn + Hold;
                outDur = FadeOut;
                skipFrom = 1f;
                skipRiseFrom = 0f;
            }

            if (outStart < 0f)
            {
                group.alpha = Smooth(Mathf.Clamp01(t / FadeIn));
                return;
            }
            float o = Mathf.Clamp01((t - outStart) / outDur);
            float e = Smooth(o);
            group.alpha = skipFrom * (1f - e);
            logoRect.anchoredPosition = new Vector2(0f, Mathf.Lerp(skipRiseFrom, Rise, e));
            if (o >= 1f)
            {
                group.alpha = 0f;
                ReleaseInput();
                hudT = 0f;
            }
        }

        float skipFrom = 1f, skipRiseFrom;

        static float Smooth(float x) => x * x * (3f - 2f * x);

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
            // 씬이 바뀌는 등으로 중간에 사라져도 HUD·조작은 원래대로
            foreach (var r in huds) if (r != null) r.style.opacity = 1f;
            ReleaseInput();
        }
    }
}
