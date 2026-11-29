using System.Collections;
using System.IO;
using AmberDays.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AmberDays.UI
{
    /// <summary>
    /// 사진 찍기: 오른쪽 위 하얀 카메라 아이콘 또는 P 키.
    /// 메인 카메라만 따로 렌더해서(UI 없이) 가운데 4:3을 640×480 PNG로 photos/에 저장 → 다이어리 사진 서랍에 나옴.
    /// HudView가 붙여 주므로 오두막·호숫가 어디서나 씀.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class PhotoCamera : MonoBehaviour
    {
        public const int W = 640, H = 480;

        VisualElement button, flash;
        bool placed, busy;
        float flashAlpha;

        void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            button = HudIcons.Button("bPhoto", "사진", "사진 찍기 (P) · 다이어리에 붙일 수 있어요", Snap, out _, ("icoPhoto", HudIcons.Camera));
            flash = new VisualElement { pickingMode = PickingMode.Ignore };
            flash.style.position = Position.Absolute;
            flash.style.left = flash.style.right = flash.style.top = flash.style.bottom = 0;
            flash.style.backgroundColor = new Color(1f, 0.98f, 0.94f);
            flash.style.opacity = 0f;
            root.Add(flash);
            placed = false;
        }

        void OnDisable()
        {
            button?.RemoveFromHierarchy();
            flash?.RemoveFromHierarchy();
        }

        void Update()
        {
            // 다른 컴포넌트(TopRightButtons)가 OnEnable에서 아이콘 줄을 만든 뒤에 그 맨 앞에 끼움
            if (!placed && button != null)
            {
                var root = GetComponent<UIDocument>().rootVisualElement;
                TopRightButtons.Bar(root).Insert(0, button);
                placed = true;
            }
            if (flashAlpha > 0f)
            {
                flashAlpha = Mathf.MoveTowards(flashAlpha, 0f, Time.unscaledDeltaTime / 0.35f);
                flash.style.opacity = flashAlpha;
            }
            var kb = Keyboard.current;
            if (kb != null && kb.pKey.wasPressedThisFrame) Snap();
        }

        public void Snap()
        {
            if (busy || PlayerController.InputBlocked || DiaryPanel.IsOpen || PaintPanel.IsOpen) return;
            var cam = Camera.main;
            if (cam == null) return;
            busy = true;
            var name = TakePhoto(cam);
            busy = false;
            if (name == null) return;
            flashAlpha = 0.85f;
            flash.style.opacity = flashAlpha;
            SaveService.LogEvent("photo");
            HudView.Toast("찰칵! 다이어리 사진 서랍에 넣었어요");
        }

        /// <summary>카메라를 UI 없이 렌더해 photos/에 저장. 저장한 파일 이름(실패 시 null).</summary>
        public static string TakePhoto(Camera cam)
        {
            int sw = Mathf.Max(64, Screen.width), sh = Mathf.Max(64, Screen.height);
            var full = RenderTexture.GetTemporary(sw, sh, 24, RenderTextureFormat.ARGB32);
            var small = RenderTexture.GetTemporary(W, H, 0, RenderTextureFormat.ARGB32);
            var prevTarget = cam.targetTexture;
            var prevActive = RenderTexture.active;
            Texture2D tex = null;
            try
            {
                cam.targetTexture = full;
                cam.Render();
                cam.targetTexture = prevTarget;
                // 가운데 4:3만 잘라서 줄임
                float aspect = sw / (float)sh, want = W / (float)H;
                var scale = aspect > want ? new Vector2(want / aspect, 1f) : new Vector2(1f, aspect / want);
                var offset = new Vector2((1f - scale.x) * 0.5f, (1f - scale.y) * 0.5f);
                Graphics.Blit(full, small, scale, offset);
                RenderTexture.active = small;
                tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                tex.Apply(false);
                var file = SaveService.NewImageName("photo");
                File.WriteAllBytes(Path.Combine(SaveService.PhotosDir, file), tex.EncodeToPNG());
                return file;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[AmberDays] 사진 저장 실패: {e.Message}");
                return null;
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                RenderTexture.ReleaseTemporary(full);
                RenderTexture.ReleaseTemporary(small);
                if (tex != null) Destroy(tex);
            }
        }
    }
}
