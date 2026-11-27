using System.Linq;
using AmberDays.Player;
using AmberDays.World;
using UnityEngine;

namespace AmberDays.Interaction
{
    /// <summary>shelf.read 3.2초: 0.5~0.8 책이 0.18 앞으로, 1.1~2.3 읽기, 1.6 눈웃음·스탬프 book, 2.5~2.8 다시 꽂음.</summary>
    [RequireComponent(typeof(InteractionPoint))]
    public class ShelfInteractable : MonoBehaviour, IInteractable
    {
        Transform pullBook;
        PropAnchor stand;

        void Start()
        {
            var shelf = GetComponentInParent<FurnitureInstance>();
            pullBook = shelf != null ? shelf.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "PullBook") : null;
            stand = InteractionUtil.Anchor(this, PropAnchor.Kind.ShelfStand);
        }

        public Prompt? GetPrompt(PlayerController p) => p.Held != null ? (Prompt?)null : new Prompt("책장에서 책 꺼내 보기");

        public void Act(PlayerController p)
        {
            var standPos = stand != null ? stand.transform.position : transform.position;
            var shelf = GetComponentInParent<FurnitureInstance>();
            var face = shelf != null ? shelf.transform.position : standPos + Vector3.back;
            Vector3 b0 = pullBook != null ? pullBook.position : Vector3.zero;
            Quaternion r0 = pullBook != null ? pullBook.rotation : Quaternion.identity;
            var outDir = shelf != null ? shelf.transform.forward : Vector3.forward;
            var a = new PlayerAction(3.2f) { to = standPos, face = face };
            a.At(0.1f, () => p.Play(PlayerAnimator.Action.Stretch));
            a.At(1.1f, () => p.Play(PlayerAnimator.Action.Open_Book));
            a.At(1.6f, () =>
            {
                p.Happy(1.2f);
                SaveService.LogEvent("book");
            });
            a.At(2.3f, () => p.Play(PlayerAnimator.Action.Close_Book));
            a.update = (t, dt) =>
            {
                if (pullBook == null) return;
                float s = Anim.Env(t, 0.5f, 0.8f, 2.5f, 2.8f);
                pullBook.position = b0 + outDir * 0.18f * s;
                pullBook.rotation = r0 * Quaternion.Euler(0f, 0f, -14f * s);
            };
            a.end = () =>
            {
                if (pullBook == null) return;
                pullBook.position = b0;
                pullBook.rotation = r0;
            };
            p.Run(a);
        }
    }
}
