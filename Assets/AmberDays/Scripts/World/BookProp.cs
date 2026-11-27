using System.Linq;
using UnityEngine;

namespace AmberDays.World
{
    /// <summary>다이어리 책: 펼침/덮음. FBX면 닫힌 책 ↔ 펼친 책 메시 교체, 임시 모델이면 표지 회전.</summary>
    public class BookProp : MonoBehaviour
    {
        public bool inHand;
        Transform body, cover;
        GameObject closedFbx, openFbx;

        public Transform Body => body != null ? body : body = PropBody.Ensure(transform);

        void Awake()
        {
            body = PropBody.Ensure(transform);
            foreach (var f in body.GetComponentsInChildren<FbxVisual>(true))
            {
                if (f.variant == "open") openFbx = f.gameObject;
                else closedFbx = f.gameObject;
            }
            cover = body.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Cover");
        }

        public void SetOpen(bool open, float dur = 0.5f)
        {
            if (closedFbx != null && openFbx != null)
            {
                closedFbx.SetActive(!open);
                openFbx.SetActive(open);
                return;
            }
            if (cover == null || !cover.gameObject.activeInHierarchy) return;
            // 표지 피벗은 책등(-X 끝), +Z축으로 돌리면 +X 쪽 표지가 들려 왼쪽으로 넘어감
            float from = open ? 0f : 166f, to = open ? 166f : 0f;
            Tweens.Run(dur, k => cover.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(from, to, Anim.Ease(k))));
        }
    }
}
